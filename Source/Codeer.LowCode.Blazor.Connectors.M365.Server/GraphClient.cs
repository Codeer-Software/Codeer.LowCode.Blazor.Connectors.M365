using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Codeer.LowCode.Blazor.Connectors.M365.Server
{
    /// <summary>
    /// Microsoft Entra ID のアプリの登録の資格情報 (アプリとしてつなぐ = クライアント資格情報フロー)。
    /// シークレットか証明書のどちらか 1 つ。証明書はこのマシンの証明書ストア (CurrentUser\My → LocalMachine\My) から拇印で探す。
    /// </summary>
    sealed class GraphCredential
    {
        static readonly Regex TenantPattern = new("^[A-Za-z0-9.-]+$", RegexOptions.CultureInvariant);

        public string TenantId { get; init; } = string.Empty;
        public string ClientId { get; init; } = string.Empty;
        public string ClientSecret { get; init; } = string.Empty;
        public string ClientCertificateThumbprint { get; init; } = string.Empty;

        /// <summary>証明書を直接渡すとき (テスト)。null ならストアから拇印で探す。</summary>
        internal X509Certificate2? Certificate { get; init; }

        internal bool UsesCertificate => Certificate != null || !string.IsNullOrWhiteSpace(ClientCertificateThumbprint);

        /// <summary>拇印を 16 進の大文字だけにする (: と空白を除く)。16 進でない文字があれば空。</summary>
        internal static string NormalizeThumbprint(string thumbprint)
        {
            var text = new string(thumbprint.Where(c => c != ':' && !char.IsWhiteSpace(c)).ToArray()).ToUpperInvariant();
            return text.All(Uri.IsHexDigit) ? text : string.Empty;
        }

        /// <summary>書き方を確かめる (owner はメッセージの先頭に入れる呼び名)。誤りは M365Exception。値そのもの (シークレット) は文言に入れない。</summary>
        internal void Validate(string owner)
        {
            //TenantId はトークンの URL のパスに入る (テナントの ID か、テナントのドメイン名)
            if (string.IsNullOrWhiteSpace(TenantId) || !TenantPattern.IsMatch(TenantId))
                throw new M365Exception($"{owner}: TenantId is required (the tenant id (GUID) or the tenant domain name).");
            if (!Guid.TryParse(ClientId, out _))
                throw new M365Exception($"{owner}: ClientId is required (the application (client) id of the app registration, a GUID).");
            var hasSecret = !string.IsNullOrWhiteSpace(ClientSecret);
            var hasCertificate = !string.IsNullOrWhiteSpace(ClientCertificateThumbprint);
            if (Certificate != null) return;
            if (hasSecret == hasCertificate)
                throw new M365Exception($"{owner}: write either ClientSecret or ClientCertificateThumbprint (one of them).");
            if (hasCertificate && NormalizeThumbprint(ClientCertificateThumbprint).Length != 40)
                throw new M365Exception($"{owner}: ClientCertificateThumbprint must be the thumbprint (40 hex digits) of a certificate in the certificate store of this machine.");
        }

        internal string GetIdentityKey()
            => string.Join("\n", TenantId, ClientId, ClientSecret, NormalizeThumbprint(ClientCertificateThumbprint));
    }

    /// <summary>
    /// Microsoft Graph (v1.0) への送信。トークンの取得と持ち回り・やり直し・エラーの分類を受け持つ (SharePoint のコネクターと Teams の通知が共用する)。
    /// 宛先は https://graph.microsoft.com/ だけ (応答の次ページの URL もここで始まるものだけ送る。トークンをほかの宛先へ送らない)。リダイレクトには従わない。
    /// </summary>
    sealed class GraphClient
    {
        internal const string GraphRoot = "https://graph.microsoft.com/v1.0/";
        const string GraphOrigin = "https://graph.microsoft.com/";
        const string Scope = "https://graph.microsoft.com/.default";
        const int MaxAttempts = 4;
        //待てと言われた時間がこれより長ければ待たずにエラーにする
        static readonly TimeSpan MaxRetryAfter = TimeSpan.FromSeconds(60);
        //トークンは期限のこの時間前に取り直す
        static readonly TimeSpan TokenMargin = TimeSpan.FromMinutes(5);

        readonly HttpClient _http;
        readonly GraphCredential _credential;
        readonly string _service;
        readonly SemaphoreSlim _tokenLock = new(1, 1);
        volatile string? _token;
        //証明書ストアから見つけた証明書 (トークンを取るたびに探し直さない)
        X509Certificate2? _storeCertificate;
        DateTimeOffset _tokenExpires;

        //テストで待ち時間・時刻を差し替える口
        internal Func<TimeSpan, Task> Delay { get; set; } = Task.Delay;
        internal Func<DateTimeOffset> Now { get; set; } = () => DateTimeOffset.UtcNow;

        /// <param name="service">エラーの文言の先頭に入れる呼び名 (SharePoint / Microsoft Teams)。</param>
        /// <param name="handler">HTTP の送信を差し替えるとき (テスト)。null なら既定。</param>
        internal GraphClient(GraphCredential credential, int timeoutSeconds, string service, HttpMessageHandler? handler)
        {
            _credential = credential;
            _service = service;
            _http = handler == null
                ? new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false, PooledConnectionLifetime = TimeSpan.FromMinutes(5) })
                : new HttpClient(handler, false);
            _http.Timeout = TimeSpan.FromSeconds(timeoutSeconds);
        }

        string TokenUrl => "https://login.microsoftonline.com/" + _credential.TenantId + "/oauth2/v2.0/token";

        // ---------------------------------------------------------------- トークン

        async Task<string> GetTokenAsync(CancellationToken cancellationToken)
        {
            //401 の後の取り消し (InvalidateToken) が別のスレッドから入るので、1 回だけ読んで判定する
            var cached = _token;
            if (cached != null && Now() < _tokenExpires) return cached;
            await _tokenLock.WaitAsync(cancellationToken);
            try
            {
                cached = _token;
                if (cached != null && Now() < _tokenExpires) return cached;
                var (token, expiresIn) = await RequestTokenAsync(cancellationToken);
                _token = token;
                _tokenExpires = Now() + TimeSpan.FromSeconds(expiresIn) - TokenMargin;
                return token;
            }
            finally
            {
                _tokenLock.Release();
            }
        }

        void InvalidateToken(string token)
        {
            if (_token == token) _token = null;
        }

        //トークンの要求は何度送っても同じなので、通信の失敗・429・5xx はやり直す
        async Task<(string Token, int ExpiresIn)> RequestTokenAsync(CancellationToken cancellationToken)
        {
            for (var attempt = 1; ; attempt++)
            {
                var form = new Dictionary<string, string>
                {
                    ["client_id"] = _credential.ClientId,
                    ["scope"] = Scope,
                    ["grant_type"] = "client_credentials",
                };
                if (_credential.UsesCertificate)
                {
                    form["client_assertion_type"] = "urn:ietf:params:oauth:client-assertion-type:jwt-bearer";
                    form["client_assertion"] = CreateClientAssertion();
                }
                else
                {
                    form["client_secret"] = _credential.ClientSecret;
                }

                HttpResponseMessage response;
                try
                {
                    using var request = new HttpRequestMessage(HttpMethod.Post, TokenUrl) { Content = new FormUrlEncodedContent(form) };
                    response = await _http.SendAsync(request, cancellationToken);
                }
                catch (Exception e) when (IsTransport(e, cancellationToken))
                {
                    if (attempt < MaxAttempts)
                    {
                        await Delay(GetBackoff(attempt));
                        continue;
                    }
                    throw new M365Exception($"{_service}: could not reach Microsoft Entra ID to sign in (network error or timeout), so nothing was sent to Microsoft 365.", M365ErrorKind.ServiceUnavailable, e);
                }

                using (response)
                {
                    var status = (int)response.StatusCode;
                    if ((status == 429 || 500 <= status) && attempt < MaxAttempts)
                    {
                        await Delay(GetRetryAfter(response) is { } wait && wait <= MaxRetryAfter ? wait : GetBackoff(attempt));
                        continue;
                    }
                    var text = await ReadTextAsync(response, cancellationToken) ?? string.Empty;
                    JsonDocument? json = TryParseObject(text);
                    using (json)
                    {
                        if (response.IsSuccessStatusCode && json != null &&
                            json.RootElement.TryGetProperty("access_token", out var token) && token.ValueKind == JsonValueKind.String && !string.IsNullOrEmpty(token.GetString()))
                        {
                            var expiresIn = json.RootElement.TryGetProperty("expires_in", out var e) && e.TryGetInt32(out var seconds) && 0 < seconds ? seconds : 600;
                            return (token.GetString()!, expiresIn);
                        }
                        var error = json != null && json.RootElement.TryGetProperty("error", out var c) && c.ValueKind == JsonValueKind.String ? c.GetString() : null;
                        var description = json != null && json.RootElement.TryGetProperty("error_description", out var d) && d.ValueKind == JsonValueKind.String ? d.GetString() : null;
                        //説明の 2 行目以降は追跡用の ID と時刻
                        var detail = Shorten((description ?? string.Empty).Split('\r', '\n')[0]);
                        var kind = status == 429 || 500 <= status ? M365ErrorKind.ServiceUnavailable : M365ErrorKind.Authentication;
                        throw new M365Exception($"{_service}: could not sign in to Microsoft Entra ID with the app registration, so nothing was sent to Microsoft 365" +
                            $"{(string.IsNullOrEmpty(detail) ? string.Empty : ": " + detail)} (HTTP {status.ToString(CultureInfo.InvariantCulture)}{(string.IsNullOrEmpty(error) ? string.Empty : ", " + error)}). " +
                            "Check TenantId, ClientId and the client secret or certificate.", kind, response.StatusCode, error, null);
                    }
                }
            }
        }

        //証明書で署名した JWT (クライアントのアサーション)。PS256 + x5t#S256 (証明書の SHA-256 の拇印)
        string CreateClientAssertion()
        {
            var certificate = _credential.Certificate ?? (_storeCertificate ??= FindCertificate(_credential.ClientCertificateThumbprint));
            try
            {
                return CreateClientAssertion(certificate);
            }
            catch (CryptographicException e)
            {
                //秘密鍵を読む権限が無い・鍵が壊れている
                throw new M365Exception($"{_service}: the private key of the certificate of ClientCertificateThumbprint could not be used by this process.", M365ErrorKind.Authentication, e);
            }
        }

        string CreateClientAssertion(X509Certificate2 certificate)
        {
            using var rsa = certificate.GetRSAPrivateKey()
                ?? throw new M365Exception($"{_service}: the certificate of ClientCertificateThumbprint has no RSA private key that this process can use.", M365ErrorKind.Authentication);
            var now = Now();
            var header = new JsonObject
            {
                ["alg"] = "PS256",
                ["typ"] = "JWT",
                ["x5t#S256"] = Base64Url(SHA256.HashData(certificate.RawData)),
            };
            var payload = new JsonObject
            {
                ["aud"] = TokenUrl,
                ["iss"] = _credential.ClientId,
                ["sub"] = _credential.ClientId,
                ["jti"] = Guid.NewGuid().ToString(),
                ["nbf"] = now.ToUnixTimeSeconds(),
                ["exp"] = now.AddMinutes(10).ToUnixTimeSeconds(),
            };
            var unsigned = Base64Url(Encoding.UTF8.GetBytes(header.ToJsonString())) + "." + Base64Url(Encoding.UTF8.GetBytes(payload.ToJsonString()));
            var signature = rsa.SignData(Encoding.ASCII.GetBytes(unsigned), HashAlgorithmName.SHA256, RSASignaturePadding.Pss);
            return unsigned + "." + Base64Url(signature);
        }

        X509Certificate2 FindCertificate(string thumbprint)
        {
            var normalized = GraphCredential.NormalizeThumbprint(thumbprint);
            foreach (var location in new[] { StoreLocation.CurrentUser, StoreLocation.LocalMachine })
            {
                try
                {
                    using var store = new X509Store(StoreName.My, location);
                    store.Open(OpenFlags.ReadOnly | OpenFlags.OpenExistingOnly);
                    X509Certificate2? certificate = null;
                    //使わない証明書は閉じる
                    foreach (var candidate in store.Certificates)
                    {
                        if (certificate == null && candidate.HasPrivateKey && string.Equals(candidate.Thumbprint, normalized, StringComparison.OrdinalIgnoreCase)) certificate = candidate;
                        else candidate.Dispose();
                    }
                    if (certificate != null) return certificate;
                }
                catch (CryptographicException)
                {
                    //そのストアが無い・開けない (次のストアを見る)
                }
            }
            throw new M365Exception($"{_service}: the certificate of ClientCertificateThumbprint (with its private key) was not found in the certificate store of this machine (CurrentUser\\My or LocalMachine\\My).", M365ErrorKind.Authentication);
        }

        internal static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        // ---------------------------------------------------------------- 送信

        //接続が出来る前の失敗 (名前の解決・接続・TLS・プロキシ)。要求は送られていない。分類の無い例外 (HTTP の送信を差し替えたときなど) は「送られたかもしれない」として扱う
        static bool IsNotSent(Exception e)
            => e is HttpRequestException { HttpRequestError: HttpRequestError.NameResolutionError or HttpRequestError.ConnectionError or HttpRequestError.SecureConnectionError or HttpRequestError.ProxyTunnelError };

        //通信の失敗・タイムアウト (呼び出し側が取り消したものは含めない)
        static bool IsTransport(Exception e, CancellationToken cancellationToken)
            => e is HttpRequestException || e is IOException || (e is TaskCanceledException && !cancellationToken.IsCancellationRequested);

        /// <summary>
        /// Microsoft Graph に送る。url は v1.0 からの相対パスか、応答に入っていた次ページの URL (https://graph.microsoft.com/ で始まるものだけ)。
        /// 成功 (2xx) は応答の JSON (本文が無い・JSON のオブジェクトでなければ null)。失敗は M365Exception。
        /// 読み出し (isRead) は 429・502 / 503 / 504・通信の失敗を 3 回までやり直す (待ち時間は Retry-After があればそれ)。
        /// 書き込みは 429 (絞られた = 処理されていない) だけやり直す。送ったあと応答を受け取れなかった・5xx は「結果不明」。
        /// つながる前の失敗 (名前の解決・接続・TLS) とトークンの取得の失敗は何も送られていないので、書き込みでも「結果不明」にしない。
        /// 401 はトークンを取り直して 1 回だけ送り直す。
        /// </summary>
        internal async Task<JsonDocument?> SendAsync(HttpMethod method, string url, JsonNode? body, bool isRead, string? ifMatch = null, CancellationToken cancellationToken = default)
        {
            var absolute = url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ? url : GraphRoot + url;
            if (!absolute.StartsWith(GraphOrigin, StringComparison.OrdinalIgnoreCase))
                throw new M365Exception($"{_service}: Microsoft Graph returned a URL of another host for the next page. It was not followed.", M365ErrorKind.Unknown);
            var bytes = body == null ? null : Encoding.UTF8.GetBytes(body.ToJsonString());
            var tokenRefreshed = false;
            for (var attempt = 1; ; attempt++)
            {
                var token = await GetTokenAsync(cancellationToken);
                HttpResponseMessage response;
                using (var request = new HttpRequestMessage(method, absolute))
                {
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                    request.Headers.Accept.ParseAdd("application/json");
                    if (ifMatch != null) request.Headers.TryAddWithoutValidation("If-Match", ifMatch);
                    if (bytes != null)
                    {
                        request.Content = new ByteArrayContent(bytes);
                        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json") { CharSet = "utf-8" };
                    }
                    try
                    {
                        response = await _http.SendAsync(request, cancellationToken);
                    }
                    catch (Exception e) when (IsTransport(e, cancellationToken))
                    {
                        //書き込みでも、つながる前の失敗なら「結果不明」にしない (送られていない)
                        if (!isRead && IsNotSent(e))
                            throw new M365Exception($"{_service}: could not connect to Microsoft Graph, so nothing was sent.", M365ErrorKind.ServiceUnavailable, e);
                        if (!isRead)
                            throw new M365Exception($"{_service}: the request was sent to Microsoft Graph but no response was received. Whether it was processed is unknown. Check the data in Microsoft 365 before retrying.",
                                M365ErrorKind.WriteResultUnknown, e);
                        if (attempt < MaxAttempts)
                        {
                            await Delay(GetBackoff(attempt));
                            continue;
                        }
                        throw new M365Exception($"{_service}: could not reach Microsoft Graph (network error or timeout).", M365ErrorKind.ServiceUnavailable, e);
                    }
                }

                using (response)
                {
                    var status = (int)response.StatusCode;
                    //トークンが期限切れ・取り消し (処理されていない)。取り直して 1 回だけ送り直す
                    if (status == 401 && !tokenRefreshed)
                    {
                        tokenRefreshed = true;
                        InvalidateToken(token);
                        attempt--;
                        continue;
                    }
                    var isThrottled = status == 429;
                    var isTemporary = response.StatusCode is HttpStatusCode.BadGateway or HttpStatusCode.ServiceUnavailable or HttpStatusCode.GatewayTimeout;
                    if ((isThrottled || (isRead && isTemporary)) && attempt < MaxAttempts)
                    {
                        var wait = GetRetryAfter(response) ?? GetBackoff(attempt);
                        if (wait <= MaxRetryAfter)
                        {
                            await Delay(wait);
                            continue;
                        }
                    }

                    var text = await ReadTextAsync(response, cancellationToken);
                    if (text == null)
                    {
                        if (!isRead && response.IsSuccessStatusCode)
                            throw new M365Exception($"{_service}: the response of Microsoft Graph could not be read. Whether the write was processed is unknown. Check the data in Microsoft 365 before retrying.", M365ErrorKind.WriteResultUnknown, response.StatusCode, null, GetRequestId(response, null));
                        throw new M365Exception($"{_service}: the response of Microsoft Graph could not be read.", isRead ? M365ErrorKind.ServiceUnavailable : M365ErrorKind.WriteResultUnknown, response.StatusCode, null, GetRequestId(response, null));
                    }
                    var json = TryParseObject(text);
                    if (response.IsSuccessStatusCode) return json;

                    using (json)
                    {
                        string? code = null, message = null;
                        JsonElement error = default;
                        if (json != null && json.RootElement.TryGetProperty("error", out error) && error.ValueKind == JsonValueKind.Object)
                        {
                            code = error.TryGetProperty("code", out var c) && c.ValueKind == JsonValueKind.String ? c.GetString() : null;
                            message = error.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.String ? m.GetString() : null;
                        }
                        var requestId = GetRequestId(response, error.ValueKind == JsonValueKind.Object ? error : null);
                        var kind = status switch
                        {
                            401 => M365ErrorKind.Authentication,
                            403 => M365ErrorKind.Forbidden,
                            404 => M365ErrorKind.NotFound,
                            409 or 412 => M365ErrorKind.Conflict,
                            429 => M365ErrorKind.ServiceUnavailable,
                            _ when 500 <= status => isRead ? M365ErrorKind.ServiceUnavailable : M365ErrorKind.WriteResultUnknown,
                            _ when 400 <= status => M365ErrorKind.InvalidRequest,
                            _ when 300 <= status => M365ErrorKind.Unknown,
                            _ => M365ErrorKind.Unknown,
                        };
                        var detail = new StringBuilder(_service).Append(": ");
                        detail.Append(string.IsNullOrEmpty(message) ? "Microsoft Graph returned an error" : Shorten(message!));
                        detail.Append(" (HTTP ").Append(status.ToString(CultureInfo.InvariantCulture));
                        if (!string.IsNullOrEmpty(code)) detail.Append(", ").Append(code);
                        if (!string.IsNullOrEmpty(requestId)) detail.Append(", request-id ").Append(requestId);
                        detail.Append(").");
                        if (kind == M365ErrorKind.WriteResultUnknown) detail.Append(" Whether the write was processed is unknown. Check the data in Microsoft 365 before retrying.");
                        if (300 <= status && status < 400) detail.Append(" Redirects are not followed.");
                        throw new M365Exception(detail.ToString(), kind, response.StatusCode, code, requestId);
                    }
                }
            }
        }

        static async Task<string?> ReadTextAsync(HttpResponseMessage response, CancellationToken cancellationToken)
        {
            try
            {
                return await response.Content.ReadAsStringAsync(cancellationToken);
            }
            catch (Exception e) when (IsTransport(e, cancellationToken))
            {
                return null;
            }
        }

        static JsonDocument? TryParseObject(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            try
            {
                var json = JsonDocument.Parse(text);
                if (json.RootElement.ValueKind == JsonValueKind.Object) return json;
                json.Dispose();
            }
            catch (JsonException)
            {
            }
            return null;
        }

        static string? GetRequestId(HttpResponseMessage response, JsonElement? error)
        {
            if (response.Headers.TryGetValues("request-id", out var values)) return values.FirstOrDefault();
            if (error is { } e && e.TryGetProperty("innerError", out var inner) && inner.ValueKind == JsonValueKind.Object &&
                inner.TryGetProperty("request-id", out var id) && id.ValueKind == JsonValueKind.String) return id.GetString();
            return null;
        }

        static TimeSpan? GetRetryAfter(HttpResponseMessage response)
        {
            var retryAfter = response.Headers.RetryAfter;
            if (retryAfter?.Delta is { } delta) return delta < TimeSpan.Zero ? TimeSpan.Zero : delta;
            if (retryAfter?.Date is { } date)
            {
                var wait = date - DateTimeOffset.UtcNow;
                return wait < TimeSpan.Zero ? TimeSpan.Zero : wait;
            }
            return null;
        }

        static string Shorten(string text) => text.Length <= 500 ? text : text[..500] + "...";

        static TimeSpan GetBackoff(int attempt)
            => TimeSpan.FromSeconds(Math.Pow(2, attempt - 1)) + TimeSpan.FromMilliseconds(Random.Shared.Next(0, 250));
    }
}
