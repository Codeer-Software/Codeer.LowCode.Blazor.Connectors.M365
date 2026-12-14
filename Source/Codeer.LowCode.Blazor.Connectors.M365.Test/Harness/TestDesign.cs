using Codeer.LowCode.Blazor.DataIO;
using Codeer.LowCode.Blazor.DesignLogic;
using Codeer.LowCode.Blazor.Repository;
using Codeer.LowCode.Blazor.Repository.Data;
using Codeer.LowCode.Blazor.Repository.Design;
using Codeer.LowCode.Blazor.Repository.Match;
using System.Reflection;
using System.Text.Json.Nodes;

namespace Codeer.LowCode.Blazor.Connectors.M365.Test.Harness
{
    /// <summary>
    /// テストのリストの列の定義 (偽物の Microsoft Graph の columns の応答) とモジュールのデザイン。データソース名は "SP"。
    /// 表: Customers / Orders (Customer が Customers への参照) / Many。
    /// </summary>
    public static class TestDesign
    {
        public const string DataSourceName = "SP";
        public const string CustomersListId = "aaaaaaaa-0000-0000-0000-000000000001";
        public const string OrdersListId = "aaaaaaaa-0000-0000-0000-000000000002";
        public const string ManyListId = "aaaaaaaa-0000-0000-0000-000000000003";

        // ---------------------------------------------------------------- 列の定義

        public static JsonObject Column(string name, string displayName, string facet, JsonObject? facetValue = null, Action<JsonObject>? edit = null)
        {
            var column = new JsonObject
            {
                ["id"] = Guid.NewGuid().ToString("D"),
                ["name"] = name,
                ["displayName"] = displayName,
                ["hidden"] = false,
                ["readOnly"] = false,
                ["required"] = false,
                ["indexed"] = false,
                [facet] = facetValue ?? new JsonObject(),
            };
            edit?.Invoke(column);
            return column;
        }

        static JsonArray Names(params string[] names) => new(names.Select(e => (JsonNode)JsonValue.Create(e)!).ToArray());

        public static JsonArray CustomersColumns() => new(
            Column("Title", "名前", "text", null, e => { e["indexed"] = true; e["required"] = true; }),
            Column("LinkTitle", "名前", "text", null, e => e["readOnly"] = true),
            Column("Code", "コード", "text", null, e => e["indexed"] = true),
            Column("Rank", "ランク", "choice", new JsonObject { ["displayAs"] = "dropDownMenu", ["choices"] = Names("A", "B", "C") }),
            Column("Credit", "与信", "number"),
            Column("Area", "地区", "number", null, e => e["indexed"] = true),
            Column("Since", "登録日", "dateTime", new JsonObject { ["format"] = "dateOnly" }),
            Column("LastContact", "最終連絡", "dateTime", new JsonObject { ["format"] = "dateTime" }),
            Column("Active", "有効", "boolean"),
            Column("Memo", "メモ", "text", new JsonObject { ["allowMultipleLines"] = true, ["textType"] = "plain" }),
            Column("Tags", "タグ", "choice", new JsonObject { ["displayAs"] = "checkBoxes", ["choices"] = Names("x", "y") }),
            Column("Rich", "説明", "text", new JsonObject { ["allowMultipleLines"] = true, ["textType"] = "richText" }),
            Column("Author", "登録者", "personOrGroup", new JsonObject { ["allowMultipleSelection"] = false }, e => e["readOnly"] = true),
            Column("Members", "担当", "personOrGroup", new JsonObject { ["allowMultipleSelection"] = true }),
            Column("Modified", "更新日時", "dateTime", new JsonObject { ["format"] = "dateTime" }, e => e["readOnly"] = true),
            Column("Calc", "計算", "calculated", new JsonObject { ["formula"] = "=1", ["outputType"] = "number" }),
            //システムの列 (相手がリストでない参照。実物の列の定義の形)
            Column("ItemChildCount", "Item Child Count", "lookup", new JsonObject { ["allowMultipleValues"] = false, ["allowUnlimitedLength"] = false, ["columnName"] = "ItemChildCount", ["listId"] = "", ["primaryLookupColumnId"] = "ID" }, e => e["readOnly"] = true),
            Column("AppAuthor", "App Created By", "lookup", new JsonObject { ["allowMultipleValues"] = false, ["allowUnlimitedLength"] = false, ["columnName"] = "Title", ["listId"] = "AppPrincipals" }, e => e["readOnly"] = true),
            Column("Secret", "隠し", "text", null, e => e["hidden"] = true),
            Column("Site", "リンク", "hyperlinkOrPicture"));

        public static JsonArray OrdersColumns() => new(
            Column("Title", "摘要", "text", null, e => e["indexed"] = true),
            Column("Customer", "顧客", "lookup", new JsonObject { ["listId"] = CustomersListId, ["columnName"] = "Title", ["allowMultipleValues"] = false }, e => e["indexed"] = true),
            Column("Related", "関連", "lookup", new JsonObject { ["listId"] = CustomersListId, ["columnName"] = "Title", ["allowMultipleValues"] = true }),
            Column("Amount", "金額", "number"),
            Column("Owner", "担当者", "personOrGroup", new JsonObject { ["allowMultipleSelection"] = false }),
            Column("OrderDate", "受注日", "dateTime", new JsonObject { ["format"] = "dateOnly" }));

        public static JsonArray ManyColumns() => new(
            Column("Title", "題", "text"),
            Column("No", "番号", "number"));

        // ---------------------------------------------------------------- モジュール

        static ModuleDesign Module(string name, string table)
            => new() { Name = name, DataSourceName = DataSourceName, DbTable = table, CanCreate = true, CanUpdate = true, CanDelete = true };

        static LinkFieldDesign Link(string name, string column, string module, string display)
            => new() { Name = name, DbColumn = column, SearchCondition = new SearchCondition(module), ValueVariable = "Id.Value", DisplayTextVariable = display };

        public static DesignData CreateDesign(Action<DesignData>? edit = null)
        {
            var d = new DesignData();
            var modules = (IEditableModuleDesign)d.Modules;

            var customer = Module("Customer", "Customers");
            customer.Fields.Add(new IdFieldDesign { Name = "Id", DbColumn = "id" });
            customer.Fields.Add(new TextFieldDesign { Name = "Name", DbColumn = "Title" });
            customer.Fields.Add(new TextFieldDesign { Name = "Code", DbColumn = "Code" });
            customer.Fields.Add(new TextFieldDesign { Name = "Rank", DbColumn = "Rank" });
            customer.Fields.Add(new NumberFieldDesign { Name = "Credit", DbColumn = "Credit" });
            customer.Fields.Add(new NumberFieldDesign { Name = "Area", DbColumn = "Area" });
            customer.Fields.Add(new DateFieldDesign { Name = "Since", DbColumn = "Since" });
            customer.Fields.Add(new DateTimeFieldDesign { Name = "LastContact", DbColumn = "LastContact", SaveAsUtc = true });
            customer.Fields.Add(new BooleanFieldDesign { Name = "Active", DbColumn = "Active" });
            customer.Fields.Add(new TextFieldDesign { Name = "Memo", DbColumn = "Memo" });
            customer.Fields.Add(new TextFieldDesign { Name = "Tags", DbColumn = "Tags" });
            //フィールド名を UpdatedAt にすると本体のシステムフィールドになり、保存のたびに今の時刻が書かれる
            customer.Fields.Add(new DateTimeFieldDesign { Name = "Updated", DbColumn = "Modified", SaveAsUtc = true });
            customer.Fields.Add(new ListFieldDesign
            {
                Name = "Orders",
                SearchCondition = new SearchCondition("Order")
                {
                    Condition = MultiMatchCondition.And(new FieldVariableMatchCondition { SearchTargetVariable = "Customer.Value", Comparison = MatchComparison.Equal, Variable = "Id.Value" }),
                },
            });
            modules.Add(customer);

            var locked = Module("CustomerLocked", "Customers");
            locked.Fields.Add(new IdFieldDesign { Name = "Id", DbColumn = "id" });
            locked.Fields.Add(new TextFieldDesign { Name = "Name", DbColumn = "Title" });
            locked.Fields.Add(new OptimisticLockingFieldDesign { Name = SystemFieldNames.OptimisticLocking, DbColumn = "__spETag", IncrementVersion = false });
            modules.Add(locked);

            var order = Module("Order", "Orders");
            order.Fields.Add(new IdFieldDesign { Name = "Id", DbColumn = "id" });
            order.Fields.Add(new TextFieldDesign { Name = "Note", DbColumn = "Title" });
            order.Fields.Add(Link("Customer", "CustomerLookupId", "Customer", "Name.Value"));
            order.Fields.Add(new NumberFieldDesign { Name = "Amount", DbColumn = "Amount" });
            order.Fields.Add(new DateFieldDesign { Name = "OrderDate", DbColumn = "OrderDate" });
            //リンク越しの項目 (結合先の列)
            order.Fields.Add(new TextFieldDesign { Name = "Customer.Name", DbColumn = "Title" });
            modules.Add(order);

            var many = Module("Many", "Many");
            many.Fields.Add(new IdFieldDesign { Name = "Id", DbColumn = "id" });
            many.Fields.Add(new TextFieldDesign { Name = "Title", DbColumn = "Title" });
            many.Fields.Add(new NumberFieldDesign { Name = "No", DbColumn = "No" });
            modules.Add(many);

            edit?.Invoke(d);
            AdjustDesign(d);
            return d;
        }

        //実行時のデザインの読み込みと同じ正規化 (本体の internal なので、テストだけリフレクションで呼ぶ。ほかのコネクターのハーネスと同じ)
        static void AdjustDesign(DesignData d)
        {
            var adjust = typeof(DesignData).Assembly.GetType("Codeer.LowCode.Blazor.DesignLogic.ModuleDesignConsistencyLogic")!
                .GetMethod("Adjust", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public, new[] { typeof(DesignData) })!;
            adjust.Invoke(null, new object[] { d });
        }

        public sealed class Auth : IAuthenticationContext
        {
            public Task<string> GetCurrentUserIdAsync() => Task.FromResult("U1");
        }
    }

    /// <summary>テストの共通の道具。</summary>
    public static class TestUtil
    {
        public static FieldValueMatchCondition Value(string variable, MatchComparison comparison, object? value)
            => new() { SearchTargetVariable = variable, Comparison = comparison, Value = value == null ? new NullValue() : MultiTypeValue.Create(value) };

        public static MatchConditionBase Not(MatchConditionBase condition)
        {
            var not = MultiMatchCondition.And(condition);
            ((MultiMatchCondition)not).IsNot = true;
            return not;
        }

        public static string Id(ModuleData data) => ((IdFieldData)data.Fields["Id"]).Value!;

        public static T? Field<T>(ModuleData data, string name) where T : FieldDataBase
            => data.Fields.TryGetValue(name, out var value) ? (T)value : null;
    }
}
