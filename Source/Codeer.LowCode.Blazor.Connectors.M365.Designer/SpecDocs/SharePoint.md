# SharePoint (SharePoint Online のリストをモジュールにする)

「SharePoint のリストを一覧したい」「SharePoint の台帳を画面から直したい」と言われたらこれ。
データソースが SharePoint のモジュールは、**DB のテーブルに結び付けたモジュールと同じ作り**で、読み書きの先が SharePoint Online のリストになる。
専用のフィールド・スクリプトは無い。URL・JSON・SQL を書くことも無い。

SharePoint のデータソースかどうかは、データソースの `ConnectionString` が `Provider=SharePoint;` で始まることで分かる (`DataSourceType` は `Connector` と書かれている)。

```
Provider=SharePoint;TenantId=...;ClientId=...;ClientSecret=...;SiteId=...;Lists=Assets:<リストの ID>,Inspections:<リストの ID>;TimeZone=Asia/Tokyo
```

- 扱えるリストは、接続文字列の `Lists` に `表名:リストの ID` で並べたものだけ。**表名 (モジュールの `DbTable`) は `Lists` で付けた別名** (SharePoint のリストの名前ではない)
- 要るリストが `Lists` に無ければ、接続文字列に足してもらう (接続文字列は秘密の値を含むので、デザインのファイルに書かない・書き換えない。ユーザーに頼む)
- ドキュメント ライブラリ (ファイル) は表にしない

表の定義 (テーブルの定義) は、プロジェクトのサーバー専用ファイル (`ServerFiles/sharepoint.<データソース名>.metadata.json`) から読まれる (SharePoint には取りに行かない)。
このファイルはデザインと一緒に Web アプリへ配られ、Web アプリも表の定義をここから読む (モジュールが使う表がファイルに無いと、Web アプリの読み書きがエラーになる)。
SharePoint の表が 1 つも出てこない・要る表や列が無いときは、このファイルが無いか古い。
ユーザーにデザイナのメニュー **Tools > SharePoint のメタ情報を更新** を実行してもらう (このファイルを手で書き換えない)。更新したらデザインをデプロイし直してもらう。

## モジュールの作り方

DB のテーブルからモジュールを作るのと同じ手順 (テーブルの定義を読んで、列からフィールドを作る)。SharePoint のリストがテーブル、列が列として見える。

| モジュールの設定 | 書く値 |
|---|---|
| `DataSourceName` | SharePoint のデータソース名 |
| `DbTable` | `Lists` で付けた表名 (メタ情報のファイルの表の `Name`) |
| フィールドの `DbColumn` | メタ情報のファイルの列の `Name` (SharePoint の列の内部名。表示名 `DisplayName` ではない。日本語で作った列は `_x65e5__x4ed8_` のような名前になっている) |
| Id フィールド | `DbColumn` は `id` (どのリストでも同じ) |

- Id は SharePoint が採番する。Id フィールドを手入力にしない (既定のまま)
- フィールドの `DisplayName` (ラベル) には、メタ情報のファイルの列の `DisplayName` (SharePoint の画面の列名) を使う
- 使う列だけをフィールドにする。フィールドにしていない列は書かない
- 一覧には表示件数 (ページング) を付ける

### 列の種類とフィールド

メタ情報のファイルの列の `Kind`:

| `Kind` | SharePoint の列 | フィールド |
|---|---|---|
| `String` | 1 行テキスト・複数行テキスト・選択肢 (1 つ)・集計値 | TextField (複数行テキストは `IsMultiline: true`)。選択肢は下の「選択肢」 |
| `Number` | 数値・通貨・`id`・参照 / ユーザーの列の ID (`〜LookupId`) | NumberField。`Format` を書く (整数なら `#,0`、小数を持つ列は `#,0.##`)。参照の列は下の「ほかのリストを指す列」 |
| `Date` | 日付と時刻の列のうち「日付のみ」 | DateField |
| `DateTime` | 日付と時刻の列 | DateTimeField。**`SaveAsUtc` は true** (SharePoint の日時は UTC の時点) |
| `Bool` | はい / いいえ | BooleanField。`Text` (チェックボックスの横の文字) を書く |
| `Json` | 複数選択の選択肢 | TextField で `IsViewOnly: true` (値は `["A","B"]` の形の文字。書けない) |

- 列が `"ReadOnly": true` のフィールドは `IsViewOnly: true` にする (下の「読み取り専用の列」)
- 列が `"Required": true` のフィールドは `IsRequired: true` にする (空のまま保存すると SharePoint がエラーにする)
- ハイパーリンク・画像・場所・管理されたメタデータ・複数の参照 / 複数のユーザーの列は、メタ情報のファイルに出てこない (フィールドにできない)
- HTML の文字を入れるフィールド (Extras の RichTextField など) を結ぶ列は、**複数行テキストの「プレーン テキスト」** にする (HTML の文字がそのまま保存され、そのまま読める)。書式つきの複数行テキストは読み取り専用で、SharePoint が HTML を書き換えるので使わない
- 添付ファイルは扱えない。FileField・ImageField は結べない

### 選択肢 (Enum に写す)

選択肢 (1 つ) の列は、メタ情報のファイルの列に `Choices` (値の並び) がある。

- Enum の定義 `Enums/<名前>.enum.json` を 1 つ作り、`Members` は `Choices` の順。値が識別子として使えない文字 (空白・記号・数字で始まる・日本語) を含むなら、`Name` を別の識別子にして `Value` に値をそのまま、`DisplayText` にも値を書く
- 列のフィールドを SelectField にして、`EnumName` に Enum の名前を書く
- 選択肢の中身は SharePoint から読み直さない (Enum の定義が正)。SharePoint で選択肢を変えたら、メタ情報を更新して Enum の定義を直す

### ほかのリストを指す列 (リンク)

参照の列 (1 つ) は、メタ情報のファイルに **`列の内部名 + LookupId`** の名前の数値の列として出ている。値は相手のリストの行の `id`。
`LookupTable` があれば、相手のリストは同じデータソースのその表。

- 相手の表のモジュールがあれば、LinkField にする: `DbColumn` はその列 (`〜LookupId`)、`SearchCondition.ModuleName` は相手のモジュール、`ValueVariable` は `Id.Value`、`DisplayTextVariable` は相手の表示に使う項目 (多くは `Title` の列のフィールド)
- `LookupTable` が無い (相手のリストが `Lists` に無い) 列は NumberField のまま ID を見せるか、ユーザーに相手のリストを `Lists` に足してもらう
- ユーザーの列 (1 人) も `〜LookupId` の数値の列で出るが、値はサイトの中の利用者の番号で、名前・メールアドレスにはならない。書けるが、入れる値も同じ番号 (登録者・更新者の `AuthorLookupId`・`EditorLookupId` は読み取り専用)。番号を入力させる画面にしないなら `IsViewOnly: true` にするか、フィールドにしない

### 読み取り専用の列

`"ReadOnly": true` の列は書けない (更新の対象にするとエラー)。フィールドは `IsViewOnly: true` にする。

- `id`・`__spETag` (版)
- SharePoint が決める列: `Created` (登録日時)・`Modified` (更新日時)・`AuthorLookupId` (登録者)・`EditorLookupId` (更新者) など
- 集計値・複数選択の選択肢・書式つきの複数行テキスト (HTML)

フィールド名を `CreatedAt`・`UpdatedAt`・`Creator`・`Updater` にしない (システムのフィールドになり、保存のたびに値を書こうとしてエラーになる)。`Created`・`Modified` を見せるなら `RegisteredAt`・`ModifiedAt` のような名前の DateTimeField (`IsViewOnly: true`・`SaveAsUtc: true`) にする。

### 親子 (明細を親の詳細の中で編集する)

子のリストに親への参照の列があるとき、親のモジュールに ListField を置いて、条件を「子の参照の列 (`〜LookupId` の LinkField) = 親の `Id`」にする。DB のテーブルの親子と同じ。

- 子の行は親と別々に保存される (下の「保存」)

### 楽観ロック

どの表にも版の列 `__spETag` がある。OptimisticLockingField を置くなら、`DbColumn` は `__spETag`、`IncrementVersion` は false (版は SharePoint が更新のたびに変える)。

## 検索・並び

- 条件・並び・ページ・件数・集計は、DB のテーブルのモジュールと同じように書ける (リンク越しの項目・一覧の項目での条件も)
- ただし SharePoint に渡して絞れる条件は、**行の `id` の一致**と、**インデックス付きの列 (メタ情報の `"Indexed": true`) のテキスト / 数値・参照の ID (`XLookupId`) の一致 (=。同じ列の「値のどれか」は 20 個まで)** と、一致が無いときの**インデックス付きの数値 / 日付 / 日時の列 1 つの範囲 (>・>=・<・<=。日付と日時は = も)** だけ。それ以外の条件・並びは、リストの行を全部読んでからアプリの側で処理する
- 1 回の読み出しで SharePoint から受け取る行が上限 (接続文字列の `MaxRows`、既定 5000) を超えるとエラーになる。行の多いリストでは、既定の検索条件にインデックス付きの列の一致を入れるか、ユーザーに SharePoint の側で列にインデックスを付けてもらう (付けたらメタ情報を更新)
- 文字の一致 (=) は大文字・小文字を区別する。部分一致は区別しない
- `Json` の列 (複数選択) は条件・並びに使わない

## 保存

- SharePoint への書き込みはトランザクションに入らない。1 行ずつ確定し、後の行で失敗しても先に書いた行は戻らない
- 1 回の保存で SharePoint の行と DB の行を一緒に書くような画面を作らない (片方だけ書かれた状態が残り得る)
- 作成で値を入れなかった列は SharePoint の列の既定値になる
- メタ情報の `"Required": true` の列 (SharePoint で必須の列) は、API からの保存では SharePoint が確かめない (空のまま保存できてしまう)。必須にしたい項目は、フィールドの `IsRequired` を true にする

## やってはいけないこと

- 接続文字列・メタ情報のファイルを書き換える
- QueryField のモジュール・ExecuteSqlField を SharePoint のデータソースで使う (SQL は実行できない)
- システムのフィールド (`CreatedAt`・`UpdatedAt`・`Creator`・`Updater`) を SharePoint の読み取り専用の列に結ぶ
- 日付だけの列 (`Date`) を DateTimeField に、日時の列 (`DateTime`) を DateField に結ぶ

## 扱えないもの

- ドキュメント ライブラリ・添付ファイル
- 複数の参照・複数のユーザー・ハイパーリンク・画像・場所・管理されたメタデータの列
- 行ごとの権限 (SharePoint へはアプリの登録 1 つの権限でつなぐ。利用者ごとの見える・見えないはモジュールの権限で決める)
