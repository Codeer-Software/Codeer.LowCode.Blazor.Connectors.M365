namespace Codeer.LowCode.Blazor.Connectors.M365.Server
{
    /// <summary>通知の送信の結果 (<see cref="TeamsNotifier.SendAsync"/>)。</summary>
    public class TeamsNotificationResult
    {
        public TeamsNotificationStatus Status { get; init; }

        /// <summary>失敗の種類 (Sent のときは null)。Forbidden / NotFound は、宛先の利用者が Teams アプリをインストールしていない・アプリに権限が無いときにも返る。</summary>
        public M365ErrorKind? ErrorKind { get; init; }

        /// <summary>失敗の理由 (ログ用。シークレット・トークンは入らない)。</summary>
        public string Message { get; init; } = string.Empty;
    }
}
