using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.WebSockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

namespace AntigravityHansLauncher
{
    internal static class Program
    {
        private const string AppVersion = "v1.1.0";
        private const string RepoHomeUrl = "https://github.com/mingzun09/antigravity-cdp-zh-launcher";
        private const string ReleasesPageUrl = "https://github.com/mingzun09/antigravity-cdp-zh-launcher/releases";
        private const string LatestReleaseApiUrl = "https://api.github.com/repos/mingzun09/antigravity-cdp-zh-launcher/releases/latest";
        private const string BridgeBindingName = "__antigravityHansBridge";
        private const int DefaultPort = 58321;

        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 32 * 1024 * 1024 };
        private static readonly Regex SwarmHostRegex = new Regex(@"^swarm--swarm_board-[a-z0-9]{1,16}$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly HashSet<string> LoopbackHosts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "127.0.0.1", "localhost", "::1", "[::1]"
        };

        [STAThread]
        private static int Main(string[] args)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            int port = DefaultPort;
            foreach (string arg in args)
            {
                if (arg.StartsWith("--port=", StringComparison.OrdinalIgnoreCase))
                {
                    int parsed;
                    if (int.TryParse(arg.Substring(7), out parsed) && parsed > 0 && parsed <= 65535)
                    {
                        port = parsed;
                    }
                }
            }

            bool createdNew;
            using (var mutex = new Mutex(true, @"Local\AntigravityHansLauncher_" + port, out createdNew))
            {
                if (!createdNew)
                {
                    MessageBox.Show(
                        "Antigravity 无损中文守护已在后台运行中。\n如需管理或退出，请右键点击桌面右下角系统托盘图标。",
                        "Antigravity 中文汉化守护",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                    return 0;
                }

                try
                {
                    using (var ctx = new TrayLauncherContext(port))
                    {
                        Application.Run(ctx);
                    }
                    return 0;
                }
                catch (Exception ex)
                {
                    MessageBox.Show(
                        "启动失败：" + ex.Message,
                        "Antigravity 中文汉化启动器",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                    return 1;
                }
            }
        }

        private sealed class TrayLauncherContext : ApplicationContext
        {
            private readonly int _port;
            private readonly NotifyIcon _trayIcon;
            private readonly ToolStripMenuItem _statusItem;
            private readonly CancellationTokenSource _shutdownCts = new CancellationTokenSource();
            private bool _balloonShown = false;
            private bool _disposed = false;

            public TrayLauncherContext(int port)
            {
                _port = port;

                Icon appIcon = LoadAppIcon();
                _statusItem = new ToolStripMenuItem("状态：正在启动 Antigravity...") { Enabled = false };
                var activateItem = new ToolStripMenuItem("显示 Antigravity 窗口", null, (s, e) => ActivateAntigravityWindow());
                var repoItem = new ToolStripMenuItem("打开 GitHub 项目主页", null, (s, e) => OpenUrl(RepoHomeUrl));
                var exitItem = new ToolStripMenuItem("退出汉化守护（保留客户端运行）", null, (s, e) => RequestShutdown());

                var menu = new ContextMenuStrip();
                menu.Items.Add(_statusItem);
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add(activateItem);
                menu.Items.Add(repoItem);
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add(exitItem);

                _trayIcon = new NotifyIcon
                {
                    Icon = appIcon,
                    Text = TruncateTrayTip("Antigravity 中文汉化守护 " + AppVersion),
                    ContextMenuStrip = menu,
                    Visible = true
                };
                _trayIcon.DoubleClick += (s, e) => ShowStatusBalloon();

                Task.Run((Func<Task>)WatchLoopAsync);
            }

            private void UpdateStatus(string statusText, bool showReadyBalloon)
            {
                if (_disposed || _shutdownCts.IsCancellationRequested) return;
                try
                {
                    if (_trayIcon.ContextMenuStrip != null && _trayIcon.ContextMenuStrip.IsHandleCreated)
                    {
                        _trayIcon.ContextMenuStrip.BeginInvoke((Action)(() =>
                        {
                            if (_disposed) return;
                            _statusItem.Text = statusText;
                            if (showReadyBalloon && !_balloonShown)
                            {
                                _balloonShown = true;
                                _trayIcon.ShowBalloonTip(
                                    2500,
                                    "Antigravity 无损中文已就绪",
                                    "全界面汉化运行中；托盘与客户端相互独立，关闭守护不会退出客户端。",
                                    ToolTipIcon.Info);
                            }
                        }));
                    }
                    else
                    {
                        _statusItem.Text = statusText;
                        if (showReadyBalloon && !_balloonShown)
                        {
                            _balloonShown = true;
                            _trayIcon.ShowBalloonTip(
                                2500,
                                "Antigravity 无损中文已就绪",
                                "全界面汉化运行中；托盘与客户端相互独立，关闭守护不会退出客户端。",
                                ToolTipIcon.Info);
                        }
                    }
                }
                catch { }
            }

            private void ShowStatusBalloon()
            {
                if (_disposed) return;
                _trayIcon.ShowBalloonTip(
                    2500,
                    "Antigravity 中文汉化守护 " + AppVersion,
                    _statusItem.Text + "\n右键点击图标可退出守护（不会关闭 Antigravity）。",
                    ToolTipIcon.Info);
            }

            private void RequestShutdown()
            {
                if (_disposed) return;
                _shutdownCts.Cancel();
                ExitThreadSafe();
            }

            private void ExitThreadSafe()
            {
                if (_disposed) return;
                try
                {
                    if (_trayIcon.ContextMenuStrip != null && _trayIcon.ContextMenuStrip.IsHandleCreated)
                    {
                        _trayIcon.ContextMenuStrip.BeginInvoke((Action)(() =>
                        {
                            _trayIcon.Visible = false;
                            ExitThread();
                        }));
                        return;
                    }
                }
                catch { }

                try { _trayIcon.Visible = false; } catch { }
                ExitThread();
            }

            private void ShowErrorAndExit(string message)
            {
                try
                {
                    MessageBox.Show(
                        message,
                        "Antigravity 中文汉化启动器",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                }
                catch { }
                RequestShutdown();
            }

            private async Task WatchLoopAsync()
            {
                string mainOverlay;
                string swarmOverlay;
                try
                {
                    mainOverlay = ReadEmbeddedResource("antigravity-hans-overlay.js");
                    swarmOverlay = ReadEmbeddedResourceOptional("swarm-overlay.js");
                }
                catch (Exception ex)
                {
                    ShowErrorAndExit("加载内置汉化脚本失败：" + ex.Message);
                    return;
                }

                List<Dictionary<string, object>> initialTargets = TryFetchTargets(_port);
                if (initialTargets == null)
                {
                    string exePath = FindAntigravityExecutableOnSta();
                    if (string.IsNullOrEmpty(exePath))
                    {
                        ShowErrorAndExit("未找到 Antigravity.exe，请确认本机已安装 Antigravity。");
                        return;
                    }

                    Process[] running = Process.GetProcessesByName("Antigravity");
                    if (running.Length > 0)
                    {
                        UpdateStatus("状态：正在安全重启 Antigravity...", false);
                        foreach (Process proc in running)
                        {
                            try { proc.CloseMainWindow(); } catch { }
                        }
                        bool exited = WaitForProcessExit("Antigravity", 12000, _shutdownCts.Token);
                        if (_shutdownCts.IsCancellationRequested) return;
                        if (!exited)
                        {
                            ShowErrorAndExit("等待现有 Antigravity 窗口退出超时。\n请手动保存并关闭所有 Antigravity 窗口后重新双击启动器。");
                            return;
                        }
                    }

                    UpdateStatus("状态：正在以调试模式启动客户端...", false);
                    try
                    {
                        LaunchDetachedProcess(exePath, "--remote-debugging-port=" + _port);
                    }
                    catch (Exception ex)
                    {
                        ShowErrorAndExit("启动 Antigravity.exe 失败：" + ex.Message);
                        return;
                    }

                    bool ready = false;
                    for (int i = 0; i < 40 && !_shutdownCts.IsCancellationRequested; i++)
                    {
                        await Task.Delay(500, _shutdownCts.Token).ContinueWith(_ => { });
                        if (_shutdownCts.IsCancellationRequested) return;
                        if (TryFetchTargets(_port) != null)
                        {
                            ready = true;
                            break;
                        }
                    }
                    if (!ready)
                    {
                        ShowErrorAndExit("等待本地 CDP 调试端口 127.0.0.1:" + _port + " 就绪超时。");
                        return;
                    }
                }

                UpdateStatus("状态：已注入汉化 (127.0.0.1:" + _port + ")", true);

                var pageBridges = new ConcurrentDictionary<string, TargetBridge>(StringComparer.Ordinal);
                var swarmInjected = new HashSet<string>(StringComparer.Ordinal);
                int missCount = 0;

                try
                {
                    while (!_shutdownCts.IsCancellationRequested)
                    {
                        List<Dictionary<string, object>> targets = TryFetchTargets(_port);
                        if (targets != null)
                        {
                            missCount = 0;
                            var activePageIds = new HashSet<string>(StringComparer.Ordinal);

                            foreach (var target in targets)
                            {
                                if (_shutdownCts.IsCancellationRequested) break;

                                string id = GetStr(target, "id");
                                string type = GetStr(target, "type");
                                string url = GetStr(target, "url");
                                string title = GetStr(target, "title");
                                string wsUrl = GetStr(target, "webSocketDebuggerUrl");

                                if ((string.IsNullOrEmpty(type) || type == "page") && IsLoopbackTarget(url))
                                {
                                    activePageIds.Add(id);
                                    TargetBridge existing;
                                    if (!pageBridges.TryGetValue(id, out existing) || !existing.IsAlive)
                                    {
                                        if (existing != null) existing.Dispose();
                                        if (ValidateWsUrl(wsUrl, _port))
                                        {
                                            var bridge = new TargetBridge(
                                                id,
                                                string.IsNullOrEmpty(title) ? "Antigravity" : title,
                                                wsUrl,
                                                mainOverlay,
                                                () => RequestShutdown());
                                            if (await bridge.StartAsync())
                                            {
                                                pageBridges[id] = bridge;
                                                UpdateStatus("状态：已汉化守护 (127.0.0.1:" + _port + ")", true);
                                            }
                                            else
                                            {
                                                bridge.Dispose();
                                            }
                                        }
                                    }
                                }
                                else if (!string.IsNullOrEmpty(swarmOverlay))
                                {
                                    string swarmHost = MatchSwarmHost(type, url);
                                    if (swarmHost != null && !swarmInjected.Contains(id))
                                    {
                                        try
                                        {
                                            string wrapped = WrapSwarmSource(swarmOverlay, swarmHost);
                                            if (await InjectOnceAsync(wsUrl, _port, wrapped))
                                            {
                                                swarmInjected.Add(id);
                                            }
                                        }
                                        catch { }
                                    }
                                }
                            }

                            foreach (var key in new List<string>(pageBridges.Keys))
                            {
                                if (!activePageIds.Contains(key))
                                {
                                    TargetBridge removed;
                                    if (pageBridges.TryRemove(key, out removed))
                                    {
                                        removed.Dispose();
                                    }
                                }
                            }
                        }
                        else
                        {
                            missCount++;
                            if (missCount >= 4 && Process.GetProcessesByName("Antigravity").Length == 0)
                            {
                                ExitThreadSafe();
                                break;
                            }
                        }

                        try
                        {
                            await Task.Delay(1500, _shutdownCts.Token);
                        }
                        catch (TaskCanceledException)
                        {
                            break;
                        }
                    }
                }
                finally
                {
                    foreach (var bridge in pageBridges.Values)
                    {
                        bridge.Dispose();
                    }
                }
            }

            protected override void Dispose(bool disposing)
            {
                if (!_disposed && disposing)
                {
                    _disposed = true;
                    try { _shutdownCts.Cancel(); } catch { }
                    try { _trayIcon.Visible = false; } catch { }
                    try { _trayIcon.Dispose(); } catch { }
                    try { _shutdownCts.Dispose(); } catch { }
                }
                base.Dispose(disposing);
            }
        }

        private sealed class TargetBridge : IDisposable
        {
            private readonly string _id;
            private readonly string _title;
            private readonly string _wsUrl;
            private readonly string _overlaySource;
            private readonly Action _onExitRequested;
            private readonly ClientWebSocket _ws = new ClientWebSocket();
            private readonly CancellationTokenSource _cts = new CancellationTokenSource();
            private readonly SemaphoreSlim _sendLock = new SemaphoreSlim(1, 1);
            private readonly ConcurrentDictionary<int, TaskCompletionSource<Dictionary<string, object>>> _pending =
                new ConcurrentDictionary<int, TaskCompletionSource<Dictionary<string, object>>>();
            private int _nextId = 1;
            private volatile bool _alive = false;

            public bool IsAlive { get { return _alive && _ws.State == WebSocketState.Open; } }

            public TargetBridge(string id, string title, string wsUrl, string overlaySource, Action onExitRequested)
            {
                _id = id;
                _title = title;
                _wsUrl = wsUrl;
                _overlaySource = overlaySource;
                _onExitRequested = onExitRequested;
            }

            public async Task<bool> StartAsync()
            {
                try
                {
                    using (var connectCts = new CancellationTokenSource(5000))
                    {
                        await _ws.ConnectAsync(new Uri(_wsUrl), connectCts.Token);
                    }
                    _alive = true;
                    var _ = Task.Run((Func<Task>)ReceiveLoopAsync);

                    await SendCommandAsync("Runtime.enable", new Dictionary<string, object>());
                    await SendCommandAsync("Runtime.addBinding", new Dictionary<string, object>
                    {
                        { "name", BridgeBindingName }
                    });

                    await SendCommandAsync("Runtime.evaluate", new Dictionary<string, object>
                    {
                        { "expression", "window.__antigravityHansVersion = " + Json.Serialize(AppVersion) + ";" },
                        { "returnByValue", false }
                    });

                    var check = await SendCommandAsync("Runtime.evaluate", new Dictionary<string, object>
                    {
                        { "expression", "window.__antigravityZhPatchInstalled === true && window.__observedDocument === document" },
                        { "returnByValue", true }
                    });

                    var innerResult = GetDict(check, "result");
                    bool alreadyInstalled = innerResult != null && innerResult.ContainsKey("value") && Equals(innerResult["value"], true);

                    if (!alreadyInstalled)
                    {
                        await SendCommandAsync("Page.enable", new Dictionary<string, object>());
                        await SendCommandAsync("Page.addScriptToEvaluateOnNewDocument", new Dictionary<string, object>
                        {
                            { "source", "window.__antigravityHansVersion = " + Json.Serialize(AppVersion) + ";\n" + _overlaySource }
                        });
                        await SendCommandAsync("Runtime.evaluate", new Dictionary<string, object>
                        {
                            { "expression", _overlaySource },
                            { "awaitPromise", false },
                            { "returnByValue", false }
                        });
                    }
                    else
                    {
                        await SendCommandAsync("Runtime.evaluate", new Dictionary<string, object>
                        {
                            { "expression", "window.__antigravityHansBridgeAvailable = true; window.__antigravityHansVersion = " + Json.Serialize(AppVersion) + ";" },
                            { "returnByValue", false }
                        });
                    }
                    return true;
                }
                catch
                {
                    _alive = false;
                    return false;
                }
            }

            private async Task ReceiveLoopAsync()
            {
                var buffer = new byte[65536];
                try
                {
                    while (!_cts.IsCancellationRequested && _ws.State == WebSocketState.Open)
                    {
                        using (var ms = new MemoryStream())
                        {
                            WebSocketReceiveResult result;
                            do
                            {
                                result = await _ws.ReceiveAsync(new ArraySegment<byte>(buffer), _cts.Token);
                                if (result.MessageType == WebSocketMessageType.Close)
                                {
                                    _alive = false;
                                    return;
                                }
                                ms.Write(buffer, 0, result.Count);
                            } while (!result.EndOfMessage);

                            string text = Encoding.UTF8.GetString(ms.ToArray());
                            var msg = Json.Deserialize<Dictionary<string, object>>(text);
                            if (msg == null) continue;

                            if (msg.ContainsKey("id"))
                            {
                                int msgId = Convert.ToInt32(msg["id"]);
                                TaskCompletionSource<Dictionary<string, object>> tcs;
                                if (_pending.TryRemove(msgId, out tcs))
                                {
                                    if (msg.ContainsKey("error"))
                                    {
                                        tcs.TrySetException(new InvalidOperationException(Json.Serialize(msg["error"])));
                                    }
                                    else
                                    {
                                        tcs.TrySetResult(GetDict(msg, "result") ?? new Dictionary<string, object>());
                                    }
                                }
                            }
                            else if (GetStr(msg, "method") == "Runtime.bindingCalled")
                            {
                                var p = GetDict(msg, "params");
                                if (p != null && GetStr(p, "name") == BridgeBindingName)
                                {
                                    string payload = GetStr(p, "payload");
                                    var __ = Task.Run((Func<Task>)(() => HandleBridgeCallAsync(payload)));
                                }
                            }
                        }
                    }
                }
                catch
                {
                    _alive = false;
                }
            }

            private async Task HandleBridgeCallAsync(string payload)
            {
                string reqId = "";
                string action = "";
                try
                {
                    var req = Json.Deserialize<Dictionary<string, object>>(payload);
                    reqId = GetStr(req, "id");
                    action = GetStr(req, "action");
                }
                catch
                {
                    return;
                }
                if (string.IsNullOrEmpty(reqId)) return;

                Dictionary<string, object> response;
                bool triggerExit = false;
                if (action == "getStatus")
                {
                    response = new Dictionary<string, object>
                    {
                        { "ok", true },
                        { "mode", "dynamic" },
                        { "version", AppVersion },
                        { "appName", "Antigravity" }
                    };
                }
                else if (action == "checkUpdate")
                {
                    response = CheckLatestRelease();
                }
                else if (action == "exit" || action == "exitAndRestore")
                {
                    response = new Dictionary<string, object> { { "ok", true } };
                    triggerExit = true;
                }
                else
                {
                    response = new Dictionary<string, object>
                    {
                        { "ok", false },
                        { "error", "不支持的桥接操作: " + action }
                    };
                }

                try
                {
                    string js = "if (typeof window.__antigravityHansBridgeResolve === 'function') window.__antigravityHansBridgeResolve(" +
                                Json.Serialize(reqId) + ", " + Json.Serialize(response) + ");";
                    await SendCommandAsync("Runtime.evaluate", new Dictionary<string, object>
                    {
                        { "expression", js },
                        { "returnByValue", false }
                    });
                }
                catch { }

                if (triggerExit && _onExitRequested != null)
                {
                    _onExitRequested();
                }
            }

            private async Task<Dictionary<string, object>> SendCommandAsync(string method, Dictionary<string, object> parameters)
            {
                int id = Interlocked.Increment(ref _nextId);
                var tcs = new TaskCompletionSource<Dictionary<string, object>>(TaskCreationOptions.RunContinuationsAsynchronously);
                _pending[id] = tcs;

                string payload = Json.Serialize(new Dictionary<string, object>
                {
                    { "id", id },
                    { "method", method },
                    { "params", parameters }
                });
                byte[] bytes = Encoding.UTF8.GetBytes(payload);

                await _sendLock.WaitAsync(_cts.Token);
                try
                {
                    await _ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, _cts.Token);
                }
                finally
                {
                    _sendLock.Release();
                }

                using (var timeoutCts = new CancellationTokenSource(8000))
                using (timeoutCts.Token.Register(() => tcs.TrySetCanceled()))
                {
                    return await tcs.Task;
                }
            }

            public void Dispose()
            {
                _alive = false;
                try { _cts.Cancel(); } catch { }
                try { _ws.Dispose(); } catch { }
                try { _sendLock.Dispose(); } catch { }
                try { _cts.Dispose(); } catch { }
            }
        }

        #region Win32 Detached Process Launch & Window Helpers

        private const uint DETACHED_PROCESS = 0x00000008;
        private const uint CREATE_NEW_PROCESS_GROUP = 0x00000200;
        private const uint CREATE_BREAKAWAY_FROM_JOB = 0x01000000;
        private const int SW_RESTORE = 9;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct STARTUPINFO
        {
            public int cb;
            public string lpReserved;
            public string lpDesktop;
            public string lpTitle;
            public int dwX;
            public int dwY;
            public int dwXSize;
            public int dwYSize;
            public int dwXCountChars;
            public int dwYCountChars;
            public int dwFillAttribute;
            public int dwFlags;
            public short wShowWindow;
            public short cbReserved2;
            public IntPtr lpReserved2;
            public IntPtr hStdInput;
            public IntPtr hStdOutput;
            public IntPtr hStdError;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PROCESS_INFORMATION
        {
            public IntPtr hProcess;
            public IntPtr hThread;
            public int dwProcessId;
            public int dwThreadId;
        }

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool CreateProcessW(
            string lpApplicationName,
            StringBuilder lpCommandLine,
            IntPtr lpProcessAttributes,
            IntPtr lpThreadAttributes,
            bool bInheritHandles,
            uint dwCreationFlags,
            IntPtr lpEnvironment,
            string lpCurrentDirectory,
            ref STARTUPINFO lpStartupInfo,
            out PROCESS_INFORMATION lpProcessInformation);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        /// <summary>
        /// Starts Antigravity.exe as an independent detached process so closing or killing this launcher never terminates Antigravity.
        /// </summary>
        private static void LaunchDetachedProcess(string exePath, string arguments)
        {
            var si = new STARTUPINFO { cb = Marshal.SizeOf(typeof(STARTUPINFO)) };
            PROCESS_INFORMATION pi;
            var cmdLine = new StringBuilder("\"" + exePath + "\" " + arguments);
            string workDir = Path.GetDirectoryName(exePath);

            uint flagsWithBreakaway = DETACHED_PROCESS | CREATE_NEW_PROCESS_GROUP | CREATE_BREAKAWAY_FROM_JOB;
            bool ok = CreateProcessW(
                exePath,
                cmdLine,
                IntPtr.Zero,
                IntPtr.Zero,
                false,
                flagsWithBreakaway,
                IntPtr.Zero,
                workDir,
                ref si,
                out pi);

            if (!ok)
            {
                // Fallback without CREATE_BREAKAWAY_FROM_JOB if the parent job forbids breakaway.
                cmdLine = new StringBuilder("\"" + exePath + "\" " + arguments);
                ok = CreateProcessW(
                    exePath,
                    cmdLine,
                    IntPtr.Zero,
                    IntPtr.Zero,
                    false,
                    DETACHED_PROCESS | CREATE_NEW_PROCESS_GROUP,
                    IntPtr.Zero,
                    workDir,
                    ref si,
                    out pi);
            }

            if (!ok)
            {
                int err = Marshal.GetLastWin32Error();
                throw new InvalidOperationException("CreateProcessW 错误码: " + err);
            }

            CloseHandle(pi.hThread);
            CloseHandle(pi.hProcess);
        }

        private static void ActivateAntigravityWindow()
        {
            foreach (Process proc in Process.GetProcessesByName("Antigravity"))
            {
                try
                {
                    if (proc.MainWindowHandle != IntPtr.Zero)
                    {
                        ShowWindow(proc.MainWindowHandle, SW_RESTORE);
                        SetForegroundWindow(proc.MainWindowHandle);
                        return;
                    }
                }
                catch { }
            }
        }

        private static void OpenUrl(string url)
        {
            try
            {
                Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
            }
            catch { }
        }

        #endregion

        private static Icon LoadAppIcon()
        {
            try
            {
                Icon exeIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (exeIcon != null) return exeIcon;
            }
            catch { }
            return SystemIcons.Application;
        }

        private static string TruncateTrayTip(string tip)
        {
            if (string.IsNullOrEmpty(tip)) return "";
            return tip.Length <= 63 ? tip : tip.Substring(0, 63);
        }

        private static Dictionary<string, object> CheckLatestRelease()
        {
            try
            {
                var req = (HttpWebRequest)WebRequest.Create(LatestReleaseApiUrl);
                req.Method = "GET";
                req.UserAgent = "Antigravity-Hans-Launcher/" + AppVersion;
                req.Accept = "application/vnd.github+json";
                req.Timeout = 8000;
                req.ReadWriteTimeout = 8000;

                using (var resp = (HttpWebResponse)req.GetResponse())
                using (var stream = resp.GetResponseStream())
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                {
                    string body = reader.ReadToEnd();
                    var data = Json.Deserialize<Dictionary<string, object>>(body);
                    string latestTag = GetStr(data, "tag_name");
                    string htmlUrl = GetStr(data, "html_url");
                    if (string.IsNullOrEmpty(htmlUrl)) htmlUrl = ReleasesPageUrl;

                    bool hasUpdate = !string.IsNullOrEmpty(latestTag) && CompareVersions(latestTag, AppVersion) > 0;
                    return new Dictionary<string, object>
                    {
                        { "ok", true },
                        { "currentVersion", AppVersion },
                        { "latestVersion", string.IsNullOrEmpty(latestTag) ? AppVersion : latestTag },
                        { "hasUpdate", hasUpdate },
                        { "canSelfUpdate", false },
                        { "selfUpdateReason", "点击下方发布页下载最新单文件覆盖即可完成更新。" },
                        { "releaseUrl", htmlUrl }
                    };
                }
            }
            catch (Exception ex)
            {
                return new Dictionary<string, object>
                {
                    { "ok", false },
                    { "currentVersion", AppVersion },
                    { "releaseUrl", ReleasesPageUrl },
                    { "error", ex.Message }
                };
            }
        }

        private static int CompareVersions(string a, string b)
        {
            int[] va = ParseVersionParts(a);
            int[] vb = ParseVersionParts(b);
            for (int i = 0; i < 3; i++)
            {
                if (va[i] != vb[i]) return va[i].CompareTo(vb[i]);
            }
            return 0;
        }

        private static int[] ParseVersionParts(string v)
        {
            int[] parts = new int[3];
            if (string.IsNullOrWhiteSpace(v)) return parts;
            string clean = v.Trim().TrimStart('v', 'V');
            int dash = clean.IndexOf('-');
            if (dash >= 0) clean = clean.Substring(0, dash);
            string[] split = clean.Split('.');
            for (int i = 0; i < 3 && i < split.Length; i++)
            {
                int val;
                if (int.TryParse(split[i], out val)) parts[i] = val;
            }
            return parts;
        }

        private static async Task<bool> InjectOnceAsync(string wsUrl, int port, string source)
        {
            if (!ValidateWsUrl(wsUrl, port)) return false;

            using (var ws = new ClientWebSocket())
            using (var cts = new CancellationTokenSource(8000))
            {
                await ws.ConnectAsync(new Uri(wsUrl), cts.Token);
                var payload = Json.Serialize(new Dictionary<string, object>
                {
                    { "id", 1 },
                    { "method", "Runtime.evaluate" },
                    { "params", new Dictionary<string, object> { { "expression", source }, { "returnByValue", false } } }
                });
                byte[] bytes = Encoding.UTF8.GetBytes(payload);
                await ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, cts.Token);
                await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "done", CancellationToken.None);
                return true;
            }
        }

        private static string FindAntigravityExecutableOnSta()
        {
            foreach (Process proc in Process.GetProcessesByName("Antigravity"))
            {
                try
                {
                    string path = proc.MainModule != null ? proc.MainModule.FileName : null;
                    if (!string.IsNullOrEmpty(path) && File.Exists(path)) return path;
                }
                catch { }
            }

            var candidates = new List<string>();
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

            if (!string.IsNullOrEmpty(localAppData))
            {
                candidates.Add(Path.Combine(localAppData, "Programs", "antigravity", "Antigravity.exe"));
                candidates.Add(Path.Combine(localAppData, "Antigravity", "Antigravity.exe"));
            }
            if (!string.IsNullOrEmpty(programFiles))
            {
                candidates.Add(Path.Combine(programFiles, "Antigravity", "Antigravity.exe"));
            }
            if (!string.IsNullOrEmpty(programFilesX86))
            {
                candidates.Add(Path.Combine(programFilesX86, "Antigravity", "Antigravity.exe"));
            }
            if (!string.IsNullOrEmpty(userProfile))
            {
                candidates.Add(Path.Combine(userProfile, "AppData", "Local", "Programs", "antigravity", "Antigravity.exe"));
            }

            foreach (string candidate in candidates)
            {
                if (File.Exists(candidate)) return candidate;
            }

            string fromReg = FindFromRegistry();
            if (!string.IsNullOrEmpty(fromReg) && File.Exists(fromReg)) return fromReg;

            string selected = null;
            var staThread = new Thread(() =>
            {
                using (var dialog = new OpenFileDialog())
                {
                    dialog.Title = "未在默认位置找到 Antigravity，请选择 Antigravity.exe";
                    dialog.Filter = "Antigravity 主程序 (Antigravity.exe)|Antigravity.exe|可执行文件 (*.exe)|*.exe";
                    if (dialog.ShowDialog() == DialogResult.OK && File.Exists(dialog.FileName))
                    {
                        selected = dialog.FileName;
                    }
                }
            });
            staThread.SetApartmentState(ApartmentState.STA);
            staThread.Start();
            staThread.Join();
            return selected;
        }

        private static string FindFromRegistry()
        {
            RegistryKey[] roots = { Registry.CurrentUser, Registry.LocalMachine };
            string[] uninstallPaths =
            {
                @"Software\Microsoft\Windows\CurrentVersion\Uninstall",
                @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"
            };

            foreach (RegistryKey root in roots)
            {
                try
                {
                    using (RegistryKey appPathKey = root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\App Paths\Antigravity.exe"))
                    {
                        if (appPathKey != null)
                        {
                            string val = appPathKey.GetValue(null) as string;
                            string cleaned = CleanExePath(val);
                            if (!string.IsNullOrEmpty(cleaned) && File.Exists(cleaned)) return cleaned;
                        }
                    }
                }
                catch { }

                foreach (string subPath in uninstallPaths)
                {
                    try
                    {
                        using (RegistryKey uninstall = root.OpenSubKey(subPath))
                        {
                            if (uninstall == null) continue;
                            foreach (string name in uninstall.GetSubKeyNames())
                            {
                                using (RegistryKey item = uninstall.OpenSubKey(name))
                                {
                                    if (item == null) continue;
                                    string displayName = item.GetValue("DisplayName") as string ?? "";
                                    if (displayName.IndexOf("Antigravity", StringComparison.OrdinalIgnoreCase) < 0) continue;

                                    string installLoc = item.GetValue("InstallLocation") as string;
                                    if (!string.IsNullOrEmpty(installLoc))
                                    {
                                        string exe = Path.Combine(installLoc.Trim('"'), "Antigravity.exe");
                                        if (File.Exists(exe)) return exe;
                                    }

                                    string icon = CleanExePath(item.GetValue("DisplayIcon") as string);
                                    if (!string.IsNullOrEmpty(icon) && icon.EndsWith("Antigravity.exe", StringComparison.OrdinalIgnoreCase) && File.Exists(icon))
                                    {
                                        return icon;
                                    }
                                }
                            }
                        }
                    }
                    catch { }
                }
            }
            return null;
        }

        private static string CleanExePath(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            string s = raw.Trim().Trim('"');
            int commaIdx = s.IndexOf(',');
            if (commaIdx > 0) s = s.Substring(0, commaIdx).Trim().Trim('"');
            return s;
        }

        private static bool WaitForProcessExit(string processName, int timeoutMs, CancellationToken token)
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < timeoutMs && !token.IsCancellationRequested)
            {
                if (Process.GetProcessesByName(processName).Length == 0) return true;
                Thread.Sleep(400);
            }
            return Process.GetProcessesByName(processName).Length == 0;
        }

        private static List<Dictionary<string, object>> TryFetchTargets(int port)
        {
            try
            {
                var req = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:" + port + "/json/list");
                req.Method = "GET";
                req.Timeout = 1500;
                req.ReadWriteTimeout = 1500;
                req.Proxy = null;
                using (var resp = (HttpWebResponse)req.GetResponse())
                using (var stream = resp.GetResponseStream())
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                {
                    string body = reader.ReadToEnd();
                    return Json.Deserialize<List<Dictionary<string, object>>>(body);
                }
            }
            catch
            {
                return null;
            }
        }

        private static bool IsLoopbackTarget(string rawUrl)
        {
            if (string.IsNullOrEmpty(rawUrl)) return false;
            if (rawUrl.StartsWith("data:text/html", StringComparison.OrdinalIgnoreCase)) return true;
            Uri uri;
            if (!Uri.TryCreate(rawUrl, UriKind.Absolute, out uri)) return false;
            if (!string.IsNullOrEmpty(uri.UserInfo)) return false;
            return (uri.Scheme == "http" || uri.Scheme == "https") && LoopbackHosts.Contains(uri.Host);
        }

        private static string MatchSwarmHost(string type, string rawUrl)
        {
            if (type != "iframe" || string.IsNullOrEmpty(rawUrl)) return null;
            Uri uri;
            if (!Uri.TryCreate(rawUrl, UriKind.Absolute, out uri)) return null;
            if (uri.Scheme != "plugin" || !string.IsNullOrEmpty(uri.UserInfo) || uri.Port != -1) return null;
            if (!string.IsNullOrEmpty(uri.AbsolutePath) && uri.AbsolutePath != "/") return null;
            if (!string.IsNullOrEmpty(uri.Fragment)) return null;
            string host = uri.Host.ToLowerInvariant();
            return SwarmHostRegex.IsMatch(host) ? host : null;
        }

        private static string WrapSwarmSource(string source, string host)
        {
            return "(() => { if (location.protocol !== 'plugin:' || location.hostname !== " +
                   Json.Serialize(host) +
                   " || (location.pathname !== '/' && location.pathname !== '') || " +
                   "!document.querySelector('[data-testid=\"swarm-tabs\"]') || " +
                   "!document.querySelector('[data-testid=\"swarm-empty-state\"]')) return;\n" +
                   source.Trim() + "\n})()";
        }

        private static bool ValidateWsUrl(string wsUrl, int port)
        {
            if (string.IsNullOrEmpty(wsUrl)) return false;
            Uri uri;
            if (!Uri.TryCreate(wsUrl, UriKind.Absolute, out uri)) return false;
            return uri.Scheme == "ws" &&
                   LoopbackHosts.Contains(uri.Host) &&
                   uri.Port == port &&
                   uri.AbsolutePath.StartsWith("/devtools/page/", StringComparison.Ordinal);
        }

        private static string ReadEmbeddedResource(string name)
        {
            string res = ReadEmbeddedResourceOptional(name);
            if (res == null) throw new FileNotFoundException("缺少内置资源: " + name);
            return res;
        }

        private static string ReadEmbeddedResourceOptional(string name)
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream stream = asm.GetManifestResourceStream(name))
            {
                if (stream == null) return null;
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                {
                    return reader.ReadToEnd();
                }
            }
        }

        private static string GetStr(Dictionary<string, object> dict, string key)
        {
            object val;
            return dict != null && dict.TryGetValue(key, out val) && val != null ? val.ToString() : "";
        }

        private static Dictionary<string, object> GetDict(Dictionary<string, object> dict, string key)
        {
            object val;
            return dict != null && dict.TryGetValue(key, out val) ? val as Dictionary<string, object> : null;
        }
    }
}
