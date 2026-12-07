using Codeer.LowCode.Blazor.Connectors.M365.Server;
using Codeer.LowCode.Blazor.DataIO;
using Codeer.LowCode.Blazor.DesignLogic;
using Codeer.LowCode.Blazor.Repository;
using Codeer.LowCode.Blazor.Repository.Data;
using Codeer.LowCode.Blazor.Repository.Match;

namespace Codeer.LowCode.Blazor.Connectors.M365.Test.Harness
{
    /// <summary>
    /// 偽物の Microsoft Graph (<see cref="FakeGraph"/>) + 本物のコネクター + 本体の ModuleDataIO。本体が渡す問い合わせがどんな要求になるかを確かめる。
    /// </summary>
    public sealed class FakeHarness
    {
        public const string TenantId = "contoso.onmicrosoft.com";
        public const string ClientId = "33333333-3333-3333-3333-333333333333";
        public const string ClientSecret = "fake-client-secret";

        public FakeGraph Fake { get; } = new();
        public List<TimeSpan> Delays { get; } = new();
        internal SharePointConnection Connection { get; }
        public SharePointConnector Connector { get; }
        //本体に渡すアクセサ (SharePoint のデータソースはコネクター、それ以外は記録するだけ)
        public RecordingDbAccessor Accessor { get; }
        public DesignData Design { get; }
        public ModuleDataIO IO { get; }

        public FakeList Customers => Fake.Lists[TestDesign.CustomersListId];
        public FakeList Orders => Fake.Lists[TestDesign.OrdersListId];
        public FakeList Many => Fake.Lists[TestDesign.ManyListId];

        /// <param name="createConnector">コネクターの作り方を替えるとき (表の定義の出所を渡すなど)。</param>
        public FakeHarness(Action<SharePointConnectionSettings>? edit = null, Action<DesignData>? editDesign = null,
            Func<SharePointConnection, SharePointConnector>? createConnector = null)
        {
            Fake.Lists[TestDesign.CustomersListId] = new FakeList { Columns = TestDesign.CustomersColumns() };
            Fake.Lists[TestDesign.OrdersListId] = new FakeList { Columns = TestDesign.OrdersColumns() };
            Fake.Lists[TestDesign.ManyListId] = new FakeList { Columns = TestDesign.ManyColumns() };
            Connection = CreateConnection(Fake, Delays, edit);
            Connector = createConnector?.Invoke(Connection) ?? new SharePointConnector(Connection);
            Accessor = new RecordingDbAccessor { Connectors = [Connector] };
            Design = TestDesign.CreateDesign(editDesign);
            IO = new ModuleDataIO(Design, new TestDesign.Auth(), Accessor, null!);
        }

        internal static SharePointConnectionSettings CreateSettings(Action<SharePointConnectionSettings>? edit = null)
        {
            var settings = new SharePointConnectionSettings
            {
                Name = TestDesign.DataSourceName,
                TenantId = TenantId,
                ClientId = ClientId,
                ClientSecret = ClientSecret,
                SiteId = FakeGraph.SiteId,
                Lists = new() { ["Customers"] = TestDesign.CustomersListId, ["Orders"] = TestDesign.OrdersListId, ["Many"] = TestDesign.ManyListId },
                TimeZone = "Asia/Tokyo",
            };
            edit?.Invoke(settings);
            return settings;
        }

        /// <summary>偽物への接続。やり直しは待たずに delays に記録する。</summary>
        internal static SharePointConnection CreateConnection(FakeGraph fake, List<TimeSpan> delays, Action<SharePointConnectionSettings>? edit = null)
            => new(CreateSettings(edit), fake)
            {
                Delay = e =>
                {
                    lock (delays) delays.Add(e);
                    return Task.CompletedTask;
                },
            };

        // ---------------------------------------------------------------- 本体の ModuleDataIO を通す操作

        public async Task<List<ModuleData>> ListAsync(string module, MatchConditionBase? condition, params SortCondition[] sorts)
        {
            var search = new SearchCondition(module) { Condition = condition };
            search.SortConditions.AddRange(sorts);
            return (await IO.GetListAsync(search, 0)).Items;
        }

        Task<List<ModuleSubmitResult>> SubmitAsync(ModuleSubmitData data) => IO.SubmitWithTransactionAsync(new() { data });

        public async Task<ModuleSubmitResult> AddAsync(string module, Action<ModuleData> fill)
        {
            var tempId = IdFieldData.NewId();
            var data = new ModuleData { Name = module };
            data.Fields["Id"] = tempId;
            fill(data);
            return (await SubmitAsync(new ModuleSubmitData { ModuleName = module, Id = tempId.Value!, Add = new() { data } })).Single();
        }

        public async Task<ModuleSubmitResult> UpdateAsync(string module, string id, Action<ModuleData> fill)
        {
            var data = new ModuleData { Name = module };
            data.Fields["Id"] = new IdFieldData { Value = id };
            fill(data);
            return (await SubmitAsync(new ModuleSubmitData { ModuleName = module, Id = id, Update = new() { data } })).Single();
        }

        public async Task<ModuleSubmitResult> DeleteAsync(string module, string id)
            => (await SubmitAsync(new ModuleSubmitData { ModuleName = module, Id = id, Delete = new() { new ModuleDeleteInfo { ModuleName = module, Id = id } } })).Single();
    }
}
