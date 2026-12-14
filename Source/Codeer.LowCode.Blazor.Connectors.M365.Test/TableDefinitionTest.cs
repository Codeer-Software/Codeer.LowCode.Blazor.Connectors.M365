using Codeer.LowCode.Blazor.Connectors.M365.Server;
using Codeer.LowCode.Blazor.Connectors.M365.Test.Harness;

namespace Codeer.LowCode.Blazor.Connectors.M365.Test
{
    /// <summary>Microsoft Graph の列の定義 → 表の定義。</summary>
    public class TableDefinitionTest
    {
        static string Describe(SharePointColumnDefinition c)
            => $"{c.Name}:{c.Kind}{(c.IsReadOnly ? ":ro" : "")}{(c.IsIndexed ? ":ix" : "")}{(c.IsRequired ? ":req" : "")}";

        [Test]
        public async Task 列の種類と読み取り専用()
        {
            var h = new FakeHarness();
            var definition = await h.Connection.GetTableDefinitionAsync("Customers");

            Assert.That(definition.Columns.Select(Describe), Is.EqualTo(new[]
            {
                "id:Number:ro:ix",
                "Title:String:ix:req",
                "Code:String:ix",
                "Rank:String",
                "Credit:Number",
                "Area:Number:ix",
                "Since:Date",
                "LastContact:DateTime",
                "Active:Bool",
                "Memo:String",
                "Tags:Json:ro",
                "Rich:String:ro",
                "AuthorLookupId:Number:ro",
                "Modified:DateTime:ro",
                "Calc:String:ro",
                "__spETag:String:ro",
            }));
            //相手がリストでない参照 (システムの列) は入れない
            Assert.That(definition.Columns.Select(e => e.Name), Has.None.StartsWith("ItemChildCount").And.None.StartsWith("AppAuthor"));
            Assert.That(definition.FindColumn("Rank")!.Choices, Is.EqualTo(new[] { "A", "B", "C" }));
            Assert.That(definition.FindColumn("Title")!.DisplayName, Is.EqualTo("名前"));
        }

        [Test]
        public async Task 参照の列は相手の表名を持ち複数の参照は入れない()
        {
            var h = new FakeHarness();
            var definition = await h.Connection.GetTableDefinitionAsync("Orders");

            Assert.That(definition.Columns.Select(e => e.Name), Is.EqualTo(new[] { "id", "Title", "CustomerLookupId", "Amount", "OwnerLookupId", "OrderDate", "__spETag" }));
            //ユーザーの列 (1 人) は ID の数値の列で、書ける。相手の表は無い (登録者・更新者は readOnly)
            var owner = definition.FindColumn("OwnerLookupId")!;
            Assert.That((owner.Kind, owner.IsReadOnly, owner.LookupListId, owner.LookupTable), Is.EqualTo((SharePointColumnKind.Number, false, (string?)null, (string?)null)));
            var lookup = definition.FindColumn("CustomerLookupId")!;
            Assert.That((lookup.Kind, lookup.IsReadOnly, lookup.LookupListId, lookup.LookupTable), Is.EqualTo((SharePointColumnKind.Number, false, TestDesign.CustomersListId, "Customers")));
        }

        [Test]
        public async Task 本体に渡す定義の型()
        {
            var h = new FakeHarness();
            var table = (await h.Connector.GetTableDefinitionAsync("Customers"))!;

            Assert.That(table.Name, Is.EqualTo("Customers"));
            var types = table.Columns.ToDictionary(e => e.Name, e => e.NetTypeFullName);
            Assert.That(types["id"], Is.EqualTo(typeof(decimal).FullName));
            Assert.That(types["Since"], Is.EqualTo(typeof(DateOnly).FullName));
            Assert.That(types["LastContact"], Is.EqualTo(typeof(DateTime).FullName));
            Assert.That(types["Active"], Is.EqualTo(typeof(bool).FullName));
            Assert.That(types["Tags"], Is.EqualTo(typeof(string).FullName));
            Assert.That(table.Columns.Where(e => e.IsUtcInstant).Select(e => e.Name), Is.EqualTo(new[] { "LastContact", "Modified" }));
            Assert.That(table.Columns.All(e => e.IsNullable), Is.True);
        }

        [Test]
        public async Task 列の定義は表ごとに1回だけ読む()
        {
            var h = new FakeHarness();
            await h.Connector.GetTableDefinitionAsync("Customers");
            await h.Connector.GetTableDefinitionAsync("Customers");
            Assert.That(h.Fake.GraphRequests.Count(e => e.Path.EndsWith("/columns", StringComparison.Ordinal)), Is.EqualTo(1));
            Assert.That(h.Fake.GraphRequests[0].Query["$select"], Does.Contain("hidden"));
        }

        [Test]
        public void Listsに無い表は例外()
        {
            var h = new FakeHarness();
            var e = Assert.ThrowsAsync<M365Exception>(() => h.Connector.GetTableDefinitionAsync("Nothing"))!;
            Assert.That(e.Kind, Is.EqualTo(M365ErrorKind.NotFound));
            Assert.That(e.Message, Does.Contain("Lists"));
        }

        [Test]
        public void コネクターの列と同じ名前の列があるリストは使えない()
        {
            var h = new FakeHarness();
            h.Many.Columns.Add(TestDesign.Column("__spETag", "x", "text"));
            var e = Assert.ThrowsAsync<M365Exception>(() => h.Connector.GetTableDefinitionAsync("Many"))!;
            Assert.That(e.Message, Does.Contain("__spETag"));
        }

        [Test]
        public async Task 全部の表の定義()
        {
            var h = new FakeHarness();
            Assert.That((await h.Connector.GetTableDefinitionsAsync()).Select(e => e.Name), Is.EquivalentTo(new[] { "Customers", "Orders", "Many" }));
        }
    }
}
