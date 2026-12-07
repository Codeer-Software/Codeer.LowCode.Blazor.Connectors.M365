using Codeer.LowCode.Blazor.DataIO.Connectors;
using Codeer.LowCode.Blazor.DataIO.Db.Definition;
using System.Text.Json.Nodes;

namespace Codeer.LowCode.Blazor.Connectors.M365.Server
{
    /// <summary>
    /// SharePoint Online のサイト 1 つ (データソース 1 つ) を受け持つコネクター。本体が渡す問い合わせを、Microsoft Graph のリストの行の読み書きにする。
    /// SharePoint に渡す条件は行の ID とインデックス付きの列の一致だけで、それ以外の条件・並び・ページ・件数・結合・集計は、行を読んでメモリで処理する。
    /// ホストは DbAccessor (Codeer.LowCode.Blazor.DbAccess) の Connectors に渡す: <c>new DbAccessor(dataSources) { Connectors = connections.Select(e => new SharePointConnector(e, metadataFile)).ToArray() }</c>。
    /// SharePoint への書き込みはトランザクションに入らない (1 件ごとに確定し、ロールバックで戻らない)。
    /// </summary>
    public class SharePointConnector : IDataSourceConnector
    {
        readonly SharePointConnection _connection;
        readonly SharePointMetadataFile? _metadataFile;

        /// <param name="connection">SharePoint への接続 (<see cref="SharePointConnection.FromDataSources"/>)。</param>
        /// <param name="metadataFile">
        /// 表の定義の出所。指定すると表の定義をこのファイルから読み、SharePoint に取りに行かない (ファイルに無い表は無い)。
        /// デザイナは <see cref="SharePointMetadataFile.FromProject"/>、Web アプリは <see cref="SharePointMetadataFile.FromDeployedDesign"/>。
        /// null なら表ごとに最初の 1 回 SharePoint のリストの列の定義を読む。
        /// </param>
        public SharePointConnector(SharePointConnection connection, SharePointMetadataFile? metadataFile = null)
        {
            _connection = connection;
            _metadataFile = metadataFile;
        }

        internal SharePointConnection Connection => _connection;

        public string DataSourceName => _connection.Settings.Name;

        // ---------------------------------------------------------------- 定義

        //表の定義。ファイルから読むときは、リストの ID を接続文字列の Lists のものにする (ファイルのリストの ID は書き出した環境のもの)
        internal Task<SharePointTableDefinition> GetDefinitionAsync(string table)
        {
            if (_metadataFile == null) return _connection.GetTableDefinitionAsync(table);
            if (!_connection.Settings.Lists.TryGetValue(table, out var listId))
                throw new M365Exception($"SharePoint data source '{DataSourceName}': table '{table}' is not in Lists of the connection string.", M365ErrorKind.NotFound);
            var definition = _metadataFile.Load(DataSourceName).FirstOrDefault(e => e.Name == table) ?? throw _metadataFile.TableNotFound(DataSourceName, table);
            return Task.FromResult(definition.WithListId(listId));
        }

        public async Task<List<DbTableDefinition>> GetTableDefinitionsAsync()
        {
            //ファイルから読むときは、ファイルにあって接続文字列の Lists にもある表
            if (_metadataFile != null)
                return _metadataFile.Load(DataSourceName).Where(e => _connection.Settings.Lists.ContainsKey(e.Name)).Select(e => e.ToTableDefinition()).ToList();
            return (await _connection.GetTableDefinitionsAsync()).Select(e => e.ToTableDefinition()).ToList();
        }

        //表が無いときは、どこを直せばよいか (接続文字列の Lists・メタ情報の更新) を入れた例外で伝える
        public async Task<DbTableDefinition?> GetTableDefinitionAsync(string tableName)
            => (await GetDefinitionAsync(tableName)).ToTableDefinition();

        // ---------------------------------------------------------------- 読み出し

        public async Task<ConnectorSelectResult> SelectAsync(ConnectorSelectQuery query)
        {
            var (rows, totalCount) = await QueryExecutor.ReadAsync(_connection, await QueryPlanner.SelectAsync(query, GetDefinitionAsync));
            return new ConnectorSelectResult { Rows = rows, TotalCount = totalCount };
        }

        public async Task<ConnectorAggregateResult> AggregateAsync(ConnectorAggregateQuery query)
            => await QueryExecutor.AggregateAsync(_connection, await QueryPlanner.AggregateAsync(query, GetDefinitionAsync));

        // ---------------------------------------------------------------- 書き込み

        public async Task<ConnectorInsertResult> InsertAsync(ConnectorInsertCommand command)
        {
            var definition = await GetDefinitionAsync(command.TableName);
            if (command.KeyColumnNames.Any(e => e != SharePointTableDefinition.KeyColumn) || 1 < command.KeyColumnNames.Count) throw IdNotKey(definition);
            var fields = CreateFields(definition, command.Values, true);
            var id = await _connection.CreateAsync(definition, fields);
            //読み出しで返すキーの列の値と同じ型 (decimal)
            return new ConnectorInsertResult { KeyValues = command.KeyColumnNames.Select(_ => (object)(decimal)id).ToArray() };
        }

        /// <summary>
        /// 行を書き換える。先に行を読み、版 (ExpectedVersion)・ほかの条件 (Where。削除済みでないことなど) に合うことを確かめてから、
        /// 読んだときの版 (eTag) を If-Match で送って書く。確かめた後に別の更新が入っていたら SharePoint が断る (書き換えなかったことを返す)。
        /// </summary>
        public async Task<ConnectorUpdateResult> UpdateAsync(ConnectorUpdateCommand command)
        {
            var definition = await GetDefinitionAsync(command.TableName);
            var id = GetId(definition, command.Key);
            var fields = CreateFields(definition, command.Values, false);

            var row = await QueryExecutor.ReadRowAsync(_connection, definition, id);
            if (row == null) return new ConnectorUpdateResult { IsUpdated = false };
            if (command.ExpectedVersion is { } expectedVersion)
            {
                if (definition.FindColumn(expectedVersion.ColumnName) == null) throw new M365Exception($"Table '{definition.Name}' has no column '{expectedVersion.ColumnName}'.");
                FilterNode version = expectedVersion.Value == null
                    ? new PredicateNode(expectedVersion.ColumnName, PredicateOperator.IsNull, null)
                    : new PredicateNode(expectedVersion.ColumnName, PredicateOperator.Equal, expectedVersion.Value);
                if (SharePointFilter.Evaluate(version, definition, row) != true) return new ConnectorUpdateResult { IsUpdated = false };
            }
            if (command.Where != null &&
                !await QueryExecutor.IsMatchAsync(_connection, definition, await QueryPlanner.FilterAsync(definition, command.Where, GetDefinitionAsync), row))
                return new ConnectorUpdateResult { IsUpdated = false };

            if (fields.Count == 0) return new ConnectorUpdateResult { IsUpdated = true };
            var isUpdated = await _connection.UpdateAsync(definition, id, fields, row[SharePointTableDefinition.ETagColumn] as string);
            return new ConnectorUpdateResult { IsUpdated = isUpdated };
        }

        public async Task<ConnectorDeleteResult> DeleteAsync(ConnectorDeleteCommand command)
        {
            var definition = await GetDefinitionAsync(command.TableName);
            await _connection.DeleteAsync(definition, GetId(definition, command.Key));
            return new ConnectorDeleteResult();
        }

        static M365Exception IdNotKey(SharePointTableDefinition definition)
            => new($"An item of SharePoint list '{definition.Name}' can only be written by its id. Bind the Id field to the column '{SharePointTableDefinition.KeyColumn}'.");

        static long GetId(SharePointTableDefinition definition, List<ConnectorColumnValue> key)
        {
            if (key.Count != 1 || key[0].ColumnName != SharePointTableDefinition.KeyColumn) throw IdNotKey(definition);
            var value = key[0].Value;
            if (value != null && SharePointValues.TryConvert(SharePointColumnKind.Number, value, out var converted) &&
                converted is decimal d && d == decimal.Truncate(d) && 0 < d && d <= long.MaxValue)
                return (long)d;
            throw new M365Exception($"The id of the SharePoint item to write is missing or invalid (list '{definition.Name}').", M365ErrorKind.InvalidRequest);
        }

        /// <summary>
        /// 書き込みの本文の fields。読み取り専用の列は、作成では行の ID 以外は値があっても送らず、行の ID に値があればエラー。更新の対象に入っていればエラー。
        /// 作成では値が null の列は送らない (SharePoint の既定値になる)。更新で値が null の列は JSON の null を送る (列を空にする)。
        /// </summary>
        JsonObject CreateFields(SharePointTableDefinition definition, IEnumerable<ConnectorColumnValue> values, bool isInsert)
        {
            var fields = new JsonObject();
            foreach (var item in values)
            {
                var name = item.ColumnName;
                var column = definition.FindColumn(name) ?? throw new M365Exception($"Table '{definition.Name}' has no column '{name}'.");
                var value = item.Value is DBNull ? null : item.Value;
                if (column.IsReadOnly)
                {
                    //作成では、SharePoint が自分で決める列 (版・作成日時・更新日時・作成者・更新者など) の値は送らない
                    //(レコードのコピーは、これらを表示しているフィールドの値も写して作成に乗せる)。行の ID の指定だけはエラー
                    if (isInsert && (value == null || name != SharePointTableDefinition.KeyColumn)) continue;
                    throw new M365Exception($"Column '{name}' of SharePoint list '{definition.Name}' is read-only and cannot be written.");
                }
                if (isInsert && value == null) continue;
                fields[name] = SharePointValues.ToJson(definition, column, value, _connection.TimeZone);
            }
            return fields;
        }
    }
}
