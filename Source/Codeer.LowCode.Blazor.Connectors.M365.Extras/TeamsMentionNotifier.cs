using Codeer.LowCode.Blazor.Connectors.M365.Server;
using Codeer.LowCode.Blazor.Extras.Server.Notification;
using System.Text.RegularExpressions;

namespace Codeer.LowCode.Blazor.Connectors.M365.Extras
{
    /// <summary>
    /// メンションの通知 (Codeer.LowCode.Blazor.Extras の RichTextField) を、メンションされた人の Teams の「アクティビティ」に出す届け方。
    /// ホストが、Extras の MentionApi に渡す届け方の対応表に並べる (デザインの MentionNotifiers の Name と同じ名前で)。
    /// 宛先 (<see cref="PersonalNotification.RecipientAddress"/>) は、Microsoft Entra ID のオブジェクト ID (GUID) か UPN。デザインの宛先の項目に、その値を持つ項目を指定する。
    /// 送るのは <see cref="TeamsNotifier"/> (Microsoft Graph の sendActivityNotification)。宛先の利用者が Teams アプリを入れていることが要る。
    /// 状態を持たないので、別々の要求から同時に呼ばれてよい。対応表は、呼ばれるたびに同じものを返す (<see cref="TeamsNotifier"/> がトークンを持ち回る)。
    /// </summary>
    public sealed class TeamsMentionNotifier : IPersonalNotifier
    {
        //マニフェストの種類・タブの ID に使う文字 (TeamsNotifier と同じ)
        static readonly Regex NamePattern = new("^[A-Za-z0-9_.-]{1,64}$", RegexOptions.CultureInvariant);

        //ひな型の中の {名前}
        static readonly Regex PlaceholderPattern = new(@"\{(ModuleName|RecordId|FieldName)\}", RegexOptions.CultureInvariant);

        readonly TeamsNotifier _notifier;
        readonly string _activityType;
        readonly string _senderParameterName;
        readonly string _unknownSenderName;
        readonly string _tabEntityId;
        readonly string _topicTextFormat;
        readonly string _subEntityIdFormat;
        readonly Func<PersonalNotification, string>? _createTopicText;
        readonly Func<PersonalNotification, string?>? _createSubEntityId;

        /// <param name="notifier">Teams へ送る部品。アプリの中で 1 つを使い回す (ほかの通知と共用してよい)。</param>
        /// <param name="settings">通知の作り方。null なら既定 (マニフェストの例に合わせた値。タブに値は渡さない)。値は作るときに写すので、後から変えても効かない。</param>
        public TeamsMentionNotifier(TeamsNotifier notifier, TeamsMentionNotifierSettings? settings = null)
        {
            ArgumentNullException.ThrowIfNull(notifier);
            settings ??= new TeamsMentionNotifierSettings();
            const string owner = "Teams mention notifier settings";
            if (!NamePattern.IsMatch(settings.ActivityType ?? string.Empty))
                throw new M365Exception($"{owner}: {nameof(settings.ActivityType)} must be a type of activities.activityTypes in the Teams app manifest.");
            if (!NamePattern.IsMatch(settings.TabEntityId ?? string.Empty))
                throw new M365Exception($"{owner}: {nameof(settings.TabEntityId)} must be the entityId of a static tab in the Teams app manifest.");
            if (string.IsNullOrWhiteSpace(settings.SenderParameterName) || settings.SenderParameterName == "actor")
                throw new M365Exception($"{owner}: {nameof(settings.SenderParameterName)} must be a parameter name of the templateText in the Teams app manifest (the name 'actor' is reserved by Teams).");
            if (settings.CreateTopicText == null && string.IsNullOrWhiteSpace(settings.TopicTextFormat))
                throw new M365Exception($"{owner}: {nameof(settings.TopicTextFormat)} is required.");

            _notifier = notifier;
            _activityType = settings.ActivityType!;
            _senderParameterName = settings.SenderParameterName;
            _unknownSenderName = settings.UnknownSenderName ?? string.Empty;
            _tabEntityId = settings.TabEntityId!;
            _topicTextFormat = settings.TopicTextFormat ?? string.Empty;
            _subEntityIdFormat = settings.SubEntityIdFormat ?? string.Empty;
            _createTopicText = settings.CreateTopicText;
            _createSubEntityId = settings.CreateSubEntityId;
        }

        /// <summary>
        /// 通知を 1 つ送る。失敗しても例外を投げずに結果で返す (cancellationToken で取り消したときだけは OperationCanceledException)。
        /// 絞られたとき (429) は <see cref="TeamsNotifier"/> が待って送り直すので、返るまでに分の単位で掛かることがある。
        /// 失敗の理由 (<see cref="PersonalNotifyResult.Message"/>) には Microsoft Graph の文言が入り、宛先の UPN とアプリのクライアント ID を含むことがある (シークレット・トークンは入らない)。
        /// </summary>
        public async Task<PersonalNotifyResult> SendAsync(PersonalNotification notification, CancellationToken cancellationToken)
        {
            if (notification == null) return Failed("The notification is required.");
            //文面 (マニフェストの templateText) はメンション用。ほかの種類の通知を、メンションの文面で出さない
            if (notification.Kind != PersonalNotificationKinds.Mention)
                return Failed($"The notification kind '{notification.Kind}' is not supported (only '{PersonalNotificationKinds.Mention}').");

            string topicText;
            string? subEntityId;
            try
            {
                topicText = _createTopicText != null ? _createTopicText(notification) : Fill(_topicTextFormat, notification, encode: false);
                subEntityId = _createSubEntityId != null ? _createSubEntityId(notification) : Fill(_subEntityIdFormat, notification, encode: true);
            }
            catch (Exception e)
            {
                return Failed("The topic text or the sub entity id could not be created: " + e.Message);
            }

            var senderName = string.IsNullOrWhiteSpace(notification.SenderDisplayName) ? _unknownSenderName : notification.SenderDisplayName;
            var result = await _notifier.SendAsync(new TeamsActivityNotification
            {
                RecipientUserId = notification.RecipientAddress,
                ActivityType = _activityType,
                TopicText = topicText,
                TemplateParameters = { [_senderParameterName] = senderName },
                TabEntityId = _tabEntityId,
                SubEntityId = string.IsNullOrEmpty(subEntityId) ? null : subEntityId,
            }, cancellationToken);

            return new PersonalNotifyResult
            {
                Status = result.Status switch
                {
                    TeamsNotificationStatus.Sent => PersonalNotifyStatus.Sent,
                    TeamsNotificationStatus.Unknown => PersonalNotifyStatus.Unknown,
                    _ => PersonalNotifyStatus.Failed,
                },
                Message = result.Message,
            };
        }

        static PersonalNotifyResult Failed(string message)
            => new() { Status = PersonalNotifyStatus.Failed, Message = "Microsoft Teams: " + message };

        //ひな型の {名前} を置き換える (1 回だけ見る。入れた値の中の {名前} は置き換えない)
        static string Fill(string format, PersonalNotification notification, bool encode)
            => PlaceholderPattern.Replace(format, match =>
            {
                var value = match.Groups[1].Value switch
                {
                    "ModuleName" => notification.ModuleName,
                    "RecordId" => notification.RecordId,
                    _ => notification.FieldName,
                } ?? string.Empty;
                return encode ? Uri.EscapeDataString(value) : value;
            });
    }
}
