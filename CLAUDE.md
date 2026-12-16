# Codeer.LowCode.Blazor.Connectors.M365 - Project Guide

## プロジェクト概要

製品名は Elaphos (旧称 Codeer.LowCode.Blazor。文中の CLB はその略)。パッケージ ID・名前空間・リポジトリ名は `Codeer.LowCode.Blazor` のまま。

Elaphos を Microsoft 365 につなぐコネクター。2 つの機能を持つ (片方だけでも使える)。

- **SharePoint リスト**: CLB のモジュールを SharePoint Online のリストに結び付ける (本体の `IDataSourceConnector` の実装)
- **Teams の通知**: Teams の利用者 1 人の「アクティビティ」に通知を送る部品 (`TeamsNotifier`)

どちらも Microsoft Graph v1.0 を、Microsoft Entra ID のアプリの登録 (クライアント資格情報フロー) で呼ぶ。
NuGet パッケージ `Codeer.LowCode.Blazor.Connectors.M365.Server` / `Codeer.LowCode.Blazor.Connectors.M365.Designer` (MIT) として配布する。
Extras (Codeer.LowCode.Blazor.Extras) とつなぐ部品は、別のパッケージ `Codeer.LowCode.Blazor.Connectors.M365.Extras` (メンションの通知を Teams に出す届け方。2026-12-15 に main へ入れた)。

- **ターゲット**: .NET 8.0 / C# (Nullable 有効, ImplicitUsings 有効)
- **本体**: NuGet パッケージ `Codeer.LowCode.Blazor` で参照する (ビルドとテストはパッケージだけでできる)。
  本体のソース (社内のリポジトリ `Codeer.LowCode.Blazor`。公開していない) は参照用で、直接編集しない。
  コネクターの約束 (条件の形・空の値・日時・並び・書き込み) は、マニュアルの「データソースのコネクターを作る」
  (https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Manual/blob/main/JP/user_code/data_source_connector.md) に全体があり、
  同じ内容がデザイナの AI 用の仕様 (`_specs/DataSourceConnector.md`。デザイナの次の版から) にも入る。
  読み出し・集計・書き込みの組み立て (`QueryPlanner`・`QueryExecutor`・`SharePointConnector`) を変える前に読む。
  書いていないことは手本のコネクターの実装が手がかり (約束を推測で広げない)。本体のソースが手元にあれば、`DataIO/Connectors/` の doc コメントが正本 (NuGet パッケージには入っていない)
- **作りの手本**: `Codeer.LowCode.Blazor.Connectors.Pleasanter` (https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.Pleasanter 。手元に無ければこのリポの隣に clone して読む。同じ構成の先行コネクター。プロジェクトの分け方・csproj・テストのハーネス・Designer の結線はここに揃える。
  `QueryPlanner.cs`・`QueryPlans.cs` と `QueryExecutor.cs` の結合・集計は Pleasanter 版の写し。共通化は先送り (本体の CLAUDE.md の「データソースのコネクター」))
- **現在地と次にやること**: `Docs/Handover.md` (人が読む引き継ぎ) と `Docs/TODO.md`。このファイルの末尾の「確認済み・未確認・未実装」も
- **実物のテナントの検証環境**: `Docs/TestEnvironment.md` (テナント・アプリの登録・検証用のサイトとリスト・Teams の準備を、担当者と会話しながら作る手順と接続情報の置き方)。
  テナントそのものの作り方 (開発者プログラムのサンドボックス) と、どこまで済んだかは `Docs/Details/TestTenantSetup.md`
- **手順書**: 人が手でやった作業の手順は、やったつど文書に残す (検証環境のことは上の 2 つに書き足す)。本題から外れる細かい手順は `Docs/Details/` に置く
- **ふりかえり**: `Docs/Retrospective.md` (2026-12-07〜15 の検証で、想定と違っていたこと・予定から変えたこと・判断したこと・次のコネクターを作るときの注意。Connectors のシリーズの次のコネクターの参考用。
  要点だけで、値や文言の細部はこのファイルの末尾が正。大きな判断や想定との違いが増えたら書き足す)
- **調査資料**: `Docs/M365-API.md` (API 調査) / `Docs/M365-Design.md` (仕様案)。外部の調査者の提案で、このリポの決定ではない (食い違うところはこのファイルが優先)。
  `Docs/M365-ResearchRequest.md` は、実物で確かめたいことを外部の調査者に頼んだ依頼書。回答が `Docs/M365-REQ-01.md` (2026-12-07。**公開資料だけの回答でテナントでの実測は 0 件**。項目の番号は依頼書と同じ)。
  `Docs/M365-REQ-01-検証キット.zip` は、テナントが用意できたときに 1 つずつ送って確かめる要求 (`.http`) とマニフェストの例

## リポジトリ構成

```
Source/
├── Codeer.LowCode.Blazor.Connectors.M365.slnx
├── Codeer.LowCode.Blazor.Connectors.M365.Server/   # サーバー側ライブラリ (WPF・ASP.NET に依存しない。依存は本体だけ。MSAL・Graph SDK は使わない)
│   ├── GraphClient.cs                   # Microsoft Graph への送信 (internal): 資格情報 (GraphCredential)・トークンの取得と持ち回り・やり直し・エラーの分類。SharePoint と Teams が共用
│   ├── M365Exception.cs                 # 失敗の例外と種類 (M365ErrorKind)
│   ├── SharePointConnector.cs           # 本体の IDataSourceConnector の実装 (公開の入口)。書き込み (作成・更新・削除) の組み立てもここ
│   ├── SharePointConnection.cs          # 接続 1 つ (サイト 1 つ): 列の定義の読み出しとキャッシュ・行の読み出し (全部 / ID 指定 / $filter)・書き込み
│   ├── SharePointConnectionSettings.cs  # ConnectionString "Provider=SharePoint;..." の読み取りと検証
│   ├── SharePointTableDefinition.cs     # Graph の列の定義 (columnDefinition) → 表と列の定義 (列の種類・読み取り専用・インデックス・選択肢・参照)
│   ├── SharePointMetadataFile.cs        # 定義を保存したファイル (デザインのプロジェクトのサーバー専用ファイル。デザイナと Web アプリが読む)
│   ├── QueryPlanner.cs / QueryPlans.cs  # 本体の部品 (ConnectorSelectQuery / ConnectorAggregateQuery / 条件の木) → 読み出し・集計の計画 (条件の構文木 FilterNode)
│   ├── SharePointFilter.cs              # 条件の構文木 → SharePoint から行を読む方法 (ItemSource) と、読んだ行のメモリでの評価
│   ├── QueryExecutor.cs                 # 計画の実行 (値を集める条件の読み替え・メモリでの絞り込み / 並び / ページ / 集計・結合)
│   ├── SharePointValues.cs              # 値の変換 (Graph の JSON ⇔ .NET・比較)
│   └── TeamsNotifier.cs + TeamsNotificationSettings / TeamsActivityNotification / TeamsNotificationResult / TeamsNotificationStatus   # Teams の通知 (公開)
├── Codeer.LowCode.Blazor.Connectors.M365.Extras/   # Extras とつなぐ部品 (依存は .Server と Extras.Server)。SharePoint だけ使う人に Extras.Server の依存が付いてこないように分けてある
│   └── TeamsMentionNotifier.cs + TeamsMentionNotifierSettings   # Extras の届け方の口 (IPersonalNotifier) の実装。メンションの通知を TeamsNotifier で送る (公開)
├── Codeer.LowCode.Blazor.Connectors.M365.Designer/ # デザイナ用 (WPF)。SpecDocs の登録・メタ情報の更新メニュー・デザイナ用のコネクター
│   ├── SharePointDesignerInitializer.cs # Initialize(env) / Setup(env) / CreateConnectors(dataSources)。Pleasanter 版と同じ形
│   └── SpecDocs/SharePoint.md           # AI が SharePoint のモジュールを設計するための仕様 (デザイン側のことだけを書く。Teams の通知はデザインに現れないので書かない)
├── Codeer.LowCode.Blazor.Connectors.M365.Test/     # NUnit。HTTP の偽物 (Harness/FakeGraph) のテストと、実物を相手にしたテスト (Live/。接続情報が無ければ飛ばす)
├── Codeer.LowCode.Blazor.Connectors.M365.DesignerTest/ # デザイナ (Example/LowCodeApp.Designer) を起動して Friendly で操作する GUI テスト (NUnit)。SharePoint は使わない
└── Example/                                        # コネクターを組み込んだサンプル (Web アプリ・デザイナ・デザイン・見本のリストを作るスクリプト)。Docs/Example.md
```

画面のフィールドのパッケージ (クライアント用) は無い。`Source/Example` は、コネクターを組み込んだサンプル (Starter の Cookie 認証のホスト + デザイナ + サンプルのデザイン + 見本のリストを作るスクリプト。動かし方は `Docs/Example.md`)。
Example のデザインのメタ情報 (`Design/ServerFiles/sharepoint.*.metadata.json`) は実物のリストの ID が入るので Git に入れない。
csproj は `GeneratePackageOnBuild` なので、ビルドすると bin に nupkg ができる。

## ビルド・テスト

```bash
cd Source
MSBUILDDISABLENODEREUSE=1 dotnet build Codeer.LowCode.Blazor.Connectors.M365.Test -m:1
dotnet test Codeer.LowCode.Blazor.Connectors.M365.Test --no-build
```

- `.Designer` は WPF なので dotnet CLI ではなく VS の MSBuild でビルドする
  (`"C:/Program Files/Microsoft Visual Studio/<版 (2022・18 など)>/<エディション>/MSBuild/Current/Bin/MSBuild.exe" <csproj> -restore -m:1 -v:m -p:UseSharedCompilation=false -nodeReuse:false`)
- `.DesignerTest` も WPF なので VS の MSBuild でビルドし、`dotnet test <bin の DesignerTest.dll>` で流す (5 件・30 秒ほど。デザイナの画面が実際に立ち上がる。一時フォルダの空のプロジェクトを開き、ID は作り物で、Microsoft Graph には送らない)
- dotnet CLI は `MSBUILDDISABLENODEREUSE=1` と `-m:1` を付け、終わったら `dotnet build-server shutdown` (残ったプロセスが dll をつかんで次のビルドが失敗する)
- ソース (`.cs`・`.csproj`) の改行は CRLF
- デザインチェックは、デザイナの CLI でも流せる (`LowCodeApp.Designer.exe designcheck <デザインのフォルダ> --out <結果の json>`。指摘が無ければ終了コード 0。知らないコマンド名を渡すと画面が開く)。
  Example のデザインを確かめるときは、写しを作って流す (接続文字列は作り物でよい。SharePoint の表の定義はメタ情報のファイルから読む)
- `.Extras`・`.Test`・Example は、届け方の口の入った Extras (Extras 0.40.0 / Extras.Server 0.42.0 / Extras.Designer 0.40.0) を参照する (2026-12-15 に、手元だけの番号の nupkg と `Source/nuget.config`・`Source/LocalPackages` をやめた)。Example の本体は 1.4.1 (Extras が本体 1.4.1 を要るので、1.3.76 のままだと復元が NU1605 で止まる)
- 偽物 (`Harness/FakeGraph` = HttpMessageHandler) のテストは 145 件で、1 秒ほど。偽物は「送った要求の形とエラーの扱い」を確かめるためのもので、実物の代わりではない。
  偽物の応答の形は公開資料の読みで作ってある (実物で確かめたものではない)
- `Harness/FakeHarness`: 偽物 + 本物のコネクター + 本体の `ModuleDataIO` (`RecordingDbAccessor` の `Connectors` に渡す)。本体が渡す問い合わせがどんな要求になるかを確かめる。
  `Harness/TestDesign`: リストの列の定義 (Customers / Orders / Many) とモジュールのデザイン。データソース名は `SP`
- `Live/`: 実物の SharePoint・Teams を相手にしたテスト (33 件・1 分半。2026-12-16 に、公開版の Extras と本体 1.4.1 の main で 33 件を通しで流して全部成功・スキップなし)。環境変数 `ConnectionStrings__SharePoint` (Teams は `M365Teams__*`。`Docs/TestEnvironment.md` の 4 章) が無ければ飛ばす (`Assert.Ignore`)。
  `Live/LiveFixture` が検証用のサイトのリスト Customers / Orders / Many (画面で作っておく。3.7) に行を入れ、最後に消す。準備と結果の確かめは Microsoft Graph を直接呼ぶ (コネクターを通さない)。
  3 つのリストに最初から行があれば、消さずに失敗する (前の実行の残りを消すときだけ `M365Test__ClearLists=1`)。`LiveTeamsTest` は流すたびに宛先の利用者へ通知を 1 つ送る (証明書の拇印の環境変数もあれば 2 つ)。
  `LiveListScopedTest` は、リストだけのアプリの環境変数 (`M365Test__ListClientId`・`M365Test__ListSecret`) があるときだけ流れ、そのアプリに Customers への `write` が付与してあり Orders には付与していないことが前提。
  `LiveHarness` = 実物 + 本物のコネクター + 本体の `ModuleDataIO` (モジュールのデザインは偽物のテストと同じ `TestDesign`)
- `LiveBig/`: 実物の 5,100 行のリストをコネクターで読むテスト (4 件)。検証用の Customers に 5,100 行を入れて最後に消すので 14 分ほどかかる。`[Explicit]` なので普段の実行には混ざらず、名指しで流す
  (`dotnet test Codeer.LowCode.Blazor.Connectors.M365.Test --no-build --filter "FullyQualifiedName~.LiveBig"`)。流している間は `Live/` を流せない (Customers が空でないと失敗する)。
  名前空間を分けてあり (`Live/LiveFixture` の準備を通らない)、`LiveFixture.ConnectAsync` と行の出し入れの部品だけを使う
- 製品のアセンブリへの InternalsVisibleTo は出さない (`.Server` の internal を見せるのはテストだけ)

## 設計: SharePoint リスト

### 設定

データソースの `DataSourceType` は `Connector` にする。コネクターは、`ConnectionString` の `Provider` が `SharePoint` のものを SharePoint として扱う
(`SharePointConnectionSettings.FromDataSource`。見るのは `Provider` だけで、`DataSourceType` は見ない。`Provider` は先頭でなくてもよい)。サイト 1 つ = データソース 1 つ。

```
Provider=SharePoint;TenantId=...;ClientId=...;ClientSecret=...(または ClientCertificateThumbprint=...);SiteId=contoso.sharepoint.com,<GUID>,<GUID>;Lists=Assets:<list-guid>,...;MaxRows=5000;TimeoutSeconds=100;TimeZone=Asia/Tokyo
```

- `Lists`: 表名 (別名・英数字と `_`) → リストの ID (GUID)。ここに無いリストは触らない。表名と ID を分けるのは、環境で ID が違ってもデザインを変えないため
- `SiteId`: Microsoft Graph のサイトの ID。URL のパスに入れるので使える文字を絞る (`SiteIdPattern`)。サイトの URL からの解決はしない (`Sites.Selected` でも付与したサイトなら通ることは実物で確かめた (46)。解決を足すかは未決)
- 資格情報: `ClientSecret` か `ClientCertificateThumbprint` のどちらか 1 つ。証明書は証明書ストア (`CurrentUser\My` → `LocalMachine\My`) から拇印で探す
- `TimeZone`: サイトの地域の設定のタイムゾーン。日付だけの列の読み書きに使う。日付だけの列を読み書きするときに無ければ例外 (黙って UTC にしない)
- 書き方の誤りは例外 (既定値にしない)。文言にシークレットを出さない (`Lists` の誤りは、表名と ID に使える文字だけのときに限って部分を出す)
- `SharePointConnection.FromDataSources` は同じ設定 (`GetIdentityKey`) に同じ接続を返す (トークンと定義のキャッシュを共有する)

### 公開の型

`SharePointConnector` (`IDataSourceConnector`) / `SharePointConnection` (`FromDataSources`・`Settings`) / `SharePointConnectionSettings` / `SharePointMetadataFile` (`FromProject`・`FromDeployedDesign`・`UpdateAsync`) /
`M365Exception`・`M365ErrorKind` / `TeamsNotifier`・`TeamsNotificationSettings`・`TeamsActivityNotification`・`TeamsNotificationResult`・`TeamsNotificationStatus`。
ほかは internal (`GraphClient`・定義・計画・値の変換)。`.Extras` の公開の型は `TeamsMentionNotifier`・`TeamsMentionNotifierSettings`。

### 表と列 (`SharePointTableDefinition.Parse`)

列の定義は `GET sites/{siteId}/lists/{listId}/columns?$select=...` (`hidden` を選ぶと隠し列の定義も `hidden: true` で返り、それを捨てる。実物では、選ばなければ隠し列は返らなかった)。種類は、どのファセットのオブジェクトがあるかで決める。

| Graph の列 | 列名 | 種類 (`SharePointColumnKind`) | .NET | 書き込み |
|---|---|---|---|---|
| (行の ID) | `id` | Number | decimal | 不可 (キー) |
| `text` | 内部名 | String | string | 可 (`textType: richText` は不可) |
| `number`・`currency` | 内部名 | Number | decimal | 可 |
| `boolean` | 内部名 | Bool | bool | 可 |
| `dateTime` (`format: dateOnly`) | 内部名 | Date | DateOnly | 可 |
| `dateTime` | 内部名 | DateTime | DateTime (UTC・`IsUtcInstant`) | 可 |
| `choice` | 内部名 | String | string | 可 |
| `choice` (`displayAs: checkBoxes`) | 内部名 | Json | string (Graph の JSON のまま) | 不可 |
| `lookup` (1 つ) | 内部名 + `LookupId` | Number | decimal | 可 |
| `personOrGroup` (1 人) | 内部名 + `LookupId` | Number | decimal | 可 (値はサイトの中の利用者の番号) |
| `calculated` | 内部名 | String | string | 不可 |
| (行の版) | `__spETag` | String | string | 不可 |

- 入れない列: `hidden`・複数の参照 / ユーザー・相手がリストでない参照 (`lookup.listId` が GUID でない。`ItemChildCount`・`_ComplianceFlags`・`AppAuthor` などのシステムの列。行の値が `〜LookupId` で返らない)・ファセットの分からない列 (ハイパーリンクなど)・内部名が `^[A-Za-z_][A-Za-z0-9_]*$` に合わない列・`LinkTitle` / `LinkTitleNoMenu` / `ID`
- `readOnly` の列は書き込み不可。必須 (`required`) は定義に持つだけ (本体には全列 `IsNullable = true` で見せる)。**Microsoft Graph は必須を確かめない** (必須の列を入れない作成も `null` への更新も通る。2026-12-11 に実物で確認) ので、
  必須にしたい項目はデザインのフィールドの `IsRequired` で止める (`SpecDocs/SharePoint.md` に書いてある)
- リストに `id`・`__spETag` という名前の列があればそのリストは使えない (例外)
- 列の定義は表ごとに最初の 1 回だけ読んで接続が持つ (メタ情報のファイルを渡したコネクターは読まない)

### 読み出し (`QueryPlanner` → `SharePointFilter` → `QueryExecutor`)

**SharePoint に任せる範囲を最小にしてある。** (実物の `$filter` / `$orderby` を確かめる前の作り。2026-12-09 に実物で確かめたが、広げるのはこれから。`Docs/TODO.md` の 2)

- SharePoint に渡す読み方は 3 つ (`ItemSource`): 全部たどる (`AllItems`) / 行の ID を指定して読む (`ItemsById`。50 個まで。1 つなら `GET items/{id}`、2 つ以上なら `POST $batch` に `GET items/{id}?$expand=fields` を 20 個ずつ。
  `$batch` の中で 200・404 以外になった要求と応答に無かった要求は、1 つずつ送り直す) / `$filter` 1 つ (`ItemsByFilter`)
- `SharePointFilter.Plan`: 条件の根 (か根の and の子) にある「`id` の一致・値のどれか・`id` の一致だけの or」→ `ItemsById`。
  無ければ「インデックス付き (`indexed`) の String / Number の列の `=`」1 つ → `fields/X eq 'v'` (文字は `'` を重ねる・255 文字まで) / `fields/X eq 12`。どちらも無ければ全部
- インデックス付きの**参照の列の ID** (`〜LookupId`。相手がリストの参照 = `LookupListId` のある列) の `=` も渡す → `fields/XLookupId eq '3'` (ID は文字で書く。親の行に属する子の行)。
  行の ID として表せない値 (小数・0 以下) は渡さずメモリの評価に任せる。ユーザーの列の `〜LookupId` は実物で確かめていないので渡さない
- 次に、同じ列の**値のどれか** (`ValuesNode` か、同じ列の `=` だけの or。`TryGetIndexedValues`) → 一致を `or` でつなぐ (`fields/X eq 'a' or fields/X eq 'b'`。複数の親に属する子の行・結合・一覧をまたぐ条件で集めた値)。
  20 個まで (`MaxFilterValues`)。超えるか、`$filter` に書けない値が 1 つでもあれば渡さない
- 一致が無ければ、インデックス付きの **Number / Date / DateTime の列 1 つの比較** (`TryGetIndexedRange`。and の子の中で最初に見つかった列。同じ列の比較は `and` でつなぐ) → `fields/Area ge 1 and fields/Area le 5`。
  **数値の `>`・`<` は、境界を含む `ge`・`le` に広げて渡す** (2026-12-15。SharePoint の数値は倍精度の浮動小数点・メモリの比較は decimal なので、桁の多い境界が丸められると、そのままの `gt`・`lt` は合う行を落とすことがある。
  境界の行はメモリで絞り直す。境界と同じ値の行も SharePoint から受け取るので、その値の行が多いリスト (「0 より大きい」で 0 の行が多いなど) では読む行が増え、今まで通っていた問い合わせが `MaxRows` の例外になることがある
  (黙って行を落とすより安全な側。`Docs/TODO.md` の 2)。変えた後の `Live/` (33 件) と `LiveBig/` (4 件) は 2026-12-16 に流して成功。下の 2026-12-11 の確認は、`gt`・`lt` をそのまま渡していたときのもの)。日時の `gt`・`lt` はそのまま渡す (秒までの値どうしの比較で、丸めが無い)。
  日時は `fields/X ge '2026-12-31T15:00:00Z'` (一致も。秒未満のある値は渡さない)。日付だけの列は、サイトのタイムゾーンのその日の 0 時の時刻にし、**境界を 1 日ずつ広げて**渡す
  (`=` は `ge 前日 and le 翌日`。サイトの設定と `TimeZone` のずれ・夏時間で合う行を落とさないため。メモリで絞り直す)。文字の範囲は渡さない (SharePoint の文字の順がメモリの序数の比較と違う)。
  数値・日付・日時とも、実物で「渡す道と全部たどる道の結果が同じ」ことを確認済み (2026-12-11。東京のタイムゾーンのサイトで)
- 行の一覧 (全部たどる・`$filter`) は `$top=2000` で読む (`SharePointConnection.PageRows`。既定の 200 行ずつより速い: 5,100 行で 17 秒 → 8 秒)。`MaxRows + 1` より多くは頼まない。次ページは `@odata.nextLink` をそのまま GET
- 読んだ行には**いつも条件の全体をメモリで評価する** (`SharePointFilter.Evaluate`。3 値の論理)。だから SharePoint に渡す絞り込みは「合う行を必ず含む」広めのものでよい
  (文字の `eq` は SharePoint が大文字・小文字を区別しない前提で、メモリの評価は区別する)
- 並び・ページ (Offset / Limit)・件数・結合・exists・集計は全部メモリ。並びは空の値が昇順で後 (本体の約束: 空の値の位置はデータソースに従う。行を手元で並べるコネクターは空を昇順で後ろに置く。
  データソースに並べさせる問い合わせと手元で並べる問い合わせが混ざるなら、手元でもデータソースと同じ位置に置く。マニュアルの「並び」)
- どの読み方でも受け取る行が `MaxRows` を超えたら例外 (切り捨てない)
- 結合 (LinkField の表示名): 結合先の列が `id` なら ID で読む (50 個ずつ)。それ以外は結合先を 1 回全部読む
- `SharePointConnection.ForceFullScan` (internal): いつも全部たどる。絞る道と全部たどる道の結果が同じことを確かめるテスト用

### 値 (`SharePointValues`)

- 読む: `listItem.id` → `id`、`listItem.eTag` (無ければ `@odata.etag`) → `__spETag`、ほかは `fields` の中。値が無い・null・`""` は null。
  数値は JSON の数値か数値の文字。日時は時差つきの文字 → UTC の DateTime。日付だけの列は同じ文字を `TimeZone` の暦の日に。読めない値は例外 (別の値にしない)。
  日付だけの列は、`TimeZone` に直した時刻が 0 時かどうかを見ない (`TimeZone` がサイトの設定と違うと、黙って 1 日ずれることがある。0 時でなければ例外にする検査は 2026-12-15 に見送った。
  ほかのアプリが 0 時でない時刻を書いた行でリスト全体が読めなくなるおそれがあり、そういう値の保存のされ方が未確認のため。理由と確かめることは `Docs/TODO.md` の 1)
- 書く: 数値は JSON の数値、日時は `yyyy-MM-ddTHH:mm:ssZ`、日付だけの列は `TimeZone` のその日の 0 時を UTC にした時刻、null は JSON の null

### 書き込み (`SharePointConnector`)

- 作成: `POST items` に `{"fields":{...}}`。値が null の列と読み取り専用の列は送らない (レコードのコピーが読み取り専用の列の値も乗せてくるため)。`id` に値があれば例外。応答の `id` を decimal で返す
- 更新: キーは `id` だけ。先に行を読み (`GET items/{id}`)、`ExpectedVersion` と `Where` をメモリで確かめ、合えば `PATCH items/{id}/fields` に読んだ `eTag` を `If-Match` で付けて送る。
  412 / 404 は `IsUpdated = false`。読み取り専用の列が対象にあれば例外。書く列が無ければ送らずに true
- 削除: `DELETE items/{id}` (404 は無視)。`If-Match` は付けない (`ConnectorDeleteCommand` は版を持たない)
- トランザクションに入らない (1 件ずつ確定)

### 接続 (`GraphClient`)

- トークン: `POST https://login.microsoftonline.com/{tenant}/oauth2/v2.0/token` (`scope=https://graph.microsoft.com/.default`)。期限の 5 分前まで持ち回る。
  証明書のときは自前で作った JWT (`PS256`・`x5t#S256`) を `client_assertion` で送る
- 宛先は `https://graph.microsoft.com/` だけ (次ページの URL もここで始まるものだけ)。リダイレクトに従わない
- 401 はトークンを取り直して 1 回だけ送り直す。429 は読み書きとも待ってやり直す (4 回まで・`Retry-After` が 60 秒を超えたら待たずに失敗)。
  読み出しは 502 / 503 / 504・通信の失敗もやり直す。書き込みの 5xx・応答なしは `WriteResultUnknown` (やり直さない)。つながる前の失敗は書き込みでも `ServiceUnavailable`
- エラーの文言は Graph の `error.message` + HTTP のステータス + `error.code` + `request-id`。シークレット・トークンを入れない

### 定義のファイル (メタ情報。`SharePointMetadataFile`)

Pleasanter 版と同じ仕組み。ファイル名 `sharepoint.<データソース名>.metadata.json`。デザイナが `UpdateAsync` でプロジェクトのサーバー専用ファイル (本体の `DesignDataFileManager`) に書き、App.zip で配られ、
Web アプリは `FromDeployedDesign`、デザイナは `FromProject` で読む。ファイルを渡したコネクターは SharePoint に列の定義を取りに行かず、ファイルに無い表は「無い」。
リストの ID はファイルのものでなく接続文字列の `Lists` のものを使う。資格情報は書かない。

## 設計: Teams の通知 (`TeamsNotifier`)

- `POST users/{オブジェクト ID か UPN}/teamwork/sendActivityNotification` (UPN は URL のパスとしてエンコードする。メールアドレスの形でない・区切りの文字を含む宛先は送らない)。本文は `topic` (`source: text`・`value`・`webUrl`)・`activityType`・`templateParameters`・(あれば) `previewText`・`chainId`
- `webUrl` は Teams アプリのタブへのリンク `https://teams.microsoft.com/l/entity/{TeamsAppId}/{TabEntityId}?context={"subEntityId":"..."}` (context は URL エンコード)。
  `TeamsAppId` は配り方で違う (組織のアプリ = 組織のカタログの ID `teamsApp.id`・カスタム アップロード = マニフェストの `id`。REQ-01 の 52)。リンクが 2,048 文字を超えたら送らない (Windows の Teams が開けない。REQ-01 の 53)
- `templateParameters` の名前 `actor` は Teams の予約 (アプリ専用の呼び出しではアプリの名前が入る。REQ-01 の 51)。例・ひな型は `senderName`
- `SendAsync` は例外を投げずに結果 (`Sent` / `Failed` / `Unknown`) で返す (ホストのサービスは失敗で例外を投げない)。作るとき (`new`) の設定の誤りと、cancellationToken での取り消し (OperationCanceledException) だけは例外。やり直しの待ち時間は取り消しを見ない
- やり直すのは 429 だけ。応答なし・5xx は `Unknown`
- **メンション (Extras の RichText) への結線は、`TeamsNotifier` には無い (別のパッケージ `.Extras` の `TeamsMentionNotifier` がする。下)。** 経緯: `M365-Design.md` の 5 章の案 (Extras に通知先の口を足す) は Extras の変更が要る。メンションの機能は公開済み (Extras 0.38.0・Extras.Server 0.40.0・Extras.Designer 0.38.0 に型が入っていることを 2026-12-14 に確認) だが、そのとき公開されていたのはメールでの通知で、届け方を足す口は無かった。
  2026-12-14 に、Teams へ送る処理はこのリポに置き、Extras には届け方を差し込む口だけを頼むと決めた (依頼書は `Docs/ExtrasNotifierRequest.md`。Extras の変更は Extras の担当がする。進め方と残りは `Docs/TODO.md` の 3)。
  同じ日に、その口が Extras のブランチ `feature/mention` に実装された (`IPersonalNotifier`・`RichTextFieldDesign.MentionNotifiers`・`MentionApi` の 4 つ目の引数。その後、Extras 0.40.0 / Extras.Server 0.42.0 / Extras.Designer 0.40.0 として公開された)。
  このリポの側は、新しいパッケージ `Codeer.LowCode.Blazor.Connectors.M365.Extras` の `TeamsMentionNotifier` を作った (下)。Example にも組み込んだ (2026-12-15。下)。実物でも、Example の画面でメンションして保存 → Teams に届く → クリックで案件の画面、まで通った (2026-12-15。下の「実物のテナントで確かめたこと」)。
- `TeamsMentionNotifier` (`.Extras`): `PersonalNotification` 1 つ → `TeamsActivityNotification` 1 つ。宛先 = `RecipientAddress` (オブジェクト ID か UPN)・文面の値 = 送った人の表示名 (空なら `UnknownSenderName`)・
  題 = `TopicTextFormat` (既定はモジュール名)・タブに渡す値 = `SubEntityIdFormat` (`{ModuleName}`・`{RecordId}`・`{FieldName}`。パスの 1 区切りとしてエンコードして入れる。空なら渡さない)。題とタブに渡す値は、ホストが関数 (`CreateTopicText`・`CreateSubEntityId`) でも作れる。
  本文・レコードの値は載せない (Extras が渡さない)。`Kind` が `Mention` 以外は送らずに `Failed` (2026-12-15 に Extras の届け方の約束になった = 知らない種類は送らずに `Failed`。変えない)。例外を投げずに結果で返す (取り消しを除く)。状態を持たない (Extras は同じ届け方を別々の要求から同時に呼ぶ)。
  設定は作るときに写して確かめる (誤りは `M365Exception`)。`.Server` の internal は使わない (公開の `TeamsNotifier` だけ)
- Example への組み込み (2026-12-15。ブランチ `feature/teams-mention` で作り、同じ日に main へ入れた。`Docs/Example.md` の「メンションの通知を Teams に送る」): サーバーの `ExtrasApiTable` に `MentionApi`、届け方の対応表は `Extras/MentionNotifierTable.cs`
  (名前 `Teams`。設定 `M365Teams:ClientId` が空なら届け方なし)、設定は `M365Teams` (`TeamsNotificationSettings`。環境変数 `M365Teams__*` = `Live/` のテストと同じ名前) と `TeamsMention` (`TeamsMentionNotifierSettings`)。
  デザインは、候補用のユーザーモジュール `Member` (`AppUser` は自分の行しか読めない)・案件の「連絡」の欄 `Discussion` (RichTextField。SharePoint の複数行のプレーン テキストの列)・候補の一覧 `MentionCandidates`。宛先の項目はユーザーの「メール」

## Designer

Pleasanter 版と同じ形 (`SharePointDesignerInitializer`)。

| 呼ぶもの | 呼ぶ所 | 内容 |
|---|---|---|
| `Initialize(DesignerEnvironment)` | `OnStartup` の `base.OnStartup(e)` より前 | `SpecDocs/*.md` を `SpecDocCatalog` に登録する (ai-refresh が `_specs/SharePoint.md` に書き出す) |
| `Setup(DesignerEnvironment)` | `base.OnStartup(e)` の後 | メニュー Tools > SharePoint のメタ情報を更新 とデザインチェックの案内 (メタ情報が無い・接続文字列の誤り) |
| `CreateConnectors(dataSources)` | `IDbAccessorFactory` の実装 | 接続ごとの `new SharePointConnector(connection, SharePointMetadataFile.FromProject(プロジェクトのフォルダ))` |

接続文字列が誤っているデータソースは `CreateConnectors` が飛ばす (例外にするとプロジェクトを開いた時点でデザイナが止まる)。
`SpecDocs/SharePoint.md` には**ライブラリの仕様だけ**を書く (ホストの挙動は書かない)。

## 守ること

- 実物のテナントの接続情報 (テナント・クライアント ID・シークレット・証明書・サイトとリストの ID) は、リポジトリの外 (ユーザー シークレット・環境変数・Git に入らないファイル) に置く。
  `Live/` のテストを足すときは、設定が無ければ飛ばす (`Assert.Ignore`) 形にして、値の実物をコード・テストの期待値・記録した応答に残さない
- 実物のテナントで分かったことは、このファイルの「確認済み・未確認・未実装」と `Docs/TODO.md` に反映する (REQ-01 の項目の番号で)。応答を記録するときは ID・名前を伏せる
- 本体・Extras はそれぞれのリポで変える (このリポから直接編集しない)。足りない口はユーザーに相談
- ホストに置くべきもの (Controller・DI の要求) をライブラリに持ち込まない
- 実物のテナントで確かめていないことを「確認済み」と書かない
- 公開リポジトリ。テナント名・ID・シークレット・証明書・接続文字列・利用者名の実物をコード・テスト・ドキュメント・ログ出力に書かない (例は `contoso` と作り物の GUID)
- 文書 (README・Docs・CLAUDE.md・コメント) は日本語。会社名の表記は Codeer

## 確認済み・未確認・未実装 (2026-12-16 時点)

### 確かめたこと

- 偽物の Microsoft Graph を相手にした自動テスト (設定・列の定義・読み出し・書き込み・接続・メタ情報・Teams の通知・メンションの通知を Teams に出す届け方。145 件)
- 実物の 5,100 行のリストを相手にした自動テスト (`LiveBig/`。4 件。2026-12-11 に全部成功。数値の境界を広げた後の 2026-12-16 にも、main (公開版の Extras・本体 1.4.1) で全部成功 = 12 分半。名指しで流す)
- 実物のテナントを相手にした自動テスト (`Live/`。33 件。2026-12-16 に、main (公開版の Extras 0.40.0 / Extras.Server 0.42.0 / Extras.Designer 0.40.0・本体 1.4.1) で通しで流して全部成功・スキップなし = 証明書・リストだけのアプリのテストも流れた。その前の通しは 2026-12-14 の 32 件。下の「コネクターを実物につないだ」・「証明書での接続」・「リストだけのアプリでコネクターをつないだ」)
- `.Server`・`.Test` のビルド (dotnet CLI)、`.Designer`・Example・`.DesignerTest` のビルド (VS の MSBuild)
- デザイナの画面で、メニュー「SharePoint のメタ情報を更新」が実物から取って成功し、その後のデザインチェックに SharePoint 関係の指摘が出ないこと (2026-12-11。Example のデザインで担当者が確認)
- Example へのメンションの通知の組み込み (2026-12-15。実物には送っていない): Example のサーバー (dotnet CLI)・デザイナ (VS の MSBuild) のビルド、デザイナの CLI のデザインチェック
  (メタ情報に連絡の列を足した写しで指摘 0 件・宛先の項目の名前を誤ると `RichTextFieldDesign:12`・メタ情報を取り直す前は `DesignCheckContext:13` = 列が無い)、作り物の設定でのサーバーの起動 (設定 `M365Teams`・`TeamsMention` の読み込み)
- デザイナの GUI テスト (`.DesignerTest`。5 件。2026-12-11 に全部成功。Extras を上げた後の 2026-12-15 にも成功): メタ情報が無いときのデザインチェックの案内と行のダブルクリック・メタ情報があるときは案内なし・`Lists` が空なら案内なし・
  接続文字列が誤りでもプロジェクトを開けて、デザインチェックに誤りが 1 件 (シークレットは出ない)・メニューの更新はエラーの表示

### 実物のテナントで確かめたこと (2026-12-08〜14。開発者プログラムのサンドボックス)

- `Sites.Selected` (アプリケーションの許可・管理者の同意済み) の実行用のアプリ: 付与の前はサイトのリストの一覧が 403 (`accessDenied`)、
  付与用のアプリ (`Sites.FullControl.All`) が `POST sites/{siteId}/permissions` で `write` を付与 (201) した後は 200。付与していないサイト (ルート) は 403 のまま (44・47)
- `Sites.Selected` の実行用のアプリでも、付与したサイトならパスからの解決 (`GET sites/{ホスト名}:/sites/{名前}`) が 200 で `id` を返した (46)
- 付与用のアプリ (`Sites.FullControl.All`) で、パスからのサイトの解決と `sites/root` が 200 (46)
- 実行用のアプリで、検証用のリスト `ClbTest` の列の定義・行 (`items?$expand=fields`・`items/{id}?$expand=fields`) が 200。読み出しは `Sites.Selected` + `write` の付与で通る (44)
- 列の定義: ファセットの綴りは前提どおり (2)。空のリスト (Blank list) の Title は既定で `required: false`。
  隠していないシステムの列 (`ItemChildCount`・`FolderChildCount`・`_ComplianceFlags` など。`readOnly`) が `lookup` のファセットを持って返る (`listId` が空・`AppPrincipals` のものがある)
- 行の値 (画面で入れた値と比べた):
  - 日付のみの列は、サイトのタイムゾーン (東京) のその日の 0 時を UTC にした `Z` の文字 (例: 12/10 → `2026-12-09T15:00:00Z`)。日付と時刻の列は UTC の `Z` の文字 (14)
  - 値の無い列は `fields` に項目が出ない (`null` では返らない)。複数の参照は空なら `[]` (15)
  - `id`・`〜LookupId` は文字 (`"1"`)。`eTag` は外側の二重引用符を含み、`@odata.etag` と同じ値 (12・13)
  - 数値の集計値は、桁区切りの付いた文字 (`"2,469.12"`)。値が無い行は `"0"`
  - システムの参照の列は `〜LookupId` ではなく列名のまま文字で返る (`"ItemChildCount":"0"`・`"_ComplianceFlags":""`)。`AppAuthor`・`AppEditor` は返らない
  - 複数の参照・複数のユーザーは `LookupId`・`LookupValue` (ユーザーは `Email` も) の配列、複数選択は文字の配列、ハイパーリンクは `Description`・`Url` のオブジェクト
- `$expand=fields` だけで、このリストの列 (ハイパーリンク・複数の参照 / ユーザー・集計値を含む) は値のあるものが全部返った (10。ほかのリスト・列の種類では見ていない)
- 2026-12-09 (検証キットの A01a〜c・A02・B10a〜c。`ClbTest`):
  - `hidden` と列の数 (1): `$select` なし → 42 列 (全部 `hidden: false`。プロパティは返る)。`hidden` 抜きの `$select` → 同じ 42 列 (`hidden` のプロパティなし)。
    `hidden` 入りの `$select` (コネクターの要求) → 103 列 (同じ 42 列 + `hidden: true` の 61 列)。**「`hidden` は選ばないと返らない」という元の前提は誤りで、`hidden` を選ぶと隠し列の定義が足される。**
    42 列の `readOnly`・`required`・`indexed`・ファセットは 3 つの要求で同じ
  - ファセットの中身 (2): 1 行テキストは `text.textType` が無い (`allowMultipleLines: false`)、複数行は `textType: plain` / `richText`。数値は `number`、通貨は `currency` (`locale`)、
    日付は `dateTime.format: dateOnly` / `dateTime`、選択肢は `choice.displayAs: dropDownMenu` / `checkBoxes`。集計値は `calculated` (`formula: "=Amount*2"`・`outputType: number`) で `readOnly: true`
  - ファセットの無い列 (7): ハイパーリンク (`Link`)・`LinkTitle`・`LinkTitleNoMenu`・`ID`・`ContentType`・`Attachments`・`Edit`・`DocIcon`・`_IsRecord`。
    `hyperlinkOrPicture`・`geolocation`・`term`・`thumbnail` を `$select` に書いても、どの列にも返らなかった (A02)
  - 隠していない `readOnly` のシステムの列でファセットのあるもの (表に出る): `_ColorTag`・`ComplianceAssetId`・`_UIVersionString` (text)・`Created`・`Modified` (dateTime)・`Author`・`Editor` (personOrGroup)
  - 列を名指しした `$expand=fields($select=...)` (10): 名指しした列だけが返る。`Parent`・`Owner` と書くと表示の値 (文字) が返り、`ParentLookupId`・`OwnerLookupId` は名指ししないと返らない。
    `$expand=fields` だけのときは逆 (`〜LookupId` が返り、表示の値は返らない)。両方に共通の列の値は 15 行とも同じ
  - ID の型 (12): 行の `id`・`fields.id`・`〜LookupId` は文字、複数の参照 / ユーザーの配列の中の `LookupId` は JSON の数値。数値の列は整数でも小数点つき (`10.0`)
- 2026-12-09 の `$filter` (`ClbTest`・15 行。`items?$filter=...&$expand=fields`。どれも 200):
  - インデックス付きの文字の列の `eq` (31): `fields/Code eq 'FULL-1'` で 1 行。`'` を重ねた `'コード''&#%'` も 1 行 (`&` `#` `%` は URL エンコードして送った)
  - 文字の `eq` の照合 (33): **大文字・小文字・全角・半角・ひらがな・カタカナを区別しない。** `'A'`・`'a'`・`'Ａ'` のどれでも `A`・`a`・`Ａ` の 3 行、`'か'`・`'カ'`・`'ｶ'` のどれでも `か`・`カ`・`ｶ` の 3 行が返った。
    SharePoint の方が広く返すので、メモリの絞り直し (区別する) で落とす行は無い (前提どおり)
  - インデックス付きの数値の列 (31): `fields/Area eq 10` と `fields/Area eq '10'` のどちらも同じ 2 行
  - 参照の ID (35): `fields/ParentLookupId eq '1'` と `fields/ParentLookupId eq 1` のどちらも、親が 1 の 3 行 (インデックス付きの参照の列)
- 2026-12-09 の書き込み (`ClbTest` に使い捨ての行を 1 つ作って消した。実行用のアプリ = `Sites.Selected` + `write` の付与。44):
  - 作成 (20): `POST items` に `{"fields":{...}}` で 201。応答の `id` は文字。応答の `fields` に、送った列のほか `Active` (既定値)・`Calc` も入る
  - 更新 (21・29): `PATCH items/{id}/fields` で 200 (`If-Match` なし)。1 列だけ送るとほかの列は変わらない。行の `eTag` は更新のたびに変わる。
    文字・数値・通貨・日付のみ・日時 (`Z` の文字)・選択肢・はい / いいえ・`ParentLookupId` (JSON の数値で送り、読むと文字)・`OwnerLookupId` が書けた
    (**ユーザーの列 (1 人) の `〜LookupId` は Graph では書ける。** コネクターも 2026-12-14 に書けるようにした)
  - 空にする (25): **`null` はどの種類でも 200 で、読み直すと `fields` に項目が無くなる** (文字・複数行・数値・通貨・日付のみ・日時・選択肢・参照・ユーザー・はい / いいえ)。コネクターの「null は JSON の null」で合っている。
    `""` は文字・複数行・選択肢だけ 200 で空になり、数値・通貨・日付・日時・参照・ユーザー・はい / いいえ は 400 `invalidRequest` (`Invalid request`) で値は変わらない。
    はい / いいえ を `null` にすると、既定値には戻らず項目が無くなる
  - 削除: `DELETE items/{id}` で 204。その後の `GET items/{id}` は 404 `itemNotFound`
  - はい / いいえ の列の絞り込み (`Active`。インデックスなしなので `Prefer: HonorNonIndexedQueriesWarningMayFailRandomly` を付けて 200。「はい」15 行・「いいえ」1 行・値なし 1 行で見た):
    **`true`・`false` のリテラルはどちらも「いいえ」として扱われる** (`eq true` も `eq false` も「いいえ」の 1 行、`ne true` も `ne false` も「いいえ」以外の 16 行)。
    `eq 1` は「はい」の 15 行、`eq 0` は「いいえ」の 1 行 (値なしの行は入らない)、`eq null` は値なしの 1 行。コネクターは Bool の条件を SharePoint に渡していない (渡すなら `1`・`0` で書く)
  - はい / いいえ の列の値なし (API で `null` にした行) の画面での見え方: 一覧は空欄、編集の画面はチェックなしで、どちらも「いいえ」の行と見分けが付かない。
    一方、画面のフィルターは `(Empty)`・`No`・`Yes` の 3 つで値なしと「いいえ」を分け、グループ化も `Yes`・`No`・`Unassigned` の 3 つ。
    画面の並びは昇順 (No to Yes) で 値なし → いいえ → はい (**空の値が昇順で先**。いまは全部メモリで並べるので「空を昇順で後ろ」で約束どおり。`$orderby` を SharePoint に渡すなら、
    渡さない問い合わせのメモリの並びも SharePoint と同じ位置 (空が先) に揃えることになる。API の `$orderby` が画面と同じ順かは未確認。39)
- 2026-12-09 の版の確かめ (22。使い捨ての行): `If-Match` に読んだ `eTag` (`"<guid>,1"`。外側の二重引用符つき。`@odata.etag`・`fields` の `@odata.etag` と同じ値) をそのまま送ると 200、
  古い版だと 412 `resourceModified` で値は変わらない。`If-Match: *` は 200。**二重引用符を外した値は、今の版でも 409 `resourceModified`**。`DELETE` も `If-Match` を見る (古い版で 412・行は残る)
- 2026-12-09 の書けない列・値 (26。使い捨ての行。どれも行は変わらず `eTag` も変わらない):
  - 読み取り専用の列 (`Created`・`Modified`・`Author`・`AuthorLookupId`・`Calc`・`LinkTitle`・`_UIVersionString`) は 403 `accessDenied` (`Field 'X' is read-only`)。
    書ける列と一緒に送っても全体が 403 で、書ける列も変わらない
  - 無い列・`id` は 400 `invalidRequest` (`Field 'X' is not recognized`)。数値の列に数値でない文字 (`"abc"`) は 400 (`Invalid request`)。ハイパーリンクにオブジェクトを送ると 400
  - Graph では書けたもの (コネクターは書き込み不可・対象外のまま。2026-12-14 に担当者と見送りと決めた): 書式つきの複数行 (`Rich`。HTML の文字を送ると `ExternalClass…` の div で包まれて保存される)・
    複数選択 (`"Tags@odata.type":"Collection(Edm.String)"` を付けた配列。付けないと 400)・複数の参照 (`"ParentsLookupId@odata.type":"Collection(Edm.Int32)"` と ID の配列)
  - **確かめずに通るもの**: 選択肢に無い値 (`Rank: "Z"`)・相手の無い参照の ID (`ParentLookupId: 999`。読むと `"999"`) は 200 で保存される
  - 別の書き方も通る: 数値の列に数値の文字 (`"12.5"`)、日付のみの列に `"2026-12-10"` (サイトのタイムゾーンのその日 = `2026-12-09T15:00:00Z` になる)、日時の列に時差つき (`+09:00`。UTC に直って保存)
  - アプリが作った行の `AuthorLookupId` は `"1073741822"` (利用者の番号ではない)
- 2026-12-09 の `$filter` の続き (37 ほか。`ClbTest`・17 行):
  - 日付・日時のリテラルは**単一引用符で囲んだ文字** (`fields/ContactAt ge '2026-12-31T15:00:00Z'`)。`eq`・`ge`・`lt` が通る。時差つき (`'…+09:00'`) も通る。
    引用符なしは 400 `invalidRequest`、`datetime'…'` は 400 `BadRequest`。**日付だけ (`'2027-01-01'`) はサイトのタイムゾーンのその日の 0 時**として比べられる (日付のみの列・日時の列とも)
  - インデックス付きの列: `gt`・`ge … and … lt`・`ne`・`eq null`・`startswith(fields/Code,'CHILD')`・同じ列の `or`・インデックス付きの 2 列の `and` (`Area eq 20 and Code eq '…'`) が 200 で、行の集合は期待どおり。
    インデックス付きの列とインデックスの無い列の `and` は 400 (インデックスの無い列があるだけで断られる)
  - **`ne` は値なしの行を含む** (`Area ne 10` に Area の無い行が入る。SQL の 3 値の論理と違う。メモリの評価より広いので絞り直しで落ちる)。`Code ne 'A'` は `A`・`a`・`Ａ` を除く (照合は `eq` と同じ)
  - インデックスの無い列は、`Prefer: HonorNonIndexedQueriesWarningMayFailRandomly` を付ければ 200 (17 行のリストで。大きいリストでは見ていない)
- 2026-12-09 の `$orderby` (39。`ClbTest`・17 行):
  - インデックス付きの列 (`fields/Area`・`fields/Code`・`desc`・2 列) は 200。インデックスの無い列は `$filter` と同じ 400 で、`Prefer` を付ければ 200
  - **空の値は昇順で先・降順で後** (数値・文字・日時・日付のみ・はい / いいえ のどれも。画面の並びと同じ)。同じ値の中は行の ID の昇順
  - 文字の並びは `A`・`a`・`Ａ` → `CHILD-…` → `FULL-1` → `か`・`カ`・`ｶ` → `コード…` (大文字・小文字・全角・半角・かなの種類を区別しない順。.NET の序数の並びと違う)
  - `$orderby` と別の列の `$filter` は一緒に書ける (どちらもインデックス付きの列で 200)
  - `$orderby=id desc` は 200 だが**効かない** (ID の昇順のまま)。`fields/id desc` は 400 (`A provided field name is not recognized`)
- インデックスの無い列を `$filter`・`$orderby` に書いたとき (32。`Prefer` なし): `fields/Title eq 'Full'` は 400 `invalidRequest` (`Field 'Title' cannot be referenced in filter or orderby as it is not indexed. Provide the 'Prefer: HonorNonIndexedQueriesWarningMayFailRandomly' header ...`)
- 2026-12-09: `ClbTest` に画面で入れた 15 行の値の表 (`Docs/Details/ClbTestRows.md`) と API で読んだ値が全部一致 (14・15)。
  数値・通貨は JSON の数値、はい / いいえ は JSON の真偽値、複数行テキストの改行は `\n`、書式つきは外側に `ExternalClass…` の div が付いた HTML、記号 (`'` `&` `#` `%`) と全角・半角はそのまま。
  ユーザーの列 (1 人) の `〜LookupId` は、複数のユーザーの列の同じ人の `LookupId` と同じ値。はい / いいえ の列は、何も入れない行で `true` (列の既定値)。
  日本語の表示名で作った列の内部名 (`_x62c5__x5f53_…`) は `_` で始まるので内部名の条件に合う (表に出る)
- 2026-12-09: 5 つのリスト (`ClbTest`・`ClbTestParent`・Customers・Orders・Many) の `items?$expand=fields` が実行用のアプリで 200 (行の無いリストは空の `value`)
- Teams (2026-12-09): API の許可を付けていないアプリの登録 + マニフェストの `TeamsActivity.Send.User` (`webApplicationInfo.resource` は `api://<クライアント ID>`) の Teams アプリを組織のアプリとして上げ、
  利用者が自分で入れた後、その利用者の UPN 宛ての `sendActivityNotification` が 204。通知はすぐアクティビティに出た (51・55)。
  文面は 3 行: `templateText` に `senderName` を入れたもの・`previewText`・`topic.value`。組織のアプリの `TeamsAppId` (Teams 管理センターのアプリ ID) はマニフェストの `id` と別の値で、
  その ID のリンクのクリックで Teams アプリが開いた (52。このときのタブは仮のページ)
- Teams のタブ (2026-12-11。52・53): 確認用のページ (`Docs/TeamsApp/TabCheck/index.html`。Teams の JavaScript SDK で `context.page.subPageId` を画面に出す) を GitHub Pages に置き、
  マニフェストの `contentUrl`・`validDomains` をそのホストにして版を上げ、Teams 管理センターで組織のアプリを更新した。利用者 A の Teams に新しい版が反映され、
  通知のクリックでタブにそのページが開き (GitHub Pages のページは Teams の iframe で開けた)、`subPageId` に通知の `subEntityId` (`env-check-2`)、`page.id` に `app` が出た (利用者 A の画面で担当者が確認)。
  アプリを更新する前に送った通知 (`env-check-1`・`Live/` のテストの `/live-test/1?x=1&y=あ`) から開いても、新しいページが開いて値が渡った
- Teams の通知から Example の目的の行まで (2026-12-14。53): 確認用のページに「アプリで開く」ボタンを足した (`subEntityId` がアプリの中のパスの形のときだけ出す。マニフェストは変えていない)。
  `subEntityId` を `/Main/Project/2` にした通知 (204) のクリックで、タブのページに `http://localhost:5085/Main/Project/2` とボタンが出て、ボタン (`app.openLink`) でブラウザに Example の案件 2 の詳細の画面が開いた
  (Teams は Web 版。Example は同じ PC の `http://localhost:5085`。利用者 A の画面で担当者が確認)。**`app.openLink` は `http://localhost` の URL も開く**
- Example を Teams のタブの中 (iframe) に出す形 (2026-12-14。61): Example を `start-example.ps1 -TeamsTab` (`https://localhost:7137`・Cookie を `SameSite=None; Secure`・`X-Frame-Options` なし・`Content-Security-Policy: frame-ancestors` に Teams のホスト) で動かし、
  タブだけの別の Teams アプリ (`contentUrl` = `https://localhost:7137/teams-tab.html`・`validDomains` に `localhost:7137`。通知の許可なし) を管理者が Teams 管理センターで上げ (**`localhost` のタブのマニフェストは受け付けられた**)、利用者 A が入れた。
  タブの中に Example のログインの画面が出て、**タブの中で Cookie 認証のログインができ**、取引先・案件の画面を見られた (Teams の SDK の認証の口は使っていない)。
  **通知用のアプリの通知の `webUrl` を別の Teams アプリのタブにしても 204** で、クリックでそのアプリのタブに切り替わり、`subEntityId` (`/Main/Project/2`) の画面 (案件 2 の詳細) がタブの中に出た (Teams は Web 版・同じ PC。利用者 A の画面で担当者が確認)。
  タブを出す前に、ブラウザーが「このデバイス上の他のアプリとサービスにアクセスする」の確認を出した (許可して進めた)。再読み込みの後もログインが残るか・サード パーティの Cookie を止めたブラウザ・公開のホストは見ていない
- 通知の `activityType` がマニフェストに無い名前のとき (2026-12-14): 400 `BadRequest` (`Specified activity with type '<名前>' could not be found in the app manifest.`)
- Teams アプリを入れていない利用者への送信 (2026-12-14。56 の一部): 通知用のアプリ (API の許可なし・リソース固有の同意だけ) で、アプリを入れていない利用者 B 宛てに送ると **403 `Forbidden`**
  (`Missing role permissions on the request. API requires one of 'TeamsActivity.Send, TeamsActivity.Send.User'. Roles on the request ''. Resource specific consent grants on the request ''.`)。
  同じ要求が利用者 A 宛てなら 204。宛先は、リストのユーザーの列が返す利用者 B の `Email` を UPN として使った。`TeamsNotifier` ではこれが `Failed`・`Forbidden` になる (2026-12-15 に、Example のメンションの通知で実物の `TeamsNotifier` が `Failed` と同じ文言を返すことを確認。下。エラーの種類 `Forbidden` はログに出ないので見ていない)
- テナント全体の `TeamsActivity.Send` (2026-12-14。56。通知用のアプリに一時的にアプリケーションの許可 `TeamsActivity.Send` を足して同意し、トークンの `roles` に入ったことを見てから送った): アプリを入れていない利用者 B 宛ては**やはり 403 `Forbidden`**
  (`Application with AAD App Id '<クライアント ID>' is not authorized to generate custom text notifications about '/v1.0/users/<UPN>/teamwork/…sendActivityNotification' to the recipient. Ensure that the expected Teams app is installed in the target scope (user, team, or chat).`)。
  アプリを入れている利用者 A 宛ては 204。公開資料のとおり、全体の許可でも宛先にアプリが入っていることが要る。**この文言にはクライアント ID と宛先の UPN が入る** (`TeamsNotificationResult.Message` にそのまま出る。シークレットは入らない)
- インデックスの無い参照の列の絞り込み (2026-12-14。35。`ClbTest` に参照の列 `ParentNoIndex` (インデックスなし) と使い捨ての 3 行を足して確かめ、行と列を消した。列の追加と削除は付与用のアプリ):
  `fields/ParentNoIndexLookupId eq '<ID>'` は、`Prefer` なしで 400 `invalidRequest` (ほかのインデックスの無い列と同じ文言)、`Prefer: HonorNonIndexedQueriesWarningMayFailRandomly` を付けると 200 で、その親の 2 行だけが返った。
  ID を数値で書いても 200 (もう 1 つの親の 1 行)。19 行のリストで見ただけで、大きいリストでは見ていない。コネクターはインデックスの無い参照の列を渡さない (全部読む) ので、動きは変わらない
- 付与が `read` だけのアプリ (2026-12-14。44。`Sites.Selected` の同意 + 検証用のサイトへの `read` の付与だけの、別のアプリの登録。`ClbTest` と使い捨ての行で):
  読み出し (リストの一覧・列の定義・行の一覧・行 1 つ) は 200。**書き込みは作成・更新 (`PATCH items/{id}/fields`)・削除のどれも 403 `accessDenied` (`Access denied`)** で、行は変わらない (`eTag` も同じ)。
  `$batch` の中の作成は、`$batch` そのものが 200 で、中の要求が 403。付与していないサイト (ルート) は 403。コネクターをこのアプリでつないだときの見え方 (例外の種類) は、実物では流していない
- 列の検証と一意の値 (2026-12-14。28。付与用のアプリで使い捨てのリストを `POST lists` で作り (列に `validation.formula: "=[QtyCheck]>=0"`、別の列に `indexed: true`・`enforceUniqueValues: true`)、実行用のアプリで行を書いて、リストを消した):
  - **列の検証は Microsoft Graph の書き込みでも効く** (必須と違う)。式に合わない値の作成・更新は 400 `invalidRequest`
    (`List data validation failed. Failure 1 - FieldName:"QtyCheck", FailureMessage: "列の検証に失敗しました。"`。**どの列かが文言に入る**)。行はできず、更新では値が変わらない。値を入れない作成は通る
  - **一意の値も効く**。同じ値の作成・同じ値への更新は 400 `invalidRequest` (`One or more fields with unique constraints already has the provided value.`。どの列かは言わない)。
    大文字・小文字だけ違う値 (`EXISTS` と `exists`) も同じ値として断られる。値の無い行は 2 つ以上作れる
  - リストの作成に書いた `validation` は効いたが、列の定義を読み直すと `validation` は null で返った (`$select` に書いても)。`validation.descriptions` に書いた文言は応答に出ず、SharePoint の既定の文言だった。
    `enforceUniqueValues`・`indexed` は読み直しても true
  - リストの検証 (リスト全体の式) は見ていない (Microsoft Graph で設定する口を確かめていない)。コネクター・Example を通したときの画面の文言も見ていない
- `Lists.SelectedOperations.Selected` (2026-12-14。45。この許可だけを同意した別のアプリの登録。付与用のアプリで使い捨てのリストを作り、`POST sites/{siteId}/lists/{listId}/permissions` に `{"roles":["write"],"grantedTo":{"application":{"id":"<クライアント ID>"}}}` で付与 (201) して、最後にリストを消した):
  - 付与したリスト: リストそのもの・列の定義 (コネクターと同じ `$select`)・行の一覧 (`$expand=fields`・`$top`)・行 1 つ・`$batch` の中の読み出し・行の作成・更新・削除が全部通った (コネクターが送る要求の形は全部。コネクターそのものをこのアプリでつないでは流していない)。
    リストを表示名で指す (`lists/<表示名>/items`) のも 200
  - **付与していないリストは、エラーにならずに「0 行」で返る**: 同じサイトの `ClbTest` (17 行) の行の一覧が 200 で `value` が空、行 1 つは 404 `itemNotFound`、行の作成は 403 `accessDenied`。
    **列の定義は付与していないリストでも 200 で全部 (42 列) 返り、サイトのリストの一覧も 200 で全部のリスト (10 個) の名前が返った** (使い捨てのリストを消した後も 200)。サイトそのもの (`GET sites/{siteId}`) とルートのサイトは 403
  - リストへの付与は権限の継承を切る: 付与の後のリストの付与の一覧に、サイトのグループ (所有者・メンバー・閲覧者) の権限がリストの側に写って並んだ。サイトへの `write` を持つ実行用のアプリは、その後もそのリストを読めた
  - だから、この許可でつなぐときは、接続文字列の `Lists` に付与していないリストを書いても例外にならず、行が無いように見える
  - 同じ日に、**リストだけのアプリでコネクターをつないだ** (`Live/LiveListScopedTest`。検証用のリスト Customers にそのアプリへの `write` を付与し、Orders には付与していない):
    付与した Customers は、コネクターで読めて (インデックス付きの列の一致・行の ID の指定・全部)、作成・更新・削除ができた。付与していない Orders (実行用のアプリでは行が読める) は、**コネクターでも例外にならず 0 行**。
    この付与で、検証用の Customers は権限の継承が切れた (実行用のアプリでは今までどおり読み書きできる)
- ユーザーの列 (1 人) の書き込み (2026-12-14。コネクターが `readOnly` でないユーザーの列を書けるようにした): 実物の `ClbTest` の `Owner` に、コネクターで作成・`null` で空にする・更新ができ、
  Microsoft Graph で直接読み直した値と一致 (`Live/LiveWriteTest`。書いた値は、既にある行の `OwnerLookupId` を借りた)。登録者・更新者 (`AuthorLookupId`・`EditorLookupId`) は `readOnly` なので書き込み不可のまま
- 証明書での接続 (2026-12-14。43): 自己署名の証明書 (RSA 2048・秘密鍵は書き出せない設定で `CurrentUser\My`) の公開鍵を実行用のアプリの登録に上げ、接続文字列をシークレットなしの `ClientCertificateThumbprint` にして、
  コネクターで実物のリストを読めた (`Live/LiveCertificateTest`。環境変数 `M365Test__CertificateThumbprint` が無ければ飛ばす)。コネクターが自分で作るアサーション (`PS256`・`x5t#S256`・`aud` = トークンのエンドポイントの URL) を Microsoft Entra ID が受け付けた。
  同じ日に、同じ証明書を通知用のアプリの登録にも上げ、`TeamsNotifier` が証明書 (`ClientCertificateThumbprint`) で送って `Sent` (`LiveTeamsTest`。環境変数 `M365Teams__CertificateThumbprint` が無ければ飛ばす)
- 2026-12-11: **コネクター (`SharePointConnector`) を実物につないだ** (`Live/` のテスト 25 件が成功。リスト Customers / Orders / Many。接続は実行用のアプリ = `Sites.Selected` + `write`・シークレット):
  - 列の定義 → 表の定義 (種類・読み取り専用・インデックス・選択肢・参照の相手の表名)。システムの参照の列を入れない修正の後、列名の重複なし
  - 読み出し: 値の型と空の値・行の ID の指定 (無い行は 0 行)・インデックス付きの文字 / 数値の一致 (`'` `&` `#` `%` を含む値も。大文字・小文字の違う行はメモリの絞り直しで落ちる)・
    メモリでの比較 (部分一致・空・数値・日付のみ・日時・はい / いいえ)・並び・205 行のリストの次ページ (`@odata.nextLink`。11)・ページ・`MaxRows` の例外・結合 (相手の無い参照は空)・一覧をまたぐ条件・集計。
    条件を渡す道と全部たどる道 (`ForceFullScan`) の結果が同じ
  - 書き込み: 作成 (Graph で直接読み直した値と一致。日付のみ = サイトのタイムゾーンの 0 時・日時 = UTC・参照の ID)・部分更新・`null` で空にする (どの種類も `fields` から項目が消える)・
    読み取り専用の列を送らない / 更新で例外・削除 (その後の GET は 404)・無い行の更新は false・`__spETag` の楽観ロック (古い版・別の経路の更新の後は失敗して値は変わらない)
  - メタ情報のファイル: 実物の定義を保存して読み戻すと同じ。ファイルを渡したコネクターで読み出せる。資格情報・テナントの ID は書かれない
  - `TeamsNotifier.SendAsync` が `Sent` (利用者 A の UPN 宛て。通知は利用者 A の Teams に届いた)
- 2026-12-11: コネクターが参照の列の ID の一致を `$filter` (`fields/CustomerLookupId eq '<ID>'`) で渡すようにし、`Live/` で、渡す道と全部たどる道の結果が同じことを確認 (Orders。相手のある ID・相手の無い ID・子の無い親。参照が空の行は入らない。35)
- 2026-12-11: コネクターがインデックス付きの数値の列の範囲を `$filter` で渡すようにし、`Live/` で、渡す道と全部たどる道の結果が同じことを確認 (Customers の `Area`。`gt`・`le`・`ge … and … lt`。値の無い行は入らない。37)。
  同じ日に、Customers の `Since` (日付のみ)・`LastContact` (日時) に画面でインデックスを付け、日付・日時の一致と範囲 (日付のみの列は境界を 1 日広げた `ge … and … le …`、日時は `eq`・`gt`・`ge … and … lt …`) でも同じことを確認
- 2026-12-11: コネクターが同じ列の「値のどれか」を `or` でつないで渡すようにし、`Live/` で、渡す道と全部たどる道の結果が同じことを確認
  (Orders の参照の ID 4 つ (子の無い親・相手の無い ID を含む)・Customers の文字 3 つ (`'` `&` `#` `%` を含む値・無い値)・数値 2 つ)
- 2026-12-11 の **5,100 行のリスト** (18。検証用の Customers に 5,100 行を入れて Microsoft Graph に直接送り、後で消した。行数はどれも入れたデータから数えた数と一致):
  - 全件の読み出し (`items?$expand=fields`) は 200 行ずつ 26 ページで 5,100 行 (17 秒)。`$top=2000` は 3 ページ・`$top=5000` は 2 ページ (5,000 + 100) で、どちらも 8 秒ほど。しきい値のエラーにならない
  - インデックス付きの列の `$filter` はどれも 200: 文字の一致 (102 行)・値のどれか (3 つ = 306 行、20 = 2,040 行)・数値の一致・数値の範囲 (102 行、半分 = 2,499 行、ほぼ全件 = 5,049 行。値の無い行は入らない)・
    日付のみの列の範囲・日時の列の範囲。**結果が 5,000 行を超える絞り込みも、次ページをたどれば全部返る**
  - インデックスの無い列の `$filter` は、`Prefer` なしで 400 (17 行のリストと同じ)。`Prefer: HonorNonIndexedQueriesWarningMayFailRandomly` を付けると 5,100 行でも 200 で、合う 1 行が返った (2 ページ目が 0 行)。
    インデックス付きの列の一致 + インデックスの無い列の比較 (`Prefer` あり) も 200
  - `$orderby`: インデックス付きの列は昇順・降順とも 200 (3 ページまで見た)。インデックス付きの列の `$filter` と一緒でも 200。**インデックスの無い列の `$orderby` は、`Prefer` を付けても 422 `notSupported` (リスト ビューのしきい値を超えている)**
  - 5,100 行の作成は `$batch` (20 個ずつ) で 397 秒。待ち (429 など) は 2 回、`$batch` の中で受け付けられず 1 つずつ送り直した要求は 12 件
- 2026-12-11: コネクターが行の一覧を `$top=2000` で読むようにした。`Live/` で、`$top=60` にして 205 行を次ページ 3 回で全部読めること・既定で 1 回で読めることを確認 (11)
- 2026-12-11: **5,100 行のリストをコネクターで読んだ** (`LiveBig/` の 4 件が成功。18): `MaxRows` を 10,000 にすると全件 (2,000 行ずつ 3 回) を重複なく読める。既定の `MaxRows` (5,000) では全部読む問い合わせはコネクターの例外で、
  インデックス付きの列で絞る問い合わせは通る。一致・値のどれか・数値の範囲 (結果が 2,499 行のものも)・日付のみの範囲と一致・日時の範囲・インデックスの無い列だけの条件の 9 通りで、渡す道と全部たどる道の行数が、入れたデータから数えた数と同じ
- 2026-12-11: **`$batch` の中で受け付けられなかった要求の `status` は 429** (5,100 行の作成で 21 件・削除で 56 件。`$batch` そのものは 200 で、中の要求ごとに 429 が返る。1 つずつ送り直すと通った)。
  コネクターの読み出しの `$batch` も、中の 429 を 1 つずつ送り直す作り (実物のコネクターの読み出しでは、中の 429 はまだ起きていない)
- 2026-12-11 の必須の列 (27。Title が `required: true` の `ClbSampleCustomers` で、使い捨ての行): **Microsoft Graph は必須を強制しない。** Title を入れない `POST items` が 201 (行の `fields` に Title が無い)、
  Title を `null` にする `PATCH` も 200。SharePoint の画面では必須の列を空にして保存できないので、API で作った行だけが必須の列を空にできる
- 2026-12-11 の文字の `eq` の照合の続き (33。Customers のインデックス付きの `Code` に 22 通りの値を入れて消した。保存で値は変わらない = 前後の空白もそのまま):
  - 同じとみなすもの: ひらがなとカタカナ (`は`=`ハ`)・全角と半角 (`１`=`1`、`ﾊﾞ`=`バ`=`ば`)・合成済みと結合文字 (`ば`=`は`+結合濁点、`é`=`e`+結合アクセント)・末尾の空白 (`x`=`x `)・`ß`=`ss`
  - 区別するもの: 濁点・半濁点の有無 (`は`≠`ば`≠`ぱ`)・アクセントの有無 (`e`≠`é`)・長音とハイフンと母音 (`カー`≠`カ-`≠`カア`)・先頭の空白 (` x`≠`x`)・小書き (`つ`≠`っ`)
  - **どの値でも、その値の行そのものは必ず返った** (SharePoint が同じとみなす範囲は、メモリの序数の一致より広いか同じ)。「SharePoint が広めに返し、メモリで絞り直す」前提は 22 通りで崩れていない
- 2026-12-11: 実行用のアプリ (`Sites.Selected` + `write`) では、列の定義を変えられない (`PATCH lists/{id}/columns/{id}` に `{"indexed":true}` で 403 `accessDenied`)
- 2026-12-11 の `$batch` (41): `POST $batch` に `GET items/{id}?$expand=fields` を入れると 200 で、要求ごとの `status` (200・404 `itemNotFound`) と `body` が返る (実行用のアプリ)。応答の並びは要求の順と限らない (`id` で対応させる)。
  `Live/` の準備は `POST items`・`DELETE items/{id}` を 20 個ずつ `$batch` で送っている。
  同じ日に、コネクターが複数の行の ID を `$batch` で読むようにした。`Live/` で、無い行 (404) が混ざっても `$batch` の応答だけで読めて、1 つずつの送り直しが起きないことを確認 (`BatchFallbackCount`)
- 2026-12-11: 実行用のアプリ (`Sites.Selected` + `write` の付与) では、リストを作れない (`POST sites/{siteId}/lists` が 403 `accessDenied`)。行の読み書きはできる (44)
- 2026-12-11 の Example: 付与用のアプリ (`Sites.FullControl.All`) で `POST sites/{siteId}/lists` (列つき)・参照の列の追加 (`POST lists/{id}/columns`。`lookup.listId`・`indexed: true`)・行の作成ができた (`Example/Data/setup-sharepoint.ps1`。担当者が実行)。
  その 2 つのリストに実行用のアプリでつなぎ、メタ情報の更新 (`Tools/UpdateMetadata`)・デザイナの CLI の `sql`・`deploy`・Web アプリの起動・ログイン・取引先と案件の一覧の API (案件は取引先の名前の結合つき) が 200 で、見本の行が返った。
  ブラウザの画面 (取引先・案件の一覧と詳細・編集の保存・新規作成・削除・取引先別の案件金額・案件の自由集計) は担当者が確認。「確認済」に触らずに作った行は、列の既定値 (いいえ) で保存された。
  同じ日に、絞り込みを広げた後の Example の画面 (一覧・検索・集計) と、保存の失敗の見え方を担当者が確認: 編集中に SharePoint の画面で同じ行を更新 →「他のユーザーが更新しています…」で止まり上書きされない (`__spETag` の楽観ロック)・
  行を削除 →「更新に失敗しました」・1 行テキストに 300 文字 → Microsoft Graph が 400 `invalidRequest` (`Invalid request`。どの列かは言わない) で保存されない
- 2026-12-11 の はい / いいえ の列の既定値: 画面で作った列は `defaultValue: {"value":"1"}` (はい) か `{"value":"0"}` (いいえ) を持つ。Graph で `boolean: {}` だけで作った列は `defaultValue` が null で、値を送らずに作った行は値なしになる (既定値がある列なら既定値が入る)。
  既にある列に `PATCH columns/{id}` で `defaultValue: {"value":"0"}` を送っても、エラーにならずに付かなかった (付与用のアプリ)。画面の列の設定は、既定値が無い列を「はい」と表示する。
  **列の作成 (`POST lists/{id}/columns`) に `defaultValue` を付けても、201 で列はできるが既定値は付かない** (使い捨てのリストで、はい / いいえ (`"1"`・`"0"`)・テキスト・数値・選択肢・日付のみ (固定の日と `formula: "=[Today]"`) の 8 列。
  応答にも読み直した定義にも `defaultValue` が無く、値を送らずに作った行はどの列も項目なし)。既定値は SharePoint の画面で付ける。リストの作成 (`POST lists`) の `columns` に書いた場合は見ていない

- 2026-12-15 の **複数行のプレーン テキストの列と HTML の文字** (`Live/LiveWriteTest` の「複数行のプレーンテキストの列はHTMLの文字をそのまま保存する」。その 1 件だけを流して成功。検証用の Customers の `Memo`):
  コネクターの作成と更新で書いた HTML の文字 (タグ・属性の `"` と `'`・`<` `>`・`&nbsp;` `&amp;`・属性の中の `&amp;`・値の無い属性 `data-mention-all=""`・`\n`・末尾の `<div><br></div>`) が、
  Microsoft Graph で直接読み直しても、コネクターで読み直しても **1 文字も変わらない** (書式つきの列のように div で包まれない・タグが消えない・文字の参照が直されない)。
  RichTextField (Extras) の列は、複数行のプレーン テキストでよい (`SpecDocs/SharePoint.md` に書いた)。SharePoint の画面でその行がどう見えるか・画面で編集して保存した後の値は見ていない
- 2026-12-15 の Example のメンションの通知の準備 (`Docs/Example.md` の手順の 1・2・4): 付与用のアプリで `setup-sharepoint.ps1` をもう一度実行すると、既にある `ClbSampleProjects` に連絡の列 `Discussion` だけが足された
  (`POST lists/{id}/columns` に `text: { allowMultipleLines: true, textType: plain }`。リストと行はそのまま)。実行用のアプリでメタ情報を取り直すと `Discussion` が入り、
  デザイナの CLI のデザインチェックが実物のメタ情報で指摘 0 件・デプロイ成功。環境変数 `M365Teams__*` を入れた `start-example.ps1` で起動し (「メンションの通知 (Teams): 送る」)、`http://localhost:5085/` が 200。
  同じ日に、**画面での通しを担当者が確認** (手順の 5〜7): メンションされる人のユーザーを作り (メール = 利用者 A の UPN)、案件の「連絡」の欄でメンションして保存 → 利用者 A の Teams のアクティビティに通知が届く → クリックで案件の画面へ進む、まで全部通った。
  RichTextField が実際に作る HTML (メンションの印・箇条書き・太字など) も、保存して開き直した表示に問題なし (Teams は Web 版・Example は同じ PC の `http://localhost:5085`)
- 2026-12-15 の **メンションの通知が届かない場合・複数の人・「全員」・保存し直し** (`Docs/Example.md` の「通し以外の場合」の表の 1〜6。担当者が Example の画面で操作し、サーバーのログの `Mention notification` の行を読み合わせた。通知用のアプリはリソース固有の同意だけ):
  - Teams アプリを入れていない人 (利用者 B): 保存は成功し、通知は出ない。ログに `Mention notification by 'Teams' to user '<Example のユーザーの Id>' failed: Failed: Microsoft Teams: Missing role permissions on the request. API requires one of 'TeamsActivity.Send, TeamsActivity.Send.User'. … (HTTP 403, Forbidden, request-id …)`
    (`TeamsNotifier` の結果は `Failed`。12/14 に Microsoft Graph へ直接送ったときと同じ文言)。**この文言にクライアント ID と宛先の UPN は入らない** (入るのは、テナント全体の `TeamsActivity.Send` を付けたときの別の文言)
  - テナントのドメインの中の、存在しない人のアドレス: **利用者 B と同じ 403 `Forbidden`・同じ文言** (404 にならない)。ログからは「アプリを入れていない人」と見分けられない。別のドメインのアドレスは見ていない
  - メールがアドレスの形でない人 (`@` の無い文字): Microsoft Graph に送らずに失敗 (ログに `RecipientUserId must be the Microsoft Entra object id (GUID) or the user principal name of the user.`。HTTP のステータスも `request-id` も無い)。メールが空の人: 届け方が呼ばれず、ログにも出ない
  - 1 回の保存で 5 人 (利用者 A・利用者 B・存在しない人・形でない人・空の人): 利用者 A に 1 件だけ届き、ほかの人の失敗 (ログに 3 行) で止まらない。成功した送信はログに出ない
  - 「全員」: 候補の全員が宛先になり、結果は 5 人のときと同じ。**送った人は「全員」でも外れる** (利用者 A のメールを持つユーザーでログインして「全員」で送ると、利用者 A には届かず、ほかの 3 人の失敗の行は出る)
  - 保存し直し: 人を足さずに本文を変えて保存しても送り直さない (ログに行が増えない)。人を足した保存では、足した人にだけ送る (メンション済みの人の行は出ない)
- 2026-12-15 の **デスクトップ版の Teams** (表の 7。53): 利用者 A のデスクトップ版の Teams で、メンションの通知 (文面は Web 版と同じ) → クリックでタブに確認用のページ → 「アプリで開く」でブラウザに Example の案件の画面、まで通った
  (同じ PC・Example は `http://localhost:5085`。担当者が確認)。タブの中に Example を出す形 (`-TeamsTab`) は、デスクトップ版では見ていない

### 公開資料で前提どおりと分かったこと (`Docs/M365-REQ-01.md`。実測ではない)

- ファセットの綴り (`textType: richText`・`format: dateOnly`・`displayAs: checkBoxes`・`allowMultipleValues`・`allowMultipleSelection`) (2)
- 行の `id` は文字・`eTag` は外側の二重引用符も値の一部でそのまま `If-Match` に送る (12・13・22)
- `PATCH items/{id}/fields` は `If-Match` を見て、版が違えば 412 (22)。応答は fieldValueSet で新しい版は分からない (21)。PATCH は部分更新 (29)
- `$filter=fields/Code eq 'A-1'`・`fields/Area eq 12` の形 (31)。絞り込みに使えるインデックス付きの列は 1 回に 1 つ (36) = いまの「一致 1 つだけ渡す」と合う
- 次ページは `@odata.nextLink` の URL をそのまま GET (11)
- 証明書のアサーション (`PS256`・`x5t#S256`・`aud` = トークンのエンドポイントの URL の全体) (43)
- Teams: 宛先は URL で決まり本文に `recipient` は要らない・成功は 204 (51)。`chainId` (58)。全体の許可 `TeamsActivity.Send` でも宛先の利用者にアプリが入っていることが要る (56)

### 未確認 (実物のテナントでまだ見ていない)

「実物のテナントで確かめたこと」に無い Microsoft Graph の応答・挙動の全部 (「公開資料で前提どおり」も実物では見ていない)。調査の回答で「確認できず」「条件による」のまま残ったもののうち、違っていると動きが変わるもの:

- `$expand=fields` だけで全部の列が返るか (`ClbTest` では返り、名指し (B10b・B10c) とも値が同じ。ほかの列の種類・列の多いリストはまだ。10)。いまは返らなかった列を空として読む
- 行の値の形: 文字・日付以外の集計値、日付のみの列に東京以外のタイムゾーン、日付のみの列に時刻つきの値 (サイトの 0 時でない時刻) を書いたときの保存のされ方 (14・15)
- リストの検証 (リスト全体の式。28。列の検証と一意の値は確認済み)。コネクターが 429・5xx を実物から受けたときの動き
- コネクターの読み出しの `$batch` の中で実物が 429 を返したときの動き (準備用の `$batch` では起きて、1 つずつの送り直しで通った)
- メンションの通知の残り (通し・届かない場合・複数の人・「全員」・保存し直しは 2026-12-15 に確認済み。上): 宛先のメールがテナントと別のドメインのアドレスの人
- Teams: モバイル版の Teams でのクリック (確かめない = 2026-12-15 に担当者が決めた。Web 版は、ブラウザに開く形もタブの中に出す形も確認済み。デスクトップ版は、ブラウザに開く形だけ確認済みで、タブの中に出す形は見ていない)・Example を公開のホストに置いてタブの中に出す形・
  リソース固有の同意の成立の条件のうちセットアップ ポリシーでの配布 (55)・`actor` を送ったときの応答 (51)

### 未実装

- 絞り込み・並びを SharePoint に任せる範囲の拡大 (`Docs/TODO.md` の 2)
- 複数の参照 / ユーザー・複数選択の書き込み・ハイパーリンク・添付ファイル・ドキュメント ライブラリ
