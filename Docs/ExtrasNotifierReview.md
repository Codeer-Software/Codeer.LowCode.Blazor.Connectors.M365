# Extras の届け方の口のレビュー (Extras の担当へ)

[ExtrasNotifierRequest.md](ExtrasNotifierRequest.md) で頼んだ「メンションの通知に、メール以外の届け方を差し込む口」の実装を、頼んだ側 (Connectors.M365) で読んだ結果です (2026-12-15)。
Extras のリポは変えていません。直すかどうか・どう直すかは Extras の担当が決めてください。

## 結論

- 依頼書の「要ること」1〜6 と「Extras からの回答」のとおりに実装されています。重大な不具合は見つかりませんでした
- 直してほしいこと: 1 件 (届け方の名前の前後の空白。下の 1)
- 知らせておくこと: 2 件 (裏の送信の並び方と Teams の流量・要求の出し直し。下の 2・3。どちらも Extras の文書に書いてある動きで、Teams をつないだときの見え方を足したもの)
- 確かめて、問題なしと分かったこと: 1 件 (編集の画面の取り消し。下の 4)

公開のときの版の番号は、人が決めることなので、この指摘には入れていません。

## 見た範囲

| | 内容 |
|---|---|
| 対象 | Extras のブランチ `feature/mention` のコミット `fda6f26` (行の番号はこのコミットのもの) |
| 読んだもの | `Extras.Server` の `Mention/MentionApi.cs`・`Notification/` の型、`Extras` の `Designs/MentionNotifiers.cs`・`Designs/RichTextFieldDesign.cs` (設計チェックと名前の変更の追従)・`Fields/RichTextField.cs` の差分・`Mention/MentionNotifyResponse.cs`、`Extras.Designer` の `MentionNotifiersViewModel.cs`・`MentionNotifiersPropertyControl.xaml(.cs)`、テストの `MentionApiDbTest.Notifier.cs` (前半) |
| 流したもの | `dotnet test Codeer.LowCode.Blazor.Extras.Test --filter "FullyQualifiedName~Mention\|FullyQualifiedName~RichTextFieldDesignCheck"` が 148 件成功・失敗 0 |
| 実物での通し | Connectors.M365 の Example に組み込み、画面でメンションして保存 → Teams に届く、届かない人・複数の人・「全員」・保存し直し、までを確認済み (このリポの `CLAUDE.md` の 2026-12-15 の記録。手元で作った `0.41.0-local.1` の nupkg で) |
| 見ていないもの | Extras のテストの全体・デザイナの編集の画面の実操作・`fda6f26` より後の変更 |

## 1. 届け方の名前の前後の空白が、設計チェックを通って、実行時に送られない (直してほしい)

**起きること**: 届け方の名前に前後の空白が入ったデザイン (例: `"Teams "`) は、設計チェックの指摘が出ません。実行時は、対応表に無い名前として送られず、サーバーのログに 1 行出るだけです。
利用者には「保存はできるのに通知が来ない」としか見えず、デザイナの編集の画面では末尾の空白は目で見えません。

**根拠**:

- 設計チェックは、名前が「空白だけでない」ことだけを見る (`RichTextFieldDesign.cs:225` の `string.IsNullOrWhiteSpace(notifier.Name)`)。使える届け方を選ぶ所も同じ (`RichTextFieldDesign.cs:89` の `ActiveMentionNotifiers`)
- サーバーは、デザインの名前をそのまま対応表に渡す (`MentionApi.cs:352` → `:371` の `_createNotifier(name)`)。対応表が null を返すと `the notifier '…' is not registered in the host. It was skipped.` をログに出して飛ばす (`:372`)
- ホストの対応表は、名前の完全な一致で引くのがふつう (Extras の文書も「大文字・小文字も合わせる」と案内している。`docs/RichTextField.md` の届け方の設定の表)。Connectors.M365 の Example の対応表も `"Teams" => …` の `switch`
- 編集の画面は、入れた文字をそのまま持つ (`MentionNotifiersViewModel.cs` の `Name` の setter。前後の空白を除かない)
- 重複の指摘も完全な一致 (`RichTextFieldDesign.cs:229`)。`"Teams"` と `"Teams "` は別の名前として通る

**提案** (どれか。組み合わせてもよい):

- 設計チェックで、前後に空白のある名前を指摘する (`RichTextFieldDesign:11` に含めるか、文言を分ける)
- 編集の画面で、名前の前後の空白を除いて持つ
- サーバーで、対応表に渡す前に前後の空白を除く (重複の指摘も、除いた名前で比べる)

宛先の値は前後の空白を除いて渡している (`MentionApi.cs:501`) ので、名前も同じ扱いに揃えるのが分かりやすいと考えます。

## 2. 裏の送信に上限が無く、Teams の流量の制限と重なると積み上がる (知らせておくこと)

**起きること**: 裏の送信は、要求ごとに 1 つ走り (`MentionApi.cs:198` の `StartSending`)、届け方ごとにさらに 1 つ走ります (`:220`)。同時に走る数の上限と、サーバーを止めるときの待ちはありません。
これは Extras の文書に書いてあるとおりの動きです (`docs/MentionNotification.md` の「要求が重なれば、要求の数だけ並んで走る」・`docs/RichTextField.md` の「待ち時間の上限と再送はありません」)。

Teams をつないだときの見え方:

- Connectors.M365 の `TeamsNotifier` は、Microsoft Graph が回数の上限 (429) で断ると、待って送り直します (4 回まで。1 回の待ちは 60 秒まで)。1 通に分の単位で掛かることがあります
- Microsoft の目安は、1 つのアプリから利用者 1 人に 1 分あたり 20 通までです (このリポの `Docs/Teams.md`)。「全員」を付けた保存が続くと、要求の数だけ送信が並び、同じ宛先に重なって 429 が増え、待ちがさらに伸びます
- 送り終える前にサーバーが止まれば、残りは送られません (Extras の文書のとおり)

**提案**: 今すぐ直すものではありません。届け方が増えたとき・利用者の多いアプリで使うときに、届け方ごとに 1 列に並べる (同時に走る数を絞る) ことを検討する候補として残してください。

## 3. 書ける人が要求を出し直せば、何度でも送れる (知らせておくこと)

**起きること**: 「新しく増えた人か」はサーバーで確かめられないので、そのフィールドに書ける人が通知の要求を出し直せば、本文にいる人へもう一度送れます (`MentionApi.cs:35` のコメント。Extras の文書では「受け入れる」と決めてある)。
本文に「全員」があれば、宛先 (`AllIds`) は画面が送る値で、実在して有効な人なら候補の一覧の検索条件の外の人も入ります (`:161`〜`:169`。上限は 1 回の要求で 500 人)。

メールと同じ既知の制限ですが、Teams では、同じ宛先への繰り返しが 2 の流量の制限に当たりやすくなります。直す提案はありません。届け方を増やすときの前提として知らせます。

## 4. 編集の画面の取り消し (確かめて、問題なし)

`MentionNotifiersPropertyControl` は、渡された `MentionNotifiers` をその場で書き換えます (行の追加・削除・名前の変更)。取り消しても変更が残るのでは、と疑いましたが、問題ありませんでした。

- 本体のデザイナは、編集の画面に値の複製を渡す (`Codeer.LowCode.Blazor.Designer` の `CustomPropertyItem` が `JsonConverterEx.JsonClone` で作ったものを渡し、OK のときだけ `Value` に入れる)
- 確かめたのは、手元の本体のソースの読みだけです (デザイナの画面で、取り消しの操作はしていません)

## 依頼書の「要ること」との対応

| 依頼書の「要ること」 | 読んだ結果 |
|---|---|
| 1. 届け方のインターフェース | `IPersonalNotifier`・`PersonalNotification`・`PersonalNotifyResult`・`PersonalNotifyStatus` が、提案のままの形と名前空間で入っている |
| 2. デザインの設定 | `RichTextFieldDesign.MentionNotifiers` の `Items` に、名前 (`Name`) と宛先の項目 (`AddressField`)。メンションを使わないフィールドでは何もしない。メールの 2 つのプロパティは変わっていない |
| 3. 画面 | 通知の要求を出す条件が、「通知メールか届け方のどれかの設定がある」(`UsesMentionNotification`) に広がっている。要求の中身は変わっていない |
| 4. サーバー | 対応表は 4 つ目の引数 (2 つ・3 つの引数の呼び出しはそのまま通る)。届け方だけのフィールドも通る (`FindTarget`)。宛先の確かめはメールと共通で、メールアドレスが空の人にも届け方の宛先があれば送る。送るのは応答の後で、1 人の失敗・例外で残りを止めない。対応表が無い・知らない名前・対応表の例外は、ログに出して飛ばす。結果の `Message` はログにだけ出る (応答・監査ログに入らない)。メールの送信履歴には書かない |
| 5. 設計チェック・名前の変更 | `RichTextFieldDesign:11` (名前が空・重複) と `:12` (宛先の項目が空・無い・値を持たない)。フィールドの名前の変更に宛先の項目が追従する。上の 1 の空白だけが漏れる |
| 6. ホストの結線 | 依頼書の形のまま、Connectors.M365 の Example に組み込めた (`MentionNotifierTable`) |

Connectors.M365 の側 (`TeamsMentionNotifier`) は、Extras の約束 (同じ届け方が別々の要求から同時に呼ばれる・`CancellationToken.None` が渡る・例外でなく結果で返す) に合わせて作ってあります。
