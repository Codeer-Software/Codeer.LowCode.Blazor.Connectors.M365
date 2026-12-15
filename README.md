# Codeer.LowCode.Blazor.Connectors.M365

[Elaphos](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Manual) (NuGet: `Codeer.LowCode.Blazor`) を Microsoft 365 につなぐコネクターです。

- **SharePoint Online のリスト**をデータソースの 1 つとして登録すると、DB のテーブルと同じ手順でリストからモジュールを作れます。
  一覧・検索・詳細・保存といったいつもの操作が、そのまま SharePoint のリストの読み書きになります
- **Microsoft Teams** の利用者の「アクティビティ」に、アプリから通知を送れます

どちらも Microsoft Graph を、Microsoft Entra ID のアプリの登録 (アプリとしての許可) で呼びます。片方だけでも使えます。
SharePoint・Teams の側へのプラグインの配備は要りません (Teams の通知には、通知を受け取るための Teams アプリの配布が要ります)。

> 0.1.0 の主な動き (リストの読み書き・Teams への通知) は、実物の Microsoft 365 のテナント (検証用のテナント 1 つ) で確かめています。まだ確かめていないことは [Docs/TODO.md](Docs/TODO.md) にあります。

## 使い方

アプリ (サーバー) に `Codeer.LowCode.Blazor.Connectors.M365.Server`、デザイナに `Codeer.LowCode.Blazor.Connectors.M365.Designer` を追加します。

### SharePoint のリスト

データソースに SharePoint の接続を書き (`Lists` に使うリストを `表名:リストの ID` で並べる)、

```json
{
  "Name": "SharePoint",
  "DataSourceType": "Connector",
  "ConnectionString": "Provider=SharePoint;TenantId=...;ClientId=...;ClientSecret=...;SiteId=...;Lists=Assets:<リストの ID>,Inspections:<リストの ID>;TimeZone=Asia/Tokyo"
}
```

アプリとデザイナの `DbAccessor` (Codeer.LowCode.Blazor.DbAccess の型) の `Connectors` に、SharePoint のコネクターを渡します。

```csharp
//アプリ (サーバー)。リストの定義は、配られたデザインに入っているメタ情報のファイルから読む
var metadataFile = SharePointMetadataFile.FromDeployedDesign(designFileDirectory);
var dbAccess = new DbAccessor(dataSources)
{
    Connectors = SharePointConnection.FromDataSources(dataSources).Select(e => new SharePointConnector(e, metadataFile)).ToArray(),
};

//デザイナ (リストの定義は、Tools > SharePoint のメタ情報を更新 でプロジェクトに保存したファイルから読む)
var dbAccess = new DbAccessor(dataSources) { Connectors = SharePointDesignerInitializer.CreateConnectors(dataSources) };
```

設定の項目・モジュールの作り方・動きと制限は [Docs/SharePoint.md](Docs/SharePoint.md) にあります。

### Teams の通知

```csharp
var notifier = new TeamsNotifier(new TeamsNotificationSettings { TenantId = "...", ClientId = "...", ClientSecret = "...", TeamsAppId = "..." });

var result = await notifier.SendAsync(new TeamsActivityNotification
{
    RecipientUserId = "<宛先の利用者の Microsoft Entra ID のオブジェクト ID か UPN>",
    ActivityType = "mentioned",
    TopicText = "点検記録 #12",
    TemplateParameters = { ["senderName"] = "山田" },
    TabEntityId = "app",
    SubEntityId = "/Inspection/12",
});
```

Teams アプリの用意・設定の項目・通知から画面を開く流れは [Docs/Teams.md](Docs/Teams.md) にあります。

Codeer.LowCode.Blazor.Extras の RichTextField のメンションを Teams の通知にする部品 (`Codeer.LowCode.Blazor.Connectors.M365.Extras`。公開前) も、同じ文書の 5 にあります。

## ライセンス

MIT License
