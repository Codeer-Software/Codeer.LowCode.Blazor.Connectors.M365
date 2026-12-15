using Codeer.LowCode.Blazor.Connectors.M365.Extras;
using Codeer.LowCode.Blazor.Connectors.M365.Server;
using Codeer.LowCode.Blazor.Connectors.M365.Test.Harness;
using Codeer.LowCode.Blazor.Extras.Server.Notification;
using System.Net;
using System.Text.Json.Nodes;

namespace Codeer.LowCode.Blazor.Connectors.M365.Test
{
    /// <summary>メンションの通知 (Extras の届け方の口 IPersonalNotifier) を Teams のアクティビティに出す届け方。</summary>
    public class TeamsMentionNotifierTest
    {
        const string TeamsAppId = "44444444-4444-4444-4444-444444444444";
        const string Upn = "sato@contoso.example";

        FakeGraph _fake = null!;
        List<TimeSpan> _delays = null!;
        TeamsNotifier _teams = null!;

        [TearDown]
        public void TearDown() => _fake.Dispose();

        [SetUp]
        public void SetUp()
        {
            _fake = new FakeGraph();
            _delays = new List<TimeSpan>();
            _teams = new TeamsNotifier(new TeamsNotificationSettings
            {
                TenantId = FakeHarness.TenantId,
                ClientId = FakeHarness.ClientId,
                ClientSecret = FakeHarness.ClientSecret,
                TeamsAppId = TeamsAppId,
            }, _fake)
            {
                Delay = e =>
                {
                    _delays.Add(e);
                    return Task.CompletedTask;
                },
            };
        }

        //Example と同じ形: タブに渡す値は、アプリの中のパス
        IPersonalNotifier Notifier(Action<TeamsMentionNotifierSettings>? edit = null)
        {
            var settings = new TeamsMentionNotifierSettings { SubEntityIdFormat = "/Main/{ModuleName}/{RecordId}" };
            edit?.Invoke(settings);
            return new TeamsMentionNotifier(_teams, settings);
        }

        //Extras の MentionApi が渡す形 (宛先は、デザインで指定した宛先の項目の値)
        static PersonalNotification Mention(string recipientAddress = Upn, string recordId = "12", string senderName = "山田", string kind = PersonalNotificationKinds.Mention) => new()
        {
            Kind = kind,
            RecipientAddress = recipientAddress,
            RecipientUserId = "2",
            RecipientDisplayName = "佐藤",
            SenderUserId = "1",
            SenderDisplayName = senderName,
            ModuleName = "Project",
            RecordId = recordId,
            FieldName = "Body",
        };

        static string? SubEntityId(RecordedRequest request)
        {
            var url = new Uri(request.Json["topic"]!["webUrl"]!.GetValue<string>());
            if (url.Query.Length == 0) return null;
            return JsonNode.Parse(Uri.UnescapeDataString(url.Query["?context=".Length..]))!["subEntityId"]!.GetValue<string>();
        }

        [Test]
        public async Task メンションの通知の要求の形()
        {
            var result = await Notifier().SendAsync(Mention(), CancellationToken.None);

            Assert.That((result.Status, result.Message), Is.EqualTo((PersonalNotifyStatus.Sent, string.Empty)));
            var request = _fake.GraphRequests.Single();
            //宛先は、宛先の項目の値 (UPN)
            Assert.That(request.Url, Is.EqualTo("https://graph.microsoft.com/v1.0/users/sato%40contoso.example/teamwork/sendActivityNotification"));
            var body = request.Json;
            Assert.That(body["activityType"]!.GetValue<string>(), Is.EqualTo("mentioned"));
            //文面に入るのは送った人の名前だけ。題は元のレコードのモジュール名
            var parameter = body["templateParameters"]!.AsArray().Single()!;
            Assert.That((parameter["name"]!.GetValue<string>(), parameter["value"]!.GetValue<string>()), Is.EqualTo(("senderName", "山田")));
            Assert.That(body["topic"]!["value"]!.GetValue<string>(), Is.EqualTo("Project"));
            Assert.That(body.ContainsKey("previewText"), Is.False);
            Assert.That(body.ContainsKey("chainId"), Is.False);
            //クリックで開くのは、Teams アプリのタブ。開く画面はタブに渡す値で表す
            Assert.That(new Uri(body["topic"]!["webUrl"]!.GetValue<string>()).GetLeftPart(UriPartial.Path), Is.EqualTo($"https://teams.microsoft.com/l/entity/{TeamsAppId}/app"));
            Assert.That(SubEntityId(request), Is.EqualTo("/Main/Project/12"));
        }

        [Test]
        public async Task 宛先はオブジェクトIDでもよい()
        {
            var result = await Notifier().SendAsync(Mention("55555555-5555-5555-5555-555555555555"), CancellationToken.None);

            Assert.That(result.Status, Is.EqualTo(PersonalNotifyStatus.Sent));
            Assert.That(_fake.GraphRequests.Single().Path, Is.EqualTo("users/55555555-5555-5555-5555-555555555555/teamwork/sendActivityNotification"));
        }

        [Test]
        public async Task 既定の設定ではタブに値を渡さない()
        {
            var result = await new TeamsMentionNotifier(_teams).SendAsync(Mention(), CancellationToken.None);

            Assert.That(result.Status, Is.EqualTo(PersonalNotifyStatus.Sent));
            var request = _fake.GraphRequests.Single();
            Assert.That(request.Json["topic"]!["webUrl"]!.GetValue<string>(), Is.EqualTo($"https://teams.microsoft.com/l/entity/{TeamsAppId}/app"));
            Assert.That(SubEntityId(request), Is.Null);
        }

        [Test]
        public async Task タブに渡す値のひな型にはパスの区切りとしてエンコードした値が入る()
        {
            await Notifier(e => e.SubEntityIdFormat = "/Main/{ModuleName}/{RecordId}?field={FieldName}").SendAsync(Mention(recordId: "a/b?c 1{ModuleName}"), CancellationToken.None);

            //入れた値の中の {名前} は置き換えない
            Assert.That(SubEntityId(_fake.GraphRequests.Single()), Is.EqualTo("/Main/Project/a%2Fb%3Fc%201%7BModuleName%7D?field=Body"));
        }

        [Test]
        public async Task 題のひな型には値がそのまま入る()
        {
            await Notifier(e => e.TopicTextFormat = "{ModuleName} #{RecordId} ({FieldName}) {Other}").SendAsync(Mention(recordId: "a/b"), CancellationToken.None);

            Assert.That(_fake.GraphRequests.Single().Json["topic"]!["value"]!.GetValue<string>(), Is.EqualTo("Project #a/b (Body) {Other}"));
        }

        [Test]
        public async Task 題とタブに渡す値はホストが自分で作れる()
        {
            var notifier = Notifier(e =>
            {
                e.CreateTopicText = n => n.ModuleName == "Project" ? "案件" : n.ModuleName;
                e.CreateSubEntityId = n => $"/Sales/{n.ModuleName}/{n.RecordId}";
            });
            await notifier.SendAsync(Mention(), CancellationToken.None);

            var request = _fake.GraphRequests.Single();
            Assert.That(request.Json["topic"]!["value"]!.GetValue<string>(), Is.EqualTo("案件"));
            Assert.That(SubEntityId(request), Is.EqualTo("/Sales/Project/12"));

            //null を返せば、タブに値を渡さない
            await Notifier(e => e.CreateSubEntityId = _ => null).SendAsync(Mention(), CancellationToken.None);
            Assert.That(SubEntityId(_fake.GraphRequests.Last()), Is.Null);
        }

        [Test]
        public async Task ホストの作り方が例外を出せば送らずに失敗で返す()
        {
            var results = new[]
            {
                await Notifier(e => e.CreateTopicText = _ => throw new InvalidOperationException("no title")).SendAsync(Mention(), CancellationToken.None),
                await Notifier(e => e.CreateSubEntityId = _ => throw new InvalidOperationException("no page")).SendAsync(Mention(), CancellationToken.None),
            };

            Assert.That(results.Select(e => e.Status), Is.All.EqualTo(PersonalNotifyStatus.Failed));
            Assert.That(results[0].Message, Does.Contain("no title"));
            Assert.That(results[1].Message, Does.Contain("no page"));
            Assert.That(_fake.Requests, Is.Empty);
        }

        [TestCase("")]
        [TestCase(" ")]
        public async Task 送った人の表示名が空なら代わりの名前を入れる(string senderName)
        {
            await Notifier().SendAsync(Mention(senderName: senderName), CancellationToken.None);
            await Notifier(e => e.UnknownSenderName = "だれか").SendAsync(Mention(senderName: senderName), CancellationToken.None);

            Assert.That(_fake.GraphRequests.Select(e => e.Json["templateParameters"]![0]!["value"]!.GetValue<string>()), Is.EqualTo(new[] { "?", "だれか" }));
        }

        [Test]
        public async Task マニフェストに合わせて種類と名前とタブを変えられる()
        {
            var notifier = Notifier(e =>
            {
                e.ActivityType = "recordMentioned";
                e.SenderParameterName = "who";
                e.TabEntityId = "main-tab";
            });
            await notifier.SendAsync(Mention(), CancellationToken.None);

            var body = _fake.GraphRequests.Single().Json;
            Assert.That(body["activityType"]!.GetValue<string>(), Is.EqualTo("recordMentioned"));
            Assert.That(body["templateParameters"]![0]!["name"]!.GetValue<string>(), Is.EqualTo("who"));
            Assert.That(body["topic"]!["webUrl"]!.GetValue<string>(), Does.StartWith($"https://teams.microsoft.com/l/entity/{TeamsAppId}/main-tab?"));
        }

        [Test]
        public async Task メンション以外の種類の通知は送らずに失敗で返す()
        {
            var result = await Notifier().SendAsync(Mention(kind: "Approval"), CancellationToken.None);

            Assert.That(result.Status, Is.EqualTo(PersonalNotifyStatus.Failed));
            Assert.That(result.Message, Does.Contain("'Approval'"));
            Assert.That(_fake.Requests, Is.Empty);
        }

        [TestCase("sato")]
        [TestCase("sato/x@contoso.example")]
        [TestCase("佐藤 花子")]
        public async Task 宛先がUPNでもオブジェクトIDでもなければ送らずに失敗で返す(string recipientAddress)
        {
            var result = await Notifier().SendAsync(Mention(recipientAddress), CancellationToken.None);

            Assert.That(result.Status, Is.EqualTo(PersonalNotifyStatus.Failed));
            Assert.That(result.Message, Does.Contain("RecipientUserId"));
            Assert.That(_fake.Requests, Is.Empty);
        }

        [Test]
        public async Task 通知が無ければ失敗で返す()
        {
            var result = await Notifier().SendAsync(null!, CancellationToken.None);

            Assert.That(result.Status, Is.EqualTo(PersonalNotifyStatus.Failed));
            Assert.That(_fake.Requests, Is.Empty);
        }

        [Test]
        public async Task 断られたら例外にせず失敗で返し理由を付ける()
        {
            //宛先の利用者が Teams アプリを入れていないとき
            _fake.Override(e => !e.IsToken, _ => FakeGraph.Error(HttpStatusCode.Forbidden, "Forbidden", "Ensure that the expected Teams app is installed in the target scope."));

            var result = await Notifier().SendAsync(Mention(), CancellationToken.None);

            Assert.That(result.Status, Is.EqualTo(PersonalNotifyStatus.Failed));
            Assert.That(result.Message, Does.StartWith("Microsoft Teams: Ensure that the expected Teams app is installed"));
        }

        [Test]
        public async Task 応答を受け取れなければ送り直さず結果不明で返す()
        {
            _fake.Throw(e => !e.IsToken, () => new HttpRequestException("reset"), 5);

            var result = await Notifier().SendAsync(Mention(), CancellationToken.None);

            Assert.That(result.Status, Is.EqualTo(PersonalNotifyStatus.Unknown));
            Assert.That(result.Message, Is.Not.Empty);
            Assert.That(_fake.GraphRequests, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task 絞られたら届け方の中で待って送り直す()
        {
            _fake.Override(e => !e.IsToken, _ =>
            {
                var response = FakeGraph.Error((HttpStatusCode)429, "TooManyRequests", "throttled");
                response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(3));
                return response;
            });

            var result = await Notifier().SendAsync(Mention(), CancellationToken.None);

            Assert.That(result.Status, Is.EqualTo(PersonalNotifyStatus.Sent));
            Assert.That(_delays, Is.EqualTo(new[] { TimeSpan.FromSeconds(3) }));
            Assert.That(_fake.GraphRequests, Has.Count.EqualTo(2));
        }

        [Test]
        public async Task サインインできなければ失敗で返しシークレットを理由に出さない()
        {
            _fake.Override(e => e.IsToken, _ => FakeGraph.Json(HttpStatusCode.Unauthorized, new JsonObject { ["error"] = "invalid_client", ["error_description"] = "bad secret" }));

            var result = await Notifier().SendAsync(Mention(), CancellationToken.None);

            Assert.That(result.Status, Is.EqualTo(PersonalNotifyStatus.Failed));
            Assert.That(result.Message, Does.Not.Contain(FakeHarness.ClientSecret));
        }

        [Test]
        public void 取り消したときは例外()
        {
            using var cancel = new CancellationTokenSource();
            cancel.Cancel();

            Assert.That(async () => await Notifier().SendAsync(Mention(), cancel.Token), Throws.InstanceOf<OperationCanceledException>());
        }

        [Test]
        public async Task 別々の要求から同時に呼ばれてもそれぞれ送る()
        {
            //Extras は、通知の要求が重なると同じ届け方を並べて呼ぶ
            var notifier = Notifier();
            var results = await Task.WhenAll(Enumerable.Range(1, 30).Select(i => Task.Run(() => notifier.SendAsync(Mention(recordId: i.ToString()), CancellationToken.None))));

            Assert.That(results.Select(e => e.Status), Is.All.EqualTo(PersonalNotifyStatus.Sent));
            Assert.That(_fake.GraphRequests.Select(SubEntityId).OrderBy(e => e, StringComparer.Ordinal),
                Is.EqualTo(Enumerable.Range(1, 30).Select(i => $"/Main/Project/{i}").OrderBy(e => e, StringComparer.Ordinal)));
            //トークンは 1 回だけ取る
            Assert.That(_fake.TokenRequests, Has.Count.EqualTo(1));
        }

        [Test]
        public void 設定の誤りは作るときに例外()
        {
            var cases = new (string Name, Action<TeamsMentionNotifierSettings> Edit)[]
            {
                (nameof(TeamsMentionNotifierSettings.ActivityType), e => e.ActivityType = "a b"),
                (nameof(TeamsMentionNotifierSettings.ActivityType), e => e.ActivityType = null!),
                (nameof(TeamsMentionNotifierSettings.TabEntityId), e => e.TabEntityId = "a/b"),
                (nameof(TeamsMentionNotifierSettings.SenderParameterName), e => e.SenderParameterName = ""),
                //actor は Teams の予約 (アプリの名前が入る)
                (nameof(TeamsMentionNotifierSettings.SenderParameterName), e => e.SenderParameterName = "actor"),
                (nameof(TeamsMentionNotifierSettings.TopicTextFormat), e => e.TopicTextFormat = " "),
            };
            foreach (var (name, edit) in cases)
            {
                var e = Assert.Throws<M365Exception>(() => Notifier(edit))!;
                Assert.That(e.Message, Does.Contain(name));
            }

            //題を自分で作るなら、題のひな型は要らない
            Assert.DoesNotThrow(() => Notifier(e => { e.TopicTextFormat = string.Empty; e.CreateTopicText = _ => "題"; }));
            Assert.Throws<ArgumentNullException>(() => new TeamsMentionNotifier(null!));
        }

        [Test]
        public async Task 作った後に設定を変えても効かない()
        {
            var settings = new TeamsMentionNotifierSettings();
            var notifier = new TeamsMentionNotifier(_teams, settings);
            settings.ActivityType = "changed";
            settings.TopicTextFormat = "changed";

            await notifier.SendAsync(Mention(), CancellationToken.None);

            var body = _fake.GraphRequests.Single().Json;
            Assert.That((body["activityType"]!.GetValue<string>(), body["topic"]!["value"]!.GetValue<string>()), Is.EqualTo(("mentioned", "Project")));
        }
    }
}
