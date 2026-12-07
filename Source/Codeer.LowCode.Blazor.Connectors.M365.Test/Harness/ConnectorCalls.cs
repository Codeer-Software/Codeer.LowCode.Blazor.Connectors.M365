using Codeer.LowCode.Blazor.Connectors.M365.Server;
using Codeer.LowCode.Blazor.DataIO.Connectors;
using System.Globalization;

namespace Codeer.LowCode.Blazor.Connectors.M365.Test.Harness
{
    /// <summary>コネクターの口を直接呼ぶ道具 (本体の ModuleDataIO を通さない呼び出し。本体が渡すのと同じ形の部品を組む)。</summary>
    public static class ConnectorCalls
    {
        const string Key = "id";

        static List<ConnectorColumnValue> Values((string Column, object? Value)[] values)
            => values.Select(e => new ConnectorColumnValue { ColumnName = e.Column, Value = e.Value }).ToList();

        /// <summary>1 行足す。戻り値は足した行の ID の文字。</summary>
        public static async Task<string> InsertAsync(this SharePointConnector connector, string table, params (string Column, object? Value)[] values)
        {
            var result = await connector.InsertAsync(new ConnectorInsertCommand { TableName = table, Values = Values(values), KeyColumnNames = { Key } });
            return Convert.ToString(result.KeyValues.Single(), CultureInfo.InvariantCulture)!;
        }

        /// <summary>1 行書き換える。戻り値は書き換えたか。</summary>
        public static async Task<bool> UpdateAsync(this SharePointConnector connector, string table, object id, params (string Column, object? Value)[] values)
            => (await connector.UpdateAsync(new ConnectorUpdateCommand { TableName = table, Values = Values(values), Key = { new ConnectorColumnValue { ColumnName = Key, Value = id } } })).IsUpdated;

        /// <summary>1 行消す。</summary>
        public static Task DeleteAsync(this SharePointConnector connector, string table, object id)
            => connector.DeleteAsync(new ConnectorDeleteCommand { TableName = table, Key = { new ConnectorColumnValue { ColumnName = Key, Value = id } } });
    }
}
