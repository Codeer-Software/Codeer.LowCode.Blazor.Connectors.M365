using Codeer.LowCode.Blazor.Aggregation;
using Codeer.LowCode.Blazor.Connectors.M365.Server;
using Codeer.LowCode.Blazor.Connectors.M365.Test.Harness;
using Codeer.LowCode.Blazor.DataIO;
using Codeer.LowCode.Blazor.DataIO.Connectors;
using Codeer.LowCode.Blazor.Repository.Data;
using Codeer.LowCode.Blazor.Repository.Match;
using System.Net;
using System.Text.Json.Nodes;
using static Codeer.LowCode.Blazor.Connectors.M365.Test.Harness.TestUtil;

namespace Codeer.LowCode.Blazor.Connectors.M365.Test
{
    /// <summary>
    /// 本体の ModuleDataIO が渡す問い合わせが、Microsoft Graph へのどんな要求になり、どの行が返るかを偽物で確かめる。
    /// SharePoint に渡すのは行の ID とインデックス付きの列の一致だけ。ほかはリストを全部たどってメモリで絞る。
    /// </summary>
    public class ReadTest
    {
        FakeHarness _h = null!;

        [SetUp]
        public void SetUp()
        {
            _h = new FakeHarness();
            _h.Customers.Add(new JsonObject
            {
                ["Title"] = "アルファ", ["Code"] = "K-001", ["Rank"] = "A", ["Credit"] = 10, ["Area"] = 1,
                ["Since"] = "2026-01-14T15:00:00Z", ["LastContact"] = "2026-03-01T01:02:03Z", ["Active"] = true,
                ["Tags"] = new JsonArray("x", "y"), ["Secret"] = "見えない",
            });
            _h.Customers.Add(new JsonObject { ["Title"] = "ベータ", ["Code"] = "K-002", ["Credit"] = 0, ["Area"] = 2, ["Active"] = false });
            _h.Customers.Add(new JsonObject { ["Title"] = "ガンマ", ["Credit"] = 5.5, ["Area"] = 1 });
            //参照の ID は Microsoft Graph が文字で返す
            _h.Orders.Add(new JsonObject { ["Title"] = "注文1", ["CustomerLookupId"] = "1", ["Amount"] = 100, ["OrderDate"] = "2026-02-09T15:00:00Z" });
            _h.Orders.Add(new JsonObject { ["Title"] = "注文2", ["CustomerLookupId"] = "1", ["Amount"] = 50 });
            _h.Orders.Add(new JsonObject { ["Title"] = "注文3", ["CustomerLookupId"] = "2", ["Amount"] = 7 });
            _h.Orders.Add(new JsonObject { ["Title"] = "注文4", ["Amount"] = 1 });
        }

        List<RecordedRequest> CustomerLists => _h.Fake.ListRequests(TestDesign.CustomersListId);
        List<RecordedRequest> CustomerItems => _h.Fake.ItemRequests(TestDesign.CustomersListId);

        static string? Filter(RecordedRequest request) => request.Query.TryGetValue("$filter", out var filter) ? filter : null;

        [Test]
        public async Task 読んだ値の型()
        {
            var item = (await _h.ListAsync("Customer", Value("Id.Value", MatchComparison.Equal, "1"))).Single();

            Assert.That(Id(item), Is.EqualTo("1"));
            Assert.That(Field<TextFieldData>(item, "Name")!.Value, Is.EqualTo("アルファ"));
            Assert.That(Field<NumberFieldData>(item, "Credit")!.Value, Is.EqualTo(10m));
            //日付だけの列はサイトのタイムゾーン (Asia/Tokyo) の暦の日
            Assert.That(Field<DateFieldData>(item, "Since")!.Value, Is.EqualTo(new DateOnly(2026, 1, 15)));
            Assert.That(Field<BooleanFieldData>(item, "Active")!.Value, Is.True);
            //複数選択の列は Microsoft Graph が返した JSON の文字
            Assert.That(Field<TextFieldData>(item, "Tags")!.Value, Is.EqualTo("[\"x\",\"y\"]"));
        }

        [Test]
        public async Task 行のIDの一致は行を1つ読む()
        {
            var items = await _h.ListAsync("Customer", Value("Id.Value", MatchComparison.Equal, "2"));

            Assert.That(items.Select(Id), Is.EqualTo(new[] { "2" }));
            Assert.That(CustomerLists, Is.Empty);
            Assert.That(CustomerItems.Select(e => e.Path), Is.EqualTo(new[] { FakeGraph.ItemsPath(TestDesign.CustomersListId) + "/2" }));
            Assert.That(CustomerItems[0].Query["$expand"], Is.EqualTo("fields"));
        }

        static MatchConditionBase IdAny(params int[] ids)
            => MultiMatchCondition.Or(ids.Select(e => (MatchConditionBase)Value("Id.Value", MatchComparison.Equal, e.ToString())).ToArray());

        [Test]
        public async Task 複数の行のIDはbatchの1つの要求で読み無い行は読み直さない()
        {
            var items = await _h.ListAsync("Customer", IdAny(3, 99, 1), new SortCondition { Variable = "Id.Value" });

            Assert.That(items.Select(Id), Is.EqualTo(new[] { "1", "3" }));
            Assert.That(CustomerLists, Is.Empty);
            var batch = _h.Fake.BatchRequests.Single();
            Assert.That(batch.Method, Is.EqualTo("POST"));
            var requests = batch.Json["requests"]!.AsArray();
            Assert.That(requests.Select(e => e!["method"]!.GetValue<string>()), Is.All.EqualTo("GET"));
            Assert.That(requests.Select(e => e!["id"]!.GetValue<string>()), Is.EqualTo(new[] { "0", "1", "2" }));
            var items_ = "/" + FakeGraph.ItemsPath(TestDesign.CustomersListId) + "/";
            Assert.That(requests.Select(e => e!["url"]!.GetValue<string>()), Is.EqualTo(new[] { items_ + "3?$expand=fields", items_ + "99?$expand=fields", items_ + "1?$expand=fields" }));
            //1 つずつの要求は送らない (無い行 = 404 も)
            Assert.That(CustomerItems.Where(e => !e.IsBatched), Is.Empty);
        }

        [Test]
        public async Task 行のIDが20を超えたらbatchを分ける()
        {
            for (var i = 0; i < 30; i++) _h.Customers.Add(new JsonObject { ["Title"] = "追加" + i });

            var items = await _h.ListAsync("Customer", IdAny(Enumerable.Range(1, 25).ToArray()), new SortCondition { Variable = "Id.Value" });

            Assert.That(items.Select(Id), Is.EqualTo(Enumerable.Range(1, 25).Select(e => e.ToString())));
            Assert.That(_h.Fake.BatchRequests.Select(e => e.Json["requests"]!.AsArray().Count), Is.EqualTo(new[] { 20, 5 }));
            Assert.That(CustomerItems.Where(e => !e.IsBatched), Is.Empty);
        }

        [Test]
        public async Task batchの中で受け付けられなかった要求は1つずつ送り直す()
        {
            var path = FakeGraph.ItemsPath(TestDesign.CustomersListId) + "/2";
            _h.Fake.Override(e => e.IsBatched && e.Path == path, _ => FakeGraph.Error((HttpStatusCode)429, "activityLimitReached", "throttled"));

            var items = await _h.ListAsync("Customer", IdAny(1, 2, 3), new SortCondition { Variable = "Id.Value" });

            Assert.That(items.Select(Id), Is.EqualTo(new[] { "1", "2", "3" }));
            Assert.That(_h.Fake.BatchRequests, Has.Count.EqualTo(1));
            Assert.That(CustomerItems.Where(e => !e.IsBatched).Select(e => e.Path), Is.EqualTo(new[] { path }));
            Assert.That(_h.Connection.BatchFallbackCount, Is.EqualTo(1));
        }

        [Test]
        public void batchの中の要求が1つずつ送り直しても失敗すれば例外()
        {
            var path = FakeGraph.ItemsPath(TestDesign.CustomersListId) + "/2";
            _h.Fake.Override(e => e.Path == path, _ => FakeGraph.Error(HttpStatusCode.Forbidden, "accessDenied", "Access denied"), 2);

            var e = Assert.ThrowsAsync<M365Exception>(() => _h.ListAsync("Customer", IdAny(1, 2, 3)))!;
            Assert.That(e.Kind, Is.EqualTo(M365ErrorKind.Forbidden));
        }

        [Test]
        public async Task 無い行のIDは0行()
        {
            Assert.That(await _h.ListAsync("Customer", Value("Id.Value", MatchComparison.Equal, "99")), Is.Empty);
        }

        [Test]
        public async Task インデックス付きの文字の一致はfilterで絞る()
        {
            var items = await _h.ListAsync("Customer", Value("Code.Value", MatchComparison.Equal, "K-001"));

            Assert.That(items.Select(Id), Is.EqualTo(new[] { "1" }));
            Assert.That(CustomerLists.Select(Filter), Is.EqualTo(new[] { "fields/Code eq 'K-001'" }));
            Assert.That(CustomerItems, Is.Empty);
        }

        [Test]
        public async Task 文字の一致は大文字小文字を区別する()
        {
            //SharePoint は区別せずに返すので、読んだ行をメモリで絞り直す
            Assert.That(await _h.ListAsync("Customer", Value("Code.Value", MatchComparison.Equal, "k-001")), Is.Empty);
            Assert.That(CustomerLists.Select(Filter), Is.EqualTo(new[] { "fields/Code eq 'k-001'" }));
        }

        [Test]
        public async Task filterの文字の引用符は重ねる()
        {
            await _h.ListAsync("Customer", Value("Code.Value", MatchComparison.Equal, "O'Brien"));
            Assert.That(CustomerLists.Select(Filter), Is.EqualTo(new[] { "fields/Code eq 'O''Brien'" }));
        }

        [Test]
        public async Task インデックス付きの数値の一致はfilterで絞る()
        {
            var items = await _h.ListAsync("Customer", Value("Area.Value", MatchComparison.Equal, 1m));

            Assert.That(items.Select(Id), Is.EquivalentTo(new[] { "1", "3" }));
            Assert.That(CustomerLists.Select(Filter), Is.EqualTo(new[] { "fields/Area eq 1" }));
        }

        [Test]
        public async Task インデックスの無い列の条件は全部読んでメモリで絞る()
        {
            var items = await _h.ListAsync("Customer", Value("Credit.Value", MatchComparison.GreaterThanOrEqual, 5.5m));

            Assert.That(items.Select(Id), Is.EquivalentTo(new[] { "1", "3" }));
            Assert.That(CustomerLists.Select(Filter), Is.EqualTo(new string?[] { null }));
        }

        [Test]
        public async Task andの中のインデックス付きの一致だけ渡し残りはメモリ()
        {
            var items = await _h.ListAsync("Customer", MultiMatchCondition.And(
                Value("Credit.Value", MatchComparison.GreaterThan, 1m),
                Value("Area.Value", MatchComparison.Equal, 1m),
                Value("Name.Value", MatchComparison.Like, "ガン")));

            Assert.That(items.Select(Id), Is.EqualTo(new[] { "3" }));
            Assert.That(CustomerLists.Select(Filter), Is.EqualTo(new[] { "fields/Area eq 1" }));
        }

        [Test]
        public async Task 別の列のorと文字の範囲と否定は渡さない()
        {
            var or = await _h.ListAsync("Customer", MultiMatchCondition.Or(Value("Code.Value", MatchComparison.Equal, "K-001"), Value("Area.Value", MatchComparison.Equal, 2m)));
            //文字の順は SharePoint とメモリ (序数) で違うので、文字の範囲は渡さない
            var range = await _h.ListAsync("Customer", Value("Code.Value", MatchComparison.GreaterThan, "K-001"));
            //3 値の論理: Code が空の行は not (= 'K-001') に合わない
            var not = await _h.ListAsync("Customer", Not(Value("Code.Value", MatchComparison.Equal, "K-001")));

            Assert.That(or.Select(Id), Is.EquivalentTo(new[] { "1", "2" }));
            Assert.That(range.Select(Id), Is.EqualTo(new[] { "2" }));
            Assert.That(not.Select(Id), Is.EqualTo(new[] { "2" }));
            Assert.That(CustomerLists.Select(Filter), Is.EqualTo(new string?[] { null, null, null }));
        }

        [Test]
        public async Task 同じ列の値のどれかはorでつないで渡す()
        {
            var codes = await _h.ListAsync("Customer", MultiMatchCondition.Or(Value("Code.Value", MatchComparison.Equal, "K-001"), Value("Code.Value", MatchComparison.Equal, "k-002"), Value("Code.Value", MatchComparison.Equal, "K-001")));
            //複数の親に属する子の行
            var orders = await _h.ListAsync("Order", MultiMatchCondition.Or(Value("Customer.Value", MatchComparison.Equal, "2"), Value("Customer.Value", MatchComparison.Equal, "9"), Value("Customer.Value", MatchComparison.Equal, "1")), new SortCondition { Variable = "Id.Value" });

            //文字の一致はメモリで大文字・小文字を区別する (SharePoint は区別せずに広く返す)
            Assert.That(codes.Select(Id), Is.EqualTo(new[] { "1" }));
            Assert.That(orders.Select(Id), Is.EqualTo(new[] { "1", "2", "3" }));
            Assert.That(CustomerLists.Select(Filter), Is.EqualTo(new[] { "fields/Code eq 'K-001' or fields/Code eq 'k-002'" }));
            Assert.That(_h.Fake.ListRequests(TestDesign.OrdersListId).Select(Filter), Is.EqualTo(new[] { "fields/CustomerLookupId eq '2' or fields/CustomerLookupId eq '9' or fields/CustomerLookupId eq '1'" }));
        }

        [Test]
        public async Task 値のどれかが20を超えるか書けない値があれば渡さない()
        {
            var many = await _h.ListAsync("Order", MultiMatchCondition.Or(Enumerable.Range(1, 21).Select(e => (MatchConditionBase)Value("Customer.Value", MatchComparison.Equal, e.ToString())).ToArray()));
            var invalid = await _h.ListAsync("Order", MultiMatchCondition.Or(Value("Customer.Value", MatchComparison.Equal, "1"), Value("Customer.Value", MatchComparison.Equal, "1.5")));

            Assert.That(many.Select(Id), Is.EquivalentTo(new[] { "1", "2", "3" }));
            Assert.That(invalid.Select(Id), Is.EquivalentTo(new[] { "1", "2" }));
            Assert.That(_h.Fake.ListRequests(TestDesign.OrdersListId).Select(Filter), Is.EqualTo(new string?[] { null, null }));
        }

        void Index(string column)
            => _h.Fake.Lists[TestDesign.CustomersListId].Columns.Single(e => e!["name"]!.GetValue<string>() == column)!["indexed"] = true;

        [Test]
        public async Task インデックス付きの数値の範囲はfilterで絞り同じ列の比較はandでつなぐ()
        {
            var greater = await _h.ListAsync("Customer", Value("Area.Value", MatchComparison.GreaterThan, 1m));
            //インデックスの無い列 (Credit) の比較は渡さない
            var between = await _h.ListAsync("Customer", MultiMatchCondition.And(
                Value("Area.Value", MatchComparison.GreaterThanOrEqual, 1m), Value("Credit.Value", MatchComparison.LessThan, 10m), Value("Area.Value", MatchComparison.LessThanOrEqual, 1.5m)));

            Assert.That(greater.Select(Id), Is.EqualTo(new[] { "2" }));
            Assert.That(between.Select(Id), Is.EqualTo(new[] { "3" }));
            Assert.That(CustomerLists.Select(Filter), Is.EqualTo(new[] { "fields/Area ge 1", "fields/Area ge 1 and fields/Area le 1.5" }));
        }

        [Test]
        public async Task 数値のより大きいとより小さいは境界を含む比較に広げて渡しメモリで絞り直す()
        {
            //SharePoint の数値は倍精度で、境界が丸められると「より大きい」「より小さい」が合う行を落とすことがある。境界の行 (Area = 1・2) は SharePoint から返り、メモリで落ちる
            var greater = await _h.ListAsync("Customer", Value("Area.Value", MatchComparison.GreaterThan, 1m));
            var less = await _h.ListAsync("Customer", Value("Area.Value", MatchComparison.LessThan, 2m));
            var between = await _h.ListAsync("Customer", MultiMatchCondition.And(Value("Area.Value", MatchComparison.GreaterThan, 1m), Value("Area.Value", MatchComparison.LessThan, 2m)));

            Assert.That(greater.Select(Id), Is.EqualTo(new[] { "2" }));
            Assert.That(less.Select(Id), Is.EquivalentTo(new[] { "1", "3" }));
            Assert.That(between, Is.Empty);
            Assert.That(CustomerLists.Select(Filter), Is.EqualTo(new[] { "fields/Area ge 1", "fields/Area le 2", "fields/Area ge 1 and fields/Area le 2" }));
        }

        [Test]
        public async Task インデックス付きの日時の一致と範囲はfilterで絞る()
        {
            Index("LastContact");
            var at = new DateTime(2026, 3, 1, 1, 2, 3, DateTimeKind.Utc);

            var equal = await _h.ListAsync("Customer", Value("LastContact.Value", MatchComparison.Equal, at));
            var before = await _h.ListAsync("Customer", Value("LastContact.Value", MatchComparison.LessThan, at));
            //秒未満のある値は渡さない (SharePoint の日時は秒まで)
            var fraction = await _h.ListAsync("Customer", Value("LastContact.Value", MatchComparison.LessThan, at.AddMilliseconds(500)));

            Assert.That(equal.Select(Id), Is.EqualTo(new[] { "1" }));
            Assert.That(before, Is.Empty);
            Assert.That(fraction.Select(Id), Is.EqualTo(new[] { "1" }));
            Assert.That(CustomerLists.Select(Filter), Is.EqualTo(new[] { "fields/LastContact eq '2026-03-01T01:02:03Z'", "fields/LastContact lt '2026-03-01T01:02:03Z'", null }));
        }

        [Test]
        public async Task インデックス付きの日付だけの列は境界を1日広げて渡しメモリで絞り直す()
        {
            Index("Since");
            //行 1 の Since は 2026-01-15 (サイトのタイムゾーン = Asia/Tokyo の 0 時 = 2026-01-14T15:00:00Z)
            var day = new DateOnly(2026, 1, 15);

            var equal = await _h.ListAsync("Customer", Value("Since.Value", MatchComparison.Equal, day));
            var after = await _h.ListAsync("Customer", Value("Since.Value", MatchComparison.GreaterThan, day));
            var until = await _h.ListAsync("Customer", Value("Since.Value", MatchComparison.LessThanOrEqual, day));

            Assert.That(equal.Select(Id), Is.EqualTo(new[] { "1" }));
            Assert.That(after, Is.Empty);
            Assert.That(until.Select(Id), Is.EqualTo(new[] { "1" }));
            Assert.That(CustomerLists.Select(Filter), Is.EqualTo(new[]
            {
                "fields/Since ge '2026-01-13T15:00:00Z' and fields/Since le '2026-01-15T15:00:00Z'",
                "fields/Since ge '2026-01-13T15:00:00Z'",
                "fields/Since le '2026-01-15T15:00:00Z'",
            }));
        }

        [Test]
        public async Task 一致があれば一致を渡し範囲は渡さない()
        {
            var items = await _h.ListAsync("Customer", MultiMatchCondition.And(Value("Area.Value", MatchComparison.GreaterThan, 0m), Value("Code.Value", MatchComparison.Equal, "K-002")));

            Assert.That(items.Select(Id), Is.EqualTo(new[] { "2" }));
            Assert.That(CustomerLists.Select(Filter), Is.EqualTo(new[] { "fields/Code eq 'K-002'" }));
        }

        [Test]
        public async Task 空の値の条件()
        {
            var empty = await _h.ListAsync("Customer", Value("Code.Value", MatchComparison.Equal, null));
            Assert.That(empty.Select(Id), Is.EqualTo(new[] { "3" }));
        }

        [Test]
        public async Task 並びはメモリで付ける()
        {
            var items = await _h.ListAsync("Customer", null, new SortCondition { Variable = "Credit.Value" });
            Assert.That(items.Select(Id), Is.EqualTo(new[] { "2", "3", "1" }));
            //空の値は昇順で後・降順で先 (いつも手元で並べるコネクターの本体との約束)
            var ascending = await _h.ListAsync("Customer", null, new SortCondition { Variable = "Code.Value" });
            var descending = await _h.ListAsync("Customer", null, new SortCondition { Variable = "Code.Value", IsDescending = true });
            Assert.That(ascending.Select(Id), Is.EqualTo(new[] { "1", "2", "3" }));
            Assert.That(descending.Select(Id), Is.EqualTo(new[] { "3", "2", "1" }));
            Assert.That(CustomerLists.All(e => !e.Query.ContainsKey("$orderby")), Is.True);
        }

        [Test]
        public async Task 次ページをたどって全部読む()
        {
            for (var i = 0; i < 450; i++) _h.Many.Add(new JsonObject { ["Title"] = "M" + i, ["No"] = i });

            var result = await _h.Connector.SelectAsync(new ConnectorSelectQuery
            {
                Source = new ConnectorRowSource { TableName = "Many" },
                Columns = { new ConnectorColumnRef { Name = "id" } },
                IncludeTotalCount = true,
            });

            Assert.That(result.Rows, Has.Count.EqualTo(450));
            Assert.That(result.TotalCount, Is.EqualTo(450));
            var requests = _h.Fake.ListRequests(TestDesign.ManyListId);
            Assert.That(requests.Select(e => e.Query.GetValueOrDefault("$skiptoken")), Is.EqualTo(new[] { null, "200", "400" }));
            //1 回で受け取る行数を既定 (200) より多く頼む (偽物は 200 行ずつしか返さない)
            Assert.That(requests[0].Query["$top"], Is.EqualTo("2000"));
        }

        [Test]
        public async Task 一覧は2000行ずつ読む()
        {
            _h.Fake.PageSize = 5000;
            for (var i = 0; i < 4100; i++) _h.Many.Add(new JsonObject { ["Title"] = "M" + i });

            var result = await _h.Connector.SelectAsync(new ConnectorSelectQuery
            {
                Source = new ConnectorRowSource { TableName = "Many" },
                Columns = { new ConnectorColumnRef { Name = "id" } },
            });

            Assert.That(result.Rows, Has.Count.EqualTo(4100));
            Assert.That(_h.Fake.ListRequests(TestDesign.ManyListId).Select(e => e.Query.GetValueOrDefault("$skiptoken")), Is.EqualTo(new[] { null, "2000", "4000" }));
        }

        [Test]
        public void 読む行がMaxRowsを超えたら例外()
        {
            var h = new FakeHarness(e => e.MaxRows = 100);
            for (var i = 0; i < 101; i++) h.Many.Add(new JsonObject { ["Title"] = "M" + i });

            var e = Assert.ThrowsAsync<M365Exception>(() => h.Connector.SelectAsync(new ConnectorSelectQuery
            {
                Source = new ConnectorRowSource { TableName = "Many" },
                Columns = { new ConnectorColumnRef { Name = "id" } },
                Limit = 10,
            }))!;
            Assert.That(e.Kind, Is.EqualTo(M365ErrorKind.InvalidRequest));
            Assert.That(e.Message, Does.Contain("MaxRows"));
            //MaxRows を超えたと分かる行数までしか頼まない
            Assert.That(h.Fake.ListRequests(TestDesign.ManyListId).Single().Query["$top"], Is.EqualTo("101"));
        }

        [Test]
        public async Task リンク越しの項目は相手の行をIDで読んで結ぶ()
        {
            var items = await _h.ListAsync("Order", null, new SortCondition { Variable = "Id.Value" });

            Assert.That(items.Select(e => Field<TextFieldData>(e, "Customer.Name")?.Value), Is.EqualTo(new[] { "アルファ", "アルファ", "ベータ", null }));
            Assert.That(CustomerLists, Is.Empty);
            Assert.That(CustomerItems.Select(e => e.Path.Split('/').Last()), Is.EquivalentTo(new[] { "1", "2" }));
        }

        [Test]
        public async Task インデックス付きの参照の列のIDの一致はfilterで絞る()
        {
            var items = await _h.ListAsync("Order", Value("Customer.Value", MatchComparison.Equal, "1"));

            Assert.That(items.Select(Id), Is.EquivalentTo(new[] { "1", "2" }));
            Assert.That(_h.Fake.ListRequests(TestDesign.OrdersListId).Select(Filter), Is.EqualTo(new[] { "fields/CustomerLookupId eq '1'" }));
        }

        [Test]
        public async Task 行のIDとして表せない参照のIDは渡さずメモリで絞る()
        {
            foreach (var value in new[] { "1.5", "0", "-1" })
            {
                _h.Fake.Requests.Clear();
                var items = await _h.ListAsync("Order", Value("Customer.Value", MatchComparison.Equal, value));

                Assert.That(items, Is.Empty);
                Assert.That(_h.Fake.ListRequests(TestDesign.OrdersListId).Select(Filter), Is.EqualTo(new string?[] { null }));
            }
        }

        [Test]
        public async Task 一覧の項目での条件()
        {
            //金額が 100 以上の注文を持つ顧客
            var items = await _h.ListAsync("Customer", Value("Orders.Amount.Value", MatchComparison.GreaterThanOrEqual, 100m));
            Assert.That(items.Select(Id), Is.EqualTo(new[] { "1" }));
        }

        [Test]
        public async Task 集計はメモリで行う()
        {
            var condition = new AggregateCondition("Order");
            condition.Measures.Add(new AggregateMeasure { Function = AggregateFunction.Count });
            condition.Measures.Add(new AggregateMeasure { Function = AggregateFunction.Sum, Variable = "Amount.Value" });
            var row = (await _h.IO.AggregateAsync(condition)).Rows.Single();

            Assert.That((row.Number(0), row.Number(1)), Is.EqualTo((4m, 158m)));
        }

        [Test]
        public void 日付だけの列があるのにTimeZoneが無ければ例外()
        {
            var h = new FakeHarness(e => e.TimeZone = string.Empty);
            h.Customers.Add(new JsonObject { ["Title"] = "x", ["Since"] = "2026-01-14T15:00:00Z" });

            var e = Assert.ThrowsAsync<M365Exception>(() => h.Connector.SelectAsync(new ConnectorSelectQuery
            {
                Source = new ConnectorRowSource { TableName = "Customers" },
                Columns = { new ConnectorColumnRef { Name = "Since" } },
            }))!;
            Assert.That(e.Message, Does.Contain("TimeZone"));
        }

        [Test]
        public void 読めない値は例外()
        {
            _h.Customers.Add(new JsonObject { ["Title"] = "x", ["Credit"] = "abc" });
            var e = Assert.ThrowsAsync<M365Exception>(() => _h.Connector.SelectAsync(new ConnectorSelectQuery
            {
                Source = new ConnectorRowSource { TableName = "Customers" },
                Columns = { new ConnectorColumnRef { Name = "Credit" } },
            }))!;
            Assert.That(e.Message, Does.Contain("Credit"));
        }

        [Test]
        public async Task 条件を渡す道と全部たどる道で結果が同じ()
        {
            var conditions = new MatchConditionBase[]
            {
                Value("Id.Value", MatchComparison.Equal, "3"),
                Value("Code.Value", MatchComparison.Equal, "K-002"),
                Value("Area.Value", MatchComparison.Equal, 1m),
                MultiMatchCondition.And(Value("Area.Value", MatchComparison.Equal, 1m), Value("Credit.Value", MatchComparison.LessThan, 10m)),
                MultiMatchCondition.Or(Value("Id.Value", MatchComparison.Equal, "1"), Value("Id.Value", MatchComparison.Equal, "2")),
            };
            foreach (var condition in conditions)
            {
                _h.Connection.ForceFullScan = false;
                var narrowed = (await _h.ListAsync("Customer", condition)).Select(Id).ToList();
                _h.Connection.ForceFullScan = true;
                var scanned = (await _h.ListAsync("Customer", condition)).Select(Id).ToList();
                Assert.That(narrowed, Is.EqualTo(scanned));
                Assert.That(narrowed, Is.Not.Empty);
            }
        }
    }
}
