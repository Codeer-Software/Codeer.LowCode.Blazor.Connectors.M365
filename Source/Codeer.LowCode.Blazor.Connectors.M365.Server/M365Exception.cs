using System.Net;

namespace Codeer.LowCode.Blazor.Connectors.M365.Server
{
    /// <summary>Microsoft 365 (Microsoft Graph) との連携の失敗の種類。</summary>
    public enum M365ErrorKind
    {
        /// <summary>設定の誤り・このコネクターが扱えない操作。</summary>
        NotSupported,
        /// <summary>認証に失敗した (アプリの登録・シークレット・証明書が違う / 無効。401・トークンの取得の失敗)。</summary>
        Authentication,
        /// <summary>権限が無い (403)。アプリへの権限の付与・管理者の同意・対象のサイト / リストへの付与を確かめる。</summary>
        Forbidden,
        /// <summary>対象が無い (404)。</summary>
        NotFound,
        /// <summary>要求の誤り・Microsoft Graph の検証のエラー (400 など)。</summary>
        InvalidRequest,
        /// <summary>ほかの更新と衝突した (409・412)。</summary>
        Conflict,
        /// <summary>Microsoft 365 側・通信の障害 (429・5xx・つながらない)。</summary>
        ServiceUnavailable,
        /// <summary>書き込みを送ったあと結果を受け取れなかった。Microsoft 365 側で処理されたかどうかは分からない。</summary>
        WriteResultUnknown,
        /// <summary>上のどれにも当たらない応答。</summary>
        Unknown,
    }

    /// <summary>Microsoft 365 (Microsoft Graph) との連携の失敗。メッセージにシークレット・トークンは入らない。</summary>
    public class M365Exception : Exception
    {
        public M365ErrorKind Kind { get; }

        /// <summary>HTTP ステータス (応答を受け取っていれば)。</summary>
        public HttpStatusCode? StatusCode { get; }

        /// <summary>Microsoft Graph のエラーコード (応答の error.code。読めたとき)。</summary>
        public string? ErrorCode { get; }

        /// <summary>Microsoft Graph の要求の ID (応答の request-id。Microsoft への問い合わせに使う)。</summary>
        public string? RequestId { get; }

        public M365Exception(string message, M365ErrorKind kind = M365ErrorKind.NotSupported, Exception? innerException = null)
            : base(message, innerException)
        {
            Kind = kind;
        }

        public M365Exception(string message, M365ErrorKind kind, HttpStatusCode? statusCode, string? errorCode, string? requestId, Exception? innerException = null)
            : base(message, innerException)
        {
            Kind = kind;
            StatusCode = statusCode;
            ErrorCode = errorCode;
            RequestId = requestId;
        }
    }
}
