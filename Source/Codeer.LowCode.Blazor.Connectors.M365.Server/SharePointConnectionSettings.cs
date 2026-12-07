using Codeer.LowCode.Blazor.SystemSettings;
using System.Data.Common;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Codeer.LowCode.Blazor.Connectors.M365.Server
{
    /// <summary>
    /// SharePoint Online のサイト 1 つへの接続の設定。データソース (DataSources) の ConnectionString に
    /// "Provider=SharePoint;TenantId=...;ClientId=...;ClientSecret=...;SiteId=...;Lists=Assets:&lt;リストの ID&gt;,Inspections:&lt;リストの ID&gt;" の形で書く。
    /// </summary>
    public class SharePointConnectionSettings
    {
        /// <summary>ConnectionString の Provider の値。これがあるデータソースを SharePoint として扱う。</summary>
        public const string ProviderName = "SharePoint";

        static readonly Regex AliasPattern = new("^[A-Za-z0-9_]+$", RegexOptions.CultureInvariant);
        //Microsoft Graph のサイトの ID (ホスト名,サイトコレクションの ID,サイトの ID)。URL のパスに入れるので使える文字を絞る
        static readonly Regex SiteIdPattern = new("^[A-Za-z0-9.-]+(,[A-Za-z0-9-]+){0,2}$", RegexOptions.CultureInvariant);

        /// <summary>データソース名 (モジュールの DataSourceName)。</summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>Microsoft Entra ID のテナントの ID (GUID) かテナントのドメイン名。</summary>
        public string TenantId { get; set; } = string.Empty;

        /// <summary>アプリの登録のアプリケーション (クライアント) ID。</summary>
        public string ClientId { get; set; } = string.Empty;

        /// <summary>アプリの登録のクライアントシークレット (接続文字列ごと秘密として扱う)。<see cref="ClientCertificateThumbprint"/> とどちらか 1 つ。</summary>
        public string ClientSecret { get; set; } = string.Empty;

        /// <summary>アプリの登録に入れた証明書の拇印 (16 進 40 桁)。証明書 (秘密鍵つき) はこのマシンの証明書ストア (CurrentUser\My か LocalMachine\My) に入れておく。</summary>
        public string ClientCertificateThumbprint { get; set; } = string.Empty;

        /// <summary>Microsoft Graph のサイトの ID (例: contoso.sharepoint.com,&lt;GUID&gt;,&lt;GUID&gt;)。</summary>
        public string SiteId { get; set; } = string.Empty;

        /// <summary>表名 (モジュールの DbTable に書く別名) → リストの ID (GUID)。ここに無いリストは触らない。</summary>
        public Dictionary<string, string> Lists { get; set; } = new(StringComparer.Ordinal);

        /// <summary>1 回の読み出しで SharePoint から受け取る行の上限。超えたらエラーにする (黙って切り捨てない)。</summary>
        public int MaxRows { get; set; } = 5000;

        /// <summary>1 回の要求のタイムアウト (秒)。</summary>
        public int TimeoutSeconds { get; set; } = 100;

        /// <summary>
        /// サイトの地域の設定のタイムゾーン (例: Asia/Tokyo・Tokyo Standard Time)。日付だけの列を読み書きするのに使う
        /// (SharePoint は日付だけの列を「サイトのタイムゾーンのその日の 0 時」の時点で持つ)。日付だけの列を使わなければ空でよい。
        /// </summary>
        public string TimeZone { get; set; } = string.Empty;

        /// <summary>
        /// データソースが SharePoint 用 (ConnectionString が Provider=SharePoint) なら設定を読む。違えば null。
        /// 書き方が誤っていれば M365Exception (設定の誤りを黙って既定値にしない)。
        /// </summary>
        public static SharePointConnectionSettings? FromDataSource(DataSource dataSource)
        {
            DbConnectionStringBuilder builder;
            try
            {
                builder = new DbConnectionStringBuilder { ConnectionString = dataSource.ConnectionString };
            }
            catch (ArgumentException)
            {
                return null;
            }
            if (!builder.TryGetValue("Provider", out var provider) ||
                !string.Equals(provider?.ToString(), ProviderName, StringComparison.OrdinalIgnoreCase)) return null;

            string Get(string key) => builder.TryGetValue(key, out var v) ? v?.ToString()?.Trim() ?? string.Empty : string.Empty;
            int GetInt(string key, int defaultValue)
            {
                var text = Get(key);
                if (string.IsNullOrWhiteSpace(text)) return defaultValue;
                if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var v) && 0 < v) return v;
                throw new M365Exception($"SharePoint data source '{dataSource.Name}': {key} must be a positive integer.");
            }

            var defaults = new SharePointConnectionSettings();
            return new SharePointConnectionSettings
            {
                Name = dataSource.Name,
                TenantId = Get(nameof(TenantId)),
                ClientId = Get(nameof(ClientId)),
                ClientSecret = Get(nameof(ClientSecret)),
                ClientCertificateThumbprint = Get(nameof(ClientCertificateThumbprint)),
                SiteId = Get(nameof(SiteId)),
                Lists = ParseLists(dataSource.Name, Get(nameof(Lists))),
                MaxRows = GetInt(nameof(MaxRows), defaults.MaxRows),
                TimeoutSeconds = GetInt(nameof(TimeoutSeconds), defaults.TimeoutSeconds),
                TimeZone = Get(nameof(TimeZone)),
            };
        }

        /// <summary>"表名:リストの ID,表名:リストの ID" を読む。別名は英数字と _、ID は GUID。重複はエラー。</summary>
        internal static Dictionary<string, string> ParseLists(string dataSourceName, string text)
        {
            var lists = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var part in text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var pair = part.Split(':');
                if (pair.Length != 2) throw InvalidLists(dataSourceName, part);
                var alias = pair[0].Trim();
                if (!AliasPattern.IsMatch(alias)) throw InvalidLists(dataSourceName, part);
                if (!Guid.TryParseExact(pair[1].Trim(), "D", out var guid)) throw InvalidLists(dataSourceName, part);
                var listId = guid.ToString("D");
                if (lists.ContainsKey(alias))
                    throw new M365Exception($"SharePoint data source '{dataSourceName}': the table name '{alias}' appears more than once in Lists.");
                if (lists.ContainsValue(listId))
                    throw new M365Exception($"SharePoint data source '{dataSourceName}': the list id {listId} appears more than once in Lists.");
                lists[alias] = listId;
            }
            return lists;
        }

        //誤っている部分は、表名と ID に使える文字だけのときに限って文言に出す (接続文字列の区切りの誤りで、ほかの項目の値 = シークレットなどが Lists に紛れ込むことがある)
        static readonly Regex ShowablePartPattern = new("^[A-Za-z0-9_: -]{1,80}$", RegexOptions.CultureInvariant);

        static M365Exception InvalidLists(string dataSourceName, string part)
            => new($"SharePoint data source '{dataSourceName}': {(ShowablePartPattern.IsMatch(part) ? $"'{part}'" : "an entry")} in Lists is invalid. Write 'TableName:ListId' (letters, digits and _ for the name, the GUID of the list for the id) separated by commas.");

        //HttpClient のタイムアウトの上限 (int.MaxValue ミリ秒) に収まる秒数
        const int MaxTimeoutSeconds = int.MaxValue / 1000;

        internal GraphCredential CreateCredential() => new()
        {
            TenantId = TenantId,
            ClientId = ClientId,
            ClientSecret = ClientSecret,
            ClientCertificateThumbprint = ClientCertificateThumbprint,
        };

        internal void Validate()
        {
            var owner = $"SharePoint data source '{Name}'";
            CreateCredential().Validate(owner);
            if (string.IsNullOrWhiteSpace(SiteId) || !SiteIdPattern.IsMatch(SiteId))
                throw new M365Exception($"{owner}: {nameof(SiteId)} is required (the site id of Microsoft Graph, like 'contoso.sharepoint.com,<GUID>,<GUID>').");
            foreach (var (alias, listId) in Lists)
            {
                if (!AliasPattern.IsMatch(alias) || !Guid.TryParseExact(listId, "D", out _)) throw InvalidLists(Name, $"{alias}:{listId}");
            }
            if (MaxRows <= 0 || TimeoutSeconds <= 0) throw new M365Exception($"{owner}: {nameof(MaxRows)} and {nameof(TimeoutSeconds)} must be positive.");
            if (MaxTimeoutSeconds < TimeoutSeconds) throw new M365Exception($"{owner}: {nameof(TimeoutSeconds)} must be {MaxTimeoutSeconds} or less.");
            GetTimeZone();
        }

        /// <summary>サイトのタイムゾーン (<see cref="TimeZone"/>)。書いていなければ null。この環境に無い名前なら M365Exception。</summary>
        internal TimeZoneInfo? GetTimeZone()
        {
            if (string.IsNullOrWhiteSpace(TimeZone)) return null;
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(TimeZone.Trim());
            }
            catch (Exception e) when (e is TimeZoneNotFoundException or InvalidTimeZoneException)
            {
                throw new M365Exception($"SharePoint data source '{Name}': {nameof(TimeZone)} is not a time zone of this machine (write an id like 'Asia/Tokyo' or 'Tokyo Standard Time').", M365ErrorKind.NotSupported, e);
            }
        }

        /// <summary>リストの ID の表名 (Lists にある別名)。無ければ null。</summary>
        internal string? FindTableName(string listId)
            => Guid.TryParse(listId, out var guid) ? Lists.FirstOrDefault(e => e.Value == guid.ToString("D")).Key : null;

        //同じ接続先・同じ資格情報・同じ表なら同じ接続 (トークン・定義のキャッシュ) を使う。シークレットは変えたら別の接続になるように含める
        internal string GetIdentityKey()
            => string.Join("\n", Name, CreateCredential().GetIdentityKey(), SiteId,
                string.Join(",", Lists.OrderBy(e => e.Key, StringComparer.Ordinal).Select(e => e.Key + ":" + e.Value)),
                MaxRows, TimeoutSeconds, TimeZone);
    }
}
