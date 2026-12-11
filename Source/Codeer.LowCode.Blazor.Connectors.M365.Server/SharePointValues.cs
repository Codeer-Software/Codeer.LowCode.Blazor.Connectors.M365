using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Codeer.LowCode.Blazor.Connectors.M365.Server
{
    /// <summary>値の変換 (本体のパラメータ・Microsoft Graph の JSON・突き合わせの文字)。</summary>
    static class SharePointValues
    {
        /// <summary>SharePoint に送る日時の書式 (UTC・秒まで)。</summary>
        internal const string DateTimeFormat = "yyyy-MM-dd'T'HH:mm:ss'Z'";

        static readonly Regex NumberText = new(@"^[+-]?([0-9]+(\.[0-9]*)?|\.[0-9]+)([eE][+-]?[0-9]+)?$", RegexOptions.CultureInvariant);

        /// <summary>数値を decimal にする。decimal に入らない値 (桁あふれ・NaN・無限大) は M365Exception。</summary>
        internal static decimal ToDecimal(object value)
        {
            try
            {
                return Convert.ToDecimal(value, CultureInfo.InvariantCulture);
            }
            catch (Exception e) when (e is OverflowException or FormatException or InvalidCastException)
            {
                throw new M365Exception($"The value '{Convert.ToString(value, CultureInfo.InvariantCulture)}' is not a number that SharePoint can store.", M365ErrorKind.InvalidRequest, e);
            }
        }

        /// <summary>数値の文字 (末尾の 0 を落とす: 1.0 と 1 を同じにする)。指数表記にならない。</summary>
        internal static string FormatNumber(decimal value) => (value / 1.000000000000000000000000000000000m).ToString(CultureInfo.InvariantCulture);

        /// <summary>突き合わせ・Id に使う値の文字 (数値は末尾の 0 を落とす)。</summary>
        internal static string KeyText(object value)
        {
            switch (value)
            {
                case decimal d:
                    return FormatNumber(d);
                case sbyte or byte or short or ushort or int or uint or long or ulong or float or double:
                    return KeyText(ToDecimal(value));
                case DateOnly date:
                    return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                case DateTime dateTime:
                    return dateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture);
                case DateTimeOffset offset:
                    return KeyText(offset.UtcDateTime);
                case bool b:
                    return b ? "true" : "false";
                default:
                    return Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
            }
        }

        static bool IsNumber(object value) => value is sbyte or byte or short or ushort or int or uint or long or ulong or float or double or decimal;

        //UTC の時点にする (本体の約束: Kind が Local なら直し、Utc / Unspecified はそのまま UTC の時刻として扱う)
        static DateTime ToUtc(DateTime value)
            => value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : DateTime.SpecifyKind(value, DateTimeKind.Utc);

        /// <summary>
        /// 本体のパラメータの値を列の種類の比較用の値にする (数値 = decimal・日付 = その日の 0 時の DateTime・日時 = UTC の DateTime・真偽 = bool・文字 = string)。
        /// 列の種類で表せない値 (数値の列に数値でない文字など) は false。
        /// </summary>
        internal static bool TryConvert(SharePointColumnKind kind, object value, out object converted)
        {
            converted = value;
            switch (kind)
            {
                case SharePointColumnKind.Number:
                    if (value is bool flag) { converted = flag ? 1m : 0m; return true; }
                    if (IsNumber(value))
                    {
                        try { converted = ToDecimal(value); return true; }
                        catch (M365Exception) { return false; }
                    }
                    if (value is string text && NumberText.IsMatch(text.Trim()) && decimal.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
                    {
                        converted = number;
                        return true;
                    }
                    return false;
                case SharePointColumnKind.Date:
                    //暦の日 (時刻があれば、その日の 0 時からの時刻として比べる)
                    switch (value)
                    {
                        case DateOnly date: converted = date.ToDateTime(TimeOnly.MinValue); return true;
                        case DateTime dateTime: converted = DateTime.SpecifyKind(dateTime, DateTimeKind.Unspecified); return true;
                        case DateTimeOffset offset: converted = offset.DateTime; return true;
                        case string s when DateOnly.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d): converted = d.ToDateTime(TimeOnly.MinValue); return true;
                    }
                    return false;
                case SharePointColumnKind.DateTime:
                    switch (value)
                    {
                        case DateTime dateTime: converted = ToUtc(dateTime); return true;
                        case DateOnly date: converted = DateTime.SpecifyKind(date.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc); return true;
                        case DateTimeOffset offset: converted = offset.UtcDateTime; return true;
                        case string s when TryParseInstant(s, out var parsed): converted = parsed; return true;
                    }
                    return false;
                case SharePointColumnKind.Bool:
                    switch (value)
                    {
                        case bool b: converted = b; return true;
                        case string s when s is "1" or "0" || bool.TryParse(s, out _): converted = s == "1" || (s != "0" && bool.Parse(s)); return true;
                    }
                    if (IsNumber(value))
                    {
                        var d = ToDecimal(value);
                        if (d is 0m or 1m) { converted = d == 1m; return true; }
                    }
                    return false;
                default:
                    converted = value switch
                    {
                        bool b => b ? "true" : "false",
                        _ when IsNumber(value) => FormatNumber(ToDecimal(value)),
                        DateOnly or DateTime or DateTimeOffset => KeyText(value),
                        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty,
                    };
                    return true;
            }
        }

        /// <summary>
        /// 結合の相手の列の種類の値にする (<see cref="TryConvert"/>)。文字にして比べる結合 (asText) では、文字を数にしたときに形が変わる値 ("01" → 1) は結ばない。
        /// </summary>
        internal static bool TryConvertJoinKey(SharePointColumnKind kind, object value, bool asText, out object converted)
        {
            if (!TryConvert(kind, value, out converted)) return false;
            return !asText || kind != SharePointColumnKind.Number || value is not string text || FormatNumber((decimal)converted) == text;
        }

        //時差つきの日時の文字 (2026-12-06T08:00:00Z など) → UTC の DateTime。時差の無い文字は UTC として読む
        static bool TryParseInstant(string text, out DateTime value)
        {
            value = default;
            if (!DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var offset)) return false;
            value = offset.UtcDateTime;
            return true;
        }

        /// <summary>読んだ値 (<see cref="ConvertResult"/> の結果) を比較用の値にする (日付は DateTime)。</summary>
        internal static object? ToComparable(object? value) => value is DateOnly date ? date.ToDateTime(TimeOnly.MinValue) : value;

        /// <summary>比較用の値どうしの比較 (数値は数値・日時は日時・文字は序数・真偽は false &lt; true)。</summary>
        internal static int Compare(object a, object b)
        {
            a = ToComparable(a)!;
            b = ToComparable(b)!;
            if (a is decimal da && b is decimal db) return da.CompareTo(db);
            if (a is string sa && b is string sb) return string.CompareOrdinal(sa, sb);
            if (a.GetType() == b.GetType() && a is IComparable comparable) return comparable.CompareTo(b);
            return string.CompareOrdinal(KeyText(a), KeyText(b));
        }

        static M365Exception TimeZoneRequired(string table, string column)
            => new($"SharePoint list '{table}' has the date-only column '{column}'. Write the time zone of the regional settings of the SharePoint site in TimeZone of the connection string (for example TimeZone=Asia/Tokyo).");

        /// <summary>
        /// Microsoft Graph が返した値 → 列の種類の .NET の値。値が無い・null・文字の "" は null。
        /// 数値 = JSON の数値か数値の文字 / 日時 = 時差つきの日時の文字 → UTC の DateTime / 日付 = 同じ文字をサイトのタイムゾーンの暦の日に / 真偽 = true / false / 複数の値 = JSON の文字。
        /// 読めない値は M365Exception (別の値や文字のままにしない)。
        /// </summary>
        internal static object? ConvertResult(string table, SharePointColumnDefinition column, JsonElement element, TimeZoneInfo? timeZone)
        {
            if (element.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined) return null;
            var text = element.ValueKind == JsonValueKind.String ? element.GetString()! : null;
            if (text != null && text.Length == 0) return null;
            switch (column.Kind)
            {
                case SharePointColumnKind.String:
                    if (text != null) return text;
                    if (element.ValueKind == JsonValueKind.Number) return element.GetRawText();
                    if (element.ValueKind is JsonValueKind.True or JsonValueKind.False) return element.GetBoolean() ? "true" : "false";
                    break;
                case SharePointColumnKind.Number:
                    if (element.ValueKind == JsonValueKind.Number && element.TryGetDecimal(out var d)) return d;
                    if (text != null && NumberText.IsMatch(text) && decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)) return parsed;
                    break;
                case SharePointColumnKind.DateTime:
                    if (text != null && TryParseInstant(text, out var dateTime)) return dateTime;
                    break;
                case SharePointColumnKind.Date:
                    if (text != null && TryParseInstant(text, out var instant))
                    {
                        if (timeZone == null) throw TimeZoneRequired(table, column.Name);
                        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(instant, timeZone));
                    }
                    break;
                case SharePointColumnKind.Bool:
                    if (element.ValueKind is JsonValueKind.True or JsonValueKind.False) return element.GetBoolean();
                    break;
                case SharePointColumnKind.Json:
                    if (element.ValueKind is JsonValueKind.Array or JsonValueKind.Object) return element.GetRawText();
                    if (text != null) return text;
                    break;
            }
            var raw = text ?? element.GetRawText();
            if (100 < raw.Length) raw = raw[..100] + "...";
            var expected = column.Kind switch
            {
                SharePointColumnKind.Number => "a number",
                SharePointColumnKind.Date or SharePointColumnKind.DateTime => "a date and time",
                SharePointColumnKind.Bool => "true or false",
                SharePointColumnKind.Json => "a list of values",
                _ => "text",
            };
            throw new M365Exception($"SharePoint returned a value that cannot be read as {expected} (list '{table}', column '{column.Name}'): '{raw}'.", M365ErrorKind.Unknown);
        }

        /// <summary>
        /// Microsoft Graph の行 (listItem。fields を展開したもの) → 列名と .NET の値 (定義にある列だけ。行に無い列は null)。
        /// 行の ID は listItem.id、版は listItem.eTag (無ければ @odata.etag)。
        /// </summary>
        internal static Dictionary<string, object?> ToValues(SharePointTableDefinition definition, JsonElement item, TimeZoneInfo? timeZone)
        {
            var values = new Dictionary<string, object?>(StringComparer.Ordinal);
            var hasFields = item.TryGetProperty("fields", out var fields) && fields.ValueKind == JsonValueKind.Object;
            foreach (var column in definition.Columns)
            {
                JsonElement element = default;
                bool found;
                if (column.Name == SharePointTableDefinition.KeyColumn) found = item.TryGetProperty("id", out element);
                else if (column.Name == SharePointTableDefinition.ETagColumn) found = item.TryGetProperty("eTag", out element) || item.TryGetProperty("@odata.etag", out element);
                else found = hasFields && fields.TryGetProperty(column.Name, out element);
                values[column.Name] = found ? ConvertResult(definition.Name, column, element, timeZone) : null;
            }
            if (values[SharePointTableDefinition.KeyColumn] == null)
                throw new M365Exception($"SharePoint returned an item without an id (list '{definition.Name}').", M365ErrorKind.Unknown);
            return values;
        }

        /// <summary>
        /// 書く値 → Microsoft Graph の fields に入れる JSON。null は JSON の null (列を空にする)。
        /// 日時は UTC の時刻 (yyyy-MM-ddTHH:mm:ssZ)、日付はサイトのタイムゾーンのその日の 0 時を UTC にした時刻。列の種類で表せない値は M365Exception。
        /// </summary>
        /// <summary>日付だけの列の値 (暦の日) → SharePoint が持つ時刻 (サイトのタイムゾーンのその日の 0 時を UTC にしたもの)。</summary>
        internal static DateTime DateToInstant(DateTime date, TimeZoneInfo timeZone)
        {
            var midnight = DateTime.SpecifyKind(date.Date, DateTimeKind.Unspecified);
            //夏時間の切り替えで 0 時が無い日は、その日の最初の時刻
            if (timeZone.IsInvalidTime(midnight)) midnight = midnight.AddHours(1);
            return TimeZoneInfo.ConvertTimeToUtc(midnight, timeZone);
        }

        /// <summary>UTC の時刻 → Microsoft Graph に書く文字 (yyyy-MM-ddTHH:mm:ssZ)。</summary>
        internal static string FormatInstant(DateTime utc) => utc.ToString(DateTimeFormat, CultureInfo.InvariantCulture);

        internal static JsonNode? ToJson(SharePointTableDefinition definition, SharePointColumnDefinition column, object? value, TimeZoneInfo? timeZone)
        {
            if (value == null) return null;
            if (!TryConvert(column.Kind, value, out var converted))
                throw new M365Exception($"The value '{Convert.ToString(value, CultureInfo.InvariantCulture)}' cannot be written to column '{column.Name}' of SharePoint list '{definition.Name}' ({column.Kind}).", M365ErrorKind.InvalidRequest);
            switch (column.Kind)
            {
                case SharePointColumnKind.Number:
                    return JsonValue.Create((decimal)converted);
                case SharePointColumnKind.Bool:
                    return JsonValue.Create((bool)converted);
                case SharePointColumnKind.DateTime:
                    return JsonValue.Create(FormatInstant((DateTime)converted));
                case SharePointColumnKind.Date:
                    {
                        if (timeZone == null) throw TimeZoneRequired(definition.Name, column.Name);
                        return JsonValue.Create(FormatInstant(DateToInstant((DateTime)converted, timeZone)));
                    }
                default:
                    return JsonValue.Create((string)converted);
            }
        }
    }
}
