# 追加調査の依頼 (REQ-01): Microsoft Graph の SharePoint リストと Teams の通知の実際の挙動

依頼日　2026-12-06　／　依頼元　Codeer.LowCode.Blazor.Connectors.M365 の実装担当

## 背景

コネクターは、SharePoint Online のリストの読み書きを **Microsoft Graph v1.0** (`sites/{siteId}/lists/{listId}/...`)、
Teams の通知を `users/{id}/teamwork/sendActivityNotification` で実装した (作りはリポジトリの `CLAUDE.md` の「設計」)。
実物の Microsoft 365 のテナントにはまだ一度もつないでおらず、下の項目は `M365-API.md`・`M365-Design.md` と公開資料の読みから置いた前提のまま実装してある。
前提が違えばコードを直すので、**実際の要求と応答で**確かめたい。

いまの実装は、確かめていないことを避けるために控えめにしてある: SharePoint に渡す絞り込みは「行の ID を指定して 1 行ずつ読む」と
「インデックス付きのテキスト / 数値の列の一致 1 つの `$filter`」だけで、それ以外の条件・並び・ページ・件数・集計は、リストの行を全部読んでからメモリで処理する。
A〜C は「いまのコードの前提が合っているか」、D は「絞り込みを SharePoint に任せる範囲を広げられるか」、E・F は認証と Teams。

## 回答の形

- 項目ごとに「前提どおり / 違う (実際はこう) / 条件による / 確認できず」のどれかを先頭に書く
- 根拠は、公式資料なら URL と該当箇所の引用、実測なら要求 (メソッド・URL・ヘッダー・本文) と応答 (ステータス・ヘッダー・本文) をそのまま。
  テナント名・サイト名・ID・利用者名・トークン・シークレットは伏せる (`contoso`・`<list-id>` などに置き換える)
- 公式資料と実測が食い違うときは両方を書く
- 推測は推測と書く。SharePoint の REST API (`_api/web/lists`) や CSOM の挙動からの類推は根拠にしない (Microsoft Graph v1.0 でどうなるかを知りたい)。beta だけの機能は beta と明記する
- 実測できるテナントが無ければ、公式資料・Microsoft Q&A・GitHub の issue で分かった範囲と、実測に必要な条件 (ライセンス・権限・リストの作り) を書く
- 実測は Microsoft 365 開発者プログラムのテナントか検証用のテナントで行う。業務のデータのあるサイトでは行わない

## 実測用のリスト

次の列を持つリスト `ClbTest` (と、参照先のリスト `ClbTestParent`) を作って使う。行は 3 行以上 (全部の列に値のある行・全部が空の行・日本語と記号 `'` `&` `#` `%` を含む行)。

| 列 (内部名) | 種類 |
|---|---|
| Title | 1 行テキスト (既定) |
| Code | 1 行テキスト・**インデックス付き** |
| Memo | 複数行テキスト (プレーン) |
| Rich | 複数行テキスト (書式つき) |
| Amount | 数値 (小数 2 桁) |
| Area | 数値・**インデックス付き** |
| Price | 通貨 |
| Active | はい / いいえ |
| Due | 日付と時刻 (**日付のみ**) |
| ContactAt | 日付と時刻 (日付と時刻) |
| Rank | 選択肢 (ドロップダウン) |
| Tags | 選択肢 (複数選択) |
| Parent | 参照 (`ClbTestParent` の Title)・**インデックス付き** |
| Parents | 参照 (複数) |
| Owner | ユーザー (1 人) |
| Members | ユーザー (複数) |
| Calc | 集計値 (`=[Amount]*2`) |
| Link | ハイパーリンク |
| 日本語の列 (表示名「担当部署」で作る) | 1 行テキスト |

サイトの地域の設定のタイムゾーンは (UTC+09:00) 大阪、札幌、東京 にする。

## A. 列の定義 (`GET sites/{siteId}/lists/{listId}/columns`)

コードの前提: `$select=id,name,displayName,hidden,readOnly,required,indexed,text,number,currency,boolean,dateTime,choice,lookup,personOrGroup,calculated` を付けて読み、
列の種類は「どのファセット (`text`・`number` など) のオブジェクトがあるか」で決める。`hidden` が true の列は捨てる。

1. 上の `$select` つきの要求は通るか。応答の全文の例 (上のリストの全部の列)。`hidden` は `$select` に書かないと返らないという理解で合っているか (書かなくても返るか)
2. 列の種類ごとに、どのファセットが付くか: 1 行テキスト・複数行 (プレーン / 書式つき)・数値・通貨・はい / いいえ・日付のみ・日付と時刻・選択肢 (ドロップダウン / ラジオ / 複数選択)・参照 (1 つ / 複数)・ユーザー (1 人 / 複数)・集計値・ハイパーリンク・画像・場所・管理されたメタデータ。
   コードは `text.textType == "richText"` を書式つき、`dateTime.format == "dateOnly"` を日付のみ、`choice.displayAs == "checkBoxes"` を複数選択、`lookup.allowMultipleValues`・`personOrGroup.allowMultipleSelection` を複数として見ている。値の綴りは合っているか
3. `indexed` は列の設定の「インデックス付きの列」と一致するか。`Title`・`ID`・`Created`・`Modified` の `indexed` はどう返るか
4. `readOnly` が true で返る列の一覧 (`Created`・`Modified`・`Author`・`Editor`・`ID`・集計値 など)。集計値は `readOnly` が true か
5. `required` は列の設定の「この列への情報の入力を必須にする」と一致するか
6. `name` (内部名) に使われる文字。日本語の表示名で作った列の `name` の実例 (`_x62c5__x5f53_...` の形か)。コードは `^[A-Za-z_][A-Za-z0-9_]*$` に合わない `name` の列を捨てている。捨てられる実在の列はあるか
7. 既定のリストに最初からある列 (`LinkTitle`・`LinkTitleNoMenu`・`ContentType`・`Attachments`・`Edit`・`DocIcon`・`_UIVersionString`・`ComplianceAssetId` など) の `hidden`・`readOnly`・ファセットの一覧。`hidden` が false で利用者に見せる意味の無い列を知りたい
8. 列の定義は 1 回の応答で全部返るか (`@odata.nextLink` が付くことがあるか)
9. `lookup.listId` は参照先のリストの ID (GUID) か。形 (波かっこ・大文字小文字)

## B. 行の読み出し

コードの前提: `GET .../items?$expand=fields` で全部の列が返り、`@odata.nextLink` をたどる。行の ID は `id` (数字の文字)、版は `eTag`。

10. `GET .../items?$expand=fields` の応答の全文の例 (上のリストの行)。`$expand=fields` だけで全部の列が返るか、`$expand=fields($select=...)` で列を名指ししないと返らない列があるか (参照・ユーザー・集計値・複数行テキストなど)
11. `$top` を付けないときの 1 回の件数と、`$top` の上限 (999 か 5000 か)。`@odata.nextLink` は `https://graph.microsoft.com/v1.0/...` で始まる絶対 URL で、そのまま GET すればよいか。`$expand`・`$filter` は nextLink に引き継がれるか
12. 行の `id` は JSON の文字 (`"12"`) か数値か。`fields.id` も返るか (同じ値か)
13. 版: 行の `eTag` と `@odata.etag` の実例 (`"\"<GUID>,3\""` の形か)。`fields@odata.etag`・`fields` の中の `@odata.etag` との違い。更新のたびに必ず変わるか。添付の追加・コメント・「いいね」で変わるか
14. 値の形 (種類ごとの JSON の実例。値のある行と空の行):
    - 数値・通貨: JSON の数値か文字か。小数・大きい桁・指数表記になる値
    - はい / いいえ: `true` / `false` か。空の行ではキーごと無いか
    - 日付と時刻: `"2026-12-06T08:00:00Z"` の形 (UTC・秒まで) か
    - **日付のみ**: サイトのタイムゾーンのその日の 0 時を UTC にした時刻 (東京なら `"2026-12-05T15:00:00Z"` が 12 月 6 日) で返るか。リストの列の設定・サイトの設定・アプリのトークンで変わるか
    - 選択肢 (1 つ): 文字か。複数選択: 文字の配列か (`Tags@odata.type` が付くか)
    - 参照 (1 つ): `ParentLookupId` (文字の `"3"` か数値か) と `Parent` (表示の値) の両方が返るか。複数: どんな形か
    - ユーザー (1 人): `OwnerLookupId` の値は何の ID か (サイトのユーザー情報の一覧の ID という理解で合っているか)。メールアドレスや Entra ID のオブジェクト ID を `fields` から得る方法はあるか
    - 集計値: 式の結果が数値・日付・文字のとき、それぞれどんな形か (`"float;#200.00"` のような形になることがあるか)
    - 複数行 (書式つき): HTML の文字か
    - ハイパーリンク: どんな形か
15. 空の値: キーごと省かれるか、`null` か、`""` か (種類ごと)
16. `GET .../items/{id}?$expand=fields` の応答。無い ID は 404 か (`error.code` は `itemNotFound` か)。ごみ箱に入った行は 404 か
17. 並び: `$orderby` を付けないときの順序 (ID の昇順か)。ページをたどる間に行が足された・消されたとき、行が重なる・抜けることがあるか
18. 行数の多いリスト (5,000 行を超える) で、`$filter` なしの `GET .../items?$expand=fields` は最後までたどれるか (リスト ビューのしきい値に掛かるか)
19. 件数だけを得る方法 (`$count=true` + `ConsistencyLevel: eventual`・`list.items/$count` など) は v1.0 のリストの行で使えるか

## C. 書き込み

コードの前提: 作成は `POST .../items` に `{"fields":{...}}`、更新は `PATCH .../items/{id}/fields` に列の値のオブジェクト + `If-Match: <行の eTag>`、削除は `DELETE .../items/{id}`。

20. 作成の応答: ステータス (201)・本文に `id`・`eTag`・`fields` が返るか
21. 更新の応答: ステータスと本文 (fieldValueSet だけか)。更新後の新しい `eTag` は応答のどこかで分かるか (ヘッダー・本文)
22. **`PATCH .../items/{id}/fields` は `If-Match` を見るか。** 古い eTag を送ると 412 (`error.code` は何か) になるか。`If-Match` に送る値は行の `eTag` そのまま (二重引用符つき) でよいか。`@odata.etag` の値でもよいか。
    `fields` ではなく `PATCH .../items/{id}` (本文 `{"fields":{...}}`) のほうだけが `If-Match` を見る、ということはないか
23. `DELETE .../items/{id}` は `If-Match` を見るか (古い eTag で 412 になるか)。応答 (204)。消した行はサイトのごみ箱に入るか。無い ID は 404 か
24. 値の書き方 (種類ごとに、通る本文と通らない本文の実例):
    - 数値・通貨: JSON の数値。文字 (`"12.5"`) も通るか
    - 日付と時刻: `"2026-12-06T08:00:00Z"`。時差つき (`+09:00`)・ミリ秒つきも通るか
    - **日付のみ**: `"2026-12-05T15:00:00Z"` (東京の 12 月 6 日 0 時) を送ると 12 月 6 日として保存されるか。`"2026-12-06"` だけ・`"2026-12-06T00:00:00Z"` を送るとどの日になるか
    - 選択肢 (1 つ): 選択肢に無い値を送ると通るか (「値を入力できる」の設定の有無で)
    - 複数選択: `"Tags@odata.type": "Collection(Edm.String)", "Tags": ["A","B"]` の形で通るか
    - 参照 (1 つ): `"ParentLookupId": 3` (数値) と `"ParentLookupId": "3"` (文字) のどちらが通るか。参照先に無い ID を送ったときの応答
    - 参照 (複数)・ユーザー (1 人 / 複数): 書き方 (`"OwnerLookupId": 12`・`"MembersLookupId@odata.type": "Collection(Edm.Int32)"` など)
    - 書式つきの複数行: HTML の文字を送るとそのまま保存されるか (SharePoint が書き換えるか)
25. 空にする書き方: `null` を送ると列が空になるか (種類ごと。テキスト・数値・日付・選択肢・参照・はい / いいえ)。`""` との違い
26. 読み取り専用の列 (`Created`・`Modified`・`Author`・集計値・`id`) を本文に入れたときの応答 (無視か・400 か)
27. 必須の列を空のまま作成・更新したときの応答 (API では必須が確かめられず保存される、という記述を見たことがある。実際はどうか)
28. 列の検証 (列の設定の数式)・リストの検証・一意の値の制約に反したときの応答の形 (`error.code`・どの列かが分かるか)
29. 本文に無い列は変わらないか (PATCH は部分更新か)
30. 書き込みで 5xx・タイムアウトになったとき、処理されていないと言える応答はあるか (二重登録を避けるため、いまは書き込みの 5xx と応答なしを全部「結果不明」にして、やり直していない)。
    429・503 に `Retry-After` が付くとき、その書き込みは処理されていないと言えるか

## D. 絞り込み・並びを SharePoint に任せられる範囲 (広げるための調査)

いまは `$filter=fields/Code eq 'A-1'` (インデックス付きのテキスト) と `$filter=fields/Area eq 12` (インデックス付きの数値) だけを送っている。

31. 上の 2 つの形はそのまま通るか (`fields/` の前置き・数値を引用符なしで書く形)。数値を `'12'` と引用符つきで書かないと通らない、ということはないか
32. インデックスの無い列を `$filter` に書いたときの応答 (400 で `Field 'X' cannot be referenced in filter or orderby as it is not indexed.` か)。
    `Prefer: HonorNonIndexedQueriesWarningMayFailRandomly` を付けると通るか。そのヘッダーつきの要求は、行数の多いリスト (5,000 行超) でどうなるか
33. 文字の `eq` は大文字と小文字・全角と半角・ひらがなとカタカナを区別するか (コードは「SharePoint は区別しない」前提で、読んだ行を区別ありで絞り直している)
34. 使える演算子と関数 (インデックス付きの列で): `ne`・`gt`・`ge`・`lt`・`le`・`and`・`or`・`not`・`startswith`・`contains`・`endswith`・`in`・`null` との比較 (`fields/Code eq null`)。
    通らない書き方を送ったときの応答。種類ごと (テキスト・数値・日付と時刻・日付のみ・はい / いいえ・選択肢・参照) に
35. **参照の列の ID での絞り込み**: `$filter=fields/ParentLookupId eq 3` と `eq '3'` のどちらが通るか。参照の列にインデックスが要るか。
    (親の行に属する子の行を読むのに使いたい。いまは子のリストを全部読んでいる)
36. `and` でつないだ複数の条件 (`fields/Area eq 12 and fields/Code eq 'A-1'`)・`or` (`fields/Area eq 1 or fields/Area eq 2`) は通るか。片方だけインデックス付きのときは
37. 日付と時刻・日付のみの列のリテラルの書き方 (`fields/ContactAt ge '2026-12-01T00:00:00Z'` か、引用符なしか)
38. 行の ID での絞り込み: `$filter=id eq 3`・`fields/id eq 3`・`fields/ID eq 3` のどれが通るか。複数の ID を 1 回で読む方法 (`id in (1,2,3)`・`or` のつなぎ) はあるか。
    (いまは `GET items/{id}` を ID ごとに送っている。50 個で 50 要求)
39. `$orderby=fields/Area`・`fields/Area desc`・複数の列の並びは通るか。インデックスが要るか。`$orderby` と `$filter` を別の列で一緒に使えるか。`$orderby` つきで nextLink をたどれるか
40. `$expand=fields($select=Title,Code)` で列を絞ると応答が速く / 小さくなるか。`$select` に書ける列の数に上限はあるか
41. `$batch` (JSON バッチ・1 回 20 要求) で `GET items/{id}` をまとめられるか。バッチの中の 1 件が 429 のとき全体はどうなるか
42. 変更の差分 (`items/delta`) は v1.0 のリストで使えるか (将来のキャッシュ用。いまは使っていない)

## E. 認証・権限・運用

コードの前提: クライアント資格情報フロー。シークレットなら `client_secret`、証明書なら自前で作った JWT (`alg: PS256`・ヘッダーに `x5t#S256` = 証明書の DER の SHA-256 を base64url・
`aud` = トークンのエンドポイントの URL・`iss` = `sub` = クライアント ID・`jti`・`nbf`・`exp` = 10 分後) を `client_assertion` で送る。MSAL は使っていない。

43. 上の JWT (PS256 + `x5t#S256`) は Microsoft Entra ID に受け入れられるか。`x5t` (SHA-1) + RS256 でないと通らないテナント・クラウドはあるか。`aud` は `https://login.microsoftonline.com/{tenant}/oauth2/v2.0/token` でよいか (`/v2.0` だけの形が要るか)
44. `Sites.Selected` (アプリケーションの許可) だけを持つアプリで、サイトへの `write` の付与 (`POST sites/{siteId}/permissions`) をした後、
    `sites/{siteId}/lists/{listId}/columns`・`items` の GET / POST / PATCH / DELETE は全部通るか。`read` だけのときに書き込みは 403 か
45. `Lists.SelectedOperations.Selected` だけを持つアプリで同じ要求は通るか。リストへの付与の手順 (API と本文)。v1.0 で使えるか
46. サイトの ID を得る方法: `GET sites/{hostname}:/sites/{path}` は `Sites.Selected` のアプリで通るか (付与したサイトなら通るか)。
    コードは接続文字列に `contoso.sharepoint.com,<GUID>,<GUID>` の形の ID を書かせている。`sites/{hostname}:/sites/{path}:/lists/...` の形でも同じ要求が通るか
47. リストの ID (GUID) を得る方法 (`GET sites/{siteId}/lists?$select=id,name,displayName`)。`Sites.Selected` で通るか。SharePoint の画面からリストの ID を知る手順
48. 絞られたとき (429・503) の応答: `Retry-After` は必ず付くか・秒数の実例。`RateLimit-*` ヘッダーは付くか。アプリ単位・テナント単位の上限の公式の数字
49. エラーの本文の形 (`{"error":{"code","message","innerError":{"request-id","date","client-request-id"}}}`)。401 (期限切れのトークン)・403 (権限なし)・404 の `error.code` の実例。
    応答ヘッダーの `request-id` は必ず付くか
50. アクセストークンの有効期間 (`expires_in` の実例)。期限の前に取り消された (シークレットを消した・許可を外した) トークンでの要求の応答

## F. Teams の通知 (`POST users/{userId}/teamwork/sendActivityNotification`)

コードの前提: 本文は下の形。成功は 204。宛先は URL の `{userId}` (Entra ID のオブジェクト ID)。

```json
{
  "topic": { "source": "text", "value": "点検記録 #12", "webUrl": "https://teams.microsoft.com/l/entity/<Teams アプリの ID>/<タブの entityId>?context=%7B%22subEntityId%22%3A%22...%22%7D" },
  "activityType": "mentioned",
  "previewText": { "contentType": "text", "content": "..." },
  "templateParameters": [ { "name": "actor", "value": "山田" } ],
  "chainId": 42
}
```

51. 上の本文で 204 になるか。`recipient` を本文に書く必要は無いか (`users/{id}/teamwork/...` の形では要らない、という理解)
52. **`webUrl` の `<Teams アプリの ID>` は何の ID か**: マニフェストの `id` か、組織のアプリ カタログに上げたときに付く ID (`teamsApp.id`) か、`externalId` か。
    組織のカタログに配ったアプリで、マニフェストの `id` を使ったリンクは通知のクリックで正しくタブを開くか
53. `webUrl` の検証: Teams のリンク以外 (自分のアプリの `https://...`) を書くと 400 か。`context` の `subEntityId` に入れられる長さ・文字。
    クリックでタブが開いたとき、タブのページは Teams の JavaScript SDK (v2) の `app.getContext()` の `page.subPageId` でその値を受け取れるか
54. マニフェストの最小の実例 (通るもの全文。秘密は伏せる): `manifestVersion`・`id`・`staticTabs` (個人用のタブ)・`validDomains`・`webApplicationInfo` (`id` = アプリの登録のクライアント ID・`resource`)・
    `activities.activityTypes` (`type`・`description`・`templateText`)・`authorization.permissions.resourceSpecific` (`TeamsActivity.Send.User`・`Application`)。
    リポジトリの `Docs/TeamsApp/manifest.template.json` に誤りがあれば指摘
55. `TeamsActivity.Send.User` (リソース固有の同意) だけで送れる条件: 利用者が自分でアプリを入れたとき・管理者がセットアップ ポリシーで配ったとき、それぞれ同意は成立するか。
    成立していないときの応答 (403 の `error.code` と文言)。アプリを入れていない利用者への応答 (403 か 404 か)
56. アプリケーションの許可 `TeamsActivity.Send` (テナント全体・管理者の同意) を持つとき、利用者がアプリを入れていなくても送れるか (入れていることは引き続き必要か)
57. `activityType` がマニフェストに無いとき・`templateParameters` の名前が `templateText` と合わないときの応答
58. `chainId` を同じ値でもう一度送ると、前の通知は置き換わるか (件数が増えないか)
59. 上限: 1 利用者あたり・1 アプリあたりの送信の数。超えたときの応答 (429 と `Retry-After`)
60. 宛先の利用者のオブジェクト ID を、メールアドレス・UPN から得る方法と要る許可 (`GET users/{upn}?$select=id` に `User.Read.All` か `User.ReadBasic.All` か)。
    `users/{upn}/teamwork/sendActivityNotification` と UPN をそのまま書いても送れるか。ゲストの利用者に送れるか
61. Teams アプリのタブに業務アプリのページをそのまま出すための条件 (`Content-Security-Policy: frame-ancestors`・Cookie の `SameSite`・タブの中でのログイン)。
    タブを「ブラウザで業務アプリを開くだけの案内のページ」にする場合の、Teams のデスクトップ / Web / モバイルでの動き (`app.openLink`・`window.open` のどれが使えるか)
