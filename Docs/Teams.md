# Teams の通知

アプリのサーバーから、Microsoft Teams の利用者 1 人の「アクティビティ」に通知を送ります (`TeamsNotifier`)。
利用者は Teams の通知をクリックして、アプリの該当の画面へ進めます。

- チャット・チャネルへの投稿ではありません (宛先の本人だけに見える通知です)
- Microsoft Graph (v1.0) の `sendActivityNotification` を、Microsoft Entra ID のアプリの登録で呼びます
- SharePoint のコネクターとは別に使えます (SharePoint の設定は要りません)

> 0.1.0 は、実物の Microsoft 365 のテナントでの確認がまだ済んでいません。この文書は実装の動きと Microsoft の公開資料の内容を書いたもので、実物で確かめた結果ではありません ([TODO.md](TODO.md))。
> `TeamsNotifier` は通知を 1 つ送る部品です。メンションなどアプリの出来事から自動で送る結線は、まだありません (ホストのコードから呼びます)。

## 使い方の流れ

1. アプリの登録を作る
2. 通知を受け取るための Teams アプリを作って、利用者に配る
3. アプリのサーバーから `TeamsNotifier` で送る
4. 通知から開くページを用意する

## 1. アプリの登録

Microsoft Entra ID にアプリを登録し、クライアント シークレットか証明書を作ります (SharePoint のコネクターと同じ登録でも、別の登録でも構いません)。

通知を送る許可は、次のどちらかです。

| 許可 | 付け方 | 範囲 |
|---|---|---|
| `TeamsActivity.Send.User` (リソース固有の同意) | Teams アプリのマニフェストに書く (下)。利用者がその Teams アプリを入れると付きます | その Teams アプリを入れた利用者だけ |
| `TeamsActivity.Send` (アプリケーションの許可) | アプリの登録の API のアクセス許可に足して、管理者の同意をする | テナントの利用者 |

どちらでも、宛先の利用者が Teams アプリを入れていることが要ります。

## 2. Teams アプリ

通知は「Teams アプリからの通知」として届くので、通知の種類と、クリックで開く個人用のタブを持つ Teams アプリが要ります。

マニフェストのひな型が [TeamsApp/manifest.template.json](TeamsApp/manifest.template.json) にあります。`<...>` を書き換え、アイコン 2 つ (`color.png` 192×192・`outline.png` 32×32) と一緒に zip にして (3 つとも zip の直下)、Teams 管理センターから組織のアプリとして上げます。

| マニフェストの項目 | 書く値 |
|---|---|
| `id` | この Teams アプリのマニフェストの ID (新しく作った GUID)。アプリの登録のクライアント ID とは別の値にします |
| `webApplicationInfo.id` | アプリの登録のアプリケーション (クライアント) ID。`TeamsNotificationSettings.ClientId` と同じ値 |
| `staticTabs[].entityId` | 個人用のタブの ID。通知の `TabEntityId` に同じ値を書きます |
| `staticTabs[].contentUrl` | 通知から開くページの URL (下の 4) |
| `validDomains` | そのページのホスト名 |
| `activities.activityTypes[].type` | 通知の種類。通知の `ActivityType` に同じ値を書きます |
| `activities.activityTypes[].templateText` | 通知の文面。`{名前}` の所に、通知の `TemplateParameters` の値が入ります。`{actor}` は Teams が決める名前で、この送り方では Teams アプリの名前が入ります (送った人の名前を出すには `{senderName}` のような別の名前を使います) |
| `authorization.permissions.resourceSpecific` | `TeamsActivity.Send.User` (リソース固有の同意で送るとき) |

上げた Teams アプリを、通知を受け取る利用者に入れてもらいます。
リソース固有の同意 (`TeamsActivity.Send.User`) は、利用者がアプリを入れるときに付きます。Teams 管理センターのセットアップ ポリシーに載せた・ピン留めしただけでは、利用者ごとに入ったこと・同意が付いたことにはなりません (配った後に、実際に通知が届くかを確かめてください)。

### 通知のリンクに書くアプリの ID (`TeamsAppId`)

通知をクリックして開くリンクには Teams アプリの ID を書きます。この ID は配り方で違います。

| 配り方 | `TeamsAppId` に書く値 |
|---|---|
| 組織のアプリとして上げた | Teams 管理センターのアプリの管理で、そのアプリを開くと出る「アプリ ID」 (組織のカタログの ID)。**マニフェストの `id` とは別の値です** |
| 自分の Teams に直接上げた (カスタム アップロード。開発のとき) | マニフェストの `id` |

組織のカタログの ID は、Microsoft Graph の `GET https://graph.microsoft.com/v1.0/appCatalogs/teamsApps?$filter=externalId eq '<マニフェストの id>'` の `id` でも分かります (管理者が Graph エクスプローラーで 1 度だけ調べて、設定に書きます)。

## 3. 送る

`TeamsNotifier` はトークンを持つので、アプリの中で 1 つを作って使い回します (シングルトン)。

```csharp
using Codeer.LowCode.Blazor.Connectors.M365.Server;

var notifier = new TeamsNotifier(new TeamsNotificationSettings
{
    TenantId = "contoso.onmicrosoft.com",
    ClientId = "<アプリの登録のクライアント ID>",
    ClientSecret = "<シークレット>",          //または ClientCertificateThumbprint
    TeamsAppId = "<Teams アプリの ID>",
});

var result = await notifier.SendAsync(new TeamsActivityNotification
{
    RecipientUserId = "<宛先の利用者の Microsoft Entra ID のオブジェクト ID か UPN>",
    ActivityType = "mentioned",
    TopicText = "点検記録 #12",
    PreviewText = "確認をお願いします",
    TemplateParameters = { ["senderName"] = "山田" },
    TabEntityId = "app",
    SubEntityId = "/Inspection/12",
});
if (result.Status != TeamsNotificationStatus.Sent) logger.LogWarning("{Message}", result.Message);
```

### 設定 (`TeamsNotificationSettings`)

| 項目 | 必須 | 内容 |
|---|---|---|
| `TenantId` | ○ | テナントの ID (GUID) かテナントのドメイン名 |
| `ClientId` | ○ | アプリの登録のアプリケーション (クライアント) ID |
| `ClientSecret` | どちらか | クライアント シークレット |
| `ClientCertificateThumbprint` | どちらか | アプリの登録に入れた証明書の拇印。証明書 (秘密鍵つき) はアプリを動かすマシンの証明書ストア (`CurrentUser\My` か `LocalMachine\My`) |
| `TeamsAppId` | ○ | 通知のリンクに書く Teams アプリの ID (上の「通知のリンクに書くアプリの ID」) |
| `TimeoutSeconds` | | 1 回の要求のタイムアウト (秒)。既定 100 |

設定の値はホストが自分の設定 (appsettings・環境変数・シークレット ストア) から読んで渡します。シークレットをデザインのファイルやリポジトリに入れないでください。

### 通知 (`TeamsActivityNotification`)

| 項目 | 必須 | 内容 |
|---|---|---|
| `RecipientUserId` | ○ | 宛先の利用者の Microsoft Entra ID のオブジェクト ID (GUID) か UPN (ユーザー プリンシパル名)。メールアドレスは UPN と違うことがあります |
| `ActivityType` | ○ | 通知の種類 (マニフェストの `activityTypes` の `type`) |
| `TopicText` | ○ | 通知の題 (何についての通知か) |
| `PreviewText` | | 通知の 2 行目に出る短い文 (表示されるのは先頭の 150 文字まで) |
| `TemplateParameters` | | マニフェストの `templateText` の `{名前}` に入れる値 (`actor` は使えません) |
| `TabEntityId` | ○ | クリックで開くタブ (マニフェストの `staticTabs` の `entityId`) |
| `SubEntityId` | | タブのページに渡す値 (開く画面を表す値)。無ければ渡しません。リンクの全体が 2,048 文字 (URL エンコードの後) を超えると送らずに失敗になるので、短い値 (レコードのキーなど) にします |
| `ChainId` | | 同じ通知を送り直すときに同じ番号にすると、前の通知が置き換わります。別の出来事に同じ番号を使うと前の通知が消えます。無ければ毎回新しい通知 |

- 題・短い文は利用者の端末の通知にも出ます。業務のデータ (件名・本文) を入れるかは、アプリで決めてください
- 宛先のオブジェクト ID か UPN は、アプリの利用者のマスタに持たせておきます (ログインに Microsoft Entra ID を使っているなら、ログインのときの `oid` のクレーム)。UPN で送れば、宛先を調べるための許可 (`User.Read.All` など) は要りません
- 同じ利用者に続けて多く送ると Teams が通知を絞ります (Microsoft の目安は、1 つのアプリから利用者 1 人に 1 分あたり 20 通まで)

### 結果 (`TeamsNotificationResult`)

`SendAsync` は失敗しても例外を投げません (通知の失敗で元の処理を止めないため)。`Status` で結果が分かります。

| `Status` | 内容 |
|---|---|
| `Sent` | Microsoft Graph が受け付けた (利用者が読んだこと・端末に出たことまでは分かりません) |
| `Failed` | 送れなかった。`ErrorKind` と `Message` に理由 (`Forbidden`・`NotFound` は、宛先の利用者が Teams アプリを入れていない・許可が無いときにも返ります) |
| `Unknown` | 送ったが応答を受け取れなかった (受け付けられたかどうかは分かりません) |

`Message` は Microsoft Graph の文言をそのまま含みます。**宛先の UPN とアプリのクライアント ID が入ることがあります** (宛先の利用者が Teams アプリを入れていないときの文言など。シークレットとトークンは入りません)。
ログに出すのは構いませんが、利用者の画面にそのまま出さないでください。

回数の上限で断られたときだけ、少し待って送り直します。それ以外は送り直しません。

## 4. 通知から開くページ

通知のクリックで、Teams アプリの個人用のタブ (`contentUrl` のページ) が開き、`SubEntityId` の値がそのページに渡ります。
ページは Teams の JavaScript SDK でその値を受け取って、アプリの該当の画面へ案内します。
アプリの画面をブラウザで開かせるには、利用者がリンクを押したときに SDK の `app.openLink(URL)` を呼びます (`window.open` はポップアップの制限に掛かることがあります)。

```html
<!-- Teams の JavaScript SDK (v2)。読み込む URL と版は Microsoft の資料の最新のものを使う -->
<script src="https://res.cdn.office.net/teams-js/<版>/js/MicrosoftTeams.min.js"></script>
<script>
  (async () => {
    await microsoftTeams.app.initialize();
    const context = await microsoftTeams.app.getContext();
    const path = context.page.subPageId;   // SendAsync の SubEntityId
    // 例: 「アプリで開く」のボタンを見せて、押されたら microsoftTeams.app.openLink(アプリの URL) を呼ぶ
    //     (path はアプリのパスとして正しいかを確かめてから使う)
  })();
</script>
```

- `SubEntityId` は利用者の端末を通る値です。秘密の値・権限の判断に使う値を入れないでください。開いた先の画面では、いつもどおりログインと権限を確かめます (通知を受け取ったことをログインの代わりにしない)
- 受け取った値をそのまま移動先の URL にしないでください (アプリの中のパスであることを確かめる)
- アプリの画面をタブの中 (iframe) にそのまま出すには、アプリの側の設定が要ります (`Content-Security-Policy` の `frame-ancestors` に Teams のホスト・セッションの Cookie を `SameSite=None; Secure`・Microsoft Entra ID などの外部のログインの画面は iframe に出せないので Teams の SDK の認証の口を使う。アプリが自分で出すログインの画面 (Cookie 認証のフォーム) は、タブの中でそのまま使えました。
  Example で確かめた形は [Example.md](Example.md) の「Teams のタブの中に出す」)。まずは「アプリをブラウザで開く」リンクを出すだけのページにするのが簡単です
