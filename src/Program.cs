using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.WebSockets;
using System.Reflection;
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
            Console.OutputEncoding = Encoding.UTF8;
            Console.Title = "Antigravity 无损中文启动器 (CDP)";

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

            try
            {
                RunAsync(port).GetAwaiter().GetResult();
                return 0;
            }
            catch (Exception ex)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("[错误] " + ex.Message);
                Console.ResetColor();
                Console.WriteLine("按任意键退出...");
                Console.ReadKey(true);
                return 1;
            }
        }

        private static async Task RunAsync(int port)
        {
            string mainOverlay = ReadEmbeddedResource("antigravity-hans-overlay.js");
            string swarmOverlay = ReadEmbeddedResourceOptional("swarm-overlay.js");

            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine("==========================================");
            Console.WriteLine("  Antigravity 无损中文启动器 (CDP 实时汉化)");
            Console.WriteLine("  安全准则: 不修改任何官方文件与数字签名");
            Console.WriteLine("==========================================");
            Console.ResetColor();

            List<Dictionary<string, object>> initialTargets = TryFetchTargets(port);
            if (initialTargets == null)
            {
                string exePath = FindAntigravityExecutable();
                if (string.IsNullOrEmpty(exePath))
                {
                    throw new InvalidOperationException("未找到 Antigravity.exe，请确认本机已安装 Antigravity。");
                }
                Console.WriteLine("[定位] 已识别客户端路径: " + exePath);

                Process[] running = Process.GetProcessesByName("Antigravity");
                if (running.Length > 0)
                {
                    Console.WriteLine("[提示] 检测到 Antigravity 正在运行（未开启调试端口），正在请求安全关闭后重启...");
                    foreach (Process proc in running)
                    {
                        try { proc.CloseMainWindow(); } catch { }
                    }
                    bool exited = WaitForProcessExit("Antigravity", 12000);
                    if (!exited)
                    {
                        throw new InvalidOperationException("等待现有 Antigravity 窗口退出超时，请手动保存并关闭所有 Antigravity 窗口后重试。");
                    }
                }

                Console.WriteLine("[启动] 正在以本地调试模式启动 Antigravity (127.0.0.1:" + port + ")...");
                Process.Start(new ProcessStartInfo
                {
                    FileName = exePath,
                    Arguments = "--remote-debugging-port=" + port,
                    UseShellExecute = false
                });

                bool ready = false;
                for (int i = 0; i < 40; i++)
                {
                    await Task.Delay(500);
                    if (TryFetchTargets(port) != null)
                    {
                        ready = true;
                        break;
                    }
                }
                if (!ready)
                {
                    throw new TimeoutException("等待本地 CDP 调试端口 127.0.0.1:" + port + " 就绪超时。");
                }
            }

            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine("[就绪] 已连接 127.0.0.1:" + port + "，正在守护全界面中文显示。");
            Console.ResetColor();
            Console.WriteLine("[提示] 请保持此窗口开启（可最小化）；关闭 Antigravity 后本程序会自动退出。");

            var injectedIds = new HashSet<string>(StringComparer.Ordinal);
            int missCount = 0;

            while (true)
            {
                List<Dictionary<string, object>> targets = TryFetchTargets(port);
                if (targets != null)
                {
                    missCount = 0;
                    foreach (var target in targets)
                    {
                        string id = GetStr(target, "id");
                        string type = GetStr(target, "type");
                        string url = GetStr(target, "url");
                        string title = GetStr(target, "title");
                        string wsUrl = GetStr(target, "webSocketDebuggerUrl");

                        if ((string.IsNullOrEmpty(type) || type == "page") && IsLoopbackTarget(url))
                        {
                            try
                            {
                                bool didInject = await EnsureInjectedAsync(wsUrl, port, mainOverlay, false);
                                if (didInject && injectedIds.Add(id))
                                {
                                    Console.WriteLine("[汉化] 已注入主界面: " + (string.IsNullOrEmpty(title) ? "Antigravity" : title));
                                }
                            }
                            catch { }
                        }
                        else if (!string.IsNullOrEmpty(swarmOverlay))
                        {
                            string swarmHost = MatchSwarmHost(type, url);
                            if (swarmHost != null)
                            {
                                try
                                {
                                    string wrapped = WrapSwarmSource(swarmOverlay, swarmHost);
                                    bool didInject = await EnsureInjectedAsync(wsUrl, port, wrapped, true);
                                    if (didInject && injectedIds.Add(id))
                                    {
                                        Console.WriteLine("[汉化] 已注入 Swarm 面板: " + swarmHost);
                                    }
                                }
                                catch { }
                            }
                        }
                    }
                }
                else
                {
                    missCount++;
                    if (missCount >= 4 && Process.GetProcessesByName("Antigravity").Length == 0)
                    {
                        Console.WriteLine("[退出] 检测到 Antigravity 已关闭，汉化守护结束。");
                        break;
                    }
                }

                await Task.Delay(1500);
            }
        }

        /// <summary>
        /// Dynamically locates Antigravity.exe across running processes, environment paths, registry, and user selection.
        /// </summary>
        private static string FindAntigravityExecutable()
        {
            // 1. Check currently running Antigravity process
            foreach (Process proc in Process.GetProcessesByName("Antigravity"))
            {
                try
                {
                    string path = proc.MainModule != null ? proc.MainModule.FileName : null;
                    if (!string.IsNullOrEmpty(path) && File.Exists(path)) return path;
                }
                catch { }
            }

            // 2. Check dynamic environment-based install paths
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

            // 3. Check Windows Registry (App Paths & Uninstall keys)
            string fromReg = FindFromRegistry();
            if (!string.IsNullOrEmpty(fromReg) && File.Exists(fromReg)) return fromReg;

            // 4. Fallback: ask user via standard Windows file picker
            Console.WriteLine("[提示] 未在默认目录找到 Antigravity.exe，请在弹窗中手动选择 Antigravity.exe...");
            using (var dialog = new OpenFileDialog())
            {
                dialog.Title = "请选择 Antigravity.exe";
                dialog.Filter = "Antigravity 主程序 (Antigravity.exe)|Antigravity.exe|可执行文件 (*.exe)|*.exe";
                if (dialog.ShowDialog() == DialogResult.OK && File.Exists(dialog.FileName))
                {
                    return dialog.FileName;
                }
            }

            return null;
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

        private static bool WaitForProcessExit(string processName, int timeoutMs)
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < timeoutMs)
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
                    var list = Json.Deserialize<List<Dictionary<string, object>>>(body);
                    return list;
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

        private static async Task<bool> EnsureInjectedAsync(string wsUrl, int port, string source, bool isSwarm)
        {
            if (!ValidateWsUrl(wsUrl, port)) return false;

            using (var ws = new ClientWebSocket())
            using (var cts = new CancellationTokenSource(8000))
            {
                await ws.ConnectAsync(new Uri(wsUrl), cts.Token);
                int id = 1;

                var check = await CdpSendAsync(ws, id++, "Runtime.evaluate", new Dictionary<string, object>
                {
                    { "expression", "window.__antigravityZhPatchInstalled === true && window.__observedDocument === document" },
                    { "returnByValue", true }
                }, cts.Token);

                var innerResult = GetDict(check, "result");
                if (innerResult != null && innerResult.ContainsKey("value") && Equals(innerResult["value"], true))
                {
                    await CloseSafeAsync(ws);
                    return false;
                }

                if (!isSwarm)
                {
                    await CdpSendAsync(ws, id++, "Page.enable", new Dictionary<string, object>(), cts.Token);
                    await CdpSendAsync(ws, id++, "Page.addScriptToEvaluateOnNewDocument", new Dictionary<string, object>
                    {
                        { "source", source }
                    }, cts.Token);
                }

                await CdpSendAsync(ws, id++, "Runtime.evaluate", new Dictionary<string, object>
                {
                    { "expression", source },
                    { "awaitPromise", false },
                    { "returnByValue", false }
                }, cts.Token);

                await CloseSafeAsync(ws);
                return true;
            }
        }

        private static async Task<Dictionary<string, object>> CdpSendAsync(
            ClientWebSocket ws, int id, string method, Dictionary<string, object> parameters, CancellationToken token)
        {
            string payload = Json.Serialize(new Dictionary<string, object>
            {
                { "id", id },
                { "method", method },
                { "params", parameters }
            });
            byte[] bytes = Encoding.UTF8.GetBytes(payload);
            await ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, token);

            var buffer = new byte[65536];
            while (true)
            {
                using (var ms = new MemoryStream())
                {
                    WebSocketReceiveResult result;
                    do
                    {
                        result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), token);
                        if (result.MessageType == WebSocketMessageType.Close)
                        {
                            throw new IOException("CDP WebSocket closed.");
                        }
                        ms.Write(buffer, 0, result.Count);
                    } while (!result.EndOfMessage);

                    string text = Encoding.UTF8.GetString(ms.ToArray());
                    var msg = Json.Deserialize<Dictionary<string, object>>(text);
                    if (msg == null || !msg.ContainsKey("id")) continue;
                    int msgId = Convert.ToInt32(msg["id"]);
                    if (msgId != id) continue;

                    if (msg.ContainsKey("error"))
                    {
                        throw new InvalidOperationException("CDP error: " + Json.Serialize(msg["error"]));
                    }
                    return GetDict(msg, "result") ?? new Dictionary<string, object>();
                }
            }
        }

        private static async Task CloseSafeAsync(ClientWebSocket ws)
        {
            try
            {
                if (ws.State == WebSocketState.Open)
                {
                    await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "done", CancellationToken.None);
                }
            }
            catch { }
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
