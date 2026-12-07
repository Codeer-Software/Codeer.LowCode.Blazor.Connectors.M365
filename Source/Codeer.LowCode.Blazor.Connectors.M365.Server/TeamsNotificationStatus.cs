namespace Codeer.LowCode.Blazor.Connectors.M365.Server
{
    /// <summary>通知の送信の結果の種類。</summary>
    public enum TeamsNotificationStatus
    {
        /// <summary>Microsoft Graph が受け付けた (利用者が読んだこと・端末に出たことまでは分からない)。</summary>
        Sent,
        /// <summary>送れなかった (受け付けられていない)。</summary>
        Failed,
        /// <summary>送ったが応答を受け取れなかった。受け付けられたかどうかは分からない。</summary>
        Unknown,
    }
}
