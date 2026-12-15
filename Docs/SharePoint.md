# SharePoint リストのコネクター

SharePoint Online のリストを Elaphos のデータソースにします。モジュールの一覧・検索・詳細・保存が、リストの行の読み書きになります。

- 読み書きは Microsoft Graph (v1.0)。Microsoft Entra ID のアプリの登録で、アプリとしてつなぎます
- リストの列がそのままテーブルの列として見えます。デザイナでは DB のテーブルと同じ手順でモジュールを作れます
- SharePoint の側にプラグイン・カスタマイズは要りません

> 0.1.0 の主な動き (列の定義・読み出し・絞り込み・書き込み) は、実物の Microsoft 365 のテナント (検証用のテナント 1 つ。サイトのタイムゾーンは東京) で確かめています。
> まだ確かめていないこと (東京以外のタイムゾーンでの「日付のみ」の列など) は [TODO.md](TODO.md) にあります。

## 使い方の流れ

1. Microsoft 365 の側の準備 (アプリの登録・サイトへの許可)
2. データソースに接続を書く
3. アプリとデザイナに組み込む
4. デザイナでメタ情報を更新して、モジュールを作る

## 1. Microsoft 365 の側の準備

- **アプリの登録**: Microsoft Entra ID にアプリを登録し、クライアント シークレットか証明書を作ります
- **許可**: Microsoft Graph の**アプリケーションの許可**を付け、管理者の同意をします。
  使うサイトだけに絞るには `Sites.Selected` を付け、対象のサイトへの書き込み (読むだけなら読み取り) をそのアプリに付与します。
  テナントの全部のサイトを読み書きできる `Sites.ReadWrite.All` でも動きますが、業務のアプリには広すぎます
- **リストごとに絞る許可 (`Lists.SelectedOperations.Selected`) を使うときの注意**: この許可では、付与していないリストを読んでもエラーにならず、**行が 1 つも無いリストのように見えます** (列の定義は返ります。行の作成は権限のエラーになります)。
  接続の `Lists` に書いたリストの全部に付与したことを確かめてください。一覧が空のときは、まず付与を疑います。リストに付与すると、そのリストの権限はサイトからの継承が切れます。
  コネクターをこの許可でつないだときも同じです (付与したリストは読み書きでき、付与していないリストはエラーにならず 0 行に見えます)
- **サイトの ID とリストの ID を控える**: 接続に書くのは Microsoft Graph のサイトの ID (`ホスト名,GUID,GUID` の形) とリストの ID (GUID) です。
  サイトの ID は Graph エクスプローラーで `GET https://graph.microsoft.com/v1.0/sites/{ホスト名}:/sites/{サイトのパス}` を呼ぶと `id` に返ります。
  リストの ID は `GET https://graph.microsoft.com/v1.0/sites/{サイトの ID}/lists?$select=id,name,displayName` の `id` です。
  SharePoint の画面からは、リストを開いて 歯車 > リストの設定 の URL の `List=%7B...%7D` の中 (波かっこを除いた GUID) で分かります
- **サイトのタイムゾーンを控える**: 「日付のみ」の列を使うなら、サイトの設定 > 地域の設定 のタイムゾーンを接続に書きます (違う値を書くと、エラーにならずに日付が 1 日ずれることがあります)

SharePoint で読み書きする主体は、このアプリの登録です (SharePoint の画面では更新者がアプリの名前になります)。
アプリにログインした利用者ごとの権限は、モジュールの権限設定で決めます。SharePoint の行ごとの権限は、利用者ごとには効きません。

## 2. データソース

アプリの `appsettings.json` とデザイナの設定の DataSources に、DB と同じ並びで書きます。`ConnectionString` を `Provider=SharePoint;` で始めたものが SharePoint のデータソースです。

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

- モジュールの DbTable は `Lists` で付けた表名
- フィールドの DbColumn は SharePoint の列の**内部名** (表示名ではありません。日本語の名前で作った列は `_x62c5__x5f53_` のような名前になっています)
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
  - 上の 2 つの例と「同じ日付が戻る」は、実装の動きからの説明です (設定を違えた実物のサイトでは確かめていません)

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
