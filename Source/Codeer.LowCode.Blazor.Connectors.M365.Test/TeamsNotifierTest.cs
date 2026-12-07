using Codeer.LowCode.Blazor.Connectors.M365.Server;
using Codeer.LowCode.Blazor.Connectors.M365.Test.Harness;
using System.Net;

namespace Codeer.LowCode.Blazor.Connectors.M365.Test
{
    /// <summary>Teams の利用者のアクティビティへの通知。</summary>
    public class TeamsNotifierTest
    {
        const string TeamsAppId = "44444444-4444-4444-4444-444444444444";
        const string UserId = "55555555-5555-5555-5555-555555555555";

        FakeGraph _fake = null!;
        List<TimeSpan> _delays = null!;
        TeamsNotifier _notifier = null!;

        [TearDown]
        public void TearDown() => _fake.Dispose();

        [SetUp]
        public void SetUp()
        {
            _fake = new FakeGraph();
            _delays = new List<TimeSpan>();
            _notifier = new TeamsNotifier(Settings(), _fake)
            {
                Delay = e =>
                {
                    _delays.Add(e);
                    return Task.CompletedTask;
                },
            };
        }

        static TeamsNotificationSettings Settings(Action<TeamsNotificationSettings>? edit = null)
        {
            var settings = new TeamsNotificationSettings { TenantId = FakeHarness.TenantId, ClientId = FakeHarness.ClientId, ClientSecret = FakeHarness.ClientSecret, TeamsAppId = TeamsAppId };
            edit?.Invoke(settings);
            return settings;
        }

        static TeamsActivityNotification Notification(Action<TeamsActivityNotification>? edit = null)
        {
            var notification = new TeamsActivityNotification
            {
                RecipientUserId = UserId,
                ActivityType = "mentioned",
                TopicText = "点検記録 #12",
                PreviewText = "確認をお願いします",
                TemplateParameters = { ["senderName"] = "山田" },
                TabEntityId = "app",
                SubEntityId = "/Inspection/12?x=1&y=あ",
            };
            edit?.Invoke(notification);
            return notification;
        }

        [Test]
        public async Task 通知の要求の形()
        {
            var result = await _notifier.SendAsync(Notification());

            Assert.That((result.Status, result.ErrorKind), Is.EqualTo((TeamsNotificationStatus.Sent, (M365ErrorKind?)null)));
            var request = _fake.GraphRequests.Single();
            Assert.That((request.Method, request.Path), Is.EqualTo(("POST", $"users/{UserId}/teamwork/sendActivityNotification")));
            var body = request.Json;
            Assert.That(body["activityType"]!.GetValue<string>(), Is.EqualTo("mentioned"));
            Assert.That(body["topic"]!["source"]!.GetValue<string>(), Is.EqualTo("text"));
            Assert.That(body["topic"]!["value"]!.GetValue<string>(), Is.EqualTo("点検記録 #12"));
            Assert.That(body["previewText"]!["content"]!.GetValue<string>(), Is.EqualTo("確認をお願いします"));
            Assert.That(body["templateParameters"]!.ToJsonString(), Is.EqualTo("[{\"name\":\"senderName\",\"value\":\"\\u5C71\\u7530\"}]"));
            Assert.That(body.ContainsKey("chainId"), Is.False);
            //宛先は URL で決まる (本文に recipient は要らない)
            Assert.That(body.ContainsKey("recipient"), Is.False);
        }

        [Test]
        public async Task 開く先はTeamsアプリのタブへのリンクで画面を表す値はcontextで渡す()
        {
            await _notifier.SendAsync(Notification());

            var url = new Uri(_fake.GraphRequests.Single().Json["topic"]!["webUrl"]!.GetValue<string>());
            Assert.That(url.GetLeftPart(UriPartial.Path), Is.EqualTo($"https://teams.microsoft.com/l/entity/{TeamsAppId}/app"));
            var context = Uri.UnescapeDataString(url.Query["?context=".Length..]);
            Assert.That(System.Text.Json.Nodes.JsonNode.Parse(context)!["subEntityId"]!.GetValue<string>(), Is.EqualTo("/Inspection/12?x=1&y=あ"));
            //リンクの中に生の & や # が出ない
            Assert.That(url.Query.Count(c => c == '&'), Is.EqualTo(0));
        }

        [Test]
        public async Task 画面を表す値が無ければcontextを付けず送り直しの番号は付ける()
        {
            await _notifier.SendAsync(Notification(e => { e.SubEntityId = null; e.ChainId = 42; e.PreviewText = string.Empty; }));

            var body = _fake.GraphRequests.Single().Json;
            Assert.That(body["topic"]!["webUrl"]!.GetValue<string>(), Is.EqualTo($"https://teams.microsoft.com/l/entity/{TeamsAppId}/app"));
            Assert.That(body["chainId"]!.GetValue<long>(), Is.EqualTo(42));
            Assert.That(body.ContainsKey("previewText"), Is.False);
        }

        [Test]
        public async Task 宛先はUPNでも書けてURLのパスとしてエンコードする()
        {
            var result = await _notifier.SendAsync(Notification(e => e.RecipientUserId = "taro_example.com#EXT#@contoso.onmicrosoft.com"));

            Assert.That(result.Status, Is.EqualTo(TeamsNotificationStatus.Sent));
            Assert.That(_fake.GraphRequests.Single().Url,
                Is.EqualTo("https://graph.microsoft.com/v1.0/users/taro_example.com%23EXT%23%40contoso.onmicrosoft.com/teamwork/sendActivityNotification"));
        }

        [Test]
        public async Task 誤った通知は送らずに失敗で返す()
        {
            var results = new[]
            {
                await _notifier.SendAsync(Notification(e => e.RecipientUserId = "yamada")),
                await _notifier.SendAsync(Notification(e => e.RecipientUserId = "yamada/x@example.com")),
                await _notifier.SendAsync(Notification(e => e.SubEntityId = new string('a', 2048))),
                await _notifier.SendAsync(Notification(e => e.ActivityType = "a b")),
                await _notifier.SendAsync(Notification(e => e.TabEntityId = "a/b")),
                await _notifier.SendAsync(Notification(e => e.TopicText = " ")),
                await _notifier.SendAsync(Notification(e => { e.ActivityType = null!; e.TabEntityId = null!; e.TopicText = null!; e.RecipientUserId = null!; })),
                await _notifier.SendAsync(null!),
            };

            Assert.That(results.Select(e => (e.Status, e.ErrorKind)), Is.All.EqualTo((TeamsNotificationStatus.Failed, (M365ErrorKind?)M365ErrorKind.InvalidRequest)));
            Assert.That(_fake.Requests, Is.Empty);
        }

        [Test]
        public async Task 断られたら例外にせず失敗で返す()
        {
            _fake.Override(e => !e.IsToken, _ => FakeGraph.Error(HttpStatusCode.Forbidden, "Forbidden", "Application is not installed for the user."));

            var result = await _notifier.SendAsync(Notification());

            Assert.That((result.Status, result.ErrorKind), Is.EqualTo((TeamsNotificationStatus.Failed, (M365ErrorKind?)M365ErrorKind.Forbidden)));
            Assert.That(result.Message, Does.StartWith("Microsoft Teams: Application is not installed"));
        }

        [Test]
        public async Task 絞られたら待って送り直す()
        {
            _fake.Override(e => !e.IsToken, _ =>
            {
                var response = FakeGraph.Error((HttpStatusCode)429, "TooManyRequests", "throttled");
                response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(3));
                return response;
            });

            var result = await _notifier.SendAsync(Notification());

            Assert.That(result.Status, Is.EqualTo(TeamsNotificationStatus.Sent));
            Assert.That(_delays, Is.EqualTo(new[] { TimeSpan.FromSeconds(3) }));
            Assert.That(_fake.GraphRequests, Has.Count.EqualTo(2));
        }

        [Test]
        public async Task 応答を受け取れなければ送り直さず結果不明で返す()
        {
            _fake.Throw(e => !e.IsToken, () => new HttpRequestException("reset"), 5);

            var result = await _notifier.SendAsync(Notification());

            Assert.That((result.Status, result.ErrorKind), Is.EqualTo((TeamsNotificationStatus.Unknown, (M365ErrorKind?)M365ErrorKind.WriteResultUnknown)));
            Assert.That(_fake.GraphRequests, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task サインインできなければ失敗で返しシークレットを文言に出さない()
        {
            _fake.Override(e => e.IsToken, _ => FakeGraph.Json(HttpStatusCode.Unauthorized, new System.Text.Json.Nodes.JsonObject { ["error"] = "invalid_client", ["error_description"] = "bad secret" }));

            var result = await _notifier.SendAsync(Notification());

            Assert.That((result.Status, result.ErrorKind), Is.EqualTo((TeamsNotificationStatus.Failed, (M365ErrorKind?)M365ErrorKind.Authentication)));
            Assert.That(result.Message, Does.Not.Contain(FakeHarness.ClientSecret));
        }

        [TestCase("")]
        [TestCase("my-app")]
        public void TeamsアプリのIDが誤っていれば作るときに例外(string teamsAppId)
        {
            var e = Assert.Throws<M365Exception>(() => new TeamsNotifier(Settings(s => s.TeamsAppId = teamsAppId)))!;
            Assert.That(e.Message, Does.Contain("TeamsAppId"));
        }
    }
}
