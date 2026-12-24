# サンプルアプリ (Source/Example) を手元で動かす

`Source/Example` は、コネクターを組み込んだ Web アプリ (Starter の Cookie 認証のテンプレート) とデザイナ、サンプルのデザインです。
SharePoint のサイトに作った見本のリスト (取引先・案件) につないで、一覧・検索・詳細・保存・集計を試せます。

**2026-12-11 時点: この手順のとおりに、見本のリストの作成 (スクリプト)・メタ情報の更新 (画面なし)・DB の作成・デプロイ (デザイナの CLI)・起動まで行い、ブラウザの画面で一覧・検索・詳細・保存・新規作成・削除・集計と、保存の失敗の文言 (ほかの人が先に更新・行が削除済み・SharePoint が断った) を確かめました。デザイナの画面で、メニューからのメタ情報の更新とデザインチェックも確かめました。**
**2026-12-15 に足したメンションの通知 (下の「メンションの通知を Teams に送る」) も、同じ日に実物で、画面でメンションして保存 → Teams に通知が届く → クリックで案件の画面、まで確かめました。**

| フォルダ | 内容 |
|---|---|
| `LowCodeApp.Server` / `LowCodeApp.Client` / `LowCodeApp.Client.Shared` | Web アプリ (.NET 10)。コネクターの組み込みは `LowCodeApp.Server/Infrastructure/DataService.cs` の 2 行。保存の失敗の文言は `Infrastructure/ExceptionHandlerUtils.cs` |
| `LowCodeApp.Designer` | コネクターを組み込んだデザイナ (WPF・.NET 8)。結線は `App.xaml.cs` と `DbAccessorFactory.cs` |
| `Design` | サンプルのデザイン (取引先・案件・取引先別の案件金額・案件の自由集計・ユーザー・ユーザーの管理・メンションの候補用のユーザー) |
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
| | Discussion | 複数行テキスト | プレーン テキスト (書式つきにしない)。アプリの「連絡」の欄 (リッチテキスト) が HTML の文字を入れる。メンションの通知を試す欄 (下の「メンションの通知を Teams に送る」) |

作り方は 2 つあります。

- **スクリプトで作る**: サイトにリストを作れる許可を持つアプリの登録 (Microsoft Graph のアプリケーションの許可 `Sites.FullControl.All` など。検証環境なら付与用のアプリ) で実行します。データ (取引先 5 件・案件 12 件) も入ります

  ```powershell
  pwsh Source/Example/Data/setup-sharepoint.ps1 -TenantId <テナントの ID> -ClientId <クライアント ID> -SiteId <サイトの ID>
  ```

  - クライアント シークレットは画面で聞かれます (表示されません)。環境変数 `M365Setup__ClientSecret` に入れてあれば、それを使います
  - 同じ名前のリストが既にあれば作らずに使います。リストに行があれば、データは入れません。リストを消すことはしません
  - 前の版のスクリプトで作ったリスト (連絡の列 `Discussion` が無い) は、もう一度実行すると、その列だけが足されます (行はそのまま)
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

デザインチェックも画面なしで流せます (`LowCodeApp.Designer.exe designcheck Source/Example/Design --out check-result.json`。指摘が無ければ終了コードは 0)。

## 6. アプリを起動する

```powershell
pwsh Source/Example/Data/start-example.ps1
```

`http://localhost:5085` を開き、admin / admin でログインします。

- SharePoint の接続文字列は `appsettings` に書かず、環境変数 `ConnectionStrings__SharePoint` で渡します。スクリプトは、デザイナの設定があればその接続文字列を環境変数に入れます (無ければ、既にある環境変数を使います)
- データの読み書きは、接続文字列のアプリの登録の権限で行います。利用者ごとの読み書きの制限は CLB のモジュールの権限で決めます
- 編集中にほかの人 (SharePoint の画面を含む) が同じ行を更新していると、保存は「他のユーザーが更新しています。再読み込みしてからやり直してください」で止まり、相手の更新は上書きされません。行が消されていたときは「更新に失敗しました」です
- SharePoint が保存を断ったとき (1 行テキストに 255 文字を超える値・一意の値の列でほかの行と同じ値・列の検証に合わない値など) は、「SharePointが保存を受け付けませんでした。入力した値 (文字数・形式・ほかの行との値の重複・列の検証) を確かめてください。」と出ます
  (Microsoft Graph は、列の検証のときだけどの列かを言い、ほかは言いません。画面で見たのは文字数の超過のときで、値の重複・列の検証のときの画面は見ていません)。
  その後ろに、開発の環境では Microsoft Graph の文言 (`SharePoint: Invalid request (HTTP 400, …)`)、本番の環境では「サーバーでエラーが発生しました。(Id: …)」が続き、原文はログに出ます
- 本番の環境で画面に「サーバーでエラーが発生しました。(Id: …)」と出たときは、その Id でサーバーのログの行を引けます。読み出しなどの失敗は「Request failed. TraceIdentifier=… 例外の型: 例外の文言」、保存の失敗は「Submit failed. TraceIdentifier=…」の行に、画面の Id と同じ値が出ます。
  例外の全文 (スタックトレース) は ASP.NET Core が出す別の行にあります (その行には、ログにスコープを出す設定にしない限り Id が付きません)
- SharePoint への書き込みはトランザクションに入りません。保存が途中で失敗すると、書き込み済みの行は残ります (画面のエラーの文言に、残った行が出ます)
- DB とデザインの置き場所は `LowCodeApp.Server/appsettings.Development.json` (`ConnectionStrings:Main`・`DesignFileDirectory`) です

## Teams のタブの中に出す (任意)

Teams の通知のクリックで、Teams の個人用タブの中 (iframe) にこのアプリの目的の行の画面を出す形です。**2026-12-14 に、Web 版の Teams (アプリを動かしている PC のブラウザ) で、タブの中でのログイン・取引先と案件の画面・通知のクリックから案件の詳細の画面が出る所まで確かめました。**
**2026-12-23 に、メンションの通知 (下の「メンションの通知を Teams に送る」) のクリックから、デスクトップ版と Web 版の両方で確かめました。アクティビティの一覧を左に残したまま、右に案件の詳細の画面が出ます。**
モバイル版の Teams と、公開のホストに置いた形は確かめていません。
通知からブラウザで開く形 (確認済み) は [TestEnvironment.md](TestEnvironment.md) の 3.9 にあります。

<img src="Images/Users/teams-tab-example-detail.png" alt="Teams の通知をクリックして、タブの中に案件の詳細の画面が出た所" width="800">

デスクトップ版の Teams で、メンションの通知をクリックした所です。左にアクティビティの一覧が残り、右のタブの中に、その案件の詳細の画面が出ています。
いちばん下の「連絡」の欄に、メンション (`@` の付いた名前) が入っています (名前は、Microsoft が開発者向けのテナントに入れている見本の利用者のものです)。

<img src="Images/Users/teams-tab-example-list.png" alt="Teams のタブの中に出した、サンプルアプリの案件の一覧" width="640">

こちらは通知からではなく、Teams の左のバーのアプリのアイコンから、Teams アプリを直接開いた所です (案件の一覧を出しています)。
通知から開いたときと違って、アクティビティの一覧は出ません。違いは [Teams.md](Teams.md) の「通知から開くときと、Teams アプリを直接開くとき」にあります。

```powershell
pwsh Source/Example/Data/start-example.ps1 -TeamsTab
```

- `https://localhost:7137` で動き、設定 `TeamsTab:Enabled` が有効になります (環境変数 `TeamsTab__Enabled`)。開発用の証明書が信頼されていること (`dotnet dev-certs https --trust`) が要ります
- 有効のときの違い (`LowCodeApp.Server/Infrastructure/TeamsTab.cs`): 認証と antiforgery の Cookie が `SameSite=None; Secure` になり (タブの中ではアプリが Teams とは別のサイトの iframe になるため)、
  antiforgery が付ける `X-Frame-Options: SAMEORIGIN` を止め、`Content-Security-Policy: frame-ancestors` で iframe の親を Teams のホストに絞ります。無効 (既定) のときは、テンプレートと同じ動きです
- タブの入口は `/teams-tab.html` です。通知の `SubEntityId` がアプリの中のパス (`/Main/Project/2` の形) ならその画面へ、無ければ最初の画面へ進みます。
  ログインしていなければログインの画面になり、ログインの後に目的の画面へ戻ります

  <img src="Images/Users/teams-activity-and-tab-login.png" alt="Teams の通知をクリックして、タブの中にログインの画面が出た所" width="640">

  Web 版の Teams で通知をクリックした所です。左にアクティビティの一覧が残り、右のタブの中に、ログインの画面が出ています

- Teams アプリのマニフェストの `staticTabs` に、`contentUrl` が `https://localhost:7137/teams-tab.html` のタブを足し、`validDomains` に `localhost:7137` を足します。通知の `TabEntityId` は、そのタブの `entityId` にします
- 開けるのは、アプリを動かしている PC の Teams だけです (ほかの PC・モバイルには、公開の HTTPS のホストが要ります)
- サード パーティの Cookie を止める設定のブラウザでは、タブの中でログインを保てません (公開資料の読みで、実物では試していません)
- タブを最初に出すとき、ブラウザーが「このデバイス上の他のアプリとサービスにアクセスする」の確認を出します (公開のサイト = Teams のページが `localhost` を読み込むため)。許可すると出ます

  <img src="Images/Users/teams-tab-local-network-prompt.png" alt="ブラウザーが出す、このデバイス上の他のアプリとサービスへのアクセスの確認" width="480">

- 通知を送る Teams アプリと、タブを持つ Teams アプリは別でも構いません。通知の `TeamsAppId` をタブを持つアプリの ID にすれば、クリックでそのアプリのタブが開きます (検証では、通知用のアプリに触らないように、タブだけの別のアプリを足しました)

確かめたときの手順 (2026-12-14。検証用のテナント):

1. `start-example.ps1 -TeamsTab` で起動し、同じ PC のブラウザで `https://localhost:7137/` を開いて、証明書の警告が出ないことを見る
2. タブだけの Teams アプリの zip (マニフェストの `staticTabs` に上のタブ・`validDomains` に `localhost:7137`・新しい `id`。通知の許可は書かない) を作る
3. 管理者: Teams 管理センター > Teams のアプリ > アプリを管理 > 操作 > 新しいアプリのアップロード で zip を上げる (`localhost` のタブでも受け付けられました)。開いた画面の「アプリ ID」を控える
4. 利用者: Teams (Web 版) をサインアウトして入り直し、ストア >「組織向けに開発」からアプリを追加して開く。タブの中のログインの画面でログインする
5. 通知の `TeamsAppId` を 3 のアプリ ID・`TabEntityId` をタブの `entityId`・`SubEntityId` を `/Main/Project/<行の ID>` にして送り、クリックでタブの中にその行の画面が出るかを見る

- 利用者が自分で zip を上げる道 (カスタム アップロード) は、テナントの設定で許されていないと「アプリを組織に送信する」しか出ません。送信した分を管理センターで「公開」にしても一覧に出てこなかったので、3 の道で上げ直しました
- 管理者が上げた直後は、利用者の「組織向けに開発」に出ません。サインアウトして入り直すと出ました

## メンションの通知を Teams に送る (任意)

案件の詳細の「連絡」の欄 (Extras の RichTextField) で `@` を打って人を選び、保存すると、その人の Teams の「アクティビティ」に通知が出ます。通知のクリックで、その案件の画面へ進みます。

<img src="Images/Users/teams-activity-mention.png" alt="メンションされた人の Teams に出た通知" width="420">

メンションされた人の Teams (デスクトップ版) です。いちばん上が、案件の「連絡」でメンションしたときの通知です (題の「案件 #6」は、モジュール名と行の ID)。
「連絡」の欄にメンションを入れた画面と、通知をクリックした後の画面の図は、上の「Teams のタブの中に出す」にあります。

**2026-12-15 時点: 組み込みは済みで、実物で下の手順の 0〜7 を全部確かめました (HTML の文字が列にそのまま保存されること・連絡の列の追加・メタ情報の更新・デプロイ・起動・画面でメンションして保存 → Teams に届く → クリックで案件の画面。Teams は Web 版)。
箇条書き・太字などを入れた「連絡」も、保存して開き直した表示に問題はありませんでした。**
Extras は、届け方の口の入った版 (Extras 0.40.0 / Extras.Server 0.42.0 / Extras.Designer 0.40.0) を参照しています。

組み込んであるもの:

| 所 | 内容 |
|---|---|
| `LowCodeApp.Server/Extras/ExtrasApiTable.cs` | Extras の `MentionApi` (4 つ目の引数に、届け方の対応表を渡す) |
| `LowCodeApp.Server/Extras/MentionNotifierTable.cs` | 届け方の対応表。名前 `Teams` → `TeamsMentionNotifier` (アプリの中で 1 つを作って使い回す。設定 `M365Teams:ClientId` が空なら届け方なし) |
| `LowCodeApp.Server/Infrastructure/SystemConfig.cs`・`appsettings.json` | 設定 `M365Teams` (通知を送るアプリの登録と Teams アプリ = `TeamsNotificationSettings`) と `TeamsMention` (通知の作り方 = `TeamsMentionNotifierSettings`。題は `案件 #{RecordId}`・開く画面は `/Main/{ModuleName}/{RecordId}`) |
| `Design/Modules/Member.mod.json` | メンションの候補用のユーザーモジュール (ユーザーの表 `app_users` を見る・書き込めない・項目は Id・表示名・メールだけ)。ユーザーのモジュール `AppUser` は自分の行しか読めない設計なので、候補には使えない |
| `Design/Modules/Project.mod.json` | 「連絡」の欄 `Discussion` (RichTextField)・候補の一覧 `MentionCandidates` (レイアウトに置かない ListField。`Member` を表示名の順に読む)・届け方の設定 `MentionNotifiers` (名前 `Teams`・宛先の項目 `メール`) |

- **Teams の宛先は、ユーザーの「メール」の項目です** (見本を小さくするため。メールアドレスと UPN が同じ組織の形)。違う組織では、ユーザーの表に Teams の宛先 (UPN かオブジェクト ID) の列を足し、候補用のモジュールにその項目を置いて、`AddressField` に指定します
- 通知メールは設定していません (Teams だけに送ります)
- 自分自身をメンションしても、通知は出ません (Extras の動き)。試すには、メンションする人とされる人の 2 人が要ります
- メンションされる人が、通知を送る Teams アプリを入れていないと送れません (403)。送れなかった通知は、サーバーのログに出るだけです (届け方の名前・宛先のユーザー Id・結果・Microsoft Graph の文言)
- シークレットは `appsettings` に書かず、環境変数で渡します。Teams アプリの通知の種類・タブがマニフェストの例 (`mentioned`・`app`) と違うときは、環境変数 `TeamsMention__ActivityType`・`TeamsMention__TabEntityId` で変えます

実物で確かめる手順 (検証環境。SharePoint の側の操作と起動は、接続情報のある PowerShell で行います):

0. 先に、保存の所だけを確かめるテストを流す (下の「見るところ」の 1 つ目。失敗したら、この先に進んでも通知は出ません)

   ```powershell
   dotnet test Source/Codeer.LowCode.Blazor.Connectors.M365.Test --filter "FullyQualifiedName~HTML"
   ```

   検証用のリスト Customers の Memo (複数行・プレーン テキスト) に、メンションの印のある HTML を書いて、Microsoft Graph で直接読み直します。「スキップ」になったら、接続情報の環境変数が入っていません
1. 見本のリストに連絡の列を足す。付与用のアプリで `setup-sharepoint.ps1` をもう一度実行します (1 章と同じコマンド。リストと行はそのままで、「連絡の列を足しました」と出ます)。
   画面で足すなら、`ClbSampleProjects` に、複数行テキスト (プレーン テキスト) の列を `Discussion` の名前で作ります
2. メタ情報を更新し (3 章)、デザインを送る (5 章)。メタ情報を取り直すまで、デザインチェックは「カラム 'Discussion' が 'SharePoint.SampleProjects' に存在しません」と指摘します
3. 通知を送るアプリの設定を環境変数に入れる: `M365Teams__TenantId`・`M365Teams__ClientId`・`M365Teams__ClientSecret` (か `M365Teams__ClientCertificateThumbprint`)・`M365Teams__TeamsAppId`。
   検証環境では、`Set-M365TestEnvironment` ([TestEnvironment.md](TestEnvironment.md) の 4 章) が同じ名前で入れます
4. `start-example.ps1` で起動する (「メンションの通知 (Teams): 送る」と出ます)。Teams のタブの中に出す形で試すなら `-TeamsTab` を付け、環境変数 `M365Teams__TeamsAppId` をタブを持つ Teams アプリの ID に、`TeamsMention__TabEntityId` をそのタブの `entityId` (検証環境では `example`) にします (上の「Teams のタブの中に出す」)。
   デザイナの設定 (2 章) が無い PC では、`Set-M365TestEnvironment` の接続文字列がそのまま使われます。その `Lists` には見本のリストが無いので、先に `$M365Test.Lists` を見本のリストのもの (`SampleCustomers:<ID>,SampleProjects:<ID>`) にしてから実行します
5. admin でログインし、「ユーザー」で、メンションされる人のユーザーを作る。「メール」に、その人の Teams の UPN (検証環境なら利用者 A) を入れます
6. 「案件」の行を開き、「連絡」の欄で `@` を打って 5 の人を選び、保存する
7. その人の Teams の「アクティビティ」に通知が出ること (文面はマニフェストの `templateText`。例なら「<admin の表示名> さんがあなたをメンションしました」。題は「案件 #<行の ID>」)、クリックでその案件の画面へ進むことを見る

見るところ:

- 保存した案件を開き直して、メンションが名前の印のまま出るか。SharePoint の複数行 (プレーン テキスト) の列が、RichTextField の HTML の文字をそのまま保存する前提です
  (2026-12-15 に確認済み: 手順の 0 のテストで、HTML の文字が 1 文字も変わらずに保存されること。画面でも、メンション・箇条書き・太字などが保存の後にそのまま出ること。
  列を書式つきにすると変わって保存され、サーバーが本文からメンションを読み取れず、通知が出ません)
- 通知が出ないときは、サーバーのログの `Mention notification` の行を見ます

### 通し以外の場合 (2026-12-15 に確認済み)

上の通しは「アプリを入れている 1 人をメンションする」場合だけです。それ以外の場合 (届かない人・複数の人・「全員」・保存し直し・デスクトップ版の Teams) を、次の表の順に実物で確かめました。どれも今の検証環境でできます (届け方の口の入った Extras の公開を待つ必要はありません)。
確かめたのは 2026-12-15 で、1〜7 の全部です (担当者が画面で操作し、1〜6 はサーバーのログを読み合わせた)。見ていないのは、テナントと別のドメインのアドレスの人と、モバイル版の Teams (下) です。
「見込み」は、コードと、Microsoft Graph に直接送って確かめた結果からの、確かめる前の予想です (違っていたところは「結果」に書いてあります)。

確かめて分かったこと:

- 届かない人がいても、保存は成功し、ほかの人への通知も止まりません。届かなかったことは画面に出ず、サーバーのログの `Mention notification by 'Teams' to user '<ユーザーの Id>' failed: …` の行でだけ分かります。成功した送信はログに出ません
- Teams アプリを入れていない人と、テナントにいない人は、どちらも同じ 403 (`Missing role permissions on the request. …`) で、ログからは見分けられません
- メールが空の人には届け方が呼ばれず、ログにも出ません。メールがアドレスの形でない人は、Microsoft Graph に送らずに失敗し、ログに出ます
- 送った人は、「全員」でも宛先から外れます。保存し直しても、メンション済みの人には送り直しません

| | 場合 | 操作 | 見込み | 結果 |
|---|---|---|---|---|
| 1 | Teams アプリを入れていない人 | 「ユーザー」で、メールが利用者 B の UPN のユーザーを作り、メンションして保存 | 保存は成功し、通知は出ない。サーバーのログに `Mention notification by 'Teams' to user '<Id>' failed: Failed: …` (Microsoft Graph の 403 の文言。クライアント ID と宛先の UPN が入る) | 2026-12-15 に確認 (別々の案件で 2 回)。保存は成功し、利用者 B に通知は出ない。ログは保存 1 回につき 1 行で、`… failed: Failed: Microsoft Teams: Missing role permissions on the request. API requires one of 'TeamsActivity.Send, TeamsActivity.Send.User'. Roles on the request ''. Resource specific consent grants on the request ''. (HTTP 403, Forbidden, request-id …)`。**見込みと違い、この文言にクライアント ID と宛先の UPN は入らない** (出るのは Example のユーザーの Id と `request-id`。その 2 つが入るのは、通知用のアプリにテナント全体の `TeamsActivity.Send` を付けたときの別の文言) |
| 2 | メールが Teams の利用者でない人 | メールがテナントに無いアドレスのユーザーをメンション | 通知は出ず、ログに 1 と同じ形の行 (Microsoft Graph が何を返すかは未確認) | 2026-12-15 に確認 (テナントのドメインの中の、存在しない人のアドレス。別のドメインのアドレスは見ていない)。保存は成功し、ログに 1 行。**Microsoft Graph の応答は 1 と同じ 403 `Forbidden` で、文言も同じ** (`Missing role permissions on the request. …`)。404 にはならないので、ログからは「アプリを入れていない人」と「テナントにいない人」を見分けられない。送信が断られているので通知は出ていない (届く相手がいないので、画面では見ていない) |
| 3 | メールがアドレスの形でない人・空の人 | メールが `abc` のユーザーと、メールが空のユーザーをメンション | 形でない人: Microsoft Graph に送らずに失敗 (ログに出る)。空の人: 届け方が呼ばれない (ログにも出ない) | 2026-12-15 に確認 (1 回の保存で 2 人をメンション。形でない人のメールは `@` の無い文字)。保存は成功し、ログは形でない人の 1 行だけ: `… failed: Failed: Microsoft Teams: RecipientUserId must be the Microsoft Entra object id (GUID) or the user principal name of the user.` (HTTP のステータスも `request-id` も無い = Microsoft Graph に送っていない)。メールが空の人の行は出ない。見込みどおり |
| 4 | 一度に複数の人 | 利用者 A と、1〜3 の人を、1 回の保存でメンション | 利用者 A に 1 件だけ届く。ほかの人の失敗で、利用者 A への通知は止まらない | 2026-12-15 に確認 (利用者 A・利用者 B・存在しない人・形でない人・空の人の 5 人を 1 回の保存でメンション)。利用者 A に 1 件だけ届いた。ログは失敗の 3 行 (利用者 B と存在しない人が 1・2 と同じ 403、形でない人が 3 と同じ文言)。成功した利用者 A と、メールが空の人の行は出ない。見込みどおり |
| 5 | 「全員」 | `@` の候補の「全員」を選んで保存 | 候補の一覧の全員 (自分を除く) が宛先になる。利用者 A に 1 件届き、ほかの人は 1〜3 と同じ | 2026-12-15 に確認。admin (メールが空) で送ると、利用者 A に 1 件届いた。ログは 4 と同じ失敗の 3 行 (利用者 B・存在しない人が 403、形でない人が 3 の文言。行の順は 4 と違った)。メールが空の人の行は出ない。**送った人は「全員」でも外れる**: 利用者 A のメールを持つユーザーでログインして「全員」で送ると、利用者 A には届かず、ログはほかの 3 人の同じ 3 行だった。見込みどおり |
| 6 | 保存し直す | メンション済みの本文を、人を足さずに保存し直す。次に、別の人を足して保存する | 足さない保存では、通知は出ない。足した保存では、足した人にだけ出る (新しくメンションされた人にだけ送る) | 2026-12-15 に確認 (存在しない人・形でない人・空の人がメンション済みの案件。admin で操作)。人を足さずに本文を変えて保存: ログに行は増えず (送り直していれば失敗の 2 行が出る)、利用者 A にも通知なし。次に利用者 A と利用者 B を足して保存: 利用者 A に 1 件届き、ログは利用者 B の 403 の 1 行だけ (メンション済みの人の行は出ない)。見込みどおり |
| 7 | デスクトップ版の Teams | 利用者 A でサインインしたデスクトップ版の Teams で、通知をクリック | タブのページが開き、「アプリで開く」でブラウザに案件の画面が出る (Web 版と同じ。同じ PC) | 2026-12-15 に担当者が確認。アクティビティの通知 (文面は Web 版と同じ) → クリックでタブに確認用のページ → 「アプリで開く」でブラウザに案件の画面、まで通った。見込みどおり |

- もう一度確かめるときは、1〜6 を、アプリを起動した PowerShell (か、そこから起動した Claude Code) でサーバーのログを見ながら行います。ログの行には、宛先のユーザーの Id と `request-id` が出るので、文書に写すときは伏せます (今の通知用のアプリ = リソース固有の同意だけ、の 403 の文言には、UPN とクライアント ID は入りません。テナント全体の `TeamsActivity.Send` を付けたアプリの 403 の文言には入ります)
- 試した後は、案件の「連絡」に入れた本文を元に戻します (2026-12-15 に戻した)。作ったユーザーは、次に確かめるときにも使えるので残してあります (2026-12-15 に担当者が決めた):
  admin のほかに 5 人 = メールが利用者 A の UPN の人・利用者 B の UPN の人・テナントのドメインの中の存在しない人のアドレスの人・アドレスの形でない人・空の人。
  ユーザーは Example の SQLite (リポジトリの外) にあり、Git には入りません。DB を作り直すと消えます
- モバイル版の Teams は確かめません (2026-12-15 に担当者が決めた)。Example が `localhost` で動いているので、モバイルからは案件の画面まで進めず、見られるのは通知とタブのページまでのためです

## テンプレートとの違い

Web アプリとデザイナは、Starter (https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Starter) の Cookie 認証のホストを書き出したものです。違いは次だけです。

| ファイル | 違い |
|---|---|
| `LowCodeApp.Server/Infrastructure/DataService.cs` | `DbAccessor` の `Connectors` に `SharePointConnector` を渡す (表の定義は、配られたデザインのメタ情報のファイル) |
| `LowCodeApp.Server/Infrastructure/ExceptionHandlerUtils.cs` | 保存の失敗で SharePoint に残った行・書き込みの結果が分からないとき (`M365ErrorKind.WriteResultUnknown`)・SharePoint が保存を断ったとき (400) の文言 |
| `LowCodeApp.Server/Infrastructure/TeamsTab.cs`・`CookieAuthentication.cs`・`Program.cs`・`LowCodeApp.Client/wwwroot/teams-tab.html` | Teams のタブの中に出すための設定と入口のページ (設定 `TeamsTab:Enabled` が有効のときだけ効く。上の「Teams のタブの中に出す」) |
| `LowCodeApp.Server/Extras/ExtrasApiTable.cs`・`Extras/MentionNotifierTable.cs`・`Infrastructure/SystemConfig.cs` | メンションの通知を Teams に送る結線 (`MentionApi` と届け方の対応表・設定 `M365Teams`・`TeamsMention`。上の「メンションの通知を Teams に送る」) |
| `LowCodeApp.Server/LowCodeApp.Server.csproj` | `.Server`・`.Extras` の参照 (利用者のアプリでは `PackageReference`) |
| 3 つの csproj の Extras の版 | 届け方の口の入った版 (Extras 0.40.0 / Extras.Server 0.42.0 / Extras.Designer 0.40.0 以上) |
| `LowCodeApp.Server/appsettings*.json` | データソース (Main = SQLite・SharePoint = Connector)・`M365Teams`・`TeamsMention` |
| `LowCodeApp.Designer/App.xaml.cs`・`DbAccessorFactory.cs`・csproj | `SharePointDesignerInitializer` の 3 つの呼び出しと `.Designer` の参照 |
