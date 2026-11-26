using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.WebSockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Automation;
using Microsoft.Win32;
using System.Windows.Threading;

namespace AgyDock
{
    // Polls the state of the Antigravity desktop app: whether it has a window open,
    // whether that window is the one in front, whether some other app is
    // fullscreen, and whether a voice conversation is running (and muted).
    // Also provides a direct Chrome DevTools Protocol (CDP) bridge to Antigravity
    // for switching conversations and starting new chats instantaneously.
    class AgyWatcher
    {
        const string MicStore = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone";

        internal const string MicOnButton = "Turn off microphone", MicOffButton = "Turn on microphone";

        public event Action Changed;
        public bool AgyOpen { get; private set; }
        public bool AgyInFront { get; private set; }
        public bool FullscreenApp { get; private set; }
        public bool InVoice { get; private set; }
        public bool MicMuted { get; private set; }
        public bool AgyMinimized { get; private set; }

        // True while the session Antigravity is showing is mid-turn: its input box then has a
        // Stop button. This works for any session, including ones the hooks don't report.
        public bool Working { get; private set; }
        public DateTime WorkingSince { get; private set; }

        // Name of the session Antigravity was showing the last time we could read it.
        public string SessionTitle { get; private set; }

        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        HashSet<uint> appPids = new HashSet<uint>();
        DateTime pidsRefreshed = DateTime.MinValue;
        IntPtr appWindow;

        // Written by the UI Automation thread, read by Poll.
        volatile bool probeVoice, probeMuted, probeWorking, probeInFront;
        volatile IntPtr probeWindow;
        volatile string probeTitle;

        public void Start()
        {
            timer.Tick += (s, e) => Poll();
            timer.Start();
            new Thread(ProbeVoiceLoop) { IsBackground = true }.Start();
            Poll();
        }

        // UI Automation lookups can take tens of milliseconds, so they run on their
        // own thread instead of the UI timer.
        void ProbeVoiceLoop()
        {
            var cond = new OrCondition(
                new PropertyCondition(AutomationElement.NameProperty, MicOnButton),
                new PropertyCondition(AutomationElement.NameProperty, MicOffButton),
                new PropertyCondition(AutomationElement.NameProperty, "End Voice mode"),
                new PropertyCondition(AutomationElement.NameProperty, "End Live chat"));
            var buttons = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button);
            var stopButton = new OrCondition(
                new AndCondition(buttons, new PropertyCondition(AutomationElement.NameProperty, "Stop")),
                new AndCondition(buttons, new PropertyCondition(AutomationElement.NameProperty, "Stop execution")));
            int round = 0;
            while (true)
            {
                bool voice = false, muted = false, working = false;
                try
                {
                    IntPtr h = probeWindow;
                    if (h != IntPtr.Zero)
                    {
                        var win = AutomationElement.FromHandle(h);
                        var el = win.FindFirst(TreeScope.Descendants, cond);
                        if (el != null) { voice = true; muted = el.Current.Name == MicOffButton; }

                        if (!voice) working = win.FindFirst(TreeScope.Descendants, stopButton) != null;

                        if (round++ % 3 == 0)
                        {
                            string t = TitleFromWindow(h);
                            if (string.IsNullOrEmpty(t))
                            {
                                foreach (AutomationElement b in win.FindAll(TreeScope.Descendants, buttons))
                                {
                                    string n = b.Current.Name;
                                    if (n != null && n.EndsWith(RenameSuffix, StringComparison.Ordinal))
                                    {
                                        t = n.Substring(0, n.Length - RenameSuffix.Length);
                                        break;
                                    }
                                }
                            }
                            if (!string.IsNullOrEmpty(t)) probeTitle = t;
                        }
                    }
                }
                catch { }
                probeVoice = voice;
                probeMuted = muted;
                probeWorking = working;
                Thread.Sleep(probeInFront ? 1500 : 700);
            }
        }

        internal static string TitleFromWindow(IntPtr hwnd)
        {
            try
            {
                var sb = new StringBuilder(512);
                if (GetWindowText(hwnd, sb, sb.Capacity) <= 0) return null;
                return ParseWindowTitle(sb.ToString());
            }
            catch { return null; }
        }

        // Antigravity titles look like "<Chat Title> - <Project> - Antigravity" or "<Chat Title> - Antigravity".
        internal static string ParseWindowTitle(string full)
        {
            if (string.IsNullOrWhiteSpace(full)) return null;
            string s = full.Trim();
            const string suffix = " - Antigravity";
            if (s.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                s = s.Substring(0, s.Length - suffix.Length).Trim();
            else if (s.Equals("Antigravity", StringComparison.OrdinalIgnoreCase))
                return null;
            int sep = s.IndexOf(" - ", StringComparison.Ordinal);
            if (sep > 0) s = s.Substring(0, sep).Trim();
            return s.Length == 0 || s.Equals("Antigravity", StringComparison.OrdinalIgnoreCase) ? null : s;
        }

        const string RenameSuffix = ", rename session";

        public void EndVoice()
        {
            IntPtr h = appWindow;
            if (h == IntPtr.Zero) return;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    var win = AutomationElement.FromHandle(h);
                    var mic = new OrCondition(
                        new PropertyCondition(AutomationElement.NameProperty, MicOnButton),
                        new PropertyCondition(AutomationElement.NameProperty, MicOffButton),
                        new PropertyCondition(AutomationElement.NameProperty, "End Voice mode"),
                        new PropertyCondition(AutomationElement.NameProperty, "End Live chat"));
                    string[] names = { "End Voice mode", "End Live chat", "End voice mode", "End voice", "End conversation", "End call", "Hang up", "Exit voice mode", "Cancel", "Stop" };

                    foreach (string name in names)
                    {
                        var el = win.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.NameProperty, name));
                        object pattern;
                        if (el == null || !el.TryGetCurrentPattern(InvokePattern.Pattern, out pattern)) continue;
                        ((InvokePattern)pattern).Invoke();
                        Thread.Sleep(1200);
                        if (win.FindFirst(TreeScope.Descendants, mic) == null) { probeVoice = false; return; }
                    }
                    LogVoiceControls(win, mic);
                }
                catch { }
            });
        }

        static void LogVoiceControls(AutomationElement win, Condition mic)
        {
            if (!Log.Verbose) { Log.Write("Could not end voice. Set AGYDOCK_DEBUG=1 to record the controls near the mic toggle."); return; }
            try
            {
                var toggle = win.FindFirst(TreeScope.Descendants, mic);
                if (toggle == null) return;
                var walker = TreeWalker.ControlViewWalker;
                var scope = toggle;
                for (int i = 0; i < 3 && walker.GetParent(scope) != null; i++) scope = walker.GetParent(scope);

                var sb = new StringBuilder("Could not end voice. Controls near the mic toggle:");
                foreach (AutomationElement e in scope.FindAll(TreeScope.Descendants, Condition.TrueCondition))
                    if (!string.IsNullOrEmpty(e.Current.Name) && e.Current.Name.Length < 60)
                        sb.Append(" | [" + e.Current.ControlType.ProgrammaticName + "] " + e.Current.Name);
                Log.Write(sb.ToString());
            }
            catch { }
        }

        public void ToggleMute()
        {
            IntPtr h = appWindow;
            if (h == IntPtr.Zero) return;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    var cond = new OrCondition(
                        new PropertyCondition(AutomationElement.NameProperty, MicOnButton),
                        new PropertyCondition(AutomationElement.NameProperty, MicOffButton));
                    var el = AutomationElement.FromHandle(h).FindFirst(TreeScope.Descendants, cond);
                    object pattern;
                    if (el != null && el.TryGetCurrentPattern(InvokePattern.Pattern, out pattern))
                    {
                        ((InvokePattern)pattern).Invoke();
                        probeMuted = !probeMuted;
                    }
                }
                catch { }
            });
        }

        void Poll()
        {
            if ((DateTime.Now - pidsRefreshed).TotalSeconds > 3)
            {
                var pids = new HashSet<uint>();
                foreach (var name in new[] { "Antigravity", "antigravity", "agy" })
                {
                    try { foreach (var p in Process.GetProcessesByName(name)) pids.Add((uint)p.Id); } catch { }
                }
                appPids = pids;
                pidsRefreshed = DateTime.Now;
            }

            IntPtr open = IntPtr.Zero, minimized = IntPtr.Zero;
            EnumWindows((h, l) =>
            {
                if (!IsWindowVisible(h) || GetWindow(h, GW_OWNER) != IntPtr.Zero || GetWindowTextLength(h) == 0) return true;
                uint pid;
                GetWindowThreadProcessId(h, out pid);
                if (!appPids.Contains(pid)) return true;
                if (IsIconic(h)) { if (minimized == IntPtr.Zero) minimized = h; }
                else if (open == IntPtr.Zero) open = h;
                return true;
            }, IntPtr.Zero);

            IntPtr fg = GetForegroundWindow();
            uint fgPid;
            GetWindowThreadProcessId(fg, out fgPid);

            bool isOpen = open != IntPtr.Zero || minimized != IntPtr.Zero;
            bool inFront = isOpen && appPids.Contains(fgPid) && !IsIconic(fg);
            bool fullscreen = !inFront && IsFullscreen(fg);
            if (isOpen) appWindow = open != IntPtr.Zero ? open : minimized;
            probeWindow = isOpen ? appWindow : IntPtr.Zero;
            probeInFront = inFront;
            bool voice = isOpen && (probeVoice || MicInUse());
            bool muted = voice && probeMuted;
            bool isMinimized = isOpen && open == IntPtr.Zero;
            string title = probeTitle ?? SessionTitle;
            bool working = isOpen && !voice && probeWorking;

            if (isOpen != AgyOpen || inFront != AgyInFront || fullscreen != FullscreenApp || voice != InVoice
                || muted != MicMuted || isMinimized != AgyMinimized || title != SessionTitle || working != Working)
            {
                if (working && !Working) WorkingSince = DateTime.Now;
                Working = working;
                AgyOpen = isOpen;
                AgyInFront = inFront;
                FullscreenApp = fullscreen;
                InVoice = voice;
                MicMuted = muted;
                AgyMinimized = isMinimized;
                SessionTitle = title;
                if (Changed != null) Changed();
            }
        }

        public void RestoreAgy()
        {
            if (appWindow == IntPtr.Zero || !Native.IsWindow(appWindow))
            {
                appWindow = Native.FindAgyWindow();
            }
            if (appWindow == IntPtr.Zero)
            {
                VoiceLauncher.OpenLink("antigravity://open");
                return;
            }
            Native.ForceForeground(appWindow);
        }

        // ---- Antigravity Chrome DevTools Protocol (CDP) bridge ----------------

        static string FindCdpWebSocketUrl()
        {
            try
            {
                string portFile = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "Antigravity", "DevToolsActivePort");
                if (!File.Exists(portFile)) return null;
                string[] lines = File.ReadAllLines(portFile);
                if (lines.Length == 0) return null;
                int port;
                if (!int.TryParse(lines[0].Trim(), out port) || port <= 0) return null;

                var req = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:" + port + "/json");
                req.Timeout = 1000;
                req.ReadWriteTimeout = 1000;
                using (var resp = req.GetResponse())
                using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    string json = sr.ReadToEnd();
                    var list = new JavaScriptSerializer().DeserializeObject(json) as IEnumerable;
                    if (list == null) return null;
                    string fallback = null;
                    foreach (object item in list)
                    {
                        var d = item as IDictionary<string, object>;
                        if (d == null) continue;
                        string type = d.ContainsKey("type") && d["type"] != null ? d["type"].ToString() : "";
                        string url = d.ContainsKey("url") && d["url"] != null ? d["url"].ToString() : "";
                        string ws = d.ContainsKey("webSocketDebuggerUrl") && d["webSocketDebuggerUrl"] != null ? d["webSocketDebuggerUrl"].ToString() : "";
                        if (type != "page" || string.IsNullOrEmpty(ws)) continue;
                        if (url.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) continue;
                        if (url.StartsWith("https://127.0.0.1:", StringComparison.OrdinalIgnoreCase) ||
                            url.StartsWith("http://127.0.0.1:", StringComparison.OrdinalIgnoreCase))
                            return ws;
                        if (fallback == null) fallback = ws;
                    }
                    return fallback;
                }
            }
            catch { return null; }
        }

        public static string EvalInAntigravity(string expression, bool awaitPromise = false)
        {
            try
            {
                string wsUrl = FindCdpWebSocketUrl();
                if (string.IsNullOrEmpty(wsUrl)) return null;
                using (var ws = new ClientWebSocket())
                using (var cts = new CancellationTokenSource(3000))
                {
                    ws.ConnectAsync(new Uri(wsUrl), cts.Token).Wait();
                    var payload = new Dictionary<string, object>
                    {
                        { "id", 1 },
                        { "method", "Runtime.evaluate" },
                        { "params", new Dictionary<string, object>
                            {
                                { "expression", expression },
                                { "returnByValue", true },
                                { "awaitPromise", awaitPromise },
                            }
                        }
                    };
                    byte[] sendBytes = Encoding.UTF8.GetBytes(Json.Write(payload));
                    ws.SendAsync(new ArraySegment<byte>(sendBytes), WebSocketMessageType.Text, true, cts.Token).Wait();

                    byte[] recvBuf = new byte[65536];
                    var sb = new StringBuilder();
                    WebSocketReceiveResult res;
                    do
                    {
                        res = ws.ReceiveAsync(new ArraySegment<byte>(recvBuf), cts.Token).Result;
                        sb.Append(Encoding.UTF8.GetString(recvBuf, 0, res.Count));
                    } while (!res.EndOfMessage);

                    var reply = Json.ParseObject(sb.ToString());
                    var resultObj = Json.Obj(Json.Obj(reply, "result"), "result");
                    return Json.Str(resultObj, "value");
                }
            }
            catch (Exception e)
            {
                Log.Write("CDP eval: " + e.Message);
                return null;
            }
        }

        // Navigates Antigravity directly to a specific conversation by ID (or sidebar title).
        public static bool OpenConversationInAntigravity(string id, string title)
        {
            if (string.IsNullOrEmpty(id) && !string.IsNullOrEmpty(title))
            {
                var match = FindConversation(title);
                if (match != null && !string.IsNullOrEmpty(match.Id)) id = match.Id;
            }

            string safeId = Json.Escape(id ?? "");
            string safeTitle = Json.Escape(title ?? "");
            string js = "(function(id, title) {" +
                "if (id && window.__TSR_ROUTER__ && window.__TSR_ROUTER__.navigate) {" +
                "  try { window.__TSR_ROUTER__.navigate({ to: '/c/$cascadeId', params: { cascadeId: id } }); return 'navigated'; } catch(e) {}" +
                "}" +
                "var links = Array.from(document.querySelectorAll('a[href]'));" +
                "var link = id ? links.find(function(a) {" +
                "  var h = a.getAttribute('href') || '';" +
                "  return h === '/c/' + id || h.indexOf('/c/' + id + '?') === 0 || h.indexOf('/c/' + id) >= 0;" +
                "}) : null;" +
                "if (!link && title) {" +
                "  var t = title.trim().toLowerCase();" +
                "  link = links.find(function(a) {" +
                "    var l = (a.getAttribute('aria-label') || a.innerText || '').trim().toLowerCase();" +
                "    return l === t || l.indexOf(t) >= 0;" +
                "  });" +
                "}" +
                "if (link) { link.click(); return 'clicked'; }" +
                "return '';" +
                "})(" + safeId + ", " + safeTitle + ")";
            string r = EvalInAntigravity(js, false);
            if (!string.IsNullOrEmpty(r)) return true;
            if (!string.IsNullOrEmpty(title))
            {
                IntPtr h = Native.FindAgyWindow();
                if (h != IntPtr.Zero) return PromptSender.ClickNamedControl(AutomationElement.FromHandle(h), title);
            }
            return false;
        }

        // Types text directly into Antigravity's prompt box via DOM/CDP and optionally submits it.
        // If submit is false, it puts the text in the prompt box WITHOUT sending (user can review it).
        // Falls back to UI Automation if CDP is unavailable (e.g. Antigravity started without --remote-debugging-port).
        public static bool TypeInAntigravity(string text, bool submit, bool focusOnly = false)
        {
            string safeText = Json.Escape(text ?? "");
            string js = "(function(text, submit, focusOnly) {" +
                "return new Promise(function(resolve) {" +
                "  var ed = document.querySelector('[data-lexical-editor]');" +
                "  if (!ed) { resolve(''); return; }" +
                "  ed.focus();" +
                "  if (focusOnly) { resolve('focused'); return; }" +
                "  if (text !== null && text !== undefined) {" +
                "    document.execCommand('selectAll', false, null);" +
                "    document.execCommand('insertText', false, text);" +
                "  }" +
                "  if (submit && text) {" +
                "    setTimeout(function() {" +
                "      var btn = document.querySelector('button[aria-label*=\"Send message\"]') || document.querySelector('button[aria-label*=\"Send\"]');" +
                "      if (btn) { btn.click(); resolve('clicked_send'); return; }" +
                "      ed.focus();" +
                "      ed.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', code: 'Enter', keyCode: 13, which: 13, bubbles: true, cancelable: true }));" +
                "      resolve('submitted');" +
                "    }, 90);" +
                "  } else {" +
                "    resolve('typed');" +
                "  }" +
                "});" +
                "})(" + safeText + ", " + (submit ? "true" : "false") + ", " + (focusOnly ? "true" : "false") + ")";
            string r = EvalInAntigravity(js, true);
            if (!string.IsNullOrEmpty(r)) return true;
            return PromptSender.TypeViaUiAutomation(text, submit, focusOnly, false, null);
        }

        public class ConversationMatch
        {
            public string Id;
            public string Title;
            public string Cwd;
            public string Project;
        }

        // Searches conversation_summaries.db for the best matching conversation ID, title, or project.
        public static ConversationMatch FindConversation(string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return null;
            query = query.Trim();
            string agyDb = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".gemini", "antigravity", "conversation_summaries.db");
            if (!File.Exists(agyDb)) return null;

            IntPtr db;
            byte[] pathBytes = Encoding.UTF8.GetBytes(agyDb + "\0");
            if (SessionScanner.SqliteNative.Open(pathBytes, out db, SessionScanner.SqliteNative.SQLITE_OPEN_READONLY, IntPtr.Zero) != SessionScanner.SqliteNative.SQLITE_OK)
                return null;

            try
            {
                string sql = "SELECT conversation_id, title, workspace_uris FROM conversation_summaries WHERE killed = 0 ORDER BY last_modified_time DESC LIMIT 100;\0";
                byte[] sqlBytes = Encoding.UTF8.GetBytes(sql);
                IntPtr stmt;
                if (SessionScanner.SqliteNative.Prepare(db, sqlBytes, sqlBytes.Length, out stmt, IntPtr.Zero) != SessionScanner.SqliteNative.SQLITE_OK)
                    return null;

                try
                {
                    ConversationMatch exactTitle = null, exactProject = null, partialTitle = null, partialAny = null;
                    string qLower = query.ToLowerInvariant();

                    while (SessionScanner.SqliteNative.Step(stmt) == SessionScanner.SqliteNative.SQLITE_ROW)
                    {
                        string id = SessionScanner.SqliteNative.Utf8String(SessionScanner.SqliteNative.ColumnText(stmt, 0));
                        string title = SessionScanner.SqliteNative.Utf8String(SessionScanner.SqliteNative.ColumnText(stmt, 1)) ?? "";
                        string urisJson = SessionScanner.SqliteNative.Utf8String(SessionScanner.SqliteNative.ColumnText(stmt, 2)) ?? "";
                        string cwd = SessionScanner.CwdFromWorkspaceUris(urisJson);
                        string project = SessionBrief.Project(cwd);

                        var match = new ConversationMatch { Id = id, Title = title, Cwd = cwd, Project = project };

                        if (id.Equals(query, StringComparison.OrdinalIgnoreCase)) return match;

                        string tLower = title.ToLowerInvariant();
                        string pLower = project.ToLowerInvariant();

                        if (tLower == qLower) { if (exactTitle == null) exactTitle = match; }
                        else if (pLower == qLower) { if (exactProject == null) exactProject = match; }
                        else if (tLower.Contains(qLower)) { if (partialTitle == null) partialTitle = match; }
                        else if (pLower.Contains(qLower) || urisJson.ToLowerInvariant().Contains(qLower)) { if (partialAny == null) partialAny = match; }
                    }

                    return exactTitle ?? exactProject ?? partialTitle ?? partialAny;
                }
                finally
                {
                    SessionScanner.SqliteNative.Finalize(stmt);
                }
            }
            finally
            {
                SessionScanner.SqliteNative.Close(db);
            }
        }

        // Opens a new conversation in Antigravity, optionally inserts a prompt into the Lexical editor, and submits it.
        public static bool StartNewChatInAntigravity(string prompt, bool submit, bool newChat = true)
        {
            IntPtr hwnd = Native.FindAgyWindow();
            if (hwnd == IntPtr.Zero)
            {
                VoiceLauncher.OpenLink("antigravity://open");
                hwnd = VoiceLauncher.WaitForAgyWindow(12000);
            }
            if (hwnd != IntPtr.Zero) Native.ForceForeground(hwnd);

            string safePrompt = Json.Escape(prompt ?? "");
            string js = "(function(text, submit, goHome) {" +
                "return new Promise(function(resolve) {" +
                "  if (goHome) {" +
                "    var home = document.querySelector('a[href=\"/\"]');" +
                "    if (home) home.click();" +
                "    else if (window.__TSR_ROUTER__ && window.__TSR_ROUTER__.navigate) window.__TSR_ROUTER__.navigate({ to: '/' });" +
                "  }" +
                "  setTimeout(function() {" +
                "    var ed = document.querySelector('[data-lexical-editor]');" +
                "    if (!ed) { resolve(''); return; }" +
                "    ed.focus();" +
                "    if (text) {" +
                "      document.execCommand('selectAll', false, null);" +
                "      document.execCommand('insertText', false, text);" +
                "    }" +
                "    if (submit && text) {" +
                "      setTimeout(function() {" +
                "        ed.focus();" +
                "        ed.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', code: 'Enter', keyCode: 13, which: 13, bubbles: true, cancelable: true }));" +
                "        resolve('submitted');" +
                "      }, 90);" +
                "    } else {" +
                "      resolve('focused');" +
                "    }" +
                "  }, goHome ? 180 : 40);" +
                "});" +
                "})(" + safePrompt + ", " + (submit ? "true" : "false") + ", " + (newChat ? "true" : "false") + ")";
            string r = EvalInAntigravity(js, true);
            if (!string.IsNullOrEmpty(r)) return true;
            return PromptSender.TypeViaUiAutomation(prompt, submit, string.IsNullOrEmpty(prompt), newChat);
        }

        // A window that covers its whole monitor (games, videos, presentations),
        // ignoring the desktop itself.
        static bool IsFullscreen(IntPtr h)
        {
            if (h == IntPtr.Zero) return false;
            var cls = new StringBuilder(64);
            GetClassName(h, cls, cls.Capacity);
            string c = cls.ToString();
            if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd") return false;

            RECT r;
            if (!GetWindowRect(h, out r)) return false;
            var mi = new MONITORINFO { cbSize = Marshal.SizeOf(typeof(MONITORINFO)) };
            if (!GetMonitorInfo(MonitorFromWindow(h, 2), ref mi)) return false;
            return r.Left <= mi.rcMonitor.Left && r.Top <= mi.rcMonitor.Top
                && r.Right >= mi.rcMonitor.Right && r.Bottom >= mi.rcMonitor.Bottom;
        }

        static bool MicInUse()
        {
            try
            {
                using (var store = Registry.CurrentUser.OpenSubKey(MicStore))
                {
                    if (store == null) return false;
                    foreach (var name in store.GetSubKeyNames())
                        if (name.StartsWith("Antigravity_", StringComparison.OrdinalIgnoreCase) && Active(store, name)) return true;

                    using (var unpackaged = store.OpenSubKey("NonPackaged"))
                        if (unpackaged != null)
                            foreach (var name in unpackaged.GetSubKeyNames())
                                if (name.IndexOf("antigravity.exe", StringComparison.OrdinalIgnoreCase) >= 0 && Active(unpackaged, name)) return true;
                }
            }
            catch { }
            return false;
        }

        static bool Active(RegistryKey parent, string name)
        {
            using (var key = parent.OpenSubKey(name))
            {
                if (key == null) return false;
                object start = key.GetValue("LastUsedTimeStart"), stop = key.GetValue("LastUsedTimeStop");
                return start != null && stop != null && Convert.ToInt64(start) != 0 && Convert.ToInt64(stop) == 0;
            }
        }

        [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] struct MONITORINFO { public int cbSize; public RECT rcMonitor, rcWork; public uint dwFlags; }

        const uint GW_OWNER = 4;
        const int SW_RESTORE = 9;
        delegate bool EnumWindowsProc(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowsProc fn, IntPtr l);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint cmd);
        [DllImport("user32.dll")] static extern int GetWindowTextLength(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
        [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFO mi);
    }
}
