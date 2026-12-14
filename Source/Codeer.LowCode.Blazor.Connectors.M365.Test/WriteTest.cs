using Codeer.LowCode.Blazor.Connectors.M365.Server;
using Codeer.LowCode.Blazor.Connectors.M365.Test.Harness;
using Codeer.LowCode.Blazor.DesignLogic;
using Codeer.LowCode.Blazor.Repository.Data;
using Codeer.LowCode.Blazor.Repository.Match;
using System.Net;
using System.Text.Json.Nodes;
using static Codeer.LowCode.Blazor.Connectors.M365.Test.Harness.TestUtil;

namespace Codeer.LowCode.Blazor.Connectors.M365.Test
{
    /// <summary>作成・更新・削除が Microsoft Graph へのどんな要求になるか。</summary>
    public class WriteTest
    {
        FakeHarness _h = null!;
        static readonly string Items = FakeGraph.ItemsPath(TestDesign.CustomersListId);

        [SetUp]
        public void SetUp()
        {
            _h = new FakeHarness();
            _h.Customers.Add(new JsonObject { ["Title"] = "アルファ", ["Code"] = "K-001", ["Credit"] = 10 });
            _h.Customers.Add(new JsonObject { ["Title"] = "ベータ", ["Code"] = "K-002" });
        }

        static void AssertSucceeded(Codeer.LowCode.Blazor.DataIO.ModuleSubmitResult result) => Assert.That(result.ExceptionMessage, Is.Empty, result.ExceptionMessage);

        [Test]
        public async Task 作成は列の値をfieldsで送り行のIDを受け取る()
        {
            var result = await _h.AddAsync("Customer", e =>
            {
                e.Fields["Name"] = new TextFieldData { Value = "新規 'テスト'" };
                e.Fields["Code"] = new TextFieldData { Value = "N-001" };
                e.Fields["Credit"] = new NumberFieldData { Value = 1234.5m };
                e.Fields["Since"] = new DateFieldData { Value = new DateOnly(2026, 11, 16) };
                e.Fields["Active"] = new BooleanFieldData { Value = true };
            });

            AssertSucceeded(result);
            Assert.That(result.DestinationId, Is.EqualTo("3"));
            var request = _h.Fake.WriteRequests.Single();
            Assert.That((request.Method, request.Path), Is.EqualTo(("POST", Items)));
            var fields = request.Json["fields"]!.AsObject();
            Assert.That(fields["Title"]!.GetValue<string>(), Is.EqualTo("新規 'テスト'"));
            Assert.That(fields["Code"]!.GetValue<string>(), Is.EqualTo("N-001"));
            Assert.That(fields["Credit"]!.GetValue<decimal>(), Is.EqualTo(1234.5m));
            //日付だけの列はサイトのタイムゾーン (Asia/Tokyo) のその日の 0 時
            Assert.That(fields["Since"]!.GetValue<string>(), Is.EqualTo("2026-11-15T15:00:00Z"));
            Assert.That(fields["Active"]!.GetValue<bool>(), Is.True);
            Assert.That(fields.ContainsKey("id"), Is.False);
        }

        [Test]
        public async Task 作成では読み取り専用の列と空の値を送らない()
        {
            var id = await _h.Connector.InsertAsync("Customers",
                ("Title", "x"), ("Code", null), ("Modified", new DateTime(2026, 1, 1)), ("__spETag", "\"a,1\""), ("Tags", "[\"x\"]"), ("id", null));

            Assert.That(id, Is.EqualTo("3"));
            Assert.That(_h.Fake.WriteRequests.Single().Json["fields"]!.AsObject().Select(e => e.Key), Is.EqualTo(new[] { "Title" }));
        }

        [Test]
        public void 作成で行のIDを指定したら例外()
        {
            Assert.ThrowsAsync<M365Exception>(() => _h.Connector.InsertAsync("Customers", ("Title", "x"), ("id", 5m)));
            Assert.That(_h.Fake.WriteRequests, Is.Empty);
        }

        [Test]
        public async Task 更新は行を読んでから読んだ版をIfMatchで送る()
        {
            var result = await _h.UpdateAsync("Customer", "1", e => e.Fields["Name"] = new TextFieldData { Value = "アルファ改" });

            AssertSucceeded(result);
            var request = _h.Fake.WriteRequests.Single();
            Assert.That((request.Method, request.Path), Is.EqualTo(("PATCH", Items + "/1/fields")));
            Assert.That(request.Header("If-Match"), Is.EqualTo(FakeGraph.ETag(1, 1)));
            Assert.That(request.Json.ToJsonString(), Is.EqualTo(new JsonObject { ["Title"] = "アルファ改" }.ToJsonString()));
            Assert.That(_h.Customers.Fields(1)["Title"]!.GetValue<string>(), Is.EqualTo("アルファ改"));
            Assert.That(_h.Customers.Fields(1)["Code"]!.GetValue<string>(), Is.EqualTo("K-001"));
        }

        [Test]
        public async Task 更新で空にする列はnullを送る()
        {
            Assert.That(await _h.Connector.UpdateAsync("Customers", 1m, ("Code", null), ("Credit", null)), Is.True);

            var body = _h.Fake.WriteRequests.Single().Json;
            Assert.That(body.ContainsKey("Code") && body["Code"] == null, Is.True);
            Assert.That(body.ContainsKey("Credit") && body["Credit"] == null, Is.True);
        }

        [Test]
        public async Task 日時はUTCで参照はIDの数値で送る()
        {
            await _h.Connector.UpdateAsync("Customers", 1m, ("LastContact", new DateTime(2026, 11, 16, 8, 45, 30, DateTimeKind.Utc)));
            _h.Customers.Add(new JsonObject { ["Title"] = "x" });
            await _h.Connector.InsertAsync("Orders", ("Title", "注文"), ("CustomerLookupId", 2m));

            var requests = _h.Fake.WriteRequests;
            Assert.That(requests[0].Json["LastContact"]!.GetValue<string>(), Is.EqualTo("2026-11-16T08:45:30Z"));
            Assert.That(requests[1].Json["fields"]!["CustomerLookupId"]!.ToJsonString(), Is.EqualTo("2"));
        }

        [Test]
        public async Task ユーザーの列はIDの数値で送り空にもできる()
        {
            _h.Customers.Add(new JsonObject { ["Title"] = "x" });
            var id = await _h.Connector.InsertAsync("Orders", ("Title", "注文"), ("OwnerLookupId", 7m));
            await _h.Connector.UpdateAsync("Orders", decimal.Parse(id), ("OwnerLookupId", null));

            var requests = _h.Fake.WriteRequests;
            Assert.That(requests[0].Json["fields"]!["OwnerLookupId"]!.ToJsonString(), Is.EqualTo("7"));
            Assert.That(requests[1].Json.ContainsKey("OwnerLookupId"), Is.True);
            Assert.That(requests[1].Json["OwnerLookupId"], Is.Null);
        }

        [Test]
        public void 登録者の列の更新は例外()
        {
            var e = Assert.ThrowsAsync<M365Exception>(() => _h.Connector.UpdateAsync("Customers", 1m, ("AuthorLookupId", 3m)))!;
            Assert.That(e.Message, Does.Contain("read-only"));
            Assert.That(_h.Fake.WriteRequests, Is.Empty);
        }

        [Test]
        public void 読み取り専用の列の更新は例外()
        {
            var e = Assert.ThrowsAsync<M365Exception>(() => _h.Connector.UpdateAsync("Customers", 1m, ("Tags", "[\"x\"]")))!;
            Assert.That(e.Message, Does.Contain("read-only"));
            Assert.That(_h.Fake.WriteRequests, Is.Empty);
        }

        [Test]
        public void 列の種類で表せない値は例外()
        {
            Assert.ThrowsAsync<M365Exception>(() => _h.Connector.UpdateAsync("Customers", 1m, ("Credit", "abc")));
            Assert.That(_h.Fake.WriteRequests, Is.Empty);
        }

        [Test]
        public async Task 無い行の更新は書かずにfalse()
        {
            Assert.That(await _h.Connector.UpdateAsync("Customers", 99m, ("Title", "x")), Is.False);
            Assert.That(_h.Fake.WriteRequests, Is.Empty);
        }

        [Test]
        public async Task 読んだ後に別の更新が入っていたら書かずにfalse()
        {
            _h.Fake.Override(e => e.Method == "PATCH", _ => FakeGraph.Error(HttpStatusCode.PreconditionFailed, "resourceModified", "changed"));
            Assert.That(await _h.Connector.UpdateAsync("Customers", 1m, ("Title", "x")), Is.False);
            Assert.That(_h.Customers.Fields(1)["Title"]!.GetValue<string>(), Is.EqualTo("アルファ"));
        }

        [Test]
        public async Task 版の列の楽観ロックは読んだ時の版でだけ更新できる()
        {
            var read = (await _h.ListAsync("CustomerLocked", Value("Id.Value", MatchComparison.Equal, "1"))).Single();
            var locking = Field<OptimisticLockingFieldData>(read, SystemFieldNames.OptimisticLocking)!;
            Assert.That(locking.GetValue(), Is.EqualTo(FakeGraph.ETag(1, 1)));

            var ok = await _h.UpdateAsync("CustomerLocked", "1", e =>
            {
                e.Fields["Name"] = new TextFieldData { Value = "ロック 1" };
                e.Fields[SystemFieldNames.OptimisticLocking] = locking;
            });
            AssertSucceeded(ok);
            //版の列そのものは書かない
            Assert.That(_h.Fake.WriteRequests.Single().Json.Select(e => e.Key), Is.EqualTo(new[] { "Title" }));

            //同じ (古い) 版でもう一度 → 失敗
            var stale = await _h.UpdateAsync("CustomerLocked", "1", e =>
            {
                e.Fields["Name"] = new TextFieldData { Value = "ロック 2" };
                e.Fields[SystemFieldNames.OptimisticLocking] = locking;
            });
            Assert.That(stale.ExceptionMessage, Is.Not.Empty);
            Assert.That(_h.Customers.Fields(1)["Title"]!.GetValue<string>(), Is.EqualTo("ロック 1"));
            Assert.That(_h.Fake.WriteRequests, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task 削除()
        {
            AssertSucceeded(await _h.DeleteAsync("Customer", "2"));

            var request = _h.Fake.WriteRequests.Single();
            Assert.That((request.Method, request.Path), Is.EqualTo(("DELETE", Items + "/2")));
            Assert.That(_h.Customers.Items.Select(e => e["id"]!.GetValue<string>()), Is.EqualTo(new[] { "1" }));
        }

        [Test]
        public void もう無い行の削除は何もしない()
            => Assert.DoesNotThrowAsync(() => _h.Connector.DeleteAsync("Customers", 99m));

        [Test]
        public void 行のID以外をキーにした書き込みは例外()
        {
            var e = Assert.ThrowsAsync<M365Exception>(() => _h.Connector.UpdateAsync(new DataIO.Connectors.ConnectorUpdateCommand
            {
                TableName = "Customers",
                Key = { new DataIO.Connectors.ConnectorColumnValue { ColumnName = "Code", Value = "K-001" } },
            }))!;
            Assert.That(e.Message, Does.Contain("id"));
        }

        [Test]
        public async Task コネクターのデータソースの保存はSQLのデータソースを触らない()
        {
            await _h.AddAsync("Customer", e => e.Fields["Name"] = new TextFieldData { Value = "x" });
            Assert.That(_h.Accessor.DataSourceCalls, Is.Empty);
        }
    }
}
