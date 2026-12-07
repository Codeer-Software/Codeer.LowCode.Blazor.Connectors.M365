# Codeer.LowCode.Blazor.Connectors.M365　API調査書
2026年12月6日 ／ 実装用 ／ Microsoft 365 商用クラウド・Microsoft Graph v1.0

対象は SharePoint Online の通常リストと、CLBでメンションされた本人の Microsoft Teams「アクティビティ」への通知。以下は初版に必要な API、資格情報、入出力と制約を公式資料で確認したもの。実テナントでの疎通・権限付与・クライアント表示は未検証。CLB側の採用仕様は同梱の M365-Design.md に記す。

## 1. 認証と権限

CLB Serverから組織テナントのアプリとして呼ぶ。Graphのベースは `https://graph.microsoft.com/v1.0`。証明書を使う場合はMSALまたはAzure.Identityに署名とトークンキャッシュを任せる。HTTPでは次の要求に相当する。アクセストークンは以後の要求の `Authorization: Bearer …` に渡す。[Microsoft identity platformによるアプリ認証](https://learn.microsoft.com/en-us/graph/auth-v2-service)

| 用途 | 値・手続き |
|---|---|
| トークン | `POST https://login.microsoftonline.com/{tenantId}/oauth2/v2.0/token`、フォーム形式。client_id、grant_type=client_credentials、scope=https://graph.microsoft.com/.default、証明書ならclient_assertion_typeとclient_assertion。開発でsecretを使う場合はclient_secret。 |
| SharePoint・サイト単位 | GraphのApplication permission `Sites.Selected` に管理者同意し、運用アプリに対象サイトの `read` または `write` を別途付与。 |
| SharePoint・リスト単位 | `Lists.SelectedOperations.Selected` に同意し、許可リストへ個別付与。サイト列挙を初期接続の必須条件にせず明示IDを使う。リスト等の下位リソースに固有権限を作る場合は継承・固有権限数への影響を管理者に示す。 |
| Teams・個人宛て | `TeamsActivity.Send.User` (Application, RSC)。Teamsアプリのmanifestへの宣言、対象ユーザーへのpersonalインストールとそのスコープでの同意が必要。組織のアプリ許可ポリシーも適用される。APIは広い `TeamsActivity.Send` もサポートするが、初版の必要権限はRSC。 |
| ユーザーディレクトリ | 通知APIには宛先のEntraオブジェクトIDを直接渡せる。CLBに対応付けておけば送信時にディレクトリ検索権限は不要。UPN指定もAPI仕様上可能だがSMTPアドレスと同一とは限らない。 |

Selectedは「スコープへの同意」「対象リソースへの付与」「その権限を持つトークン」の三つがそろって効く。権限付与用の管理者・管理ツールと本番アプリを分ける。初版はアプリごと・テナントごとに接続設定を持てる。Teams通知だけを導入する顧客へのSharePoint権限要求は不要。[Selected権限](https://learn.microsoft.com/en-us/graph/permissions-selected-overview) ／ [Teams個人通知の権限](https://learn.microsoft.com/en-us/graph/api/userteamwork-sendactivitynotification?view=graph-rest-1.0) ／ [Teams RSC](https://learn.microsoft.com/en-us/microsoftteams/platform/graph-api/rsc/resource-specific-consent)

## 2. SharePoint Listsで使用するAPI

下表の `S` は `/sites/{siteId}`、`L` は `S/lists/{listId}`。同じサイト内のリストに同じ数値のアイテムIDが存在し得る。ルートの `listItem.id` はAPI上の文字列として保持する。

| 用途 | メソッド・相対パス | 入出力・特記事項 | 公式資料 |
|---|---|---|---|
| サイトURLからIDを解決 | GET /sites/{hostname}:/{relative-path} | 200 site。管理時用。既知のsiteIdで省略できる。 | [site by path](https://learn.microsoft.com/en-us/graph/api/site-getbypath?view=graph-rest-1.0) |
| サイトのリストを選択 | GET S/lists ／ GET L | 200 listの配列／単体。id、displayName、list.templateを調べる。単一リスト権限ではGET Lから始める。 | [列挙](https://learn.microsoft.com/en-us/graph/api/list-list?view=graph-rest-1.0)・[取得](https://learn.microsoft.com/en-us/graph/api/list-get?view=graph-rest-1.0) |
| 列定義 | GET L/columns | 200 columnDefinitionの配列。id、name、displayName、型facet、indexed、required、readOnly等。隠し列を調べる場合はhiddenを明示選択する。 | [列一覧](https://learn.microsoft.com/en-us/graph/api/list-list-columns?view=graph-rest-1.0)・[列定義](https://learn.microsoft.com/en-us/graph/api/resources/columndefinition?view=graph-rest-1.0) |
| 一覧／検索 | GET L/items | 200、value配列と任意の@odata.nextLink。fieldsの投影とfilterを指定。id、eTagは行本体。 | [List items](https://learn.microsoft.com/en-us/graph/api/listitem-list?view=graph-rest-1.0) |
| 1件 | GET L/items/{itemId}?expand=fields(select=Title,AssetCode) | 200 listItem。必要列と画面の競合検知に使うeTagを保存。 | [Get listItem](https://learn.microsoft.com/en-us/graph/api/listitem-get?view=graph-rest-1.0) |
| 作成 | POST L/items | 本文はfieldsで包む。201 CreatedのlistItemから採番されたidを取得。 | [Create](https://learn.microsoft.com/en-us/graph/api/listitem-create?view=graph-rest-1.0) |
| 変更列を更新 | PATCH L/items/{itemId}/fields | 本文は変更列を直接並べる。If-Matchに読み込み時のeTag。成功200のfieldValueSetには行全体の新しい版を期待せず、保存後に再読込。競合412。 | [Update](https://learn.microsoft.com/en-us/graph/api/listitem-update?view=graph-rest-1.0) |
| 削除 | DELETE L/items/{itemId} | If-Match使用可。成功204、競合412。CLB側の削除許可と版受渡しの両方がある場合に利用。 | [Delete](https://learn.microsoft.com/en-us/graph/api/listitem-delete?view=graph-rest-1.0) |
| リソース権限付与・取消 | POST S/permissions または L/permissions ／ DELETE 同じコレクション/{permissionId} | 管理者の初期設定・撤去用。対象アプリのclientIdとread/writeを指定。siteとlistでPOST本文のidentityプロパティが異なるため各例に従う。 | [サイト付与](https://learn.microsoft.com/en-us/graph/api/site-post-permissions?view=graph-rest-1.0)・[リスト付与](https://learn.microsoft.com/en-us/graph/api/list-post-permissions?view=graph-rest-1.0)・[取消](https://learn.microsoft.com/en-us/graph/permissions-selected-overview) |
| 差分取得（将来） | GET L/items/delta | nextLinkを追い、最後のdeltaLinkで次回再開。削除マーカー・再同期を取り扱う。初版のオンライン一覧には不要。 | [Delta](https://learn.microsoft.com/en-us/graph/api/listitem-delta?view=graph-rest-1.0) |

### 検索と書き込みの例

以下の相対URLは可読用。実送信時は型に合うODataリテラルを組み立ててクエリ値をURLエンコードする。AssetCodeは索引付きテキスト、Quantityは数値という例。

~~~http
GET /v1.0/sites/{siteId}/lists/{listId}/items?$expand=fields($select=Title,AssetCode,Quantity)&$filter=fields/AssetCode eq 'A001'
~~~

~~~json
{"value":[{"id":"42","eTag":"\"<opaque-tag>,3\"","fields":{"Title":"大阪倉庫","AssetCode":"A001","Quantity":4}}]}
~~~

~~~http
POST /v1.0/sites/{siteId}/lists/{listId}/items
Content-Type: application/json

{"fields":{"Title":"大阪倉庫","AssetCode":"A001","Quantity":4}}
~~~

~~~http
PATCH /v1.0/sites/{siteId}/lists/{listId}/items/42/fields
Content-Type: application/json
If-Match: "<opaque-tag>,3"

{"Quantity":5}
~~~

- 一覧APIが明記するのは `$expand` と `$filter`。比較はeq/ne/lt/gt/le/ge/startswith。索引付き列へのフィルタは同時に1列。任意のSQL式、offset、並べ替え、総件数がGraphに押し込めるという前提では実装しない。[一覧条件](https://learn.microsoft.com/en-us/graph/api/listitem-list?view=graph-rest-1.0)
- lookup値を明示取得できるのは1要求で12列まで。参照先ID（例 BookTitleLookupId）、表示値、EntraのオブジェクトIDは用途が違う。列型と返却サンプルの対を実機で確認する。[fieldValueSet](https://learn.microsoft.com/en-us/graph/api/resources/fieldvalueset?view=graph-rest-1.0)
- 複数ページは応答の完全なnextLinkを使う。トークンや条件を再構成しない。429はRetry-Afterに従い、処理全体の時間・再試行回数を制限する。[ページング](https://learn.microsoft.com/en-us/graph/paging)・[スロットリング](https://learn.microsoft.com/en-us/graph/throttling)

## 3. TeamsでCLBのメンションを本人に届ける

採用する `POST /users/{objectId}/teamwork/sendActivityNotification` は、対象ユーザーのTeams「アクティビティ」にアプリから通知を届ける。メールと同じCLB利用者を対象にでき、テナントのチャネルや共有チャットへ本文を公開する必要がない。通常のチャット本文・Teamsネイティブの @タグは作成しない。バナーや音の表示はTeams利用者の設定に従う。[個人宛てAPI](https://learn.microsoft.com/en-us/graph/api/userteamwork-sendactivitynotification?view=graph-rest-1.0)・[仕組みとインストール条件](https://learn.microsoft.com/en-us/graph/teams-send-activityfeednotifications)

| 項目 | 実装に使う条件 |
|---|---|
| Teamsアプリ | 個人用の静的タブを持つアプリをテナントのカタログ等で配布し、対象者にインストール。manifestのidはTeamsアプリID。webApplicationInfo.idはトークンを取得するEntraアプリのclientId。resourceとvalidDomainsは導入先の設定に合わせる。 |
| RSC | manifestのauthorization.permissions.resourceSpecificにApplication型のTeamsActivity.Send.Userを宣言。ポリシーで許可された配布・同意方法を使う。自動インストールAPIへの権限は通常の送信に不要。 |
| 表示 | activities.activityTypesにclbMentionを定義。previewTextの表示は先頭150文字まで。app-onlyのactorはTeamsアプリ。CLB上の発信者を表示したい場合は、検証済みの表示名を独自テンプレート変数に渡す。 |
| リンク | topic.source=textならvalueとwebUrlを指定。webUrlはTeamsドメインで始まるリンクにする。TeamsアプリID、manifestに登録したタブentityId、URLエンコードしたcontextを使用。タブでpage.subPageIdを受けてCLBの対象レコードに案内。 |
| 応答・再通知 | 成功204で本文なし。これはGraphの受付。既読／端末表示の保証はない。任意のchainIdはInt64。同じ通知の再試行で同一IDを再利用すると、前のフィード項目を更新できる。新しい保存で追加し直したメンションには別IDを使う。 |

[manifestと配信要件](https://learn.microsoft.com/en-us/graph/teams-send-activityfeednotifications)・[topic](https://learn.microsoft.com/en-us/graph/api/resources/teamworkactivitytopic?view=graph-rest-1.0)・[タブのディープリンク](https://learn.microsoft.com/en-us/microsoftteams/platform/concepts/build-and-test/deep-link-application)・[タブ実装要件](https://learn.microsoft.com/en-us/microsoftteams/platform/tabs/how-to/tab-requirements)

manifestの抜粋。実際のアプリパッケージにはid、バージョン、開発者情報、アイコン、静的タブ、validDomains、webApplicationInfo等も含める。resourceSpecificの他の権限は初版に不要。

~~~json
{
  "activities": {"activityTypes": [{
    "type":"clbMention", "displayName":"CLBのメンション",
    "description":"CLBで自分宛てのメンションが追加されたとき",
    "templateText":"{senderName} さんがあなたをメンションしました"
  }]},
  "authorization": {"permissions": {"resourceSpecific": [
    {"name":"TeamsActivity.Send.User","type":"Application"}
  ]}}
}
~~~

次は上記manifestに対応した個人通知の例。m42xは説明用の参照値で、実装では受信者・テナントに紐付けた不透明な参照を使う。

~~~http
POST /v1.0/users/{recipientEntraObjectId}/teamwork/sendActivityNotification
Content-Type: application/json
Authorization: Bearer <Graph token>

{
  "topic": {
    "source": "text",
    "value": "CLBのメンション",
    "webUrl": "https://teams.microsoft.com/l/entity/11111111-1111-4111-8111-111111111111/mention?context=%7B%22subEntityId%22%3A%22m42x%22%7D"
  },
  "activityType": "clbMention",
  "previewText": {"contentType": "text", "content": "CLBで対象レコードを確認できます。"},
  "templateParameters": [{"name":"senderName","value":"山田"}],
  "chainId": 234567891
}
~~~

### 他のTeams APIとの使い分け

| 方式 | 合う用途 | 今回の判断 |
|---|---|---|
| 個人のアクティビティ | 保存後に特定個人へ知らせ、レコードへ戻す | 初版。Teamsアプリ配布が前提。 |
| Teams botのproactive message | 1対1チャットにカードを残す、返信や会話を受ける | 個人チャット自体が要件になった場合の拡張。bot登録、インストール、会話開始・宛先情報の管理が加わる。[proactive message](https://learn.microsoft.com/en-us/microsoftteams/platform/bots/how-to/conversations/send-proactive-messages) |
| GraphのchatMessage／チャネル投稿 | 会話・チャネルにメッセージを投稿し、必要なら本文で人を@指定する | ユーザー委任やチーム単位RSCなど別の認可・配布条件を持つ。移行専用Teamwork.Migrate.Allを通常の通知に使わない。[chatMessage](https://learn.microsoft.com/en-us/graph/api/chatmessage-post?view=graph-rest-1.0)・[Teams RSC](https://learn.microsoft.com/en-us/microsoftteams/platform/graph-api/rsc/resource-specific-consent) |

## 4. Slackを追加するときのAPI対応表（後続版）

| 処理 | Slack Web API | 初版設計から引き継ぐもの |
|---|---|---|
| 個人DMを開く | POST conversations.open、Bot token、個人DMはim:write。usersに対象のSlack user ID、応答のchannel.idを使う。 | CLBの受信者IDをワークスペース内のユーザーIDへサーバー側で変換。[公式](https://docs.slack.dev/reference/methods/conversations.open/) |
| DMへ投稿 | POST chat.postMessage、chat:write。channelにDMのID、textに簡潔な通知とCLBへのリンク。HTTP成功時もokを確認。 | 同じ受信者検証・配信結果・環境別テスト宛先。Teams用のURLやchainIdは持ち込まない。[公式](https://docs.slack.dev/reference/methods/chat.postMessage/) |
| メールで照会（任意） | users.lookupByEmail、users:read.email。無効化・別アドレスで解決できない場合がある。 | 標準は確認済みのworkspace ID＋user ID対応表。照会を使う導入先のみ追加同意。[公式](https://docs.slack.dev/reference/methods/users.lookupByEmail/) |

Slackの配布、OAuthインストール、実機試験は後続の `Codeer.LowCode.Blazor.Connectors.Slack` で扱う。M365の出荷条件は第1〜3節。
