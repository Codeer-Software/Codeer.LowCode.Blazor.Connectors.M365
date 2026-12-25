# Codeer.LowCode.Blazor.Connectors.M365

[Elaphos](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Manual) (NuGet: `Codeer.LowCode.Blazor`) を Microsoft 365 につなぐコネクターです。

- **SharePoint Online のリスト**をデータソースの 1 つとして登録すると、DB のテーブルと同じ手順でリストからモジュールを作れます。
  一覧・検索・詳細・保存といったいつもの操作が、そのまま SharePoint のリストの読み書きになります
- **Microsoft Teams** の利用者の「アクティビティ」に、アプリから通知を送れます

どちらも Microsoft Graph を、Microsoft Entra ID のアプリの登録 (アプリとしての許可) で呼びます。片方だけでも使えます。
SharePoint・Teams の側へのプラグインの配備は要りません (Teams の通知には、通知を受け取るための Teams アプリの配布が要ります)。

Google Workspace 版 (Google スプレッドシート・Google Chat の通知) との違いと使い分けは、[Docs/ComparisonWithGoogleWorkspace.md](Docs/ComparisonWithGoogleWorkspace.md) にあります。

> 0.1.0 の主な動き (リストの読み書き・Teams への通知) は、実物の Microsoft 365 のテナント (検証用のテナント 1 つ) で確かめています。まだ確かめていないことは [Docs/TODO.md](Docs/TODO.md) にあります。

## Microsoft 365 の管理者がすること

使い始める前に、Microsoft 365 の管理者 (情報システム部など) が手でする作業があります。コネクターが代わりにする作業はありません。
アプリを組み込む人 (開発者) は、ここで控えた値 (ID・シークレットか証明書) を受け取って、設定に書きます。
管理センターの画面の図は、下の表からリンクしている手順の中にあります。

この文書には「アプリ」が 3 種類出てきます。

| 言葉 | 指すもの |
|---|---|
| アプリの登録 | Microsoft Entra ID に作る、プログラムがサインインするための登録です (Microsoft Entra 管理センターのメニューの名前で、そこで作ったもの 1 つ 1 つも同じ名前で呼びます。英語では App registration)。人のアカウントの代わりに、クライアント ID と、シークレットか証明書でサインインします。許可と同意は、この登録に付けます |
| Teams アプリ | 通知を受け取るために、利用者の Teams に入れるものです (マニフェストとアイコンの zip)。Teams の通知を使うときだけ要ります |
| アプリ | Elaphos で作った Web アプリです。このコネクターを組み込む先です |

**SharePoint のリストを使うとき** (手順は [Docs/SharePoint.md](Docs/SharePoint.md) の「1. Microsoft 365 の側の準備」)

| 作業 | どこでするか |
|---|---|
| アプリの登録を作り、クライアント シークレットか証明書を入れる | Microsoft Entra 管理センター |
| Microsoft Graph のアプリケーションの許可 `Sites.Selected` を足し、管理者の同意をする | 同じ |
| 使うサイトへの読み書きを、そのアプリに付与する | **管理センターに画面がありません。** Microsoft Graph に要求を 1 つ送ります (PowerShell の例が手順にあります) |
| サイトの ID・リストの ID・サイトのタイムゾーンを控える | Microsoft Graph・SharePoint のリストの設定とサイトの設定 |
| 行の多いリストでは、絞り込みに使う列にインデックスを付ける | SharePoint のリストの設定 |

**Teams の通知を使うとき** (手順は [Docs/Teams.md](Docs/Teams.md) の 1・2)

| 作業 | どこでするか |
|---|---|
| アプリの登録を作り、クライアント シークレットか証明書を入れる (SharePoint と同じ登録でも構いません) | Microsoft Entra 管理センター |
| 通知を受け取るための Teams アプリ (マニフェストとアイコンの zip) を、組織のアプリとして上げる | Teams 管理センター |
| 上げたアプリの「アプリ ID」を控える | Teams 管理センター |
| 通知を受け取る人に、その Teams アプリを入れてもらう | 利用者それぞれの Teams |

使い始めた後も続く作業:

- **シークレット・証明書の入れ替え**: どちらにも期限があります。切れると、リストの読み書きも通知も止まります。切れる前に新しいものを入れて、アプリの設定を書き換えます
- **リストを足す・列を変える**: 使うリストを足すときは、そのサイトへの付与があるかを確かめます (別のサイトなら、付与からやり直しです)。開発者の側では、接続の設定とメタ情報の更新が要ります
- **通知を受け取る人が増える**: その人に Teams アプリを入れてもらいます (入れていない人には届きません)

知っておくこと:

- SharePoint を読み書きするのは、アプリの登録です。SharePoint の画面では、更新者がアプリの名前になります。サイトやリストの利用者ごとの権限は、アプリの利用者には効きません (アプリの中の権限設定で決めます)
- `Sites.Selected` は、付与したサイトだけを読み書きできる許可です。テナントの全部のサイトを読み書きできる許可 (`Sites.ReadWrite.All`) を業務のアプリに付けなくて済みます

管理者が使う画面の URL:

- [Microsoft Entra 管理センター](https://entra.microsoft.com/): アプリの登録・シークレットと証明書・API のアクセス許可
- [Teams 管理センター](https://admin.teams.microsoft.com/): Teams アプリを上げる・アプリ ID を控える
- SharePoint のサイト (`https://<テナント>.sharepoint.com/sites/<サイト>`): リストの設定・サイトの地域の設定
- [Teams (Web 版)](https://teams.microsoft.com/): 利用者が Teams アプリを入れる
- [Microsoft 365 管理センター](https://admin.microsoft.com/): 上の手順では使いません。利用者・ライセンス・管理者の役割を確かめるときの入口です

## 使い方 (アプリへの組み込み)

| パッケージ | 入れる所 |
|---|---|
| `Codeer.LowCode.Blazor.Connectors.M365.Server` | Web アプリのサーバー (ホスト) |
| `Codeer.LowCode.Blazor.Connectors.M365.Designer` | デザイナのアプリ |
| `Codeer.LowCode.Blazor.Connectors.M365.Extras` | Web アプリのサーバー (Codeer.LowCode.Blazor.Extras のメンションの通知を Teams に出すときだけ) |

3 つとも nuget.org にあります。前提: 本体 `Codeer.LowCode.Blazor` 1.4.1 以上。パッケージは .NET 8 向けです (`.Extras` は `Codeer.LowCode.Blazor.Extras.Server` 0.42.0 以上)。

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

リストの定義は、デザイナのメニュー **Tools > SharePoint のメタ情報を更新** でデザインのプロジェクトに保存し、デザインと一緒に配ります。

主な制限:

- 1 回の読み出しで SharePoint から受け取れるのは、既定で 5,000 行までです (`MaxRows`。超えるとエラー)。SharePoint に任せて絞れるのは、行の ID と、インデックス付きの列 1 つの条件だけです。ほかの条件・並び・集計は、行を読んでからコネクターが処理します
- 保存はトランザクションに入りません (1 行ずつ確定します)
- SharePoint で「必須」にした列も、コネクターからの保存では空のまま保存できます (必須はモジュールのフィールドで指定します)
- 添付ファイル・ドキュメント ライブラリ・SQL の実行は使えません

Microsoft 365 の側の準備・設定の項目・モジュールの作り方・動きと制限の全部は [Docs/SharePoint.md](Docs/SharePoint.md) にあります。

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

- 利用者 1 人の「アクティビティ」に出る通知です。チャット・チャネルへの投稿ではありません
- 宛先の人が Teams アプリを入れていないと、届きません (結果は `Failed`)
- `SendAsync` は例外を投げずに、結果 (`Sent` / `Failed` / `Unknown`) を返します

アプリの登録と Teams アプリの用意・設定の項目・通知から画面を開く流れは [Docs/Teams.md](Docs/Teams.md) にあります。

Codeer.LowCode.Blazor.Extras の RichTextField のメンションを Teams の通知にする部品 (`Codeer.LowCode.Blazor.Connectors.M365.Extras`) も、同じ文書の 5 にあります。

## サンプルアプリと開発

- `Source/Example`: コネクターを組み込んだ Web アプリ・デザイナ・サンプルのデザイン (取引先と案件)。SharePoint に見本のリストを作るスクリプトも入っています。動かし方は [Docs/Example.md](Docs/Example.md) (実物の Microsoft 365 のテナントが要ります)
- このリポジトリのコードを直す・機能を足す人は、[Docs/Handover.md](Docs/Handover.md) から読んでください

## ライセンス

MIT License
