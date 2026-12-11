using Codeer.LowCode.Blazor.Connectors.M365.Server;
using Codeer.LowCode.Blazor.Connectors.M365.Test.Harness;
using Codeer.LowCode.Blazor.DataIO;
using Codeer.LowCode.Blazor.DesignLogic;
using Codeer.LowCode.Blazor.Repository;
using Codeer.LowCode.Blazor.Repository.Data;
using Codeer.LowCode.Blazor.Repository.Match;
using Codeer.LowCode.Blazor.SystemSettings;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;

namespace Codeer.LowCode.Blazor.Connectors.M365.Test.Live
{
    /// <summary>
    /// 実物の SharePoint を相手にしたテストの準備と後片付け。この名前空間のテストの前に、検証用のサイトのリスト Customers / Orders / Many に行を入れ、最後に消す。
    /// リストそのものは画面で作っておく (Docs/TestEnvironment.md の 3.7。列は <see cref="TestDesign"/> の偽物のリストと同じ)。
    /// 接続先は環境変数 ConnectionStrings__SharePoint (コネクターの接続文字列の全体)。無ければこの名前空間のテストは Ignore。
    /// 3 つのリストに最初から行があれば、消さずに失敗する (検証用でないリストの行を消さないため)。
    /// 前の実行が途中で止まって行が残ったときだけ、環境変数 M365Test__ClearLists=1 で先に全部消す。
    /// 接続文字列・トークン・ID はどこにも書き出さない。
    /// </summary>
    [SetUpFixture]
    public class LiveFixture
    {
        const string ConnectionStringVariable = "ConnectionStrings__SharePoint";
        const string ClearListsVariable = "M365Test__ClearLists";
        const string GraphRoot = "https://graph.microsoft.com/v1.0/";
        static readonly string[] Tables = { "Customers", "Orders", "Many" };

        static string _connectionString = string.Empty;
        static string _token = string.Empty;
        //ConnectAsync で作り、Disconnect か TearDownAsync で破棄する (LiveBig からも使うので、作る所が OneTimeSetUp の外にある)
#pragma warning disable NUnit1032
        static HttpClient? _http;
#pragma warning restore NUnit1032
        static bool _seeded;

        /// <summary>入れた顧客 (キー c1..c8 → 行の ID)。</summary>
        public static Dictionary<string, long> Customers { get; } = new();
        /// <summary>入れた注文 (o1..o9 → 行の ID)。</summary>
        public static Dictionary<string, long> Orders { get; } = new();

        public const int ManyCount = 205;

        /// <summary>
        /// 接続文字列を環境変数から読み、準備用のトークンを取る (行は入れない)。環境変数が無ければ Ignore。
        /// LiveFixture の準備 (行を入れる) を通らないテスト (LiveBig) も、これを呼べばこのクラスの部品を使える。
        /// </summary>
        internal static async Task ConnectAsync()
        {
            _connectionString = Environment.GetEnvironmentVariable(ConnectionStringVariable) ?? string.Empty;
            if (string.IsNullOrWhiteSpace(_connectionString)) Assert.Ignore($"{ConnectionStringVariable} is not set. The tests against a real SharePoint are skipped.");

            var settings = CreateSettings();
            settings.Validate();
            var missing = Tables.Where(e => !settings.Lists.ContainsKey(e)).ToList();
            if (missing.Count != 0) throw new InvalidOperationException($"{ConnectionStringVariable}: Lists must contain {string.Join(", ", missing)} (Docs/TestEnvironment.md 3.7).");
            if (string.IsNullOrEmpty(settings.ClientSecret)) throw new InvalidOperationException("The live tests prepare rows with a client secret. A connection string with a certificate is not supported here.");

            _http?.Dispose();
            _http = new HttpClient { Timeout = TimeSpan.FromSeconds(100) };
            _token = await GetTokenAsync(settings);
        }

        internal static void Disconnect()
        {
            _http?.Dispose();
            _http = null;
        }

        /// <summary>$batch の中で受け付けられず 1 つずつ送り直した要求の、$batch の中での status → 件数 (応答に無かったものは 0)。</summary>
        internal static Dictionary<int, int> BatchRejections { get; } = new();

        [OneTimeSetUp]
        public async Task SetUpAsync()
        {
            await ConnectAsync();

            var clear = Environment.GetEnvironmentVariable(ClearListsVariable) == "1";
            foreach (var table in Tables)
            {
                var ids = await GetItemIdsAsync(table);
                if (ids.Count == 0) continue;
                if (!clear) throw new InvalidOperationException($"The list '{table}' already has {ids.Count} rows. The live tests need empty lists. If the rows are left over from an earlier run, set {ClearListsVariable}=1 to delete them first.");
                await DeleteItemsAsync(table, ids);
            }

            //ここから先は、3 つのリストにあるのはこのテストが入れた行だけ
            _seeded = true;
            await SeedAsync();
        }

        [OneTimeTearDown]
        public async Task TearDownAsync()
        {
            if (_http == null) return;
            if (_seeded)
            {
                foreach (var table in Tables)
                {
                    try
                    {
                        await DeleteItemsAsync(table, await GetItemIdsAsync(table));
                    }
                    catch (Exception e)
                    {
                        TestContext.Progress.WriteLine($"Could not delete the rows of the list '{table}': {e.Message}");
                    }
                }
            }
            _http.Dispose();
            _http = null;
        }

        /// <summary>このテストの接続の設定 (表: Customers / Orders / Many)。データソース名は偽物のテストと同じ "SP"。</summary>
        internal static SharePointConnectionSettings CreateSettings(Action<SharePointConnectionSettings>? edit = null)
        {
            var settings = SharePointConnectionSettings.FromDataSource(new DataSource { Name = TestDesign.DataSourceName, DataSourceType = DataSourceType.Connector, ConnectionString = _connectionString })
                ?? throw new InvalidOperationException($"{ConnectionStringVariable} is not a SharePoint connection string (Provider=SharePoint;...).");
            edit?.Invoke(settings);
            return settings;
        }

        /// <summary>サイトの地域の設定のタイムゾーン (接続文字列の TimeZone)。</summary>
        public static TimeZoneInfo TimeZone => TimeZoneInfo.FindSystemTimeZoneById(CreateSettings().TimeZone);

        /// <summary>日付だけの列に入っているはずの文字 (その日の 0 時を UTC にした時刻)。</summary>
        public static string DateOnlyText(DateOnly date)
            => TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(TimeOnly.MinValue), TimeZone).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

        // ---------------------------------------------------------------- Microsoft Graph を直接呼ぶ (準備・確かめ用。コネクターを通さない)

        static async Task<string> GetTokenAsync(SharePointConnectionSettings settings)
        {
            using var content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["client_id"] = settings.ClientId,
                ["client_secret"] = settings.ClientSecret,
                ["scope"] = "https://graph.microsoft.com/.default",
                ["grant_type"] = "client_credentials",
            });
            using var response = await _http!.PostAsync($"https://login.microsoftonline.com/{Uri.EscapeDataString(settings.TenantId)}/oauth2/v2.0/token", content);
            //応答の本文は出さない (失敗の文言にも資格情報は入らないが、念のため)
            if (!response.IsSuccessStatusCode) throw new InvalidOperationException($"Could not get a token: HTTP {(int)response.StatusCode}");
            return JsonNode.Parse(await response.Content.ReadAsStringAsync())!["access_token"]!.GetValue<string>();
        }

        internal static string ItemsPath(string table)
        {
            var settings = CreateSettings();
            return $"sites/{settings.SiteId}/lists/{settings.Lists[table]}/items";
        }

        static async Task<(int Status, JsonObject? Json)> SendAsync(HttpMethod method, string url, JsonNode? body = null)
        {
            for (var attempt = 0; ; attempt++)
            {
                using var request = new HttpRequestMessage(method, url.StartsWith("https://", StringComparison.Ordinal) ? url : GraphRoot + url);
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _token);
                if (body != null) request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
                using var response = await _http!.SendAsync(request);
                var status = (int)response.StatusCode;
                if ((status == 429 || status == 503) && attempt < 5)
                {
                    await Task.Delay(response.Headers.RetryAfter?.Delta ?? TimeSpan.FromSeconds(5));
                    continue;
                }
                var text = await response.Content.ReadAsStringAsync();
                return (status, text.Length == 0 ? null : JsonNode.Parse(text) as JsonObject);
            }
        }

        static InvalidOperationException Failed(string what, int status, JsonObject? json)
            => new($"{what}: HTTP {status} {json?["error"]?["code"]} {json?["error"]?["message"]}");

        /// <summary>1 行を直接読む (確かめ用)。戻り値は listItem (fields は "fields" の中)。無ければ null。</summary>
        public static async Task<JsonObject?> GetItemAsync(string table, string id)
        {
            var (status, json) = await SendAsync(HttpMethod.Get, $"{ItemsPath(table)}/{id}?$expand=fields");
            if (status == 404) return null;
            if (status != 200) throw Failed("GET item", status, json);
            return json;
        }

        /// <summary>1 行の fields を直接読む (確かめ用)。</summary>
        public static async Task<JsonObject> GetFieldsAsync(string table, string id)
            => (await GetItemAsync(table, id) ?? throw new InvalidOperationException($"The row {id} of '{table}' was not found."))["fields"]!.AsObject();

        /// <summary>1 行の列を直接書き換える (確かめ用。別の利用者の更新の代わり)。</summary>
        public static async Task PatchFieldsAsync(string table, string id, JsonObject fields)
        {
            var (status, json) = await SendAsync(HttpMethod.Patch, $"{ItemsPath(table)}/{id}/fields", fields);
            if (status != 200) throw Failed("PATCH fields", status, json);
        }

        static async Task<long> CreateItemAsync(string table, JsonObject fields)
        {
            var (status, json) = await SendAsync(HttpMethod.Post, ItemsPath(table), new JsonObject { ["fields"] = fields });
            if (status != 201) throw Failed("POST items", status, json);
            return long.Parse(json!["id"]!.GetValue<string>(), CultureInfo.InvariantCulture);
        }

        internal static async Task<List<string>> GetItemIdsAsync(string table)
        {
            var ids = new List<string>();
            var url = ItemsPath(table) + "?$select=id&$top=500";
            while (url != null)
            {
                var (status, json) = await SendAsync(HttpMethod.Get, url);
                if (status != 200) throw Failed("GET items", status, json);
                ids.AddRange(json!["value"]!.AsArray().Select(e => e!["id"]!.GetValue<string>()));
                url = json["@odata.nextLink"]?.GetValue<string>();
            }
            return ids;
        }

        internal static async Task DeleteItemsAsync(string table, List<string> ids)
        {
            var path = "/" + ItemsPath(table);
            await BatchAsync(ids.Select(id => new JsonObject { ["method"] = "DELETE", ["url"] = $"{path}/{id}" }).ToList(), 204, 404);
        }

        /// <summary>要求を 20 個ずつ $batch で送る。受け付けられなかったものは 1 つずつ送り直す。</summary>
        internal static async Task BatchAsync(List<JsonObject> requests, params int[] expected)
        {
            foreach (var chunk in requests.Chunk(20))
            {
                var batch = new JsonArray();
                for (var i = 0; i < chunk.Length; i++)
                {
                    var request = (JsonObject)chunk[i].DeepClone();
                    request["id"] = i.ToString(CultureInfo.InvariantCulture);
                    if (request.ContainsKey("body")) request["headers"] = new JsonObject { ["Content-Type"] = "application/json" };
                    batch.Add(request);
                }
                var (status, json) = await SendAsync(HttpMethod.Post, "$batch", new JsonObject { ["requests"] = batch });
                if (status != 200) throw Failed("POST $batch", status, json);
                var statuses = json!["responses"]!.AsArray()
                    .ToDictionary(e => int.Parse(e!["id"]!.GetValue<string>(), CultureInfo.InvariantCulture), e => e!["status"]!.GetValue<int>());
                var done = statuses.Where(e => expected.Contains(e.Value)).Select(e => e.Key).ToHashSet();
                for (var i = 0; i < chunk.Length; i++)
                {
                    if (done.Contains(i)) continue;
                    var rejected = statuses.GetValueOrDefault(i);
                    BatchRejections[rejected] = BatchRejections.GetValueOrDefault(rejected) + 1;
                    var method = new HttpMethod(chunk[i]["method"]!.GetValue<string>());
                    var (single, error) = await SendAsync(method, chunk[i]["url"]!.GetValue<string>().TrimStart('/'), chunk[i]["body"]?.DeepClone());
                    if (!expected.Contains(single)) throw Failed($"{method} (after $batch)", single, error);
                }
            }
        }

        // ---------------------------------------------------------------- 入れる行

        static async Task SeedAsync()
        {
            async Task Customer(string key, string title, string? code = null, string? rank = null, decimal? credit = null, decimal? area = null,
                string? since = null, string? lastContact = null, bool? active = null, string? memo = null)
            {
                var fields = new JsonObject { ["Title"] = title };
                if (code != null) fields["Code"] = code;
                if (rank != null) fields["Rank"] = rank;
                if (credit != null) fields["Credit"] = credit;
                if (area != null) fields["Area"] = area;
                //日付だけの列に日付だけの文字を送ると、サイトのタイムゾーンのその日になる
                if (since != null) fields["Since"] = since;
                if (lastContact != null) fields["LastContact"] = lastContact;
                if (active != null) fields["Active"] = active;
                if (memo != null) fields["Memo"] = memo;
                Customers[key] = await CreateItemAsync("Customers", fields);
            }

            Customers.Clear();
            await Customer("c1", "株式会社アルファ", "K-001", "A", 500000m, 10m, "2026-01-15", "2026-11-01T09:30:15Z", true, "優良 100%_達成");
            await Customer("c2", "ベータ商事", "K-002", "B", 0m, 20m, "2026-02-01", "2026-11-02T23:59:59Z", false, "abc");
            //Code は c1・c8 と大文字・小文字だけが違う (SharePoint の eq は区別せずに返す)
            await Customer("c3", "ガンマ工業", "k-001", "C", -3.25m, null, "2026-03-10", null, true);
            //Title だけ (はい / いいえ の列は既定値の「はい」になる)
            await Customer("c4", "デルタ");
            await Customer("c5", "Epsilon Ltd", null, "A", 10.5m, 10m, "2026-01-15", "2026-11-03T00:00:00Z", false, "ABC def");
            await Customer("c6", "O'Hara & Co", "O'K&#%", "B", 1234567.89m, 30m, "2025-12-31", "2026-10-31T12:00:00Z", true, "x");
            await Customer("c7", "株式会社イプシロン", "K-007", null, 600000m, null, null, null, false);
            await Customer("c8", "zeta", "K-001", "C", 10.5m, 20m, "2026-05-05", "2026-11-01T09:30:15Z", true, "ZETA");

            async Task Order(string key, string title, long? customer, decimal? amount, string? date)
            {
                var fields = new JsonObject { ["Title"] = title };
                if (customer != null) fields["CustomerLookupId"] = customer;
                if (amount != null) fields["Amount"] = amount;
                if (date != null) fields["OrderDate"] = date;
                Orders[key] = await CreateItemAsync("Orders", fields);
            }

            Orders.Clear();
            await Order("o1", "注文1", Customers["c1"], 1000m, "2026-11-01");
            await Order("o2", "注文2", Customers["c1"], 2500.5m, "2026-11-02");
            await Order("o3", "注文3", Customers["c2"], 0m, "2026-11-03");
            await Order("o4", "注文4", Customers["c3"], 15000m, "2026-10-01");
            await Order("o5", "注文5", null, 300m, null);
            //相手の無い参照の ID (SharePoint は確かめずに保存する)
            await Order("o6", "注文6", 999999, 700m, "2026-11-05");
            await Order("o7", "注文7", Customers["c6"], 12000m, "2026-11-01");
            await Order("o8", "注文8", Customers["c6"], 50m, "2026-09-30");
            await Order("o9", "注文9", Customers["c8"], 99999m, "2026-11-10");

            var many = "/" + ItemsPath("Many");
            await BatchAsync(Enumerable.Range(0, ManyCount).Select(i => new JsonObject
            {
                ["method"] = "POST",
                ["url"] = many,
                ["body"] = new JsonObject { ["fields"] = new JsonObject { ["Title"] = "m" + i.ToString("000", CultureInfo.InvariantCulture), ["No"] = i } },
            }).ToList(), 201);
        }
    }

    /// <summary>実物の SharePoint + 本物のコネクター + 本体の ModuleDataIO。</summary>
    public sealed class LiveHarness
    {
        internal SharePointConnection Connection { get; }
        public SharePointConnector Connector { get; }
        //本体に渡すアクセサ (SharePoint のデータソースはコネクター、それ以外は記録するだけ)
        public RecordingDbAccessor Accessor { get; }
        public DesignData Design { get; }
        public ModuleDataIO IO { get; }

        /// <param name="createConnector">コネクターの作り方を替えるとき (表の定義の出所を渡すなど)。</param>
        public LiveHarness(Action<SharePointConnectionSettings>? edit = null, Action<DesignData>? editDesign = null,
            Func<SharePointConnection, SharePointConnector>? createConnector = null)
        {
            //接続ごとに定義のキャッシュを持つので、テストごとに新しい接続 (FromDataSources の共有の接続は使わない)
            Connection = new SharePointConnection(LiveFixture.CreateSettings(edit));
            Connector = createConnector?.Invoke(Connection) ?? new SharePointConnector(Connection);
            Accessor = new RecordingDbAccessor { Connectors = [Connector] };
            Design = TestDesign.CreateDesign(editDesign);
            IO = new ModuleDataIO(Design, new TestDesign.Auth(), Accessor, null!);
        }

        public async Task<List<ModuleData>> ListAsync(string module, MatchConditionBase? condition, params SortCondition[] sorts)
        {
            var search = new SearchCondition(module) { Condition = condition };
            search.SortConditions.AddRange(sorts);
            return (await IO.GetListAsync(search, 0)).Items;
        }

        public async Task<ModuleData> GetAsync(string module, string id)
            => (await ListAsync(module, TestUtil.Value("Id.Value", MatchComparison.Equal, id))).Single();

        Task<List<ModuleSubmitResult>> SubmitAsync(ModuleSubmitData data) => IO.SubmitWithTransactionAsync(new() { data });

        public async Task<ModuleSubmitResult> AddAsync(string module, Action<ModuleData> fill)
        {
            var tempId = IdFieldData.NewId();
            var data = new ModuleData { Name = module };
            data.Fields["Id"] = tempId;
            fill(data);
            return (await SubmitAsync(new ModuleSubmitData { ModuleName = module, Id = tempId.Value!, Add = new() { data } })).Single();
        }

        public async Task<ModuleSubmitResult> UpdateAsync(string module, string id, Action<ModuleData> fill)
        {
            var data = new ModuleData { Name = module };
            data.Fields["Id"] = new IdFieldData { Value = id };
            fill(data);
            return (await SubmitAsync(new ModuleSubmitData { ModuleName = module, Id = id, Update = new() { data } })).Single();
        }

        public async Task<ModuleSubmitResult> DeleteAsync(string module, string id)
            => (await SubmitAsync(new ModuleSubmitData { ModuleName = module, Id = id, Delete = new() { new ModuleDeleteInfo { ModuleName = module, Id = id } } })).Single();
    }
}
