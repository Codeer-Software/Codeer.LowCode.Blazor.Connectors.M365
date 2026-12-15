using Codeer.LowCode.Blazor.Aggregation;
using Codeer.LowCode.Blazor.Connectors.M365.Server;
using Codeer.LowCode.Blazor.Connectors.M365.Test.Harness;
using Codeer.LowCode.Blazor.DataIO;
using Codeer.LowCode.Blazor.Repository.Data;
using Codeer.LowCode.Blazor.Repository.Match;
using System.Globalization;
using static Codeer.LowCode.Blazor.Connectors.M365.Test.Harness.TestUtil;

namespace Codeer.LowCode.Blazor.Connectors.M365.Test.Live
{
    /// <summary>
    /// 実物の SharePoint + 本物のコネクター + 本体の ModuleDataIO で、定義・値・検索・並び・ページ・結合・一覧をまたぐ条件・集計を確かめる。
    /// 期待値は入れた行 (<see cref="LiveFixture"/>) から書く。
    /// </summary>
    public class LiveReadTest
    {
        LiveHarness _h = null!;

        [SetUp]
        public void SetUp() => _h = new LiveHarness();

        static string C(string key) => LiveFixture.Customers[key].ToString(CultureInfo.InvariantCulture);
        static string O(string key) => LiveFixture.Orders[key].ToString(CultureInfo.InvariantCulture);

        static string CustomerKey(string id) => LiveFixture.Customers.Single(e => e.Value.ToString(CultureInfo.InvariantCulture) == id).Key;
        static string OrderKey(string id) => LiveFixture.Orders.Single(e => e.Value.ToString(CultureInfo.InvariantCulture) == id).Key;

        async Task<List<string>> CustomerKeysAsync(MatchConditionBase? condition, params SortCondition[] sorts)
            => (await _h.ListAsync("Customer", condition, sorts)).Select(e => CustomerKey(Id(e))).ToList();

        async Task<List<string>> OrderKeysAsync(MatchConditionBase? condition, params SortCondition[] sorts)
            => (await _h.ListAsync("Order", condition, sorts)).Select(e => OrderKey(Id(e))).ToList();

        static string Describe(SharePointColumnDefinition c)
            => $"{c.Name}:{c.Kind}{(c.IsReadOnly ? ":ro" : "")}{(c.IsIndexed ? ":ix" : "")}{(c.IsRequired ? ":req" : "")}";

        // ---------------------------------------------------------------- 定義

        [Test]
        public async Task 列の定義から表の定義ができる()
        {
            var customers = await _h.Connection.GetTableDefinitionAsync("Customers");
            Assert.That(customers.Columns.Select(Describe), Is.SupersetOf(new[]
            {
                "id:Number:ro:ix",
                "Title:String:ix",
                "Code:String:ix",
                "Rank:String",
                "Credit:Number",
                "Area:Number:ix",
                "Since:Date:ix",
                "LastContact:DateTime:ix",
                "Active:Bool",
                "Memo:String",
                "Tags:Json:ro",
                "Rich:String:ro",
                "Calc:String:ro",
                "Modified:DateTime:ro",
                "AuthorLookupId:Number:ro",
                "__spETag:String:ro",
            }));
            Assert.That(customers.Columns.First().Name, Is.EqualTo("id"));
            Assert.That(customers.Columns.Last().Name, Is.EqualTo("__spETag"));
            Assert.That(customers.FindColumn("Rank")!.Choices, Is.EqualTo(new[] { "A", "B", "C" }));
            //複数のユーザー・ハイパーリンク・相手がリストでない参照 (システムの列) は入れない
            var names = customers.Columns.Select(e => e.Name).ToList();
            Assert.That(names, Has.None.StartsWith("Members").And.None.EqualTo("Site"));
            Assert.That(names, Has.None.StartsWith("ItemChildCount").And.None.StartsWith("FolderChildCount").And.None.StartsWith("_Compliance").And.None.StartsWith("AppAuthor").And.None.StartsWith("AppEditor"));
            Assert.That(names, Is.Unique);

            var orders = await _h.Connection.GetTableDefinitionAsync("Orders");
            var lookup = orders.FindColumn("CustomerLookupId")!;
            Assert.That((lookup.Kind, lookup.IsReadOnly, lookup.IsIndexed, lookup.LookupListId, lookup.LookupTable),
                Is.EqualTo((SharePointColumnKind.Number, false, true, _h.Connection.Settings.Lists["Customers"], "Customers")));
            Assert.That(orders.Columns.Select(e => e.Name), Has.None.StartsWith("Related"));

            var tables = await _h.Connector.GetTableDefinitionsAsync();
            Assert.That(tables.Select(e => e.Name), Is.SupersetOf(new[] { "Customers", "Orders", "Many" }));
            Assert.That(tables.SelectMany(e => e.Columns).Select(e => e.IsNullable), Is.All.True);
        }

        // ---------------------------------------------------------------- 値

        [Test]
        public async Task 値は列の型で読め空は空になる()
        {
            var items = (await _h.ListAsync("Customer", null)).ToDictionary(Id);
            Assert.That(items.Keys, Is.EquivalentTo(LiveFixture.Customers.Values.Select(e => e.ToString(CultureInfo.InvariantCulture))));

            var c1 = items[C("c1")];
            Assert.That(Field<TextFieldData>(c1, "Name")!.Value, Is.EqualTo("株式会社アルファ"));
            Assert.That(Field<TextFieldData>(c1, "Code")!.Value, Is.EqualTo("K-001"));
            Assert.That(Field<TextFieldData>(c1, "Rank")!.Value, Is.EqualTo("A"));
            Assert.That(Field<NumberFieldData>(c1, "Credit")!.Value, Is.EqualTo(500000m));
            Assert.That(Field<NumberFieldData>(c1, "Area")!.Value, Is.EqualTo(10m));
            Assert.That(Field<DateFieldData>(c1, "Since")!.Value, Is.EqualTo(new DateOnly(2026, 1, 15)));
            Assert.That(Field<DateTimeFieldData>(c1, "LastContact")!.Value, Is.EqualTo(new DateTime(2026, 11, 1, 9, 30, 15)));
            Assert.That(Field<BooleanFieldData>(c1, "Active")!.Value, Is.True);
            Assert.That(Field<TextFieldData>(c1, "Memo")!.Value, Is.EqualTo("優良 100%_達成"));
            Assert.That(Field<DateTimeFieldData>(c1, "Updated")!.Value, Is.GreaterThan(new DateTime(2026, 1, 1)));
            Assert.That(Field<NumberFieldData>(items[C("c6")], "Credit")!.Value, Is.EqualTo(1234567.89m));
            Assert.That(Field<NumberFieldData>(items[C("c3")], "Credit")!.Value, Is.EqualTo(-3.25m));
            Assert.That(Field<TextFieldData>(items[C("c6")], "Code")!.Value, Is.EqualTo("O'K&#%"));
            Assert.That(Field<BooleanFieldData>(items[C("c2")], "Active")!.Value, Is.False);

            //値の無い列は空。はい / いいえ の列だけは、何も入れない行に既定値の「はい」が入っている
            var c4 = items[C("c4")];
            Assert.That(Field<TextFieldData>(c4, "Code")?.Value, Is.Null);
            Assert.That(Field<TextFieldData>(c4, "Rank")?.Value, Is.Null);
            Assert.That(Field<NumberFieldData>(c4, "Credit")?.Value, Is.Null);
            Assert.That(Field<DateFieldData>(c4, "Since")?.Value, Is.Null);
            Assert.That(Field<DateTimeFieldData>(c4, "LastContact")?.Value, Is.Null);
            Assert.That(Field<TextFieldData>(c4, "Memo")?.Value, Is.Null);
            Assert.That(Field<TextFieldData>(c4, "Tags")?.Value, Is.Null);
            Assert.That(Field<BooleanFieldData>(c4, "Active")!.Value, Is.True);
        }

        // ---------------------------------------------------------------- 検索

        [Test]
        public async Task 行のIDで読む()
        {
            Assert.That(await CustomerKeysAsync(Value("Id.Value", MatchComparison.Equal, C("c3"))), Is.EqualTo(new[] { "c3" }));
            Assert.That(await CustomerKeysAsync(Value("Id.Value", MatchComparison.Equal, "99999999")), Is.Empty);
            var or = MultiMatchCondition.Or(Value("Id.Value", MatchComparison.Equal, C("c1")), Value("Id.Value", MatchComparison.Equal, C("c8")));
            Assert.That(await CustomerKeysAsync(or), Is.EquivalentTo(new[] { "c1", "c8" }));
        }

        [Test]
        public async Task インデックス付きの文字の一致は大文字小文字を区別する()
        {
            //SharePoint は c1・c3・c8 を返し、メモリの絞り直しで大文字・小文字の違う行を落とす
            Assert.That(await CustomerKeysAsync(Value("Code.Value", MatchComparison.Equal, "K-001")), Is.EquivalentTo(new[] { "c1", "c8" }));
            Assert.That(await CustomerKeysAsync(Value("Code.Value", MatchComparison.Equal, "k-001")), Is.EquivalentTo(new[] { "c3" }));
            Assert.That(await CustomerKeysAsync(Value("Code.Value", MatchComparison.Equal, "K-999")), Is.Empty);
            //引用符と URL の記号
            Assert.That(await CustomerKeysAsync(Value("Code.Value", MatchComparison.Equal, "O'K&#%")), Is.EquivalentTo(new[] { "c6" }));
            Assert.That(await CustomerKeysAsync(Value("Name.Value", MatchComparison.Equal, "O'Hara & Co")), Is.EquivalentTo(new[] { "c6" }));
        }

        [Test]
        public async Task インデックス付きの数値の一致()
        {
            Assert.That(await CustomerKeysAsync(Value("Area.Value", MatchComparison.Equal, 10m)), Is.EquivalentTo(new[] { "c1", "c5" }));
            var and = MultiMatchCondition.And(Value("Area.Value", MatchComparison.Equal, 20m), Value("Credit.Value", MatchComparison.GreaterThan, 1m));
            Assert.That(await CustomerKeysAsync(and), Is.EquivalentTo(new[] { "c8" }));
        }

        [Test]
        public async Task 文字の部分一致と空の値()
        {
            Assert.That(await CustomerKeysAsync(Value("Name.Value", MatchComparison.Like, "株式会社")), Is.EquivalentTo(new[] { "c1", "c7" }));
            Assert.That(await CustomerKeysAsync(Value("Name.Value", MatchComparison.Like, "O'Hara &")), Is.EquivalentTo(new[] { "c6" }));
            Assert.That(await CustomerKeysAsync(Value("Code.Value", MatchComparison.Equal, null)), Is.EquivalentTo(new[] { "c4", "c5" }));
            Assert.That(await CustomerKeysAsync(Not(Value("Code.Value", MatchComparison.Equal, null))), Is.EquivalentTo(new[] { "c1", "c2", "c3", "c6", "c7", "c8" }));
            //3 値の論理: Code が空の行は not (= 'K-001') に合わない
            Assert.That(await CustomerKeysAsync(Not(Value("Code.Value", MatchComparison.Equal, "K-001"))), Is.EquivalentTo(new[] { "c2", "c3", "c6", "c7" }));
        }

        [Test]
        public async Task 数値の比較()
        {
            Assert.That(await CustomerKeysAsync(Value("Credit.Value", MatchComparison.Equal, 10.5m)), Is.EquivalentTo(new[] { "c5", "c8" }));
            Assert.That(await CustomerKeysAsync(Value("Credit.Value", MatchComparison.Equal, 0m)), Is.EquivalentTo(new[] { "c2" }));
            Assert.That(await CustomerKeysAsync(Value("Credit.Value", MatchComparison.LessThan, 0m)), Is.EquivalentTo(new[] { "c3" }));
            Assert.That(await CustomerKeysAsync(Value("Credit.Value", MatchComparison.GreaterThan, 10.5m)), Is.EquivalentTo(new[] { "c1", "c6", "c7" }));
            Assert.That(await CustomerKeysAsync(Value("Credit.Value", MatchComparison.Equal, null)), Is.EquivalentTo(new[] { "c4" }));
            Assert.That(await CustomerKeysAsync(Value("Area.Value", MatchComparison.GreaterThan, 10m)), Is.EquivalentTo(new[] { "c2", "c6", "c8" }));
        }

        [Test]
        public async Task 日付と日時とはいいいえの比較()
        {
            Assert.That(await CustomerKeysAsync(Value("Since.Value", MatchComparison.Equal, new DateOnly(2026, 1, 15))), Is.EquivalentTo(new[] { "c1", "c5" }));
            Assert.That(await CustomerKeysAsync(Value("Since.Value", MatchComparison.LessThan, new DateOnly(2026, 1, 15))), Is.EquivalentTo(new[] { "c6" }));
            Assert.That(await CustomerKeysAsync(Value("Since.Value", MatchComparison.GreaterThan, new DateOnly(2026, 3, 10))), Is.EquivalentTo(new[] { "c8" }));
            Assert.That(await CustomerKeysAsync(Value("Since.Value", MatchComparison.Equal, null)), Is.EquivalentTo(new[] { "c4", "c7" }));
            var at = new DateTime(2026, 11, 1, 9, 30, 15, DateTimeKind.Utc);
            Assert.That(await CustomerKeysAsync(Value("LastContact.Value", MatchComparison.Equal, at)), Is.EquivalentTo(new[] { "c1", "c8" }));
            Assert.That(await CustomerKeysAsync(Value("LastContact.Value", MatchComparison.GreaterThan, at)), Is.EquivalentTo(new[] { "c2", "c5" }));
            Assert.That(await CustomerKeysAsync(Value("Active.Value", MatchComparison.Equal, true)), Is.EquivalentTo(new[] { "c1", "c3", "c4", "c6", "c8" }));
            Assert.That(await CustomerKeysAsync(Value("Active.Value", MatchComparison.Equal, false)), Is.EquivalentTo(new[] { "c2", "c5", "c7" }));
        }

        [Test]
        public async Task 条件を渡す道と全部たどる道で結果が同じ()
        {
            var conditions = new MatchConditionBase[]
            {
                Value("Id.Value", MatchComparison.Equal, C("c3")),
                Value("Code.Value", MatchComparison.Equal, "K-001"),
                Value("Code.Value", MatchComparison.Equal, "O'K&#%"),
                Value("Name.Value", MatchComparison.Equal, "zeta"),
                Value("Area.Value", MatchComparison.Equal, 10m),
                MultiMatchCondition.And(Value("Area.Value", MatchComparison.Equal, 20m), Value("Credit.Value", MatchComparison.LessThan, 10m)),
                MultiMatchCondition.Or(Value("Id.Value", MatchComparison.Equal, C("c1")), Value("Id.Value", MatchComparison.Equal, C("c2"))),
                //同じ列の値のどれか (fields/X eq … or fields/X eq …)。文字は大文字・小文字の違う行をメモリで落とす
                MultiMatchCondition.Or(Value("Code.Value", MatchComparison.Equal, "K-001"), Value("Code.Value", MatchComparison.Equal, "O'K&#%"), Value("Code.Value", MatchComparison.Equal, "none")),
                MultiMatchCondition.Or(Value("Area.Value", MatchComparison.Equal, 10m), Value("Area.Value", MatchComparison.Equal, 30m)),
                //インデックス付きの数値の範囲 (境界を含む比較に広げて渡る: fields/Area ge 10・le 10・ge … and … le …)。値の無い行は入らない
                Value("Area.Value", MatchComparison.GreaterThan, 10m),
                Value("Area.Value", MatchComparison.LessThanOrEqual, 10m),
                MultiMatchCondition.And(Value("Area.Value", MatchComparison.GreaterThanOrEqual, 10m), Value("Area.Value", MatchComparison.LessThan, 20m)),
                //日付だけの列・日時の列の一致と範囲 (どちらもインデックス付き。日付だけの列は境界を 1 日広げて渡る)
                Value("Since.Value", MatchComparison.Equal, new DateOnly(2026, 1, 15)),
                Value("Since.Value", MatchComparison.GreaterThanOrEqual, new DateOnly(2026, 2, 1)),
                Value("Since.Value", MatchComparison.LessThan, new DateOnly(2026, 2, 1)),
                Value("LastContact.Value", MatchComparison.Equal, new DateTime(2026, 11, 1, 9, 30, 15, DateTimeKind.Utc)),
                Value("LastContact.Value", MatchComparison.GreaterThan, new DateTime(2026, 11, 1, 9, 30, 15, DateTimeKind.Utc)),
                MultiMatchCondition.And(Value("LastContact.Value", MatchComparison.GreaterThanOrEqual, new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc)),
                    Value("LastContact.Value", MatchComparison.LessThan, new DateTime(2026, 11, 2, 0, 0, 0, DateTimeKind.Utc))),
            };
            foreach (var condition in conditions)
            {
                _h.Connection.ForceFullScan = false;
                var narrowed = await CustomerKeysAsync(condition, new SortCondition { Variable = "Id.Value" });
                _h.Connection.ForceFullScan = true;
                var scanned = await CustomerKeysAsync(condition, new SortCondition { Variable = "Id.Value" });
                Assert.That(narrowed, Is.EqualTo(scanned));
                Assert.That(narrowed, Is.Not.Empty);
            }
        }

        [Test]
        public async Task インデックス付きの参照の列のIDの一致は条件を渡す道と全部たどる道で結果が同じ()
        {
            //親の行に属する子の行 (fields/CustomerLookupId eq '<ID>')。相手の無い ID (o6) も、参照が空の行 (o5) を含まない
            MatchConditionBase Any(params string[] ids) => MultiMatchCondition.Or(ids.Select(e => (MatchConditionBase)Value("Customer.Value", MatchComparison.Equal, e)).ToArray());
            var expected = new (MatchConditionBase Condition, string[] Keys)[]
            {
                (Value("Customer.Value", MatchComparison.Equal, C("c1")), new[] { "o1", "o2" }),
                (Value("Customer.Value", MatchComparison.Equal, C("c6")), new[] { "o7", "o8" }),
                (Value("Customer.Value", MatchComparison.Equal, "999999"), new[] { "o6" }),
                (Value("Customer.Value", MatchComparison.Equal, C("c4")), Array.Empty<string>()),
                //複数の親 (fields/CustomerLookupId eq '…' or …)
                (Any(C("c1"), C("c4"), C("c6"), "999999"), new[] { "o1", "o2", "o6", "o7", "o8" }),
                (Any(C("c2"), C("c8")), new[] { "o3", "o9" }),
            };
            foreach (var (condition, keys) in expected)
            {
                _h.Connection.ForceFullScan = false;
                var narrowed = await OrderKeysAsync(condition, new SortCondition { Variable = "Id.Value" });
                _h.Connection.ForceFullScan = true;
                var scanned = await OrderKeysAsync(condition, new SortCondition { Variable = "Id.Value" });
                Assert.That(narrowed, Is.EqualTo(keys));
                Assert.That(scanned, Is.EqualTo(keys));
            }
            _h.Connection.ForceFullScan = false;
        }

        [Test]
        public async Task 複数の行のIDはbatchで読め1つずつの送り直しにならない()
        {
            //無い行 (404) が混ざっても、$batch の中の応答だけで決まる
            var condition = MultiMatchCondition.Or(new[] { C("c1"), "999999", C("c5"), C("c8") }
                .Select(e => (MatchConditionBase)Value("Id.Value", MatchComparison.Equal, e)).ToArray());
            var before = _h.Connection.BatchFallbackCount;

            Assert.That(await CustomerKeysAsync(condition, new SortCondition { Variable = "Id.Value" }), Is.EqualTo(new[] { "c1", "c5", "c8" }));
            Assert.That(_h.Connection.BatchFallbackCount, Is.EqualTo(before));
        }

        // ---------------------------------------------------------------- 並び・ページ・件数

        [Test]
        public async Task 並びはメモリで付け空の値は昇順で後()
        {
            var id = new SortCondition { Variable = "Id.Value" };
            Assert.That(await CustomerKeysAsync(null, new SortCondition { Variable = "Credit.Value" }, id),
                Is.EqualTo(new[] { "c3", "c2", "c5", "c8", "c1", "c7", "c6", "c4" }));
            Assert.That(await CustomerKeysAsync(null, new SortCondition { Variable = "Credit.Value", IsDescending = true }, id),
                Is.EqualTo(new[] { "c4", "c6", "c7", "c1", "c5", "c8", "c2", "c3" }));
            Assert.That(await CustomerKeysAsync(null, new SortCondition { Variable = "Since.Value" }, id),
                Is.EqualTo(new[] { "c6", "c1", "c5", "c2", "c3", "c8", "c4", "c7" }));
        }

        [Test]
        public async Task 次ページをたどって全部読みページと件数を返す()
        {
            var no = new SortCondition { Variable = "No.Value" };
            var search = new SearchCondition("Many") { LimitCount = 300 };
            search.SortConditions.Add(no);
            //1 回に 60 行ずつ頼む ($top=60)。205 行を全部読むには次ページ (@odata.nextLink) を 3 回たどることになる
            _h.Connection.PageRows = 60;
            var all = await _h.IO.GetListAsync(search, 0);
            _h.Connection.PageRows = SharePointConnection.DefaultPageRows;
            Assert.That(all.Items.Select(e => Field<NumberFieldData>(e, "No")!.Value), Is.EqualTo(Enumerable.Range(0, LiveFixture.ManyCount).Select(e => (decimal?)e)));
            //既定 ($top=2000) なら 1 回で全部
            var once = await _h.IO.GetListAsync(search, 0);
            Assert.That(once.Items.Select(e => Field<NumberFieldData>(e, "No")!.Value), Is.EqualTo(Enumerable.Range(0, LiveFixture.ManyCount).Select(e => (decimal?)e)));
            Assert.That(all.Items.Select(e => Field<TextFieldData>(e, "Title")!.Value).Take(2), Is.EqualTo(new[] { "m000", "m001" }));

            var paged = new SearchCondition("Many") { LimitCount = 50, Condition = Value("No.Value", MatchComparison.NotEqual, 100m) };
            paged.SortConditions.Add(no);
            var page = await _h.IO.GetListAsync(paged, 2);
            Assert.That(page.Items.Select(e => Field<NumberFieldData>(e, "No")!.Value), Is.EqualTo(Enumerable.Range(101, 50).Select(e => (decimal?)e)));
        }

        [Test]
        public void MaxRowsを超える読み出しはエラー()
        {
            var h = new LiveHarness(e => e.MaxRows = 100);
            var e = Assert.ThrowsAsync<M365Exception>(() => h.IO.GetListAsync(new SearchCondition("Many") { LimitCount = 10 }, 0))!;
            Assert.That(e.Message, Does.Contain("MaxRows"));
        }

        // ---------------------------------------------------------------- 結合・一覧をまたぐ条件・集計

        [Test]
        public async Task リンク越しの項目を結合で読み結合先の列で絞り並べる()
        {
            var items = (await _h.ListAsync("Order", null)).ToDictionary(e => OrderKey(Id(e)));
            Assert.That(Field<TextFieldData>(items["o1"], "Customer.Name")?.Value, Is.EqualTo("株式会社アルファ"));
            Assert.That(Field<TextFieldData>(items["o7"], "Customer.Name")?.Value, Is.EqualTo("O'Hara & Co"));
            Assert.That(Field<TextFieldData>(items["o5"], "Customer.Name")?.Value, Is.Null);
            //相手の無い参照
            Assert.That(Field<TextFieldData>(items["o6"], "Customer.Name")?.Value, Is.Null);
            Assert.That(Field<LinkFieldData>(items["o6"], "Customer")!.Value, Is.EqualTo("999999"));
            Assert.That(Field<DateFieldData>(items["o1"], "OrderDate")!.Value, Is.EqualTo(new DateOnly(2026, 11, 1)));
            Assert.That(Field<NumberFieldData>(items["o2"], "Amount")!.Value, Is.EqualTo(2500.5m));

            Assert.That(await OrderKeysAsync(Value("Customer.Name.Value", MatchComparison.Like, "株式会社")), Is.EquivalentTo(new[] { "o1", "o2" }));
            Assert.That(await OrderKeysAsync(Value("Customer.Name.Value", MatchComparison.Equal, null)), Is.EquivalentTo(new[] { "o5", "o6" }));
            //メモリで並べる (文字は序数の順)。同じ名前は行の ID の昇順
            var sorted = await OrderKeysAsync(Value("Amount.Value", MatchComparison.GreaterThanOrEqual, 1000m), new SortCondition { Variable = "Customer.Name.Value" }, new SortCondition { Variable = "Id.Value" });
            Assert.That(sorted, Is.EqualTo(new[] { "o7", "o9", "o4", "o1", "o2" }));
        }

        [Test]
        public async Task 参照の値で探す()
        {
            Assert.That(await OrderKeysAsync(Value("Customer.Value", MatchComparison.Equal, C("c6"))), Is.EquivalentTo(new[] { "o7", "o8" }));
            Assert.That(await OrderKeysAsync(Value("Customer.Value", MatchComparison.In, new List<string> { C("c2"), C("c3") })), Is.EquivalentTo(new[] { "o3", "o4" }));
            Assert.That(await OrderKeysAsync(Value("Customer.Value", MatchComparison.Equal, null)), Is.EquivalentTo(new[] { "o5" }));
        }

        [Test]
        public async Task 一覧をまたぐ条件()
        {
            Assert.That(await CustomerKeysAsync(Value("Orders.Amount.Value", MatchComparison.GreaterThan, 1000m)), Is.EquivalentTo(new[] { "c1", "c3", "c6", "c8" }));
            Assert.That(await CustomerKeysAsync(Not(Value("Orders.Amount.Value", MatchComparison.GreaterThan, 1000m))), Is.EquivalentTo(new[] { "c2", "c4", "c5", "c7" }));
        }

        [Test]
        public async Task 集計はメモリで行う()
        {
            var condition = new AggregateCondition("Order");
            condition.Measures.Add(new AggregateMeasure { Function = AggregateFunction.Count });
            condition.Measures.Add(new AggregateMeasure { Function = AggregateFunction.Sum, Variable = "Amount.Value" });
            var row = (await _h.IO.AggregateAsync(condition)).Rows.Single();

            Assert.That((row.Number(0), row.Number(1)), Is.EqualTo((9m, 131549.5m)));
        }
    }
}
