using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Codeer.LowCode.Blazor.Connectors.M365.Test.Harness
{
    /// <summary>記録した 1 つの要求。</summary>
    public class RecordedRequest
    {
        public string Method { get; init; } = string.Empty;
        public string Url { get; init; } = string.Empty;
        public string Host { get; init; } = string.Empty;
        /// <summary>Microsoft Graph の v1.0 からの相対パス (sites/.../lists/.../items など)。トークンの要求は URL のパスそのまま。</summary>
        public string Path { get; init; } = string.Empty;
        public Dictionary<string, string> Query { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, string> Headers { get; } = new(StringComparer.OrdinalIgnoreCase);
        public string Body { get; init; } = string.Empty;
        /// <summary>$batch の中の要求。</summary>
        public bool IsBatched { get; init; }

        public bool IsToken => Host == "login.microsoftonline.com";
        public JsonObject Json => string.IsNullOrEmpty(Body) ? new JsonObject() : JsonNode.Parse(Body)!.AsObject();
        public string? Header(string name) => Headers.TryGetValue(name, out var v) ? v : null;

        /// <summary>トークンの要求のフォームの値。</summary>
        public Dictionary<string, string> Form => Body.Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(e => e.Split('=', 2)).ToDictionary(e => WebUtility.UrlDecode(e[0]), e => WebUtility.UrlDecode(e.Length == 2 ? e[1] : string.Empty));

        public override string ToString() => Method + " " + Path + (Query.Count == 0 ? string.Empty : "?" + string.Join("&", Query.Select(e => e.Key + "=" + e.Value)));
    }

    /// <summary>偽物のリスト 1 つ (列の定義と行)。</summary>
    public class FakeList
    {
        /// <summary>列の定義 (columnDefinition の並び)。</summary>
        public JsonArray Columns { get; init; } = new();
        /// <summary>行 (listItem: id・eTag・fields)。</summary>
        public List<JsonObject> Items { get; } = new();
        internal int NextId = 1;

        /// <summary>行を足す (ID は 1 から順)。</summary>
        public JsonObject Add(JsonObject fields)
        {
            var id = NextId++;
            var item = new JsonObject
            {
                ["id"] = id.ToString(CultureInfo.InvariantCulture),
                ["eTag"] = FakeGraph.ETag(id, 1),
                ["fields"] = fields,
            };
            Items.Add(item);
            return item;
        }

        public JsonObject? Find(string id) => Items.FirstOrDefault(e => e["id"]!.GetValue<string>() == id);
        public JsonObject Fields(long id) => Find(id.ToString(CultureInfo.InvariantCulture))!["fields"]!.AsObject();
    }

    /// <summary>
    /// Microsoft Graph (とトークンの発行元) の偽物 (HttpMessageHandler)。実物の代わりではなく、送った要求の形とエラーの扱いを確かめるためのもの
    /// (実物の挙動は実物のテナントで確かめる)。要求を記録し、列の定義・行の一覧 (ページ分け・インデックス付きの列の一致と参照の ID の一致の $filter)・行 1 つ・作成・更新 (If-Match)・削除・Teams の通知に応答する。
    /// インデックスの無い列の $filter は 400 にする (コネクターが送らないことを確かめる)。
    /// </summary>
    public class FakeGraph : HttpMessageHandler
    {
        public const string SiteId = "contoso.sharepoint.com,11111111-1111-1111-1111-111111111111,22222222-2222-2222-2222-222222222222";

        //fields/X <eq|gt|ge|lt|le> <'文字' か 数値> を and でつないだもの (列は 1 つだけ)
        static readonly Regex FilterPattern = new(@"^fields/([A-Za-z_][A-Za-z0-9_]*) (eq|gt|ge|lt|le) (?:'((?:[^']|'')*)'|(-?[0-9]+(?:\.[0-9]+)?))$", RegexOptions.CultureInvariant);

        readonly object _lock = new();
        readonly List<(Func<RecordedRequest, bool> Match, Func<RecordedRequest, HttpResponseMessage> Respond, int Remaining)> _overrides = new();
        int _tokens;

        public List<RecordedRequest> Requests { get; } = new();

        /// <summary>リストの ID → リスト。</summary>
        public Dictionary<string, FakeList> Lists { get; } = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>1 回の要求で返す行数の上限 ($top がこれより小さければ $top)。</summary>
        public int PageSize { get; set; } = 200;

        /// <summary>トークンの要求を除いた要求。</summary>
        public List<RecordedRequest> GraphRequests
        {
            get { lock (_lock) return Requests.Where(e => !e.IsToken).ToList(); }
        }

        public List<RecordedRequest> TokenRequests
        {
            get { lock (_lock) return Requests.Where(e => e.IsToken).ToList(); }
        }

        /// <summary>リストの行の一覧の要求 (items)。</summary>
        public List<RecordedRequest> ListRequests(string listId) => GraphRequests.Where(e => e.Method == "GET" && e.Path == ItemsPath(listId)).ToList();

        /// <summary>リストの行 1 つの要求 (items/{id})。</summary>
        public List<RecordedRequest> ItemRequests(string listId) => GraphRequests.Where(e => e.Method == "GET" && e.Path.StartsWith(ItemsPath(listId) + "/", StringComparison.Ordinal)).ToList();

        /// <summary>$batch の要求 (外側)。中の要求は、1 つずつ送った要求と同じ形で記録する (IsBatched)。</summary>
        public List<RecordedRequest> BatchRequests => GraphRequests.Where(e => e.Path == BatchPath).ToList();

        public List<RecordedRequest> WriteRequests => GraphRequests.Where(e => e.Method != "GET" && e.Path != BatchPath).ToList();

        const string BatchPath = "$batch";

        public static string ItemsPath(string listId) => "sites/" + SiteId + "/lists/" + listId + "/items";

        public static string ETag(int id, int version)
            => "\"" + new Guid(id, 0, 0, new byte[8]).ToString("D") + "," + version.ToString(CultureInfo.InvariantCulture) + "\"";

        /// <summary>条件に合う要求に、times 回だけ別の応答を返す。</summary>
        public void Override(Func<RecordedRequest, bool> match, Func<RecordedRequest, HttpResponseMessage> respond, int times = 1)
        {
            lock (_lock) _overrides.Add((match, respond, times));
        }

        /// <summary>条件に合う要求で、times 回だけ例外を投げる (通信の失敗)。</summary>
        public void Throw(Func<RecordedRequest, bool> match, Func<Exception> exception, int times = 1)
            => Override(match, _ => throw exception(), times);

        public static HttpResponseMessage Json(HttpStatusCode code, JsonNode body)
            => new(code) { Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json") };

        /// <summary>Microsoft Graph のエラーの形。</summary>
        public static HttpResponseMessage Error(HttpStatusCode code, string errorCode, string message)
            => Json(code, new JsonObject { ["error"] = new JsonObject { ["code"] = errorCode, ["message"] = message, ["innerError"] = new JsonObject { ["request-id"] = "req-1" } } });

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content == null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
            var uri = request.RequestUri!;
            var path = uri.Host == "graph.microsoft.com" && uri.AbsolutePath.StartsWith("/v1.0/", StringComparison.Ordinal)
                ? Uri.UnescapeDataString(uri.AbsolutePath["/v1.0/".Length..])
                : uri.AbsolutePath;
            var recorded = new RecordedRequest { Method = request.Method.Method, Url = uri.AbsoluteUri, Host = uri.Host, Path = path, Body = body, IsBatched = request.Options.TryGetValue(BatchedKey, out var batched) && batched };
            foreach (var part in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var pair = part.Split('=', 2);
                recorded.Query[Uri.UnescapeDataString(pair[0])] = pair.Length == 2 ? Uri.UnescapeDataString(pair[1]) : string.Empty;
            }
            foreach (var h in request.Headers) recorded.Headers[h.Key] = string.Join(",", h.Value);
            if (request.Content != null) foreach (var h in request.Content.Headers) recorded.Headers[h.Key] = string.Join(",", h.Value);

            Func<RecordedRequest, HttpResponseMessage>? respond = null;
            lock (_lock)
            {
                Requests.Add(recorded);
                for (var i = 0; i < _overrides.Count; i++)
                {
                    var o = _overrides[i];
                    if (!o.Match(recorded)) continue;
                    respond = o.Respond;
                    if (o.Remaining <= 1) _overrides.RemoveAt(i);
                    else _overrides[i] = (o.Match, o.Respond, o.Remaining - 1);
                    break;
                }
            }
            if (respond != null) return respond(recorded);
            if (recorded.Path == BatchPath && recorded.Method == "POST" && recorded.Header("Authorization")?.StartsWith("Bearer token-", StringComparison.Ordinal) == true)
                return await BatchAsync(recorded, cancellationToken);
            lock (_lock) return Default(recorded);
        }

        //$batch: 中の要求を 1 つずつ送ったのと同じように記録して応答し (Override も効く)、要求ごとの status と body にまとめる。応答の並びは要求の逆順にする (実物は要求の順と限らない)
        async Task<HttpResponseMessage> BatchAsync(RecordedRequest batch, CancellationToken cancellationToken)
        {
            var requests = batch.Json["requests"]!.AsArray();
            if (20 < requests.Count) return Error(HttpStatusCode.BadRequest, "BadRequest", "Maximum number of requests in a batch is 20.");
            var responses = new JsonArray();
            foreach (var request in requests.Reverse())
            {
                var url = request!["url"]!.GetValue<string>();
                var message = new HttpRequestMessage(new HttpMethod(request["method"]!.GetValue<string>()), "https://graph.microsoft.com/v1.0" + url);
                message.Headers.TryAddWithoutValidation("Authorization", batch.Header("Authorization"));
                message.Options.Set(BatchedKey, true);
                using var response = await SendAsync(message, cancellationToken);
                var text = await response.Content.ReadAsStringAsync(cancellationToken);
                var item = new JsonObject { ["id"] = request["id"]!.GetValue<string>(), ["status"] = (int)response.StatusCode };
                if (text.Length != 0) item["body"] = JsonNode.Parse(text);
                responses.Add(item);
            }
            return Json(HttpStatusCode.OK, new JsonObject { ["responses"] = responses });
        }

        static readonly HttpRequestOptionsKey<bool> BatchedKey = new("batched");

        static HttpResponseMessage NotFound() => Error(HttpStatusCode.NotFound, "itemNotFound", "The specified item was not found.");

        HttpResponseMessage Default(RecordedRequest request)
        {
            if (request.IsToken)
                return Json(HttpStatusCode.OK, new JsonObject { ["token_type"] = "Bearer", ["expires_in"] = 3600, ["access_token"] = "token-" + (++_tokens).ToString(CultureInfo.InvariantCulture) });
            if (request.Host != "graph.microsoft.com") return new HttpResponseMessage(HttpStatusCode.BadGateway);
            if (request.Header("Authorization")?.StartsWith("Bearer token-", StringComparison.Ordinal) != true)
                return Error(HttpStatusCode.Unauthorized, "InvalidAuthenticationToken", "Access token is empty.");

            var segments = request.Path.Split('/');
            //users/{id}/teamwork/sendActivityNotification
            if (segments.Length == 4 && segments[0] == "users" && segments[2] == "teamwork" && segments[3] == "sendActivityNotification" && request.Method == "POST")
                return new HttpResponseMessage(HttpStatusCode.NoContent);

            //sites/{siteId}/lists/{listId}/...
            if (segments.Length < 5 || segments[0] != "sites" || segments[1] != SiteId || segments[2] != "lists" || !Lists.TryGetValue(segments[3], out var list)) return NotFound();
            var listId = segments[3];
            var rest = segments.Skip(4).ToArray();

            if (rest.Length == 1 && rest[0] == "columns" && request.Method == "GET")
                return Json(HttpStatusCode.OK, new JsonObject { ["value"] = list.Columns.DeepClone() });

            if (rest.Length == 1 && rest[0] == "items" && request.Method == "GET")
            {
                IEnumerable<JsonObject> items = list.Items;
                if (request.Query.TryGetValue("$filter", out var filter))
                {
                    //同じ列の一致を or でつないだもの (値のどれか) か、同じ列の比較を and でつないだもの
                    var isAny = filter.Contains(" or ", StringComparison.Ordinal);
                    var clauses = filter.Split(isAny ? " or " : " and ").Select(e => FilterPattern.Match(e)).ToList();
                    if (clauses.Any(e => !e.Success) || clauses.Select(e => e.Groups[1].Value).Distinct().Count() != 1) return Error(HttpStatusCode.BadRequest, "invalidRequest", "Invalid filter clause.");
                    if (isAny && clauses.Any(e => e.Groups[2].Value != "eq")) return Error(HttpStatusCode.BadRequest, "invalidRequest", "Invalid filter clause.");
                    var column = clauses[0].Groups[1].Value;
                    //参照の列は「列の内部名 + LookupId」で書く (インデックスは列のもの)
                    var isIndexed = list.Columns.Any(e => e!["indexed"]?.GetValue<bool>() == true
                        && (e["name"]!.GetValue<string>() == column || (e["lookup"] != null && e["name"]!.GetValue<string>() + "LookupId" == column)));
                    if (!isIndexed) return Error(HttpStatusCode.BadRequest, "invalidRequest", $"Field '{column}' cannot be referenced in filter or orderby as it is not indexed.");
                    var isDate = list.Columns.Any(e => e!["name"]!.GetValue<string>() == column && e["dateTime"] != null);
                    var source = items.ToList();
                    var union = new List<JsonObject>();
                    foreach (var match in clauses)
                    {
                        if (isAny) items = source;
                        var op = match.Groups[2].Value;
                        static bool Holds(string op, int compare) => op switch { "eq" => compare == 0, "gt" => 0 < compare, "ge" => 0 <= compare, "lt" => compare < 0, _ => compare <= 0 };
                        if (match.Groups[3].Success && isDate)
                        {
                            //日付・日時のリテラルは単一引用符で囲んだ文字 (時刻として比べる)。値の無い行は合わない
                            if (!DateTimeOffset.TryParse(match.Groups[3].Value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var instant))
                                return Error(HttpStatusCode.BadRequest, "invalidRequest", "Invalid filter clause.");
                            items = items.Where(e => e["fields"]![column] is JsonValue v && v.TryGetValue<string>(out var s)
                                && Holds(op, DateTimeOffset.Parse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal).CompareTo(instant)));
                        }
                        else if (match.Groups[3].Success)
                        {
                            //文字は一致だけ (大文字・小文字を区別しない)
                            if (op != "eq") return Error(HttpStatusCode.BadRequest, "invalidRequest", "Invalid filter clause.");
                            var text = match.Groups[3].Value.Replace("''", "'");
                            items = items.Where(e => e["fields"]![column] is JsonValue v && v.TryGetValue<string>(out var s) && string.Equals(s, text, StringComparison.OrdinalIgnoreCase));
                        }
                        else
                        {
                            if (isDate) return Error(HttpStatusCode.BadRequest, "invalidRequest", "Invalid filter clause.");
                            var number = decimal.Parse(match.Groups[4].Value, CultureInfo.InvariantCulture);
                            items = items.Where(e => e["fields"]![column] is JsonValue v && decimal.TryParse(v.ToJsonString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var d) && Holds(op, d.CompareTo(number)));
                        }
                        if (isAny) union.AddRange(items.Where(e => !union.Contains(e)).ToList());
                    }
                    if (isAny) items = source.Where(union.Contains);
                }
                var all = items.ToList();
                var skip = request.Query.TryGetValue("$skiptoken", out var token) ? int.Parse(token, CultureInfo.InvariantCulture) : 0;
                var pageSize = request.Query.TryGetValue("$top", out var top) ? Math.Min(PageSize, int.Parse(top, CultureInfo.InvariantCulture)) : PageSize;
                var response = new JsonObject { ["value"] = new JsonArray(all.Skip(skip).Take(pageSize).Select(e => e.DeepClone()).ToArray()) };
                if (skip + pageSize < all.Count)
                {
                    var next = "https://graph.microsoft.com/v1.0/" + ItemsPath(listId) + "?$expand=fields&$top=" + pageSize.ToString(CultureInfo.InvariantCulture) + "&$skiptoken=" + (skip + pageSize).ToString(CultureInfo.InvariantCulture);
                    if (filter != null) next += "&$filter=" + Uri.EscapeDataString(filter);
                    response["@odata.nextLink"] = next;
                }
                return Json(HttpStatusCode.OK, response);
            }

            if (rest.Length == 1 && rest[0] == "items" && request.Method == "POST")
            {
                var fields = request.Json["fields"]?.DeepClone().AsObject() ?? new JsonObject();
                return Json(HttpStatusCode.Created, list.Add(fields).DeepClone());
            }

            if (rest.Length == 2 && rest[0] == "items" && request.Method == "GET")
            {
                var item = list.Find(rest[1]);
                return item == null ? NotFound() : Json(HttpStatusCode.OK, item.DeepClone());
            }

            if (rest.Length == 2 && rest[0] == "items" && request.Method == "DELETE")
            {
                var item = list.Find(rest[1]);
                if (item == null) return NotFound();
                list.Items.Remove(item);
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            }

            if (rest.Length == 3 && rest[0] == "items" && rest[2] == "fields" && request.Method == "PATCH")
            {
                var item = list.Find(rest[1]);
                if (item == null) return NotFound();
                var eTag = item["eTag"]!.GetValue<string>();
                var ifMatch = request.Header("If-Match");
                if (ifMatch != null && ifMatch != "*" && ifMatch != eTag)
                    return Error(HttpStatusCode.PreconditionFailed, "resourceModified", "The resource has changed since the caller last read it.");
                var fields = item["fields"]!.AsObject();
                foreach (var (name, value) in request.Json) fields[name] = value?.DeepClone();
                var version = int.Parse(eTag.Trim('"').Split(',')[1], CultureInfo.InvariantCulture) + 1;
                item["eTag"] = ETag(int.Parse(rest[1], CultureInfo.InvariantCulture), version);
                return Json(HttpStatusCode.OK, fields.DeepClone());
            }
            return NotFound();
        }
    }
}
