using Codeer.LowCode.Blazor.Connectors.M365.Server;

//SharePoint の準備 (Live の LiveFixture) が要らないので、名前空間を分ける
namespace Codeer.LowCode.Blazor.Connectors.M365.Test.LiveTeams
{
    /// <summary>
    /// 実物の Teams に通知を送る。設定は環境変数 M365Teams__TenantId / ClientId / ClientSecret / TeamsAppId / RecipientUserId (宛先の UPN かオブジェクト ID) /
    /// TabEntityId (Docs/TestEnvironment.md の 4 章)。どれかが無ければ Ignore。宛先の利用者には、実行のたびに通知が 1 つ届く。
    /// 確かめるのは Microsoft Graph が受け付けたこと (204) まで。届いたこと・クリックで開くことは利用者の画面で見る。
    /// </summary>
    public class LiveTeamsTest
    {
        static string Get(string name)
        {
            var value = Environment.GetEnvironmentVariable("M365Teams__" + name);
            if (string.IsNullOrWhiteSpace(value) || value.StartsWith('<')) Assert.Ignore($"M365Teams__{name} is not set. The test against a real Teams is skipped.");
            return value!;
        }

        [Test]
        public async Task 通知を送ると受け付けられる()
        {
            var settings = new TeamsNotificationSettings { TenantId = Get("TenantId"), ClientId = Get("ClientId"), ClientSecret = Get("ClientSecret"), TeamsAppId = Get("TeamsAppId") };
            var recipient = Get("RecipientUserId");
            var tab = Get("TabEntityId");
            var notifier = new TeamsNotifier(settings);

            var result = await notifier.SendAsync(new TeamsActivityNotification
            {
                RecipientUserId = recipient,
                ActivityType = "mentioned",
                TopicText = "Live テスト",
                PreviewText = "自動テストからの通知 " + DateTime.Now.ToString("HH:mm:ss"),
                TemplateParameters = { ["senderName"] = "自動テスト" },
                TabEntityId = tab,
                SubEntityId = "/live-test/1?x=1&y=あ",
            });

            Assert.That(result.Status, Is.EqualTo(TeamsNotificationStatus.Sent), $"{result.ErrorKind}");
        }

        //シークレットの代わりに証明書 (アプリの登録に上げた証明書の拇印。秘密鍵つきでこのマシンの証明書ストアにある) で送る。
        //M365Teams__CertificateThumbprint が無ければ Ignore (Docs/TestEnvironment.md の 3.10)
        [Test]
        public async Task 証明書で通知を送ると受け付けられる()
        {
            var settings = new TeamsNotificationSettings { TenantId = Get("TenantId"), ClientId = Get("ClientId"), ClientCertificateThumbprint = Get("CertificateThumbprint"), TeamsAppId = Get("TeamsAppId") };
            var recipient = Get("RecipientUserId");
            var tab = Get("TabEntityId");
            var notifier = new TeamsNotifier(settings);

            var result = await notifier.SendAsync(new TeamsActivityNotification
            {
                RecipientUserId = recipient,
                ActivityType = "mentioned",
                TopicText = "Live テスト (証明書)",
                PreviewText = "自動テストからの通知 " + DateTime.Now.ToString("HH:mm:ss"),
                TemplateParameters = { ["senderName"] = "自動テスト" },
                TabEntityId = tab,
                SubEntityId = "/live-test/2",
            });

            Assert.That(result.Status, Is.EqualTo(TeamsNotificationStatus.Sent), $"{result.ErrorKind}");
        }
    }
}
