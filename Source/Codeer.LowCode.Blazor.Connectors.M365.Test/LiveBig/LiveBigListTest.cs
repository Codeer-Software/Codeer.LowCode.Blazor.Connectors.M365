using Codeer.LowCode.Blazor.Connectors.M365.Server;
using Codeer.LowCode.Blazor.Connectors.M365.Test.Live;
using Codeer.LowCode.Blazor.DataIO;
using Codeer.LowCode.Blazor.DataIO.Connectors;
using Codeer.LowCode.Blazor.Repository.Match;
using System.Globalization;
using System.Text.Json.Nodes;
using static Codeer.LowCode.Blazor.Connectors.M365.Test.Harness.TestUtil;

//LiveFixture の準備 (Customers / Orders / Many に少数の行を入れる) を通らないように、名前空間を分ける
namespace Codeer.LowCode.Blazor.Connectors.M365.Test.LiveBig
{
    /// <summary>
    /// 実物の SharePoint の 5,000 行を超えるリスト (リスト ビューのしきい値を超える) を、コネクターで読む。
    /// 検証用の Customers に 5,100 行を入れ (7 分ほど)、最後に消す。全体で 15〜20 分かかるので、名指ししたときだけ流す:
    /// <c>dotnet test ... --filter "FullyQualifiedName~.LiveBig"</c>。流している間は Live/ のテストを流せない (Customers が空でないと失敗する)。
    /// Customers に最初から行があれば、消さずに失敗する。
    /// </summary>
    [Explicit("5,100 行を入れて消すので 15〜20 分かかる。名指しで流す (--filter \"FullyQualifiedName~.LiveBig\")")]
    [NonParallelizable]
    public class LiveBigListTest
    {
        const int RowCount = 5100;
        //しきい値 (5,000) を超える行を全部読める上限
        const int MaxRows = 10000;

        static bool _seeded;
        LiveHarness _h = null!;

        [OneTimeSetUp]
        public async Task SetUpAsync()
        {
            await LiveFixture.ConnectAsync();
            var existing = await LiveFixture.GetItemIdsAsync("Customers");
            if (existing.Count != 0) throw new InvalidOperationException($"The list 'Customers' already has {existing.Count} rows. This test needs an empty list.");

            _seeded = true;
            var path = "/" + LiveFixture.ItemsPath("Customers");
            var requests = new List<JsonObject>();
            for (var i = 1; i <= RowCount; i++)
            {
                var fields = new JsonObject
                {
                    ["Title"] = "big-" + i.ToString(CultureInfo.InvariantCulture),
                    //50 通り (1 つの値に 102 行)
                    ["Code"] = "B-" + (i % 50).ToString("00", CultureInfo.InvariantCulture),
                    ["Credit"] = i,
                    //1 分ずつ違う時刻
                    ["LastContact"] = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMinutes(i).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
                };
                //100 行に 1 つは Area・Since を空にする。Area は 1..99 (1 つの値に 51 行)、Since は 300 通りの日 (1 日に 17 行)
                if (i % 100 != 0)
                {
                    fields["Area"] = i % 100;
                    fields["Since"] = new DateOnly(2026, 1, 1).AddDays(i % 300).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                }
                requests.Add(new JsonObject { ["method"] = "POST", ["url"] = path, ["body"] = new JsonObject { ["fields"] = fields } });
            }
            await LiveFixture.BatchAsync(requests, 201);
            TestContext.Progress.WriteLine("$batch の中で受け付けられなかった要求 (status: 件数): " + Rejections());
        }

        [OneTimeTearDown]
        public async Task TearDownAsync()
        {
            if (_seeded)
            {
                await LiveFixture.DeleteItemsAsync("Customers", await LiveFixture.GetItemIdsAsync("Customers"));
                TestContext.Progress.WriteLine("$batch の中で受け付けられなかった要求 (status: 件数。削除を含む): " + Rejections());
            }
            LiveFixture.Disconnect();
        }

        static string Rejections()
            => LiveFixture.BatchRejections.Count == 0 ? "なし" : string.Join(", ", LiveFixture.BatchRejections.OrderBy(e => e.Key).Select(e => $"{e.Key}: {e.Value}"));

        [SetUp]
        public void SetUp() => _h = new LiveHarness(e => e.MaxRows = MaxRows);

        async Task<int> CountAsync(LiveHarness h, MatchConditionBase? condition)
        {
            var search = new SearchCondition("Customer") { Condition = condition, LimitCount = MaxRows };
            return (await h.IO.GetListAsync(search, 0)).Items.Count;
        }

        [Test]
        public async Task しきい値を超えるリストを全部読める()
        {
            //2,000 行ずつ 3 回 (次ページをたどる)
            var result = await _h.Connector.SelectAsync(new ConnectorSelectQuery
            {
                Source = new ConnectorRowSource { TableName = "Customers" },
                Columns = { new ConnectorColumnRef { Name = "id" } },
                IncludeTotalCount = true,
            });

            Assert.That(result.Rows, Has.Count.EqualTo(RowCount));
            Assert.That(result.TotalCount, Is.EqualTo(RowCount));
            Assert.That(result.Rows.Select(e => e[0]).Distinct().Count(), Is.EqualTo(RowCount), "同じ行を 2 度読んでいない");
        }

        [Test]
        public void 既定のMaxRowsでは全部読む問い合わせは例外()
        {
            var h = new LiveHarness();
            var e = Assert.ThrowsAsync<M365Exception>(() => CountAsync(h, null))!;
            Assert.That(e.Message, Does.Contain("MaxRows"));
        }

        [Test]
        public async Task 既定のMaxRowsでもインデックス付きの列で絞れば読める()
        {
            var h = new LiveHarness();
            Assert.That(await CountAsync(h, Value("Code.Value", MatchComparison.Equal, "B-07")), Is.EqualTo(102));
            Assert.That(await CountAsync(h, MultiMatchCondition.And(Value("Area.Value", MatchComparison.GreaterThanOrEqual, 10m), Value("Area.Value", MatchComparison.LessThan, 12m))), Is.EqualTo(102));
        }

        [Test]
        public async Task 条件を渡す道と全部たどる道で結果が同じ()
        {
            var cases = new (MatchConditionBase Condition, int Count)[]
            {
                (Value("Code.Value", MatchComparison.Equal, "B-07"), 102),
                (MultiMatchCondition.Or(Value("Code.Value", MatchComparison.Equal, "B-07"), Value("Code.Value", MatchComparison.Equal, "B-08"), Value("Code.Value", MatchComparison.Equal, "B-49")), 306),
                (Value("Area.Value", MatchComparison.Equal, 7m), 51),
                (MultiMatchCondition.And(Value("Area.Value", MatchComparison.GreaterThanOrEqual, 10m), Value("Area.Value", MatchComparison.LessThan, 12m)), 102),
                //結果が 2,000 行を超える絞り込み (次ページをたどる)。Area の無い行は入らない
                (Value("Area.Value", MatchComparison.LessThan, 50m), 2499),
                //日付だけの列 (境界を 1 日広げて渡り、メモリで絞り直す): 3 日分
                (MultiMatchCondition.And(Value("Since.Value", MatchComparison.GreaterThanOrEqual, new DateOnly(2026, 2, 1)), Value("Since.Value", MatchComparison.LessThanOrEqual, new DateOnly(2026, 2, 3))), 51),
                (Value("Since.Value", MatchComparison.Equal, new DateOnly(2026, 2, 1)), 17),
                //日時の列: 1 時間分
                (MultiMatchCondition.And(Value("LastContact.Value", MatchComparison.GreaterThanOrEqual, new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc)),
                    Value("LastContact.Value", MatchComparison.LessThan, new DateTime(2026, 1, 2, 1, 0, 0, DateTimeKind.Utc))), 60),
                //インデックスの無い列だけの条件は全部読んでメモリで絞る
                (Value("Credit.Value", MatchComparison.Equal, 77m), 1),
            };
            foreach (var (condition, count) in cases)
            {
                _h.Connection.ForceFullScan = false;
                Assert.That(await CountAsync(_h, condition), Is.EqualTo(count));
            }
            //全部たどる道は時間がかかるので、まとめて後で比べる
            _h.Connection.ForceFullScan = true;
            foreach (var (condition, count) in cases)
            {
                Assert.That(await CountAsync(_h, condition), Is.EqualTo(count));
            }
            _h.Connection.ForceFullScan = false;
        }
    }
}
