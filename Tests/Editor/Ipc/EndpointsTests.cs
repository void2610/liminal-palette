using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using Void2610.LiminalPalette.Ipc.Endpoints;
using Void2610.LiminalPalette.Ipc.Server;
using Void2610.LiminalPalette.Ipc.Threading;

namespace Void2610.LiminalPalette.Tests.Ipc
{
    /// <summary>
    /// 4 エンドポイント (Health / ListCommands / Execute / ListLogs) の単体テスト。
    /// MainThreadDispatcher.RegisterMainThread をテスト実行スレッドに合わせるため、
    /// メインスレッド経路と判定されて RunAsync が即時実行される。
    /// </summary>
    public sealed class EndpointsTests
    {
        [SetUp]
        public void SetUp()
        {
            MainThreadDispatcher.RegisterMainThread(Thread.CurrentThread.ManagedThreadId);
            MainThreadDispatcher.ClearForTest();
            EnsureTestCommandFixturesRegistered();
        }

        // テストフィクスチャ (Test/Int / Test/NoArg 等) を CommandRegistry に登録する。
        // Bootstrap は ".Tests" アセンブリを除外するため、テスト側で明示的に登録しないと
        // Test/Int を Execute する系のテストが test 実行順に依存して fail する。
        // ScenariosEndpointsTests.SetUp と同じパターン。
        internal static void EnsureTestCommandFixturesRegistered()
        {
            if (CommandRegistry.Default.Find("Test/Int") != null) return;
            var cmds = AttributeScanner.Scan(new[] { typeof(TestCommands).Assembly });
            foreach (var c in cmds) CommandRegistry.Default.Register(c);
        }

        private static IpcRequest Get(string path, IReadOnlyDictionary<string, string> query = null)
            => new IpcRequest("GET", path, query, null, "");

        private static IpcRequest PostJson(string path, string body)
            => new IpcRequest("POST", path, null, null, body);

        // ---------- HealthEndpoint ----------

        [Test]
        public async Task Health_ReturnsOkAndCommandCount()
        {
            var ep = new HealthEndpoint("editor", "TestProject", "/tmp/TestProject");
            var res = await ep.HandleAsync(Get("/api/v1/health"), CancellationToken.None);
            Assert.AreEqual(200, res.StatusCode);
            StringAssert.Contains("\"status\":\"ok\"", res.Body);
            StringAssert.Contains("\"commandCount\":", res.Body);
        }

        [Test]
        public async Task Health_ReportsPackageVersion()
        {
            // 以前は package.json と無関係な固定文字列を返しており、利用側が誤ったバージョンを掴んでいた。
            var ep = new HealthEndpoint("editor", "TestProject", "/tmp/TestProject");
            var res = await ep.HandleAsync(Get("/api/v1/health"), CancellationToken.None);
            StringAssert.Contains($"\"version\":\"{LiminalPalette.Version}\"", res.Body);
        }

        [Test]
        public async Task Health_ReturnsProjectIdentityFromConstructor()
        {
            // bootstrap (メインスレッド) で取得した projectName / projectPath を
            // そのまま JSON に書き出す。HTTP ワーカースレッドから Unity API を呼ばないため。
            var ep = new HealthEndpoint("editor", "MyGame", "/Users/me/dev/MyGame");
            var res = await ep.HandleAsync(Get("/api/v1/health"), CancellationToken.None);
            Assert.AreEqual(200, res.StatusCode);
            StringAssert.Contains("\"projectName\":\"MyGame\"", res.Body);
            StringAssert.Contains("\"projectPath\":\"/Users/me/dev/MyGame\"", res.Body);
        }

        [Test]
        public async Task Health_DoesNotTouchUnityApiOnWorkerThread()
        {
            // Application.productName 等を内部で呼ばずに、ctor の値だけで応答することを保証する。
            // 実装が main-thread 限定 API を呼ぶようになると、ここで例外が立ち上がる想定。
            var ep = new HealthEndpoint("editor", "", "");
            var done = new System.Threading.ManualResetEventSlim();
            System.Exception captured = null;
            string body = null;
            int status = 0;
            var t = new System.Threading.Thread(() =>
            {
                try
                {
                    var res = ep.HandleAsync(Get("/api/v1/health"), CancellationToken.None)
                        .GetAwaiter().GetResult();
                    status = res.StatusCode;
                    body = res.Body;
                }
                catch (System.Exception ex) { captured = ex; }
                finally { done.Set(); }
            });
            t.IsBackground = true;
            t.Start();
            Assert.IsTrue(done.Wait(System.TimeSpan.FromSeconds(2)), "HandleAsync did not complete");
            Assert.IsNull(captured, $"HandleAsync threw on worker thread: {captured}");
            Assert.AreEqual(200, status);
            StringAssert.Contains("\"status\":\"ok\"", body);
        }

        [Test]
        public async Task Health_IncludesModeFromConstructor()
        {
            // 同一プロジェクト内で Editor / Runtime を区別するために mode を返す。
            var editor = new HealthEndpoint("editor", "P", "/p");
            var editorRes = await editor.HandleAsync(Get("/api/v1/health"), CancellationToken.None);
            StringAssert.Contains("\"mode\":\"editor\"", editorRes.Body);

            var runtime = new HealthEndpoint("runtime", "P", "/p");
            var runtimeRes = await runtime.HandleAsync(Get("/api/v1/health"), CancellationToken.None);
            StringAssert.Contains("\"mode\":\"runtime\"", runtimeRes.Body);
        }

        [Test]
        public void Health_DoesNotRequireAuth()
        {
            Assert.IsFalse(new HealthEndpoint("editor", "", "").RequiresAuth);
        }

        // ---------- ListCommandsEndpoint ----------

        [Test]
        public async Task ListCommands_ReturnsKnownTestCommands()
        {
            var ep = new ListCommandsEndpoint();
            var res = await ep.HandleAsync(Get("/api/v1/commands"), CancellationToken.None);
            Assert.AreEqual(200, res.StatusCode);
            // TestCommands.cs で登録した "Test/Int" が含まれるはず。
            StringAssert.Contains("\"path\":\"Test/Int\"", res.Body);
            StringAssert.Contains("\"commands\":[", res.Body);
        }

        [Test]
        public void ListCommands_RequiresAuth()
        {
            Assert.IsTrue(new ListCommandsEndpoint().RequiresAuth);
        }

        // ---------- ExecuteCommandEndpoint ----------

        [Test]
        public async Task Execute_KnownCommand_Succeeds()
        {
            var ep = new ExecuteCommandEndpoint();
            var res = await ep.HandleAsync(PostJson("/api/v1/execute",
                "{\"path\":\"Test/Int\",\"args\":{\"a\":\"3\"}}"), CancellationToken.None);
            Assert.AreEqual(200, res.StatusCode);
            StringAssert.Contains("\"success\":true", res.Body);
            // a=3, b=default(10) で 13 が返る。
            StringAssert.Contains("\"value\":\"13\"", res.Body);
        }

        [Test]
        public async Task Execute_UnknownPath_ReturnsSuccessFalse()
        {
            // Phase 1 流儀: 不明 path はバリデーションエラーとして success=false で 200 を返す。
            var ep = new ExecuteCommandEndpoint();
            var res = await ep.HandleAsync(PostJson("/api/v1/execute",
                "{\"path\":\"Does/Not/Exist\",\"args\":{}}"), CancellationToken.None);
            Assert.AreEqual(200, res.StatusCode);
            StringAssert.Contains("\"success\":false", res.Body);
        }

        [Test]
        public async Task Execute_BodyWithoutPath_Returns400()
        {
            var ep = new ExecuteCommandEndpoint();
            var res = await ep.HandleAsync(PostJson("/api/v1/execute", "{\"args\":{}}"), CancellationToken.None);
            Assert.AreEqual(400, res.StatusCode);
        }

        [Test]
        public async Task Execute_EmptyBody_Returns400()
        {
            var ep = new ExecuteCommandEndpoint();
            var res = await ep.HandleAsync(PostJson("/api/v1/execute", ""), CancellationToken.None);
            Assert.AreEqual(400, res.StatusCode);
        }

        [Test]
        public async Task Execute_MalformedJson_Returns400()
        {
            var ep = new ExecuteCommandEndpoint();
            var res = await ep.HandleAsync(PostJson("/api/v1/execute", "{not json"), CancellationToken.None);
            Assert.AreEqual(400, res.StatusCode);
        }

        [Test]
        public async Task Execute_ArgsWithDifferentValueTypes_AllStringified()
        {
            // args の値は string / number / bool / null 全て string として渡せる。
            var ep = new ExecuteCommandEndpoint();
            // Test/Int は int を取るので、数値リテラルで送って受け取れることを確認。
            var res = await ep.HandleAsync(PostJson("/api/v1/execute",
                "{\"path\":\"Test/Int\",\"args\":{\"a\":7,\"b\":3}}"), CancellationToken.None);
            Assert.AreEqual(200, res.StatusCode);
            StringAssert.Contains("\"value\":\"10\"", res.Body);
        }

        [Test]
        public void Execute_RequiresAuth()
        {
            Assert.IsTrue(new ExecuteCommandEndpoint().RequiresAuth);
        }

        [Test]
        public async Task Execute_RecordsInvocationAsIpcOrigin()
        {
            // HTTP 経由の実行が手動実行として記録されると、History タブに混入したうえ
            // 手打ち履歴の保持枠を食い潰す。3 引数 Record への退行を検知するための回帰テスト。
            //
            // エンドポイントは InvocationStore.Instance (Editor の Log / History タブが参照している
            // 実ストア) に書くため、Clear してはいけない。差分だけを見る。
            // 自動化枠が上限まで埋まっていると追加と同時に最古が捨てられ件数が増えないので、
            // 件数は上限で頭打ちにして比べ、追加されたことは末尾の入れ替わりで確かめる。
            var beforeEntries = InvocationStore.Instance.Entries;
            var beforeAutomated = CountAutomated(beforeEntries);
            var beforeLast = beforeEntries.Count > 0 ? beforeEntries[beforeEntries.Count - 1] : null;

            var ep = new ExecuteCommandEndpoint();
            var res = await ep.HandleAsync(PostJson("/api/v1/execute",
                "{\"path\":\"Test/Int\",\"args\":{\"a\":\"3\"}}"), CancellationToken.None);
            Assert.AreEqual(200, res.StatusCode);

            var entries = InvocationStore.Instance.Entries;
            Assert.AreEqual(
                System.Math.Min(beforeAutomated + 1, InvocationStore.AutomatedCapacity),
                CountAutomated(entries),
                "実行が 1 件記録されていない");
            var added = entries[entries.Count - 1];
            Assert.AreNotSame(beforeLast, added, "末尾に新しい記録が積まれていない");
            Assert.AreEqual("Test/Int", added.Path);
            Assert.AreEqual(InvocationOrigin.Ipc, added.Origin);
            Assert.IsTrue(added.IsAutomated, "HTTP 経由は自動化扱い (History タブから除外される)");
            Assert.IsFalse(added.IsFromScenario, "HTTP 経由はシナリオ由来ではない");
        }

        private static int CountAutomated(IReadOnlyList<CommandInvocation> entries)
        {
            var count = 0;
            foreach (var e in entries)
            {
                if (e.IsAutomated) count++;
            }
            return count;
        }

        [Test]
        public async Task Execute_RateLimit_Returns429AfterThreshold()
        {
            // 一時的にレートリミットを 2 に下げて、3 回目が 429 になることを確認。
            var saved = Void2610.LiminalPalette.Ipc.IpcSettings.ExecuteRateLimitPerSecond;
            Void2610.LiminalPalette.Ipc.IpcSettings.ExecuteRateLimitPerSecond = 2;
            try
            {
                var ep = new ExecuteCommandEndpoint();
                var ok1 = await ep.HandleAsync(PostJson("/api/v1/execute", "{\"path\":\"Test/NoArg\",\"args\":{}}"), CancellationToken.None);
                var ok2 = await ep.HandleAsync(PostJson("/api/v1/execute", "{\"path\":\"Test/NoArg\",\"args\":{}}"), CancellationToken.None);
                var deny = await ep.HandleAsync(PostJson("/api/v1/execute", "{\"path\":\"Test/NoArg\",\"args\":{}}"), CancellationToken.None);
                Assert.AreEqual(200, ok1.StatusCode);
                Assert.AreEqual(200, ok2.StatusCode);
                Assert.AreEqual(429, deny.StatusCode);
            }
            finally
            {
                Void2610.LiminalPalette.Ipc.IpcSettings.ExecuteRateLimitPerSecond = saved;
            }
        }

        // ---------- ListLogsEndpoint ----------

        [Test]
        public async Task Logs_ReturnsRecentInvocationsNewestFirst()
        {
            // Execute を 2 回叩いて履歴が積まれることを利用してテスト。
            var exec = new ExecuteCommandEndpoint();
            await exec.HandleAsync(PostJson("/api/v1/execute", "{\"path\":\"Test/NoArg\",\"args\":{}}"), CancellationToken.None);
            await exec.HandleAsync(PostJson("/api/v1/execute", "{\"path\":\"Test/Int\",\"args\":{\"a\":\"1\"}}"), CancellationToken.None);

            var ep = new ListLogsEndpoint();
            var res = await ep.HandleAsync(Get("/api/v1/logs"), CancellationToken.None);
            Assert.AreEqual(200, res.StatusCode);
            StringAssert.Contains("\"invocations\":[", res.Body);
            // 最新が Test/Int であることを path 順序で確認 (新しい順)。
            var idxIntPath = res.Body.IndexOf("\"path\":\"Test/Int\"");
            var idxNoArgPath = res.Body.IndexOf("\"path\":\"Test/NoArg\"");
            Assert.IsTrue(idxIntPath >= 0 && idxNoArgPath >= 0, "両 path がレスポンスに含まれる");
            Assert.IsTrue(idxIntPath < idxNoArgPath, "新しい (Test/Int) が先に並ぶ");
        }

        [Test]
        public async Task Logs_LimitQueryParam_LimitsResults()
        {
            var exec = new ExecuteCommandEndpoint();
            for (var i = 0; i < 3; i++)
                await exec.HandleAsync(PostJson("/api/v1/execute", "{\"path\":\"Test/NoArg\",\"args\":{}}"), CancellationToken.None);

            var ep = new ListLogsEndpoint();
            var res = await ep.HandleAsync(
                Get("/api/v1/logs", new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase) { ["limit"] = "1" }),
                CancellationToken.None);
            StringAssert.Contains("\"limit\":1", res.Body);
        }

        [Test]
        public void Logs_RequiresAuth()
        {
            Assert.IsTrue(new ListLogsEndpoint().RequiresAuth);
        }
    }
}
