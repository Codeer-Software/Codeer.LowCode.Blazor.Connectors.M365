# サンプルアプリ (Source/Example) を手元で動かす

`Source/Example` は、コネクターを組み込んだ Web アプリ (Starter の Cookie 認証のテンプレート) とデザイナ、サンプルのデザインです。
SharePoint のサイトに作った見本のリスト (取引先・案件) につないで、一覧・検索・詳細・保存・集計を試せます。

**2026-12-11 時点: この手順のとおりに、見本のリストの作成 (スクリプト)・メタ情報の更新 (画面なし)・DB の作成・デプロイ (デザイナの CLI)・起動まで行い、ブラウザの画面で一覧・検索・詳細・保存・新規作成・削除・集計と、保存の失敗の文言 (ほかの人が先に更新・行が削除済み・SharePoint が断った) を確かめました。デザイナの画面で、メニューからのメタ情報の更新とデザインチェックも確かめました。**

| フォルダ | 内容 |
|---|---|
| `LowCodeApp.Server` / `LowCodeApp.Client` / `LowCodeApp.Client.Shared` | Web アプリ (.NET 10)。コネクターの組み込みは `LowCodeApp.Server/Infrastructure/DataService.cs` の 2 行。保存の失敗の文言は `Infrastructure/ExceptionHandlerUtils.cs` |
| `LowCodeApp.Designer` | コネクターを組み込んだデザイナ (WPF・.NET 8)。結線は `App.xaml.cs` と `DbAccessorFactory.cs` |
| `Design` | サンプルのデザイン (取引先・案件・取引先別の案件金額・案件の自由集計・ユーザー・ユーザーの管理) |
| `Data/main.sql` | ログインするユーザーの表と、最初のユーザー (admin / admin。管理者) |
| `Data/setup-sharepoint.ps1` | SharePoint のサイトに見本のリストとデータを作るスクリプト |
| `Data/start-example.ps1` | アプリを起動するスクリプト |
| `Tools/UpdateMetadata` | デザインのメタ情報のファイルを、画面なしで SharePoint から取り直す道具 |

.NET 10 の SDK・Visual Studio (WPF のビルド)・PowerShell 7 が要ります。CLB のライセンスを登録したマシンで動かします。
SharePoint の側の準備 (テナント・アプリの登録・サイト) は [TestEnvironment.md](TestEnvironment.md) のものをそのまま使えます。以下のパス・ポートは例です。

## 1. SharePoint に見本のリストを作る

| リスト | 内部名 | 種類 (画面) | 設定 |
|---|---|---|---|
| `ClbSampleCustomers` | Title | 1 行テキスト (既定の列) | 会社名 |
| | Industry | 選択肢 | ドロップダウン・製造 / 物流 / 食品 / 建設 / 情報通信 |
| | Phone | 1 行テキスト | |
| | Memo | 複数行テキスト | プレーン テキスト |
| `ClbSampleProjects` | Title | 1 行テキスト (既定の列) | 案件名 |
| | Customer | 参照 | `ClbSampleCustomers` の Title・**インデックス** |
| | Category | 選択肢 | ドロップダウン・新規 / 追加 / 保守 |
| | Status | 選択肢 | ドロップダウン・見込み / 提案中 / 受注 / 失注 |
| | Amount | 数値 | |
| | OrderDate | 日付と時刻 | 日付のみ |
| | Confirmed | はい / いいえ | 既定値は「いいえ」 (画面で作ると必ず既定値が付く。スクリプトで作ったときは、画面で付ける。下の注意) |
| | Memo | 複数行テキスト | プレーン テキスト |

作り方は 2 つあります。

- **スクリプトで作る**: サイトにリストを作れる許可を持つアプリの登録 (Microsoft Graph のアプリケーションの許可 `Sites.FullControl.All` など。検証環境なら付与用のアプリ) で実行します。データ (取引先 5 件・案件 12 件) も入ります

  ```powershell
  pwsh Source/Example/Data/setup-sharepoint.ps1 -TenantId <テナントの ID> -ClientId <クライアント ID> -SiteId <サイトの ID>
  ```

  - クライアント シークレットは画面で聞かれます (表示されません)。環境変数 `M365Setup__ClientSecret` に入れてあれば、それを使います
  - 同じ名前のリストが既にあれば作らずに使います。リストに行があれば、データは入れません。リストを消すことはしません
  - 「確認済」の列に既定値が無いという警告が出たら、SharePoint の画面で `ClbSampleProjects` の「確認済」の列見出し > 列の設定 > 編集 を開き、既定値を「いいえ」にして保存します。
    既定値が無いと、Example で「確認済」に触らずに作った行が「値なし」になります (コネクターは空の値を送らず、SharePoint の列の既定値に任せるため)。
    既定値が無い列でも、設定の画面には「はい」と表示されます
  - 終わりに、接続文字列の `Lists` に書く値 (`Lists=SampleCustomers:<ID>,SampleProjects:<ID>`) が出ます
  - **アプリの実行用の登録 (`Sites.Selected` とサイトへの `write` の付与) では、リストは作れません** (403 `accessDenied`。2026-12-11 に実物で確認)
- **画面で作る**: 上の表のとおりに作ります (列は英字の名前で作る)。リストの ID の調べ方は [SharePoint.md](SharePoint.md)

## 2. デザイナの設定を作る

`Source/Example/Design/designer.settings.Development.json` を作ります (リポジトリには入れません。`.gitignore` に入れてあります)。
接続文字列の `Lists` の表名は、`SampleCustomers`・`SampleProjects` にします (デザインの `DbTable` がこの名前です)。

```json
{
  "ConnectionStrings": {
    "Main": "Data Source=C:/Codeer.LowCode.Blazor.Local/Data/m365_example.db;",
    "SharePoint": "Provider=SharePoint;TenantId=<テナントの ID>;ClientId=<実行用のアプリのクライアント ID>;ClientSecret=<シークレット>;SiteId=<サイトの ID>;Lists=SampleCustomers:<リストの ID>,SampleProjects:<リストの ID>;TimeZone=Asia/Tokyo"
  },
  "CurrentDeployInfoName": "local",
  "DeployInfo": {
    "local": {
      "DeployMethod": "FileSystem",
      "AppName": "App",
      "Directory": "C:/Codeer.LowCode.Blazor.Local/Designs/M365"
    }
  }
}
```

- 接続は、実行用のアプリ (`Sites.Selected` とサイトへの `write` の付与) です。リストを作ったアプリは使いません
- 接続文字列にシークレットを書くので、このファイルはリポジトリの外に出さないでください

## 3. メタ情報を更新する

デザイナも Web アプリも、表の定義を `Design/ServerFiles/sharepoint.SharePoint.metadata.json` から読みます (SharePoint には取りに行きません)。
デザイナをビルドして (WPF なので Visual Studio の MSBuild)、`Source/Example/Design/app.clprj` を開き、メニュー Tools > SharePoint のメタ情報を更新 を実行します。

メタ情報のファイルにはリストの ID が入るので、リポジトリには入れていません (`.gitignore`)。取り直すまで、デザイナのデザインチェックは「メタ情報が無い」と案内します。

画面なしで行うなら:

```powershell
dotnet run --project Source/Example/Tools/UpdateMetadata -- Source/Example/Design
```

## 4. ログインするユーザーの DB を作る

`C:\Codeer.LowCode.Blazor.Local\Data` のフォルダを作ってから、デザイナの `sql` コマンドで `Data/main.sql` を流します。

```
LowCodeApp.Designer.exe sql Source/Example/Design --datasource Main --file Source/Example/Data/main.sql --out sql-result.json
```

## 5. デザインを送る

デザイナで `Source/Example/Design/app.clprj` を開き、デプロイします (画面なしなら、デザイナの設定の `DeployInfo.local` に `"AllowCliDeploy": true` を足して `LowCodeApp.Designer.exe deploy Source/Example/Design --out deploy-result.json`)。`C:\Codeer.LowCode.Blazor.Local\Designs\M365\App.zip` ができます。
アプリの `appsettings.Development.json` の `DesignFileDirectory` がこのフォルダを指しています。

## 6. アプリを起動する

```powershell
pwsh Source/Example/Data/start-example.ps1
```

`http://localhost:5085` を開き、admin / admin でログインします。

- SharePoint の接続文字列は `appsettings` に書かず、環境変数 `ConnectionStrings__SharePoint` で渡します。スクリプトは、デザイナの設定があればその接続文字列を環境変数に入れます (無ければ、既にある環境変数を使います)
- データの読み書きは、接続文字列のアプリの登録の権限で行います。利用者ごとの読み書きの制限は CLB のモジュールの権限で決めます
- 編集中にほかの人 (SharePoint の画面を含む) が同じ行を更新していると、保存は「他のユーザーが更新しています。再読み込みしてからやり直してください」で止まり、相手の更新は上書きされません。行が消されていたときは「更新に失敗しました」です
- SharePoint が保存を断ったとき (1 行テキストに 255 文字を超える値・一意の値の列でほかの行と同じ値・列の検証に合わない値など) は、「SharePointが保存を受け付けませんでした。入力した値 (文字数・形式・ほかの行との値の重なり・列の検証) を確かめてください。」と出ます
  (Microsoft Graph は、列の検証のときだけどの列かを言い、ほかは言いません。画面で見たのは文字数の超過のときで、値の重なり・列の検証のときの画面は見ていません)。
  その後ろに、開発の環境では Microsoft Graph の文言 (`SharePoint: Invalid request (HTTP 400, …)`)、本番の環境では「サーバーでエラーが発生しました。(Id: …)」が続き、原文はログに出ます
- SharePoint への書き込みはトランザクションに入りません。保存が途中で失敗すると、書き込み済みの行は残ります (画面のエラーの文言に、残った行が出ます)
- DB とデザインの置き場所は `LowCodeApp.Server/appsettings.Development.json` (`ConnectionStrings:Main`・`DesignFileDirectory`) です

## Teams のタブの中に出す (任意)

Teams の通知のクリックで、Teams の個人用タブの中 (iframe) にこのアプリの目的の行の画面を出す形です。**2026-12-14 に、Web 版の Teams (アプリを動かしている PC のブラウザ) で、タブの中でのログイン・取引先と案件の画面・通知のクリックから案件の詳細の画面が出る所まで確かめました。**
デスクトップ版・モバイル版の Teams と、公開のホストに置いた形は確かめていません。
通知からブラウザで開く形 (確認済み) は [TestEnvironment.md](TestEnvironment.md) の 3.9 にあります。

```powershell
pwsh Source/Example/Data/start-example.ps1 -TeamsTab
```

- `https://localhost:7137` で動き、設定 `TeamsTab:Enabled` が有効になります (環境変数 `TeamsTab__Enabled`)。開発用の証明書が信頼されていること (`dotnet dev-certs https --trust`) が要ります
- 有効のときの違い (`LowCodeApp.Server/Infrastructure/TeamsTab.cs`): 認証と antiforgery の Cookie が `SameSite=None; Secure` になり (タブの中ではアプリが Teams とは別のサイトの iframe になるため)、
  antiforgery が付ける `X-Frame-Options: SAMEORIGIN` を止め、`Content-Security-Policy: frame-ancestors` で iframe の親を Teams のホストに絞ります。無効 (既定) のときは、テンプレートと同じ動きです
- タブの入口は `/teams-tab.html` です。通知の `SubEntityId` がアプリの中のパス (`/Main/Project/2` の形) ならその画面へ、無ければ最初の画面へ進みます。
  ログインしていなければログインの画面になり、ログインの後に目的の画面へ戻ります
- Teams アプリのマニフェストの `staticTabs` に、`contentUrl` が `https://localhost:7137/teams-tab.html` のタブを足し、`validDomains` に `localhost:7137` を足します。通知の `TabEntityId` は、そのタブの `entityId` にします
- 開けるのは、アプリを動かしている PC の Teams だけです (ほかの PC・モバイルには、公開の HTTPS のホストが要ります)
- サード パーティの Cookie を止める設定のブラウザでは、タブの中でログインを保てません (公開資料の読みで、実物では試していません)
- タブを最初に出すとき、ブラウザーが「このデバイス上の他のアプリとサービスにアクセスする」の確認を出します (公開のサイト = Teams のページが `localhost` を読み込むため)。許可すると出ます
- 通知を送る Teams アプリと、タブを持つ Teams アプリは別でも構いません。通知の `TeamsAppId` をタブを持つアプリの ID にすれば、クリックでそのアプリのタブが開きます (検証では、通知用のアプリに触らないように、タブだけの別のアプリを足しました)

確かめたときの手順 (2026-12-14。検証用のテナント):

1. `start-example.ps1 -TeamsTab` で起動し、同じ PC のブラウザで `https://localhost:7137/` を開いて、証明書の警告が出ないことを見る
2. タブだけの Teams アプリの zip (マニフェストの `staticTabs` に上のタブ・`validDomains` に `localhost:7137`・新しい `id`。通知の許可は書かない) を作る
3. 管理者: Teams 管理センター > Teams のアプリ > アプリを管理 > 操作 > 新しいアプリのアップロード で zip を上げる (`localhost` のタブでも受け付けられました)。開いた画面の「アプリ ID」を控える
4. 利用者: Teams (Web 版) をサインアウトして入り直し、ストア >「組織向けに開発」からアプリを追加して開く。タブの中のログインの画面でログインする
5. 通知の `TeamsAppId` を 3 のアプリ ID・`TabEntityId` をタブの `entityId`・`SubEntityId` を `/Main/Project/<行の ID>` にして送り、クリックでタブの中にその行の画面が出るかを見る

- 利用者が自分で zip を上げる道 (カスタム アップロード) は、テナントの設定で許されていないと「アプリを組織に送信する」しか出ません。送信した分を管理センターで「公開」にしても一覧に出てこなかったので、3 の道で上げ直しました
- 管理者が上げた直後は、利用者の「組織向けに開発」に出ません。サインアウトして入り直すと出ました

## テンプレートとの違い

Web アプリとデザイナは、Starter (https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Starter) の Cookie 認証のホストを書き出したものです。違いは次だけです。

| ファイル | 違い |
|---|---|
| `LowCodeApp.Server/Infrastructure/DataService.cs` | `DbAccessor` の `Connectors` に `SharePointConnector` を渡す (表の定義は、配られたデザインのメタ情報のファイル) |
| `LowCodeApp.Server/Infrastructure/ExceptionHandlerUtils.cs` | 保存の失敗で SharePoint に残った行・書き込みの結果が分からないとき (`M365ErrorKind.WriteResultUnknown`)・SharePoint が保存を断ったとき (400) の文言 |
| `LowCodeApp.Server/Infrastructure/TeamsTab.cs`・`CookieAuthentication.cs`・`Program.cs`・`LowCodeApp.Client/wwwroot/teams-tab.html` | Teams のタブの中に出すための設定と入口のページ (設定 `TeamsTab:Enabled` が有効のときだけ効く。上の「Teams のタブの中に出す」) |
| `LowCodeApp.Server/LowCodeApp.Server.csproj` | `.Server` の参照 (利用者のアプリでは `PackageReference`) |
| `LowCodeApp.Server/appsettings*.json` | データソース (Main = SQLite・SharePoint = Connector) |
| `LowCodeApp.Designer/App.xaml.cs`・`DbAccessorFactory.cs`・csproj | `SharePointDesignerInitializer` の 3 つの呼び出しと `.Designer` の参照 |
