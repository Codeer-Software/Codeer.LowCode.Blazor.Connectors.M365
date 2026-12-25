# 実物の Microsoft 365 で確かめたこと

Microsoft Graph (SharePoint のリスト・Teams の通知) が実際にどう答えるかを、検証用のテナントで確かめた結果です。
コネクターの作り ([CLAUDE.md](../CLAUDE.md) の設計) は、ここにある結果を前提にしています。機能を足す・絞り込みを広げるときは、先にここを見て、無ければ実物で確かめてから作ります。

- 確かめたのは、開発者プログラムのサンドボックスのテナント 1 つです (サイトのタイムゾーンは東京。2026-12-08〜16)。環境の作り方は [TestEnvironment.md](TestEnvironment.md)
- かっこの中の番号 (44・46 など) は、調査の依頼 [M365-ResearchRequest.md](M365-ResearchRequest.md) と回答 [M365-REQ-01.md](M365-REQ-01.md) の項目の番号です。回答は公開資料だけで作られているので、食い違う所はこの文書が正です
- 各章の先頭の「要点」は、作りに効く結論だけを抜いたものです。その下の項目が、確かめたときの記録です (日付・使ったリスト・応答の細部)
- まだ確かめていないことは [TODO.md](TODO.md) の 1 にあります。新しく確かめたら、当てはまる章に書き足します (テナント・ID・利用者の名前の実物は書きません)
- `ClbTest`・`ClbTestParent`・Customers・Orders・Many は検証用のリスト、実行用・付与用・通知用のアプリは検証用のアプリの登録、利用者 A・B は検証用の利用者です (TestEnvironment.md の 3 章)

| 章 | 内容 |
|---|---|
| [1. 許可と接続](#1-許可と接続) | `Sites.Selected`・`read` だけの付与・リストごとの付与・証明書 |
| [2. 列の定義](#2-列の定義) | ファセット・隠し列・システムの列・既定値 |
| [3. 行の値](#3-行の値) | 読んだ値の形 (空の値・ID・日付・集計値・HTML の文字) |
| [4. 絞り込み](#4-絞り込み-filter) | `$filter` の書き方・文字の照合・インデックスの無い列 |
| [5. 並び](#5-並び-orderby) | `$orderby` の空の値の位置・文字の順 |
| [6. 書き込み](#6-書き込み) | 作成・更新・削除・版・SharePoint が確かめるものと確かめないもの |
| [7. 大きいリスト・`$batch`](#7-大きいリストbatch) | 5,000 行を超えるリスト・1 回に読む行数・`$batch` の中の 429 |
| [8. コネクターを実物につないで確かめたこと](#8-コネクターを実物につないで確かめたこと) | `Live/`・`LiveBig/` のテストが確かめていること |
| [9. Teams の通知](#9-teams-の通知) | 送信・届かない場合・タブへの値の受け渡し・メンションの通知 |
| [10. Example とデザイナ](#10-example-とデザイナ) | 見本のリスト・メタ情報の更新・デザインチェック |
| [11. 公開資料で前提どおりと分かったこと](#11-公開資料で前提どおりと分かったこと-実測ではない) | 実物では見ていないもの |

## 1. 許可と接続

要点:

- `Sites.Selected` の同意と、サイトへの `write` の付与があれば、行の読み書きは全部できる。リストを作る・列の定義を変えることはできない (それには付与用のアプリ = `Sites.FullControl.All` が要る)
- 付与が `read` だけなら、読み出しだけができる (書き込みは 403)
- リストごとの付与 (`Lists.SelectedOperations.Selected`) でもコネクターは動く。ただし、**付与していないリストはエラーにならず、行が無いように見える**
- 証明書での接続 (コネクターが自分で作るアサーション) は、SharePoint でも Teams でも通る

記録:

- `Sites.Selected` (アプリケーションの許可・管理者の同意済み) の実行用のアプリ: 付与の前はサイトのリストの一覧が 403 (`accessDenied`)、
  付与用のアプリ (`Sites.FullControl.All`) が `POST sites/{siteId}/permissions` で `write` を付与 (201) した後は 200。付与していないサイト (ルート) は 403 のまま (44・47)
- `Sites.Selected` の実行用のアプリでも、付与したサイトならパスからの解決 (`GET sites/{ホスト名}:/sites/{名前}`) が 200 で `id` を返した (46)
- 付与用のアプリ (`Sites.FullControl.All`) で、パスからのサイトの解決と `sites/root` が 200 (46)
- 実行用のアプリで、検証用のリスト `ClbTest` の列の定義・行 (`items?$expand=fields`・`items/{id}?$expand=fields`) が 200。読み出しは `Sites.Selected` + `write` の付与で通る (44)
- 2026-12-09: 5 つのリスト (`ClbTest`・`ClbTestParent`・Customers・Orders・Many) の `items?$expand=fields` が実行用のアプリで 200 (行の無いリストは空の `value`)
- 2026-12-11: 実行用のアプリ (`Sites.Selected` + `write`) では、列の定義を変えられない (`PATCH lists/{id}/columns/{id}` に `{"indexed":true}` で 403 `accessDenied`)
- 2026-12-11: 実行用のアプリ (`Sites.Selected` + `write` の付与) では、リストを作れない (`POST sites/{siteId}/lists` が 403 `accessDenied`)。行の読み書きはできる (44)
- 付与が `read` だけのアプリ (2026-12-14。44。`Sites.Selected` の同意 + 検証用のサイトへの `read` の付与だけの、別のアプリの登録。`ClbTest` と使い捨ての行で):
  読み出し (リストの一覧・列の定義・行の一覧・行 1 つ) は 200。**書き込みは作成・更新 (`PATCH items/{id}/fields`)・削除のどれも 403 `accessDenied` (`Access denied`)** で、行は変わらない (`eTag` も同じ)。
  `$batch` の中の作成は、`$batch` そのものが 200 で、中の要求が 403。付与していないサイト (ルート) は 403。コネクターをこのアプリでつないだときの見え方 (例外の種類) は、実物では流していない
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
- 証明書での接続 (2026-12-14。43): 自己署名の証明書 (RSA 2048・秘密鍵は書き出せない設定で `CurrentUser\My`) の公開鍵を実行用のアプリの登録に上げ、接続文字列をシークレットなしの `ClientCertificateThumbprint` にして、
  コネクターで実物のリストを読めた (`Live/LiveCertificateTest`。環境変数 `M365Test__CertificateThumbprint` が無ければ飛ばす)。コネクターが自分で作るアサーション (`PS256`・`x5t#S256`・`aud` = トークンのエンドポイントの URL) を Microsoft Entra ID が受け付けた。
  同じ日に、同じ証明書を通知用のアプリの登録にも上げ、`TeamsNotifier` が証明書 (`ClientCertificateThumbprint`) で送って `Sent` (`LiveTeamsTest`。環境変数 `M365Teams__CertificateThumbprint` が無ければ飛ばす)

## 2. 列の定義

要点:

- 列の種類は、どのファセットのオブジェクト (`text`・`number`・`dateTime`・`choice`・`lookup` など) があるかで決まる。ハイパーリンクなど、ファセットの無い列がある
- `$select` に `hidden` を書くと、隠し列の定義も返る (書かなければ返らない)。コネクターは `hidden` を書いて、`hidden: true` の列を捨てている
- 隠していないシステムの列が `lookup` のファセットを持って返る (`listId` が GUID でない)。行の値が `〜LookupId` で返らないので、表に入れていない
- Microsoft Graph で列を作るときの `defaultValue` は付かない。既定値は SharePoint の画面で付ける

記録 (2 つ目の項目には、行の値の形と `$expand` の名指しも入っています):

- 列の定義: ファセットの綴りは前提どおり (2)。空のリスト (Blank list) の Title は既定で `required: false`。
  隠していないシステムの列 (`ItemChildCount`・`FolderChildCount`・`_ComplianceFlags` など。`readOnly`) が `lookup` のファセットを持って返る (`listId` が空・`AppPrincipals` のものがある)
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
- 2026-12-11 の はい / いいえ の列の既定値: 画面で作った列は `defaultValue: {"value":"1"}` (はい) か `{"value":"0"}` (いいえ) を持つ。Graph で `boolean: {}` だけで作った列は `defaultValue` が null で、値を送らずに作った行は値なしになる (既定値がある列なら既定値が入る)。
  既にある列に `PATCH columns/{id}` で `defaultValue: {"value":"0"}` を送っても、エラーにならずに付かなかった (付与用のアプリ)。画面の列の設定は、既定値が無い列を「はい」と表示する。
  **列の作成 (`POST lists/{id}/columns`) に `defaultValue` を付けても、201 で列はできるが既定値は付かない** (使い捨てのリストで、はい / いいえ (`"1"`・`"0"`)・テキスト・数値・選択肢・日付のみ (固定の日と `formula: "=[Today]"`) の 8 列。
  応答にも読み直した定義にも `defaultValue` が無く、値を送らずに作った行はどの列も項目なし)。既定値は SharePoint の画面で付ける。リストの作成 (`POST lists`) の `columns` に書いた場合は見ていない

## 3. 行の値

要点:

- 値の無い列は、`fields` に項目が出ない (`null` では返らない)。`id`・`〜LookupId` は文字、数値は JSON の数値、日時は UTC の `Z` の文字
- 日付のみの列は、サイトのタイムゾーンのその日の 0 時を UTC にした文字で返る (接続文字列に `TimeZone` が要る理由)
- 数値の集計値は、桁区切りの付いた文字で返る
- 複数行のプレーン テキストの列は、HTML の文字を 1 文字も変えずに保存する (RichTextField の列に使える)。書式つきの列は、外側に div が付く

記録:

- 行の値 (画面で入れた値と比べた):
  - 日付のみの列は、サイトのタイムゾーン (東京) のその日の 0 時を UTC にした `Z` の文字 (例: 12/10 → `2026-12-09T15:00:00Z`)。日付と時刻の列は UTC の `Z` の文字 (14)
  - 値の無い列は `fields` に項目が出ない (`null` では返らない)。複数の参照は空なら `[]` (15)
  - `id`・`〜LookupId` は文字 (`"1"`)。`eTag` は外側の二重引用符を含み、`@odata.etag` と同じ値 (12・13)
  - 数値の集計値は、桁区切りの付いた文字 (`"2,469.12"`)。値が無い行は `"0"`
  - システムの参照の列は `〜LookupId` ではなく列名のまま文字で返る (`"ItemChildCount":"0"`・`"_ComplianceFlags":""`)。`AppAuthor`・`AppEditor` は返らない
  - 複数の参照・複数のユーザーは `LookupId`・`LookupValue` (ユーザーは `Email` も) の配列、複数選択は文字の配列、ハイパーリンクは `Description`・`Url` のオブジェクト
- `$expand=fields` だけで、このリストの列 (ハイパーリンク・複数の参照 / ユーザー・集計値を含む) は値のあるものが全部返った (10。ほかのリスト・列の種類では見ていない)
- 2026-12-09: `ClbTest` に画面で入れた 15 行の値の表 (`Docs/Details/ClbTestRows.md`) と API で読んだ値が全部一致 (14・15)。
  数値・通貨は JSON の数値、はい / いいえ は JSON の真偽値、複数行テキストの改行は `\n`、書式つきは外側に `ExternalClass…` の div が付いた HTML、記号 (`'` `&` `#` `%`) と全角・半角はそのまま。
  ユーザーの列 (1 人) の `〜LookupId` は、複数のユーザーの列の同じ人の `LookupId` と同じ値。はい / いいえ の列は、何も入れない行で `true` (列の既定値)。
  日本語の表示名で作った列の内部名 (`_x62c5__x5f53_…`) は `_` で始まるので内部名の条件に合う (表に出る)
- 2026-12-15 の **複数行のプレーン テキストの列と HTML の文字** (`Live/LiveWriteTest` の「複数行のプレーンテキストの列はHTMLの文字をそのまま保存する」。その 1 件だけを流して成功。検証用の Customers の `Memo`):
  コネクターの作成と更新で書いた HTML の文字 (タグ・属性の `"` と `'`・`<` `>`・`&nbsp;` `&amp;`・属性の中の `&amp;`・値の無い属性 `data-mention-all=""`・`\n`・末尾の `<div><br></div>`) が、
  Microsoft Graph で直接読み直しても、コネクターで読み直しても **1 文字も変わらない** (書式つきの列のように div で包まれない・タグが消えない・文字の参照が直されない)。
  RichTextField (Extras) の列は、複数行のプレーン テキストでよい (`SpecDocs/SharePoint.md` に書いた)。SharePoint の画面でその行がどう見えるか・画面で編集して保存した後の値は見ていない

## 4. 絞り込み (`$filter`)

要点:

- インデックスの無い列を書くと 400。`Prefer: HonorNonIndexedQueriesWarningMayFailRandomly` を付ければ通るが、コネクターは付けていない (インデックスの無い列は渡さず、全部読む)
- 文字の `eq` は、大文字・小文字・全角・半角・ひらがな・カタカナなどを区別しない。確かめた範囲では、SharePoint の方がメモリの比較より広く返すので、メモリの絞り直しで足りる
- 数値はそのまま、参照の ID は文字でも数値でも、日付・日時は単一引用符で囲んだ文字で書く。日付だけの文字は、サイトのタイムゾーンのその日の 0 時として比べられる
- `ne` は値の無い行を含んで返る。はい / いいえ の列は、`true`・`false` のリテラルが使えない (`1`・`0` で書く)

記録:

- インデックスの無い列を `$filter`・`$orderby` に書いたとき (32。`Prefer` なし): `fields/Title eq 'Full'` は 400 `invalidRequest` (`Field 'Title' cannot be referenced in filter or orderby as it is not indexed. Provide the 'Prefer: HonorNonIndexedQueriesWarningMayFailRandomly' header ...`)
- 2026-12-09 の `$filter` (`ClbTest`・15 行。`items?$filter=...&$expand=fields`。どれも 200):
  - インデックス付きの文字の列の `eq` (31): `fields/Code eq 'FULL-1'` で 1 行。`'` を重ねた `'コード''&#%'` も 1 行 (`&` `#` `%` は URL エンコードして送った)
  - 文字の `eq` の照合 (33): **大文字・小文字・全角・半角・ひらがな・カタカナを区別しない。** `'A'`・`'a'`・`'Ａ'` のどれでも `A`・`a`・`Ａ` の 3 行、`'か'`・`'カ'`・`'ｶ'` のどれでも `か`・`カ`・`ｶ` の 3 行が返った。
    SharePoint の方が広く返すので、メモリの絞り直し (区別する) で落とす行は無い (前提どおり)
  - インデックス付きの数値の列 (31): `fields/Area eq 10` と `fields/Area eq '10'` のどちらも同じ 2 行
  - 参照の ID (35): `fields/ParentLookupId eq '1'` と `fields/ParentLookupId eq 1` のどちらも、親が 1 の 3 行 (インデックス付きの参照の列)
- 2026-12-09 の `$filter` の続き (37 ほか。`ClbTest`・17 行):
  - 日付・日時のリテラルは**単一引用符で囲んだ文字** (`fields/ContactAt ge '2026-12-31T15:00:00Z'`)。`eq`・`ge`・`lt` が通る。時差つき (`'…+09:00'`) も通る。
    引用符なしは 400 `invalidRequest`、`datetime'…'` は 400 `BadRequest`。**日付だけ (`'2027-01-01'`) はサイトのタイムゾーンのその日の 0 時**として比べられる (日付のみの列・日時の列とも)
  - インデックス付きの列: `gt`・`ge … and … lt`・`ne`・`eq null`・`startswith(fields/Code,'CHILD')`・同じ列の `or`・インデックス付きの 2 列の `and` (`Area eq 20 and Code eq '…'`) が 200 で、行の集合は期待どおり。
    インデックス付きの列とインデックスの無い列の `and` は 400 (インデックスの無い列があるだけで断られる)
  - **`ne` は値なしの行を含む** (`Area ne 10` に Area の無い行が入る。SQL の 3 値の論理と違う。メモリの評価より広いので絞り直しで落ちる)。`Code ne 'A'` は `A`・`a`・`Ａ` を除く (照合は `eq` と同じ)
  - インデックスの無い列は、`Prefer: HonorNonIndexedQueriesWarningMayFailRandomly` を付ければ 200 (17 行のリストで。大きいリストでは見ていない)
- 2026-12-11 の文字の `eq` の照合の続き (33。Customers のインデックス付きの `Code` に 22 通りの値を入れて消した。保存で値は変わらない = 前後の空白もそのまま):
  - 同じとみなすもの: ひらがなとカタカナ (`は`=`ハ`)・全角と半角 (`１`=`1`、`ﾊﾞ`=`バ`=`ば`)・合成済みと結合文字 (`ば`=`は`+結合濁点、`é`=`e`+結合アクセント)・末尾の空白 (`x`=`x `)・`ß`=`ss`
  - 区別するもの: 濁点・半濁点の有無 (`は`≠`ば`≠`ぱ`)・アクセントの有無 (`e`≠`é`)・長音とハイフンと母音 (`カー`≠`カ-`≠`カア`)・先頭の空白 (` x`≠`x`)・小書き (`つ`≠`っ`)
  - **どの値でも、その値の行そのものは必ず返った** (SharePoint が同じとみなす範囲は、メモリの序数の一致より広いか同じ)。「SharePoint が広めに返し、メモリで絞り直す」前提は 22 通りで崩れていない
- インデックスの無い参照の列の絞り込み (2026-12-14。35。`ClbTest` に参照の列 `ParentNoIndex` (インデックスなし) と使い捨ての 3 行を足して確かめ、行と列を消した。列の追加と削除は付与用のアプリ):
  `fields/ParentNoIndexLookupId eq '<ID>'` は、`Prefer` なしで 400 `invalidRequest` (ほかのインデックスの無い列と同じ文言)、`Prefer: HonorNonIndexedQueriesWarningMayFailRandomly` を付けると 200 で、その親の 2 行だけが返った。
  ID を数値で書いても 200 (もう 1 つの親の 1 行)。19 行のリストで見ただけで、大きいリストでは見ていない。コネクターはインデックスの無い参照の列を渡さない (全部読む) ので、動きは変わらない
- はい / いいえ の列の絞り込み (`Active`。インデックスなしなので `Prefer: HonorNonIndexedQueriesWarningMayFailRandomly` を付けて 200。「はい」15 行・「いいえ」1 行・値なし 1 行で見た):
  **`true`・`false` のリテラルはどちらも「いいえ」として扱われる** (`eq true` も `eq false` も「いいえ」の 1 行、`ne true` も `ne false` も「いいえ」以外の 16 行)。
  `eq 1` は「はい」の 15 行、`eq 0` は「いいえ」の 1 行 (値なしの行は入らない)、`eq null` は値なしの 1 行。コネクターは Bool の条件を SharePoint に渡していない (渡すなら `1`・`0` で書く)

## 5. 並び (`$orderby`)

要点:

- 空の値は昇順で先・降順で後 (コネクターのメモリの並びは、空が昇順で後)。文字の順も .NET の序数の並びと違う
- インデックスの無い列の並びは、5,000 行を超えるリストでは `Prefer` を付けても 422 (7 章の「5,100 行のリスト」)
- `$orderby=id desc` は効かない
- これらの違いがあるので、コネクターは並びを SharePoint に渡していない ([TODO.md](TODO.md) の 5)

記録:

- 2026-12-09 の `$orderby` (39。`ClbTest`・17 行):
  - インデックス付きの列 (`fields/Area`・`fields/Code`・`desc`・2 列) は 200。インデックスの無い列は `$filter` と同じ 400 で、`Prefer` を付ければ 200
  - **空の値は昇順で先・降順で後** (数値・文字・日時・日付のみ・はい / いいえ のどれも。画面の並びと同じ)。同じ値の中は行の ID の昇順
  - 文字の並びは `A`・`a`・`Ａ` → `CHILD-…` → `FULL-1` → `か`・`カ`・`ｶ` → `コード…` (大文字・小文字・全角・半角・かなの種類を区別しない順。.NET の序数の並びと違う)
  - `$orderby` と別の列の `$filter` は一緒に書ける (どちらもインデックス付きの列で 200)
  - `$orderby=id desc` は 200 だが**効かない** (ID の昇順のまま)。`fields/id desc` は 400 (`A provided field name is not recognized`)
- はい / いいえ の列の値なし (API で `null` にした行) の画面での見え方: 一覧は空欄、編集の画面はチェックなしで、どちらも「いいえ」の行と見分けが付かない。
  一方、画面のフィルターは `(Empty)`・`No`・`Yes` の 3 つで値なしと「いいえ」を分け、グループ化も `Yes`・`No`・`Unassigned` の 3 つ。
  画面の並びは昇順 (No to Yes) で 値なし → いいえ → はい (**空の値が昇順で先**。いまは全部メモリで並べるので「空を昇順で後ろ」で約束どおり。`$orderby` を SharePoint に渡すなら、
  渡さない問い合わせのメモリの並びも SharePoint と同じ位置 (空が先) に揃えることになる。API の `$orderby` も同じ順だった = 上の項目。39)

## 6. 書き込み

要点:

- 作成は `POST items`、更新は `PATCH items/{id}/fields` (送った列だけが変わる)、削除は `DELETE items/{id}`。`null` を送ると、どの種類の列も空になる
- `If-Match` には、読んだ `eTag` を外側の二重引用符つきのまま送る。古い版は 412
- **Microsoft Graph は、必須の列・選択肢に無い値・相手の無い参照の ID を確かめない** (そのまま保存される)。列の検証と一意の値は効く (400)
- 読み取り専用の列を 1 つでも送ると、全体が 403 になる

記録:

- 2026-12-09 の書き込み (`ClbTest` に使い捨ての行を 1 つ作って消した。実行用のアプリ = `Sites.Selected` + `write` の付与。44):
  - 作成 (20): `POST items` に `{"fields":{...}}` で 201。応答の `id` は文字。応答の `fields` に、送った列のほか `Active` (既定値)・`Calc` も入る
  - 更新 (21・29): `PATCH items/{id}/fields` で 200 (`If-Match` なし)。1 列だけ送るとほかの列は変わらない。行の `eTag` は更新のたびに変わる。
    文字・数値・通貨・日付のみ・日時 (`Z` の文字)・選択肢・はい / いいえ・`ParentLookupId` (JSON の数値で送り、読むと文字)・`OwnerLookupId` が書けた
    (**ユーザーの列 (1 人) の `〜LookupId` は Graph では書ける。** コネクターも 2026-12-14 に書けるようにした)
  - 空にする (25): **`null` はどの種類でも 200 で、読み直すと `fields` に項目が無くなる** (文字・複数行・数値・通貨・日付のみ・日時・選択肢・参照・ユーザー・はい / いいえ)。コネクターの「null は JSON の null」で合っている。
    `""` は文字・複数行・選択肢だけ 200 で空になり、数値・通貨・日付・日時・参照・ユーザー・はい / いいえ は 400 `invalidRequest` (`Invalid request`) で値は変わらない。
    はい / いいえ を `null` にすると、既定値には戻らず項目が無くなる
  - 削除: `DELETE items/{id}` で 204。その後の `GET items/{id}` は 404 `itemNotFound`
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
- 2026-12-11 の必須の列 (27。Title が `required: true` の `ClbSampleCustomers` で、使い捨ての行): **Microsoft Graph は必須を強制しない。** Title を入れない `POST items` が 201 (行の `fields` に Title が無い)、
  Title を `null` にする `PATCH` も 200。SharePoint の画面では必須の列を空にして保存できないので、API で作った行だけが必須の列を空にできる
- 列の検証と一意の値 (2026-12-14。28。付与用のアプリで使い捨てのリストを `POST lists` で作り (列に `validation.formula: "=[QtyCheck]>=0"`、別の列に `indexed: true`・`enforceUniqueValues: true`)、実行用のアプリで行を書いて、リストを消した):
  - **列の検証は Microsoft Graph の書き込みでも効く** (必須と違う)。式に合わない値の作成・更新は 400 `invalidRequest`
    (`List data validation failed. Failure 1 - FieldName:"QtyCheck", FailureMessage: "列の検証に失敗しました。"`。**どの列かが文言に入る**)。行はできず、更新では値が変わらない。値を入れない作成は通る
  - **一意の値も効く**。同じ値の作成・同じ値への更新は 400 `invalidRequest` (`One or more fields with unique constraints already has the provided value.`。どの列かは言わない)。
    大文字・小文字だけ違う値 (`EXISTS` と `exists`) も同じ値として断られる。値の無い行は 2 つ以上作れる
  - リストの作成に書いた `validation` は効いたが、列の定義を読み直すと `validation` は null で返った (`$select` に書いても)。`validation.descriptions` に書いた文言は応答に出ず、SharePoint の既定の文言だった。
    `enforceUniqueValues`・`indexed` は読み直しても true
  - リストの検証 (リスト全体の式) は見ていない (Microsoft Graph で設定する口を確かめていない)。コネクター・Example を通したときの画面の文言も見ていない
- ユーザーの列 (1 人) の書き込み (2026-12-14。コネクターが `readOnly` でないユーザーの列を書けるようにした): 実物の `ClbTest` の `Owner` に、コネクターで作成・`null` で空にする・更新ができ、
  Microsoft Graph で直接読み直した値と一致 (`Live/LiveWriteTest`。書いた値は、既にある行の `OwnerLookupId` を借りた)。登録者・更新者 (`AuthorLookupId`・`EditorLookupId`) は `readOnly` なので書き込み不可のまま

## 7. 大きいリスト・`$batch`

要点:

- 5,000 行 (リスト ビューのしきい値) を超えるリストも、次ページをたどれば全部読める。インデックス付きの列の絞り込みは、結果が 5,000 行を超えても通る
- 1 回に読む行数は `$top=2000` にすると、既定 (200 行ずつ) の半分ほどの時間で済む
- `$batch` (20 個ずつ) は、全体が 200 でも、中の要求が 429 で断られることがある。1 つずつ送り直すと通る

記録:

- 2026-12-11 の **5,100 行のリスト** (18。検証用の Customers に 5,100 行を入れて Microsoft Graph に直接送り、後で消した。行数はどれも入れたデータから数えた数と一致):
  - 全件の読み出し (`items?$expand=fields`) は 200 行ずつ 26 ページで 5,100 行 (17 秒)。`$top=2000` は 3 ページ・`$top=5000` は 2 ページ (5,000 + 100) で、どちらも 8 秒ほど。しきい値のエラーにならない
  - インデックス付きの列の `$filter` はどれも 200: 文字の一致 (102 行)・値のどれか (3 つ = 306 行、20 = 2,040 行)・数値の一致・数値の範囲 (102 行、半分 = 2,499 行、ほぼ全件 = 5,049 行。値の無い行は入らない)・
    日付のみの列の範囲・日時の列の範囲。**結果が 5,000 行を超える絞り込みも、次ページをたどれば全部返る**
  - インデックスの無い列の `$filter` は、`Prefer` なしで 400 (17 行のリストと同じ)。`Prefer: HonorNonIndexedQueriesWarningMayFailRandomly` を付けると 5,100 行でも 200 で、合う 1 行が返った (2 ページ目が 0 行)。
    インデックス付きの列の一致 + インデックスの無い列の比較 (`Prefer` あり) も 200
  - `$orderby`: インデックス付きの列は昇順・降順とも 200 (3 ページまで見た)。インデックス付きの列の `$filter` と一緒でも 200。**インデックスの無い列の `$orderby` は、`Prefer` を付けても 422 `notSupported` (リスト ビューのしきい値を超えている)**
  - 5,100 行の作成は `$batch` (20 個ずつ) で 397 秒。待ち (429 など) は 2 回、`$batch` の中で受け付けられず 1 つずつ送り直した要求は 12 件
- 2026-12-11 の `$batch` (41): `POST $batch` に `GET items/{id}?$expand=fields` を入れると 200 で、要求ごとの `status` (200・404 `itemNotFound`) と `body` が返る (実行用のアプリ)。応答の並びは要求の順と限らない (`id` で対応させる)。
  `Live/` の準備は `POST items`・`DELETE items/{id}` を 20 個ずつ `$batch` で送っている。
  同じ日に、コネクターが複数の行の ID を `$batch` で読むようにした。`Live/` で、無い行 (404) が混ざっても `$batch` の応答だけで読めて、1 つずつの送り直しが起きないことを確認 (`BatchFallbackCount`)
- 2026-12-11: **`$batch` の中で受け付けられなかった要求の `status` は 429** (5,100 行の作成で 21 件・削除で 56 件。`$batch` そのものは 200 で、中の要求ごとに 429 が返る。1 つずつ送り直すと通った)。
  コネクターの読み出しの `$batch` も、中の 429 を 1 つずつ送り直す作り (実物のコネクターの読み出しでは、中の 429 はまだ起きていない)

## 8. コネクターを実物につないで確かめたこと

要点:

- 実物を相手にした自動テスト (`Live/` 33 件・`LiveBig/` 4 件) が、読み出し・書き込み・メタ情報・Teams の送信を確かめている
- 絞り込みを SharePoint に渡す形は、どれも「渡す道と全部たどる道 (`ForceFullScan`) の結果が同じ」ことを確かめてある。渡す形を足すときも、同じ確かめ方をする
- 数値の `>`・`<` は、2026-12-15 から、境界を含む `ge`・`le` に広げて渡している (下の 2026-12-11 の数値の範囲の確認は、`gt`・`lt` をそのまま渡していたときのもの。変えた後の `Live/`・`LiveBig/` も成功)

記録:

- 実物のテナントを相手にした自動テスト (`Live/`。33 件。2026-12-16 に、main (公開版の Extras 0.40.0 / Extras.Server 0.42.0 / Extras.Designer 0.40.0・本体 1.4.1) で通しで流して全部成功・スキップなし = 証明書・リストだけのアプリのテストも流れた。その前の通しは 2026-12-14 の 32 件。下の「コネクターを実物につないだ」と、1 章の「証明書での接続」・「リストだけのアプリでコネクターをつないだ」)
- 実物の 5,100 行のリストを相手にした自動テスト (`LiveBig/`。4 件。2026-12-11 に全部成功。数値の境界を広げた後の 2026-12-16 にも、main (公開版の Extras・本体 1.4.1) で全部成功 = 12 分半。名指しで流す)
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
- 2026-12-11: コネクターが行の一覧を `$top=2000` で読むようにした。`Live/` で、`$top=60` にして 205 行を次ページ 3 回で全部読めること・既定で 1 回で読めることを確認 (11)
- 2026-12-11: **5,100 行のリストをコネクターで読んだ** (`LiveBig/` の 4 件が成功。18): `MaxRows` を 10,000 にすると全件 (2,000 行ずつ 3 回) を重複なく読める。既定の `MaxRows` (5,000) では全部読む問い合わせはコネクターの例外で、
  インデックス付きの列で絞る問い合わせは通る。一致・値のどれか・数値の範囲 (結果が 2,499 行のものも)・日付のみの範囲と一致・日時の範囲・インデックスの無い列だけの条件の 9 通りで、渡す道と全部たどる道の行数が、入れたデータから数えた数と同じ

## 9. Teams の通知

要点:

- 通知を送るアプリの登録に、API の許可は要らない (Teams アプリのマニフェストのリソース固有の同意 `TeamsActivity.Send.User` で足りる)。成功は 204
- 宛先の利用者に Teams アプリが入っていないと 403。テナント全体の `TeamsActivity.Send` を足しても同じ。テナントの中の存在しない人も同じ 403 で、見分けられない
- リンクの `TeamsAppId` は、組織のアプリなら Teams 管理センターのアプリ ID (マニフェストの `id` と別の値)
- 通知のクリックで開くタブのページには、`subEntityId` が `subPageId` として渡る。そこからアプリの画面へ進む形は、ブラウザに開く形とタブの中に出す形の両方を確かめた (Web 版とデスクトップ版)。タブの中に出す形では、アクティビティの一覧を左に残したまま、右にアプリの画面が出る
- メンションの通知 (Extras の RichTextField → `TeamsMentionNotifier`) は、届かない人がいても保存は成功し、ほかの人への送信も止まらない

記録:

- Teams (2026-12-09): API の許可を付けていないアプリの登録 + マニフェストの `TeamsActivity.Send.User` (`webApplicationInfo.resource` は `api://<クライアント ID>`) の Teams アプリを組織のアプリとして上げ、
  利用者が自分で入れた後、その利用者の UPN 宛ての `sendActivityNotification` が 204。通知はすぐアクティビティに出た (51・55)。
  文面は 3 行: `templateText` に `senderName` を入れたもの・`previewText`・`topic.value`。組織のアプリの `TeamsAppId` (Teams 管理センターのアプリ ID) はマニフェストの `id` と別の値で、
  その ID のリンクのクリックで Teams アプリが開いた (52。このときのタブは仮のページ)
- 通知の `activityType` がマニフェストに無い名前のとき (2026-12-14): 400 `BadRequest` (`Specified activity with type '<名前>' could not be found in the app manifest.`)
- Teams アプリを入れていない利用者への送信 (2026-12-14。56 の一部): 通知用のアプリ (API の許可なし・リソース固有の同意だけ) で、アプリを入れていない利用者 B 宛てに送ると **403 `Forbidden`**
  (`Missing role permissions on the request. API requires one of 'TeamsActivity.Send, TeamsActivity.Send.User'. Roles on the request ''. Resource specific consent grants on the request ''.`)。
  同じ要求が利用者 A 宛てなら 204。宛先は、リストのユーザーの列が返す利用者 B の `Email` を UPN として使った。`TeamsNotifier` ではこれが `Failed`・`Forbidden` になる (2026-12-15 に、Example のメンションの通知で実物の `TeamsNotifier` が `Failed` と同じ文言を返すことを確認。下。エラーの種類 `Forbidden` はログに出ないので見ていない)
- テナント全体の `TeamsActivity.Send` (2026-12-14。56。通知用のアプリに一時的にアプリケーションの許可 `TeamsActivity.Send` を足して同意し、トークンの `roles` に入ったことを見てから送った): アプリを入れていない利用者 B 宛ては**やはり 403 `Forbidden`**
  (`Application with AAD App Id '<クライアント ID>' is not authorized to generate custom text notifications about '/v1.0/users/<UPN>/teamwork/…sendActivityNotification' to the recipient. Ensure that the expected Teams app is installed in the target scope (user, team, or chat).`)。
  アプリを入れている利用者 A 宛ては 204。公開資料のとおり、全体の許可でも宛先にアプリが入っていることが要る。**この文言にはクライアント ID と宛先の UPN が入る** (`TeamsNotificationResult.Message` にそのまま出る。シークレットは入らない)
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
- 2026-12-15 の **メンションの通知が届かない場合・複数の人・「全員」・保存し直し** (`Docs/Details/ExampleMentionCases.md` の表の 1〜6。担当者が Example の画面で操作し、サーバーのログの `Mention notification` の行を読み合わせた。通知用のアプリはリソース固有の同意だけ):
  - Teams アプリを入れていない人 (利用者 B): 保存は成功し、通知は出ない。ログに `Mention notification by 'Teams' to user '<Example のユーザーの Id>' failed: Failed: Microsoft Teams: Missing role permissions on the request. API requires one of 'TeamsActivity.Send, TeamsActivity.Send.User'. … (HTTP 403, Forbidden, request-id …)`
    (`TeamsNotifier` の結果は `Failed`。12/14 に Microsoft Graph へ直接送ったときと同じ文言)。**この文言にクライアント ID と宛先の UPN は入らない** (入るのは、テナント全体の `TeamsActivity.Send` を付けたときの別の文言)
  - テナントのドメインの中の、存在しない人のアドレス: **利用者 B と同じ 403 `Forbidden`・同じ文言** (404 にならない)。ログからは「アプリを入れていない人」と見分けられない。別のドメインのアドレスは見ていない
  - メールがアドレスの形でない人 (`@` の無い文字): Microsoft Graph に送らずに失敗 (ログに `RecipientUserId must be the Microsoft Entra object id (GUID) or the user principal name of the user.`。HTTP のステータスも `request-id` も無い)。メールが空の人: 届け方が呼ばれず、ログにも出ない
  - 1 回の保存で 5 人 (利用者 A・利用者 B・存在しない人・形でない人・空の人): 利用者 A に 1 件だけ届き、ほかの人の失敗 (ログに 3 行) で止まらない。成功した送信はログに出ない
  - 「全員」: 候補の全員が宛先になり、結果は 5 人のときと同じ。**送った人は「全員」でも外れる** (利用者 A のメールを持つユーザーでログインして「全員」で送ると、利用者 A には届かず、ほかの 3 人の失敗の行は出る)
  - 保存し直し: 人を足さずに本文を変えて保存しても送り直さない (ログに行が増えない)。人を足した保存では、足した人にだけ送る (メンション済みの人の行は出ない)
- 2026-12-15 の **デスクトップ版の Teams** (表の 7。53): 利用者 A のデスクトップ版の Teams で、メンションの通知 (文面は Web 版と同じ) → クリックでタブに確認用のページ → 「アプリで開く」でブラウザに Example の案件の画面、まで通った
  (同じ PC・Example は `http://localhost:5085`。担当者が確認)
- 2026-12-23 の **メンションの通知から、タブの中の Example へ** (53・61): Example を `-TeamsTab` で動かし、メンションの通知のリンク先をタブだけの Teams アプリのタブ (`TabEntityId` = `example`) にした。
  案件の「連絡」の欄で利用者 A をメンションして保存 → 利用者 A のアクティビティに通知 → クリックで、**アクティビティの一覧を左に残したまま、右の Teams アプリの画面の中に Example の案件の詳細の画面**が出た (メンションした本文も表示)。
  通知を送る Teams アプリとタブを持つ Teams アプリが別でも、この形になる。**デスクトップ版と Web 版で同じように表示された** (同じ PC。担当者が確認)
- 2026-12-25 の **Teams アプリを入れた直後** (Web 版の Teams): 利用者がストアでアプリの「追加」を押すと、その場でそのアプリの個人用のタブが開き、左のバーにアプリのアイコンが出た。
  通知からではないので、ページに渡る値 (`context.page.subPageId`) は無く、`context.page.id` はタブの `entityId` (`app`) だった (確認用のページの表示。担当者が確認)

## 10. Example とデザイナ

記録:

- 2026-12-11 の Example: 付与用のアプリ (`Sites.FullControl.All`) で `POST sites/{siteId}/lists` (列つき)・参照の列の追加 (`POST lists/{id}/columns`。`lookup.listId`・`indexed: true`)・行の作成ができた (`Example/Data/setup-sharepoint.ps1`。担当者が実行)。
  その 2 つのリストに実行用のアプリでつなぎ、メタ情報の更新 (`Tools/UpdateMetadata`)・デザイナの CLI の `sql`・`deploy`・Web アプリの起動・ログイン・取引先と案件の一覧の API (案件は取引先の名前の結合つき) が 200 で、見本の行が返った。
  ブラウザの画面 (取引先・案件の一覧と詳細・編集の保存・新規作成・削除・取引先別の案件金額・案件の自由集計) は担当者が確認。「確認済」に触らずに作った行は、列の既定値 (いいえ) で保存された。
  同じ日に、絞り込みを広げた後の Example の画面 (一覧・検索・集計) と、保存の失敗の見え方を担当者が確認: 編集中に SharePoint の画面で同じ行を更新 →「他のユーザーが更新しています…」で止まり上書きされない (`__spETag` の楽観ロック)・
  行を削除 →「更新に失敗しました」・1 行テキストに 300 文字 → Microsoft Graph が 400 `invalidRequest` (`Invalid request`。どの列かは言わない) で保存されない
- 2026-12-15 の Example のメンションの通知の準備 (`Docs/Example.md` の手順の 1・2・4): 付与用のアプリで `setup-sharepoint.ps1` をもう一度実行すると、既にある `ClbSampleProjects` に連絡の列 `Discussion` だけが足された
  (`POST lists/{id}/columns` に `text: { allowMultipleLines: true, textType: plain }`。リストと行はそのまま)。実行用のアプリでメタ情報を取り直すと `Discussion` が入り、
  デザイナの CLI のデザインチェックが実物のメタ情報で指摘 0 件・デプロイ成功。環境変数 `M365Teams__*` を入れた `start-example.ps1` で起動し (「メンションの通知 (Teams): 送る」)、`http://localhost:5085/` が 200。
  同じ日に、**画面での通しを担当者が確認** (手順の 5〜7): メンションされる人のユーザーを作り (メール = 利用者 A の UPN)、案件の「連絡」の欄でメンションして保存 → 利用者 A の Teams のアクティビティに通知が届く → クリックで案件の画面へ進む、まで全部通った。
  RichTextField が実際に作る HTML (メンションの印・箇条書き・太字など) も、保存して開き直した表示に問題なし (Teams は Web 版・Example は同じ PC の `http://localhost:5085`)
- デザイナの画面で、メニュー「SharePoint のメタ情報を更新」が実物から取って成功し、その後のデザインチェックに SharePoint 関係の指摘が出ないこと (2026-12-11。Example のデザインで担当者が確認)
- Example へのメンションの通知の組み込み (2026-12-15。実物には送っていない): Example のサーバー (dotnet CLI)・デザイナ (VS の MSBuild) のビルド、デザイナの CLI のデザインチェック
  (メタ情報に連絡の列を足した写しで指摘 0 件・宛先の項目の名前を誤ると `RichTextFieldDesign:12`・メタ情報を取り直す前は `DesignCheckContext:13` = 列が無い)、作り物の設定でのサーバーの起動 (設定 `M365Teams`・`TeamsMention` の読み込み)
- デザイナの GUI テスト (`.DesignerTest`。5 件。2026-12-11 に全部成功。Extras を上げた後の 2026-12-15 にも成功): メタ情報が無いときのデザインチェックの案内と行のダブルクリック・メタ情報があるときは案内なし・`Lists` が空なら案内なし・
  接続文字列が誤りでもプロジェクトを開けて、デザインチェックに誤りが 1 件 (シークレットは出ない)・メニューの更新はエラーの表示
- Example のホストの例外の処理 (2026-12-23。SharePoint・DB には触っていない): `ExceptionHandlerUtils.UseExceptionHandlerSendToFront` だけを小さなホスト (Kestrel・既定のログの設定) に組み込み、本番の設定 (`Production`) で動かした。
  未処理の例外の応答は「サーバーでエラーが発生しました。(Id: …)」で、ログの「Request failed. TraceIdentifier=… 例外の型: 例外の文言」の行の値が、応答の Id と同じだった。ASP.NET Core が出す例外の全文の行には Id が無い。
  本体の例外 (`LowCodeException`) では、この行は出ない。開発の設定でも行は出る。Example の全体を本番の設定で起動して、SharePoint の読み出しを失敗させる確かめはしていない (`Docs/TODO.md` の 1)

## 11. 公開資料で前提どおりと分かったこと (実測ではない)

調査の回答 ([M365-REQ-01.md](M365-REQ-01.md)) で、公開資料から前提どおりと分かったことです。上の章に同じ内容の記録が無いものは、実物では見ていません。

- ファセットの綴り (`textType: richText`・`format: dateOnly`・`displayAs: checkBoxes`・`allowMultipleValues`・`allowMultipleSelection`) (2)
- 行の `id` は文字・`eTag` は外側の二重引用符も値の一部でそのまま `If-Match` に送る (12・13・22)
- `PATCH items/{id}/fields` は `If-Match` を見て、版が違えば 412 (22)。応答は fieldValueSet で新しい版は分からない (21)。PATCH は部分更新 (29)
- `$filter=fields/Code eq 'A-1'`・`fields/Area eq 12` の形 (31)。絞り込みに使えるインデックス付きの列は 1 回に 1 つ (36) = いまの「一致 1 つだけ渡す」と合う
- 次ページは `@odata.nextLink` の URL をそのまま GET (11)
- 証明書のアサーション (`PS256`・`x5t#S256`・`aud` = トークンのエンドポイントの URL の全体) (43)
- Teams: 宛先は URL で決まり本文に `recipient` は要らない・成功は 204 (51)。`chainId` (58)。全体の許可 `TeamsActivity.Send` でも宛先の利用者にアプリが入っていることが要る (56)
