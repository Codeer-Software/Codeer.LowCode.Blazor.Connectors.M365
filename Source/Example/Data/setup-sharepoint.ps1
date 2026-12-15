#Requires -Version 7.0
<#
.SYNOPSIS
    SharePoint のサイトに、サンプルアプリ (Source/Example) 用の見本のリストとデータを作る。

.DESCRIPTION
    Microsoft Graph で、サイトに次のリストを作り、架空のデータを入れる。

      <接頭辞>Customers … 会社名 (Title)・業種 (Industry。選択肢)・電話番号 (Phone)・備考 (Memo。複数行)
      <接頭辞>Projects  … 案件名 (Title)・取引先 (Customer。Customers への参照・インデックス付き)・区分 (Category。選択肢)・状況 (Status。選択肢)・
                          金額 (Amount。数値)・受注日 (OrderDate。日付のみ)・確認済 (Confirmed。はい / いいえ)・メモ (Memo。複数行)・
                          連絡 (Discussion。複数行・プレーン テキスト。アプリのリッチテキストの欄が HTML の文字を入れる。メンションの通知を試す欄)

    同じ名前のリストが既にあれば作らずに、そのリストを使う (行が 1 つでもあれば、データも入れない)。リストを消すことはしない。
    既にある案件のリストに取引先・連絡の列が無ければ、列だけを足す (前の版のスクリプトで作ったリストは、もう一度実行すれば連絡の列が付く)。
    終わりに、接続文字列の Lists に書く値 (SampleCustomers:<ID>,SampleProjects:<ID>) を出す。

    リストを作るには、サイトにリストを作れる許可を持つアプリの登録が要る (例: Microsoft Graph のアプリケーションの許可 Sites.FullControl.All か Sites.Manage.All)。
    アプリの実行用の登録 (Sites.Selected とサイトへの write の付与) では、リストは作れない (403 accessDenied。2026-12-11 に実物で確認)。
    その登録しか無いときは、上の列のリストを SharePoint の画面で作る (Docs/Example.md)。

    クライアント シークレットは、環境変数 (既定 M365Setup__ClientSecret) にあればそれを使い、無ければ画面で聞く (表示しない・ファイルに書かない)。

.PARAMETER TenantId
    テナントの ID (GUID) かドメイン名。

.PARAMETER ClientId
    リストを作れる許可を持つアプリの登録のクライアント ID。

.PARAMETER SiteId
    Microsoft Graph のサイトの ID (contoso.sharepoint.com,<GUID>,<GUID>)。

.PARAMETER NamePrefix
    リストの名前の接頭辞 (既定 ClbSample)。

.PARAMETER ClientSecretVariable
    クライアント シークレットを入れてある環境変数の名前 (既定 M365Setup__ClientSecret)。
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $TenantId,
    [Parameter(Mandatory)] [string] $ClientId,
    [Parameter(Mandatory)] [string] $SiteId,
    [string] $NamePrefix = 'ClbSample',
    [string] $ClientSecretVariable = 'M365Setup__ClientSecret'
)

Set-StrictMode -Version 3.0
$ErrorActionPreference = 'Stop'

if ($NamePrefix -notmatch '^[A-Za-z][A-Za-z0-9]*$') { throw 'NamePrefix に使える文字は英数字だけです (英字で始める)。' }
if ($SiteId -notmatch '^[A-Za-z0-9.\-]+,[0-9a-fA-F\-]{36},[0-9a-fA-F\-]{36}$') { throw 'SiteId は contoso.sharepoint.com,<GUID>,<GUID> の形で書きます。' }

$secret = [Environment]::GetEnvironmentVariable($ClientSecretVariable)
if (-not $secret) { $secret = [System.Net.NetworkCredential]::new('', (Read-Host 'クライアント シークレット' -AsSecureString)).Password }
if (-not $secret) { throw 'クライアント シークレットがありません。' }

$tokenBody = @{ client_id = $ClientId; client_secret = $secret; scope = 'https://graph.microsoft.com/.default'; grant_type = 'client_credentials' }
$token = (Invoke-RestMethod -Method Post -Uri "https://login.microsoftonline.com/$([Uri]::EscapeDataString($TenantId))/oauth2/v2.0/token" -Body $tokenBody).access_token
$secret = $null

# Microsoft Graph を呼ぶ。成功しなければ、ステータスと Graph のエラーの文言で止まる (トークンは出さない)
function Invoke-Graph([string] $Method, [string] $Path, $Body) {
    $params = @{
        Method             = $Method
        Uri                = "https://graph.microsoft.com/v1.0/$Path"
        Headers            = @{ Authorization = "Bearer $token"; Accept = 'application/json' }
        SkipHttpErrorCheck = $true
    }
    if ($null -ne $Body) {
        $params.Body = [System.Text.Encoding]::UTF8.GetBytes(($Body | ConvertTo-Json -Depth 10))
        $params.ContentType = 'application/json'
    }
    for ($attempt = 0; ; $attempt++) {
        $response = Invoke-WebRequest @params
        if (($response.StatusCode -eq 429 -or $response.StatusCode -eq 503) -and $attempt -lt 5) { Start-Sleep -Seconds 5; continue }
        break
    }
    $json = if ($response.Content) { $response.Content | ConvertFrom-Json -AsHashtable } else { @{} }
    if ($response.StatusCode -ge 300) {
        $code = if ($json.ContainsKey('error')) { "$($json.error.code): $($json.error.message)" } else { '' }
        $hint = if ($response.StatusCode -eq 403) { ' (このアプリの登録には、サイトにリストを作る許可がありません。説明の「.DESCRIPTION」を見てください)' } else { '' }
        throw "$Method $($Path.Split('?')[0]) が失敗しました: HTTP $($response.StatusCode) $code$hint"
    }
    return $json
}

function Find-List([string] $DisplayName) {
    $lists = (Invoke-Graph GET "sites/$SiteId/lists?`$select=id,displayName&`$top=500" $null).value
    return $lists | Where-Object { $_.displayName -eq $DisplayName } | Select-Object -First 1
}

# リストを作る (同じ名前のリストがあれば、それを使う)。戻り値はリストの ID
function New-SampleList([string] $DisplayName, [array] $Columns) {
    $found = Find-List $DisplayName
    if ($found) {
        Write-Host "  $DisplayName : 既にあります (作りません)"
        return [string]$found.id
    }
    $created = Invoke-Graph POST "sites/$SiteId/lists" @{ displayName = $DisplayName; list = @{ template = 'genericList' }; columns = $Columns }
    Write-Host "  $DisplayName : 作りました"
    return [string]$created.id
}

function Get-RowCount([string] $ListId) {
    return @((Invoke-Graph GET "sites/$SiteId/lists/$ListId/items?`$select=id&`$top=1" $null).value).Count
}

function Add-Row([string] $ListId, [hashtable] $Fields) {
    return [string](Invoke-Graph POST "sites/$SiteId/lists/$ListId/items" @{ fields = $Fields }).id
}

function Choice([string[]] $Choices) { return @{ choices = $Choices; displayAs = 'dropDownMenu'; allowTextEntry = $false } }

# ---- サンプルデータ (架空) ----

$customers = @(
    @{ Title = '見本工業株式会社'; Industry = '製造'; Phone = '03-0000-0101'; Memo = '主要取引先' }
    @{ Title = '架空物流株式会社'; Industry = '物流'; Phone = '06-0000-0202' }
    @{ Title = 'サンプル食品株式会社'; Industry = '食品'; Phone = '052-000-0303'; Memo = '月末締め' }
    @{ Title = 'テスト建設株式会社'; Industry = '建設'; Phone = '092-000-0404' }
    @{ Title = '例示システムズ株式会社'; Industry = '情報通信'; Phone = '011-000-0505'; Memo = '紹介元: 見本工業' }
)

# Customer = $customers の添字
$projects = @(
    @{ Title = '生産管理システムの更新'; Customer = 0; Category = '追加'; Status = '受注'; Amount = 4800000; OrderDate = '2026-04-15'; Confirmed = $true; Memo = '第 1 期は 9 月まで' }
    @{ Title = '倉庫の在庫照会画面'; Customer = 1; Category = '新規'; Status = '受注'; Amount = 2350000; OrderDate = '2026-05-20'; Confirmed = $true }
    @{ Title = '配送ルートの見直し'; Customer = 1; Category = '新規'; Status = '提案中'; Amount = 1200000; Confirmed = $false; Memo = '見積を提出済み' }
    @{ Title = '店舗の売上集計'; Customer = 2; Category = '新規'; Status = '見込み'; Amount = 900000; Confirmed = $false }
    @{ Title = '原価計算の保守'; Customer = 2; Category = '保守'; Status = '受注'; Amount = 600000; OrderDate = '2026-06-01'; Confirmed = $true }
    @{ Title = '現場日報アプリ'; Customer = 3; Category = '新規'; Status = '提案中'; Amount = 3000000; Confirmed = $false; Memo = 'デモを 2 回実施' }
    @{ Title = '安全書類の電子化'; Customer = 3; Category = '追加'; Status = '失注'; Amount = 1500000; Confirmed = $true; Memo = '予算の都合で見送り' }
    @{ Title = '社内ポータルの改修'; Customer = 4; Category = '追加'; Status = '受注'; Amount = 2000000; OrderDate = '2026-07-10'; Confirmed = $false }
    @{ Title = '問い合わせ管理'; Customer = 4; Category = '新規'; Status = '見込み'; Amount = 1800000; Confirmed = $false }
    @{ Title = '設備点検の記録'; Customer = 0; Category = '新規'; Status = '提案中'; Amount = 2700000; Confirmed = $false }
    @{ Title = '年次保守 2026'; Customer = 0; Category = '保守'; Status = '受注'; Amount = 1000000; OrderDate = '2026-04-01'; Confirmed = $true }
    @{ Title = 'EDI 連携'; Customer = 2; Category = '追加'; Status = '見込み'; Amount = 2200000; Confirmed = $false; Memo = '取引先の仕様待ち' }
)

# ---- リストを作る ----

Write-Host 'リスト:'
$customersListId = New-SampleList "${NamePrefix}Customers" @(
    @{ name = 'Industry'; displayName = '業種'; choice = (Choice @('製造', '物流', '食品', '建設', '情報通信')) }
    @{ name = 'Phone'; displayName = '電話番号'; text = @{} }
    @{ name = 'Memo'; displayName = '備考'; text = @{ allowMultipleLines = $true; textType = 'plain' } }
)
$projectsListId = New-SampleList "${NamePrefix}Projects" @(
    @{ name = 'Category'; displayName = '区分'; choice = (Choice @('新規', '追加', '保守')) }
    @{ name = 'Status'; displayName = '状況'; choice = (Choice @('見込み', '提案中', '受注', '失注')) }
    @{ name = 'Amount'; displayName = '金額'; number = @{ decimalPlaces = 'none' } }
    @{ name = 'OrderDate'; displayName = '受注日'; dateTime = @{ format = 'dateOnly' } }
    # 既定値 (いいえ) を送るが、Microsoft Graph は列の作成の defaultValue を黙って捨てる (下の警告で、画面で付けてもらう)
    @{ name = 'Confirmed'; displayName = '確認済'; boolean = @{}; defaultValue = @{ value = '0' } }
    @{ name = 'Memo'; displayName = 'メモ'; text = @{ allowMultipleLines = $true; textType = 'plain' } }
)

# 取引先への参照の列 (相手のリストの ID が要るので、リストを作った後に足す)
$projectColumns = (Invoke-Graph GET "sites/$SiteId/lists/$projectsListId/columns?`$select=id,name,defaultValue" $null).value
# 確認済の列に既定値が付いたかを確かめる。Microsoft Graph では既定値を付けられなかった (2026-12-11 に実物で確認。PATCH columns/{id} でも、
# POST columns の作成でも、defaultValue はエラーにならずに捨てられる)。付いていなければ画面で付けてもらう
$confirmed = $projectColumns | Where-Object { $_.name -eq 'Confirmed' } | Select-Object -First 1
if ($confirmed -and -not $confirmed['defaultValue']) {
    Write-Warning "${NamePrefix}Projects の「確認済」の列に既定値がありません。SharePoint の画面で、列の設定 > 編集 から既定値を「いいえ」にして保存してください (無いと、値を入れずに作った行が「値なし」になります)。"
}
if (-not ($projectColumns | Where-Object { $_.name -eq 'Customer' })) {
    Invoke-Graph POST "sites/$SiteId/lists/$projectsListId/columns" @{
        name = 'Customer'; displayName = '取引先'; indexed = $true
        lookup = @{ listId = $customersListId; columnName = 'Title' }
    } | Out-Null
    Write-Host "  ${NamePrefix}Projects : 取引先への参照の列を足しました"
}
# 連絡の列 (アプリのリッチテキストの欄。HTML の文字をそのまま入れるので、書式つきではなくプレーン テキストの複数行にする)。
# 前の版のスクリプトで作ったリストにも足せるように、リストの作成とは別に足す
if (-not ($projectColumns | Where-Object { $_.name -eq 'Discussion' })) {
    Invoke-Graph POST "sites/$SiteId/lists/$projectsListId/columns" @{
        name = 'Discussion'; displayName = '連絡'
        text = @{ allowMultipleLines = $true; textType = 'plain' }
    } | Out-Null
    Write-Host "  ${NamePrefix}Projects : 連絡の列を足しました"
}

# ---- データを入れる ----

Write-Host 'データ:'
if ((Get-RowCount $customersListId) -ne 0 -or (Get-RowCount $projectsListId) -ne 0) {
    Write-Host '  リストに行があるので、入れません。'
}
else {
    $customerIds = @($customers | ForEach-Object { Add-Row $customersListId $_ })
    Write-Host "  取引先: $($customerIds.Count) 件"
    $count = 0
    foreach ($project in $projects) {
        $fields = @{}
        foreach ($key in $project.Keys) { if ($key -ne 'Customer') { $fields[$key] = $project[$key] } }
        # 参照の列は「列の内部名 + LookupId」に相手の行の ID (数値) を書く
        $fields['CustomerLookupId'] = [int]$customerIds[$project.Customer]
        Add-Row $projectsListId $fields | Out-Null
        $count++
    }
    Write-Host "  案件: $count 件"
}

Write-Host ''
Write-Host '接続文字列の Lists に書く値:'
Write-Output "Lists=SampleCustomers:$customersListId,SampleProjects:$projectsListId"
