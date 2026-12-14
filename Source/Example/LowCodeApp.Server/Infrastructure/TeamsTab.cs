namespace LowCodeApp.Server.Infrastructure
{
    //Teams の個人用タブの中 (iframe) にこのアプリを出すための設定。appsettings の TeamsTab:Enabled が true のときだけ効く (既定は無効。Docs/Example.md の「Teams のタブの中に出す」)。
    //タブの中ではこのアプリは Teams とは別のサイトの iframe になるので、Cookie を SameSite=None; Secure にし (HTTPS が要る)、iframe に出すことを Teams にだけ許す
    public static class TeamsTab
    {
        //iframe の親として許すホスト (Microsoft の資料にある Teams・Microsoft 365 のホスト)
        const string FrameAncestors = "frame-ancestors 'self' https://teams.microsoft.com https://*.teams.microsoft.com https://*.cloud.microsoft https://*.skype.com https://*.office.com https://*.microsoft365.com";

        public static bool IsEnabled { get; private set; }

        public static void Configure(IConfiguration configuration)
            => IsEnabled = configuration.GetValue<bool>("TeamsTab:Enabled");

        //認証・antiforgery の Cookie を、別のサイトの iframe の中でも送られる形にする
        public static void ApplyTo(CookieBuilder cookie)
        {
            if (!IsEnabled) return;
            cookie.SameSite = SameSiteMode.None;
            cookie.SecurePolicy = CookieSecurePolicy.Always;
        }

        public static void UseTeamsTabHeaders(this WebApplication app)
        {
            if (!IsEnabled) return;
            app.Use(async (context, next) =>
            {
                context.Response.Headers.ContentSecurityPolicy = FrameAncestors;
                await next();
            });
        }
    }
}
