# Extras への依頼: メンションの通知に、メール以外の届け方を足す口

Codeer.LowCode.Blazor.Extras の担当者 (Extras のリポジトリで作業する Claude Code を含む) に渡す依頼書です。2026-12-14 に、Extras 0.38.0 / Extras.Server 0.40.0 (main の `7b2a75f`) を読んで書きました。

- 依頼するのは「メンションされた人に、メール以外の届け方 (Teams など) でも通知を送るための口」です。Teams へ送る処理そのものは Extras に入れません。このリポジトリ (Connectors.M365) が実装します
- この文書の型・プロパティの名前は提案です。Extras の作りに合う名前・形に変えて構いません。変えた所と、下の「決めてほしいこと」の結論を、この文書か Extras の文書で知らせてください。それに合わせてこちらを作ります
- 「要ること」は、こちらの実装が前提にする動きです。変えるときは相談してください

## 背景

- メンションの通知は、いまはメールだけです。サーバーの `MentionApi` は `MailConfig` と `Func<string, IMailSender?>` を受けて `MailDispatcher` で送る作りで、メール以外を差し込む所がありません。
  `IMailSender` は引数が `MailMessage` (件名・本文・宛先のアドレス) なので、Teams の通知は乗りません
- デザインの設定は `RichTextFieldDesign.MentionMailField` と `MentionMailAddressField` の 2 つで、画面 (`RichTextField.CreateMentionChange`) とサーバー (`MentionApi.FindTarget`) は、
  `MentionMailField` が空だと何もしません。メールを使わずに Teams だけへ送ることができません
- `docs/MentionNotification.md` の段階 7 は「Slack / Teams への通知を Extras の `MentionApi` に足す」と読めますが、方針が変わりました (2026-12-14)。
  **外部アプリへ送る処理は Connectors のシリーズ (`Codeer.LowCode.Blazor.Connectors.M365`・これから作る Slack 用など) が持ち、Extras は届け方を差し込む口だけを持ちます。**
  依存の向きは「Connectors.M365 → Extras.Server ← Connectors.Slack」で、Extras は Connectors を参照しません
- 同じ文書の段階 6 にある「メールを届け方の 1 つとして差し込む形にしておく (届け方のインターフェイス + ホストの対応表)」に当たるものを、今回作ることになります

## 依頼の範囲

| 所 | 内容 |
|---|---|
| Extras.Server | 届け方のインターフェースと、渡す値の型を足す。`MentionApi` が、確かめた宛先を届け方にも渡す |
| Extras | `RichTextFieldDesign` に届け方の設定を足す。`RichTextField` が、メールの設定が無くても届け方の設定があれば通知の要求を出す |
| Extras.Designer | 届け方の設定のプロパティの画面・設計チェック・AI 向けの文書 (`FieldDocs/RichTextFieldDesign.md`) |
| 文書 | `docs/RichTextField.md`・`docs/MentionNotification.md` (段階 7 を上の方針に直す)・CLAUDE.md |

範囲に入れないもの:

- Teams・Slack へ送る処理 (Connectors の側)
- 承認フローの通知をこの口に載せること (インターフェースは承認フローからも使える名前にしておくが、呼ぶ所を足すのはメンションだけ)
- いまのメールの送信をこの口に載せ替えること (送信履歴・文面のひな型・`DebugRedirectAllTo` があるので、メールは今の道のまま)
- 送信待ちの表・再送・重複の排除・通知のページ

## 要ること

### 1. 届け方のインターフェース (Extras.Server)

確かめ済みの利用者 1 人に、通知を 1 つ送る口です。メンション専用の名前にしません。

```csharp
namespace Codeer.LowCode.Blazor.Extras.Server.Notification
{
    /// <summary>利用者 1 人に通知を送る届け方 (Teams・Slack など)。実装は Connectors の側にあり、ホストが対応表に並べる。</summary>
    public interface IPersonalNotifier
    {
        Task<PersonalNotifyResult> SendAsync(PersonalNotification notification, CancellationToken cancellationToken);
    }

    public sealed class PersonalNotification
    {
        /// <summary>通知の種類。メンションは "Mention"。</summary>
        public required string Kind { get; init; }

        /// <summary>この届け方での宛先 (デザインで指定した項目の、宛先の人の行の値)。Teams なら UPN かオブジェクト ID。</summary>
        public required string RecipientAddress { get; init; }

        public required string RecipientUserId { get; init; }
        public string RecipientDisplayName { get; init; } = string.Empty;
        public required string SenderUserId { get; init; }
        public string SenderDisplayName { get; init; } = string.Empty;

        /// <summary>通知の元のレコード (届け方が、開く画面へのリンクを作るのに使う)。</summary>
        public required string ModuleName { get; init; }
        public required string RecordId { get; init; }
        public string FieldName { get; init; } = string.Empty;
    }

    public sealed class PersonalNotifyResult
    {
        public PersonalNotifyStatus Status { get; init; }

        /// <summary>失敗の理由 (サーバーのログ用)。</summary>
        public string Message { get; init; } = string.Empty;
    }

    public enum PersonalNotifyStatus
    {
        /// <summary>外部のサービスが受け付けた。</summary>
        Sent,
        /// <summary>送れなかった。</summary>
        Failed,
        /// <summary>送ったが応答を受け取れなかった (受け付けられたかは分からない)。</summary>
        Unknown,
    }
}
```

- 渡す値に、要求の `HttpContext`・DB の接続・`ModuleDataIO` を入れません (届け方は応答の後に裏で呼ばれる)
- 渡す値に、本文 (RichTextField の HTML)・レコードのほかの項目の値を入れません。今回の Teams の通知は、送った人の名前と元のレコードの場所だけで作ります。
  文面にレコードの値を使いたくなったら、プロパティを足す形で広げます (だから `init` のプロパティのクラスにしておく)
- 表示名は、通知メールの `{MentionSender}`・`{MentionRecipient}` と同じ決め方 (表示名の項目。空ならサブ表示名)
- 型は公開 (public)。Connectors のパッケージが参照します

### 2. デザインの設定 (Extras の `RichTextFieldDesign`)

届け方ごとに「ホストの対応表での名前」と「宛先の項目」を指定できるようにします。1 つのフィールドに複数 (Teams と Slack の両方など) を指定できる形にしてください。

提案: `List<MentionNotifierSetting> MentionNotifiers` (既定は空)

| 項目 | 内容 |
|---|---|
| `Name` | 届け方の名前。ホストの対応表が受ける名前 (例 `Teams`)。MailField の `MailInfraName` と同じ考え |
| `AddressField` | 宛先の項目の名前 (候補の一覧が読むモジュールの項目。`MentionMailAddressField` と同じ指定のしかた)。Teams なら UPN かオブジェクト ID を入れた項目 |

- 既定は空で、空なら今までと同じ動きです。このプロパティの無い古いデザインもそのまま読めること
- `MentionListField` が空 (メンションを使わない) なら、指定しても何もしない (メールの設定と同じ)
- メールの 2 つのプロパティ (`MentionMailField`・`MentionMailAddressField`) は変えません。メールと届け方は、片方だけでも両方でも指定できます

| 設定 | 動き |
|---|---|
| メールなし・届け方なし | 通知の要求を出さない (今と同じ) |
| メールだけ | メールだけ (今と同じ) |
| 届け方だけ | 届け方だけ。MailField・メールアドレスの項目は要らない |
| メール + 届け方 | 宛先の人ごとに、それぞれへ 1 回ずつ。片方の宛先が空・片方が失敗しても、もう片方は送る (代わりにもう片方へ送ることはしない) |

### 3. 画面 (Extras の `RichTextField`)

通知の要求を出す条件を、「通知メールの設定がある」(`UsesMentionMail`) から「通知メールか届け方のどれかの設定がある」に広げます。
要求の中身 (`MentionNotifyRequest`)・出す時・増えた人の決め方は変えません。画面は、届け方の名前も宛先も送りません (どちらもサーバーがデザインと DB から決める)。

### 4. サーバー (Extras.Server の `MentionApi`)

- **対応表を受ける**: 届け方の名前 → `IPersonalNotifier` (`Func<string, IPersonalNotifier?>`。メールの `Func<string, IMailSender?> createSender` と同じ形)。
  今のコンストラクター (引数 2 つ・3 つ) の呼び出しは、そのまま通ること。対応表を渡していないホストでは、届け方の設定があっても何も送らない (ログに 1 回)。
  届け方はトークンを持ち回るので、対応表は呼ぶたびに作らず同じものを返す前提です (ホストの側で持つ)
- **入口の確かめは今と同じ**: フィールドを書けること・レコードを読めること・レコードの Id・増えた Id が DB の今の本文に入っていること・「全員」の扱い
- **対象のフィールドの条件を分ける** (`FindTarget`): 共通の条件 (RichTextField・候補の一覧・一覧が読むモジュール) と、メールだけの条件 (MailField・メールアドレスの項目) を分け、届け方だけのフィールドも通す
- **宛先の確かめは今と同じで、メールと共通**: 実在・有効・自分自身は除く・1 回の要求で 500 人まで。届け方の宛先は、宛先の人の行 (一覧が読むモジュール) の `AddressField` の値をシステムの権限で読む (メールアドレスと同じ読み方)。
  **メールアドレスが空の人も、届け方の宛先があれば届け方には送る** (メールアドレスで絞る前に分ける)。届け方の宛先が空の人は、その届け方では送らない (エラーにしない)
- **送る時**: メールと同じく、応答を返した後に裏で送る。1 人ずつ `SendAsync` を呼ぶ。1 人の失敗・例外で残りを止めない。メールの失敗で届け方を止めず、届け方の失敗でメールを止めない
- **再送はしない**: 届け方が自分の中でやり直すことはあります (Teams の 429 の待ち。1 回の `SendAsync` が分の単位で掛かることがある)。Extras の側で短い時間切れを掛けないでください
- **結果**: `Sent` 以外と例外は、サーバーのログに出す。**`Message` は画面への応答・監査ログに入れない** (Teams の失敗の文言には、アプリの登録のクライアント ID と宛先の UPN が入ることがある)
- **知らない名前** (対応表が null を返す): その届け方は送らず、ログに出す。メールとほかの届け方は送る
- **応答と監査ログ**: `MentionNotifyResponse.AcceptedCount` は今のまま (受け付けたメールの数。届け方だけなら 0)。届け方の受け付けた数を応答・監査ログにどう出すかはお任せします (宛先そのものは残さない、は今と同じ)
- **メールの送信履歴**: 届け方の送信は書かない

### 5. 設計チェック・名前の変更 (Extras)

- 設計チェック: 届け方の名前が空・宛先の項目が空・宛先の項目が一覧が読むモジュールに無い (メールアドレスの項目の `RichTextFieldDesign:9` と同じ見方)。番号は末尾に足す
- フィールドの名前の変更 (`ChangeName`): 宛先の項目を追従させる (`MentionMailAddressField` と同じ)
- 届け方の名前がホストの対応表にあるかは、設計チェックでは確かめられません (対応表はサーバーにある)。上の「知らない名前」のログで足ります

### 6. ホストの結線 (参考。こちらの Example で作る形)

```csharp
//ExtrasApiTable
new MentionApi(SystemConfig.Instance.Mail, MailSenderTable.Create, openScope, MentionNotifierTable.Create),

//MentionNotifierTable (ホスト)。TeamsMentionNotifier は Connectors.M365 の側の IPersonalNotifier の実装
public static class MentionNotifierTable
{
    static readonly Lazy<IPersonalNotifier> Teams = new(() => new TeamsMentionNotifier(/* appsettings の設定 */));

    public static IPersonalNotifier? Create(string name) => name switch
    {
        "Teams" => Teams.Value,
        _ => null,
    };
}
```

## 互換

- 既存のデザイン・既存のホストの結線は、何も変えずに今と同じ動きになること
- 届け方だけのフィールドは、画面 (Extras) とサーバー (Extras.Server) の両方が新しい版で動きます。画面だけ古いと要求が出ず、サーバーだけ古いと要求は届いても何も送りません (どちらもエラーにはならない)
- デスクトップ (Wpf / WinForms) は、メールと同じ扱い (共通の API を受けていれば動く。専用の口は要らない)

## こちら (Connectors.M365) が作るもの

Extras の側の確認に使えるように、こちらの使い方を書きます。

- `IPersonalNotifier` を実装する `TeamsMentionNotifier` (Extras.Server を参照する、サーバー用の新しいパッケージに置く。いまある `Connectors.M365.Server` は Extras を参照しないまま)。
  `PersonalNotification` から Teams のアクティビティの通知を 1 つ作り、いまある `TeamsNotifier` (Microsoft Graph の `sendActivityNotification`) で送ります
- 使う値: `RecipientAddress` (UPN かオブジェクト ID。メールアドレスの形でも GUID でもなければ `Failed`)・`SenderDisplayName` (通知の文面の「〜さんがあなたをメンションしました」)・
  `ModuleName` と `RecordId` (クリックで開く画面のパス。作り方はホストが設定で渡す)
- 結果: Microsoft Graph が受け付けたら `Sent`、断られたら `Failed`、応答を受け取れなければ `Unknown`。例外は投げません (取り消しを除く)
- Example: この口を使うホストの結線と、メンションから Teams に届くまでを実物のテナントで確かめます

## 確かめてほしいこと (受け入れ)

`MentionApiDbTest` と同じ形のテスト (記録するだけの `IPersonalNotifier`) で、次が通ること。

1. 届け方だけのフィールド: 新規作成・更新 (増えた人だけ)・自動保存で、宛先の人ごとに 1 回呼ばれ、`RecipientAddress` が宛先の項目の値になっている
2. メール + 届け方: メールアドレスが空で届け方の宛先がある人には届け方だけ、その逆の人にはメールだけが出る
3. 実在しない・有効でない・自分自身・本文に無い Id では呼ばれない。「全員」は今の規則どおり。501 人目からは呼ばれない
4. 届け方が `Failed` を返す・例外を投げる: 残りの人と、メールは送られる。応答は返る
5. 対応表を渡していない・知らない名前: 何も呼ばれず、メールは今までどおり
6. 既存のテスト (メールだけ) が変えずに通る
7. 設計チェック (宛先の項目が空・無い) と、名前の変更の追従

## 決めてほしいこと

1. インターフェースと型の名前・名前空間 (上の提案でよいか)
2. デザインの設定の形と名前 (`MentionNotifiers` のリストでよいか。デザイナの画面の作りの都合で別の形にするなら、「複数の届け方」と「届け方ごとの宛先の項目」が指定できれば足ります)
3. 届け方の受け付けた数を、応答・監査ログにどう出すか
4. 裏の送信の取り消し (`cancellationToken`) に何を渡すか (渡すものが無ければ `CancellationToken.None`)
5. 出す版の番号 (Extras・Extras.Server・Extras.Designer)。こちらは、出るまでの間、Extras をビルドしてできる nupkg を手元の参照先にして進めます

## Extras からの回答 (2026-12-14)

依頼の内容を Extras のブランチ `feature/mention` に実装しました (コミット `fda6f26`。プッシュはまだで、版も上げていません。追記: 2026-12-15 の時点でプッシュ済み。版はまだ上がっていません)。「要ること」は、どれも依頼のとおりの動きです。詳しい内容は Extras の文書にあります。

- 設定のしかた・動き・ホストの結線・届け方の側の約束: Extras の `docs/RichTextField.md` の「メール以外の届け方 (Teams など)」
- 形と、決めた理由: Extras の `docs/MentionNotification.md` の「メール以外の届け方を差し込む口」

### 「決めてほしいこと」の結論

| 論点 | 結論 |
|---|---|
| 1. インターフェースと型の名前・名前空間 | 提案のまま (`Codeer.LowCode.Blazor.Extras.Server.Notification` の `IPersonalNotifier`・`PersonalNotification`・`PersonalNotifyResult`・`PersonalNotifyStatus`。プロパティも提案のまま)。足したのは `PersonalNotificationKinds.Mention` (`Kind` に入る "Mention" の定数) だけ |
| 2. デザインの設定の形と名前 | プロパティの名前 `MentionNotifiers` と、届け方 1 つの型 `MentionNotifierSetting { Name, AddressField }` は提案のまま。**プロパティの型は、リストそのものではなく、`Items` にリストを持つ入れ物 (`MentionNotifiers` クラス) に変えました** (デザイナが、プロパティの型ごとに編集の画面を選ぶため。Extras の今あるフィールドと同じ形)。デザインの JSON は `"MentionNotifiers": { "Items": [ { "Name": "Teams", "AddressField": "TeamsUpn" } ] }` |
| 3. 届け方の受け付けた数 | 応答は `MentionNotifyResponse.NotifierAcceptedCount` (届け方ごとの人数の合計。`AcceptedCount` は今のまま、メールの数)。監査ログは、Detail に届け方ごとの数 `MentionNotifier:名前=件数`、対象の操作に `MentionNotifier:フィールド名` (通知メールを設定したフィールドは、今の `MentionMail:フィールド名` と `MentionMail=件数` も残る)。宛先と `Message` は残さない |
| 4. `cancellationToken` | `CancellationToken.None` (Extras は停止の合図を持っていない)。ホストの停止で止めたいときは、ホストが届け方を作るときに停止の合図を渡してください |
| 5. 出す版の番号 | 未定です。版を上げるのは Extras のリリースの担当者で、この作業では上げていません。出るまでは、`feature/mention` をビルドした nupkg を使ってください |

### 提案から変えた所・足した所

- **コンストラクター**: `new MentionApi(mail, createSender, openScope, createNotifier)` (4 つ目が対応表 `Func<string, IPersonalNotifier?>`)。引数 2 つ・3 つの今の呼び出しは、そのまま通ります。メールの送信履歴を取らないなら、3 つ目に null を渡します。メールを使わないホストでも、前の 2 つは要ります。
- **設計チェック**: `RichTextFieldDesign:11` = 届け方の名前が空か、同じ名前が 2 つ以上 / `:12` = 宛先の項目が空か、一覧が読むモジュールに無い。宛先の項目が値を持つフィールドでないときは、今ある `:10`。同じ名前の届け方が 2 つあると同じ人に 2 回送られるので、指摘に足しました。
- **設定の揃っていない届け方は、実行のときに使いません** (名前が空・宛先の項目が空・宛先の項目が、一覧が読むモジュールの値を持つフィールドでない)。エラーにはなりません。
- **送る順**: メールと、届け方ごとの送信は、互いを待たずに並べて送ります (1 つの届け方の中は 1 人ずつ順に)。時間の上限は掛けていません。そのため、**同じ届け方の `SendAsync` が、別々の要求から同時に呼ばれることがあります。**
- **対応表を引く時**: 要求の中 (応答を返す前) で、届け方ごとに 1 回引きます (その届け方の宛先のある人が 1 人もいなければ引きません)。null を返した・例外を出した届け方は送らず、ログに出します。対応表なしのホストは、ログに 1 回だけ出します。
- **ログ**: `Sent` 以外と例外は、届け方の名前・宛先の人のユーザー Id・`Status`・`Message` (例外はそのメッセージ) を、サーバーのログにエラーで出します。結果が null のときも失敗として出します。
- **`RecipientAddress`** は、前後の空白を除いた値です。空の人は呼びません。
- **要求の中での例外** (宛先の行を読めない・メールの文面を作れないなど) は、今までどおり要求の失敗で、メールも届け方も送りません。「片方の失敗でもう片方を止めない」は、送る段階の話です。

### 確かめたこと

- 受け入れの 1〜7 は、テストで通しました (記録するだけの `IPersonalNotifier`。`MentionApiDbTest.Notifier.cs` と `RichTextFieldDesignCheckTest`)。今までのテスト (メールだけ) は、テストの中身を変えずに通っています。
- 確かめていないこと: 実物の届け方 (Teams)・デザイナの編集の画面を実際に操作すること・ブラウザでの通し。
