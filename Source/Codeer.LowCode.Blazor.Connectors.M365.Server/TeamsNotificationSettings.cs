namespace Codeer.LowCode.Blazor.Connectors.M365.Server
{
    /// <summary>
    /// Microsoft Teams の通知を送るアプリの設定 (テナント 1 つ・アプリの登録 1 つ・Teams アプリ 1 つ)。ホストが自分の設定から作って <see cref="TeamsNotifier"/> に渡す。
    /// </summary>
    public class TeamsNotificationSettings
    {
        /// <summary>Microsoft Entra ID のテナントの ID (GUID) かテナントのドメイン名。</summary>
        public string TenantId { get; set; } = string.Empty;

        /// <summary>アプリの登録のアプリケーション (クライアント) ID。Teams アプリのマニフェストの webApplicationInfo.id と同じもの。</summary>
        public string ClientId { get; set; } = string.Empty;

        /// <summary>アプリの登録のクライアントシークレット。<see cref="ClientCertificateThumbprint"/> とどちらか 1 つ。</summary>
        public string ClientSecret { get; set; } = string.Empty;

        /// <summary>アプリの登録に入れた証明書の拇印 (16 進 40 桁)。証明書 (秘密鍵つき) はこのマシンの証明書ストア (CurrentUser\My か LocalMachine\My) に入れておく。</summary>
        public string ClientCertificateThumbprint { get; set; } = string.Empty;

        /// <summary>
        /// 通知をクリックしたときに開く Teams アプリの ID (Teams のリンクに書く ID)。配り方で違う:
        /// 組織のアプリとして上げたものは Teams 管理センターに出るアプリ ID (組織のカタログの ID。マニフェストの id とは別の値)、
        /// 自分の Teams に直接上げたもの (カスタム アップロード) はマニフェストの id。
        /// </summary>
        public string TeamsAppId { get; set; } = string.Empty;

        /// <summary>1 回の要求のタイムアウト (秒)。</summary>
        public int TimeoutSeconds { get; set; } = 100;

        internal GraphCredential CreateCredential() => new()
        {
            TenantId = TenantId,
            ClientId = ClientId,
            ClientSecret = ClientSecret,
            ClientCertificateThumbprint = ClientCertificateThumbprint,
        };

        internal void Validate()
        {
            const string owner = "Teams notification settings";
            CreateCredential().Validate(owner);
            if (!Guid.TryParse(TeamsAppId, out _)) throw new M365Exception($"{owner}: {nameof(TeamsAppId)} is required (the app ID of the Teams app that Teams links use, a GUID).");
            if (TimeoutSeconds <= 0 || int.MaxValue / 1000 < TimeoutSeconds) throw new M365Exception($"{owner}: {nameof(TimeoutSeconds)} must be between 1 and {int.MaxValue / 1000}.");
        }
    }
}
