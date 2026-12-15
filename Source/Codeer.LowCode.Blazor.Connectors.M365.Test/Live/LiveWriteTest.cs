using Codeer.LowCode.Blazor.Connectors.M365.Server;
using Codeer.LowCode.Blazor.Connectors.M365.Test.Harness;
using Codeer.LowCode.Blazor.DataIO;
using Codeer.LowCode.Blazor.DesignLogic;
using Codeer.LowCode.Blazor.Repository.Data;
using System.Globalization;
using System.Text.Json.Nodes;
using static Codeer.LowCode.Blazor.Connectors.M365.Test.Harness.TestUtil;

namespace Codeer.LowCode.Blazor.Connectors.M365.Test.Live
{
    /// <summary>
    /// 実物の SharePoint + 本物のコネクター + 本体の ModuleDataIO で、作成・更新・削除・空にする値・読み取り専用の列・版の確かめを確かめる。
    /// 結果は Microsoft Graph で直接読み直して確かめる。行はテストの中で作って消す (入れてある行は変えない)。
    /// </summary>
    public class LiveWriteTest
    {
        LiveHarness _h = null!;
        readonly List<(string Table, string Id)> _created = new();

        [SetUp]
        public void SetUp() => _h = new LiveHarness();

        [TearDown]
        public async Task TearDownAsync()
        {
            foreach (var (table, id) in _created) await _h.Connector.DeleteAsync(table, decimal.Parse(id, CultureInfo.InvariantCulture));
            _created.Clear();
        }

        static void AssertSucceeded(ModuleSubmitResult result) => Assert.That(result.ExceptionMessage, Is.Empty, result.ExceptionMessage);

        async Task<string> InsertAsync(string table, params (string Column, object? Value)[] values)
        {
            var id = await _h.Connector.InsertAsync(table, values);
            _created.Add((table, id));
            return id;
        }

        static string Text(JsonObject fields, string name) => fields[name]?.ToJsonString() ?? "(none)";

        /// <summary>
        /// ユーザーの列 (1 人) は検証用のリスト ClbTest にある (Owner。Docs/TestEnvironment.md の 3.6)。接続文字列の Lists に ClbTest が無いか、Owner に値のある行が無ければ Ignore。
        /// 書く値は、既にある行の Owner の値 (サイトの中の利用者の番号) を借りる。
        /// </summary>
        [Test]
        public async Task ユーザーの列を書けて空にできる()
        {
            if (!_h.Connection.Settings.Lists.ContainsKey("ClbTest")) Assert.Ignore("The list 'ClbTest' is not in the connection string. The test of a person column is skipped.");
            var definition = await _h.Connection.GetTableDefinitionAsync("ClbTest");
            var column = definition.FindColumn("OwnerLookupId");
            if (column == null) Assert.Ignore("The list 'ClbTest' has no person column 'Owner'.");
            Assert.That((column!.Kind, column.IsReadOnly), Is.EqualTo((SharePointColumnKind.Number, false)));
            //登録者・更新者は SharePoint が決めるので読み取り専用のまま
            Assert.That(definition.FindColumn("AuthorLookupId")!.IsReadOnly, Is.True);

            var rows = await _h.Connection.ReadRowsAsync(definition, new AllItems(), 5000);
            var user = rows.Select(e => e.GetValueOrDefault("OwnerLookupId")).OfType<decimal>().FirstOrDefault();
            if (user == 0m) Assert.Ignore("No row of 'ClbTest' has a value in 'Owner'.");

            var id = await InsertAsync("ClbTest", ("Title", "ユーザーの列の書き込み"), ("OwnerLookupId", user));
            var fields = await LiveFixture.GetFieldsAsync("ClbTest", id);
            Assert.That(Text(fields, "OwnerLookupId"), Is.EqualTo($"\"{user.ToString(CultureInfo.InvariantCulture)}\""));

            //空にする
            Assert.That(await _h.Connector.UpdateAsync("ClbTest", decimal.Parse(id, CultureInfo.InvariantCulture), ("OwnerLookupId", null)), Is.True);
            fields = await LiveFixture.GetFieldsAsync("ClbTest", id);
            Assert.That(fields.ContainsKey("OwnerLookupId"), Is.False);

            //入れ直す (更新)
            Assert.That(await _h.Connector.UpdateAsync("ClbTest", decimal.Parse(id, CultureInfo.InvariantCulture), ("OwnerLookupId", user)), Is.True);
            fields = await LiveFixture.GetFieldsAsync("ClbTest", id);
            Assert.That(Text(fields, "OwnerLookupId"), Is.EqualTo($"\"{user.ToString(CultureInfo.InvariantCulture)}\""));
        }

        [Test]
        public async Task 作成した行の値とIDがSharePointの行と一致する()
        {
            var result = await _h.AddAsync("Customer", e =>
            {
                e.Fields["Name"] = new TextFieldData { Value = "新規 'テスト' & #1 100%" };
                e.Fields["Code"] = new TextFieldData { Value = "N-001" };
                e.Fields["Rank"] = new TextFieldData { Value = "B" };
                e.Fields["Credit"] = new NumberFieldData { Value = 1234.5m };
                e.Fields["Area"] = new NumberFieldData { Value = 77m };
                e.Fields["Since"] = new DateFieldData { Value = new DateOnly(2026, 11, 16) };
                e.Fields["Active"] = new BooleanFieldData { Value = false };
                e.Fields["Memo"] = new TextFieldData { Value = "1 行目\n2 行目" };
            });

            AssertSucceeded(result);
            _created.Add(("Customers", result.DestinationId));
            var fields = await LiveFixture.GetFieldsAsync("Customers", result.DestinationId);
            Assert.That(fields["Title"]!.GetValue<string>(), Is.EqualTo("新規 'テスト' & #1 100%"));
            Assert.That(fields["Code"]!.GetValue<string>(), Is.EqualTo("N-001"));
            Assert.That(fields["Rank"]!.GetValue<string>(), Is.EqualTo("B"));
            Assert.That(fields["Credit"]!.GetValue<decimal>(), Is.EqualTo(1234.5m));
            Assert.That(fields["Area"]!.GetValue<decimal>(), Is.EqualTo(77m));
            //日付だけの列はサイトのタイムゾーンのその日の 0 時
            Assert.That(fields["Since"]!.GetValue<string>(), Is.EqualTo(LiveFixture.DateOnlyText(new DateOnly(2026, 11, 16))));
            Assert.That(fields["Active"]!.GetValue<bool>(), Is.False);
            Assert.That(fields["Memo"]!.GetValue<string>(), Is.EqualTo("1 行目\n2 行目"));

            //作った行はインデックス付きの列の一致で見つかり、読んだ値が同じ
            var read = (await _h.ListAsync("Customer", Value("Code.Value", Repository.Match.MatchComparison.Equal, "N-001"))).Single();
            Assert.That(Id(read), Is.EqualTo(result.DestinationId));
            Assert.That(Field<DateFieldData>(read, "Since")!.Value, Is.EqualTo(new DateOnly(2026, 11, 16)));
            Assert.That(Field<BooleanFieldData>(read, "Active")!.Value, Is.False);
        }

        /// <summary>
        /// 複数行 (プレーン テキスト) の列は、HTML の文字を書き換えずに保存する (書式つきの列は ExternalClass の div で包む)。
        /// Extras の RichTextField はこの種類の列に HTML を入れ、サーバーが保存した本文からメンションの印 (data-mention-id) を読むので、1 文字でも変わると通知が出ない。
        /// </summary>
        [Test]
        public async Task 複数行のプレーンテキストの列はHTMLの文字をそのまま保存する()
        {
            const string html = "<div>こんにちは <span class=\"mention\" data-mention-id=\"12\">@山田</span>&nbsp;と <b>太字</b> &amp; "
                + "<a href=\"https://example.com/?a=1&amp;b=2\" target=\"_blank\">リンク</a></div><div><br></div>";
            const string changed = "<p><span data-mention-all=\"\" class='mention'>@全員</span> 1 < 2 > 0</p>\n<ul><li>項目</li></ul>";

            //作成
            var result = await _h.AddAsync("Customer", e =>
            {
                e.Fields["Name"] = new TextFieldData { Value = "HTML の文字" };
                e.Fields["Memo"] = new TextFieldData { Value = html };
            });
            AssertSucceeded(result);
            var id = result.DestinationId;
            _created.Add(("Customers", id));
            Assert.That((await LiveFixture.GetFieldsAsync("Customers", id))["Memo"]!.GetValue<string>(), Is.EqualTo(html));
            Assert.That(Field<TextFieldData>(await _h.GetAsync("Customer", id), "Memo")!.Value, Is.EqualTo(html));

            //更新
            AssertSucceeded(await _h.UpdateAsync("Customer", id, e => e.Fields["Memo"] = new TextFieldData { Value = changed }));
            Assert.That((await LiveFixture.GetFieldsAsync("Customers", id))["Memo"]!.GetValue<string>(), Is.EqualTo(changed));
            Assert.That(Field<TextFieldData>(await _h.GetAsync("Customer", id), "Memo")!.Value, Is.EqualTo(changed));
        }

        [Test]
        public async Task 日時はUTCで参照はIDで書く()
        {
            var customer = await InsertAsync("Customers", ("Title", "日時"), ("LastContact", new DateTime(2026, 11, 16, 8, 45, 30, DateTimeKind.Utc)));
            var order = await InsertAsync("Orders", ("Title", "参照つき"), ("CustomerLookupId", decimal.Parse(customer, CultureInfo.InvariantCulture)), ("Amount", 12.5m), ("OrderDate", new DateOnly(2026, 12, 31)));

            Assert.That((await LiveFixture.GetFieldsAsync("Customers", customer))["LastContact"]!.GetValue<string>(), Is.EqualTo("2026-11-16T08:45:30Z"));
            var fields = await LiveFixture.GetFieldsAsync("Orders", order);
            //参照の ID は JSON の数値で送り、Microsoft Graph は文字で返す
            Assert.That(fields["CustomerLookupId"]!.GetValue<string>(), Is.EqualTo(customer));
            Assert.That(fields["OrderDate"]!.GetValue<string>(), Is.EqualTo(LiveFixture.DateOnlyText(new DateOnly(2026, 12, 31))));

            var read = await _h.GetAsync("Order", order);
            Assert.That(Field<LinkFieldData>(read, "Customer")!.Value, Is.EqualTo(customer));
            Assert.That(Field<TextFieldData>(read, "Customer.Name")!.Value, Is.EqualTo("日時"));
            Assert.That(Field<DateTimeFieldData>(await _h.GetAsync("Customer", customer), "LastContact")!.Value, Is.EqualTo(new DateTime(2026, 11, 16, 8, 45, 30)));
        }

        [Test]
        public async Task 更新は送った列だけが変わる()
        {
            var id = await InsertAsync("Customers", ("Title", "部分更新"), ("Code", "P-001"), ("Credit", 5m));

            AssertSucceeded(await _h.UpdateAsync("Customer", id, e => e.Fields["Name"] = new TextFieldData { Value = "部分更新 改" }));

            var fields = await LiveFixture.GetFieldsAsync("Customers", id);
            Assert.That(fields["Title"]!.GetValue<string>(), Is.EqualTo("部分更新 改"));
            Assert.That(fields["Code"]!.GetValue<string>(), Is.EqualTo("P-001"));
            Assert.That(fields["Credit"]!.GetValue<decimal>(), Is.EqualTo(5m));
        }

        [Test]
        public async Task 更新で空にした値はSharePointの空になり読み直すと空()
        {
            var id = await InsertAsync("Customers", ("Title", "空にする"), ("Code", "E-001"), ("Rank", "A"), ("Credit", 5m), ("Area", 6m),
                ("Since", new DateOnly(2026, 1, 1)), ("LastContact", new DateTime(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc)), ("Active", true), ("Memo", "メモ"));
            var before = await LiveFixture.GetFieldsAsync("Customers", id);
            foreach (var name in new[] { "Code", "Rank", "Credit", "Area", "Since", "LastContact", "Active", "Memo" }) Assert.That(before.ContainsKey(name), Is.True, name);

            var result = await _h.UpdateAsync("Customer", id, e =>
            {
                e.Fields["Code"] = new TextFieldData { Value = null };
                e.Fields["Rank"] = new TextFieldData { Value = null };
                e.Fields["Credit"] = new NumberFieldData { Value = null };
                e.Fields["Area"] = new NumberFieldData { Value = null };
                e.Fields["Since"] = new DateFieldData { Value = null };
                e.Fields["LastContact"] = new DateTimeFieldData { Value = null };
                e.Fields["Memo"] = new TextFieldData { Value = null };
            });
            AssertSucceeded(result);
            //はい / いいえ の列を空にする (本体のフィールドは空を送らないので、コネクターの口から)
            Assert.That(await _h.Connector.UpdateAsync("Customers", decimal.Parse(id, CultureInfo.InvariantCulture), ("Active", null)), Is.True);

            //値の無い列は fields に項目が出ない
            var fields = await LiveFixture.GetFieldsAsync("Customers", id);
            foreach (var name in new[] { "Code", "Rank", "Credit", "Area", "Since", "LastContact", "Active", "Memo" }) Assert.That(Text(fields, name), Is.EqualTo("(none)"), name);
            Assert.That(fields["Title"]!.GetValue<string>(), Is.EqualTo("空にする"));

            var read = await _h.GetAsync("Customer", id);
            Assert.That(Field<TextFieldData>(read, "Code")?.Value, Is.Null);
            Assert.That(Field<TextFieldData>(read, "Rank")?.Value, Is.Null);
            Assert.That(Field<NumberFieldData>(read, "Credit")?.Value, Is.Null);
            Assert.That(Field<NumberFieldData>(read, "Area")?.Value, Is.Null);
            Assert.That(Field<DateFieldData>(read, "Since")?.Value, Is.Null);
            Assert.That(Field<DateTimeFieldData>(read, "LastContact")?.Value, Is.Null);
            Assert.That(Field<TextFieldData>(read, "Memo")?.Value, Is.Null);
            Assert.That(Field<BooleanFieldData>(read, "Active")?.Value, Is.Not.True);
        }

        [Test]
        public async Task 読み取り専用の列は更新できず作成では送らない()
        {
            //レコードのコピーと同じく、読み取り専用の列 (更新日時・集計値・版) に値を入れて作成する → 送らずに SharePoint が決める
            var id = await InsertAsync("Customers", ("Title", "読み取り専用の値つき"), ("Modified", new DateTime(2020, 1, 2, 3, 4, 5, DateTimeKind.Utc)), ("Calc", "9"), ("__spETag", "\"x,9\""), ("id", null));
            var fields = await LiveFixture.GetFieldsAsync("Customers", id);
            Assert.That(fields["Title"]!.GetValue<string>(), Is.EqualTo("読み取り専用の値つき"));
            Assert.That(fields["Modified"]!.GetValue<string>(), Does.Not.StartWith("2020-01-02"));

            var key = decimal.Parse(id, CultureInfo.InvariantCulture);
            var e = Assert.ThrowsAsync<M365Exception>(() => _h.Connector.UpdateAsync("Customers", key, ("Modified", new DateTime(2020, 1, 1))))!;
            Assert.That(e.Message, Does.Contain("read-only"));
            Assert.ThrowsAsync<M365Exception>(() => _h.Connector.UpdateAsync("Customers", key, ("Tags", "[\"x\"]")));
            Assert.ThrowsAsync<M365Exception>(() => _h.Connector.InsertAsync("Customers", ("Title", "x"), ("id", 999999m)));
            Assert.That((await LiveFixture.GetFieldsAsync("Customers", id))["Modified"]!.GetValue<string>(), Is.EqualTo(fields["Modified"]!.GetValue<string>()));
        }

        [Test]
        public async Task 削除した行は読めず無い行の更新と削除は何もしない()
        {
            var created = await _h.AddAsync("Customer", e => e.Fields["Name"] = new TextFieldData { Value = "消す" });
            AssertSucceeded(created);
            _created.Add(("Customers", created.DestinationId));

            AssertSucceeded(await _h.DeleteAsync("Customer", created.DestinationId));
            Assert.That(await LiveFixture.GetItemAsync("Customers", created.DestinationId), Is.Null);

            var deletedId = decimal.Parse(created.DestinationId, CultureInfo.InvariantCulture);
            Assert.That(await _h.Connector.UpdateAsync("Customers", deletedId, ("Title", "x")), Is.False);
            //無い行の削除は何もしない (例外にならない)
            Assert.DoesNotThrowAsync(() => _h.Connector.DeleteAsync("Customers", deletedId));
        }

        [Test]
        public async Task 版の列の楽観ロックは読んだ時の版でだけ更新できる()
        {
            var id = await InsertAsync("Customers", ("Title", "ロック"));
            var read = await _h.GetAsync("CustomerLocked", id);
            var locking = Field<OptimisticLockingFieldData>(read, SystemFieldNames.OptimisticLocking)!;
            //版は Microsoft Graph の eTag (外側の二重引用符も値の一部)
            Assert.That(locking.GetValue(), Is.EqualTo((await LiveFixture.GetItemAsync("Customers", id))!["eTag"]!.GetValue<string>()));
            Assert.That((string)locking.GetValue()!, Does.StartWith("\"").And.EndsWith("\""));

            var ok = await _h.UpdateAsync("CustomerLocked", id, e =>
            {
                e.Fields["Name"] = new TextFieldData { Value = "ロック 1" };
                e.Fields[SystemFieldNames.OptimisticLocking] = locking;
            });
            AssertSucceeded(ok);

            //同じ (古い) 版でもう一度 → 失敗 (SharePoint の版が変わっている)
            var stale = await _h.UpdateAsync("CustomerLocked", id, e =>
            {
                e.Fields["Name"] = new TextFieldData { Value = "ロック 2" };
                e.Fields[SystemFieldNames.OptimisticLocking] = locking;
            });
            Assert.That(stale.ExceptionMessage, Is.Not.Empty);
            Assert.That((await LiveFixture.GetFieldsAsync("Customers", id))["Title"]!.GetValue<string>(), Is.EqualTo("ロック 1"));

            //読み直した版なら、別の経路の更新 (Microsoft Graph を直接) の後は失敗し、その後の読み直しで通る
            var fresh = Field<OptimisticLockingFieldData>(await _h.GetAsync("CustomerLocked", id), SystemFieldNames.OptimisticLocking)!;
            await LiveFixture.PatchFieldsAsync("Customers", id, new JsonObject { ["Title"] = "別の人の更新" });
            var lost = await _h.UpdateAsync("CustomerLocked", id, e =>
            {
                e.Fields["Name"] = new TextFieldData { Value = "ロック 3" };
                e.Fields[SystemFieldNames.OptimisticLocking] = fresh;
            });
            Assert.That(lost.ExceptionMessage, Is.Not.Empty);
            Assert.That((await LiveFixture.GetFieldsAsync("Customers", id))["Title"]!.GetValue<string>(), Is.EqualTo("別の人の更新"));
        }
    }
}
