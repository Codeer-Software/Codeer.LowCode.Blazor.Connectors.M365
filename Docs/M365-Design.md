# Codeer.LowCode.Blazor.Connectors.M365　機能仕様・実装設計
2026年12月6日 ／ 初版設計案 ／ 対応APIとHTTP例は同梱の M365-API.md

## 1. 初版で利用者ができること

**SharePoint OnlineのリストをCLBのデータソースとして使い、CLBのメンションをTeamsの個人向けアクティビティにも届ける。** 導入は機能ごとに選べる。たとえば設備台帳をSharePoint、点検記録をSQLに置き、点検記録のRichTextで担当者をメンションすると、担当者はTeamsの通知からそのCLBレコードを開ける。通知元データの保管先はSQL・SharePoint・他の対応コネクタのいずれでもよい。

| 利用者 | 初版の操作と結果 |
|---|---|
| アプリ作成者 | Designerで接続済みの通常リストと列を取り込み、一覧・詳細・編集画面を作る。テーブル追加・列名変更による影響をメタ情報更新で確認する。 |
| 業務ユーザー | CLBが許可した行・列を検索、参照、作成、更新する。削除は設計者が明示許可した表で、画面の読込版を渡せる場合に提供する。 |
| メンションする人 | 従来どおりRichTextで候補を選んで保存。アプリ作成者がフィールドごとに設定したメール、Teams、または両方に送る。一般ユーザーが送信先テナントや通知先IDを指定する操作はない。 |
| メンションされた人 | Teamsの「アクティビティ」で自分宛ての通知に気付き、開くとCLBの該当レコードへ進める。公開チャネルへの投稿、チャットDM、Teams内の全員への@mentionは初版の配信方法に含めない。 |
| 運用担当者 | 接続単位で権限、資格情報、宛先対応、配信エラーを確認。Teamsだけの導入時はSharePointサイト設定不要。リストだけの導入時はTeamsアプリ配布不要。 |

対象は組織テナントのSharePoint Online通常リストとTeams。文書ライブラリ、ファイル本体、添付、リストスキーマ変更、双方向同期、Teamsからの返信取り込みは後続候補。Slackは別ライブラリとする。

## 2. CLBの現行実装と変更の位置

調査した公開ソースをコミットで固定した。以下の「現行」は各確認リビジョンの挙動であり、メンションメールはExtrasの機能ブランチで確認した。

| 確認箇所 | 読み取れた実装 | この設計への反映 |
|---|---|---|
| Kintone main、7d77a0d | KintoneConnectorはIDataSourceConnectorを実装し、Select/Aggregateの構造化queryとInsert/Update/Deleteのcommandを受ける。Server例はDbAccessor.Connectorsに登録、DesignerもCreateConnectorsで同じ接続を作る。 | SharePointも同じ口に追加。SQL文字列の生成・再解析や、専用DbAccessorへの入れ替えは不要。[コネクタ](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.Kintone/blob/7d77a0d548737cc7fc99b5d455df5315556b7326/Source/Codeer.LowCode.Blazor.Connectors.Kintone.Server/KintoneConnector.cs)・[Server例](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.Kintone/blob/7d77a0d548737cc7fc99b5d455df5315556b7326/Source/Example/LowCodeApp.Server/Infrastructure/DataService.cs)・[Designer](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.Kintone/blob/7d77a0d548737cc7fc99b5d455df5315556b7326/Source/Codeer.LowCode.Blazor.Connectors.Kintone.Designer/KintoneDesignerInitializer.cs) |
| Extras feature/mention、7c484bd | RichTextFieldが新しく増えたIDを控え、通常保存はInitializeDataAsyncによる再読み込み、自動保存はAcceptChangesで成功後にMention.Notifyを呼ぶ。入口にUsesMentionMailの判定がある。 | この判定を「いずれかの通知先が設定された」へ拡張。外部通知用の新しい保存リクエストを作らない。[RichTextField](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Extras/blob/7c484bd16220d02abdc8d54c9cb28712beba103c/Source/Codeer.LowCode.Blazor.Extras/Fields/RichTextField.cs)・[Design](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Extras/blob/7c484bd16220d02abdc8d54c9cb28712beba103c/Source/Codeer.LowCode.Blazor.Extras/Designs/RichTextFieldDesign.cs) |
| 同ブランチ MentionApi | サーバーでフィールド書込・行の読取・保存済み本文・宛先を検証。FindTargetとBuildMailsAsyncにはメール欄の判定がある。新規受付数を返し、メールはリクエストから独立して送る。メール送信待ちの永続表はない。 | 共通の対象確認・受信者IDの抽出をメールの前に置き、メール固有の判定と送信を残す。メール処理の最後にTeamsを足すだけでは、メール未設定の人が落ちる。[MentionApi](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Extras/blob/7c484bd16220d02abdc8d54c9cb28712beba103c/Source/Codeer.LowCode.Blazor.Extras.Server/Mention/MentionApi.cs)・[通知仕様](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Extras/blob/7c484bd16220d02abdc8d54c9cb28712beba103c/docs/MentionNotification.md) |
| Extras feature/mention2、b467bd9 | 同名のMentionApiはMention.Candidatesを処理する別の開発状態。 | 対象ブランチを合わせる際はCandidatesとNotifyを同じFeatureのアクション分岐に統合する。同名ハンドラーを二重登録しない。[候補API](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Extras/blob/b467bd9bee327f40962c0700c9ee5bfb03df120d/Source/Codeer.LowCode.Blazor.Extras.Server/Mention/MentionApi.cs) |

以前のSharePoint単独案に対する変更は、公開名をM365にすること、既に利用可能な構造化コネクタ契約を採用すること、Teams通知を独立して導入できることの3点。Extrasの通知仕様は、承認フローでも使える共通の配信処理を想定している。初版ではこの共通契約とメンションからの呼出しを実装し、承認からの呼出しは後続とする。

## 3. 名前・依存関係・登録

以下のAPI名・設定名は新設案。初版のリポジトリ／サーバー用NuGet名を **Codeer.LowCode.Blazor.Connectors.M365** とする。名前空間は `.SharePoint`、`.Teams`。WPFの設計時処理は `Codeer.LowCode.Blazor.Connectors.M365.Designer` に置く。Teamsの配布物には、同じリポジトリに組織ごとの値を差し替えて生成できるTeamsアプリmanifest・アイコンのテンプレートと、個人タブを開くホスト側の小さなページを含める。

| 所有者 | 責務 |
|---|---|
| CLB本体・DbAccess | 構造化された問い合わせとデータソースの振り分け。原則既存契約を利用。Deleteの版受け渡しだけは利用バージョンの契約を確認する。 |
| Extras／Extras.Server | RichTextの設計属性、保存後の通知要求、共通の宛先検証、既存メール、任意登録の個人通知インターフェースを所有。M365やSlackを参照しない。 |
| M365（Serverで使用） | Graph資格情報、リストのメタ情報・CRUD、Teams配信、宛先マップ参照、Teamsアプリの設定チェック。Extras.Serverの公開インターフェースを実装。リストだけの導入でもこのパッケージ構成ではExtras.Serverは推移依存になるが、通知ハンドラーの登録やTeams権限は不要。 |
| M365.Designer | リストのメタ情報更新、対応列・未対応条件の表示、配信設定の検査。Teamsの送信やサーバー資格情報をWASMに持ち込まない。 |
| ホスト | 使う機能だけを登録。SharePointは既存のConnectorsと連結して単一のDbAccessorに一度だけ設定。TeamsはMentionApiに送信チャネルを登録。テナント解決、ユーザー対応付け、レコードを開くURLの生成はホストの既存手段を使う。 |

たとえばデータソース名を `AssetsSP`（SharePoint）、`Sales`（NetSuite）、`CRM`（Kintone）、`AppDb`（SQL）とする。それぞれを同一アプリで使え、外部コネクタは自分のDataSourceNameだけを扱う。重複名は起動時エラー。単一クエリでの異種ストア結合、SQLトランザクションをまたぐ一括原子性は提供しない。複数ストアを更新する業務では、ホストが各書込みの結果を個別に確認し、必要に応じて補償処理を行う。

## 4. SharePoint Lists

### 接続とDesignerでの取り込み

1. 接続名・TenantId・ClientId・資格情報の参照・SiteId・対象リストID・各リストの読取／書込／削除許可を登録。資格情報はServerまたは設計端末の資格情報ストアで解決する。Designerにはメタ取得用の読取専用資格情報を別指定できる。
2. サイト権限がある場合はリストを選ぶ。リスト単位付与ならSiteId＋ListIdを直接指定。列定義を読み、対象リスト、列、型、権限、未対応列をプレビューする。書込可否は外部権限とCLB設定の両方を確認する。アプリ専用認証ではGraphが検査するのは連携アプリの権限。CLB利用者本人のSharePointアクセス権・アイテム固有権限は自動適用されない。本人ごとにアクセスを制限する画面はCLB側で行・列権限を定義する。SharePoint側の本人権限をそのまま継承する運用にはユーザー委任認証の別設計が必要。
3. スナップショットは既存例のServerFiles方式で保存。接続名ごとに安定したCLB表名、listId、列ID、内部名、表示名、facet、型制約を保持。資格情報・アクセストークン・実データを含めない。読み込み失敗時は最後の完全な版を保持する。
4. 再取得はIDで照合。表示名変更でモジュール参照を書き換えない。列の削除・同名再作成・互換性のない型変更は要確認にし、影響列への書込みを止める。サーバーは配布済みの版を読み、設定外のリスト・内部列名を受け付けない。

### 型と更新契約

| Graph | CLB表示・書込 |
|---|---|
| listItem.id ／ eTag | 行IDは文字列の単一主キー。eTagは別の読取専用仮想列（例 `__spETag`）に保持し、業務列としてfieldsへ送らない。内部名衝突は取込時に検出する。 |
| text ／ boolean | 単一行・複数行の通常テキストと真偽を往復。HTMLリッチテキストは初版の書込から除く。空文字・明示null・変更なしを区別。 |
| number ／ currency | 数値として送受信。小数精度・範囲は列定義で検査し、桁あふれをエラーにする。通貨の単位変換はしない。 |
| dateTime | 日付のみと日時をfacetから区別し、日付のみは顧客サイトの暦日で扱う。日時はオフセットを解釈して保存・表示。往復試験済みのパターンを公開する。 |
| choice | 単一選択は候補付きフィールド。許容値と自由入力設定を確認。複数選択は配列として読取専用。 |
| lookup ／ personOrGroup | 参照IDと表示値を分けて読取。ユーザー参照のSharePoint LookupIdを通知のEntra Object IDに流用しない。単一・複数とも初版は読取専用。 |
| calculated、システム列、hidden、未知型 | 計算値・readOnlyは参照。hiddenは既定非表示。未知型・ファイル列はDesignerが理由を示し、編集可能な文字列への自動変換をしない。 |

スカラー新規は `ConnectorInsertCommand.Values → {"fields":{…}}`、返却idを `ConnectorInsertResult.KeyValues` へ。既定値を使う列は省略する。更新は編集開始時のETagを `ConnectorUpdateCommand.ExpectedVersion` に結び付け、変更列のみPATCH。認可・論理削除等の付加条件がある場合、キー＋条件を評価し、確認した行が編集時と同じ版である場合のみ条件付き更新する。書込可能モジュールで版が欠けている場合は安全に失敗させる。412はCLBの競合結果に変換し、再読込を案内。更新直前に取得した最新版への置き換えやIf-Matchのワイルドカードは使用しない。

物理削除も編集時の版を必須にする。導入版の `ConnectorDeleteCommand` が画面の版を運べない場合、初版の通常Delete操作を無効と表示する。版の受渡しを追加して受入試験に通れば有効化する。CLBの論理削除列を持つ構成では、条件付きPATCHによる論理削除を選べる。1要求は原則1行。POSTの応答途絶時に再POSTすると二重登録になるため、結果不明を表示し、一意な業務キーが設定されている場合だけ再照会して照合する。

### 検索・ページング・総件数

入力は `ConnectorSelectQuery` と `ConnectorAggregateQuery`。画面の条件・閲覧権限由来の条件・論理削除条件を合わせて扱う。認可条件を評価できない場合は取得結果を返さない。文字列リテラルの単一引用符は二重化し、内部名は取得済みメタ情報からだけ選ぶ。

| 要求 | 初版の動作 |
|---|---|
| 主キー1件 ／ 単一索引列の対応比較 | GET item、またはGraphの型別filter。内部ID・ETagと必要列だけを選択。lookup投影が12列を超える場合は取込／クエリ診断で分割を促す。 |
| CLBの通常一覧・ページ | 返却のnextLinkを追う。一覧のLimit/Offset、OrderBy、IncludeTotalCountを尊重する。Graphが順序を保証しない要求は、絞込後の候補全体をサーバーで上限付きで取得し、並べ替え→安定した主キーのタイブレーク→範囲を切り出す。指定順が無くページを切る場合もキー順を固定する。 |
| 複合条件・総件数 | ANDの一部を索引条件に押し込めるとき、残りは同一意味で評価できる型と演算だけをサーバー上で全候補に適用する。ORの片側だけを押し込まない。件数は条件適用後・ページ分割前の正確な値。最初のGraphページの件数を総数としない。 |
| 上限と機能外 | `MaxScanItems` は接続単位、初期値案5,000件（製品の処理予算）。上限を超えたら結果・総数を破棄し、索引条件の追加を案内。無制限の全件取得は行わない。純粋なCountのみ同じ上限付き処理を許し、GROUP BY、JOIN、未対応型の照合・高度な集計は理由付き非対応。 |
| 一貫性 | ページング中の外部更新をスナップショットとして保証しない。取得・認可・ソートを終えるまでブラウザに候補全件を渡さず、表示用のページだけを返す。401/403/429/タイムアウトを0件に変換しない。 |

## 5. メンション通知の拡張

### 設定と既存デザインの互換性

`RichTextFieldDesign` に任意の `MentionNotificationChannels`（外部チャネル名のリスト）を追加。Designerでは「メール」は既存MailField・宛先欄、「Teams」は個人通知の登録名を選ぶ。新しい設定の既定は空。古いデザインが新しいプロパティを持たなくても読み込める。

| 設定 | 保存後の動作 |
|---|---|
| メール設定なし、外部チャネルなし | 通知要求を出さない。 |
| 既存のMentionMailField＋MentionMailAddressFieldのみ | メールだけ。従来のテンプレート、メール履歴、DebugRedirectAllToを適用。 |
| Teamsのみ | メール欄・メールアドレスの有無にかかわらず、対応済みのEntraユーザーへ個別通知。 |
| メール＋Teams | 受信者ごとに有効な配送先へ各1回。メール未登録はメールのみスキップ。Teams未登録・配信障害でもメールは通常どおり。他方への暗黙の代替送信はしない。 |
| 将来のSlack | 同じ外部チャネル欄に別の送信先を登録。TeamsとSlack双方を指定することも可能。 |

クライアントの `UsesMentionMail` 判定を `UsesMentionMail || HasExternalChannels` に拡張。サーバーのFindTargetも共通のField・ListModule確認とメール固有のMailField確認に分ける。旧ホストのコンストラクターと `ExtrasApiTable` の登録は有効なままとし、追加チャネルを渡せる別オーバーロードを用意する。未知のチャネル名はDesigner・起動時診断で示す。古いクライアントがTeamsのみのフィールドに通知要求を出せないため、Teams有効化の前にクライアントとサーバーを同じ対応版にする。

### 受信者とタイミング

1. RichTextの新規保存ではすべての個別メンション、更新では前回保存との差分だけを対象にする。自動保存はAcceptChanges、通常保存は同じレコードの再読込を確認して既存のMention.Notifyを1回呼ぶ。同一本文の再保存、削除のみ、失敗した保存は対象外。消して保存し後で追加した人には再通知する。
2. 既存要求のModuleName、RecordId、FieldName、Ids、AllIdsを維持。サーバーが呼出者のフィールド書込・行読取、正式なレコードID、DBの現在の本文を確認する。個別IDは本文との積集合。「全員」は本文に全員マーカーが残っている場合だけ、画面の候補IDを既存規則で検証する。テナントやチーム全員への展開は行わない。要求由来の宛先メール・外部ID・URLは受け取らない。
3. 重複と送信者本人を除き、既存の1要求最大500人の制限を共通で適用する。実在・有効なCLBユーザーを抽出し、そこで**メールアドレスに絞り込む前に**外部チャネルへ渡す。外部通知では受信者のレコード／対象フィールド閲覧権限も確認し、確認不能・退職・テナント不一致は送らない。既存の候補一覧の条件だけを受信者認可の根拠にはしない。
4. 旧メールは既存の生成・送信処理を通す。外部通知はサービス側で解決した相手に、汎用の通知文とレコードへの参照を送る。メールのHTML本文・CC・添付はTeamsへコピーしない。個人チャネルの受付と実配信を分け、保存要求や別受信者を待たせない。
5. ジョブ・インポート等、画面のMention.Notifyを経ない更新は初版の対象外。保存後すぐに画面が閉じて通知要求が届かない場合、保存だけが成立する。要求時点ではサーバーは保存前本文を知らない。現方式と同じく厳密な「保存ごとに必ず一度」の保証はしない。

### チャネルの公開契約案

Extras.Serverに、検証済みのCLB利用者1人に対して送る `IPersonalNotificationChannel` を置く。外部サービス固有のIDやペイロードを共通DTOに持ち込まない。承認通知など他の発火元も後から利用できるが、今回変更する発火元はメンションだけとする。

~~~csharp
public interface IPersonalNotificationChannel
{
    string Name { get; }
    Task<DeliveryResult> SendAsync(PersonalNotification notification,
        CancellationToken cancellationToken);
}
~~~

`PersonalNotification` にはホスト側テナント（アプリインスタンス）、発生ID、種別（Mention）、検証済みのCLB送受信者ID、表示用の発信者名、ModuleName・RecordId・FieldNameを保持。DTOは不変で、HttpContext・リクエストのDbAccessor・アクセストークンを含めない。チャネルは設定・ローカルの利用者マップから外部の宛先を引く。記録結果はSent（外部受付）、Skipped（宛先なし等）、Failed（理由付き）、Unknown（外部で受付済みの可能性）を区別する。

旧 `MentionNotifyResponse.AcceptedCount` は引き続き受付済み**メール**件数。Teamsのみなら0で正しい。新規 `AcceptedByChannel` で各チャネルの受付数を返す。通知本文や宛先の一覧は返さない。監査は従来のMentionMailの意味を保ち、外部はチャネルごとの受付・成功・スキップ・失敗・結果不明と相関IDを記録する。メールの履歴にはTeams送信を書き込まない。

### 再試行・重複・障害

- 保存ごとの任意のOperationIdを新クライアントで生成し、同一保存の通知再要求では再利用する。サーバーでテナント・発信者・対象行・フィールドと結び付ける。旧要求では受信時に発生IDを付ける。連打・同一要求内の重複IDを抑止し、異なる保存は区別する。
- 個人通知はプロセス内の有界キュー＋バックグラウンド処理（既存スコープファクトリーに合わせる）。受理時にキューの空きを確保し、満杯なら当該経路の受付失敗を記録する。再試行はその経路・相手だけに限定。429はRetry-Afterを尊重。401は資格情報の再取得を1回、403／構成エラーは管理者対応、404は宛先・インストール・リンク対象の区分を調査する。ログにはGraph request-id・アプリの相関IDを残す。
- Teamsは同じ発生・受信者から安定して生成したInt64のchainIdを使う。Teams受付後の通信断では同一chainIdで限度付き再試行し、不明ならUnknown。同じレコードに対する別のメンションを上書きしない。旧メールは既存の再送規則を保つ。TTL付きインメモリ重複抑止の効力は単一プロセス内。再起動・多重ホストをまたぐ厳密な重複排除や永続再送は初版の保証外。送信保証が要件になれば保存イベントの永続化を別途設計する。
- 送信のデバッグ設定はチャネル単位に設ける。初版はTestRecipientへの固定転送または送信抑止を選択可。既存のメール用DebugRedirectAllToはTeamsに効かないため、検証環境はTeams側でも宛先を指定する。テスト転送先には元レコードの参照権を付与しない。

## 6. Teamsの導入とレコードへの導線

| 段階 | 管理者または実装者の作業 |
|---|---|
| 1. アプリ登録 | 顧客テナントに送信用Entraアプリを登録し、証明書等でCLB ServerからGraphへ認証。個人通知用TeamsアプリとEntra clientIdを対応付ける。SharePoint用と別の資格情報を指定できる。 |
| 2. 配布 | manifestに個人用静的タブ `mention`、`activities.activityTypes.clbMention` 相当の種別定義、webApplicationInfo、組織の許可ドメイン、RSCのTeamsActivity.Send.Userを設定。組織内アプリとして配布し、対象者に個人インストール・必要な同意を実施。テナントポリシーでブロックされていれば管理者診断に出す。 |
| 3. 対応付け | CLBテナント＋CLBユーザーIDを、Entra tenantId＋objectIdに対応付ける。既存の信頼できるtid/oidの組または管理者が確認したユーザーマスタの項目を使う。未登録・別テナント・複数一致はスキップし理由を残す。メールの文字列やExternalLoginNameを無条件で転用しない。ゲストはリソーステナント側ID・権限・アプリ導入を満たしたもののみ実機確認後に対象とする。 |
| 4. 表示 | Graphに個人宛てで送る。通知文の例は「山田 さんがあなたをメンションしました」、プレビューは「CLBで対象レコードを確認できます。」。既定ではレコードの件名・本文や機密な業務データを端末通知に載せない。 |
| 5. クリック | Teamsドメインのdeep linkをpersonal tabに向ける。TeamsJSの初期化後にpage.subPageIdを受け、CLBを開く。タブは薄い案内ページでよく、既存CLB画面はブラウザで開いて通常のログインに戻せる。業務アプリ全体のiframe対応を導入条件にしない。 |
| 6. 認可 | 参照値は、たとえば共有鍵リングを使うASP.NET Core Data Protectionでテナント・宛先・行・フィールド・有効期限を保護。ホストは認証済みのCLB利用者と照合し、通常の行・フィールド権限と論理削除を再検査する。別人への転送、権限剥奪、削除済み、期限切れでは本文を開かない。Teamsから渡されたコンテキスト自体をログイン証明にしない。 |

構成例（設定名は提案）。以下は秘密を含まない。GraphのURLや通知先をクライアントが上書きできないようにする。Teams用とSharePoint用のCredentialRefは、ホストの構成／シークレット管理で解決する。

~~~json
{
  "M365": {
    "SharePoint": {
      "AssetsSP": {
        "TenantId": "<tenant-guid>", "ClientId": "<lists-app-guid>",
        "CredentialRef": "ListsCert", "SiteId": "<graph-site-id>",
        "Lists": [{"Name":"Asset","ListId":"<list-guid>","Mode":"ReadWrite","AllowDelete":false}],
        "MaxScanItems": 5000
      }
    },
    "Teams": {
      "CompanyTeams": {
        "TenantId": "<tenant-guid>", "ClientId": "<notification-app-guid>",
        "CredentialRef": "TeamsCert", "TeamsAppId": "<manifest-guid>",
        "TabEntityId": "mention", "RecipientObjectIdField": "EntraObjectId"
      }
    }
  }
}
~~~

## 7. 次期Slackとの分担

`Codeer.LowCode.Blazor.Connectors.Slack` は同じ個人通知契約を実装し、Extras.Serverへ登録する。依存関係は「M365 → Extras.Server ← Slack」。両コネクタは互いを参照しない。保存成功の検出・メンション抽出・全員の候補・本人除外をSlack側で作り直す必要はない。

| 共通にする | 各コネクタに置く |
|---|---|
| 発生ID、宛先CLBユーザー、行とフィールド、発信者、チャネル選択、受付数・配信結果、閲覧権限チェック | Teamsのtid/oid・RSC・フィード・deep link・chainId、Slackのworkspace/user ID・Bot token・DM・メッセージID・重複／再試行ルール |
| 1人に複数経路がある時の独立送信、未登録スキップ、環境別テスト宛先 | Slackの宛先解決と文面エスケープ、Microsoft Graphの認証・レート制限、各アプリの配布 |

## 8. 実装順と受入試験

最初に開発テナントで、個人インストール済みユーザーへのGraph通知→Teams上の表示→CLBレコードへの遷移と、Selected権限のみでの1リストの列取得・条件付き更新を縦に通す。その後、モックで既存契約・異常系を固め、Designerと通常のCLB画面で確認する。

| ケース | 合格条件 |
|---|---|
| SP-01 スコープ | read付与で列・一覧・詳細が読める。更新は拒否。write付与で編集可。Sites.Selectedでは未付与サイトが拒否される。リスト単位付与だけの資格情報では、同じサイト内の未付与リストも拒否される。リスト直接指定が機能する。 |
| SP-02 実画面のCRUD | Designer取込→CLB登録→SharePoint UIで確認→SharePoint側で編集→CLBで再読込。変更列以外の値、空・null、日付、真偽、通貨、日本語表示名と内部名の違いを確認。 |
| SP-03 同時編集・削除 | 2人が同じ行を開き、先の変更を後のPATCH/DELETEが412で保護。旧版の無い破壊的操作を止める。論理削除後の行を編集できない。 |
| SP-04 検索 | Graphの先頭ページにない対象も検索できる。offset、同値ソート、総件数が期待値と一致。上限超過・未対応JOIN・集計で欠けた結果を正常返却しない。 |
| SP-05 共存・障害 | SQL/Kintone/NetSuiteとSharePointを同じDbAccessorに登録し、正しい接続だけが呼ばれる。429後に復帰、権限失効は明示エラー。POST応答喪失で二重作成しない。 |
| NT-01 メール互換 | 古い設計＋旧コンストラクターで通知なし／メールのみが従来どおり。メール履歴・送信先変更・AcceptedCountの意味が一致。 |
| NT-02 新規・編集・自動保存 | 個人をメンション→1件。二重記載・同じ本文の再保存は追加0。削除後の再追加は新規1。保存失敗・権限のない呼出者・偽の個別IDは0。「全員」は実在・有効な候補だけ、本人除外、上限500人。 |
| NT-03 Teams単独／併用 | メール欄が空でもTeamsのみなら1件。両方でメール1件・Teams1件。Teams未登録／403でもメールは届き、メール送信インフラ停止中もTeamsは届く。元データがSQLでも成立する。 |
| NT-04 配布・本文・リンク | 個人インストール前後、別テナント、権限取消、ロック画面を確認。Teams Web・デスクトップ・モバイルで本人がCLBの同一レコードへ遷移。リンク転送・行削除・閲覧権限剥奪後は開けない。 |
| NT-05 多重／負荷 | 同一受付の再試行ではchainIdを維持。500人の一部が429、タイムアウト、未インストールでも他の受信者／経路を巻き添えにしない。キュー満杯・再起動の場合に保証外の通知を成功表示しない。 |
| EX-01 Slack拡張点 | テスト用の第2チャネルを登録するだけで同一人物へ併送。M365を登録しない構成でも共通の通知APIとメールが動く。 |

**実装前にテナントで確定する点**は、(1) 顧客ポリシー下での個人アプリ配布・RSC、(2) CLBホストから対象レコードを開く経路と権限確認、(3) 型・索引・日本語を含むリストの条件評価、(4) 利用するCLBバージョンの更新／削除の版受け渡し。未検証の組み合わせを対応済みとは表示しない。
