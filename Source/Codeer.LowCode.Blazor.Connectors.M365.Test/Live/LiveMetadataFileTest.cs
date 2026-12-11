using Codeer.LowCode.Blazor.Connectors.M365.Server;
using Codeer.LowCode.Blazor.Connectors.M365.Test.Harness;
using Codeer.LowCode.Blazor.DesignLogic;
using Codeer.LowCode.Blazor.Repository.Match;
using System.Globalization;
using static Codeer.LowCode.Blazor.Connectors.M365.Test.Harness.TestUtil;

namespace Codeer.LowCode.Blazor.Connectors.M365.Test.Live
{
    /// <summary>実物の SharePoint の列の定義を保存したファイルから、表の定義を読んで動く。</summary>
    public class LiveMetadataFileTest
    {
        string _directory = string.Empty;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "clb-sharepoint-live-meta-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
        }

        [Test]
        public async Task 保存した定義で読み出せ資格情報は書かれない()
        {
            var source = new LiveHarness();
            await SharePointMetadataFile.UpdateAsync(source.Connection, _directory);

            var bytes = DesignDataFileManager.ReadProjectServerFile(_directory, SharePointMetadataFile.GetFileName(TestDesign.DataSourceName));
            Assert.That(bytes, Is.Not.Null);
            var text = System.Text.Encoding.UTF8.GetString(bytes!);
            var settings = source.Connection.Settings;
            Assert.That(text, Does.Not.Contain(settings.ClientSecret).And.Not.Contain(settings.ClientId).And.Not.Contain(settings.TenantId));

            var file = SharePointMetadataFile.FromProject(_directory);
            var loaded = file.Load(TestDesign.DataSourceName).Single(e => e.Name == "Customers");
            var original = await source.Connection.GetTableDefinitionAsync("Customers");
            Assert.That(loaded.Columns.Select(e => $"{e.Name}|{e.Kind}|{e.IsReadOnly}|{e.IsIndexed}"), Is.EqualTo(original.Columns.Select(e => $"{e.Name}|{e.Kind}|{e.IsReadOnly}|{e.IsIndexed}")));

            //ファイルを渡したコネクターで読む (インデックス付きの列の一致・結合)
            var h = new LiveHarness(createConnector: e => new SharePointConnector(e, file));
            var customers = await h.ListAsync("Customer", Value("Code.Value", MatchComparison.Equal, "K-002"));
            Assert.That(customers.Select(Id), Is.EqualTo(new[] { LiveFixture.Customers["c2"].ToString(CultureInfo.InvariantCulture) }));
            var orders = await h.ListAsync("Order", Value("Customer.Value", MatchComparison.Equal, LiveFixture.Customers["c2"].ToString(CultureInfo.InvariantCulture)));
            Assert.That(orders.Select(Id), Is.EqualTo(new[] { LiveFixture.Orders["o3"].ToString(CultureInfo.InvariantCulture) }));
        }
    }
}
