# Codeer.LowCode.Blazor.Connectors.M365 - Project Guide

## プロジェクト概要

製品名は Elaphos (旧称 Codeer.LowCode.Blazor。文中の CLB はその略)。パッケージ ID・名前空間・リポジトリ名は `Codeer.LowCode.Blazor` のまま。

Elaphos を Microsoft 365 につなぐコネクター。2 つの機能を持つ (片方だけでも使える)。

- **SharePoint リスト**: CLB のモジュールを SharePoint Online のリストに結び付ける (本体の `IDataSourceConnector` の実装)
- **Teams の通知**: Teams の利用者 1 人の「アクティビティ」に通知を送る部品 (`TeamsNotifier`)

どちらも Microsoft Graph v1.0 を、Microsoft Entra ID のアプリの登録 (クライアント資格情報フロー) で呼ぶ。
NuGet パッケージ `Codeer.LowCode.Blazor.Connectors.M365.Server` / `Codeer.LowCode.Blazor.Connectors.M365.Designer` (MIT) として配布する。
Extras (Codeer.LowCode.Blazor.Extras) とつなぐ部品は、別のパッケージ `Codeer.LowCode.Blazor.Connectors.M365.Extras` (メンションの通知を Teams に出す届け方)。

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
- **現在地と文書の地図**: `Docs/Handover.md` (初めて取り組む人が最初に読む文書。どこに何を書くかの表もここ)。残っていること・決めて見送ったことは `Docs/TODO.md`
- **実物の Microsoft Graph の答え方**: `Docs/VerifiedBehavior.md` (検証用のテナントで確かめた結果を章別に。下の設計の前提。Microsoft Graph への要求を足す・変える前に読む。応答の値や文言の細部はここが正)
- **実物のテナントの検証環境**: `Docs/TestEnvironment.md` (テナント・アプリの登録・検証用のサイトとリスト・Teams の準備を、担当者と会話しながら作る手順と接続情報の置き方)。
  テナントそのものの作り方 (開発者プログラムのサンドボックス) と、どこまで済んだかは `Docs/Details/TestTenantSetup.md`
- **手順書**: 人が手でやった作業の手順は、やったつど文書に残す (検証環境のことは上の 2 つに書き足す)。本題から外れる細かい手順は `Docs/Details/` に置く
- **ふりかえり**: `Docs/Retrospective.md` (2026-12-07〜15 の検証で、想定と違っていたこと・予定から変えたこと・判断したこと・次のコネクターを作るときの注意。Connectors のシリーズの次のコネクターの参考用。
  要点だけで、値や文言の細部は `Docs/VerifiedBehavior.md` が正。大きな判断や想定との違いが増えたら書き足す)
- **作業の記録**: `Docs/Details/WorkLog.md` (2026-12-07〜16 の経過。今の状態を知るための文書ではない)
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
- `.Extras`・`.Test`・Example は、届け方の口の入った Extras (Extras 0.40.0 / Extras.Server 0.42.0 / Extras.Designer 0.40.0) を参照する。本体は 1.4.1 (Extras が本体 1.4.1 を要るので、1.3.76 のままだと復元が NU1605 で止まる)
- 偽物 (`Harness/FakeGraph` = HttpMessageHandler) のテストは 145 件で、1 秒ほど。偽物は「送った要求の形とエラーの扱い」を確かめるためのもので、実物の代わりではない。
  偽物の応答の形は公開資料の読みで作ってある (実物で確かめたものではない)
- `Harness/FakeHarness`: 偽物 + 本物のコネクター + 本体の `ModuleDataIO` (`RecordingDbAccessor` の `Connectors` に渡す)。本体が渡す問い合わせがどんな要求になるかを確かめる。
  `Harness/TestDesign`: リストの列の定義 (Customers / Orders / Many) とモジュールのデザイン。データソース名は `SP`
- `Live/`: 実物の SharePoint・Teams を相手にしたテスト (33 件・1 分半)。環境変数 `ConnectionStrings__SharePoint` (Teams は `M365Teams__*`。`Docs/TestEnvironment.md` の 4 章) が無ければ飛ばす (`Assert.Ignore`)。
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

**SharePoint に任せるのは、実物で確かめた形だけ。** ほかはメモリで処理する (実物の答え方は `Docs/VerifiedBehavior.md` の 4・5・7 章。広げる候補は `Docs/TODO.md` の 2)

- SharePoint に渡す読み方は 3 つ (`ItemSource`): 全部たどる (`AllItems`) / 行の ID を指定して読む (`ItemsById`。50 個まで。1 つなら `GET items/{id}`、2 つ以上なら `POST $batch` に `GET items/{id}?$expand=fields` を 20 個ずつ。
  `$batch` の中で 200・404 以外になった要求と応答に無かった要求は、1 つずつ送り直す) / `$filter` 1 つ (`ItemsByFilter`)
- `SharePointFilter.Plan`: 条件の根 (か根の and の子) にある「`id` の一致・値のどれか・`id` の一致だけの or」→ `ItemsById`。
  無ければ「インデックス付き (`indexed`) の String / Number の列の `=`」1 つ → `fields/X eq 'v'` (文字は `'` を重ねる・255 文字まで) / `fields/X eq 12`。どちらも無ければ全部
- インデックス付きの**参照の列の ID** (`〜LookupId`。相手がリストの参照 = `LookupListId` のある列) の `=` も渡す → `fields/XLookupId eq '3'` (ID は文字で書く。親の行に属する子の行)。
  行の ID として表せない値 (小数・0 以下) は渡さずメモリの評価に任せる。ユーザーの列の `〜LookupId` は実物で確かめていないので渡さない
- 次に、同じ列の**値のどれか** (`ValuesNode` か、同じ列の `=` だけの or。`TryGetIndexedValues`) → 一致を `or` でつなぐ (`fields/X eq 'a' or fields/X eq 'b'`。複数の親に属する子の行・結合・一覧をまたぐ条件で集めた値)。
  20 個まで (`MaxFilterValues`)。超えるか、`$filter` に書けない値が 1 つでもあれば渡さない
- 一致が無ければ、インデックス付きの **Number / Date / DateTime の列 1 つの比較** (`TryGetIndexedRange`。and の子の中で最初に見つかった列。同じ列の比較は `and` でつなぐ) → `fields/Area ge 1 and fields/Area le 5`。
  **数値の `>`・`<` は、境界を含む `ge`・`le` に広げて渡す** (SharePoint の数値は倍精度の浮動小数点・メモリの比較は decimal なので、桁の多い境界が丸められると、そのままの `gt`・`lt` は合う行を落とすことがある。
  境界の行はメモリで絞り直す。境界と同じ値の行も SharePoint から受け取るので、その値の行が多いリスト (「0 より大きい」で 0 の行が多いなど) では読む行が増え、今まで通っていた問い合わせが `MaxRows` の例外になることがある
  (黙って行を落とすより安全な側。`Docs/TODO.md` の 2))。日時の `gt`・`lt` はそのまま渡す (秒までの値どうしの比較で、丸めが無い)。
  日時は `fields/X ge '2026-12-31T15:00:00Z'` (一致も。秒未満のある値は渡さない)。日付だけの列は、サイトのタイムゾーンのその日の 0 時の時刻にし、**境界を 1 日ずつ広げて**渡す
  (`=` は `ge 前日 and le 翌日`。サイトの設定と `TimeZone` のずれ・夏時間で合う行を落とさないため。メモリで絞り直す)。文字の範囲は渡さない (SharePoint の文字の順がメモリの序数の比較と違う)。
  数値・日付・日時とも、実物で「渡す道と全部たどる道の結果が同じ」ことを確認済み (東京のタイムゾーンのサイトで。`Docs/VerifiedBehavior.md` の 8 章)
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
  ほかのアプリが 0 時でない時刻を書いた行でリスト全体が読めなくなるおそれがあり、そういう値の保存のされ方が未確認のため。理由と確かめることは `Docs/TODO.md` の 5)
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
- **メンション (Extras の RichText) への結線は、`TeamsNotifier` には無い。** 別のパッケージ `.Extras` の `TeamsMentionNotifier` がする (下)。
  Teams へ送る処理はこのリポに置き、Extras は届け方を差し込む口 (`IPersonalNotifier`・`RichTextFieldDesign.MentionNotifiers`・`MentionApi` の 4 つ目の引数。Extras 0.40.0 / Extras.Server 0.42.0 / Extras.Designer 0.40.0 から) だけを持つ。
  `.Server` に Extras.Server の依存を持ち込まないために、パッケージを分けてある。口を足してもらったときの依頼書とレビューのやり取りは `Docs/ExtrasNotifierRequest.md`・`Docs/ExtrasNotifierReview.md` (どちらも対応済み)
- `TeamsMentionNotifier` (`.Extras`): `PersonalNotification` 1 つ → `TeamsActivityNotification` 1 つ。宛先 = `RecipientAddress` (オブジェクト ID か UPN)・文面の値 = 送った人の表示名 (空なら `UnknownSenderName`)・
  題 = `TopicTextFormat` (既定はモジュール名)・タブに渡す値 = `SubEntityIdFormat` (`{ModuleName}`・`{RecordId}`・`{FieldName}`。パスの 1 区切りとしてエンコードして入れる。空なら渡さない)。題とタブに渡す値は、ホストが関数 (`CreateTopicText`・`CreateSubEntityId`) でも作れる。
  本文・レコードの値は載せない (Extras が渡さない)。`Kind` が `Mention` 以外は送らずに `Failed` (Extras の届け方の約束 = 知らない種類は送らずに `Failed`。変えない)。例外を投げずに結果で返す (取り消しを除く)。状態を持たない (Extras は同じ届け方を別々の要求から同時に呼ぶ)。
  設定は作るときに写して確かめる (誤りは `M365Exception`)。`.Server` の internal は使わない (公開の `TeamsNotifier` だけ)
- Example への組み込み (`Docs/Example.md` の「メンションの通知を Teams に送る」): サーバーの `ExtrasApiTable` に `MentionApi`、届け方の対応表は `Extras/MentionNotifierTable.cs`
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
- 実物のテナントで分かったことは、`Docs/VerifiedBehavior.md` の当てはまる章に書く (REQ-01 の項目の番号を添える)。`Docs/TODO.md` の 1 にあった項目なら、そこから消す。応答を記録するときは ID・名前を伏せる
- このファイル・`Docs/Handover.md`・`Docs/TODO.md` には、今の状態だけを書く (いつ流した・いつ確かめた、の経過を書き足さない)。どこに何を書くかは `Docs/Handover.md` の「機能を足す・直すときの進め方」の表
- 本体・Extras はそれぞれのリポで変える (このリポから直接編集しない)。足りない口はユーザーに相談
- ホストに置くべきもの (Controller・DI の要求) をライブラリに持ち込まない
- 実物のテナントで確かめていないことを「確認済み」と書かない
- 公開リポジトリ。テナント名・ID・シークレット・証明書・接続文字列・利用者名の実物をコード・テスト・ドキュメント・ログ出力に書かない (例は `contoso` と作り物の GUID)
- 文書 (README・Docs・CLAUDE.md・コメント) は日本語。会社名の表記は Codeer

## 確認済み・未確認・未実装の置き場所

このファイルには、今の設計と決まりだけを書く。確かめた結果と残りは、次の文書にある。

| 内容 | 文書 |
|---|---|
| 実物のテナントで確かめたこと (Microsoft Graph の答え方・`Live/` のテストが確かめていること。章別) | `Docs/VerifiedBehavior.md` |
| 公開資料で前提どおりと分かったこと (実測ではない) | `Docs/VerifiedBehavior.md` の 11 章 |
| 未確認 (実物でまだ見ていない)・広げる候補・未実装・直していない指摘・決めて見送ったこと | `Docs/TODO.md` |
| 偽物のテスト・ビルドで確かめていること | 上の「ビルド・テスト」 |
| 2026-12-07〜16 の作業の経過 | `Docs/Details/WorkLog.md` |
