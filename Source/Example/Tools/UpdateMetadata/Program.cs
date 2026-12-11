using System.Text.Json;
using Codeer.LowCode.Blazor.Connectors.M365.Server;
using Codeer.LowCode.Blazor.SystemSettings;

// デザインのプロジェクトのメタ情報 (ServerFiles の sharepoint.<データソース名>.metadata.json) を、SharePoint から取り直して書く。
// デザイナのメニュー「Tools > SharePoint のメタ情報を更新」と同じことを、画面なしで行う (Data/setup-demo.ps1 が呼ぶ)。
// 使い方: UpdateMetadata <デザインのフォルダ>
// 接続文字列は、そのフォルダの designer.settings.Development.json の ConnectionStrings:SharePoint を使う。
if (args.Length != 1)
{
    Console.Error.WriteLine("使い方: UpdateMetadata <デザインのフォルダ>");
    return 2;
}

var designDirectory = Path.GetFullPath(args[0]);
var settingsPath = Path.Combine(designDirectory, "designer.settings.Development.json");
if (!File.Exists(settingsPath))
{
    Console.Error.WriteLine($"デザイナの設定がありません: {settingsPath}");
    return 1;
}

using var settings = JsonDocument.Parse(File.ReadAllText(settingsPath));
if (!settings.RootElement.TryGetProperty("ConnectionStrings", out var connectionStrings)
    || !connectionStrings.TryGetProperty("SharePoint", out var connectionString)
    || string.IsNullOrWhiteSpace(connectionString.GetString()))
{
    Console.Error.WriteLine("デザイナの設定に ConnectionStrings:SharePoint がありません。");
    return 1;
}

var dataSource = new DataSource
{
    Name = "SharePoint",
    DataSourceType = DataSourceType.Connector,
    ConnectionString = connectionString.GetString()!,
};
var connection = SharePointConnection.FromDataSources([dataSource]).Single();
await SharePointMetadataFile.UpdateAsync(connection, designDirectory);
Console.WriteLine("メタ情報を更新しました。");
return 0;
