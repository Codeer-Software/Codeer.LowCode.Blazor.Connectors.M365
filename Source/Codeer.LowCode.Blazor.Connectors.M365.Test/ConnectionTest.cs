using Codeer.LowCode.Blazor.Connectors.M365.Server;
using Codeer.LowCode.Blazor.Connectors.M365.Test.Harness;
using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json.Nodes;

namespace Codeer.LowCode.Blazor.Connectors.M365.Test
{
    /// <summary>Microsoft Graph への送信: トークン・やり直し・エラーの分類。</summary>
    public class ConnectionTest
    {
        FakeGraph _fake = null!;
        List<TimeSpan> _delays = null!;
        GraphClient _graph = null!;

        const string Url = "sites/x/lists/y/items";

        [TearDown]
        public void TearDown() => _fake.Dispose();

        [SetUp]
        public void SetUp()
        {
            _fake = new FakeGraph();
            _delays = new List<TimeSpan>();
            _graph = Create(new GraphCredential { TenantId = FakeHarness.TenantId, ClientId = FakeHarness.ClientId, ClientSecret = FakeHarness.ClientSecret });
            //既定の応答は 404 なので、行の一覧に空の応答を返しておく
            _fake.Override(e => !e.IsToken && e.Method == "GET", _ => FakeGraph.Json(HttpStatusCode.OK, new JsonObject { ["value"] = new JsonArray() }), int.MaxValue);
        }

        GraphClient Create(GraphCredential credential) => new(credential, 100, "SharePoint", _fake)
        {
            Delay = e =>
            {
                _delays.Add(e);
                return Task.CompletedTask;
            },
        };

        //先に登録した応答が優先されるように、SetUp の既定の前に差し込む
        void First(Func<RecordedRequest, bool> match, Func<RecordedRequest, HttpResponseMessage> respond, int times = 1)
        {
            var fake = new FakeGraph();
            _fake = fake;
            _fake.Override(match, respond, times);
            _fake.Override(e => !e.IsToken && e.Method == "GET", _ => FakeGraph.Json(HttpStatusCode.OK, new JsonObject { ["value"] = new JsonArray() }), int.MaxValue);
            _fake.Override(e => !e.IsToken, _ => new HttpResponseMessage(HttpStatusCode.NoContent), int.MaxValue);
            _graph = Create(new GraphCredential { TenantId = FakeHarness.TenantId, ClientId = FakeHarness.ClientId, ClientSecret = FakeHarness.ClientSecret });
        }

        Task<System.Text.Json.JsonDocument?> ReadAsync() => _graph.SendAsync(HttpMethod.Get, Url, null, true);
        Task<System.Text.Json.JsonDocument?> WriteAsync() => _graph.SendAsync(HttpMethod.Post, Url, new JsonObject { ["fields"] = new JsonObject() }, false);

        [Test]
        public async Task トークンはシークレットで取り使い回す()
        {
            await ReadAsync();
            await ReadAsync();

            var token = _fake.TokenRequests.Single();
            Assert.That(token.Url, Is.EqualTo("https://login.microsoftonline.com/contoso.onmicrosoft.com/oauth2/v2.0/token"));
            Assert.That(token.Form, Is.EqualTo(new Dictionary<string, string>
            {
                ["client_id"] = FakeHarness.ClientId,
                ["scope"] = "https://graph.microsoft.com/.default",
                ["grant_type"] = "client_credentials",
                ["client_secret"] = FakeHarness.ClientSecret,
            }));
            Assert.That(_fake.GraphRequests.Select(e => e.Header("Authorization")), Is.EqualTo(new[] { "Bearer token-1", "Bearer token-1" }));
            Assert.That(_fake.GraphRequests[0].Url, Is.EqualTo("https://graph.microsoft.com/v1.0/" + Url));
        }

        [Test]
        public async Task トークンは期限の前に取り直す()
        {
            var now = DateTimeOffset.UtcNow;
            _graph.Now = () => now;
            await ReadAsync();
            now += TimeSpan.FromMinutes(54);
            await ReadAsync();
            Assert.That(_fake.TokenRequests, Has.Count.EqualTo(1));
            now += TimeSpan.FromMinutes(2);
            await ReadAsync();
            Assert.That(_fake.TokenRequests, Has.Count.EqualTo(2));
        }

        [Test]
        public async Task 証明書ではPS256で署名したアサーションを送る()
        {
            using var rsa = RSA.Create(2048);
            var request = new CertificateRequest("CN=clb-m365-test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
            _graph = Create(new GraphCredential { TenantId = FakeHarness.TenantId, ClientId = FakeHarness.ClientId, Certificate = certificate });

            await ReadAsync();

            var form = _fake.TokenRequests.Single().Form;
            Assert.That(form.ContainsKey("client_secret"), Is.False);
            Assert.That(form["client_assertion_type"], Is.EqualTo("urn:ietf:params:oauth:client-assertion-type:jwt-bearer"));
            var parts = form["client_assertion"].Split('.');
            Assert.That(parts, Has.Length.EqualTo(3));
            var header = JsonNode.Parse(Decode(parts[0]))!;
            var payload = JsonNode.Parse(Decode(parts[1]))!;
            Assert.That(header["alg"]!.GetValue<string>(), Is.EqualTo("PS256"));
            Assert.That(header["x5t#S256"]!.GetValue<string>(), Is.EqualTo(GraphClient.Base64Url(SHA256.HashData(certificate.RawData))));
            Assert.That(payload["aud"]!.GetValue<string>(), Is.EqualTo("https://login.microsoftonline.com/contoso.onmicrosoft.com/oauth2/v2.0/token"));
            Assert.That((payload["iss"]!.GetValue<string>(), payload["sub"]!.GetValue<string>()), Is.EqualTo((FakeHarness.ClientId, FakeHarness.ClientId)));
            Assert.That(payload["exp"]!.GetValue<long>(), Is.GreaterThan(payload["nbf"]!.GetValue<long>()));
            using var publicKey = certificate.GetRSAPublicKey()!;
            Assert.That(publicKey.VerifyData(Encoding.ASCII.GetBytes(parts[0] + "." + parts[1]), Decode(parts[2]), HashAlgorithmName.SHA256, RSASignaturePadding.Pss), Is.True);
        }

        static byte[] Decode(string text)
        {
            text = text.Replace('-', '+').Replace('_', '/');
            return Convert.FromBase64String(text.PadRight(text.Length + (4 - text.Length % 4) % 4, '='));
        }

        [Test]
        public void トークンが取れなければ認証のエラーで何も送らない()
        {
            First(e => e.IsToken, _ => FakeGraph.Json(HttpStatusCode.Unauthorized, new JsonObject
            {
                ["error"] = "invalid_client",
                ["error_description"] = "AADSTS7000215: Invalid client secret provided.\r\nTrace ID: abc",
            }));

            var e = Assert.ThrowsAsync<M365Exception>(WriteAsync)!;
            Assert.That(e.Kind, Is.EqualTo(M365ErrorKind.Authentication));
            Assert.That(e.Message, Does.Contain("AADSTS7000215").And.Not.Contain("Trace ID").And.Not.Contain(FakeHarness.ClientSecret));
            Assert.That(_fake.GraphRequests, Is.Empty);
        }

        [Test]
        public async Task 認証切れは1回だけトークンを取り直して送り直す()
        {
            First(e => !e.IsToken, _ => FakeGraph.Error(HttpStatusCode.Unauthorized, "InvalidAuthenticationToken", "expired"));

            await WriteAsync();

            Assert.That(_fake.TokenRequests, Has.Count.EqualTo(2));
            Assert.That(_fake.GraphRequests.Select(e => e.Header("Authorization")), Is.EqualTo(new[] { "Bearer token-1", "Bearer token-2" }));
        }

        [Test]
        public void 認証切れが続けば認証のエラー()
        {
            First(e => !e.IsToken, _ => FakeGraph.Error(HttpStatusCode.Unauthorized, "InvalidAuthenticationToken", "expired"), 2);
            var e = Assert.ThrowsAsync<M365Exception>(ReadAsync)!;
            Assert.That(e.Kind, Is.EqualTo(M365ErrorKind.Authentication));
            Assert.That(_fake.GraphRequests, Has.Count.EqualTo(2));
        }

        static HttpResponseMessage Throttled(int? retryAfterSeconds)
        {
            var response = FakeGraph.Error((HttpStatusCode)429, "activityLimitReached", "throttled");
            if (retryAfterSeconds is { } seconds) response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(seconds));
            return response;
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task 絞られたら言われた時間を待って送り直す(bool isRead)
        {
            First(e => !e.IsToken, _ => Throttled(7), 2);

            if (isRead) await ReadAsync();
            else await WriteAsync();

            Assert.That(_delays, Is.EqualTo(new[] { TimeSpan.FromSeconds(7), TimeSpan.FromSeconds(7) }));
            Assert.That(_fake.GraphRequests, Has.Count.EqualTo(3));
        }

        [Test]
        public void 絞られ続けたら4回でやめる()
        {
            First(e => !e.IsToken, _ => Throttled(1), 10);
            var e = Assert.ThrowsAsync<M365Exception>(ReadAsync)!;
            Assert.That(e.Kind, Is.EqualTo(M365ErrorKind.ServiceUnavailable));
            Assert.That(_fake.GraphRequests, Has.Count.EqualTo(4));
        }

        [Test]
        public void 待ち時間が長すぎれば待たずにエラー()
        {
            First(e => !e.IsToken, _ => Throttled(600), 10);
            Assert.ThrowsAsync<M365Exception>(ReadAsync);
            Assert.That(_delays, Is.Empty);
            Assert.That(_fake.GraphRequests, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task 読み出しは一時的なエラーと通信の失敗をやり直す()
        {
            var count = 0;
            First(e => !e.IsToken, _ => ++count == 1 ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) : throw new HttpRequestException("reset"), 2);

            await ReadAsync();

            Assert.That(_fake.GraphRequests, Has.Count.EqualTo(3));
            Assert.That(_delays, Has.Count.EqualTo(2));
        }

        [Test]
        public void 書き込みのサーバーエラーはやり直さず結果不明()
        {
            First(e => !e.IsToken, _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable), 5);
            var e = Assert.ThrowsAsync<M365Exception>(WriteAsync)!;
            Assert.That(e.Kind, Is.EqualTo(M365ErrorKind.WriteResultUnknown));
            Assert.That(_fake.GraphRequests, Has.Count.EqualTo(1));
        }

        [Test]
        public void 書き込みで応答を受け取れなければやり直さず結果不明()
        {
            First(e => !e.IsToken, _ => throw new HttpRequestException("reset"), 5);
            var e = Assert.ThrowsAsync<M365Exception>(WriteAsync)!;
            Assert.That(e.Kind, Is.EqualTo(M365ErrorKind.WriteResultUnknown));
            Assert.That(_fake.GraphRequests, Has.Count.EqualTo(1));
        }

        [Test]
        public void 書き込みでもつながる前の失敗は結果不明にしない()
        {
            First(e => !e.IsToken, _ => throw new HttpRequestException(HttpRequestError.NameResolutionError, "dns"), 5);
            var e = Assert.ThrowsAsync<M365Exception>(WriteAsync)!;
            Assert.That(e.Kind, Is.EqualTo(M365ErrorKind.ServiceUnavailable));
        }

        [TestCase(HttpStatusCode.Forbidden, M365ErrorKind.Forbidden)]
        [TestCase(HttpStatusCode.NotFound, M365ErrorKind.NotFound)]
        [TestCase(HttpStatusCode.BadRequest, M365ErrorKind.InvalidRequest)]
        [TestCase(HttpStatusCode.PreconditionFailed, M365ErrorKind.Conflict)]
        public void エラーの分類(HttpStatusCode status, M365ErrorKind kind)
        {
            First(e => !e.IsToken, _ => FakeGraph.Error(status, "someCode", "some message"));
            var e = Assert.ThrowsAsync<M365Exception>(WriteAsync)!;
            Assert.That((e.Kind, e.StatusCode, e.ErrorCode, e.RequestId), Is.EqualTo((kind, (HttpStatusCode?)status, "someCode", "req-1")));
            Assert.That(e.Message, Does.StartWith("SharePoint: some message"));
        }

        [Test]
        public void ほかの宛先の次ページのURLには送らない()
        {
            var e = Assert.ThrowsAsync<M365Exception>(() => _graph.SendAsync(HttpMethod.Get, "https://graph.microsoft.com.example.com/v1.0/x", null, true))!;
            Assert.That(e.Kind, Is.EqualTo(M365ErrorKind.Unknown));
            Assert.That(_fake.Requests, Is.Empty);
        }

        [Test]
        public async Task 並行の要求でもトークンは1回だけ取る()
        {
            await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => Task.Run(ReadAsync)));
            Assert.That(_fake.TokenRequests, Has.Count.EqualTo(1));
            Assert.That(_fake.GraphRequests.All(e => e.Header("Authorization") == "Bearer token-1"), Is.True);
        }

        [Test]
        public void リダイレクトには従わない()
        {
            First(e => !e.IsToken, _ => new HttpResponseMessage(HttpStatusCode.Redirect) { Headers = { Location = new Uri("https://example.com/") } });
            Assert.ThrowsAsync<M365Exception>(ReadAsync);
            Assert.That(_fake.Requests.All(e => e.Host != "example.com"), Is.True);
        }
    }
}
