namespace Codeer.LowCode.Blazor.Connectors.M365.Server
{
    /// <summary>
    /// Teams の「アクティビティ」に出す通知 1 つ (宛先は 1 人)。文面は Teams アプリのマニフェストの activityTypes の templateText に、
    /// <see cref="TemplateParameters"/> の値を当てはめたものになる。
    /// </summary>
    public class TeamsActivityNotification
    {
        /// <summary>宛先の利用者の Microsoft Entra ID のオブジェクト ID (GUID) か UPN (ユーザー プリンシパル名)。Teams アプリを個人にインストールしている利用者。メールアドレスは UPN と違うことがある。</summary>
        public string RecipientUserId { get; set; } = string.Empty;

        /// <summary>通知の種類 (マニフェストの activities.activityTypes の type)。</summary>
        public string ActivityType { get; set; } = string.Empty;

        /// <summary>通知の題 (何についての通知か)。</summary>
        public string TopicText { get; set; } = string.Empty;

        /// <summary>通知の 2 行目に出る短い文 (Teams が表示するのは先頭の 150 文字まで)。端末の通知にも出るので、業務データを入れるかはアプリが決める。</summary>
        public string PreviewText { get; set; } = string.Empty;

        /// <summary>マニフェストの templateText の {名前} に当てはめる値。名前 actor は Teams の予約 (アプリの名前が入る) なので使わない。</summary>
        public Dictionary<string, string> TemplateParameters { get; set; } = new();

        /// <summary>クリックで開くタブ (マニフェストの staticTabs の entityId)。</summary>
        public string TabEntityId { get; set; } = string.Empty;

        /// <summary>
        /// タブに渡す値 (タブのページが Teams の JavaScript SDK の page.subPageId で受け取る)。開く画面を表す値を入れる。null なら渡さない。
        /// この値は利用者の端末を通るので、秘密・権限の判断に使う値をそのまま入れない (開いた先でログインと権限を確かめる)。
        /// リンク全体が 2,048 文字 (URL エンコードの後) を超えると送らずに失敗で返すので、短い値にする。
        /// </summary>
        public string? SubEntityId { get; set; }

        /// <summary>同じ通知を送り直すときに同じ値にする番号 (Teams が前の通知を置き換える)。別の出来事に同じ番号を使うと前の通知が消える。null なら毎回新しい通知。</summary>
        public long? ChainId { get; set; }
    }
}
