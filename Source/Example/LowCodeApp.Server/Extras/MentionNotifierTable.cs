using Codeer.LowCode.Blazor.Connectors.M365.Extras;
using Codeer.LowCode.Blazor.Connectors.M365.Server;
using Codeer.LowCode.Blazor.Extras.Server.Notification;
using LowCodeApp.Server.Infrastructure;

namespace LowCodeApp.Server.Extras
{
    /// <summary>
    /// 「届け方の名前」→ メンションの通知の、メール以外の届け方 (<see cref="IPersonalNotifier"/>) の対応表。
    /// 名前は、RichTextField の「メンションの届け方 (メール以外)」(MentionNotifiers) の Name で指定する。
    /// </summary>
    /// <remarks>
    /// 届け方はトークンを持ち回るので、名前ごとに 1 つを作って使い回す (呼ばれるたびに作らない)。
    /// 届け方を足すときは <see cref="IPersonalNotifier"/> の実装を用意して、この switch に 1 行足す。
    /// </remarks>
    public static class MentionNotifierTable
    {
        static readonly Lazy<IPersonalNotifier?> _teams = new(CreateTeams);

        public static IPersonalNotifier? Create(string name) => name switch
        {
            "Teams" => _teams.Value,
            _ => null,
        };

        //Teams の「アクティビティ」に出す (Codeer.LowCode.Blazor.Connectors.M365.Extras)。アプリの登録と Teams アプリの設定は appsettings の M365Teams、通知の作り方は TeamsMention。
        //M365Teams を設定していないアプリでは届け方なし (null。デザインに届け方の設定があれば、Extras がサーバーのログに出して送らない)
        static IPersonalNotifier? CreateTeams()
        {
            var config = SystemConfig.Instance;
            if (string.IsNullOrEmpty(config.M365Teams.ClientId)) return null;
            return new TeamsMentionNotifier(new TeamsNotifier(config.M365Teams), config.TeamsMention);
        }
    }
}
