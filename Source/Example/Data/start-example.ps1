#Requires -Version 7.0
<#
.SYNOPSIS
    サンプルアプリ (Source/Example) を起動する。

.DESCRIPTION
    SharePoint の接続文字列は環境変数でアプリに渡す (appsettings には書かない)。
    デザイナの設定 (Design/designer.settings.Development.json) があれば、その ConnectionStrings:SharePoint を使う (メタ情報を取ったときと同じ接続)。
    無ければ、環境変数 ConnectionStrings__SharePoint を使う。接続文字列は表示しない。

    メンションの通知を Teams に送るとき (Docs/Example.md の「メンションの通知を Teams に送る」) は、通知を送るアプリの登録と Teams アプリを、
    環境変数 M365Teams__TenantId・M365Teams__ClientId・M365Teams__ClientSecret (か M365Teams__ClientCertificateThumbprint)・M365Teams__TeamsAppId で渡す。
    無ければ、通知は送らない (ほかの動きは変わらない)。値は表示しない。

    先に Docs/Example.md の手順 (見本のリスト・デザイナの設定・DB・デプロイ) を済ませておく。止めるときは Ctrl+C。

    リポジトリを取り直した後の最初の起動では、差分なしでビルドし直す (前のビルドの中間ファイルが残ったまま差分ビルドをすると、
    ブラウザが読む .wasm が 404 になることがあるため)。ビルドしたコミットを LowCodeApp.Server/obj に覚えておき、変わっていたらビルドし直す。

.PARAMETER Port
    アプリのポート (既定 5085)。

.PARAMETER Rebuild
    差分なしでビルドし直してから起動する (画面が真っ白・.wasm が 404 のとき)。

.PARAMETER TeamsTab
    Teams の個人用タブの中 (iframe) に出せる形で起動する: https://localhost:<HttpsPort> で動かし、TeamsTab:Enabled を有効にする
    (Cookie が SameSite=None; Secure になり、iframe の親を Teams に絞るヘッダーが付く。Docs/Example.md の「Teams のタブの中に出す」)。
    開発用の証明書が信頼されていること (dotnet dev-certs https --trust) が要る。

.PARAMETER HttpsPort
    -TeamsTab のときのポート (既定 7137)。Teams アプリのマニフェストの contentUrl・validDomains と合わせる。
#>
[CmdletBinding()]
param(
    [int] $Port = 5085,
    [switch] $Rebuild,
    [switch] $TeamsTab,
    [int] $HttpsPort = 7137
)

Set-StrictMode -Version 3.0
$ErrorActionPreference = 'Stop'

$exampleDirectory = Split-Path -Parent $PSScriptRoot
$settingsPath = Join-Path $exampleDirectory 'Design/designer.settings.Development.json'

if (Test-Path $settingsPath) {
    $connectionString = [string](Get-Content -Raw $settingsPath | ConvertFrom-Json -AsHashtable).ConnectionStrings.SharePoint
    if (-not $connectionString) { throw "デザイナの設定に ConnectionStrings:SharePoint がありません: $settingsPath" }
    $env:ConnectionStrings__SharePoint = $connectionString
}
elseif (-not $env:ConnectionStrings__SharePoint) {
    throw "デザイナの設定が無く、環境変数 ConnectionStrings__SharePoint もありません: $settingsPath"
}

$env:ASPNETCORE_ENVIRONMENT = 'Development'
if ($TeamsTab) {
    & dotnet dev-certs https --check --trust | Out-Null
    if ($LASTEXITCODE -ne 0) { throw '開発用の HTTPS の証明書が信頼されていません。dotnet dev-certs https --trust を実行してから、やり直してください。' }
    $env:TeamsTab__Enabled = 'true'
    $appUrl = "https://localhost:$HttpsPort"
}
else {
    Remove-Item Env:TeamsTab__Enabled -ErrorAction Ignore
    $appUrl = "http://localhost:$Port"
}
$env:ASPNETCORE_URLS = $appUrl

Write-Host "アプリ: $appUrl/  (admin / admin でログイン)"
if ($TeamsTab) { Write-Host "Teams のタブの入口: $appUrl/teams-tab.html" }
$teamsNotice = if ($env:M365Teams__ClientId) { '送る (環境変数 M365Teams__* の設定を使う)' } else { '送らない (環境変数 M365Teams__ClientId が無い)' }
Write-Host "メンションの通知 (Teams): $teamsNotice"
$serverProject = Join-Path $exampleDirectory 'LowCodeApp.Server'
$stampPath = Join-Path $serverProject 'obj/demo-build-commit.txt'
$commit = (& git -C $exampleDirectory rev-parse HEAD 2>$null)
if ($LASTEXITCODE -ne 0) { $commit = '' }
$builtCommit = if (Test-Path $stampPath) { (Get-Content -Raw $stampPath).Trim() } else { '' }
if ($Rebuild -or ($commit -and $commit -ne $builtCommit)) {
    Write-Host 'ビルドし直します (リポジトリを取り直した後の最初の起動・数分かかります)。'
    & dotnet build $serverProject --no-incremental -v quiet --nologo
    if ($LASTEXITCODE -ne 0) { throw 'ビルドに失敗しました。前に起動したアプリが動いていれば、止めてからもう一度実行してください。' }
    if ($commit) { Set-Content -Path $stampPath -Value $commit -NoNewline }
}

& dotnet run --project $serverProject --no-launch-profile
exit $LASTEXITCODE
