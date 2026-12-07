using Codeer.LowCode.Blazor.Connectors.M365.Server;
using Codeer.LowCode.Blazor.Connectors.M365.Test.Harness;
using Codeer.LowCode.Blazor.DesignLogic;
using System.Text.Json.Nodes;
using static Codeer.LowCode.Blazor.Connectors.M365.Test.Harness.TestUtil;

namespace Codeer.LowCode.Blazor.Connectors.M365.Test
{
    /// <summary>
    /// 表の定義の保存ファイル。デザイナがプロジェクトのサーバー専用ファイルに書き、デザインと一緒に配られ、
    /// デザイナも Web アプリもそこから表の定義を読む (SharePoint に取りに行かない)。
    /// </summary>
    public class MetadataFileTest
    {
        string _directory = string.Empty;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "clb-sharepoint-meta-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
        }

        static string FileName => SharePointMetadataFile.GetFileName("SP");

        static string Describe(SharePointColumnDefinition c)
            => $"{c.Name}|{c.Kind}|{c.IsReadOnly}|{c.IsRequired}|{c.IsIndexed}|{c.DisplayName}|{c.LookupListId}|{c.LookupTable}|{string.Join(";", c.Choices ?? new())}";

        [Test]
        public void ファイル名はデータソース名から決まる()
            => Assert.That(FileName, Is.EqualTo("sharepoint.SP.metadata.json"));

        [Test]
        public async Task プロジェクトのサーバー専用ファイルに書き読み戻すと同じ()
        {
            var h = new FakeHarness();
            await SharePointMetadataFile.UpdateAsync(h.Connection, _directory);

            var bytes = DesignDataFileManager.ReadProjectServerFile(_directory, FileName);
            Assert.That(bytes, Is.Not.Null, "サーバー専用ファイルとして書く");
            var text = System.Text.Encoding.UTF8.GetString(bytes!);
            Assert.That(File.Exists(Path.Combine(_directory, FileName)), Is.False, "プロジェクトの直下には書かない");
            //資格情報は書かない
            Assert.That(text, Does.Not.Contain(FakeHarness.ClientSecret).And.Not.Contain(FakeHarness.ClientId));

            var loaded = SharePointMetadataFile.FromProject(_directory).Load("SP").OrderBy(e => e.Name, StringComparer.Ordinal).ToList();
            var original = (await h.Connection.GetTableDefinitionsAsync()).OrderBy(e => e.Name, StringComparer.Ordinal).ToList();
            Assert.That(loaded.Select(e => e.Name), Is.EqualTo(original.Select(e => e.Name)));
            foreach (var (a, b) in loaded.Zip(original))
            {
                Assert.That(a.ListId, Is.EqualTo(b.ListId));
                Assert.That(a.Columns.Select(Describe), Is.EqualTo(b.Columns.Select(Describe)), a.Name);
            }
        }

        [Test]
        public async Task ファイルを渡したコネクターは列の定義をSharePointに取りに行かない()
        {
            var source = new FakeHarness();
            await SharePointMetadataFile.UpdateAsync(source.Connection, _directory);

            var h = new FakeHarness(createConnector: e => new SharePointConnector(e, SharePointMetadataFile.FromProject(_directory)));
            h.Customers.Add(new JsonObject { ["Title"] = "アルファ" });
            var items = await h.ListAsync("Customer", null);

            Assert.That(items.Select(Id), Is.EqualTo(new[] { "1" }));
            Assert.That(h.Fake.GraphRequests.Any(e => e.Path.EndsWith("/columns", StringComparison.Ordinal)), Is.False);
            Assert.That((await h.Connector.GetTableDefinitionsAsync()).Select(e => e.Name), Is.EquivalentTo(new[] { "Customers", "Orders", "Many" }));
        }

        [Test]
        public async Task リストのIDは接続文字列のものを使う()
        {
            var source = new FakeHarness();
            await SharePointMetadataFile.UpdateAsync(source.Connection, _directory);

            //別の環境 (リストの ID が違う) に同じファイルを持って行く
            const string otherListId = "bbbbbbbb-0000-0000-0000-000000000001";
            var h = new FakeHarness(e => e.Lists["Customers"] = otherListId, createConnector: e => new SharePointConnector(e, SharePointMetadataFile.FromProject(_directory)));
            h.Fake.Lists[otherListId] = new FakeList { Columns = TestDesign.CustomersColumns() };
            h.Fake.Lists[otherListId].Add(new JsonObject { ["Title"] = "別環境" });

            var items = await h.ListAsync("Customer", null);
            Assert.That(items, Has.Count.EqualTo(1));
            Assert.That(h.Fake.ListRequests(otherListId), Has.Count.EqualTo(1));
        }

        [Test]
        public async Task 行のIDか版の列が欠けた表は無いものとして扱う()
        {
            var source = new FakeHarness();
            await SharePointMetadataFile.UpdateAsync(source.Connection, _directory);
            var text = System.Text.Encoding.UTF8.GetString(DesignDataFileManager.ReadProjectServerFile(_directory, FileName)!);
            Assert.That(text, Does.Contain("__spETag"));
            DesignDataFileManager.WriteProjectServerFile(_directory, FileName, System.Text.Encoding.UTF8.GetBytes(text.Replace("__spETag", "__removed")));

            Assert.That(SharePointMetadataFile.FromProject(_directory).Load("SP"), Is.Empty);
        }

        [Test]
        public void ファイルが無ければ直し方の分かる例外()
        {
            var h = new FakeHarness(createConnector: e => new SharePointConnector(e, SharePointMetadataFile.FromProject(_directory)));
            var e = Assert.ThrowsAsync<M365Exception>(() => h.Connector.GetTableDefinitionAsync("Customers"))!;
            Assert.That(e.Message, Does.Contain(FileName));
        }
    }
}
