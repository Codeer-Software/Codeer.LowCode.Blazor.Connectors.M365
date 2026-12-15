namespace Codeer.LowCode.Blazor.Connectors.M365.Server
{
    /// <summary>SharePoint から行を読む方法。</summary>
    abstract record ItemSource;
    /// <summary>リストの行を全部たどる。</summary>
    sealed record AllItems : ItemSource;
    /// <summary>行の ID を指定して 1 行ずつ読む。</summary>
    sealed record ItemsById(List<long> Ids) : ItemSource;
    /// <summary>Microsoft Graph の $filter (インデックス付きの列 1 つ。文字・数値・参照の ID の一致 (値のどれかは or でつなぐ) か、数値・日付・日時の範囲) で絞って読む。</summary>
    sealed record ItemsByFilter(string Filter) : ItemSource;

    /// <summary>
    /// 条件の構文木 → SharePoint から行を読む方法と、読んだ行のメモリでの評価。
    /// SharePoint に渡すのは「条件に合う行を必ず含む」広めの絞り込みだけで、読んだ行にはいつも条件の全体をメモリで評価する (3 値の論理)。
    /// 渡すもの: and でつながる位置にある「行の ID の一致」(1 つ・値のどれか) と「インデックス付きのテキスト / 数値の列・参照の列の ID (〜LookupId) の一致」1 つ。
    /// 次に、同じ列の「値のどれか」(20 個まで。fields/X eq 'a' or fields/X eq 'b')。
    /// 一致が無ければ、「インデックス付きの数値 / 日付 / 日時の列 1 つの比較」(同じ列の比較は and でつなぐ。日付・日時は一致も)。
    /// それ以外 (or・文字の範囲・部分一致・否定・インデックスの無い列・ユーザーの列の ID) は渡さず、リストを全部たどる。
    /// </summary>
    static class SharePointFilter
    {
        /// <summary>行の ID を指定して読む数の上限 (超えたらリストを全部たどる)。</summary>
        internal const int MaxIdLookups = 50;

        //$filter に書く文字の値の長さの上限 (1 行テキストの上限)
        const int MaxFilterTextLength = 255;

        /// <summary>条件に合う行を必ず含む読み方を決める。filter が null なら全部。</summary>
        internal static ItemSource Plan(SharePointTableDefinition definition, FilterNode? filter, TimeZoneInfo? timeZone = null)
        {
            if (filter == null) return new AllItems();
            var conjuncts = filter is AndNode and ? and.Children : new List<FilterNode> { filter };
            foreach (var conjunct in conjuncts)
            {
                if (TryGetIds(conjunct, out var ids)) return new ItemsById(ids);
            }
            foreach (var conjunct in conjuncts)
            {
                if (TryGetIndexedEqual(definition, conjunct, out var text)) return new ItemsByFilter(text);
            }
            foreach (var conjunct in conjuncts)
            {
                if (TryGetIndexedValues(definition, conjunct, out var text)) return new ItemsByFilter(text);
            }
            if (TryGetIndexedRange(definition, conjuncts, timeZone, out var range)) return new ItemsByFilter(range);
            return new AllItems();
        }

        /// <summary>$filter に or でつなぐ一致の数の上限 (超えたらリストを全部たどる)。</summary>
        internal const int MaxFilterValues = 20;

        //インデックス付きの列の「値のどれか」(複数の親に属する子の行など) → 同じ列の一致を or でつなぐ。1 つでも $filter に書けない値があれば渡さない
        static bool TryGetIndexedValues(SharePointTableDefinition definition, FilterNode node, out string filter)
        {
            filter = string.Empty;
            string columnName;
            IEnumerable<object?> values;
            switch (node)
            {
                case ValuesNode set:
                    columnName = set.Column;
                    values = set.Values;
                    break;
                case OrNode any when 1 < any.Children.Count && any.Children.All(e => e is PredicateNode { Operator: PredicateOperator.Equal })
                    && any.Children.Cast<PredicateNode>().Select(e => e.Column).Distinct(StringComparer.Ordinal).Count() == 1:
                    columnName = ((PredicateNode)any.Children[0]).Column;
                    values = any.Children.Cast<PredicateNode>().Select(e => e.Value);
                    break;
                default:
                    return false;
            }
            var clauses = new List<string>();
            foreach (var value in values)
            {
                if (!TryFormatIndexedEqual(definition, columnName, value, out var clause)) return false;
                if (!clauses.Contains(clause)) clauses.Add(clause);
                if (MaxFilterValues < clauses.Count) return false;
            }
            if (clauses.Count == 0) return false;
            filter = string.Join(" or ", clauses);
            return true;
        }

        //インデックス付きの数値・日付・日時の列 1 つの比較 → $filter (最初に見つかった列。同じ列の比較は and でつなぐ: fields/X ge 1 and fields/X le 5)。
        //文字の範囲は渡さない (SharePoint の文字の順は大文字・小文字・全角・半角を区別せず、メモリの比較 (序数) と違うので、合う行を落とすことがある)
        static bool TryGetIndexedRange(SharePointTableDefinition definition, List<FilterNode> conjuncts, TimeZoneInfo? timeZone, out string filter)
        {
            filter = string.Empty;
            string? target = null;
            var parts = new List<string>();
            foreach (var conjunct in conjuncts)
            {
                if (conjunct is not PredicateNode { Value: not null } predicate) continue;
                if (target != null && predicate.Column != target) continue;
                var column = definition.FindColumn(predicate.Column);
                if (column == null || !column.IsIndexed || column.Name == SharePointTableDefinition.KeyColumn || !SharePointTableDefinition.IsSafeName(column.Name)) continue;
                if (column.Name.EndsWith(SharePointTableDefinition.LookupIdSuffix, StringComparison.Ordinal)) continue;
                if (!SharePointValues.TryConvert(column.Kind, predicate.Value, out var converted)) continue;
                var before = parts.Count;
                switch (column.Kind)
                {
                    case SharePointColumnKind.Number:
                        //SharePoint の数値の列は倍精度の浮動小数点で、メモリの比較は decimal。桁の多い境界は倍精度に丸められるので、
                        //「より大きい」「より小さい」をそのまま渡すと、丸めた境界と同じ値の行 (メモリの比較では合う行) を落とすことがある。
                        //境界を含む比較 (ge・le) に広げて渡す (読んだ行はメモリで絞り直す)
                        if (InclusiveOperator(predicate.Operator) is { } op)
                            parts.Add("fields/" + column.Name + " " + op + " " + SharePointValues.FormatNumber((decimal)converted));
                        break;
                    case SharePointColumnKind.DateTime:
                        {
                            //SharePoint の日時は秒まで。秒未満のある値は渡さない (切り捨てると、合う行を落とすことがある)
                            var instant = (DateTime)converted;
                            if (instant.Ticks % TimeSpan.TicksPerSecond != 0) break;
                            if (Operator(predicate.Operator) is { } o) parts.Add("fields/" + column.Name + " " + o + " '" + SharePointValues.FormatInstant(instant) + "'");
                            break;
                        }
                    case SharePointColumnKind.Date:
                        {
                            //日付だけの列は、サイトのタイムゾーンのその日の 0 時の時刻で持たれている。時刻のある値は渡さない。
                            //サイトのタイムゾーンの設定と TimeZone のずれ・夏時間の切り替えの日で合う行を落とさないように、境界を 1 日ずつ広げる (読んだ行はメモリで絞り直す)
                            var date = (DateTime)converted;
                            if (timeZone == null || date.TimeOfDay != TimeSpan.Zero || date < DateRangeMin || DateRangeMax < date) break;
                            var instant = SharePointValues.DateToInstant(date, timeZone);
                            var lower = "fields/" + column.Name + " ge '" + SharePointValues.FormatInstant(instant.AddDays(-1)) + "'";
                            var upper = "fields/" + column.Name + " le '" + SharePointValues.FormatInstant(instant.AddDays(1)) + "'";
                            switch (predicate.Operator)
                            {
                                case PredicateOperator.Equal: parts.Add(lower); parts.Add(upper); break;
                                case PredicateOperator.GreaterThan or PredicateOperator.GreaterThanOrEqual: parts.Add(lower); break;
                                case PredicateOperator.LessThan or PredicateOperator.LessThanOrEqual: parts.Add(upper); break;
                            }
                            break;
                        }
                }
                if (before != parts.Count) target = predicate.Column;
            }
            if (parts.Count == 0) return false;
            filter = string.Join(" and ", parts);
            return true;
        }

        //日付だけの列の境界を 1 日広げても DateTime の範囲に収まる値だけを渡す
        static readonly DateTime DateRangeMin = new(1900, 1, 1);
        static readonly DateTime DateRangeMax = new(8900, 12, 31);

        static string? Operator(PredicateOperator op) => op switch
        {
            PredicateOperator.Equal => "eq",
            PredicateOperator.LessThan => "lt",
            PredicateOperator.LessThanOrEqual => "le",
            PredicateOperator.GreaterThan => "gt",
            PredicateOperator.GreaterThanOrEqual => "ge",
            _ => null,
        };

        //数値の範囲の演算子。境界を含まない比較 (より大きい・より小さい) も、境界を含む比較にして渡す。一致は範囲にしない (一致の道で渡す)
        static string? InclusiveOperator(PredicateOperator op) => op switch
        {
            PredicateOperator.LessThan or PredicateOperator.LessThanOrEqual => "le",
            PredicateOperator.GreaterThan or PredicateOperator.GreaterThanOrEqual => "ge",
            _ => null,
        };

        //行の ID の一致 (1 つ・値のどれか)。ID として表せない値 (小数・負の数・数でない文字) はどの行とも一致しないので外す
        static bool TryGetIds(FilterNode node, out List<long> ids)
        {
            ids = new List<long>();
            IEnumerable<object?> values;
            switch (node)
            {
                case PredicateNode { Column: SharePointTableDefinition.KeyColumn, Operator: PredicateOperator.Equal } predicate:
                    values = new[] { predicate.Value };
                    break;
                case ValuesNode { Column: SharePointTableDefinition.KeyColumn } set:
                    values = set.Values;
                    break;
                case OrNode any when any.Children.Count != 0 && any.Children.All(e => e is PredicateNode { Column: SharePointTableDefinition.KeyColumn, Operator: PredicateOperator.Equal }):
                    values = any.Children.Cast<PredicateNode>().Select(e => e.Value);
                    break;
                default:
                    return false;
            }
            foreach (var value in values)
            {
                if (value == null || !SharePointValues.TryConvert(SharePointColumnKind.Number, value, out var converted)) continue;
                var number = (decimal)converted;
                if (number != decimal.Truncate(number) || number <= 0 || long.MaxValue < number) continue;
                if (!ids.Contains((long)number)) ids.Add((long)number);
            }
            return ids.Count <= MaxIdLookups;
        }

        //インデックス付きの列の一致 → $filter。SharePoint の文字の一致は大文字・小文字を区別しないので、区別する一致 (メモリの評価) より広い
        static bool TryGetIndexedEqual(SharePointTableDefinition definition, FilterNode node, out string filter)
        {
            filter = string.Empty;
            if (node is not PredicateNode { Operator: PredicateOperator.Equal, Value: not null } predicate) return false;
            return TryFormatIndexedEqual(definition, predicate.Column, predicate.Value, out filter);
        }

        static bool TryFormatIndexedEqual(SharePointTableDefinition definition, string columnName, object? value, out string filter)
        {
            filter = string.Empty;
            if (value == null) return false;
            var column = definition.FindColumn(columnName);
            if (column == null || !column.IsIndexed || column.Name == SharePointTableDefinition.KeyColumn || !SharePointTableDefinition.IsSafeName(column.Name)) return false;
            if (!SharePointValues.TryConvert(column.Kind, value, out var converted)) return false;
            if (column.Name.EndsWith(SharePointTableDefinition.LookupIdSuffix, StringComparison.Ordinal))
            {
                //参照の列の ID (親の行に属する子の行): fields/XLookupId eq '3' (実物で確かめた形。ID は文字で書く)。
                //ユーザーの列の ID は実物で確かめていないので渡さない。行の ID として表せない値 (小数・0 以下) はどの行とも一致しないが、$filter には書かずメモリの評価に任せる
                if (column.LookupListId == null || column.Kind != SharePointColumnKind.Number) return false;
                var id = (decimal)converted;
                if (id != decimal.Truncate(id) || id <= 0 || long.MaxValue < id) return false;
                filter = "fields/" + column.Name + " eq '" + ((long)id).ToString(System.Globalization.CultureInfo.InvariantCulture) + "'";
                return true;
            }
            switch (column.Kind)
            {
                case SharePointColumnKind.String:
                    {
                        var text = (string)converted;
                        if (text.Length == 0 || MaxFilterTextLength < text.Length) return false;
                        filter = "fields/" + column.Name + " eq '" + text.Replace("'", "''") + "'";
                        return true;
                    }
                case SharePointColumnKind.Number:
                    filter = "fields/" + column.Name + " eq " + SharePointValues.FormatNumber((decimal)converted);
                    return true;
                default:
                    return false;
            }
        }

        // ---------------------------------------------------------------- メモリでの評価

        /// <summary>
        /// 読んだ行 (<see cref="SharePointValues.ToValues"/> の結果) で条件を評価する。3 値の論理 (空の値との比較は不明)。
        /// 文字の一致は大文字・小文字を区別し (序数)、部分一致は区別しない。文字の "" は null (読んだ時点で null)。
        /// </summary>
        internal static bool? Evaluate(FilterNode node, SharePointTableDefinition definition, Dictionary<string, object?> row)
        {
            switch (node)
            {
                case ConstNode constant:
                    return constant.Value;
                case NotNode not:
                    return !Evaluate(not.Child, definition, row);
                case AndNode and:
                    {
                        bool? result = true;
                        foreach (var child in and.Children)
                        {
                            var value = Evaluate(child, definition, row);
                            if (value == false) return false;
                            if (value == null) result = null;
                        }
                        return result;
                    }
                case OrNode or:
                    {
                        bool? result = false;
                        foreach (var child in or.Children)
                        {
                            var value = Evaluate(child, definition, row);
                            if (value == true) return true;
                            if (value == null) result = null;
                        }
                        return result;
                    }
                case ValuesNode values:
                    return values.Contains(SharePointValues.ToComparable(row.GetValueOrDefault(values.Column)));
                case PredicateNode predicate:
                    return EvaluatePredicate(predicate, definition, row);
                default:
                    throw new InvalidOperationException("Unexpected condition node: " + node.GetType().Name);
            }
        }

        static bool? EvaluatePredicate(PredicateNode predicate, SharePointTableDefinition definition, Dictionary<string, object?> row)
        {
            var column = definition.FindColumn(predicate.Column)!;
            var value = row.GetValueOrDefault(predicate.Column);
            switch (predicate.Operator)
            {
                case PredicateOperator.IsNull:
                    return value == null;
                case PredicateOperator.IsNotNull:
                    return value != null;
            }
            if (value == null || predicate.Value == null) return null;
            if (predicate.Operator == PredicateOperator.Like)
            {
                var text = value as string ?? SharePointValues.KeyText(value);
                var pattern = predicate.Value as string ?? SharePointValues.KeyText(predicate.Value);
                return text.Contains(pattern, StringComparison.OrdinalIgnoreCase);
            }
            //列の種類で表せない値との比較は不明にする
            if (!SharePointValues.TryConvert(column.Kind, predicate.Value, out var right)) return null;
            var compare = SharePointValues.Compare(value, right);
            return predicate.Operator switch
            {
                PredicateOperator.Equal => compare == 0,
                PredicateOperator.NotEqual => compare != 0,
                PredicateOperator.LessThan => compare < 0,
                PredicateOperator.LessThanOrEqual => compare <= 0,
                PredicateOperator.GreaterThan => compare > 0,
                PredicateOperator.GreaterThanOrEqual => compare >= 0,
                _ => null,
            };
        }
    }
}
