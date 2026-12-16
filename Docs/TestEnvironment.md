# テスト環境 (実物の Microsoft 365) の作り方

実物の Microsoft 365 のテナントに、このコネクターを確かめるための環境を一から作る手順です。
範囲は「検証用のテナント・アプリの登録・検証用のサイトとリスト・Teams の準備を作り、[M365-REQ-01.md](M365-REQ-01.md) の実測と、実物を相手にしたテスト (`Live/`) の相手にできる状態にする」までです。
実測そのものの進め方は [M365-REQ-01.md](M365-REQ-01.md) の「実測の準備と記録方法」と検証キット (`M365-REQ-01-検証キット.zip`) にあります。

この文書は Claude Code が読んで、担当者と会話しながら進めるためのものです。人が読んで手で進めることもできます。

## Claude Code の進め方

- 最初に、どこまで済んでいるかを担当者に聞きます。済んだ手順は「確かめ方」だけを実行して、通れば次へ進みます
- 手順は上から順に進めます。各手順の「確かめ方」が通ってから次へ進みます。通らなければ先へ進まず、6 章「つまずく所」を見て担当者と相談します
- 画面の操作は担当者がします。画面の項目名・場所が文書と違う、または分からないときは、担当者に見えているものを聞いて合わせます。推測で設定を進めません
- 秘密 (クライアント シークレット・証明書の秘密鍵・アクセス トークン・接続文字列の全体) は、担当者に聞かず、会話に貼らせず、表示しません。秘密を含む環境変数の値を出力するコマンド (`echo $env:...`・`Get-ChildItem env:`・`set` など) を使いません
- テナント名・ID・利用者名の実物は、リポジトリのファイル・コミット・ログに書きません。書いてよいのはリポジトリの外の設定ファイル (4 章) だけです
- 書き込みの要求は、この手順で作った検証用のサイトにだけ送ります
- この手順で分かった Microsoft Graph の挙動 (前提と違った所) は、担当者に伝えてから [VerifiedBehavior.md](VerifiedBehavior.md) の当てはまる章に REQ-01 の番号を添えて書きます ([TODO.md](TODO.md) の 1 にあった項目なら、そこから消します)

## 1. この環境でできるようになること

| できること | 内容 | いつ |
|---|---|---|
| REQ-01 の実測 | 検証キットの `M365-REQ-01.http` の要求を 1 つずつ送り、公開資料だけで答えた項目 (「確認できず」「条件による」) を実物で確かめる | この環境ができたらすぐ |
| 実物を相手にしたテスト (`Live/`) | 環境変数 (4 章) があれば、検証用のリスト (3.7) に行を入れて読み書きを確かめ、最後に消す。無い環境では飛ばされる。流し方は「ここまで済んだら」 | この環境ができたらすぐ (2026-12-11 に 25 件成功) |
| Example の実物接続 | サンプルのアプリに組み込み、デザイナのメニュー Tools > SharePoint のメタ情報を更新 からモジュールを作って動かす | `Live/` の後 |

環境が無くても動くもの: 偽物の Microsoft Graph (`Harness/FakeGraph`) を相手にした自動テスト 107 件と、ビルド。
偽物が確かめているのは「送る要求の形」と「エラーの扱い」だけで、偽物の応答の形は公開資料の読みで作ったものです。実物がどう答えるかは、この環境で初めて分かります。

## 2. 要るもの

### テナント

- SharePoint Online と Teams が使えるテナント。**業務のデータのあるテナント・サイトは使いません**
- Microsoft 365 開発者プログラムのサンドボックスは、資格のある会員だけが使えます。無ければ検証用の契約を使います (一般の企業の契約があるだけでは開発用のテナントは付きません。REQ-01 の「実測の準備」1)。
  サンドボックスの作り方と、この手順のどこまで済んだかは [Details/TestTenantSetup.md](Details/TestTenantSetup.md)
- ライセンス: 管理者と利用者が SharePoint Online と Teams を使えるもの。どの製品 (プラン) にするかはリポジトリでは決めていないので、担当者が契約で確かめます

### 人

| 人 | 役目 |
|---|---|
| 管理者 1 人 | アプリの登録・管理者の同意・サイトとリストの作成・Teams アプリを上げる。要る管理者の役割 (ロール) は担当者に確かめてもらいます |
| 利用者 A | Teams の通知の宛先。Teams アプリを自分で入れる (リソース固有の同意をする本人)。リストのユーザーの列の値 |
| 利用者 B | リストのユーザーの列 (複数) の 2 人目の値。Teams アプリを入れない宛先の対照 |
| ゲスト (任意) | REQ-01 の 60 (ゲストへの通知) を確かめるときだけ |

### 担当者の PC

- PowerShell 7 (4 章のひな形が使う)・.NET 8 SDK・Visual Studio 2022 ([Handover.md](Handover.md) の「準備」)
- VS Code と拡張機能 REST Client (検証キットの `.http` を送るため)
- Claude Code は、4 章のスクリプトを実行した PowerShell から起動します (環境変数を受け継ぐため)

### 担当者が先に決めること

| 決めること | 例・既定 |
|---|---|
| 使うテナント | 検証専用のもの |
| 検証用のサイトの名前 | `ClbTest` (検証キットの `@sitePath` が `sites/ClbTest`) |
| 資格情報の種類 | まずクライアント シークレット。証明書は REQ-01 の 43 を確かめるときに足す (3.10) |
| 利用者 A・B に誰を使うか | 検証用に作った利用者 |
| Teams のタブのページを置く場所 | 通知のクリックで開くページの HTTPS のホスト。無ければ、クリックの確認は後回し (3.9) |
| 実測の生の記録を置く場所 | リポジトリの外のフォルダ |

## 3. 構築の手順

アプリの登録は、役目ごとに分けて 3 つ作ります。SharePoint と Teams の設定は独立させます (REQ-01 の「実装への反映順」4)。

| アプリの登録 (名前の例) | 使い道 | Microsoft Graph の許可 |
|---|---|---|
| 実行用 `CLB M365 Test` | コネクター・`Live/` のテスト・検証キットの `clbToken` | `Sites.Selected` (アプリケーションの許可) + 検証用のサイトへの `write` の付与 |
| 付与用 `CLB M365 Grant` | 実行用のアプリにサイトを付与する・サイトの ID を調べる (検証キットの `adminToken`)。構築の後は使わない | `Sites.FullControl.All` (アプリケーションの許可) |
| 通知用 `CLB M365 Teams Test` | Teams の通知 (`TeamsNotifier`・検証キットの `teamsToken`) | API の許可は付けない。Teams アプリのマニフェストの `TeamsActivity.Send.User` (リソース固有の同意) で送る |

- 実行用のアプリに、付与のための広い許可を持たせません。正負の試験 (付与したサイトは通り、付与していないものは断られる) が成り立たなくなるためです (REQ-01 の 44)
- 付与用に `Sites.FullControl.All` を使うのは REQ-01 の 45 の回答によるもので、実物では確かめていません。付与ができなければ 6 章を見ます
- 通知用を `TeamsActivity.Send.User` だけにするのは、REQ-01 が「Teams は個人のリソース固有の同意を先に試す」としているためです。テナント全体の `TeamsActivity.Send` は対照として後で足します (3.10)

### 3.1 リポジトリの状態を確かめる

- **担当者に聞くこと**: どこまで済んでいるか (テナント・アプリの登録・サイト・リスト・Teams アプリ)
- **担当者が画面でやること**: なし
- **Claude Code がやること**: `git status` と `git log -5` を見て、未コミットの変更があれば担当者に伝える (触らない)。偽物のテストを流す ([CLAUDE.md](../CLAUDE.md) の「ビルド・テスト」)
- **確かめ方**: 偽物のテストが全部成功する

### 3.2 テナントと利用者

- **担当者に聞くこと**: 使うテナント (業務のデータが無いこと)、利用者 A・B は作ってあるか、ライセンスを割り当ててあるか
- **担当者が画面でやること**: 利用者 A・B を作り、SharePoint Online と Teams を使えるライセンスを割り当てる。テナントの ID (GUID) とテナントのドメイン名を控える (控えた値は 4 章のファイルにだけ書く)
- **Claude Code がやること**: 4 章のひな形のファイルをリポジトリの外に作り、担当者から聞いたテナントの ID (秘密ではない) を書く
- **確かめ方**: 利用者 A が Teams と SharePoint に入れることを、担当者に画面で確かめてもらう (この段階では Microsoft Graph で確かめる手段がまだ無い)

### 3.3 検証用のサイト

- **担当者に聞くこと**: サイトの名前 (既定 `ClbTest`)
- **担当者が画面でやること**:
  1. SharePoint で新しいサイトを作る (サイトの種類・作る画面は、担当者に見えているものに合わせる)
  2. サイトの設定 > 地域の設定 で、タイムゾーンを (UTC+09:00) 大阪、札幌、東京 にする (REQ-01 の「実測の準備」2)
  3. 利用者 A・B をサイトのメンバーに足す (リストのユーザーの列で選べるようにするため。ユーザーの列の値はサイトの中の利用者の番号)
- **Claude Code がやること**: 4 章のファイルに `TimeZone = 'Asia/Tokyo'` が入っていることを確かめる。サイトの ID は 3.5 で調べる
- **確かめ方**: 担当者がサイトの URL (`https://contoso.sharepoint.com/sites/ClbTest` の形) を開ける。Microsoft Graph での確認は 3.5

### 3.4 アプリの登録と資格情報

- **担当者に聞くこと**: 3 つの登録の名前、資格情報はシークレットでよいか
- **担当者が画面でやること**:
  1. Microsoft Entra 管理センターの「アプリの登録」で、3 章の表の 3 つを登録する
  2. それぞれに「クライアント シークレット」を作る。**値は担当者だけが控え、会話・ファイルに貼らない**
  3. それぞれのアプリケーション (クライアント) ID を控える (秘密ではない)
- **Claude Code がやること**: 担当者から聞いた 3 つのクライアント ID を 4 章のファイルに書く。担当者に、4 章の `Set-M365TestEnvironment -Grant` を PowerShell で実行し、そこから Claude Code を起動し直してもらう
- **確かめ方**: 3 つのアプリでトークンが取れる (取れなければ例外になる。トークンは表示しない)

  ```powershell
  . "$HOME\.clb-m365-test\M365Test.ps1"; foreach ($as in 'Runtime','Grant','Teams') { $null = Get-M365Token $as; "$as : トークンを取得できた" }
  ```

  ここで通るのはサインインまでです。許可が要る要求は次の手順から通ります

### 3.5 アクセス許可・管理者の同意・サイトの付与

- **担当者に聞くこと**: なし (3 章の表のとおりに付ける)
- **担当者が画面でやること**:
  1. 実行用のアプリの「API のアクセス許可」に、Microsoft Graph の**アプリケーションの許可** `Sites.Selected` を足し、管理者の同意をする
  2. 付与用のアプリに、Microsoft Graph のアプリケーションの許可 `Sites.FullControl.All` を足し、管理者の同意をする
  3. 通知用のアプリには許可を足さない
  4. 画面の項目名が違うときは、担当者に見えているものを聞いて合わせる
- **Claude Code がやること**:
  1. 付与用のアプリでサイトの ID を調べる (REQ-01 の 46。検証キットの「E46 パスでサイト解決」と同じ要求)。応答の `id` (`contoso.sharepoint.com,<GUID>,<GUID>` の形) を 4 章のファイルの `SiteId` に書く

     ```powershell
     . "$HOME\.clb-m365-test\M365Test.ps1"; Invoke-M365Graph Grant GET 'sites/<ホスト名 (contoso.sharepoint.com の形)>:/sites/ClbTest'
     ```

  2. 付与用のアプリで、実行用のアプリにサイトへの `write` を付与する (REQ-01 の 44 の本文。検証キットの「E44 サイト write 付与」。`id` は実行用のアプリのクライアント ID)

     ```powershell
     . "$HOME\.clb-m365-test\M365Test.ps1"; Invoke-M365Graph Grant POST "sites/$($M365Test.SiteId)/permissions" (@{ roles = @('write'); grantedToIdentities = @(@{ application = @{ id = $M365Test.RuntimeClientId; displayName = 'CLB M365 Test' } }) } | ConvertTo-Json -Depth 5)
     ```

- **確かめ方**: 実行用のアプリで、サイトのリストの一覧が 200 で返る (REQ-01 の 47。検証キットの「E47 リスト ID 照合」)

  ```powershell
  . "$HOME\.clb-m365-test\M365Test.ps1"; Invoke-M365Graph Runtime GET "sites/$($M365Test.SiteId)/lists?`$select=id,name,displayName"
  ```

  `Sites.Selected` でこの要求が通るかは実物で確かめていません (REQ-01 の 44・47)。通らなければ、それ自体が実測の結果です。記録して担当者と相談します (6 章)

### 3.6 REQ-01 の実測用のリスト

[M365-REQ-01.md](M365-REQ-01.md) の「実測の準備と記録方法」2〜4 と、[M365-ResearchRequest.md](M365-ResearchRequest.md) の「実測用のリスト」のとおりに作ります。

- **担当者に聞くこと**: Title を必須にするか、入れる行の値 (下の表で足りるか)。
  新しく作った空のリスト (Blank list) の Title は、既定で必須ではありませんでした (2026-12-08。リストの設定の Title の「Require that this column contains information」が No、列の定義の `required` も false)
- **担当者が画面でやること**:
  1. リスト `ClbTestParent` を作り、行「親A」「親B」を入れる
  2. リスト `ClbTest` を作り、下の表の列を足す。**列は表の英字の名前で作る** (日本語の名前で作ると内部名が `_x62c5__x5f53_` のような形になる。[SharePoint.md](SharePoint.md))。日本語の列だけは表示名「担当部署」で作る
  3. Code・Area・Parent にインデックスを付ける (リストの設定のインデックス付きの列。画面の場所は担当者に見えているものに合わせる)
  4. 下の「行」の表の行を、**画面で**入れる (REQ-01 は画面の値と API の値を比べるので、画面で入れた行を基準にする)
- **Claude Code がやること**: 列と行の表を担当者に示す。リストの ID は 3.5 の確かめ方の要求 (リストの一覧) で調べて、4 章のファイルの `Lists` に `ClbTest:<GUID>,ClbTestParent:<GUID>` の形で書く。親A・親B の行の ID と、利用者 A・B のユーザーの列の値 (行を読んで分かる `OwnerLookupId` など) を、検証キットの写し (5 章) の `@parentId`・`@memberId` に書く
- **確かめ方**: 実行用のアプリで、コネクターと同じ列の定義の要求 (検証キットの「A01c」) を送り、下の表の列が全部あって `name` が表の内部名と一致し、Code・Area・Parent の `indexed` が true であること

  ```powershell
  . "$HOME\.clb-m365-test\M365Test.ps1"; Invoke-M365Graph Runtime GET "sites/$($M365Test.SiteId)/lists/$($M365Test.ListIds.ClbTest)/columns?`$select=id,name,displayName,hidden,readOnly,required,indexed,text,number,currency,boolean,dateTime,choice,lookup,personOrGroup,calculated"
  ```

#### 列 (`ClbTest`)

「コネクターでの扱い」は、いまのコードが列の定義をどう読むか ([CLAUDE.md](../CLAUDE.md) の「表と列」) です。実物で確かめた結果ではありません。

| 内部名 | 種類 (画面) | 設定 | コネクターでの扱い |
|---|---|---|---|
| Title | 1 行テキスト (既定の列) | | String |
| Code | 1 行テキスト | **インデックス** | String (`$filter` の一致に使う) |
| Memo | 複数行テキスト | プレーン テキスト | String |
| Rich | 複数行テキスト | 書式つき | String・読み取り専用 |
| Amount | 数値 | 小数 2 桁 | Number |
| Area | 数値 | **インデックス** | Number (`$filter` の一致に使う) |
| Price | 通貨 | | Number |
| Active | はい / いいえ | | Bool |
| Due | 日付と時刻 | 日付のみ | Date (`TimeZone` が要る) |
| ContactAt | 日付と時刻 | 日付と時刻 | DateTime (UTC) |
| Rank | 選択肢 | ドロップダウン・選択肢 A / B | String |
| Tags | 選択肢 | 複数選択 (チェック ボックス)・選択肢 A / B | Json・読み取り専用 |
| Parent | 参照 | `ClbTestParent` の Title・**インデックス** | `ParentLookupId` (Number) |
| Parents | 参照 | 複数の値 | 入れない (複数の参照) |
| Owner | ユーザー | 1 人 | `OwnerLookupId` (Number)・読み取り専用 |
| Members | ユーザー | 複数 | 入れない (複数のユーザー) |
| Calc | 集計値 | 式 `=[Amount]*2`・結果は数値 | String・読み取り専用 |
| Link | ハイパーリンク | | 入れない (ファセットが返らない列) |
| (表示名「担当部署」) | 1 行テキスト | 日本語の名前で作る | 内部名が `^[A-Za-z_][A-Za-z0-9_]*$` に合えば String |

`id`・`__spETag` という名前の列は作りません (その名前の列があるリストはコネクターが使えない)。

#### 行 (`ClbTest`)

| 行 | 内容 |
|---|---|
| 全部の列に値 | Parent = 親A、Owner = 利用者 A、Members = 利用者 A・B、Tags = A と B |
| 入力を全部省く | Title が必須なら Title だけ。必須と既定値の設定を記録する (システムの値・はい / いいえ の既定値・集計値は残り得る) |
| 日本語と記号 | Title・Code・Memo に日本語と `'` `&` `#` `%` |
| 親子 | 親A の子 2 行・親B の子 1 行・親なし 1 行 (上の行と兼ねてよい) |
| 照合の対照 | Code が `A`・`a`・`Ａ`・`か`・`カ`・`ｶ` の 6 行 (REQ-01 の 33) |
| 日付の境界 | Due・ContactAt が日付の変わり目の前後 (REQ-01 の 14・37) |
| 同じ値 | Area が同じ値の行を 2 行以上 (REQ-01 の 39) |

実際に入れた 15 行の値は [Details/ClbTestRows.md](Details/ClbTestRows.md) にあります。

#### 試験ごとに足すもの (REQ-01 の「実測の準備」4)

その試験をするときにだけ足し、一度に有効にしません (互いの試験を妨げるため)。

| 列 | 内容 | 試験 |
|---|---|---|
| NoIndex | 1 行テキスト・インデックスなし | 32・36 |
| ParentNoIndex | `ClbTestParent` への参照・インデックスなし | 35 |
| Req | 1 行テキスト・必須・既定値なし | 27 |
| QtyCheck | 数値・列の検証 `>=0` | 28 |
| ListCheck | リストの検証 `>=0` | 28 |
| UniqueCode | 1 行テキスト・一意の値 (別の行に同じ値 `EXISTS`) | 28 |

ラジオ ボタンの選択肢・画像 / 場所 / 管理されたメタデータの列・参照 13 本・日時のインデックス・値を入力できる選択肢・5,000 行を超えるリストは、同じスキーマの複製に足します (5,000 行を超える走査と同時の更新は専用の複製で)。

### 3.7 実物を相手にしたテスト (`Live/`) 用のリスト

偽物のテストのリスト (`Harness/TestDesign` の Customers / Orders / Many) と同じ形のリストを、同じサイトに作ります。
`Live/` のテストは、偽物のテストと同じモジュールのデザインで実物を読み書きできるようにするためです。

- **担当者に聞くこと**: なし
- **担当者が画面でやること**: 下の 3 つのリストを作る (列は英字の名前で作る)。インデックスを付ける。行は入れない
- **Claude Code がやること**: リストの ID を 3.5 の確かめ方の要求で調べて、4 章のファイルの `Lists` に `Customers:<GUID>,Orders:<GUID>,Many:<GUID>` を足す
- **確かめ方**: 3.6 と同じ列の定義の要求を 3 つのリストに送り、下の表の列が全部あって `name` が一致し、インデックスの列の `indexed` が true であること

行は `Live/` のテストが自分で入れて、終わったら消す形にします (Pleasanter 版の `Live/LiveFixture` は準備で行を入れ、後片付けで消す。Many は 205 行)。
Pleasanter 版はリストに当たるサイトもテストが作りますが、このリポジトリでは Microsoft Graph でリストを作る要求を確かめていないので、リストは画面で作っておきます。

| リスト | 内部名 | 種類 (画面) | 設定 |
|---|---|---|---|
| Customers | Title | 1 行テキスト (既定の列) | **インデックス** |
| | Code | 1 行テキスト | **インデックス** |
| | Rank | 選択肢 | ドロップダウン・選択肢 A / B / C |
| | Credit | 数値 | |
| | Area | 数値 | **インデックス** |
| | Since | 日付と時刻 | 日付のみ・**インデックス** |
| | LastContact | 日付と時刻 | 日付と時刻・**インデックス** |
| | Active | はい / いいえ | |
| | Memo | 複数行テキスト | プレーン テキスト |
| | Tags | 選択肢 | 複数選択 (チェック ボックス)・選択肢 x / y |
| | Rich | 複数行テキスト | 書式つき |
| | Members | ユーザー | 複数 |
| | Calc | 集計値 | 結果は数値 (例 `=[Credit]*2`) |
| | Site | ハイパーリンク | |
| Orders | Title | 1 行テキスト (既定の列) | **インデックス** |
| | Customer | 参照 | `Customers` の Title・**インデックス** |
| | Related | 参照 | `Customers` の Title・複数の値 |
| | Amount | 数値 | |
| | OrderDate | 日付と時刻 | 日付のみ |
| Many | Title | 1 行テキスト (既定の列) | |
| | No | 数値 | |

- Customers の Author (登録者)・Modified (更新日時)・LinkTitle は、リストに最初からある列です (作らない)
- 列を作った後からインデックスを付けるときは、リストの歯車 > リストの設定 > インデックス付きの列 > 新しいインデックスの作成 で、プライマリ列にその列を選びます
  (Since・LastContact は 2026-12-11 にこの手順で足しました。実行用のアプリからは付けられません: 列の定義の変更は 403)
- 偽物の Customers にある隠し列 `Secret` は作りません (隠し列の扱いは、リストに最初からある隠し列で確かめられる)

### 3.8 接続文字列を仕上げてコネクターの要求で確かめる

- **担当者に聞くこと**: なし
- **担当者が画面でやること**: 4 章のファイルを書き換えたので、`Set-M365TestEnvironment` を実行し直し、そこから Claude Code を起動し直す
- **Claude Code がやること**: 4 章のファイルの `SiteId`・`Lists`・`TimeZone` が埋まっていることを確かめる (秘密ではない値だけを見る)。接続文字列の中身は表示しない
- **確かめ方**: 実行用のアプリで、コネクターの読み出しと同じ要求 (`items?$expand=fields`。検証キットの「B10a」) が `ClbTest` に対して 200 で返り、3.6 で入れた行が返る

  ```powershell
  . "$HOME\.clb-m365-test\M365Test.ps1"; Invoke-M365Graph Runtime GET "sites/$($M365Test.SiteId)/lists/$($M365Test.ListIds.ClbTest)/items?`$expand=fields"
  ```

ここまでで、SharePoint の側は REQ-01 の実測と `Live/` のテストの相手にできます。

### 3.9 Teams の通知の準備

[Teams.md](Teams.md) の 1・2 と、REQ-01 の 51〜56 によります。

- **担当者に聞くこと**:
  - Teams アプリを組織のアプリとして上げるか、自分の Teams に直接上げる (カスタム アップロード) か。通知のリンクに書く ID (`TeamsAppId`) がこれで変わります
  - 通知のクリックで開くタブのページを置く HTTPS のホスト名
  - テナントの設定で、組織のアプリ・カスタム アップロードが許されているか (担当者に Teams 管理センターで確かめてもらう)
- **担当者が画面でやること**:
  1. 通知用のアプリの登録に、アプリケーション ID の URI を設定する (マニフェストの `webApplicationInfo.resource` に書く値。REQ-01 の 54 は「Entra のアプリで構成した Application ID URI」としている。設定する画面の場所は担当者に確かめてもらう)
  2. Claude Code が作った zip を、Teams 管理センターから組織のアプリとして上げる (またはカスタム アップロード)
  3. 組織のアプリとして上げたなら、Teams 管理センターのアプリの管理でそのアプリを開き、「アプリ ID」(組織のカタログの ID) を控える。**マニフェストの `id` とは別の値です**
  4. 利用者 A が自分の Teams でそのアプリを入れる (リソース固有の同意は、利用者がアプリを入れるときに付く)。利用者 B は入れない (対照)
  5. 利用者 A のオブジェクト ID を控える (Entra 管理センターのユーザー。検証キットの `@recipient` に書く)

  画面の場所 (2026-12-09 のサンドボックス):
  - アプリケーション ID の URI: Entra 管理センターのアプリの登録 > 通知用のアプリ > API の公開
  - テナントの設定: Teams 管理センターの Teams アプリ > アプリの管理 > 「アクション」の中の「組織全体のアプリ設定」
  - zip を上げる: 同じ「アプリの管理」の「アクション」> 新しいアプリのアップロード
  - 利用者が入れる: Teams (Web 版) の アプリ > 「ストア」>「組織向けに開発」
- **Claude Code がやること**:
  1. [TeamsApp/manifest.template.json](TeamsApp/manifest.template.json) を**リポジトリの外** (`$HOME\.clb-m365-test\TeamsApp\`) に写し、`<...>` を埋める。`id` は新しく作った GUID (`[guid]::NewGuid()`)、`webApplicationInfo.id` は通知用のアプリのクライアント ID (`id` とは別の値)、`staticTabs[].entityId` は `app` のまま、`contentUrl`・`validDomains` は担当者から聞いたホスト。`{actor}` は使わない (Teams の予約。`{senderName}` のまま)
     - タブのページを置くホストがまだ無いときは、仮のホスト (`example.com`) を `contentUrl`・`validDomains`・`developer` の URL に書き、`webApplicationInfo.resource` はホスト名の入らない `api://<通知用のアプリのクライアント ID>` にする (アプリの登録の「アプリケーション ID の URI」の既定の形。2026-12-09 にこの形で、利用者がアプリを入れた後の送信が 204 になり、通知が届いた)。
       ページを置いたら、マニフェストのホストを直し、`version` を上げて上げ直す
  2. アイコン 2 つ (`color.png` 192×192・`outline.png` 32×32。単色の画像でよい) を作り、マニフェストと 3 つを zip の直下に入れる
  3. タブのページを置くなら、[Teams.md](Teams.md) の 4 の例をもとに、`page.subPageId` を画面に出すだけのページを作る (置くのは担当者)
  4. `TeamsAppId` (組織のアプリならアプリ ID、カスタム アップロードならマニフェストの `id`)・宛先の利用者 A の UPN を 4 章のファイルに書く
- **確かめ方**: 通知用のアプリで、利用者 A の UPN に通知を 1 つ送り、204 が返る (REQ-01 の 51・60。検証キットの「F60 UPN を直接指定」と同じ形)

  ```powershell
  . "$HOME\.clb-m365-test\M365Test.ps1"; $link = "https://teams.microsoft.com/l/entity/$($M365Test.TeamsAppId)/$($M365Test.TabEntityId)?context=" + [Uri]::EscapeDataString('{"subEntityId":"env-check-1"}'); Invoke-M365Graph Teams POST "users/$([Uri]::EscapeDataString($M365Test.RecipientUpn))/teamwork/sendActivityNotification" (@{ topic = @{ source = 'text'; value = '環境の確認'; webUrl = $link }; activityType = 'mentioned'; previewText = @{ contentType = 'text'; content = '環境の確認の通知' }; templateParameters = @(@{ name = 'senderName'; value = '検証' }) } | ConvertTo-Json -Depth 5)
  ```

  **204 は Microsoft Graph が受け付けたことで、届いたことの確認ではありません。** 続けて担当者に、利用者 A の Teams のアクティビティに通知が出たか、クリックでタブが開き `env-check-1` が渡ったかを見てもらいます (REQ-01 の「実測の準備」7 の 4 段階のうち 3 段階目まで。4 段階目「目的の行を権限内で表示」は Example を作ってから)。
  タブのページがまだ無ければ、アクティビティに出たところまでを確かめて、クリックは後回しにします

#### タブのページを GitHub Pages に置く (2026-12-11 に実施)

クリックで `subEntityId` が渡るかを見るための、値を画面に出すだけのページ ([TeamsApp/TabCheck/index.html](TeamsApp/TabCheck/index.html)) を、このリポジトリの GitHub Pages に置きます。
`Docs` フォルダは Pages の公開元に選べない (選べるのはブランチの直下か `/docs`) ので、ページだけを入れた `gh-pages` ブランチを公開元にします。

1. Claude Code: `gh-pages` ブランチ (履歴を持たないブランチ。`index.html` と `.nojekyll` だけ) を手元に作る。ページを直したら、`Docs/TeamsApp/TabCheck/index.html` と `gh-pages` の `index.html` の両方を直す
2. 担当者: `git push origin gh-pages` で上げ、GitHub のリポジトリの Settings > Pages で、Source を「Deploy from a branch」、Branch を `gh-pages` の `/ (root)` にする。
   数分後に `https://<組織名 (小文字)>.github.io/<リポジトリ名>/` がブラウザで開けることを確かめる (Teams の外なので「Teams の中で開かれていません」と出る)
3. Claude Code: リポジトリの外のマニフェストの `contentUrl`・`websiteUrl`・`developer` の URL をそのページの URL に、`validDomains` を `<組織名>.github.io` にし、`version` を上げて zip を作り直す
   (`webApplicationInfo.resource` は `api://<クライアント ID>` のまま変えない)
4. 担当者: Teams 管理センターの Teams アプリ > アプリの管理 でそのアプリを開き、新しい zip で更新する (画面の項目名は見えているものに合わせる)。利用者 A の Teams に新しい版が出るまで待つ
5. Claude Code: 3.9 の確かめ方の通知を送る。担当者: 利用者 A がクリックして、ページの「subEntityId」に通知の `subEntityId` が、「entityId」に `app` が出るかを見る (更新の前の通知と区別するなら、`subEntityId` を別の値にして送る)

2026-12-11 に、この手順でページが開いて値が出ました。アプリを更新する前に送った通知から開いても、新しいページが開きます。

#### 通知から Example の目的の行まで進む (2026-12-14 に実施)

確認用のページは、受け取った `subEntityId` がアプリの中のパスの形 (`/ページフレーム/モジュール/ID`) なら、「アプリで開く」ボタンを出します。
押すと Teams の JavaScript SDK の `app.openLink` で、**そのページを見ている PC で動いている Example** (`http://localhost:5085` + パス) がブラウザに開きます ([Teams.md](Teams.md) の 4 の「アプリをブラウザで開くリンクを出すだけのページ」の形)。
ページは GitHub Pages のままで、マニフェストは変えません (Teams 管理センターでの更新は要りません)。Example を公開のホストに置く必要もありません。

1. 担当者: Example を起動する ([Example.md](Example.md) の 6)。利用者 A の Teams (Web 版) を、同じ PC のブラウザで開く
2. Claude Code: 見本の案件の行の ID を調べ、`subEntityId` を `/Main/Project/<行の ID>` にした通知を送る (3.9 の確かめ方の要求の `env-check-1` を置き換える)

   ```powershell
   . "$HOME\.clb-m365-test\M365Test.ps1"; Invoke-M365Graph Runtime GET "sites/$($M365Test.SiteId)/lists/ClbSampleProjects/items?`$expand=fields(`$select=Title)&`$top=3"
   ```

3. 担当者: 通知をクリックし、タブのページの「アプリで開く URL」に `http://localhost:5085/Main/Project/<行の ID>` とボタンが出るか、ボタンでブラウザにその行の詳細の画面が開くかを見る

- 開く先は localhost だけです。Example を別のポートで動かすときは、マニフェストの `contentUrl` に `?app=http://localhost:<ポート>` を付けます (localhost 以外の値は受け付けません。この道は試していません)
- 2026-12-14 に、この手順で案件の詳細の画面まで開きました (REQ-01 の「実測の準備」7 の 4 段階目。Teams は Web 版)
- Example を Teams のタブの中 (iframe) にそのまま出す形も、2026-12-14 に確かめました (タブだけの別の Teams アプリを足し、通知のリンク先をそのタブにする形)。手順は [Example.md](Example.md) の「Teams のタブの中に出す」にあります。
  その別のアプリの ID は、接続情報のファイルの `LocalTabAppId` に置いてあります
- 通知の `activityType` がマニフェストの `activities.activityTypes` に無い名前だと、400 `BadRequest` (`Specified activity with type '<名前>' could not be found in the app manifest.`) で断られます

### 3.10 後で足すもの (任意)

REQ-01 の試験で要るときに足します。どれも構築の完了には要りません。

| 足すもの | 試験 | 内容 |
|---|---|---|
| 読み取りだけのアプリ | 44 | `Sites.Selected` + サイトへの `read` の付与。書き込みが断られることを見る (2026-12-14 に実施。下の「読み取りだけのアプリ」) |
| リストだけのアプリ | 45 | `Lists.SelectedOperations.Selected` + リストへの `write` の付与 (検証キットの「E45」。本文は `grantedToV2`)。リストへの付与は権限の継承を切る (2026-12-14 に実施。下の「リストだけのアプリ」) |
| 付与しないアプリ | 44・45 | 許可はあるが付与しない。対象外が断られることを見る |
| テナント全体の通知のアプリ | 56 | `TeamsActivity.Send` (アプリケーションの許可・管理者の同意)。宛先がアプリを入れていないと送れないことを見る (2026-12-14 に実施。通知は Teams アプリのマニフェストに書いたアプリの登録から送るので、別の登録は作らず、通知用のアプリに一時的に許可を足して同意し、確かめた後に外した) |
| 証明書 | 43 | 実行用のアプリに証明書を足し、`ClientCertificateThumbprint` でつなぐ。証明書 (秘密鍵つき) は `CurrentUser\My` か `LocalMachine\My` に入れる。作り方は担当者の手順に合わせる (2026-12-14 に実施。下の「証明書」) |
| 5,000 行を超えるリスト | 18 | `ClbTest` の複製に 5,001 行以上 |

#### 読み取りだけのアプリ (2026-12-14 に実施)

1. 担当者: Entra 管理センターでアプリの登録を 1 つ作り (名前の例 `CLB M365 Read Test`)、クライアント シークレットを作る。Microsoft Graph のアプリケーションの許可 `Sites.Selected` を足して、管理者の同意をする。クライアント ID を Claude Code に伝える
2. Claude Code: 4 章のファイルに `ReadClientId` を足し、`Set-M365TestEnvironment` に `-Read` (環境変数 `M365Test__ReadSecret` に入れる)、`Get-M365Token`・`Invoke-M365Graph` の `-As` に `Read` を足す (ひな形には入れていない。要るときに足す)。
   付与用のアプリで `read` を付与する (3.5 の付与の要求の `roles` を `read`、`id` を `ReadClientId` にする)
3. 担当者: Claude Code を終了し、`Set-M365TestEnvironment -Grant -Read` を実行して、`claude --continue` で戻る
4. Claude Code: 読み取りだけのアプリで、リストの一覧・列の定義・行の読み出しが 200 になること、実行用のアプリで作った使い捨ての行に対する作成・更新・削除が断られて行が変わらないことを見て、行を消す

結果: 読み出しは 200、作成・更新・削除は 403 `accessDenied` ([VerifiedBehavior.md](VerifiedBehavior.md) の 1 章)。

#### リストだけのアプリ (2026-12-14 に実施)

1. 担当者: Entra 管理センターでアプリの登録を 1 つ作り (名前の例 `CLB M365 List Test`)、クライアント シークレットを作る。Microsoft Graph のアプリケーションの許可 `Lists.SelectedOperations.Selected` を足して、管理者の同意をする。クライアント ID を Claude Code に伝える
2. Claude Code: 4 章のファイルに `ListClientId` と `Set-M365TestEnvironment` の `-List` (環境変数 `M365Test__ListSecret`)・`-As List` を足す (読み取りだけのアプリと同じ形)。
   付与用のアプリで使い捨てのリストを作り (`POST sites/{siteId}/lists`)、リストへの `write` を付与する

   ```powershell
   . "$HOME\.clb-m365-test\M365Test.ps1"; Invoke-M365Graph Grant POST "sites/$($M365Test.SiteId)/lists/<使い捨てのリストの ID>/permissions" (@{ roles = @('write'); grantedTo = @{ application = @{ id = $M365Test.ListClientId } } } | ConvertTo-Json -Depth 5)
   ```

3. 担当者: Claude Code を終了し、`Set-M365TestEnvironment -Grant -Read -List` を実行して、`claude --continue` で戻る
4. Claude Code: リストだけのアプリで、付与したリストの読み書きと、付与していないリスト (`ClbTest`)・サイトのリストの一覧がどう返るかを見て、使い捨てのリストを付与用のアプリで消す

結果: 付与したリストは読み書きとも通る。付与していないリストの行の一覧は 200 で 0 行、書き込みは 403 ([VerifiedBehavior.md](VerifiedBehavior.md) の 1 章)。
`ClbTest`・`ClbTestParent` には付与しません (権限の継承が切れるため)。

コネクターをこのアプリでつなぐテスト (`Live/LiveListScopedTest`。2026-12-14 に実施) のために、検証用の **Customers にだけ** `write` を付与して残してあります (Orders・Many には付与しません。付与していないリストが 0 行に見えることを確かめるため)。

```powershell
. "$HOME\.clb-m365-test\M365Test.ps1"; Invoke-M365Graph Grant POST "sites/$($M365Test.SiteId)/lists/$($M365Test.ListIds['Customers'])/permissions" (@{ roles = @('write'); grantedTo = @{ application = @{ id = $M365Test.ListClientId } } } | ConvertTo-Json -Depth 5 -Compress)
```

- この付与で Customers は権限の継承が切れました。実行用のアプリ (サイトへの `write`) は、その後も `Live/` のテストが全部通ります
- 付与は残すと決めました (2026-12-14。テストを流し続けるため)。継承が切れているので、**この後サイトの権限を変えても Customers には追従しない**見込みです (試していません)。新しいアプリの登録や利用者をサイトに足したのに Customers だけ読めないときは、ここを疑います
- 元に戻すには、付与を消し (`DELETE sites/{siteId}/lists/{listId}/permissions/{付与の ID}`)、SharePoint の画面の リストの設定 > このリストに対する権限 で「固有の権限の削除」(継承に戻す) を押します (戻す操作は試していません)
- テストは、環境変数 `M365Test__ListClientId`・`M365Test__ListSecret` があるときだけ流れます (`Set-M365TestEnvironment -List`)

#### 証明書 (2026-12-14 に実施)

1. Claude Code: 検証用の自己署名の証明書を、担当者の PC の証明書ストア (`CurrentUser\My`) に作り、公開鍵だけを `$HOME\.clb-m365-test\ClbM365Test-cert.cer` に書き出す。拇印を 4 章のファイルの `CertThumbprint` に書く

   ```powershell
   $c = New-SelfSignedCertificate -Subject 'CN=CLB M365 Test (certificate check)' -CertStoreLocation Cert:\CurrentUser\My -KeyAlgorithm RSA -KeyLength 2048 -KeyExportPolicy NonExportable -Provider 'Microsoft Software Key Storage Provider' -HashAlgorithm SHA256 -KeyUsage DigitalSignature -NotAfter (Get-Date).AddMonths(3)
   Export-Certificate -Cert $c -FilePath "$HOME\.clb-m365-test\ClbM365Test-cert.cer"
   ```

   (`-KeySpec Signature` を付けると、この鍵のプロバイダーでは `NTE_PROV_TYPE_NOT_DEF` で失敗する)
2. 担当者: Entra 管理センターの アプリの登録 > 実行用のアプリ > 証明書とシークレット > 証明書 > 証明書のアップロード で `.cer` を上げ、一覧に出た拇印を Claude Code に伝える (4 章のファイルの値と比べる)。シークレットは消さない
3. Claude Code: 環境変数 `M365Test__CertificateThumbprint` に拇印を入れて `Live/` のテストを流す (`Set-M365TestEnvironment` は、4 章のファイルに `CertThumbprint` があればこの環境変数も入れる。ひな形には入れていない)。
   `Live/LiveCertificateTest` が、接続文字列のシークレットを拇印に置き換えた接続で読む。行の準備 (`LiveFixture`) はシークレットのまま

通知用のアプリでも確かめるなら、同じ `.cer` を通知用のアプリの登録にも上げ、環境変数 `M365Teams__CertificateThumbprint` に拇印を入れて `LiveTeamsTest` を流します (`--filter "FullyQualifiedName~.LiveTeams"`。通知が 2 つ届く)。2026-12-14 に `Sent`。

証明書を消すときは、証明書の管理 (`certmgr.msc`) の 個人 > 証明書 と、アプリの登録の一覧の両方から消します。

### ここまで済んだら

次がそろえば、環境はできています。

- 3 つのアプリでトークンが取れる (3.4)
- 実行用のアプリで、5 つのリスト (`ClbTest`・`ClbTestParent`・`Customers`・`Orders`・`Many`) の列の定義と行が読める (3.6〜3.8)
- 利用者 A に通知が届く (3.9。クリックは置いたページがあれば)

### 実物を相手にしたテスト (`Live/`) を流す

担当者が `Set-M365TestEnvironment` を実行した PowerShell (か、そこから起動した Claude Code) で流します。1 分強かかります。

```powershell
cd Source
$env:MSBUILDDISABLENODEREUSE = '1'; dotnet build Codeer.LowCode.Blazor.Connectors.M365.Test -m:1
dotnet test Codeer.LowCode.Blazor.Connectors.M365.Test --no-build --filter "FullyQualifiedName~.Live"
dotnet build-server shutdown
```

- 環境変数 `ConnectionStrings__SharePoint` が無ければ、失敗ではなく「スキップ」になります (Teams のテストは `M365Teams__*`)
- テストは Customers・Orders・Many に行を入れ (Many は 205 行)、終わったら 3 つのリストの行を全部消します。`ClbTest`・`ClbTestParent` には触りません
- **3 つのリストに最初から行があると、消さずに失敗します** (検証用でないリストの行を消さないため)。前の実行が途中で止まって行が残ったときは、その 1 回だけ `$env:M365Test__ClearLists = '1'` を付けて流します (先に 3 つのリストの行を全部消す)。
  3 つのリストに手で行を入れて残しておくことはできません
- Teams のテストは、流すたびに利用者 A へ通知を 1 つ送ります (文面は「Live テスト」)
- 接続は実行用のアプリです (`-Grant` は要りません)

### 5,000 行を超えるリストのテスト (`LiveBig/`) を流す

SharePoint のリスト ビューのしきい値 (5,000 行) を超えるリストを、コネクターで読めるかを確かめるテストです。普段の実行 (上のコマンドや、フィルターなしの `dotnet test`) には混ざりません。名指しで流します。

```powershell
dotnet test Codeer.LowCode.Blazor.Connectors.M365.Test --no-build --filter "FullyQualifiedName~.LiveBig"
```

- Customers に 5,100 行を入れ (7 分ほど)、読み出しと絞り込みを確かめて、最後に全部消します。全体で 14 分ほどかかります
- **流している間は `Live/` のテストを流せません** (Customers が空でないと失敗するため)
- Customers に最初から行があると、消さずに失敗します。途中で止まって行が残ったときは、`M365Test__ClearLists=1` を付けて `Live/` のテストを流すと消えます
- 行の出し入れは `$batch` (20 個ずつ) で送ります。`$batch` の中の要求が 429 で断られることがあり (2026-12-11 は作成で 21 件・削除で 56 件)、テストが 1 つずつ送り直します。件数は出力に出ます

## 4. 接続情報の置き方

接続情報は**リポジトリの外**の PowerShell のファイル 1 つ (`$HOME\.clb-m365-test\M365Test.ps1`) と、その PowerShell のセッションの環境変数に置きます。

- ファイルに書くのは秘密ではない値 (テナント・クライアント・サイト・リストの ID、宛先の UPN) だけです。Claude Code が書き込んでよいのはこのファイルです
- シークレットは、担当者が `Set-M365TestEnvironment` を実行したときに画面で入力し、そのセッションの環境変数にだけ入ります (ファイルにも会話にも残らない)。Claude Code はこの関数を実行しません
- Claude Code は、そのセッションから起動されて環境変数を受け継ぎ、`Invoke-M365Graph` で要求を送ります (トークンは毎回取り、表示しない)。セッションを閉じたら、担当者が `Set-M365TestEnvironment` からやり直します

### 環境変数

| 環境変数 | 内容 | 秘密 |
|---|---|---|
| `ConnectionStrings__SharePoint` | コネクターの接続文字列の全体 (`Provider=SharePoint;TenantId=...;ClientId=...;ClientSecret=...;SiteId=...;Lists=...;TimeZone=Asia/Tokyo`)。`Live/` のテストが読む | ○ |
| `M365Test__RuntimeSecret` | 実行用のアプリのシークレット | ○ |
| `M365Test__GrantSecret` | 付与用のアプリのシークレット (構築のときだけ) | ○ |
| `M365Test__ListClientId`・`M365Test__ListSecret` | リストだけのアプリのクライアント ID とシークレット (3.10 のリストだけのアプリを作ったときだけ)。`Live/LiveListScopedTest` が読む。無ければそのテストを飛ばす |
| `M365Test__CertificateThumbprint` | 実行用のアプリに上げた証明書の拇印 (3.10 の証明書を作ったときだけ)。`Live/LiveCertificateTest` が読む。無ければそのテストは飛ばす | |
| `M365Teams__CertificateThumbprint` | 通知用のアプリに上げた証明書の拇印 (同じ証明書でよい)。`LiveTeamsTest` の証明書のテストが読む。無ければそのテストは飛ばす | |
| `M365Teams__TenantId`・`M365Teams__ClientId`・`M365Teams__TeamsAppId` | `TeamsNotificationSettings` の各項目。`Live/` のテストが読む | |
| `M365Teams__ClientSecret` | 通知用のアプリのシークレット (`TeamsNotificationSettings.ClientSecret`) | ○ |
| `M365Teams__RecipientUserId`・`M365Teams__TabEntityId` | 通知のテストの宛先 (利用者 A の UPN) とタブ | |
| `CLB_GRAPH_TOKEN`・`CLB_GRANT_TOKEN`・`CLB_TEAMS_TOKEN`・`CLB_TEST_SECRET_FORM_ENCODED` | 検証キットの `.http` が `{{$processEnv ...}}` で読む (5 章) | ○ |

`ConnectionStrings__SharePoint` と `M365Teams__*` の名前は、`Live/` のテストが読む名前です (ほかのコネクターの `Live/` が `ConnectionStrings__<名前>` を読むのに合わせた)。値が無ければ `Live/` のテストは飛ばします ([CLAUDE.md](../CLAUDE.md) の「守ること」)。

### ひな形 (`$HOME\.clb-m365-test\M365Test.ps1`)

`<...>` を埋めます。分かった順に埋めればよく、まだ分からない値は `<...>` のままで構いません。

```powershell
# リポジトリの外に置く。シークレットはこのファイルに書かない (Set-M365TestEnvironment で入力する)
$M365Test = @{
    TenantId        = '<テナントの ID (GUID)>'
    RuntimeClientId = '<実行用のアプリのクライアント ID>'
    GrantClientId   = '<付与用のアプリのクライアント ID>'
    TeamsClientId   = '<通知用のアプリのクライアント ID>'
    SiteId          = '<contoso.sharepoint.com,GUID,GUID>'
    Lists           = '<ClbTest:GUID,ClbTestParent:GUID,Customers:GUID,Orders:GUID,Many:GUID>'
    TimeZone        = 'Asia/Tokyo'
    TeamsAppId      = '<Teams アプリの ID (組織のアプリなら Teams 管理センターのアプリ ID)>'
    TabEntityId     = 'app'
    RecipientUpn    = '<利用者 A の UPN>'
}
$M365Test.ListIds = @{}
foreach ($pair in $M365Test.Lists.Split(',')) { $p = $pair.Split(':'); if ($p.Length -eq 2) { $M365Test.ListIds[$p[0]] = $p[1] } }

function Read-M365Secret([string]$Prompt) {
    [System.Net.NetworkCredential]::new('', (Read-Host $Prompt -AsSecureString)).Password
}

# 担当者が実行する (Claude Code は実行しない)。-Grant は構築のとき (付与用のアプリを使うとき) だけ
function Set-M365TestEnvironment([switch]$Grant) {
    $env:M365Test__RuntimeSecret = Read-M365Secret '実行用のアプリのシークレット'
    $env:M365Teams__ClientSecret = Read-M365Secret '通知用のアプリのシークレット'
    if ($Grant) { $env:M365Test__GrantSecret = Read-M365Secret '付与用のアプリのシークレット' }
    $b = [System.Data.Common.DbConnectionStringBuilder]::new()
    $b['Provider'] = 'SharePoint'
    $b['TenantId'] = $M365Test.TenantId
    $b['ClientId'] = $M365Test.RuntimeClientId
    $b['ClientSecret'] = $env:M365Test__RuntimeSecret
    $b['SiteId'] = $M365Test.SiteId
    $b['Lists'] = $M365Test.Lists
    $b['TimeZone'] = $M365Test.TimeZone
    $env:ConnectionStrings__SharePoint = $b.ConnectionString
    $env:M365Teams__TenantId = $M365Test.TenantId
    $env:M365Teams__ClientId = $M365Test.TeamsClientId
    $env:M365Teams__TeamsAppId = $M365Test.TeamsAppId
    $env:M365Teams__RecipientUserId = $M365Test.RecipientUpn
    $env:M365Teams__TabEntityId = $M365Test.TabEntityId
    Write-Host '設定しました (値は表示しません)。この PowerShell から claude を起動してください。'
}

function Get-M365Token([ValidateSet('Runtime', 'Grant', 'Teams')][string]$As) {
    $id, $secret = switch ($As) {
        'Runtime' { $M365Test.RuntimeClientId, $env:M365Test__RuntimeSecret }
        'Grant' { $M365Test.GrantClientId, $env:M365Test__GrantSecret }
        'Teams' { $M365Test.TeamsClientId, $env:M365Teams__ClientSecret }
    }
    if (-not $secret) { throw "$As のシークレットがありません。担当者が Set-M365TestEnvironment を実行し、その PowerShell から起動し直してください。" }
    $body = @{ client_id = $id; client_secret = $secret; scope = 'https://graph.microsoft.com/.default'; grant_type = 'client_credentials' }
    (Invoke-RestMethod -Method Post -Uri "https://login.microsoftonline.com/$($M365Test.TenantId)/oauth2/v2.0/token" -Body $body).access_token
}

# Claude Code が使う。Path は v1.0 からの相対 (例 'sites/...')。応答のステータスと本文だけを出す (トークンは出さない)
function Invoke-M365Graph([ValidateSet('Runtime', 'Grant', 'Teams')][string]$As, [string]$Method, [string]$Path, [string]$Body) {
    $params = @{
        Method             = $Method
        Uri                = "https://graph.microsoft.com/v1.0/$Path"
        Headers            = @{ Authorization = "Bearer $(Get-M365Token $As)"; Accept = 'application/json' }
        SkipHttpErrorCheck = $true
    }
    if ($Body) { $params.Body = [System.Text.Encoding]::UTF8.GetBytes($Body); $params.ContentType = 'application/json' }
    $r = Invoke-WebRequest @params
    "HTTP $($r.StatusCode)"
    $r.Content
}

# 検証キット (REST Client) 用。担当者が実行してから、同じ PowerShell で code を開く。トークンは 1 時間ほどで切れるので、切れたらやり直す
function Set-M365KitTokens {
    $env:CLB_GRAPH_TOKEN = Get-M365Token Runtime
    $env:CLB_TEAMS_TOKEN = Get-M365Token Teams
    if ($env:M365Test__GrantSecret) { $env:CLB_GRANT_TOKEN = Get-M365Token Grant }
    $env:CLB_TEST_SECRET_FORM_ENCODED = [Uri]::EscapeDataString($env:M365Test__RuntimeSecret)
    Write-Host 'トークンを設定しました (値は表示しません)。'
}
```

使い方:

```powershell
# 担当者が PowerShell 7 で
. "$HOME\.clb-m365-test\M365Test.ps1"
Set-M365TestEnvironment -Grant     # 構築の後は -Grant なし
claude                             # このリポジトリのフォルダで
```

- Claude Code のコマンドは毎回新しいシェルで動くので、使うたびに `. "$HOME\.clb-m365-test\M365Test.ps1"` で読み込みます
- PowerShell の文字列の中の `$select`・`$expand` は、単一引用符で囲むか `` `$ `` と書きます (二重引用符の中では変数として読まれる)
- `Invoke-M365Graph` の応答の本文には ID・名前が入ります。会話で見るのは構いませんが、リポジトリのファイルには貼りません (5 章)

## 5. 最初に確かめること

検証キットの要求で、1 つずつ確かめます。この検証用のテナントで確かめた結果は [VerifiedBehavior.md](VerifiedBehavior.md)、まだ確かめていないものは [TODO.md](TODO.md) の 1 にあります (最初に確かめた順と経過は [Details/WorkLog.md](Details/WorkLog.md) の 1)。

1. 検証キットの zip を**リポジトリの外** (`$HOME\.clb-m365-test\REQ-01\`) に展開する (Claude Code)。`M365-REQ-01.http` の先頭の `@tenant`・`@host`・`@site`・`@list`・`@otherList`・`@runtimeId`・`@recipient`・`@upn`・`@catalogId`・`@manifestId`・`@parentId`・`@memberId` を実際の値にする (秘密ではない。トークンは環境変数から読む)
2. 担当者が `Set-M365KitTokens` を実行し、同じ PowerShell から `code "$HOME\.clb-m365-test\REQ-01"` で VS Code を開く (`{{$processEnv ...}}` は VS Code のプロセスの環境変数を読む。空のままなら VS Code をこの PowerShell から開き直す)
3. 次の順に、担当者が REST Client で 1 つずつ送る (Claude Code が `Invoke-M365Graph` で同じ要求を送ってもよい)

| 順 | 確かめること | REQ-01 | 検証キットの要求 |
|---|---|---|---|
| 1 | 列の定義 (コネクターと同じ要求)・`hidden` を選ぶかで何が変わるか | 1〜9 | A01c・A01a・A01b |
| 2 | `$expand=fields` だけで全部の列が返るか | 10 | B10a・B10b・B10c |
| 3 | 行の値の形 (日付のみ・空の値・参照の ID)。全部に値のある行と、入力を省いた行 | 14・15 | B12–17 |
| 4 | 空にする書き方 (`null` と `""`)。C20 で作った使い捨ての行で、値を戻してから 1 つずつ | 25 | C20 → C25 |
| 5 | 文字の `eq` の照合 | 33 | D33 |
| 6 | Teams の通知: 送信 204・アクティビティに出る・クリックでタブ・(Example の後) 目的の行 | 51〜55 | F51–56・F60 |

ほかの項目は、その後に番号の順で送ります。行を変えた後は「B12–17」の GET で読み直します。

### 記録

- 1 件ごとに、REQ-01 の「証跡 1 件の書式」で記録します。生の応答はリポジトリの外 (担当者が決めた場所) に置きます
- リポジトリの文書に貼るときは、ID・名前 (テナント・サイト・リスト・行の ID、eTag の GUID、利用者名・UPN) を伏せます。同じ値には同じ伏せ字を当てます (`<list-id>`・`<item-1>`・`"{<guid-1>},3"` など)。`Authorization` ヘッダー・トークン・シークレットは書きません
- 前提と違った所は、担当者に伝えてから VerifiedBehavior.md の当てはまる章に番号を添えて書き、コード・偽物の応答の形を直す作業に移ります ([Handover.md](Handover.md) の「機能を足す・直すときの進め方」)

## 6. つまずく所

リポジトリの文書 (主に REQ-01) に書いてあるものだけです。実物で出会ったものは、ここに足してください。

### 許可と付与

- `Sites.Selected` は「アプリケーションの許可への管理者の同意」「対象のサイトへの付与」「その許可を持つトークン」の 3 つがそろって効きます (REQ-01 の 44・[M365-API.md](M365-API.md) の 1)。同意だけ・付与だけでは通りません
- 付与が `read` だけだと書き込みは断られます (一般には 403。REQ-01 の 44)
- `Sites.Selected` で、パスからのサイトの解決 (`sites/{ホスト名}:/sites/...`)・リストの一覧が通るかは確かめていません (46・47)。だからサイトの ID は付与用のアプリで調べます。付与用のアプリでも調べられなければ、管理者が Graph エクスプローラーで同じ要求を送っても分かります ([SharePoint.md](SharePoint.md))。リストの ID は SharePoint の画面でも分かります (リストを開いて 歯車 > リストの設定 の URL の `List=%7B...%7D` の中。波かっこを除いた GUID。ビューの URL の `viewid` は別の ID。[SharePoint.md](SharePoint.md))
- 付与用のアプリで付与が断られたら: REQ-01 の 45 には、付与に要る許可について公式の資料どうしの食い違い (`Sites.ReadWrite.All` とサイトのフル コントロール相当) が書いてあります。実行用のアプリに広い許可を足して回避しないで、担当者と相談します
- リストへの付与 (`Lists.SelectedOperations.Selected`) はリストの権限の継承を切ります (45)
- 許可・付与を変えた後は、トークンを取り直してから確かめます。`Invoke-M365Graph` は毎回取り直しますが、コネクターはトークンを期限の 5 分前まで持ち回るので、動いているアプリ・デザイナは起動し直します。シークレットを消しても、発行済みのトークンがその場で使えなくなるとは限りません (REQ-01 の 50)

### リストと列

- 日本語の名前で作った列は、内部名が `_x62c5__x5f53_` のような形になります。モジュールの DbColumn は内部名です ([SharePoint.md](SharePoint.md))
- 内部名が `^[A-Za-z_][A-Za-z0-9_]*$` に合わない列・隠し列・複数の参照 / ユーザー・ハイパーリンクなどファセットの分からない列は、コネクターの表に出ません ([CLAUDE.md](../CLAUDE.md) の「表と列」)
- `id`・`__spETag` という名前の列があるリストは使えません
- 「日付のみ」の列があるリストは、接続文字列の `TimeZone` が無いと読み書きでエラーになります
- インデックスの無い列を `$filter` に書くと断られることがあります (REQ-01 の 32)。コネクターはインデックス付きの列の一致しか送りませんが、インデックスを付けた・外したら、デザイナのメタ情報を更新します ([SharePoint.md](SharePoint.md))
- 1 回の読み出しで `MaxRows` (既定 5,000) 行を超えるとエラーになります (切り捨てない)

### Teams

- `204` は Microsoft Graph が受け付けたことです。通知が届いたこと・クリックで開けることは、利用者の画面で確かめます (REQ-01 の「実測の準備」7)
- 宛先の利用者が Teams アプリを入れていないと送れません。テナント全体の `TeamsActivity.Send` でも同じです (56)
- セットアップ ポリシーに載せた・ピン留めしただけでは、利用者ごとに入ったこと・同意が付いたことになりません ([Teams.md](Teams.md)・REQ-01 の 55)。利用者 A が自分で入れます
- 通知のリンクに書く `TeamsAppId` は配り方で違います: 組織のアプリなら Teams 管理センターのアプリ ID (組織のカタログの ID)、カスタム アップロードならマニフェストの `id` ([Teams.md](Teams.md)・REQ-01 の 52)
- マニフェストの `id` と `webApplicationInfo.id` (アプリの登録のクライアント ID) は別の値です
- `templateParameters` の名前 `actor` は Teams の予約です (51)。`{senderName}` を使います
- `webUrl` は Teams のリンク (`https://teams.microsoft.com/l/entity/...`) にします。自分のアプリの URL を直接書くのは仕様の外です (53)。リンクが 2,048 文字を超えると `TeamsNotifier` は送りません
- ゲストは自分でアプリを入れられません (60)
- 同じ利用者に続けて多く送ると、Teams が通知を絞ります (目安は 1 つのアプリから利用者 1 人に 1 分あたり 20 通まで。[Teams.md](Teams.md))
- zip にはマニフェストとアイコン 2 つ (`color.png` 192×192・`outline.png` 32×32) を直下に入れます

### 接続情報

- 検証キットのトークンは 1 時間ほどで切れます (公式の例の `expires_in` は 3,599 秒。REQ-01 の 50)。切れたら `Set-M365KitTokens` をやり直し、VS Code を開き直します
- 4 章のファイルを書き換えたら、担当者が `Set-M365TestEnvironment` を実行し直し、Claude Code を起動し直します (環境変数は起動したときのものを受け継ぐ)

## 7. 守ること

- **公開リポジトリです。** テナント名・テナントの ID・クライアント ID・サイトとリストと行の ID・シークレット・証明書・トークン・接続文字列・利用者名と UPN の実物を、コード・テスト・文書・コミット・ログに入れません (例は `contoso` と作り物の GUID)
- 実物の値を置くのは、リポジトリの外 (`$HOME\.clb-m365-test\`) と、担当者のセッションの環境変数だけです。検証キットの写し・Teams アプリの zip もリポジトリの外に置きます
- 業務のデータのあるテナント・サイトを使いません。書き込みは検証用のサイトにだけ送ります
- 実物で確かめていないことを「確認済み」と書きません
