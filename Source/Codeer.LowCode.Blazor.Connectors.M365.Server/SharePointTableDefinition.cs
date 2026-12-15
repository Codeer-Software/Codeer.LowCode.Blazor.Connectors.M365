using Codeer.LowCode.Blazor.DataIO.Db.Definition;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Codeer.LowCode.Blazor.Connectors.M365.Server
{
    enum SharePointColumnKind
    {
        /// <summary>1 行 / 複数行のテキスト・選択肢 (1 つ)・集計値。</summary>
        String,
        /// <summary>数値・通貨・参照 / ユーザーの列の ID (〜LookupId)・行の ID。.NET では decimal。</summary>
        Number,
        /// <summary>日付だけの列。.NET では DateOnly (サイトのタイムゾーンの暦の日)。</summary>
        Date,
        /// <summary>日付と時刻の列。.NET では DateTime (UTC の時点)。</summary>
        DateTime,
        /// <summary>はい / いいえ。</summary>
        Bool,
        /// <summary>複数の値を持つ列 (複数選択の選択肢)。値は Microsoft Graph が返した JSON の文字。読むだけ。</summary>
        Json,
    }

    class SharePointColumnDefinition
    {
        /// <summary>行の fields の中の名前 (モジュールの DbColumn)。参照・ユーザーの列は「列の内部名 + LookupId」。</summary>
        public string Name { get; init; } = string.Empty;
        public SharePointColumnKind Kind { get; init; }
        /// <summary>書き込めない列 (行の ID・版・SharePoint が決める列・集計値・複数の値の列・書式つきテキスト)。</summary>
        public bool IsReadOnly { get; init; }
        /// <summary>必須の列 (定義に持つだけ。Microsoft Graph の書き込みは必須を確かめないので、止めるのはデザインのフィールドの IsRequired)。</summary>
        public bool IsRequired { get; init; }
        /// <summary>インデックス付きの列。SharePoint に条件を渡して絞れるのはこの列だけ。</summary>
        public bool IsIndexed { get; init; }
        /// <summary>表示名。</summary>
        public string? DisplayName { get; init; }
        /// <summary>選択肢。無ければ null。</summary>
        public List<string>? Choices { get; init; }
        /// <summary>参照の列の相手のリストの ID。参照でなければ null。</summary>
        public string? LookupListId { get; init; }
        /// <summary>参照の相手の表名 (接続の Lists にあるとき)。</summary>
        public string? LookupTable { get; init; }
    }

    /// <summary>
    /// 表 (SharePoint のリスト 1 つ) の定義。Microsoft Graph の列の定義 (sites/{siteId}/lists/{listId}/columns) から作る。
    /// 列 = 行の ID (id) + 種類の分かる表示される列 + 版 (__spETag)。隠し列と種類の分からない列は入れない。
    /// </summary>
    class SharePointTableDefinition
    {
        /// <summary>行の ID の列 (Microsoft Graph の listItem.id。リストの中で一意の番号)。</summary>
        internal const string KeyColumn = "id";
        /// <summary>行の版の列 (Microsoft Graph の listItem.eTag)。更新のたびに変わる。楽観ロック (OptimisticLockingField) に使う。</summary>
        internal const string ETagColumn = "__spETag";
        internal const string LookupIdSuffix = "LookupId";

        //条件・URL に書く列名に使える文字 (SharePoint の内部名は英数字と _。日本語の表示名は _x65e5_ の形に直されている)
        static readonly Regex SafeNamePattern = new("^[A-Za-z_][A-Za-z0-9_]*$", RegexOptions.CultureInvariant);

        //タイトルと同じ値を持つ表示用の列 (リンク・メニューつき)
        static readonly HashSet<string> DuplicateColumns = new(StringComparer.OrdinalIgnoreCase) { "LinkTitle", "LinkTitleNoMenu", "ID" };

        /// <summary>表名 (接続の Lists に書いた別名)。</summary>
        public string Name { get; init; } = string.Empty;
        public string ListId { get; init; } = string.Empty;
        public List<SharePointColumnDefinition> Columns { get; } = new();

        public SharePointColumnDefinition? FindColumn(string name) => Columns.FirstOrDefault(e => e.Name == name);

        internal static bool IsSafeName(string name) => SafeNamePattern.IsMatch(name);

        /// <summary>リストの ID だけを替えた定義 (列は同じものを使う)。</summary>
        public SharePointTableDefinition WithListId(string listId)
        {
            var copy = new SharePointTableDefinition { Name = Name, ListId = listId };
            copy.Columns.AddRange(Columns);
            return copy;
        }

        public DbTableDefinition ToTableDefinition()
        {
            var table = new DbTableDefinition { Name = Name };
            foreach (var column in Columns)
            {
                var (netType, rawType) = column.Kind switch
                {
                    SharePointColumnKind.Number => (typeof(decimal), "numeric"),
                    SharePointColumnKind.Date => (typeof(DateOnly), "date"),
                    SharePointColumnKind.DateTime => (typeof(DateTime), "datetime"),
                    SharePointColumnKind.Bool => (typeof(bool), "boolean"),
                    SharePointColumnKind.Json => (typeof(string), "sharepoint_values"),
                    _ => (typeof(string), "varchar"),
                };
                table.Columns.Add(new DbColumnDefinition
                {
                    Name = column.Name,
                    NetTypeFullName = netType.FullName!,
                    RawDbTypeName = rawType,
                    //必須の列も null を許す列として見せる (空の値はそのまま SharePoint に送る。Microsoft Graph は必須を確かめないので、必須にしたい項目はデザインのフィールドの IsRequired で止める)
                    IsNullable = true,
                    //日付と時刻の列は UTC の時点 (デザイナが DateTimeField の SaveAsUtc を既定でオンにする)
                    IsUtcInstant = column.Kind == SharePointColumnKind.DateTime,
                });
            }
            return table;
        }

        // ---------------------------------------------------------------- 列の定義の読み取り

        /// <summary>
        /// Microsoft Graph の列の定義 (columnDefinition の並び) から表の定義を作る。
        /// 入れる列: テキスト・数値・通貨・はい / いいえ・日付と時刻・選択肢・参照 (1 つ)・ユーザー (1 人)・集計値。
        /// 入れない列: 隠し列・複数の参照 / ユーザー・相手がリストでない参照 (システムの列)・ハイパーリンク・画像・場所・管理されたメタデータなど。
        /// </summary>
        /// <param name="findTableName">リストの ID → 表名 (接続の Lists にあれば)。</param>
        internal static SharePointTableDefinition Parse(string table, string listId, IEnumerable<JsonElement> columns, Func<string, string?> findTableName)
        {
            var definition = new SharePointTableDefinition { Name = table, ListId = listId };
            definition.Columns.Add(new SharePointColumnDefinition { Name = KeyColumn, Kind = SharePointColumnKind.Number, IsReadOnly = true, IsIndexed = true, DisplayName = "ID" });
            foreach (var column in columns)
            {
                if (column.ValueKind != JsonValueKind.Object) continue;
                if (GetBool(column, "hidden")) continue;
                var name = GetString(column, "name");
                if (string.IsNullOrEmpty(name) || !IsSafeName(name) || DuplicateColumns.Contains(name)) continue;
                var parsed = ParseColumn(table, name, column, findTableName);
                if (parsed == null) continue;
                if (parsed.Name == KeyColumn || parsed.Name == ETagColumn)
                    throw new M365Exception($"SharePoint list '{table}' has a column named '{parsed.Name}'. The connector uses this name for its own column, so this list cannot be used.");
                //同じ名前の列 (列 X の参照の ID と、列 XLookupId) は先のものを使う
                if (definition.FindColumn(parsed.Name) == null) definition.Columns.Add(parsed);
            }
            definition.Columns.Add(new SharePointColumnDefinition { Name = ETagColumn, Kind = SharePointColumnKind.String, IsReadOnly = true });
            return definition;
        }

        static SharePointColumnDefinition? ParseColumn(string table, string name, JsonElement column, Func<string, string?> findTableName)
        {
            var readOnly = GetBool(column, "readOnly");
            var required = GetBool(column, "required");
            var indexed = GetBool(column, "indexed");
            var displayName = GetString(column, "displayName");
            SharePointColumnDefinition Create(string columnName, SharePointColumnKind kind, bool isReadOnly, List<string>? choices = null, string? lookupListId = null) => new()
            {
                Name = columnName,
                Kind = kind,
                IsReadOnly = isReadOnly,
                IsRequired = required && !isReadOnly,
                IsIndexed = indexed,
                DisplayName = string.IsNullOrEmpty(displayName) ? null : displayName,
                Choices = choices,
                LookupListId = lookupListId,
                LookupTable = lookupListId == null ? null : findTableName(lookupListId),
            };

            if (TryGetFacet(column, "text", out var text))
            {
                //書式つきテキスト (HTML) は読むだけ
                var isRich = string.Equals(GetString(text, "textType"), "richText", StringComparison.OrdinalIgnoreCase);
                return Create(name, SharePointColumnKind.String, readOnly || isRich);
            }
            if (TryGetFacet(column, "number", out _) || TryGetFacet(column, "currency", out _)) return Create(name, SharePointColumnKind.Number, readOnly);
            if (TryGetFacet(column, "boolean", out _)) return Create(name, SharePointColumnKind.Bool, readOnly);
            if (TryGetFacet(column, "dateTime", out var dateTime))
            {
                var isDateOnly = string.Equals(GetString(dateTime, "format"), "dateOnly", StringComparison.OrdinalIgnoreCase);
                return Create(name, isDateOnly ? SharePointColumnKind.Date : SharePointColumnKind.DateTime, readOnly);
            }
            if (TryGetFacet(column, "choice", out var choice))
            {
                var choices = choice.TryGetProperty("choices", out var list) && list.ValueKind == JsonValueKind.Array
                    ? list.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String).Select(e => e.GetString()!).ToList()
                    : null;
                //複数選択 (チェックボックス) は値が並びになるので読むだけ
                var isMultiple = string.Equals(GetString(choice, "displayAs"), "checkBoxes", StringComparison.OrdinalIgnoreCase);
                return isMultiple ? Create(name, SharePointColumnKind.Json, true, choices) : Create(name, SharePointColumnKind.String, readOnly, choices);
            }
            if (TryGetFacet(column, "lookup", out var lookup))
            {
                if (GetBool(lookup, "allowMultipleValues")) return null;
                //相手がリストでない参照 (listId が空・"AppPrincipals"。ItemChildCount・_ComplianceFlags・AppAuthor などのシステムの列) は入れない。
                //行の値が「列名 + LookupId」ではなく列名のまま返るか、返らないので、入れるといつも空の列になる
                if (!Guid.TryParse(GetString(lookup, "listId"), out var guid)) return null;
                return Create(name + LookupIdSuffix, SharePointColumnKind.Number, readOnly, null, guid.ToString("D"));
            }
            if (TryGetFacet(column, "personOrGroup", out var person))
            {
                if (GetBool(person, "allowMultipleSelection")) return null;
                //値はサイトのユーザー情報の一覧の ID (Entra ID のオブジェクト ID ではない)。参照の列と同じく、ID の数値で書ける (実物で確認。登録者・更新者は readOnly)
                return Create(name + LookupIdSuffix, SharePointColumnKind.Number, readOnly);
            }
            if (TryGetFacet(column, "calculated", out _)) return Create(name, SharePointColumnKind.String, true);
            return null;
        }

        static bool TryGetFacet(JsonElement column, string name, out JsonElement facet)
            => column.TryGetProperty(name, out facet) && facet.ValueKind == JsonValueKind.Object;

        static bool GetBool(JsonElement element, string name)
            => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;

        static string GetString(JsonElement element, string name)
            => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : string.Empty;
    }
}
