using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Codeer.LowCode.Blazor.Connectors.M365.Server
{
    /// <summary>
    /// Microsoft Teams の利用者 1 人の「アクティビティ」に通知を送る (Microsoft Graph の users/{オブジェクト ID か UPN}/teamwork/sendActivityNotification)。
    /// チャット・チャネルには投稿しない。送るには、Teams アプリ (個人用のタブと通知の種類を持つもの) を宛先の利用者がインストールしていて、
    /// アプリに TeamsActivity.Send.User (リソース固有の同意) か TeamsActivity.Send (アプリケーションの許可) が要る。
    /// トークンを持つので、アプリの中で 1 つを使い回す。
    /// </summary>
    public sealed class TeamsNotifier
    {
        //マニフェストの種類・タブの ID に使う文字
        static readonly Regex NamePattern = new("^[A-Za-z0-9_.-]{1,64}$", RegexOptions.CultureInvariant);

        //宛先に書ける UPN (名前@ドメイン。URL のパスに入れるので区切りの文字・空白は断る。ゲストの #EXT# は通す)
        static readonly Regex UpnPattern = new(@"^[^\s/\\?@]{1,128}@[^\s/\\?@#%]{1,127}$", RegexOptions.CultureInvariant);

        //Teams のリンクの長さの上限 (Windows の Teams はこれを超えるリンクを開けない)
        const int MaxDeepLinkLength = 2048;

        readonly GraphClient _graph;
        readonly string _teamsAppId;

        public TeamsNotifier(TeamsNotificationSettings settings)
            : this(settings, null)
        {
        }

        /// <param name="handler">HTTP の送信を差し替えるとき (テスト)。null なら既定。</param>
        internal TeamsNotifier(TeamsNotificationSettings settings, HttpMessageHandler? handler)
        {
            settings.Validate();
            _teamsAppId = Guid.Parse(settings.TeamsAppId).ToString("D");
            _graph = new GraphClient(settings.CreateCredential(), settings.TimeoutSeconds, "Microsoft Teams", handler);
        }

        //テストで待ち時間を無くすための差し替え口
        internal Func<TimeSpan, Task> Delay
        {
            get => _graph.Delay;
            set => _graph.Delay = value;
        }

        /// <summary>
        /// 通知を 1 つ送る。失敗しても例外を投げずに結果で返す (通知の失敗で元の処理を止めないため)。
        /// 絞られたとき (429) は少し待って送り直す。それ以外は送り直さない。
        /// cancellationToken で取り消したときだけは OperationCanceledException になる。
        /// </summary>
        public async Task<TeamsNotificationResult> SendAsync(TeamsActivityNotification notification, CancellationToken cancellationToken = default)
        {
            if (notification == null) return Failed(M365ErrorKind.InvalidRequest, "The notification is required.");
            var recipient = notification.RecipientUserId ?? string.Empty;
            if (Guid.TryParse(recipient, out var userId)) recipient = userId.ToString("D");
            else if (!UpnPattern.IsMatch(recipient))
                return Failed(M365ErrorKind.InvalidRequest, "RecipientUserId must be the Microsoft Entra object id (GUID) or the user principal name of the user.");
            if (!NamePattern.IsMatch(notification.ActivityType ?? string.Empty))
                return Failed(M365ErrorKind.InvalidRequest, "ActivityType must be a type of activities.activityTypes in the Teams app manifest.");
            if (!NamePattern.IsMatch(notification.TabEntityId ?? string.Empty))
                return Failed(M365ErrorKind.InvalidRequest, "TabEntityId must be the entityId of a static tab in the Teams app manifest.");
            if (string.IsNullOrWhiteSpace(notification.TopicText))
                return Failed(M365ErrorKind.InvalidRequest, "TopicText is required.");

            var webUrl = CreateDeepLink(notification);
            if (MaxDeepLinkLength < webUrl.Length)
                return Failed(M365ErrorKind.InvalidRequest, $"SubEntityId is too long (the link to the tab must be {MaxDeepLinkLength} characters or less after encoding).");

            var body = new JsonObject
            {
                ["topic"] = new JsonObject
                {
                    ["source"] = "text",
                    ["value"] = notification.TopicText,
                    ["webUrl"] = webUrl,
                },
                ["activityType"] = notification.ActivityType,
                ["templateParameters"] = new JsonArray((notification.TemplateParameters ?? new())
                    .Select(e => (JsonNode)new JsonObject { ["name"] = e.Key, ["value"] = e.Value }).ToArray()),
            };
            if (!string.IsNullOrEmpty(notification.PreviewText))
                body["previewText"] = new JsonObject { ["contentType"] = "text", ["content"] = notification.PreviewText };
            if (notification.ChainId is { } chainId) body["chainId"] = chainId;

            try
            {
                using var _ = await _graph.SendAsync(HttpMethod.Post, "users/" + Uri.EscapeDataString(recipient) + "/teamwork/sendActivityNotification", body, false, null, cancellationToken);
                return new TeamsNotificationResult { Status = TeamsNotificationStatus.Sent };
            }
            catch (M365Exception e)
            {
                return new TeamsNotificationResult
                {
                    Status = e.Kind == M365ErrorKind.WriteResultUnknown ? TeamsNotificationStatus.Unknown : TeamsNotificationStatus.Failed,
                    ErrorKind = e.Kind,
                    Message = e.Message,
                };
            }
        }

        static TeamsNotificationResult Failed(M365ErrorKind kind, string message)
            => new() { Status = TeamsNotificationStatus.Failed, ErrorKind = kind, Message = "Microsoft Teams: " + message };

        //Teams アプリのタブを開くリンク (通知の webUrl は Teams のリンクでなければならない)。タブに渡す値は context の subEntityId
        string CreateDeepLink(TeamsActivityNotification notification)
        {
            var url = "https://teams.microsoft.com/l/entity/" + _teamsAppId + "/" + Uri.EscapeDataString(notification.TabEntityId!);
            if (string.IsNullOrEmpty(notification.SubEntityId)) return url;
            var context = new JsonObject { ["subEntityId"] = notification.SubEntityId };
            return url + "?context=" + Uri.EscapeDataString(context.ToJsonString());
        }
    }
}
