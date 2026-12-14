using Codeer.LowCode.Blazor.Repository.Match;
using System.Globalization;
using static Codeer.LowCode.Blazor.Connectors.M365.Test.Harness.TestUtil;

namespace Codeer.LowCode.Blazor.Connectors.M365.Test.Live
{
    /// <summary>
    /// 証明書 (ClientCertificateThumbprint) で実物の SharePoint につなぐ。コネクターが自分で作るクライアントのアサーション (PS256・x5t#S256) を Microsoft Entra ID が受け付けることを確かめる。
    /// 環境変数 M365Test__CertificateThumbprint (アプリの登録に上げた証明書の拇印。証明書は秘密鍵つきでこのマシンの証明書ストアにある) が無ければ Ignore。
    /// 接続先のほかの値は ConnectionStrings__SharePoint のもの (行の準備は LiveFixture がシークレットで行う。Docs/TestEnvironment.md の 3.10)。
    /// </summary>
    public class LiveCertificateTest
    {
        const string ThumbprintVariable = "M365Test__CertificateThumbprint";

        [Test]
        public async Task 証明書でつないで読める()
        {
            var thumbprint = Environment.GetEnvironmentVariable(ThumbprintVariable) ?? string.Empty;
            if (string.IsNullOrWhiteSpace(thumbprint)) Assert.Ignore($"{ThumbprintVariable} is not set. The test with a certificate is skipped.");

            var h = new LiveHarness(e =>
            {
                e.ClientSecret = string.Empty;
                e.ClientCertificateThumbprint = thumbprint;
            });
            Assert.That(h.Connection.Settings.ClientSecret, Is.Empty);

            var customers = await h.ListAsync("Customer", Value("Code.Value", MatchComparison.Equal, "K-002"));
            Assert.That(customers.Select(Id), Is.EqualTo(new[] { LiveFixture.Customers["c2"].ToString(CultureInfo.InvariantCulture) }));
        }
    }
}
