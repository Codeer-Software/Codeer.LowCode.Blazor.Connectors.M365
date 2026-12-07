using Codeer.LowCode.Blazor.Connectors.M365.Server;
using Codeer.LowCode.Blazor.Connectors.M365.Test.Harness;
using Codeer.LowCode.Blazor.SystemSettings;

namespace Codeer.LowCode.Blazor.Connectors.M365.Test
{
    /// <summary>接続文字列の読み取りと確かめ。</summary>
    public class SettingsTest
    {
        const string Base = "Provider=SharePoint;TenantId=contoso.onmicrosoft.com;ClientId=33333333-3333-3333-3333-333333333333;" +
            "SiteId=contoso.sharepoint.com,11111111-1111-1111-1111-111111111111,22222222-2222-2222-2222-222222222222;";
        const string List1 = "aaaaaaaa-0000-0000-0000-000000000001";
        const string List2 = "aaaaaaaa-0000-0000-0000-000000000002";

        static DataSource Source(string connectionString) => new() { Name = "SP", DataSourceType = DataSourceType.Connector, ConnectionString = connectionString };

        static SharePointConnectionSettings Read(string connectionString)
        {
            var settings = SharePointConnectionSettings.FromDataSource(Source(connectionString))!;
            settings.Validate();
            return settings;
        }

        [Test]
        public void 接続文字列を読む()
        {
            var settings = Read(Base + $"ClientSecret=s3cret;Lists=Assets:{List1}, Inspections:{List2.ToUpperInvariant()};MaxRows=300;TimeoutSeconds=20;TimeZone=Asia/Tokyo");

            Assert.That(settings.Name, Is.EqualTo("SP"));
            Assert.That(settings.TenantId, Is.EqualTo("contoso.onmicrosoft.com"));
            Assert.That(settings.ClientSecret, Is.EqualTo("s3cret"));
            Assert.That(settings.Lists, Is.EqualTo(new Dictionary<string, string> { ["Assets"] = List1, ["Inspections"] = List2 }));
            Assert.That((settings.MaxRows, settings.TimeoutSeconds), Is.EqualTo((300, 20)));
            Assert.That(settings.GetTimeZone()!.BaseUtcOffset, Is.EqualTo(TimeSpan.FromHours(9)));
        }

        [Test]
        public void 既定値()
        {
            var settings = Read(Base + "ClientSecret=s");
            Assert.That((settings.MaxRows, settings.TimeoutSeconds), Is.EqualTo((5000, 100)));
            Assert.That(settings.GetTimeZone(), Is.Null);
            Assert.That(settings.Lists, Is.Empty);
        }

        [TestCase("Data Source=app.db")]
        [TestCase("Provider=Pleasanter;Url=https://example.com/")]
        [TestCase("")]
        public void SharePoint用でないデータソースはnull(string connectionString)
            => Assert.That(SharePointConnectionSettings.FromDataSource(Source(connectionString)), Is.Null);

        [Test]
        public void FromDataSourcesはSharePoint用だけを接続にし同じ設定には同じ接続を返す()
        {
            var sources = new[] { Source("Data Source=app.db"), Source(Base + "ClientSecret=same-connection-test") };
            var first = SharePointConnection.FromDataSources(sources);
            var second = SharePointConnection.FromDataSources(sources);
            Assert.That(first, Has.Count.EqualTo(1));
            Assert.That(second.Single(), Is.SameAs(first.Single()));
        }

        [TestCase("ClientSecret=s;TenantId=", "TenantId")]
        [TestCase("ClientSecret=s;TenantId=a/b", "TenantId")]
        [TestCase("ClientSecret=s;ClientId=abc", "ClientId")]
        [TestCase("", "ClientSecret")]
        [TestCase("ClientSecret=s;ClientCertificateThumbprint=00112233445566778899AABBCCDDEEFF00112233", "ClientSecret")]
        [TestCase("ClientCertificateThumbprint=0011", "ClientCertificateThumbprint")]
        [TestCase("ClientSecret=s;SiteId=", "SiteId")]
        [TestCase("ClientSecret=s;SiteId=contoso.sharepoint.com/sites/x", "SiteId")]
        [TestCase("ClientSecret=s;MaxRows=0", "MaxRows")]
        [TestCase("ClientSecret=s;MaxRows=abc", "MaxRows")]
        [TestCase("ClientSecret=s;TimeoutSeconds=-1", "TimeoutSeconds")]
        [TestCase("ClientSecret=s;TimeZone=Nowhere/City", "TimeZone")]
        [TestCase("ClientSecret=s;Lists=Assets", "Lists")]
        [TestCase("ClientSecret=s;Lists=Assets:not-a-guid", "Lists")]
        [TestCase("ClientSecret=s;Lists=A B:" + List1, "Lists")]
        [TestCase("ClientSecret=s;Lists=A:" + List1 + ",A:" + List2, "more than once")]
        [TestCase("ClientSecret=s;Lists=A:" + List1 + ",B:" + List1, "more than once")]
        public void 誤った書き方は例外(string rest, string expected)
        {
            var e = Assert.Throws<M365Exception>(() => Read(Base + rest))!;
            Assert.That(e.Message, Does.Contain(expected));
            Assert.That(e.Message, Does.Contain("'SP'"));
        }

        [Test]
        public void 拇印は区切りと小文字を許す()
            => Assert.DoesNotThrow(() => Read(Base + "ClientCertificateThumbprint=00:11:22:33:44:55:66:77:88:99:aa:bb:cc:dd:ee:ff:00:11:22:33"));

        [Test]
        public void Listsの誤りの文言にほかの項目の値を出さない()
        {
            //区切りの誤りでシークレットが Lists に紛れ込んだ形
            var e = Assert.Throws<M365Exception>(() => Read(Base + "ClientSecret=s;Lists=\"A:" + List1 + ",pa$$w0rd!secret\""))!;
            Assert.That(e.Message, Does.Not.Contain("pa$$w0rd"));
        }

        [Test]
        public void ハーネスの設定は正しい()
            => Assert.DoesNotThrow(() => FakeHarness.CreateSettings().Validate());
    }
}
