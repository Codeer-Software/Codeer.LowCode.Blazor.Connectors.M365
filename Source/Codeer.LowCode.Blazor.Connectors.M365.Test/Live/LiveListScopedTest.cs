using Codeer.LowCode.Blazor.Connectors.M365.Test.Harness;
using Codeer.LowCode.Blazor.Repository.Data;
using Codeer.LowCode.Blazor.Repository.Match;
using System.Globalization;
using static Codeer.LowCode.Blazor.Connectors.M365.Test.Harness.TestUtil;

namespace Codeer.LowCode.Blazor.Connectors.M365.Test.Live
{
    /// <summary>
    /// リストごとに絞る許可 (Lists.SelectedOperations.Selected) だけのアプリの登録で、実物の SharePoint につなぐ。
    /// 環境変数 M365Test__ListClientId・M365Test__ListSecret (そのアプリの登録のクライアント ID とシークレット) が無ければ Ignore。
    /// 前提: そのアプリに、検証用のリスト Customers への write が付与してあり、Orders には付与していない (Docs/TestEnvironment.md の 3.10)。
    /// 接続先のほかの値は ConnectionStrings__SharePoint のもの (行の準備と結果の確かめは LiveFixture が実行用のアプリで行う)。
    /// </summary>
    public class LiveListScopedTest
    {
        const string ClientIdVariable = "M365Test__ListClientId";
        const string SecretVariable = "M365Test__ListSecret";

        static LiveHarness CreateHarness()
        {
            var clientId = Environment.GetEnvironmentVariable(ClientIdVariable) ?? string.Empty;
            var secret = Environment.GetEnvironmentVariable(SecretVariable) ?? string.Empty;
            if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(secret)) Assert.Ignore($"{ClientIdVariable} or {SecretVariable} is not set. The test with a list scoped app is skipped.");
            return new LiveHarness(e =>
            {
                e.ClientId = clientId;
                e.ClientSecret = secret;
            });
        }

        [Test]
        public async Task 付与したリストは読み書きできる()
        {
            var h = CreateHarness();

            //読み出し: インデックス付きの列の一致 ($filter)・行の ID の指定・全部
            var byCode = await h.ListAsync("Customer", Value("Code.Value", MatchComparison.Equal, "K-002"));
            Assert.That(byCode.Select(Id), Is.EqualTo(new[] { LiveFixture.Customers["c2"].ToString(CultureInfo.InvariantCulture) }));
            var byId = await h.GetAsync("Customer", LiveFixture.Customers["c1"].ToString(CultureInfo.InvariantCulture));
            Assert.That(Id(byId), Is.EqualTo(LiveFixture.Customers["c1"].ToString(CultureInfo.InvariantCulture)));
            var all = await h.ListAsync("Customer", null);
            Assert.That(all.Count, Is.EqualTo(LiveFixture.Customers.Count));

            //書き込み: 作成・更新・削除 (結果は実行用のアプリで直接読み直す)
            var added = await h.AddAsync("Customer", e =>
            {
                e.Fields["Name"] = new TextFieldData { Value = "リストだけのアプリ" };
                e.Fields["Code"] = new TextFieldData { Value = "L-001" };
            });
            Assert.That(added.ExceptionMessage, Is.Empty, added.ExceptionMessage);
            var id = added.DestinationId;
            try
            {
                Assert.That((await LiveFixture.GetFieldsAsync("Customers", id))["Code"]!.GetValue<string>(), Is.EqualTo("L-001"));

                var updated = await h.UpdateAsync("Customer", id, e => e.Fields["Code"] = new TextFieldData { Value = "L-002" });
                Assert.That(updated.ExceptionMessage, Is.Empty, updated.ExceptionMessage);
                Assert.That((await LiveFixture.GetFieldsAsync("Customers", id))["Code"]!.GetValue<string>(), Is.EqualTo("L-002"));

                var deleted = await h.DeleteAsync("Customer", id);
                Assert.That(deleted.ExceptionMessage, Is.Empty, deleted.ExceptionMessage);
                Assert.That(await LiveFixture.GetItemAsync("Customers", id), Is.Null);
            }
            finally
            {
                //途中で失敗しても行を残さない (実行用のアプリで消す。無ければ何もしない)
                await new LiveHarness().Connector.DeleteAsync("Customers", decimal.Parse(id, CultureInfo.InvariantCulture));
            }
        }

        [Test]
        public async Task 付与していないリストは例外にならず行が無いように見える()
        {
            var h = CreateHarness();

            //Orders には行が入っている (実行用のアプリでは読める)
            Assert.That(LiveFixture.Orders, Is.Not.Empty);
            Assert.That(await new LiveHarness().ListAsync("Order", null), Is.Not.Empty);

            //SharePoint が 403 でなく 200 で 0 行を返すので、コネクターにも行が無いように見える
            Assert.That(await h.ListAsync("Order", null), Is.Empty);
        }
    }
}
