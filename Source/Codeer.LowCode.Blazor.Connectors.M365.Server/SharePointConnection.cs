using Codeer.LowCode.Blazor.SystemSettings;
using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Codeer.LowCode.Blazor.Connectors.M365.Server
{
    /// <summary>
    /// SharePoint Online のサイト 1 つへの接続 (アプリの登録 1 つ)。トークンと表の定義を持つので、アプリの中で使い回す
    /// (<see cref="FromDataSources"/> は同じ設定に同じ接続を返す)。
    /// </summary>
    public sealed class SharePointConnection
    {
        //列の定義で読む項目 (実物では、hidden を選ぶと隠し列の定義も hidden: true で返る。選ばなければ隠し列は返らない)
        const string ColumnSelect = "id,name,displayName,hidden,readOnly,required,indexed,text,number,currency,boolean,dateTime,choice,lookup,personOrGroup,calculated";

        //行の一覧を読むときに 1 回で受け取る行数 ($top)。既定 (200 行) より多くすると、行の多いリストの読み出しが速い (5,100 行で 17 秒 → 8 秒。実物で確認)
        internal const int DefaultPageRows = 2000;

        /// <summary>行の一覧を 1 回で受け取る行数。少ない行のリストで次ページをたどる道を確かめるテスト用に変えられる。</summary>
        internal int PageRows { get; set; } = DefaultPageRows;

        //行の ID を指定して読むときに、$batch 1 つに入れる要求の数 (Microsoft Graph の上限)
        const int BatchSize = 20;

        static readonly ConcurrentDictionary<string, Lazy<SharePointConnection>> _shared = new();

        readonly GraphClient _graph;
        readonly SemaphoreSlim _definitionLock = new(1, 1);
        readonly Dictionary<string, SharePointTableDefinition> _definitions = new(StringComparer.Ordinal);

        public SharePointConnectionSettings Settings { get; }

        /// <summary>サイトのタイムゾーン (日付だけの列の読み書きに使う)。設定に無ければ null。</summary>
        internal TimeZoneInfo? TimeZone { get; }

        //テストで待ち時間を無くすための差し替え口
        internal Func<TimeSpan, Task> Delay
        {
            get => _graph.Delay;
            set => _graph.Delay = value;
        }

        /// <summary>SharePoint に条件を渡さず、いつもリストを全部たどってメモリで評価する (条件を渡す道と渡さない道の差分のテスト用)。</summary>
        internal bool ForceFullScan { get; set; }

        public SharePointConnection(SharePointConnectionSettings settings)
            : this(settings, null)
        {
        }

        /// <param name="handler">HTTP の送信を差し替えるとき (テスト)。null なら既定。</param>
        internal SharePointConnection(SharePointConnectionSettings settings, HttpMessageHandler? handler)
        {
            settings.Validate();
            Settings = settings;
            TimeZone = settings.GetTimeZone();
            _graph = new GraphClient(settings.CreateCredential(), settings.TimeoutSeconds, "SharePoint", handler);
        }

        /// <summary>
        /// データソースの中から SharePoint 用 (ConnectionString が Provider=SharePoint) のものを接続にする。同じ設定には同じ接続を返す。
        /// </summary>
        public static List<SharePointConnection> FromDataSources(IEnumerable<DataSource> dataSources)
        {
            var list = new List<SharePointConnection>();
            foreach (var dataSource in dataSources)
            {
                var settings = SharePointConnectionSettings.FromDataSource(dataSource);
                if (settings == null) continue;
                //誤った設定を、正しい設定で作った既存の接続に相乗りさせない
                settings.Validate();
                list.Add(_shared.GetOrAdd(settings.GetIdentityKey(), _ => new Lazy<SharePointConnection>(() => new SharePointConnection(settings))).Value);
            }
            return list;
        }

        string ListUrl(string listId) => "sites/" + Settings.SiteId + "/lists/" + listId;

        // ---------------------------------------------------------------- 表の定義

        M365Exception TableNotInLists(string table)
            => new($"SharePoint data source '{Settings.Name}': table '{table}' is not in Lists of the connection string.", M365ErrorKind.NotFound);

        /// <summary>表 (Lists の別名) の定義。列の定義は表ごとに最初の 1 回だけ読んで接続が生きている間持つ (リストの列を変えたらアプリを再起動する)。</summary>
        internal async Task<SharePointTableDefinition> GetTableDefinitionAsync(string table)
        {
            if (!Settings.Lists.TryGetValue(table, out var listId)) throw TableNotInLists(table);
            lock (_definitions)
            {
                if (_definitions.TryGetValue(table, out var cached)) return cached;
            }
            await _definitionLock.WaitAsync();
            try
            {
                lock (_definitions)
                {
                    if (_definitions.TryGetValue(table, out var cached)) return cached;
                }
                var definition = await ReadColumnsAsync(table, listId);
                lock (_definitions) _definitions[table] = definition;
                return definition;
            }
            finally
            {
                _definitionLock.Release();
            }
        }

        /// <summary>Lists の全部の表の定義 (持っている定義を捨てて読み直す)。</summary>
        internal async Task<List<SharePointTableDefinition>> ReloadTableDefinitionsAsync()
        {
            await _definitionLock.WaitAsync();
            try
            {
                var list = new List<SharePointTableDefinition>();
                foreach (var (table, listId) in Settings.Lists) list.Add(await ReadColumnsAsync(table, listId));
                lock (_definitions)
                {
                    _definitions.Clear();
                    foreach (var definition in list) _definitions[definition.Name] = definition;
                }
                return list;
            }
            finally
            {
                _definitionLock.Release();
            }
        }

        /// <summary>Lists の全部の表の定義 (持っていればそれを使う)。</summary>
        internal async Task<List<SharePointTableDefinition>> GetTableDefinitionsAsync()
        {
            var list = new List<SharePointTableDefinition>();
            foreach (var table in Settings.Lists.Keys) list.Add(await GetTableDefinitionAsync(table));
            return list;
        }

        async Task<SharePointTableDefinition> ReadColumnsAsync(string table, string listId)
        {
            var columns = new List<JsonElement>();
            string? url = ListUrl(listId) + "/columns?$select=" + ColumnSelect;
            while (url != null)
            {
                using var json = await _graph.SendAsync(HttpMethod.Get, url, null, true)
                    ?? throw new M365Exception($"SharePoint: the response of the columns of list '{table}' is not a JSON object.", M365ErrorKind.Unknown);
                if (!json.RootElement.TryGetProperty("value", out var value) || value.ValueKind != JsonValueKind.Array)
                    throw new M365Exception($"SharePoint: the response of the columns of list '{table}' has no value.", M365ErrorKind.Unknown);
                foreach (var column in value.EnumerateArray()) columns.Add(column.Clone());
                url = GetNextLink(json.RootElement);
            }
            return SharePointTableDefinition.Parse(table, listId, columns, Settings.FindTableName);
        }

        static string? GetNextLink(JsonElement root)
            => root.TryGetProperty("@odata.nextLink", out var next) && next.ValueKind == JsonValueKind.String && !string.IsNullOrEmpty(next.GetString()) ? next.GetString() : null;

        // ---------------------------------------------------------------- 読み出し

        M365Exception TooManyRows(int maxRows)
            => new($"The query read more than {maxRows.ToString(CultureInfo.InvariantCulture)} rows from SharePoint (MaxRows of the SharePoint data source). " +
                "Add a condition 'equal' on an indexed column of the list so that SharePoint can narrow the rows, or raise MaxRows.", M365ErrorKind.InvalidRequest);

        /// <summary>
        /// 行を読む (列名 → .NET の値)。同じ ID の行は 1 度だけ。受け取る行が maxRows を超えたらエラー。順序は決まっていない。
        /// </summary>
        internal async Task<List<Dictionary<string, object?>>> ReadRowsAsync(SharePointTableDefinition definition, ItemSource source, int maxRows)
        {
            var rows = new List<Dictionary<string, object?>>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            void Add(JsonElement item)
            {
                var values = SharePointValues.ToValues(definition, item, TimeZone);
                if (seen.Add(SharePointValues.KeyText(values[SharePointTableDefinition.KeyColumn]!))) rows.Add(values);
            }

            if (source is ItemsById byId)
            {
                if (maxRows < byId.Ids.Count) throw TooManyRows(maxRows);
                foreach (var chunk in byId.Ids.Chunk(BatchSize))
                {
                    foreach (var item in await ReadItemsAsync(definition, chunk))
                    {
                        if (item != null) Add(item.Value);
                    }
                }
                return rows;
            }

            //MaxRows を超えたことが分かる行数 (MaxRows + 1) より多くは 1 回で受け取らない
            string? url = ListUrl(definition.ListId) + "/items?$expand=fields&$top=" + Math.Min(PageRows, (long)maxRows + 1).ToString(CultureInfo.InvariantCulture);
            if (source is ItemsByFilter byFilter) url += "&$filter=" + Uri.EscapeDataString(byFilter.Filter);
            while (url != null)
            {
                using var json = await _graph.SendAsync(HttpMethod.Get, url, null, true)
                    ?? throw new M365Exception($"SharePoint: the response of the items of list '{definition.Name}' is not a JSON object.", M365ErrorKind.Unknown);
                if (!json.RootElement.TryGetProperty("value", out var value) || value.ValueKind != JsonValueKind.Array)
                    throw new M365Exception($"SharePoint: the response of the items of list '{definition.Name}' has no value.", M365ErrorKind.Unknown);
                foreach (var item in value.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.Object) Add(item);
                }
                if (maxRows < rows.Count) throw TooManyRows(maxRows);
                url = GetNextLink(json.RootElement);
            }
            return rows;
        }

        int _batchFallbackCount;
        /// <summary>$batch の中で受け付けられず、1 つずつ送り直した要求の数 (実物でも $batch で読めていることを確かめるテスト用)。</summary>
        internal int BatchFallbackCount => Volatile.Read(ref _batchFallbackCount);

        //行の ID を指定して読む (20 個まで。並びは ids の順。無い行は null)。2 つ以上なら $batch 1 つにまとめて送る。
        //$batch の中で 200・404 以外になった要求 (429 など) と、応答に入っていなかった要求は、1 つずつ送り直す (やり直しとエラーの分類は 1 つずつの道に任せる)
        async Task<JsonElement?[]> ReadItemsAsync(SharePointTableDefinition definition, long[] ids)
        {
            var result = new JsonElement?[ids.Length];
            if (ids.Length == 1)
            {
                result[0] = await ReadItemAsync(definition, ids[0]);
                return result;
            }

            var requests = new JsonArray();
            for (var i = 0; i < ids.Length; i++)
            {
                requests.Add(new JsonObject
                {
                    ["id"] = i.ToString(CultureInfo.InvariantCulture),
                    ["method"] = "GET",
                    ["url"] = "/" + ItemUrl(definition, ids[i]) + "?$expand=fields",
                });
            }
            //読み出しだけの $batch なので、読み出しとしてやり直せる
            using var json = await _graph.SendAsync(HttpMethod.Post, "$batch", new JsonObject { ["requests"] = requests }, true)
                ?? throw new M365Exception($"SharePoint: the response of $batch for list '{definition.Name}' is not a JSON object.", M365ErrorKind.Unknown);
            if (!json.RootElement.TryGetProperty("responses", out var responses) || responses.ValueKind != JsonValueKind.Array)
                throw new M365Exception($"SharePoint: the response of $batch for list '{definition.Name}' has no responses.", M365ErrorKind.Unknown);

            //応答の並びは要求の順と限らない (id で対応させる)
            var done = new bool[ids.Length];
            foreach (var response in responses.EnumerateArray())
            {
                if (response.ValueKind != JsonValueKind.Object) continue;
                if (!response.TryGetProperty("id", out var idElement) || idElement.ValueKind != JsonValueKind.String) continue;
                if (!int.TryParse(idElement.GetString(), NumberStyles.None, CultureInfo.InvariantCulture, out var index) || index < 0 || ids.Length <= index || done[index]) continue;
                if (!response.TryGetProperty("status", out var status) || status.ValueKind != JsonValueKind.Number || !status.TryGetInt32(out var code)) continue;
                if (code == (int)HttpStatusCode.NotFound)
                {
                    done[index] = true;
                }
                else if (code == (int)HttpStatusCode.OK && response.TryGetProperty("body", out var body) && body.ValueKind == JsonValueKind.Object)
                {
                    result[index] = body.Clone();
                    done[index] = true;
                }
            }
            for (var i = 0; i < ids.Length; i++)
            {
                if (done[i]) continue;
                Interlocked.Increment(ref _batchFallbackCount);
                result[i] = await ReadItemAsync(definition, ids[i]);
            }
            return result;
        }

        //行 1 つ (無ければ null)
        async Task<JsonElement?> ReadItemAsync(SharePointTableDefinition definition, long id)
        {
            try
            {
                using var json = await _graph.SendAsync(HttpMethod.Get, ItemUrl(definition, id) + "?$expand=fields", null, true)
                    ?? throw new M365Exception($"SharePoint: the response of an item of list '{definition.Name}' is not a JSON object.", M365ErrorKind.Unknown);
                return json.RootElement.Clone();
            }
            catch (M365Exception e) when (e.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }
        }

        string ItemUrl(SharePointTableDefinition definition, long id)
            => ListUrl(definition.ListId) + "/items/" + id.ToString(CultureInfo.InvariantCulture);

        // ---------------------------------------------------------------- 書き込み

        /// <summary>行を作る (POST items)。作った行の ID を返す。</summary>
        internal async Task<long> CreateAsync(SharePointTableDefinition definition, JsonObject fields)
        {
            using var json = await _graph.SendAsync(HttpMethod.Post, ListUrl(definition.ListId) + "/items", new JsonObject { ["fields"] = fields }, false);
            if (json != null && json.RootElement.TryGetProperty("id", out var id))
            {
                if (id.ValueKind == JsonValueKind.String && long.TryParse(id.GetString(), NumberStyles.None, CultureInfo.InvariantCulture, out var text) && 0 < text) return text;
                if (id.ValueKind == JsonValueKind.Number && id.TryGetInt64(out var number) && 0 < number) return number;
            }
            throw new M365Exception($"SharePoint created an item in '{definition.Name}' but did not return its id. Check the items in SharePoint before retrying.", M365ErrorKind.WriteResultUnknown);
        }

        /// <summary>
        /// 行の列を書き換える (PATCH items/{id}/fields)。eTag (読んだときの版) を If-Match で送り、その後に別の更新が入っていたら書かない。
        /// 書いたら true。版が変わっていた (412)・行が無い (404) なら false。
        /// </summary>
        internal async Task<bool> UpdateAsync(SharePointTableDefinition definition, long id, JsonObject fields, string? eTag)
        {
            try
            {
                using var _ = await _graph.SendAsync(HttpMethod.Patch, ItemUrl(definition, id) + "/fields", fields, false, eTag);
                return true;
            }
            catch (M365Exception e) when (e.StatusCode is HttpStatusCode.PreconditionFailed or HttpStatusCode.NotFound)
            {
                return false;
            }
        }

        /// <summary>行を消す (DELETE items/{id})。もう無ければ何もしない。</summary>
        internal async Task DeleteAsync(SharePointTableDefinition definition, long id)
        {
            try
            {
                using var _ = await _graph.SendAsync(HttpMethod.Delete, ItemUrl(definition, id), null, false);
            }
            catch (M365Exception e) when (e.StatusCode == HttpStatusCode.NotFound)
            {
            }
        }
    }
}
