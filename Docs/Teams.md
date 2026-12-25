# Teams の通知

アプリのサーバーから、Microsoft Teams の利用者 1 人の「アクティビティ」に通知を送ります (`TeamsNotifier`)。
利用者は Teams の通知をクリックして、アプリの該当の画面へ進めます。

- チャット・チャネルへの投稿ではありません (宛先の本人だけに見える通知です)
- Microsoft Graph (v1.0) の `sendActivityNotification` を、Microsoft Entra ID のアプリの登録で呼びます
- SharePoint のコネクターとは別に使えます (SharePoint の設定は要りません)

<img src="Images/Users/teams-activity-mention.png" alt="Teams のアクティビティに出た通知" width="420">

利用者の Teams (デスクトップ版) に届いた通知です。いちばん上が、サンプルアプリの案件でメンションされたときの通知です (下の 5)。
太字の文面はマニフェストの `templateText` から作られ、その下の「案件 #6」が通知の題 (`TopicText`) です。

> `TeamsNotifier` は通知を 1 つ送る部品です。アプリの出来事から送るには、ホストのコードから呼びます。
> Extras の RichTextField のメンションから送る部品は、下の「5. メンションの通知を Teams に送る」にあります。

## 使い方の流れ

1. アプリの登録を作る
2. 通知を受け取るための Teams アプリを作って、利用者に配る
3. アプリのサーバーから `TeamsNotifier` で送る
4. 通知から開くページを用意する

## 1. アプリの登録

この 1 と次の 2 は、Microsoft 365 の管理者の作業です (全体管理者のアカウントでできます)。
使う画面の URL は、この文書の終わりの「使う画面の URL」にまとめてあります。

[Microsoft Entra 管理センター](https://entra.microsoft.com/)の「アプリの登録」でアプリを登録し、クライアント シークレットか証明書を作ります (SharePoint のコネクターと同じ登録でも、別の登録でも構いません)。
シークレットと証明書には期限があります。切れると通知を送れなくなるので、切れる前に入れ替えます。

<img src="Images/Admin/entra-app-overview.png" alt="Microsoft Entra 管理センターで、アプリの登録を開いた「概要」の画面" width="800">

登録を開いた「概要」の画面です (検証用のテナント)。いちばん左が Microsoft Entra 管理センターのメニュー (「アプリの登録」)、その右が、この登録のメニューです。

- 「アプリケーション (クライアント) ID」が、設定の `ClientId` と、マニフェストの `webApplicationInfo.id` に書く値です
- 「ディレクトリ (テナント) ID」が、設定の `TenantId` に書く値です
- 「オブジェクト ID」は使いません (クライアント ID と取り違えないでください)
- 登録のメニューの「証明書とシークレット」でシークレットと証明書を、「API の公開」で下のアプリケーション ID の URI を、「API のアクセス許可」でアプリケーションの許可を設定します

シークレットを作った直後の画面の図は、[SharePoint.md](SharePoint.md) の「1. Microsoft 365 の側の準備」の手順 2 にあります (同じ画面です)。
証明書の作り方の例は、同じ文書の「証明書を使うとき」にあります。

リソース固有の同意 (下の表の 1 つ目) で送るときは、その登録の「API の公開」で、アプリケーション ID の URI を設定します。Teams アプリのマニフェストの `webApplicationInfo.resource` に、同じ値を書きます (下の 2)。

<img src="Images/Admin/entra-expose-api-edit-uri.png" alt="「API の公開」で、アプリケーション ID の URI を入れる画面" width="700">

「API の公開」で、「アプリケーション ID の URI」の「追加」を押した所です。`api://<クライアント ID>` が初めから入っているので、そのまま「保存」を押します。

<img src="Images/Admin/entra-expose-api.png" alt="「API の公開」で、アプリケーション ID の URI を保存した後の画面" width="700">

保存した後の画面です。「アプリケーション ID URI」に出ている値を、マニフェストの `webApplicationInfo.resource` に書きます。

通知を送る許可は、次のどちらかです。

| 許可 | 付け方 | 範囲 |
|---|---|---|
| `TeamsActivity.Send.User` (リソース固有の同意) | Teams アプリのマニフェストに書く (下)。利用者がその Teams アプリを入れると付きます | その Teams アプリを入れた利用者だけ |
| `TeamsActivity.Send` (アプリケーションの許可) | アプリの登録の API のアクセス許可に足して、管理者の同意をする | テナントの利用者 |

どちらでも、宛先の利用者が Teams アプリを入れていることが要ります。

## 2. Teams アプリ

通知は「Teams アプリからの通知」として届くので、通知の種類と、クリックで開く個人用のタブを持つ Teams アプリが要ります。

マニフェストのひな型が [TeamsApp/manifest.template.json](TeamsApp/manifest.template.json) にあります。`<...>` を書き換え、アイコン 2 つ (`color.png` 192×192・`outline.png` 32×32) と一緒に zip にして (3 つとも zip の直下)、[Teams 管理センター](https://admin.teams.microsoft.com/)から組織のアプリとして上げます。

| マニフェストの項目 | 書く値 |
|---|---|
| `id` | この Teams アプリのマニフェストの ID (新しく作った GUID)。アプリの登録のクライアント ID とは別の値にします |
| `webApplicationInfo.id` | アプリの登録のアプリケーション (クライアント) ID。`TeamsNotificationSettings.ClientId` と同じ値 |
| `webApplicationInfo.resource` | アプリの登録のアプリケーション ID の URI (上の 1)。ひな型は、既定の形 `api://<クライアント ID>` にしてあります。アプリの登録に別の値を設定したときは、その値を書きます |
| `staticTabs[].entityId` | 個人用のタブの ID。通知の `TabEntityId` に同じ値を書きます |
| `staticTabs[].contentUrl` | 通知から開くページの URL (下の 4) |
| `validDomains` | そのページのホスト名 |
| `activities.activityTypes[].type` | 通知の種類。通知の `ActivityType` に同じ値を書きます |
| `activities.activityTypes[].templateText` | 通知の文面。`{名前}` の所に、通知の `TemplateParameters` の値が入ります。`{actor}` は Teams が決める名前で、この送り方では Teams アプリの名前が入ります (送った人の名前を出すには `{senderName}` のような別の名前を使います) |
| `authorization.permissions.resourceSpecific` | `TeamsActivity.Send.User` (リソース固有の同意で送るとき) |

zip を作るときの細かい所:

- `id` に書く GUID は、PowerShell の `[guid]::NewGuid()` で作れます
- アイコンは、決まった大きさの PNG なら、単色の画像でも上げられます
- zip には、マニフェスト (`manifest.json` の名前にします) とアイコン 2 つを、直接入れます (フォルダーごと zip にすると、zip の直下になりません)
- 通知から開くページの置き場所がまだ決まっていないときは、`contentUrl`・`validDomains`・`developer` の URL に仮のホスト名を書いて、先に「通知が届くか」までを確かめられます。ページを置いたら、ホスト名を直し、`version` を上げた zip で更新します

上げた Teams アプリを、通知を受け取る利用者に入れてもらいます。
リソース固有の同意 (`TeamsActivity.Send.User`) は、利用者がアプリを入れるときに付きます。Teams 管理センターのセットアップ ポリシーに載せた・ピン留めしただけでは、利用者ごとに入ったこと・同意が付いたことにはなりません (配った後に、実際に通知が届くかを確かめてください)。

### 管理者の画面の操作

画面の場所は、Microsoft が変えることがあります。
Teams 管理センターは英語で出ることがあり、下の図は英語のものです (画面の言語は、テナントの作り方・サインインしている人の言語の設定で変わります)。

| 作業 | 画面 |
|---|---|
| 組織のアプリを上げること・利用者がそれを入れることが、テナントの設定で許されているかを確かめる | Teams 管理センターの Teams アプリ > アプリの管理 >「アクション」の中の「組織全体のアプリ設定」 |
| zip を上げる | 同じ「アプリの管理」の「アクション」> 新しいアプリのアップロード |
| 上げたアプリの「アプリ ID」を控える (下の `TeamsAppId` に書く値) | 「アプリの管理」で、そのアプリを開く |
| 利用者が自分で入れる | [Teams (Web 版)](https://teams.microsoft.com/) の アプリ >「ストア」>「組織向けに開発」 |

- 通知を受け取る人は、1 人ずつ自分で入れます
- 入れていない人に送ると、送信は失敗します (Microsoft Graph の 403)。テナントに居ない人に送ったときと同じ応答で、見分けられません
- マニフェストを直すときは、`version` を上げた zip を作り、「アプリの管理」でそのアプリを開いて更新します。利用者の Teams に新しい版が出るまで、少し掛かります
- 管理者が上げた直後は、利用者の「組織向けに開発」に出ないことがあります。サインアウトして入り直すと出ます

<img src="Images/Admin/teams-admin-manage-apps-actions.png" alt="Teams 管理センターのアプリの管理で、Actions のメニューを開いた画面" width="700">

Teams 管理センターの Teams apps > Manage apps (Teams アプリ > アプリの管理) で、右上の Actions (アクション) を開いた所です (英語で出たときの画面)。
zip は「Upload new app」(新しいアプリのアップロード) から上げます。「Org-wide app settings」が、組織全体のアプリ設定です。

<img src="Images/Admin/teams-admin-app-details.png" alt="Teams 管理センターで、上げたアプリを開いた画面" width="800">

Teams 管理センターの「アプリの管理」(Manage apps) で、上げたアプリを開いた画面です (英語で出たときの画面。ID の値は伏せてあります)。

- `App ID` が、控える「アプリ ID」です (下の `TeamsAppId` に書く値)
- `External app ID` は別の値です。取り違えないでください (Microsoft の資料では、マニフェストの `id` に当たる値です)
- マニフェストを直したときの新しい版の zip は、「New version」の Upload file から上げます

<img src="Images/Users/teams-store-add-app.png" alt="利用者の Teams で、組織のアプリを開いた画面" width="640">

利用者の Teams (Web 版) で、ストアからそのアプリを開いた画面です。「追加」を押すと入ります。

### 通知のリンクに書くアプリの ID (`TeamsAppId`)

通知をクリックして開くリンクには Teams アプリの ID を書きます。この ID は配り方で違います。

| 配り方 | `TeamsAppId` に書く値 |
|---|---|
| 組織のアプリとして上げた | Teams 管理センターのアプリの管理で、そのアプリを開くと出る「アプリ ID」 (組織のカタログの ID)。**マニフェストの `id` とは別の値です** |
| 自分の Teams に直接上げた (カスタム アップロード。開発のとき) | マニフェストの `id` |

画面を使わずに、Microsoft Graph に問い合わせて調べることもできます (Microsoft の資料による方法です)。
管理者が [Graph エクスプローラー](https://developer.microsoft.com/graph/graph-explorer)などで、次の要求を 1 度だけ送ります。

```http
GET https://graph.microsoft.com/v1.0/appCatalogs/teamsApps?$filter=externalId eq '<マニフェストの id>'
```

組織のカタログに入っている Teams アプリのうち、マニフェストの `id` が合うものが返ります。答えの中の `id` が、`TeamsAppId` に書く値です。

```json
{
  "value": [
    { "id": "<組織のカタログの ID>", "externalId": "<マニフェストの id>", "displayName": "<Teams アプリの名前>" }
  ]
}
```

| 答えの項目 | 意味 | Teams 管理センターの画面 (上の図) |
|---|---|---|
| `id` | 組織のアプリとして上げたときに付いた ID。**`TeamsAppId` に書く値** | App ID (アプリ ID) |
| `externalId` | マニフェストの `id` (自分で zip に書いた値) | External app ID |

### アプリに組み込む前に、通知を 1 つ送って確かめる

Teams アプリを上げて、利用者が入れたら、アプリに組み込む前に、PowerShell から通知を 1 つ送って確かめられます。

```powershell
# PowerShell 7 で実行します。シークレットは、画面に出さずに入力します
$tenant     = 'contoso.onmicrosoft.com'                 # テナントのドメイン名か ID
$clientId   = '<通知を送るアプリの登録のクライアント ID>'
$teamsAppId = '<TeamsAppId に書く値 (上の表)>'
$tabEntity  = 'app'                                     # マニフェストの staticTabs[].entityId
$recipient  = '<宛先の利用者の UPN かオブジェクト ID>'

$secret = Read-Host '通知を送るアプリの登録のシークレット' -MaskInput
$token = (Invoke-RestMethod -Method Post "https://login.microsoftonline.com/$tenant/oauth2/v2.0/token" -Body @{
    grant_type = 'client_credentials'; client_id = $clientId; client_secret = $secret; scope = 'https://graph.microsoft.com/.default' }).access_token

# クリックで開くリンク (Teams アプリのタブ。check-1 が、ページに渡る値)
$link = "https://teams.microsoft.com/l/entity/${teamsAppId}/${tabEntity}?context=" + [Uri]::EscapeDataString('{"subEntityId":"check-1"}')

$body = @{
    topic              = @{ source = 'text'; value = '通知の確認'; webUrl = $link }
    activityType       = 'mentioned'                                          # マニフェストの activityTypes[].type
    previewText        = @{ contentType = 'text'; content = '通知の確認です' }
    templateParameters = @(@{ name = 'senderName'; value = '管理者' })        # templateText の {senderName} に入る値
} | ConvertTo-Json -Depth 5

$r = Invoke-WebRequest -Method Post "https://graph.microsoft.com/v1.0/users/$([Uri]::EscapeDataString($recipient))/teamwork/sendActivityNotification" -Headers @{ Authorization = "Bearer $token" } -ContentType 'application/json' -Body ([Text.Encoding]::UTF8.GetBytes($body)) -SkipHttpErrorCheck
"HTTP $($r.StatusCode)"; $r.Content
```

| 結果 | 意味 |
|---|---|
| `HTTP 204` | Microsoft Graph が受け付けました。**届いたことの確認ではありません** (下を見ます) |
| `HTTP 403` | 宛先の利用者が Teams アプリを入れていない (テナントに居ない人のときも、同じ応答です) |
| `HTTP 400` (`… could not be found in the app manifest.`) | `activityType` が、マニフェストの `activityTypes` に無い名前 |

204 の後は、宛先の利用者の Teams の画面で、次の順に見ます。

1. 「アクティビティ」に通知が出る (文面は、マニフェストの `templateText` に `senderName` の値を入れたもの)
2. 通知のクリックで、Teams アプリのタブが開く
3. 開いたページに、`check-1` が渡る (下の「4. 通知から開くページ」のページを置いてあるとき)

このスクリプトは、送る要求の形を示す例です。そのまま通しで流したことはありません (下の「確認の履歴」の「確かめていないこと」)。

## 3. 送る

`TeamsNotifier` はトークンを持つので、アプリの中で 1 つを作って使い回します (シングルトン)。

```csharp
using Codeer.LowCode.Blazor.Connectors.M365.Server;

var notifier = new TeamsNotifier(new TeamsNotificationSettings
{
    TenantId = "contoso.onmicrosoft.com",
    ClientId = "<アプリの登録のクライアント ID>",
    ClientSecret = "<シークレット>",          //または ClientCertificateThumbprint
    TeamsAppId = "<Teams アプリの ID>",
});

var result = await notifier.SendAsync(new TeamsActivityNotification
{
    RecipientUserId = "<宛先の利用者の Microsoft Entra ID のオブジェクト ID か UPN>",
    ActivityType = "mentioned",
    TopicText = "点検記録 #12",
    PreviewText = "確認をお願いします",
    TemplateParameters = { ["senderName"] = "山田" },
    TabEntityId = "app",
    SubEntityId = "/Inspection/12",
});
if (result.Status != TeamsNotificationStatus.Sent) logger.LogWarning("{Message}", result.Message);
```

### 設定 (`TeamsNotificationSettings`)

| 項目 | 必須 | 内容 |
|---|---|---|
| `TenantId` | ○ | テナントの ID (GUID) かテナントのドメイン名 |
| `ClientId` | ○ | アプリの登録のアプリケーション (クライアント) ID |
| `ClientSecret` | どちらか | クライアント シークレット |
| `ClientCertificateThumbprint` | どちらか | アプリの登録に入れた証明書の拇印。証明書 (秘密鍵つき) はアプリを動かすマシンの証明書ストア (`CurrentUser\My` か `LocalMachine\My`) |
| `TeamsAppId` | ○ | 通知のリンクに書く Teams アプリの ID (上の「通知のリンクに書くアプリの ID」) |
| `TimeoutSeconds` | | 1 回の要求のタイムアウト (秒)。既定 100 |

設定の値はホストが自分の設定 (appsettings・環境変数・シークレット ストア) から読んで渡します。シークレットをデザインのファイルやリポジトリに入れないでください。

### 通知 (`TeamsActivityNotification`)

| 項目 | 必須 | 内容 |
|---|---|---|
| `RecipientUserId` | ○ | 宛先の利用者の Microsoft Entra ID のオブジェクト ID (GUID) か UPN (ユーザー プリンシパル名)。メールアドレスは UPN と違うことがあります |
| `ActivityType` | ○ | 通知の種類 (マニフェストの `activityTypes` の `type`) |
| `TopicText` | ○ | 通知の題 (何についての通知か) |
| `PreviewText` | | 通知の 2 行目に出る短い文 (表示されるのは先頭の 150 文字まで) |
| `TemplateParameters` | | マニフェストの `templateText` の `{名前}` に入れる値 (`actor` は使えません) |
| `TabEntityId` | ○ | クリックで開くタブ (マニフェストの `staticTabs` の `entityId`) |
| `SubEntityId` | | タブのページに渡す値 (開く画面を表す値)。無ければ渡しません。リンクの全体が 2,048 文字 (URL エンコードの後) を超えると送らずに失敗になるので、短い値 (レコードのキーなど) にします |
| `ChainId` | | 同じ通知を送り直すときに同じ番号にすると、前の通知が置き換わります。別の出来事に同じ番号を使うと前の通知が消えます。無ければ毎回新しい通知 |

- 題・短い文は利用者の端末の通知にも出ます。業務のデータ (件名・本文) を入れるかは、アプリで決めてください
- 宛先のオブジェクト ID か UPN は、アプリの利用者のマスタに持たせておきます (ログインに Microsoft Entra ID を使っているなら、ログインのときの `oid` のクレーム)。UPN で送れば、宛先を調べるための許可 (`User.Read.All` など) は要りません。
  導入のときの入れ方は、下の「5. メンションの通知を Teams に送る」の「利用者の情報を用意する」にあります
- 同じ利用者に続けて多く送ると Teams が通知を絞ります (Microsoft の目安は、1 つのアプリから利用者 1 人に 1 分あたり 20 通まで)

### 結果 (`TeamsNotificationResult`)

`SendAsync` は失敗しても例外を投げません (通知の失敗で元の処理を止めないため)。`Status` で結果が分かります。

| `Status` | 内容 |
|---|---|
| `Sent` | Microsoft Graph が受け付けた (利用者が読んだこと・端末に出たことまでは分かりません) |
| `Failed` | 送れなかった。`ErrorKind` と `Message` に理由 (`Forbidden` は、宛先の利用者が Teams アプリを入れていない・許可が無いときに返ります。テナントのドメインの中の、存在しない利用者のアドレス宛ても同じ `Forbidden` で、見分けは付きません) |
| `Unknown` | 送ったが応答を受け取れなかった (受け付けられたかどうかは分かりません) |

`Message` は Microsoft Graph の文言をそのまま含みます。**宛先の UPN とアプリのクライアント ID が入ることがあります** (テナント全体の許可 `TeamsActivity.Send` を付けたアプリで、宛先の利用者が Teams アプリを入れていないときの文言など。リソース固有の同意だけのアプリでは、同じ場合の文言に入りませんでした。シークレットとトークンは入りません)。
ログに出すのは構いませんが、利用者の画面にそのまま出さないでください。

回数の上限で断られたときだけ、少し待って送り直します。それ以外は送り直しません。

## 4. 通知から開くページ

通知のクリックで、Teams アプリの個人用のタブ (`contentUrl` のページ) が開き、`SubEntityId` の値がそのページに渡ります。
ページは Teams の JavaScript SDK でその値を受け取って、アプリの該当の画面へ案内します。
アプリの画面をブラウザで開かせるには、利用者がリンクを押したときに SDK の `app.openLink(URL)` を呼びます (`window.open` はポップアップの制限に掛かることがあります)。

```html
<!-- Teams の JavaScript SDK (v2)。読み込む URL と版は Microsoft の資料の最新のものを使う -->
<script src="https://res.cdn.office.net/teams-js/<版>/js/MicrosoftTeams.min.js"></script>
<script>
  (async () => {
    await microsoftTeams.app.initialize();
    const context = await microsoftTeams.app.getContext();
    const path = context.page.subPageId;   // SendAsync の SubEntityId
    // 例: 「アプリで開く」のボタンを見せて、押されたら microsoftTeams.app.openLink(アプリの URL) を呼ぶ
    //     (path はアプリのパスとして正しいかを確かめてから使う)
  })();
</script>
```

- `SubEntityId` は利用者の端末を通る値です。秘密の値・権限の判断に使う値を入れないでください。開いた先の画面では、いつもどおりログインと権限を確かめます (通知を受け取ったことをログインの代わりにしない)
- 受け取った値をそのまま移動先の URL にしないでください (アプリの中のパスであることを確かめる)
- アプリの画面をタブの中 (iframe) にそのまま出すには、アプリの側の設定が要ります (`Content-Security-Policy` の `frame-ancestors` に Teams のホスト・セッションの Cookie を `SameSite=None; Secure`・Microsoft Entra ID などの外部のログインの画面は iframe に出せないので Teams の SDK の認証の口を使う。アプリが自分で出すログインの画面 (Cookie 認証のフォーム) は、タブの中でそのまま使えました。
  Example での形は [Example.md](Example.md) の「Teams のタブの中に出す」)。まずは「アプリをブラウザで開く」リンクを出すだけのページにするのが簡単です

<img src="Images/Users/teams-tab-example-detail.png" alt="Teams の通知をクリックして、タブの中にアプリの画面が出た所" width="800">

アプリの画面をタブの中にそのまま出した例です (サンプルアプリ。デスクトップ版の Teams)。
通知をクリックすると、左にアクティビティの一覧が残ったまま、右のタブの中に、通知の `SubEntityId` で指した行の画面が出ます。

### 通知から開くときと、Teams アプリを直接開くとき

個人用のタブは、通知が無くても開けます。利用者が Teams アプリを入れる (「追加」を押す) と、その場でタブが開き、Teams の左のバーにそのアプリのアイコンが出ます。そのアイコンから、同じタブを開けます。開くページ (`contentUrl`) は同じで、違うのは次の所です。

| | 通知をクリックして開く | Teams アプリを直接開く |
|---|---|---|
| 入口 | 「アクティビティ」の通知 | 左のバーの、その Teams アプリのアイコン |
| Teams の画面 | アクティビティの一覧が左に残り、その右にタブが出る (上の図) | タブだけが出る (アクティビティの一覧は出ない) |
| ページに渡る値 | 通知の `SubEntityId` | 無い |

<img src="Images/Users/teams-app-opened-directly.png" alt="Teams アプリを入れた直後に開いたタブ" width="560">

Teams アプリを入れた直後に開いたタブです (Web 版の Teams。検証用の確認のページ)。通知からではないので、ページに渡る値 (`subPageId`) は「なし」です。左のバーの下の方に、このアプリのアイコンが出ています。

タブのページは、値が無いときの行き先 (最初の画面など) も用意します。サンプルアプリは、値があればその行の画面へ、無ければ最初の画面へ進みます ([Example.md](Example.md) の「Teams のタブの中に出す」に、直接開いたときの図があります)。

## 5. メンションの通知を Teams に送る

Codeer.LowCode.Blazor.Extras の RichTextField でメンションされた人に、Teams の通知を出せます。パッケージ `Codeer.LowCode.Blazor.Connectors.M365.Extras` の `TeamsMentionNotifier` を、Extras の届け方の口 (`IPersonalNotifier`) に差し込みます。
通知メールと一緒にも、Teams だけでも使えます。

> Codeer.LowCode.Blazor.Extras.Server 0.42.0 以上が要ります (届け方の口 `IPersonalNotifier` の入った版)。
> 組み込んだ例は Example にあります ([Example.md](Example.md) の「メンションの通知を Teams に送る」)。

届け方の口の動き (いつ送るか・だれに届かないか・失敗の扱い) は、Extras の文書 (`docs/RichTextField.md` の「メール以外の届け方 (Teams など)」) にあります。ここには Teams の側のことを書きます。

### 用意するもの

- 上の 1・2 (アプリの登録と Teams アプリ)。マニフェストの `activityTypes` に、メンション用の種類を入れておきます (例のマニフェストの `mentioned`。文面は `{senderName} さんがあなたをメンションしました`)
- 利用者のマスタ (メンションの候補の一覧が読むモジュール) に、**Teams の宛先の項目**。値は、その人の Microsoft Entra ID のオブジェクト ID (GUID) か UPN です。メールアドレスは UPN と違うことがあります (入れ方は、下の「利用者の情報を用意する」)
- 通知から開くページ (上の 4)

### 利用者の情報を用意する

アプリのユーザーと Microsoft 365 の利用者は、別々に管理されます。コネクターは、Microsoft 365 の利用者をアプリに取り込みません。
2 つをつなぐのは、アプリのユーザーに持たせる「Teams の宛先」の値だけです。

| | 置き場所 | 中身 |
|---|---|---|
| アプリのユーザー | アプリの DB の、ユーザーの表 | ログイン名・表示名など (アプリの作りで決まります) |
| Teams の宛先 | そのユーザーの表の、項目の 1 つ | その人の UPN か、Microsoft Entra ID のオブジェクト ID |

導入のときに、通知を受け取る人の数だけ、次の 3 つをします。

1. アプリにユーザーを作る (アプリの、ユーザーを管理する画面で)
2. そのユーザーの宛先の項目に、その人の UPN かオブジェクト ID を入れる
3. その人に、Teams アプリを入れてもらう (上の 2)

宛先に入れる値は、次のどちらかです。どちらも、Microsoft Entra 管理センターの「ユーザー」で分かります。

| 値 | 何か | 見える所 |
|---|---|---|
| UPN (ユーザー プリンシパル名) | その人が Microsoft 365 にサインインするときの名前です。メールアドレスの形をしています (`taro@contoso.com`)。多くの組織ではメールアドレスと同じですが、違うことがあります | 「ユーザー」の一覧の「ユーザー プリンシパル名」の列 |
| オブジェクト ID | Microsoft Entra ID が、利用者 1 人ごとに付ける番号 (GUID) です。名前やメールアドレスが変わっても、変わりません | 一覧で名前を押して開いた、その人の画面 |

- 一覧で見えて、入れ間違いに気づきやすいのは UPN です。UPN は、改姓やドメインの変更で変わることがあります。変わったら、アプリの側の値も直します
- 値を変えたくないときは、オブジェクト ID を使います
- アプリの登録の「概要」にも「オブジェクト ID」という項目がありますが、別のものです (上の 1 の図。そちらは使いません)

<img src="Images/Admin/entra-users-list.png" alt="Microsoft Entra 管理センターの、ユーザーの一覧" width="800">

Microsoft Entra 管理センターの「ユーザー」の一覧です (検証用のテナント。名前は、Microsoft が開発者向けのテナントに入れている見本の利用者のものです。UPN は伏せてあります)。
「ユーザー プリンシパル名」の列が UPN です。列の幅で途中までしか出ないので、値の右にあるボタンを押して、全体をクリップボードにコピーします。

- 送るとき、コネクターは宛先の項目の値を、そのまま Microsoft Graph の宛先にします。値が合っているかを、先に確かめる機能はありません
- 宛先が空の人には、送りません (ログにも出ません)。宛先が誤っている人と、Teams アプリを入れていない人には届かず、サーバーのログにだけ出ます (画面には出ません。下の「送れなかったとき」)
- 入れ終わったら、2 人で試します (自分自身をメンションしても、通知は出ません)。1 人がもう 1 人をメンションして保存し、相手の Teams に通知が出るかを見ます

サンプルアプリでは、管理者 (admin) がログインして、「ユーザー」の画面でユーザーを 1 人ずつ作り、「メール」の項目に UPN を入れます (メールアドレスと UPN が同じ組織の形。[Example.md](Example.md) の「メンションの通知を Teams に送る」)。
メールアドレスと UPN が違う組織では、ユーザーの表に宛先の列を足して、下の「デザイン」の「宛先の項目」をその列にします。

### デザイン

RichTextField の `MentionNotifiers` (デザイナのプロパティ「メンションの届け方 (メール以外)」) に、届け方を 1 つ足します。

| 項目 | 値 |
|---|---|
| 名前 (`Name`) | ホストの対応表に並べた名前 (下の例では `Teams`) |
| 宛先の項目 (`AddressField`) | 利用者のマスタの、Teams の宛先の項目の名前 |

<img src="Images/Admin/designer-mention-notifiers-property.png" alt="デザイナの RichTextField のプロパティ「メンションの届け方 (メール以外)」" width="300">

<img src="Images/Admin/designer-mention-notifiers-dialog.png" alt="届け方の名前と宛先の項目を入れる画面" width="560">

デザイナの画面です。RichTextField のプロパティの「メンションの届け方 (メール以外)」にある「設定を開く」を押すと、届け方の名前と宛先の項目を入れる画面が出ます
(この例は、名前が `Teams`、宛先の項目がユーザーの「メール」です)。

### ホストの結線 (サーバー)

Extras の `MentionApi` の 4 つ目の引数に、届け方の対応表を渡します。`TeamsMentionNotifier` はアプリの中で 1 つを作って使い回します (中の `TeamsNotifier` がトークンを持ちます)。

```csharp
using Codeer.LowCode.Blazor.Connectors.M365.Extras;
using Codeer.LowCode.Blazor.Connectors.M365.Server;
using Codeer.LowCode.Blazor.Extras.Server.Notification;

//ExtrasApiTable の Handlers
new MentionApi(SystemConfig.Instance.Mail, MailSenderTable.Create, openScope, MentionNotifierTable.Create),

public static class MentionNotifierTable
{
    static readonly Lazy<IPersonalNotifier> _teams = new(() => new TeamsMentionNotifier(
        new TeamsNotifier(/* TeamsNotificationSettings。上の 3 */),
        new TeamsMentionNotifierSettings { SubEntityIdFormat = "/Main/{ModuleName}/{RecordId}" }));

    public static IPersonalNotifier? Create(string name) => name switch
    {
        "Teams" => _teams.Value,
        _ => null,
    };
}
```

### 通知の作り方 (`TeamsMentionNotifierSettings`)

| 項目 | 既定 | 内容 |
|---|---|---|
| `ActivityType` | `mentioned` | 通知の種類 (マニフェストの `activityTypes` の `type`) |
| `SenderParameterName` | `senderName` | マニフェストの `templateText` の中で、送った人の名前を入れる `{名前}` (`actor` は使えません) |
| `UnknownSenderName` | `?` | 送った人の表示名が空のときに、代わりに入れる名前 |
| `TabEntityId` | `app` | クリックで開くタブ (マニフェストの `staticTabs` の `entityId`) |
| `TopicTextFormat` | `{ModuleName}` | 通知の題のひな型。`{ModuleName}`・`{RecordId}`・`{FieldName}` が、元のレコードのモジュール名・レコードの Id・フィールド名に置き換わります |
| `SubEntityIdFormat` | (空) | タブのページに渡す値 (開く画面を表す値) のひな型。同じ 3 つの `{名前}` が、URL のパスの 1 区切りとしてエンコードした値に置き換わります。空なら渡しません (タブの最初のページが開きます) |
| `CreateTopicText` | (なし) | 題を自分で作る関数 (モジュールごとに言い方を変えるなど)。あれば `TopicTextFormat` の代わりに使います |
| `CreateSubEntityId` | (なし) | タブのページに渡す値を自分で作る関数 (モジュールごとに開くページが違うなど)。あれば `SubEntityIdFormat` の代わりに使います |

- **通知に載るのは、送った人の名前と題だけです。** 本文と、レコードのほかの項目の値は載りません (Extras は、届け方に渡しません)
- 既定の題はモジュールの名前 (デザインの名前) です。利用者に見せる言い方にするには、`TopicTextFormat` に決まった文を書くか、`CreateTopicText` を使います
- 設定の誤り (種類・タブの ID に使えない文字、`actor` など) は、作るとき (`new`) に例外になります

### 送れなかったとき

`TeamsMentionNotifier` は、失敗しても例外を投げずに結果で返します (取り消しを除く)。Extras は、送れなかった通知をサーバーのログに出すだけで、送り直しません。

| 結果 | 内容 |
|---|---|
| `Sent` | Microsoft Graph が受け付けた |
| `Failed` | 送れなかった。宛先がオブジェクト ID でも UPN でもない・宛先の利用者が Teams アプリを入れていない (403)・許可が無い・メンション以外の種類の通知、など |
| `Unknown` | 送ったが応答を受け取れなかった |

- ログに出る理由には、Microsoft Graph の文言がそのまま入ります。**宛先の UPN とアプリのクライアント ID が入ることがあります** (シークレットとトークンは入りません)
- 回数の上限で断られたとき (429) は、届け方の中で待って送り直します。Extras は時間の上限を掛けないので、1 人への送信が分の単位で掛かることがあります
- Teams アプリを入れていない人には届きません (メールのように、宛先が分かれば届くものではありません)。全員に届けたいときは、Teams アプリを利用者に配っておきます (上の 2)

## 使う画面の URL

「1. アプリの登録」と「2. Teams アプリ」で使う画面です。

- [Microsoft Entra 管理センター](https://entra.microsoft.com/): アプリの登録を作る・「証明書とシークレット」・「API の公開」・「API のアクセス許可」(1 章)
- [Teams 管理センター](https://admin.teams.microsoft.com/): Teams アプリを上げる・上げたアプリの「アプリ ID」を控える・版を上げる (2 章)
- [Teams (Web 版)](https://teams.microsoft.com/): 利用者が Teams アプリを入れる・通知を受け取る (開くと `https://teams.cloud.microsoft` に移ることがあります)
- [Graph エクスプローラー](https://developer.microsoft.com/graph/graph-explorer): 組織のカタログの ID を調べるとき (2 章の「通知のリンクに書くアプリの ID」)
- [Microsoft 365 管理センター](https://admin.microsoft.com/): 上の手順では使いません。利用者・ライセンス・管理者の役割を確かめるときの入口です

## 確認の履歴

0.1.0 の主な動き (通知の送信・クリックで Teams アプリのタブが開いて値が渡ること) を、検証用のテナント (開発者向けのサンドボックス 1 つ。Web 版とデスクトップ版の Teams) で確かめた記録です。画面の操作は、全体管理者のアカウントで行いました。
Microsoft Graph の応答の細部は [VerifiedBehavior.md](VerifiedBehavior.md) の 9 章に、まだ確かめていないことの全体は [TODO.md](TODO.md) の 1 にあります。

| 日付 | 確かめたこと |
|---|---|
| 2026-12-09 | API の許可を付けていないアプリの登録と、リソース固有の同意 (`TeamsActivity.Send.User`。アプリケーション ID の URI は既定の形 `api://<クライアント ID>`) の Teams アプリを組織のアプリとして上げた形で、通知が届くこと |
| 2026-12-11 | 通知のクリックで Teams アプリのタブが開き、`SubEntityId` の値がページに渡ること (`context.page.subPageId`) |
| 2026-12-14 | 通知の種類 (`ActivityType`) がマニフェストに無い名前だと 400 になること。Teams アプリを入れていない人には 403 で送れないこと (テナント全体の `TeamsActivity.Send` を付けても同じ) |
| 2026-12-14 | 証明書 (`ClientCertificateThumbprint`) での送信 |
| 2026-12-14 | 通知から、サンプルアプリの目的の行の画面まで (ブラウザで開く形と、タブの中に出す形。Web 版の Teams) |
| 2026-12-15 | メンションの通知 (5 章) の通し: 画面でメンションして保存 → Teams に届く → クリックで元のレコードの画面 (Web 版とデスクトップ版)。届かない人・複数の人・「全員」・保存し直し。細かい結果は [Example.md](Example.md) の「確認の履歴」から |
| 2026-12-23 | メンションの通知のクリックから、タブの中にサンプルアプリの画面が出ること (デスクトップ版と Web 版) |
| 2026-12-25 | 利用者が Teams アプリを入れると、その場でタブが開き、左のバーにアイコンが出ること (Web 版) |

5 章のほかの動き (設定の誤りの扱い・題とタブに渡す値の作り方・送れなかったときの結果) は、偽物の Microsoft Graph を相手にしたテストで確かめています。

確かめていないこと:

- モバイル版の Teams
- 全体管理者より狭い役割 (Teams 管理者など) で、1 章と 2 章の作業が足りるか
- アプリケーション ID の URI を設定しない形
- 管理者がまとめて配る方法 (セットアップ ポリシー) で、同意まで付くか
- Teams 管理センターの `External app ID` が、マニフェストの `id` と同じ値であること (Microsoft の資料の読みです)
- 組織のカタログの ID を Microsoft Graph で調べる要求 (2 章の「通知のリンクに書くアプリの ID」)
- デスクトップ版の Teams で、Teams アプリを入れた直後の動き
- 「アプリに組み込む前に、通知を 1 つ送って確かめる」の PowerShell の例を、そのまま通しで流すこと (同じ要求を送って確かめてあり、スクリプトは構文を確かめただけです)
- 多くのユーザーと宛先を、まとめて入れる方法 (DB に直接入れる・ファイルから取り込む)。確かめたのは、サンプルアプリの画面で 1 人ずつ入れる形です
- Microsoft Entra ID でログインするアプリで、ログインのときの情報から宛先を入れる形 (サンプルアプリは、アプリが自分でパスワードを持つ形です)
