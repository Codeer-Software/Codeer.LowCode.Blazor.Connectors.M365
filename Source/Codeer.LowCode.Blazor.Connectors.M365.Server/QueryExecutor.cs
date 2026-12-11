using Codeer.LowCode.Blazor.DataIO.Connectors;
using Codeer.LowCode.Blazor.Repository.Match;

namespace Codeer.LowCode.Blazor.Connectors.M365.Server
{
    /// <summary>
    /// 読み出しの計画 (<see cref="ReadPlan"/> / <see cref="AggregatePlan"/>) を Microsoft Graph のリストの行の読み出しで実行する。
    /// SharePoint に渡すのは行の ID の指定と、インデックス付きの列の一致 1 つだけ (<see cref="SharePointFilter.Plan"/>)。
    /// 読んだ行に条件の全体をメモリで評価し、並べ・ページを切り・件数を数え・集計する (Microsoft Graph の一覧は並び・件数・行の飛ばしを受け付けない)。
    /// 別の表を読んで値を集める条件 (結合先の列の条件・一覧をまたぐ条件) は、値を集めてから主表の条件 (値のどれかに一致) に読み替える。
    /// どの読み方でも SharePoint から受け取る行が MaxRows を超えたらエラーにする (黙って切り捨てない)。
    /// </summary>
    static class QueryExecutor
    {
        // ---------------------------------------------------------------- 一覧・件数

        /// <summary>行を読む。1 行は計画の Columns の順の値。TotalCount は計画が求めたときだけ (ページを切る前の、条件に合う行の数)。</summary>
        internal static async Task<(List<object?[]> Rows, int? TotalCount)> ReadAsync(SharePointConnection connection, ReadPlan read)
        {
            var maxRows = connection.Settings.MaxRows;
            var joins = NeededJoins(read.Joins, read.MainAlias, read.Columns.Select(e => e.Alias).Concat(read.Order.Select(e => e.Alias)));
            var filter = read.IsEmpty ? new ConstNode(false) : read.Where == null ? null : await ResolveAsync(connection, read.Where, read.Definition);
            if (filter is ConstNode constant)
            {
                if (!constant.Value) return (new(), read.IncludeTotalCount ? 0 : null);
                filter = null;
            }

            //条件に合う行を全部読み (MaxRows まで)、メモリで並べ・ページを切る
            var mainRows = await ReadFilteredAsync(connection, read.Definition, filter, maxRows);
            var total = mainRows.Count;
            if (read.Limit == 0) return (new(), read.IncludeTotalCount ? total : null);

            Dictionary<string, List<Dictionary<string, object?>?>> rowsByAlias;
            if (read.Order.Any(e => e.Alias != read.MainAlias))
            {
                //結合先の列で並べるときは、全部の行に結合先を付けてから並べる
                rowsByAlias = await JoinAsync(connection, read.MainAlias, joins, mainRows);
                var order = Page(SortOrder(read, rowsByAlias, mainRows.Count), read.Offset, read.Limit);
                mainRows = order.Select(i => mainRows[i]).ToList();
                rowsByAlias = rowsByAlias.ToDictionary(e => e.Key, e => order.Select(i => e.Value[i]).ToList());
            }
            else
            {
                //主表の列だけで並べ、返すページの行にだけ結合先を付ける
                var main = new Dictionary<string, List<Dictionary<string, object?>?>> { [read.MainAlias] = mainRows.Cast<Dictionary<string, object?>?>().ToList() };
                var order = Page(SortOrder(read, main, mainRows.Count), read.Offset, read.Limit);
                mainRows = order.Select(i => mainRows[i]).ToList();
                rowsByAlias = await JoinAsync(connection, read.MainAlias, joins, mainRows);
            }

            var result = new List<object?[]>();
            for (var i = 0; i < mainRows.Count; i++)
            {
                var row = new object?[read.Columns.Count];
                for (var c = 0; c < row.Length; c++)
                {
                    object? value = null;
                    rowsByAlias[read.Columns[c].Alias][i]?.TryGetValue(read.Columns[c].Column, out value);
                    row[c] = value;
                }
                result.Add(row);
            }
            return (result, read.IncludeTotalCount ? total : null);
        }

        /// <summary>行の ID で 1 行読む (書き込みの前に今の値と版を読む)。無ければ null。</summary>
        internal static async Task<Dictionary<string, object?>?> ReadRowAsync(SharePointConnection connection, SharePointTableDefinition definition, long id)
            => (await connection.ReadRowsAsync(definition, new ItemsById(new List<long> { id }), connection.Settings.MaxRows)).FirstOrDefault();

        /// <summary>読んだ 1 行が条件に合うか (書き込みの前の確かめ)。</summary>
        internal static async Task<bool> IsMatchAsync(SharePointConnection connection, SharePointTableDefinition definition, FilterNode condition, Dictionary<string, object?> row)
        {
            var filter = await ResolveAsync(connection, condition, definition);
            return SharePointFilter.Evaluate(filter, definition, row) == true;
        }

        //主表の行に結合先の行を付ける (別名 → 行ごとの値。結合先が無い行は null)
        static async Task<Dictionary<string, List<Dictionary<string, object?>?>>> JoinAsync(SharePointConnection connection, string mainAlias, List<JoinPlan> joins, List<Dictionary<string, object?>> mainRows)
        {
            var rowsByAlias = new Dictionary<string, List<Dictionary<string, object?>?>> { [mainAlias] = mainRows.Cast<Dictionary<string, object?>?>().ToList() };
            foreach (var join in joins) rowsByAlias[join.Alias] = await ReadJoinAsync(connection, join, rowsByAlias[join.SourceAlias]);
            return rowsByAlias;
        }

        //使う別名とその結合元をたどった結合だけ (from の順のまま)。条件だけに使う結合は読まない (条件は値を集めて読み替え済み)
        static List<JoinPlan> NeededJoins(List<JoinPlan> joins, string mainAlias, IEnumerable<string> aliases)
        {
            var needed = new HashSet<string>(StringComparer.Ordinal);
            foreach (var alias in aliases)
            {
                for (var a = alias; a != mainAlias && needed.Add(a);) a = joins.First(e => e.Alias == a).SourceAlias;
            }
            return joins.Where(e => needed.Contains(e.Alias)).ToList();
        }

        static List<int> Page(List<int> order, int offset, int? limit)
            => order.Skip(offset).Take(limit ?? int.MaxValue).ToList();

        //メモリでの並び。並びの項目のあとに行の ID。空の値は昇順で後・降順で先 (本体の約束: いつも手元で並べるコネクターは空を昇順で後ろに置く)
        static List<int> SortOrder(ReadPlan read, Dictionary<string, List<Dictionary<string, object?>?>> rowsByAlias, int count)
        {
            var keys = read.Order.Select(e => (e.Alias, e.Column, e.Descending)).ToList();
            if (!keys.Any(e => e.Alias == read.MainAlias && e.Column == SharePointTableDefinition.KeyColumn)) keys.Add((read.MainAlias, SharePointTableDefinition.KeyColumn, false));
            object? Value(int row, string alias, string column)
            {
                object? value = null;
                rowsByAlias[alias][row]?.TryGetValue(column, out value);
                return value;
            }
            var order = Enumerable.Range(0, count).ToList();
            order.Sort((a, b) =>
            {
                for (var k = 0; k < keys.Count; k++)
                {
                    var (alias, column, descending) = keys[k];
                    var x = Value(a, alias, column);
                    var y = Value(b, alias, column);
                    int compare;
                    if (x == null) compare = y == null ? 0 : 1;
                    else if (y == null) compare = -1;
                    else compare = SharePointValues.Compare(x, y);
                    if (compare != 0) return descending ? -compare : compare;
                }
                return a.CompareTo(b);
            });
            return order;
        }

        // ---------------------------------------------------------------- 条件の読み替え

        /// <summary>
        /// 条件の中の「別の表を読んで集める値との一致」(<see cref="InSetNode"/>) を、値を集めて <see cref="ValuesNode"/> にし、畳み直す。
        /// 集めた値が無ければ偽。table はこの条件で絞る表 (集めた値をその列の種類の値にする)。
        /// </summary>
        internal static async Task<FilterNode> ResolveAsync(SharePointConnection connection, FilterNode node, SharePointTableDefinition table)
        {
            var cache = new Dictionary<KeySource, List<object>>(ReferenceEqualityComparer.Instance);
            return QueryPlanner.Fold(await ResolveCoreAsync(connection, QueryPlanner.Fold(node), table, cache));
        }

        static async Task<FilterNode> ResolveCoreAsync(SharePointConnection connection, FilterNode node, SharePointTableDefinition table, Dictionary<KeySource, List<object>> cache)
        {
            switch (node)
            {
                case InSetNode inSet:
                    {
                        if (!cache.TryGetValue(inSet.Source, out var values))
                        {
                            values = await ReadKeysAsync(connection, inSet.Source);
                            cache[inSet.Source] = values;
                        }
                        var kind = table.FindColumn(inSet.Column)!.Kind;
                        var converted = new List<object>();
                        foreach (var value in values)
                        {
                            //列の種類で表せない値 (数値の列に数字でない文字など) はその列のどの行とも一致しない
                            if (SharePointValues.TryConvertJoinKey(kind, value, inSet.Source.CompareAsText, out var c)) converted.Add(c);
                        }
                        return converted.Count == 0 ? new ConstNode(false) : new ValuesNode(inSet.Column, converted);
                    }
                case NotNode not:
                    return new NotNode(await ResolveCoreAsync(connection, not.Child, table, cache));
                case AndNode and:
                    {
                        var children = new List<FilterNode>();
                        foreach (var child in and.Children) children.Add(await ResolveCoreAsync(connection, child, table, cache));
                        return new AndNode(children);
                    }
                case OrNode or:
                    {
                        var children = new List<FilterNode>();
                        foreach (var child in or.Children) children.Add(await ResolveCoreAsync(connection, child, table, cache));
                        return new OrNode(children);
                    }
                default:
                    return node;
            }
        }

        //別の表を条件で読んで、1 つの列の値を集める (重ならない・null は除く)。読む行は MaxRows まで
        static async Task<List<object>> ReadKeysAsync(SharePointConnection connection, KeySource source)
        {
            var filter = await ResolveAsync(connection, source.Filter, source.Definition);
            if (filter is ConstNode { Value: false }) return new();
            var rows = await ReadFilteredAsync(connection, source.Definition, filter is ConstNode ? null : filter, connection.Settings.MaxRows);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var values = new List<object>();
            foreach (var row in rows)
            {
                if (!row.TryGetValue(source.Column, out var value) || value == null) continue;
                if (seen.Add(SharePointValues.KeyText(SharePointValues.ToComparable(value)!))) values.Add(value);
            }
            return values;
        }

        /// <summary>
        /// 条件に合う行を全部読む (SharePoint から受け取る行は MaxRows まで)。並びは行の ID の昇順。
        /// SharePoint には行の ID の指定か、インデックス付きの列 1 つの一致・範囲だけを渡し、読んだ行に条件の全体をメモリで評価する。
        /// </summary>
        internal static async Task<List<Dictionary<string, object?>>> ReadFilteredAsync(SharePointConnection connection, SharePointTableDefinition definition, FilterNode? filter, int maxRows)
        {
            var source = connection.ForceFullScan ? new AllItems() : SharePointFilter.Plan(definition, filter, connection.TimeZone);
            var rows = await connection.ReadRowsAsync(definition, source, maxRows);
            if (filter != null) rows = rows.Where(e => SharePointFilter.Evaluate(filter, definition, e) == true).ToList();
            return rows.OrderBy(e => (decimal)e[SharePointTableDefinition.KeyColumn]!).ToList();
        }

        //結合先の行: 結合元の値を集めて読み (値のどれかに一致)、値で突き合わせる (同じ値の行が複数あれば最初の 1 行)。
        //結合先の列が行の ID なら 50 個ずつ ID で読む。それ以外の列なら全部の値を 1 回で読む (リストを 1 回たどってメモリで絞る)。読む行は合わせて MaxRows まで
        static async Task<List<Dictionary<string, object?>?>> ReadJoinAsync(SharePointConnection connection, JoinPlan join, List<Dictionary<string, object?>?> sourceRows)
        {
            var maxRows = connection.Settings.MaxRows;
            var destination = join.Definition.FindColumn(join.DestinationColumn)!;
            var keys = new List<object>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var row in sourceRows)
            {
                if (row == null || !row.TryGetValue(join.SourceColumn, out var value) || value == null) continue;
                if (!SharePointValues.TryConvertJoinKey(destination.Kind, value, join.CompareAsText, out var converted)) continue;
                if (seen.Add(SharePointValues.KeyText(converted))) keys.Add(converted);
            }

            var batchSize = join.DestinationColumn == SharePointTableDefinition.KeyColumn ? QueryPlanner.JoinBatchSize : Math.Max(1, keys.Count);
            var found = new Dictionary<string, Dictionary<string, object?>>(StringComparer.Ordinal);
            for (var start = 0; start < keys.Count; start += batchSize)
            {
                var filter = new ValuesNode(join.DestinationColumn, keys.Skip(start).Take(batchSize).ToList());
                var rows = await ReadFilteredAsync(connection, join.Definition, filter, maxRows);
                foreach (var values in rows)
                {
                    if (!values.TryGetValue(join.DestinationColumn, out var value) || value == null) continue;
                    found.TryAdd(SharePointValues.KeyText(SharePointValues.ToComparable(value)!), values);
                }
            }

            return sourceRows.Select(row =>
            {
                if (row == null || !row.TryGetValue(join.SourceColumn, out var value) || value == null) return null;
                if (!SharePointValues.TryConvertJoinKey(destination.Kind, value, join.CompareAsText, out var converted)) return null;
                return found.TryGetValue(SharePointValues.KeyText(converted), out var joined) ? joined : null;
            }).ToList();
        }

        // ---------------------------------------------------------------- 集計

        //集計の 1 単位 (1 行)
        sealed class Member
        {
            public Dictionary<string, Dictionary<string, object?>?> Rows { get; } = new(StringComparer.Ordinal);
        }

        /// <summary>
        /// 集計を実行する。Microsoft Graph のリストの API に集計は無いので、条件に合う行を全部読み (MaxRows まで)、結合先を読んで突き合わせ、メモリで集計する。
        /// 件数は行数・それ以外は空の値を除いて集計し、値が 1 つも無ければ null・軸の空の値は 1 つのグループ。
        /// </summary>
        internal static async Task<ConnectorAggregateResult> AggregateAsync(SharePointConnection connection, AggregatePlan plan)
        {
            var maxRows = connection.Settings.MaxRows;
            var filter = plan.IsEmpty ? new ConstNode(false) : plan.Where == null ? null : await ResolveAsync(connection, plan.Where, plan.Definition);
            var isEmpty = filter is ConstNode { Value: false };
            if (filter is ConstNode) filter = null;

            //行を選ぶ集計 (WithinGroupsOf): 先にその集計を実行して、選ばれた軸の値の組を集める。1 行も無ければどの行も選ばれない
            HashSet<string>? withinKeys = null;
            var withinColumns = plan.Within?.Groups.Select(e => e.Column).ToList() ?? new();
            if (plan.Within != null && !isEmpty)
            {
                var selected = await AggregateAsync(connection, plan.Within);
                if (selected.Rows.Count == 0) isEmpty = true;
                withinKeys = selected.Rows.Select(row => TupleKey(row.GroupValues)).ToHashSet(StringComparer.Ordinal);
            }

            var joinedAliases = plan.Groups.Select(e => e.Column).Concat(plan.Groups.Where(e => e.Display != null).Select(e => e.Display!))
                .Concat(plan.Measures.Where(e => e.Column != null).Select(e => e.Column!)).Concat(withinColumns)
                .Where(e => e.Alias != plan.MainAlias).Select(e => e.Alias);
            var members = new List<Member>();
            if (!isEmpty)
            {
                foreach (var row in await ReadFilteredAsync(connection, plan.Definition, filter, maxRows))
                {
                    var member = new Member();
                    member.Rows[plan.MainAlias] = row;
                    members.Add(member);
                }
                //結合先 (結合元の値で読み、突き合わせる)
                foreach (var join in NeededJoins(plan.Joins, plan.MainAlias, joinedAliases))
                {
                    var joined = await ReadJoinAsync(connection, join, members.Select(e => e.Rows.GetValueOrDefault(join.SourceAlias)).ToList());
                    for (var i = 0; i < members.Count; i++) members[i].Rows[join.Alias] = joined[i];
                }
                //選ばれた組に合う行だけ残す (選ぶ集計に軸が無ければ、1 行返っていれば全部の行)
                if (withinKeys != null && withinColumns.Count != 0)
                    members = members.Where(e => withinKeys.Contains(TupleKey(withinColumns.Select(c => ValueOf(e, c))))).ToList();
            }

            //軸でまとめる (軸なしは 1 グループ。行が無くても 1 行返す)
            var groups = new List<List<Member>>();
            if (plan.Groups.Count == 0)
            {
                groups.Add(members);
            }
            else
            {
                var index = new Dictionary<string, List<Member>>(StringComparer.Ordinal);
                foreach (var member in members)
                {
                    var key = TupleKey(plan.Groups.Select(e => ValueOf(member, e.Column)));
                    if (!index.TryGetValue(key, out var list))
                    {
                        list = new();
                        index[key] = list;
                        groups.Add(list);
                    }
                    list.Add(member);
                }
            }

            var rows = new List<ConnectorAggregateRow>();
            foreach (var group in groups)
            {
                var measures = plan.Measures.Select(e => Compute(e, group)).ToArray();
                if (!plan.Having.All(e => IsMatch(measures[e.MeasureIndex], e.Comparison, e.Value))) continue;
                var first = group.FirstOrDefault();
                rows.Add(new ConnectorAggregateRow
                {
                    GroupValues = plan.Groups.Select(e => first == null ? null : ValueOf(first, e.Column)).ToArray(),
                    //表示名は、軸の値が同じ行では同じ値 (最初の行の値を使う)
                    GroupDisplayValues = plan.Groups.Select(e => first == null || e.Display == null ? null : ValueOf(first, e.Display)).ToArray(),
                    MeasureValues = measures,
                });
            }

            //並び (先頭の段から順に比べる)。同じ順位は元の順のまま
            var ordered = rows.Select((row, i) => (row, i)).ToList();
            ordered.Sort((a, b) =>
            {
                foreach (var order in plan.OrderBy)
                {
                    var compare = CompareBy(order, a.row, b.row);
                    if (compare != 0) return compare;
                }
                return a.i.CompareTo(b.i);
            });
            return new ConnectorAggregateResult
            {
                Rows = ordered.Take(plan.Limit ?? int.MaxValue).Select(e => e.row).ToList(),
                TotalCount = members.Count,
                GroupCount = rows.Count,
            };
        }

        //並びの 1 段での比較 (降順の向きまで当てた値)。空の値は昇順で後・降順で先
        static int CompareBy(ConnectorAggregateOrder order, ConnectorAggregateRow a, ConnectorAggregateRow b)
        {
            switch (order)
            {
                case ConnectorMeasureOrder measure:
                    return Direction(CompareNullable(a.MeasureValues[measure.MeasureIndex], b.MeasureValues[measure.MeasureIndex]), measure.IsDescending);
                case ConnectorGroupValueOrder value:
                    return Direction(CompareNullable(a.GroupValues[value.GroupIndex], b.GroupValues[value.GroupIndex]), value.IsDescending);
                case ConnectorGroupDisplayOrder display:
                    return Direction(CompareNullable(a.GroupDisplayValues[display.GroupIndex], b.GroupDisplayValues[display.GroupIndex]), display.IsDescending);
                case ConnectorGroupEmptyLastOrder emptyLast:
                    return (a.GroupValues[emptyLast.GroupIndex] == null ? 1 : 0).CompareTo(b.GroupValues[emptyLast.GroupIndex] == null ? 1 : 0);
                case ConnectorGroupListOrder list:
                    return Direction(Rank(list, a.GroupValues[list.GroupIndex]).CompareTo(Rank(list, b.GroupValues[list.GroupIndex])), list.IsDescending);
                default:
                    throw QueryPlanner.NotSupported($"The order '{order.GetType().Name}' of an aggregation");
            }
        }

        static int Direction(int compare, bool descending) => descending ? -compare : compare;

        static int CompareNullable(object? x, object? y)
            => x == null ? (y == null ? 0 : 1) : y == null ? -1 : SharePointValues.Compare(x, y);

        //候補の順 (候補に無い値は候補の数)
        static int Rank(ConnectorGroupListOrder list, object? value)
        {
            if (value == null) return list.Values.Count;
            var text = SharePointValues.KeyText(SharePointValues.ToComparable(value)!);
            for (var i = 0; i < list.Values.Count; i++)
            {
                if (SharePointValues.KeyText(SharePointValues.ToComparable(list.Values[i])!) == text) return i;
            }
            return list.Values.Count;
        }

        //値の組の突き合わせの文字 (空の値は空の値と一致する)
        static string TupleKey(IEnumerable<object?> values)
            => string.Join("\u0001", values.Select(e => e is { } value ? "v" + SharePointValues.KeyText(SharePointValues.ToComparable(value)!) : "\u0000"));

        static object? ValueOf(Member member, AggregateColumn column)
        {
            object? value = null;
            member.Rows.GetValueOrDefault(column.Alias)?.TryGetValue(column.Column, out value);
            return column.Bucket == null ? value : Truncate(value, column.Bucket);
        }

        /// <summary>
        /// 日付の丸め (結果は期間の始まりの日時。日付の列は 0:00 の日時として丸める)。週は月曜始まり。
        /// 時差は丸める前に足し、年度の月のずれは引いて丸めた後に足す (月の加減で日が無ければその月の末日)。
        /// </summary>
        internal static DateTime? Truncate(object? value, DateBucketSpec bucket)
        {
            DateTime c;
            switch (value)
            {
                case null: return null;
                case DateTime dateTime: c = dateTime; break;
                case DateOnly date: c = date.ToDateTime(TimeOnly.MinValue); break;
                default: throw new M365Exception($"A value of '{value.GetType().Name}' cannot be grouped by a period of a date.", M365ErrorKind.NotSupported);
            }
            c = c.AddMinutes(bucket.ShiftMinutes);
            switch (bucket.Unit)
            {
                case DateBucket.Hour: return new DateTime(c.Year, c.Month, c.Day, c.Hour, 0, 0);
                case DateBucket.Day: return c.Date;
                case DateBucket.Week: return c.Date.AddDays(-(((int)c.DayOfWeek + 6) % 7));
                case DateBucket.Month: return new DateTime(c.Year, c.Month, 1);
            }
            var s = c.AddMonths(-bucket.FiscalMonths);
            var start = bucket.Unit == DateBucket.Quarter ? new DateTime(s.Year, (s.Month - 1) / 3 * 3 + 1, 1) : new DateTime(s.Year, 1, 1);
            return start.AddMonths(bucket.FiscalMonths);
        }

        //件数は行数、それ以外は空の値を除いて集計し、値が 1 つも無ければ null
        static object? Compute(AggregateMeasurePlan measure, List<Member> members)
        {
            if (measure.Column == null) return (long)members.Count;
            var values = members.Select(e => ValueOf(e, measure.Column)).Where(e => e != null).Select(e => e!).ToList();
            switch (measure.Function)
            {
                case AggregateFunction.Count:
                    return (long)values.Count;
                case AggregateFunction.CountDistinct:
                    return (long)values.Select(e => SharePointValues.KeyText(SharePointValues.ToComparable(e)!)).Distinct(StringComparer.Ordinal).Count();
                case AggregateFunction.Sum:
                    return values.Count == 0 ? null : values.Sum(SharePointValues.ToDecimal);
                case AggregateFunction.Avg:
                    return values.Count == 0 ? null : values.Sum(SharePointValues.ToDecimal) / values.Count;
                case AggregateFunction.Min:
                    return values.Count == 0 ? null : values.Aggregate((a, b) => SharePointValues.Compare(a, b) <= 0 ? a : b);
                case AggregateFunction.Max:
                    return values.Count == 0 ? null : values.Aggregate((a, b) => SharePointValues.Compare(a, b) >= 0 ? a : b);
                default:
                    throw QueryPlanner.NotSupported($"The aggregate function '{measure.Function}'");
            }
        }

        static bool IsMatch(object? value, ConnectorComparison comparison, decimal right)
        {
            if (value == null) return false;
            var left = SharePointValues.ToDecimal(value);
            return comparison switch
            {
                ConnectorComparison.Equal => left == right,
                ConnectorComparison.NotEqual => left != right,
                ConnectorComparison.LessThan => left < right,
                ConnectorComparison.LessThanOrEqual => left <= right,
                ConnectorComparison.GreaterThan => left > right,
                ConnectorComparison.GreaterThanOrEqual => left >= right,
                _ => throw QueryPlanner.NotSupported($"The comparison '{comparison}'"),
            };
        }
    }
}
