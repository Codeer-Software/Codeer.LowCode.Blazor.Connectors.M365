using Codeer.LowCode.Blazor.Extras.Server.Notification;

namespace Codeer.LowCode.Blazor.Connectors.M365.Extras
{
    /// <summary>
    /// メンションの通知を Teams に出すときの、通知の作り方 (<see cref="TeamsMentionNotifier"/>)。既定の値は、マニフェストの例 (Docs/TeamsApp/manifest.template.json) に合わせてある。
    /// 通知に載るのは、送った人の名前と、元のレコードの場所だけ (本文・レコードのほかの項目の値は、届け方に渡されない)。
    /// </summary>
    public class TeamsMentionNotifierSettings
    {
        /// <summary>通知の種類 (Teams アプリのマニフェストの activities.activityTypes の type)。</summary>
        public string ActivityType { get; set; } = "mentioned";

        /// <summary>マニフェストの templateText の中で、送った人の名前を入れる {名前}。名前 actor は Teams の予約なので使えない。</summary>
        public string SenderParameterName { get; set; } = "senderName";

        /// <summary>送った人の表示名が空のときに、代わりに入れる名前。</summary>
        public string UnknownSenderName { get; set; } = "?";

        /// <summary>クリックで開くタブ (マニフェストの staticTabs の entityId)。</summary>
        public string TabEntityId { get; set; } = "app";

        /// <summary>
        /// 通知の題 (何についての通知か) のひな型。{ModuleName}・{RecordId}・{FieldName} が、元のレコードのモジュール名・レコードの Id・フィールド名に置き換わる (値はそのまま入る)。
        /// 利用者の端末の通知にも出る。<see cref="CreateTopicText"/> があれば、そちらを使う。
        /// </summary>
        public string TopicTextFormat { get; set; } = "{ModuleName}";

        /// <summary>
        /// タブに渡す値 (開く画面を表す値。タブのページが Teams の JavaScript SDK の page.subPageId で受け取る) のひな型。例: /Main/{ModuleName}/{RecordId}。
        /// {ModuleName}・{RecordId}・{FieldName} は、URL のパスの 1 区切りとしてエンコードした値に置き換わる。空なら渡さない (タブの最初のページが開く)。
        /// <see cref="CreateSubEntityId"/> があれば、そちらを使う。
        /// </summary>
        public string SubEntityIdFormat { get; set; } = string.Empty;

        /// <summary>通知の題を自分で作るとき (モジュールごとに言い方を変えるなど)。null なら <see cref="TopicTextFormat"/>。例外を投げると、その通知は送らずに失敗で返す。</summary>
        public Func<PersonalNotification, string>? CreateTopicText { get; set; }

        /// <summary>
        /// タブに渡す値を自分で作るとき (モジュールごとに開くページが違うなど)。null なら <see cref="SubEntityIdFormat"/>。null か空を返すと渡さない。例外を投げると、その通知は送らずに失敗で返す。
        /// </summary>
        public Func<PersonalNotification, string?>? CreateSubEntityId { get; set; }
    }
}
