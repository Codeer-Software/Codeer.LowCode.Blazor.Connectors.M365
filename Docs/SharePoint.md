# SharePoint リストのコネクター

SharePoint Online のリストを Elaphos のデータソースにします。モジュールの一覧・検索・詳細・保存が、リストの行の読み書きになります。

- 読み書きは Microsoft Graph (v1.0)。Microsoft Entra ID のアプリの登録で、アプリとしてつなぎます
- リストの列がそのままテーブルの列として見えます。デザイナでは DB のテーブルと同じ手順でモジュールを作れます
- SharePoint の側にプラグイン・カスタマイズは要りません

## 使い方の流れ

1. Microsoft 365 の側の準備 (管理者の作業: アプリの登録・許可と同意・サイトへの付与)
2. データソースに接続を書く
3. アプリとデザイナに組み込む
4. デザイナでメタ情報を更新して、モジュールを作る

## 1. Microsoft 365 の側の準備

Microsoft 365 の管理者の作業です。管理センターの画面での操作と、Microsoft Graph に送る要求があります。使う画面の URL は、この文書の終わりの「使う画面の URL」にまとめてあります。

- 全体管理者のアカウントでできます
  (Microsoft の資料では、Microsoft Graph のアプリケーションの許可への管理者の同意には、特権ロール管理者か全体管理者が要ります)
- 画面の項目の名前は、Microsoft が変えることがあります
- 図は、検証用のテナントの画面です。ID・アカウント名・シークレットの値は伏せてあります。
  SharePoint のサイトの設定は英語で出ることがあり、その図は英語のものです (画面の言語は、テナントとサイトの作り方・サインインしている人の言語の設定で変わります)。
  英語の図には、日本語の名前を添えてあります
- 下で「実行用のアプリ」と呼ぶのは、アプリ (Elaphos で作った Web アプリ) が SharePoint につなぐのに使うアプリの登録です

### 手順

1. **アプリの登録を作る** ([Microsoft Entra 管理センター](https://entra.microsoft.com/)の「アプリの登録」)。これが実行用のアプリです。
   アプリケーション (クライアント) ID と、テナントの ID かドメイン名を控えます。リダイレクト URI は要りません

   <img src="Images/Admin/entra-app-overview.png" alt="Microsoft Entra 管理センターで、アプリの登録を開いた「概要」の画面" width="800">

   登録を開いた「概要」の画面です。いちばん左が Microsoft Entra 管理センターのメニュー (「アプリの登録」)、その右が、この登録のメニューです。
   - 「アプリケーション (クライアント) ID」が、接続の `ClientId` に書く値です
   - 「ディレクトリ (テナント) ID」が、接続の `TenantId` に書く値です
   - 「オブジェクト ID」は使いません (クライアント ID と取り違えないでください)

2. **資格情報を入れる** (その登録の「証明書とシークレット」)。クライアント シークレットを作るか、証明書 (公開鍵) を上げます。
   - シークレットの値は、作った直後にしか見られません。その場で控えて、アプリを組み込む人に安全な方法で渡します
   - どちらにも期限があります。切れると、アプリはサインインできなくなります。切れる前に新しいものを入れて、アプリの設定を書き換えます
   - 運用環境では証明書を勧めます。証明書 (秘密鍵つき) は、アプリを動かすマシンの証明書ストアに入れます (下の「2. データソース」の `ClientCertificateThumbprint`)。作り方の例は、下の「証明書を使うとき」にあります

   <img src="Images/Admin/entra-certificates-and-secrets.png" alt="「証明書とシークレット」で、クライアント シークレットを作った直後の画面" width="800">

   「証明書とシークレット」の「クライアント シークレット」のタブで、「新しいクライアント シークレット」から作った直後の画面です。
   - **「値」の列が、接続の `ClientSecret` に書く値です。「シークレット ID」ではありません** (取り違えると、サインインできません)
   - 値の全体が出るのは、作った直後だけです。画面を離れると、見られなくなります
   - 証明書を使うときは、左の「証明書」のタブで公開鍵を上げます

3. **許可を足して、管理者の同意をする** (その登録の「API のアクセス許可」)。Microsoft Graph の**アプリケーションの許可** `Sites.Selected` を足し、管理者の同意をします。
   「委任されたアクセス許可」の側の同じ名前の許可ではありません (「API のアクセス許可」は、手順 1 の図の、登録のメニューにあります)

   操作の順です (図は検証用のテナントの画面で、1〜3 は別の登録で撮ったものです)。

   1. 「API のアクセス許可」の「アクセス許可の追加」を押し、Microsoft Graph を選びます

      <img src="Images/Admin/entra-api-permissions-1-select-api.png" alt="API アクセス許可の要求で、Microsoft Graph を選ぶ画面" width="700">

   2. **「アプリケーションの許可」を選びます** (上の「委任されたアクセス許可」ではありません)

      <img src="Images/Admin/entra-api-permissions-2-select-type.png" alt="委任されたアクセス許可とアプリケーションの許可を選ぶ画面" width="700">

   3. 一覧の Sites を開いて `Sites.Selected` にチェックを入れ、下の「アクセス許可の追加」を押します

      <img src="Images/Admin/entra-api-permissions-3-sites-selected.png" alt="Sites の一覧で Sites.Selected にチェックを入れた画面" width="700">

   4. 許可の一覧に戻ったら、「<テナントの名前> に管理者の同意を与えます」を押します。「状態」の列に緑の印が付けば、同意が済んでいます

      <img src="Images/Admin/entra-api-permissions-4-consent.png" alt="API のアクセス許可の一覧と、管理者の同意を与えるボタン" width="700">

      同意が済んだ後の画面です。`Sites.Selected` の行の「種類」が「アプリケーション」になっていることを確かめます。
      `User.Read` (委任) は、登録を作ると初めから入っている許可で、コネクターは使いません

4. **使うサイトへの読み書きを、実行用のアプリに付与する** (下の「サイトへの付与」)。**この作業の画面は、管理センターにありません**
5. **サイトの ID とリストの ID を控える**。接続に書くのは、Microsoft Graph のサイトの ID (`ホスト名,GUID,GUID` の形) とリストの ID (GUID) です。
   下の付与のスクリプトが、どちらも表示します。リストの ID は、SharePoint の画面でも分かります (リストを開いて 歯車 > リストの設定 の URL の `List=%7B...%7D` の中。波かっこを除いた GUID)

   <img src="Images/Admin/sharepoint-list-gear-list-settings.png" alt="SharePoint のリストで、歯車のメニューを開いた画面" width="700">

   リストを開いて、右上の歯車から List settings (リストの設定) を開きます (英語で出たときの画面)。

   <img src="Images/Admin/sharepoint-list-settings.png" alt="SharePoint のリストの設定の画面" width="700">

   リストの設定の画面です。アドレス バーの `List=%7B` と `%7D` の間が、リストの ID です (図では伏せてあります)。
   下の Columns が列の一覧で、いちばん下の Indexed columns (インデックス付きの列) が、手順 7 の入口です

6. **サイトのタイムゾーンを控える**。「日付のみ」の列を使うなら、サイトの設定 > 地域の設定 のタイムゾーンを接続に書きます (違う値を書くと、エラーにならずに日付が 1 日ずれることがあります)

   <img src="Images/Admin/sharepoint-regional-settings.png" alt="SharePoint のサイトの地域の設定の画面" width="640">

   地域の設定の画面です (英語で出たときの画面。Site Settings > Regional Settings = サイトの設定 > 地域の設定、Time zone = タイムゾーン)。この画面の URL は、サイトの URL の後ろに `/_layouts/15/regionalsetng.aspx` を付けた形でした。
   いちばん上の Time zone が、接続の `TimeZone` に書く値です (この画面の「(UTC+09:00) Osaka, Sapporo, Tokyo」なら `Asia/Tokyo`)

7. **行の多いリストでは、絞り込みに使う列にインデックスを付ける** (SharePoint のリストの設定)。どの列に付けるかは、アプリを作る人と決めます (下の「動き」の「一覧・検索」)

   <img src="Images/Admin/sharepoint-indexed-columns.png" alt="SharePoint のリストのインデックス付きの列の画面" width="640">

   リストの設定 > Indexed columns (インデックス付きの列) の画面です。インデックスの付いている列が並びます。足すときは「Create a new index」を押します

控えた値 (テナント・クライアント ID・シークレットか証明書・サイトの ID・リストの ID・タイムゾーン) を、アプリを組み込む人に渡します。その人が「2. データソース」の接続に書きます。

### サイトへの付与

`Sites.Selected` は、同意しただけでは、どのサイトも読めません。使うサイトごとに、実行用のアプリへの付与が要ります。付与は、Microsoft Graph に次の要求を送ってします (成功は 201)。

```http
POST https://graph.microsoft.com/v1.0/sites/{サイトの ID}/permissions
Content-Type: application/json

{ "roles": ["write"], "grantedToIdentities": [ { "application": { "id": "<実行用のアプリのクライアント ID>", "displayName": "<実行用のアプリの名前>" } } ] }
```

- `roles` は、書き込むなら `write`、読むだけなら `read` です。`read` だけのアプリは、作成・更新・削除が権限のエラーになります
- この要求を送るには、サイトを管理できる強い許可が要ります。下の手順では、**付与のためだけのアプリの登録** (付与用のアプリ) をもう 1 つ作って、そのアプリで送ります

付与の手順です。

1. **付与用のアプリの登録を作る** (Microsoft Entra 管理センターの「アプリの登録」。上の「手順」の 1 と同じ操作です)。クライアント ID を控えます
2. **付与用のアプリに、クライアント シークレットを作る** (「証明書とシークレット」)。付与が済んだら消すので、期限は短いもので足ります。
   下のスクリプトは、シークレットでサインインします (証明書では流せません)
3. **付与用のアプリに強い許可を足して、管理者の同意をする** (「API のアクセス許可」。操作は、上の「手順」の 3 と同じです)。足すのは、Microsoft Graph のアプリケーションの許可 `Sites.FullControl.All` です。
   `Sites.FullControl.All` はテナントの全部のサイトを操作できる許可です。**実行用のアプリには付けません**
4. **下のスクリプトを流す**。先頭の 5 つの値を書き換えて、PowerShell 7 で実行します。サイトの ID・付与の結果・リストの一覧 (ID つき) が出ます。サイトの ID とリストの ID を控えます (上の「手順」の 5)
5. **付与を確かめる**。実行用のアプリの値で、下の「段階ごとに確かめる」を流すか、実行用のアプリの接続で、デザイナのメニュー **Tools > SharePoint のメタ情報を更新** を実行します (付与が無いと、権限のエラーになります)
6. **付与用のアプリを片付ける**。シークレットを消すか、登録ごと消します。使うサイトを後で足すときは、付与用のアプリがもう一度要ります

```powershell
# PowerShell 7 で実行します。シークレットは、画面に出さずに入力します
$tenant          = 'contoso.onmicrosoft.com'                 # テナントのドメイン名か ID
$grantClientId   = '<付与用のアプリのクライアント ID>'
$runtimeClientId = '<実行用のアプリのクライアント ID>'
$runtimeName     = '<実行用のアプリの名前>'
$sitePath        = 'contoso.sharepoint.com:/sites/Assets'    # サイトの URL が https://contoso.sharepoint.com/sites/Assets のとき

$secret = Read-Host '付与用のアプリのシークレット' -MaskInput
$token = (Invoke-RestMethod -Method Post "https://login.microsoftonline.com/$tenant/oauth2/v2.0/token" -Body @{
    grant_type = 'client_credentials'; client_id = $grantClientId; client_secret = $secret; scope = 'https://graph.microsoft.com/.default' }).access_token
$headers = @{ Authorization = "Bearer $token" }

# サイトの ID (接続の SiteId に書く値)
$siteId = (Invoke-RestMethod "https://graph.microsoft.com/v1.0/sites/$sitePath" -Headers $headers).id
$siteId

# 実行用のアプリに、このサイトへの書き込みを付与する (読むだけなら 'read')
$body = @{ roles = @('write'); grantedToIdentities = @(@{ application = @{ id = $runtimeClientId; displayName = $runtimeName } }) } | ConvertTo-Json -Depth 5
Invoke-RestMethod -Method Post "https://graph.microsoft.com/v1.0/sites/$siteId/permissions" -Headers $headers -ContentType 'application/json; charset=utf-8' -Body $body

# リストの ID (接続の Lists に書く値)
(Invoke-RestMethod "https://graph.microsoft.com/v1.0/sites/$siteId/lists?`$select=id,name,displayName" -Headers $headers).value | Format-Table displayName, name, id
```

上のスクリプトは、送る要求の形を示す例です。そのまま通しで流したことはありません (下の「確認の履歴」の「確かめていないこと」)。

管理者が自分のアカウントで、[Graph エクスプローラー](https://developer.microsoft.com/graph/graph-explorer)から同じ要求を送る方法もあります (Microsoft の資料による方法です)。この方法なら、付与用のアプリも、そのシークレットも要りません。
付与の一覧 (`GET .../sites/{サイトの ID}/permissions`) と取り消し (`DELETE .../sites/{サイトの ID}/permissions/{付与の ID}`) は、Microsoft の資料にある要求です。

### 証明書を使うとき

クライアント シークレットの代わりに、証明書でサインインできます。秘密鍵はアプリを動かすマシンの証明書ストアに置き、Microsoft Entra ID には公開鍵だけを上げます (設定のファイルに、秘密の値を書かずに済みます)。

自己署名の証明書を、**アプリを動かすマシンで、アプリを動かすアカウントで**作る例です。組織に証明書の発行の決まりがあれば、そちらに従ってください。

```powershell
# 証明書を、いまのアカウントの証明書ストア (CurrentUser\My) に作る。秘密鍵は、書き出せない設定にする。期限は -NotAfter で決める
$cert = New-SelfSignedCertificate -Subject 'CN=<アプリの名前>' -CertStoreLocation Cert:\CurrentUser\My -KeyAlgorithm RSA -KeyLength 2048 -KeyExportPolicy NonExportable -Provider 'Microsoft Software Key Storage Provider' -HashAlgorithm SHA256 -KeyUsage DigitalSignature -NotAfter (Get-Date).AddYears(1)

# 公開鍵だけを、ファイルに書き出す (このファイルを Microsoft Entra 管理センターに上げる)
Export-Certificate -Cert $cert -FilePath "$HOME\app-certificate.cer"

# 拇印 (接続の ClientCertificateThumbprint に書く値)
$cert.Thumbprint
```

1. 上のコマンドで証明書を作り、拇印を控えます
2. Microsoft Entra 管理センターで、実行用のアプリの「証明書とシークレット」の「証明書」のタブを開き、「証明書のアップロード」で `.cer` のファイルを上げます。一覧に出た拇印が、1 で控えた値と同じことを確かめます
3. 接続の `ClientSecret` を外して、`ClientCertificateThumbprint=<拇印>` を書きます (下の「2. データソース」)

- コネクターは、拇印で、証明書ストアの `CurrentUser\My`、`LocalMachine\My` の順に証明書を探します
- `New-SelfSignedCertificate` に `-KeySpec Signature` を付けると、上の鍵のプロバイダーでは失敗します (`NTE_PROV_TYPE_NOT_DEF`)。付けません
- 証明書にも期限があります。切れる前に新しい証明書を作って上げ、接続の拇印を書き換えます
- 消すときは、証明書の管理 (`certmgr.msc`) の 個人 > 証明書 と、アプリの登録の証明書の一覧の、両方から消します
- 同じ証明書を、Teams の通知を送るアプリの登録にも使えます ([Teams.md](Teams.md))

### リストごとに絞る許可を使うときの注意

サイトでなくリストごとに絞る許可 (`Lists.SelectedOperations.Selected`) でも、コネクターは動きます。ただし、この許可では、付与していないリストを読んでもエラーにならず、**行が 1 つも無いリストのように見えます** (列の定義は返ります。行の作成は権限のエラーになります)。

- 接続の `Lists` に書いたリストの全部に付与したことを確かめてください。一覧が空のときは、まず付与を疑います
- リストに付与すると、そのリストの権限はサイトからの継承が切れます

この許可を使うときは、実行用のアプリに、`Sites.Selected` の代わりにアプリケーションの許可 `Lists.SelectedOperations.Selected` を足して、管理者の同意をします。
付与は、リストごとに次の要求を送ってします (成功は 201)。送るのは、サイトへの付与と同じく、付与用のアプリです。

```http
POST https://graph.microsoft.com/v1.0/sites/{サイトの ID}/lists/{リストの ID}/permissions
Content-Type: application/json

{ "roles": ["write"], "grantedTo": { "application": { "id": "<実行用のアプリのクライアント ID>" } } }
```

元に戻すには、付与を取り消し (`DELETE .../sites/{サイトの ID}/lists/{リストの ID}/permissions/{付与の ID}`)、SharePoint の画面の リストの設定 > このリストに対する権限 で、権限の継承に戻します。

### 段階ごとに確かめる

実行用のアプリの値がそろったら、アプリやデザイナに組み込む前に、PowerShell で 1 段ずつ確かめられます。どこで止まったかで、原因が分かります。

```powershell
# PowerShell 7 で実行します。シークレットは、画面に出さずに入力します
$tenant   = 'contoso.onmicrosoft.com'                 # テナントのドメイン名か ID
$clientId = '<実行用のアプリのクライアント ID>'
$siteId   = '<サイトの ID>'
$listId   = '<リストの ID>'

# 1. サインイン
$secret = Read-Host '実行用のアプリのシークレット' -MaskInput
$token = (Invoke-RestMethod -Method Post "https://login.microsoftonline.com/$tenant/oauth2/v2.0/token" -Body @{
    grant_type = 'client_credentials'; client_id = $clientId; client_secret = $secret; scope = 'https://graph.microsoft.com/.default' }).access_token
$headers = @{ Authorization = "Bearer $token" }

# 2. サイトのリストの一覧
(Invoke-RestMethod "https://graph.microsoft.com/v1.0/sites/$siteId/lists?`$select=id,name,displayName" -Headers $headers).value | Format-Table displayName, name, id

# 3. リストの列の定義 (name が列の内部名)
(Invoke-RestMethod "https://graph.microsoft.com/v1.0/sites/$siteId/lists/$listId/columns?`$select=name,displayName,indexed,readOnly" -Headers $headers).value | Format-Table name, displayName, indexed, readOnly

# 4. リストの行 (先頭の 3 行)
(Invoke-RestMethod "https://graph.microsoft.com/v1.0/sites/$siteId/lists/$listId/items?`$expand=fields&`$top=3" -Headers $headers).value | ForEach-Object { $_.fields } | Format-List
```

| 止まる所 | 原因 |
|---|---|
| 1 がエラー | テナント・クライアント ID・シークレットの誤り |
| 2 が 403 | 管理者の同意が無いか、このサイトへの付与が無い (付与の前は 403、付与の後は 200 になります) |
| 3・4 がエラー | リストの ID の誤りの見込みです |
| 4 が 0 行 (リストには行がある) | リストごとに絞る許可で、そのリストに付与していない (この許可では、2 と 3 は付与が無くても通ります) |

このスクリプトも、そのまま通しで流したことはありません (下の「確認の履歴」の「確かめていないこと」)。

### うまくつながらないとき

| 起きること | 原因 |
|---|---|
| サインインできない (`Authentication`) | テナント・クライアント ID・シークレット・証明書の誤り。シークレット・証明書の期限が切れたときも、ここに当たる見込みです |
| 読み出しが権限のエラー (`Forbidden`。Microsoft Graph の `accessDenied`) | そのサイトへの付与が無い (別のサイトに付与している)。管理者の同意が無いときも、権限のエラーになる見込みです |
| 読めるが、保存が権限のエラー | 付与が `read` だけ |
| エラーにならず、一覧が空 | リストごとに絞る許可で、そのリストに付与していない |
| 許可・付与を直したのに変わらない | アプリとデザイナは、取ったトークンをしばらく使い回します。起動し直してから確かめます |

### 止めたいとき・知っておくこと

- アプリからの読み書きを止めるには、サイトへの付与を取り消すか、実行用のアプリのシークレット・証明書を消します。
  シークレットを消しても、発行済みのトークンがその場で使えなくなるとは限りません (Microsoft の資料の読み。トークンの期限は 1 時間ほどです)
- SharePoint で読み書きする主体は、実行用のアプリです (SharePoint の画面では、更新者がアプリの名前になります)。
  アプリにログインした利用者ごとの権限は、モジュールの権限設定で決めます。SharePoint の行ごとの権限は、利用者ごとには効きません
- テナントの全部のサイトを読み書きできる `Sites.ReadWrite.All` でも動きますが、業務のアプリには広すぎます

## 2. データソース

アプリの `appsettings.json` とデザイナの設定の DataSources に、DB と同じ並びで書きます (デザイナの側のファイルと書き方は、下の「デザイナの設定に書く」)。`ConnectionString` を `Provider=SharePoint;` で始めたものが SharePoint のデータソースです。

```json
{
  "DataSources": [
    {
      "Name": "SharePoint",
      "DataSourceType": "Connector",
      "ConnectionString": "Provider=SharePoint;TenantId=contoso.onmicrosoft.com;ClientId=<クライアント ID>;ClientSecret=<シークレット>;SiteId=contoso.sharepoint.com,<GUID>,<GUID>;Lists=Assets:<リストの ID>,Inspections:<リストの ID>;TimeZone=Asia/Tokyo"
    }
  ]
}
```

`DataSourceType` は `Connector` にします (SQL のデータソースではないデータソースの種別です)。サイト 1 つにデータソースを 1 つ書きます。

| キー | 必須 | 内容 |
|---|---|---|
| `Provider` | ○ | `SharePoint` |
| `TenantId` | ○ | テナントの ID (GUID) かテナントのドメイン名 |
| `ClientId` | ○ | アプリの登録のアプリケーション (クライアント) ID |
| `ClientSecret` | どちらか | クライアント シークレット |
| `ClientCertificateThumbprint` | どちらか | アプリの登録に入れた証明書の拇印 (16 進 40 桁。`:` と空白は無視)。証明書 (秘密鍵つき) はアプリを動かすマシンの証明書ストア (`CurrentUser\My` か `LocalMachine\My`) に入れておきます |
| `SiteId` | ○ | Microsoft Graph のサイトの ID (`contoso.sharepoint.com,<GUID>,<GUID>`) |
| `Lists` | ○ | 使うリストを `表名:リストの ID` で並べる (`,` 区切り)。**表名はここで付ける名前**で、モジュールの DbTable になります (英数字と `_`)。ここに無いリストは読み書きしません |
| `TimeZone` | | サイトの地域の設定のタイムゾーン (`Asia/Tokyo`・`Tokyo Standard Time` など)。「日付のみ」の列のあるリストを使うときは必須です (無いと読み書きでエラーになります)。サイトの設定と違う値を書いてもエラーにならず、日付が 1 日ずれることがあります (下の「保存」) |
| `MaxRows` | | 1 回の読み出しで SharePoint から受け取る行の上限。既定 5000。超えると (黙って切り捨てずに) エラーになります |
| `TimeoutSeconds` | | 1 回の要求のタイムアウト (秒)。既定 100 |

- 表名をリストの ID と分けてあるので、検証と本番でリストの ID が違っても、接続文字列の `Lists` を変えるだけでデザインはそのまま使えます
- 書き方の誤りは既定値にせずエラーにします
- 接続文字列は DB の接続文字列と同じ扱いにしてください (デザインのファイルやリポジトリに入れない。運用環境では環境変数やシークレット ストアから渡す)。
  運用環境ではシークレットより証明書を勧めます

### デザイナの設定に書く

デザイナの設定は、デザインのプロジェクトのフォルダ (`app.clprj` のある所) に置く 2 つのファイルです。デザイナは、起動のときに 2 つを読んで合わせます
(本体のマニュアルの [designer.settings](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Manual/blob/main/JP/designer/designer_settings.md))。

`designer.settings.json` (チームで共有するファイル。Git に入れます) には、データソースの名前と種類だけを書きます。

```json
{
  "DataSources": [
    { "Name": "Main", "DataSourceType": "SQLite" },
    { "Name": "SharePoint", "DataSourceType": "Connector" }
  ]
}
```

`designer.settings.Development.json` (自分の PC だけのファイル。Git に入れません) の `ConnectionStrings` に、データソースの名前をキーにして、接続文字列を書きます。

```json
{
  "ConnectionStrings": {
    "SharePoint": "Provider=SharePoint;TenantId=contoso.onmicrosoft.com;ClientId=<クライアント ID>;ClientSecret=<シークレット>;SiteId=contoso.sharepoint.com,<GUID>,<GUID>;Lists=Assets:<リストの ID>,Inspections:<リストの ID>;TimeZone=Asia/Tokyo"
  }
}
```

- ファイルを書き換えたら、デザイナを開き直します (設定を読むのは起動のときです)
- 接続文字列にシークレットが入るので、`designer.settings.Development.json` は `.gitignore` に入れて、リポジトリの外に出しません
- データソースの名前 (上の例の `SharePoint`) は、アプリの側と同じにします。モジュールは、データソースを名前で指します
- Elaphos のテンプレートから作ったアプリ (サーバー) も、同じ分け方です。`appsettings.json` の `DataSources` に名前と種類を書き、接続文字列は設定の `ConnectionStrings:<データソースの名前>` で渡します
  (環境変数なら `ConnectionStrings__SharePoint`)
- サンプルのデザインでの実例は、[Example.md](Example.md) の「2. デザイナの設定を作る」にあります

## 3. 組み込み

| プロジェクト | パッケージ |
|---|---|
| アプリ (サーバー) | `Codeer.LowCode.Blazor.Connectors.M365.Server` |
| デザイナ | `Codeer.LowCode.Blazor.Connectors.M365.Designer` |

### アプリ (サーバー)

`ModuleDataIO` に渡す `DbAccessor` (Codeer.LowCode.Blazor.DbAccess の型) の `Connectors` に、SharePoint のコネクター (`SharePointConnector`) を渡します。
SharePoint のデータソース 1 つにコネクターを 1 つ作ります。

```csharp
using Codeer.LowCode.Blazor.Connectors.M365.Server;

var metadataFile = SharePointMetadataFile.FromDeployedDesign(SystemConfig.Instance.DesignFileDirectory);
DbAccess = new DbAccessor(SystemConfig.Instance.DataSources)
{
    Connectors = SharePointConnection.FromDataSources(SystemConfig.Instance.DataSources).Select(e => new SharePointConnector(e, metadataFile)).ToArray(),
};
ModuleDataIO = new CustomizedModuleDataIO(Design.DesignData, this, DbAccess, TemporaryFileManager);
```

モジュールを読み書きするほかの機能 (AI チャットのデータアクセスなど) にも、同じ `DbAccess` を渡してください。
ほかのコネクターと一緒に使うときは、`Connectors` の配列に並べます。

### デザイナ

`IDbAccessorFactory` の実装で、`DbAccessor` の `Connectors` に SharePoint のコネクターを渡します。

```csharp
using Codeer.LowCode.Blazor.Connectors.M365.Designer;

public class DbAccessorFactory : IDbAccessorFactory
{
    public IDbAccessor Create(DataSource[] dataSources)
        => new DbAccessor(dataSources) { Connectors = SharePointDesignerInitializer.CreateConnectors(dataSources) };
}
```

デザイナのアプリの `OnStartup` に 2 行足します。

```csharp
protected override void OnStartup(StartupEventArgs e)
{
    SharePointDesignerInitializer.Initialize(DesignerEnvironment);   //base.OnStartup より前
    base.OnStartup(e);
    SharePointDesignerInitializer.Setup(DesignerEnvironment);        //base.OnStartup の後
}
```

### メタ情報はファイルから読む

デザイナとアプリは、リストの列の定義 (メタ情報) をファイル `sharepoint.<データソース名>.metadata.json` から読みます。
ファイルはデザインのプロジェクトの**サーバー専用ファイル** (ServerFiles) に置かれ、デザインと一緒にアプリへ配られます (画面には送られません)。
デザイナもアプリも、動いている間に SharePoint へ列の定義を取りに行くことはありません。

- ファイルを作る・更新するのは、デザイナのメニュー **Tools > SharePoint のメタ情報を更新** です。接続文字列の `Lists` を変えたとき・SharePoint でリストの列を変えたときに実行します
- 更新したら、デザインをデプロイし直します
- ファイルに資格情報は入りません (表名・リストの ID・列の名前と種類だけ)
- リストの ID は接続文字列の `Lists` のものが使われます (ファイルを別の環境に持って行っても、その環境の接続文字列のリストを読み書きします)

## 4. モジュールを作る

デザイナで、SharePoint のデータソースの表からモジュールを作ります (DB のテーブルから作るのと同じ手順)。

デザイナでの操作の順:

1. デザイナの設定に SharePoint のデータソースを書いて (上の「デザイナの設定に書く」)、デザイナでプロジェクトを開く
2. メニュー **Tools > SharePoint のメタ情報を更新** を実行する。リストの列の定義を SharePoint から取って、プロジェクトに保存します (上の「メタ情報はファイルから読む」)
3. モジュールを足し、データソースに SharePoint のデータソースを、テーブルに `Lists` で付けた表名を選んで、フィールドを足す
   (画面の操作は、本体のマニュアルの [はじめてのモジュール作成](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Manual/blob/main/JP/tutorials/first_module.md) の Step 2・3 と同じです)
4. デザインチェック (メニュー **etc. > デザインチェック**) をして、デプロイする。メタ情報のファイルも、デザインと一緒に配られます

メタ情報がまだ無いとき・接続文字列に誤りがあるときは、デザインチェックが案内を出します。

モジュールに書く値:

- モジュールの DbTable は `Lists` で付けた表名
- フィールドの DbColumn は SharePoint の列の**内部名** (表示名ではありません。日本語の名前で作った列は `_x62c5__x5f53_` のような名前になっています)

  <img src="Images/Admin/sharepoint-edit-column-internal-name.png" alt="SharePoint の列の編集の画面。アドレス バーの終わりに Field= がある" width="520">

  内部名は、SharePoint の画面で調べられます。リストの設定の列の一覧で列を押して開いた画面の、アドレス バーの終わりの `Field=` の後ろです (図の列は `Calc`。英語で出たときの画面)

- Id フィールドの DbColumn は `id` (行の ID。SharePoint が採番します)

### 列の種類

| SharePoint の列 | 見え方 | フィールド |
|---|---|---|
| 1 行テキスト・複数行テキスト (プレーン) | 文字 | TextField。複数行テキスト (プレーン) は、HTML の文字がそのまま保存されるので、Extras の RichTextField にも使えます |
| 複数行テキスト (書式つき) | 文字 (HTML)・読み取り専用 | TextField (表示だけ) |
| 数値・通貨 | 数値 | NumberField |
| はい / いいえ | 真偽 | BooleanField |
| 日付と時刻 (日付のみ) | 日付 | DateField |
| 日付と時刻 | 日時 (UTC) | DateTimeField (SaveAsUtc をオン。デザイナが既定でオンにします) |
| 選択肢 (1 つ) | 文字 | TextField か SelectField |
| 選択肢 (複数選択) | JSON の文字 (`["A","B"]`)・読み取り専用 | TextField (表示だけ) |
| 参照 (1 つ) | 列名 + `LookupId` の数値 (相手の行の ID) | LinkField か NumberField |
| ユーザー (1 人) | 列名 + `LookupId` の数値 (サイトの中の利用者の番号) | NumberField |
| 集計値 | 文字・読み取り専用 | TextField (表示だけ) |

- 行の ID `id` と版 `__spETag` がどの表にもあります (どちらも読み取り専用)
- 登録日時 `Created`・更新日時 `Modified`・登録者 `AuthorLookupId`・更新者 `EditorLookupId` など、SharePoint が決める列は読み取り専用です
- 隠し列、複数の参照・複数のユーザー、ハイパーリンク・画像・場所・管理されたメタデータの列は出てきません
- ユーザーの列の値は、サイトの中の利用者の番号です (名前・メールアドレスにはなりません)。書くときも同じ番号を入れます (メールアドレスからの変換はしません。サイトに居ない番号を入れても SharePoint は確かめません)

### ほかのリストとの関係

参照の列 (1 つ) は LinkField にできます。DbColumn に `列名LookupId`、検索先に相手のリストのモジュール、値に相手の Id を指定します。
相手のリストも同じデータソースの `Lists` に入れておきます。

親子 (親の詳細の中に子の一覧) は、子のリストの参照の列を使って、DB のテーブルと同じように ListField で作れます。

### 楽観ロック

OptimisticLockingField の DbColumn に `__spETag` を指定します (IncrementVersion はオフ)。読んだ後にほかの人・SharePoint の画面で行が変えられていると、保存がエラーになります。

## 動き

### 一覧・検索

モジュールの検索条件・並び・ページング・件数・集計は、DB のテーブルのモジュールと同じように使えます (LinkField 越しの項目・子の一覧の項目での検索も)。

ただし、SharePoint に渡して絞るのは次の 5 つだけです。

- 行の ID の一致 (詳細の表示・LinkField の表示名など。行が 2 つ以上なら、20 個ずつ 1 回の要求にまとめて読みます)
- **インデックス付きの列**のテキスト / 数値の一致 (ほかの条件と「かつ」でつながっているもの 1 つ)
- **インデックス付きの参照の列**の ID の一致 (親の行に属する子の行の一覧など。同じく 1 つ)
- 上の 2 つの「値のどれか」(同じ列の「または」。20 個まで。複数の親に属する子の行など)
- 上の一致が無いときの、**インデックス付きの数値 / 日付 / 日時の列** 1 つの範囲 (以上・以下・より大きい・より小さい。日付と日時は一致も。同じ列の「から〜まで」は 1 回で渡します)。
  数値の「より大きい・より小さい」は、境界と同じ値の行も SharePoint から受け取ってから、コネクターが落とします (その行も `MaxRows` に数えます。「0 より大きい」で 0 の行が多いリストなど)

それ以外の条件・並びは、リストの行を全部読んでからコネクターが絞り、並べ、ページを切ります。この読み出しは `MaxRows` 行までで、超えるとエラーになります。

- 行の多いリスト (数千行〜) では、絞り込みに使う列に SharePoint でインデックスを付け、その列の一致を既定の検索条件に入れてください。親子の一覧 (親の詳細に子の一覧を出す) では、子のリストの参照の列にインデックスを付けてください。インデックスを付けたらメタ情報を更新します
- 文字の比較: 等しいは大文字・小文字を区別し、部分一致は区別しません
- 空欄は、昇順で後に並びます

### 保存

- 作成・更新・削除は 1 行ずつ SharePoint に送られ、**トランザクションに入りません**。1 回の保存で複数の行を書いたとき、後の行で失敗しても先に書いた行は戻りません
- 作成で値を入れなかった列は、SharePoint の列の既定値になります
- **SharePoint で「必須」にした列も、このコネクターからの保存では空のまま保存できます** (SharePoint が必須を確かめるのは画面からの保存だけで、API からの保存では確かめません)。必須にしたい項目は、モジュールのフィールドを必須にしてください
- 更新は、行を読んでから、読んだときの版を付けて書きます。その間に行が変えられていたら書かれません
- 読み取り専用の列は書けません (作成のときは黙って送りません。更新の対象にするとエラーになります)
- 「日付のみ」の列は、サイトのタイムゾーン (`TimeZone`) のその日として読み書きします
- **`TimeZone` がサイトの地域の設定と違っていても、エラーになりません。日付が 1 日ずれることがあります。** SharePoint は「日付のみ」の値を、サイトのタイムゾーンのその日の 0 時の時刻で持っています。
  コネクターはその時刻を `TimeZone` の日付として読み、`TimeZone` のその日の 0 時の時刻を書くだけで、サイトの設定と合っているかは確かめません。
  - 例 (サイトが東京で `TimeZone=UTC`): SharePoint の画面で 12/10 の行が、アプリでは 12/9 と読めます
  - 例 (サイトが UTC で `TimeZone=Asia/Tokyo`): アプリで 12/10 と保存した行は、SharePoint には UTC の 12/9 15:00 の時刻で入り、サイトの日付では 12/9 に当たります
  - アプリで保存してアプリで読むだけなら同じ日付が戻るので、ずれに気づきにくいです。
    接続を書いたら、「日付のみ」の列に値のある行を 1 つ選び、SharePoint の画面の日付とアプリの画面の日付が同じことを確かめてください (アプリから保存した行でも確かめます)
  - 上の 2 つの例と「同じ日付が戻る」は、実装の動きからの説明です

### 使えないもの

- QueryField のモジュール・ExecuteSqlField (SQL は実行できません)
- 添付ファイル・ドキュメント ライブラリ

## エラー

コネクターの失敗は `M365Exception` で、`Kind` で種類が分かります。`StatusCode` に HTTP のステータス、`ErrorCode` に Microsoft Graph のエラーのコード、`RequestId` に Microsoft Graph の要求の ID が入ります。
シークレット・トークン・接続文字列はメッセージに入りません。

| Kind | 内容 |
|---|---|
| `Authentication` | サインインできない (テナント・クライアント ID・シークレット・証明書の誤り) |
| `Forbidden` | アプリの登録に許可が無い (サイトへの付与が無い・読み取りだけ) |
| `NotFound` | サイト・リスト・行が無い。表が接続文字列の `Lists` やメタ情報に無い |
| `InvalidRequest` | 入力・SharePoint の検証のエラー、`MaxRows` の超過 |
| `Conflict` | ほかの更新とぶつかった |
| `NotSupported` | 設定の誤り・コネクターが扱えない操作 |
| `ServiceUnavailable` | Microsoft 365 の側・通信の障害、要求の回数の上限。つながらず何も送られなかった書き込みもこれです |
| `WriteResultUnknown` | 書き込みを送ったが、実行されたかどうかが分からない (SharePoint の行を確かめてからやり直してください) |
| `Unknown` | 上のどれにも当たらない応答 |

読み出しは一時的な失敗 (混雑・障害・通信の失敗) を時間を置いて 3 回までやり直します。書き込みは、回数の上限で断られたとき (処理されていない) だけやり直します。

## 使う画面の URL

「1. Microsoft 365 の側の準備」で使う画面です。

- [Microsoft Entra 管理センター](https://entra.microsoft.com/): アプリの登録を作る・「証明書とシークレット」・「API のアクセス許可」(手順 1〜3)
- SharePoint のサイト (`https://<テナント>.sharepoint.com/sites/<サイト>`): リストの設定 (リストの ID・インデックス付きの列。手順 5・7)
- サイトの地域の設定 (`https://<テナント>.sharepoint.com/sites/<サイト>/_layouts/15/regionalsetng.aspx`): タイムゾーン (手順 6)
- [Graph エクスプローラー](https://developer.microsoft.com/graph/graph-explorer): 管理者が自分のアカウントで、サイトへの付与の要求を送るとき (手順 4。Microsoft の資料による方法です)
- [Microsoft 365 管理センター](https://admin.microsoft.com/): 上の手順では使いません。利用者・管理者の役割を確かめるときの入口です

## 確認の履歴

0.1.0 の主な動き (列の定義・読み出し・絞り込み・書き込み) を、検証用のテナント (開発者向けのサンドボックス 1 つ。サイトのタイムゾーンは東京) で確かめた記録です。画面の操作は、全体管理者のアカウントで行いました。
Microsoft Graph の応答の細部は [VerifiedBehavior.md](VerifiedBehavior.md) の 1〜8 章に、まだ確かめていないことの全体は [TODO.md](TODO.md) の 1 にあります。

| 日付 | 確かめたこと |
|---|---|
| 2026-12-09 | 実行用のアプリ (`Sites.Selected` とサイトへの `write` の付与) での読み書き。列の定義・行の値 (画面で入れた 15 行の値と一致)・絞り込み (`$filter`)・行の作成 / 更新 / 削除・版 (`If-Match`) |
| 2026-12-11 | コネクターを実物につないだ読み書き (自動テスト)。絞り込みを SharePoint に渡す道と、全部たどる道の結果が同じこと (参照の列の ID・数値の範囲・値のどれか)。5,100 行のリストの読み出し |
| 2026-12-11 | 実行用のアプリでは、リストを作れず、列の定義も変えられないこと (403)。Microsoft Graph が必須の列を確かめないこと。はい / いいえ の列の既定値 |
| 2026-12-11 | デザイナの、メニューからのメタ情報の更新とデザインチェック |
| 2026-12-14 | 証明書 (`ClientCertificateThumbprint`) での接続。付与が `read` だけのアプリでは書き込みが 403 になること。列の検証と一意の値で保存が断られること。ユーザーの列 (1 人) の書き込み |
| 2026-12-14 | リストごとに絞る許可 (`Lists.SelectedOperations.Selected`): 付与したリストの読み書きと、付与していないリストが例外にならず 0 行に見えること |
| 2026-12-15 | 複数行のプレーン テキストの列が、HTML の文字をそのまま保存すること。数値の `>`・`<` の絞り込みを、境界を含む形に広げて渡すようにした後の読み出し |
| 2026-12-16 | 公開した版のパッケージでの、自動テストの通し (実物のテナントを相手にした 33 件と、5,100 行のリストの 4 件) |

確かめていないこと:

- 東京以外のタイムゾーンのサイトでの、「日付のみ」の列の読み書きと絞り込み (夏時間のあるタイムゾーンを含む)。`TimeZone` がサイトの設定と違うときの例 (「動き」の「保存」) は、実装の動きからの説明です
- 全体管理者より狭い役割で、1 章の作業が足りるか
- 「サイトへの付与」と「段階ごとに確かめる」の PowerShell の例を、そのまま通しで流すこと (同じ要求を 1 つずつ送って確かめてあり、スクリプトは構文を確かめただけです。「段階ごとに確かめる」の 3 の列の定義は、確かめた要求より選ぶ項目を減らしてあります)
- 証明書を `LocalMachine\My` に入れた形 (確かめたのは `CurrentUser\My`) と、別のマシンで作った証明書を移す形
- リストごとの付与を取り消して、権限の継承に戻す操作
- 管理者が Graph エクスプローラーから付与する方法と、付与の一覧・取り消しの要求 (どちらも Microsoft の資料によるものです)
- 付与用のアプリのシークレットや登録を消した後も、サイトへの付与が残ること (検証用のテナントでは、付与用のアプリを消していません)
- シークレット・証明書の期限が切れたときと、管理者の同意が無いときの、エラーの種類
- 付与が `read` だけのアプリでコネクターをつないだときの、例外の種類 (Microsoft Graph に直接送ったときの 403 は確かめてあります)
