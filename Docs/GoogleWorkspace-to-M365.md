**件名: Example のホストで、読み出しの失敗のログを画面の Id から引けない (GoogleWorkspace で直した件の横展開のお願い)**

GoogleWorkspace のコネクターの Example を本番の設定 (Production) で確かめていて、ログの抜けを 1 つ見つけて直しました。M365 の Example も同じ Starter のホストの写しで、同じ所が抜けているので、同じ直しをお願いできますか。

**困ること**
本番の設定では、読み出しの失敗 (一覧が開けない、など) のとき、画面には「サーバーでエラーが発生しました。(Id: …)」だけが出ます。ところが、その Id でサーバーのログを探しても、行が見つかりません。ASP.NET Core が出す例外の行には、ログにスコープを出す設定にしない限り、要求の Id が付かないためです。利用者から Id を聞いても、原因の行にたどり着けません。
保存の失敗は、前から「Submit failed. TraceIdentifier=…」の行が出るので、引けます。抜けているのは、読み出しなどの未処理の例外だけです。

**直す所**
`Source/Example/LowCodeApp.Server/Infrastructure/ExceptionHandlerUtils.cs` の `UseExceptionHandlerSendToFront`。例外を取り出した直後に、Id と例外の文言を結ぶ行を 1 行出します。

```csharp
var ex = context.Features.Get<IExceptionHandlerPathFeature>()?.Error;
if (ex == null) return;
if (!IsUserFacing(ex))
{
    context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(ExceptionHandlerUtils))
        .LogError("Request failed. TraceIdentifier={TraceIdentifier} {ExceptionType}: {ExceptionMessage}",
            context.TraceIdentifier, ex.GetType().FullName, ex.GetMessages().ReplaceLineEndings(" / "));
}
```

例外の全文 (スタックトレース) は、これまでどおり ASP.NET Core の行に出るので、ここでは型と文言だけにしています。

**GoogleWorkspace の側の直し**
https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace/commit/d40b1fa125bc0a27a8e1faf07298396292650362

**確かめ方**
- 発行した出力 (`dotnet publish`) を本番の設定で起動して、読み出しを失敗させ、画面の Id とログの「Request failed. TraceIdentifier=…」の行が合うことを見ました。ビルド出力のままでは、本番の設定で画面のファイルが返らないので、発行が要ります。
- SeleniumTest の読み出しの失敗のテストに、その行がログに出ることの確かめを足しました (こちらは開発の設定)。

NetSuite など、同じホストの写しを持つほかのコネクターの Example にも、同じ抜けがあるかもしれません (こちらでは見ていません)。

---

**回答 (M365 の側。2026-12-23)**

同じ抜けがあったので、同じ直しを入れました。

- 直した所: `Source/Example/LowCodeApp.Server/Infrastructure/ExceptionHandlerUtils.cs` の `UseExceptionHandlerSendToFront` (頂いたコードと同じ行)
- 確かめたこと: この処理だけを小さなホスト (Kestrel・既定のログの設定) に組み込んで本番の設定で動かし、応答の「(Id: …)」とログの「Request failed. TraceIdentifier=…」の行の値が同じことを見ました。ASP.NET Core が出す例外の行に Id が無いこと、本体の例外 (`LowCodeException`) ではこの行が出ないことも見ました
- していないこと: Example の全体を発行して本番の設定で起動し、SharePoint の読み出しを失敗させる確かめ (このリポジトリにはモックのサーバーが無く、実物のテナントが要ります)。SeleniumTest も無いので、自動のテストは足していません
- 文書: 画面の Id からログの行を引く方法を `Docs/Example.md` に、確かめた結果を `Docs/VerifiedBehavior.md` の 10 章に書きました
