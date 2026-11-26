using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Windows.Threading;

namespace AgyDock
{
    // The local channel between Antigravity's lifecycle hooks (and later launches of the exe) and the
    // running notch.
    //
    // A named pipe that only the current Windows user can open (network clients are refused
    // outright). Each connection sends two length-prefixed UTF-8 frames: a kind, then a body.
    //   "hook"       a hook event; the hook process exits right away
    //   "hook-wait"  a PreToolUse / PermissionRequest; the hook process waits for one reply frame,
    //                which it prints to stdout (allow / deny / {}), or "{}" for no decision
    //   "cmd"        "settings" or "quit", from a second launch of the exe
    class HookServer
    {
        public const string MutexName = "Local\\AgyDock";
        public static readonly string PipeName = "AgyDock-" + WindowsIdentity.GetCurrent().User.Value;
        const int MaxFrame = 8 * 1024 * 1024;

        // Antigravity standard decision outputs
        public const string Allow = "{\"decision\":\"allow\"}";
        public const string Deny = "{\"decision\":\"deny\",\"reason\":\"Denied from AgyDock.\"}";
        public const string NoDecision = "{}";
        public const string PreAllow = "{\"decision\":\"allow\"}";
        public const string PreDeny = "{\"decision\":\"deny\",\"reason\":\"Denied from AgyDock.\"}";

        // Legacy Antigravity outputs for backwards compatibility
        public const string LegacyAllow = "{\"hookSpecificOutput\":{\"hookEventName\":\"PermissionRequest\",\"decision\":{\"behavior\":\"allow\"}}}";
        public const string LegacyDeny = "{\"hookSpecificOutput\":{\"hookEventName\":\"PermissionRequest\",\"decision\":{\"behavior\":\"deny\",\"message\":\"Denied from AgyDock.\"}}}";
        public const string LegacyPreAllow = "{\"hookSpecificOutput\":{\"hookEventName\":\"PreToolUse\",\"permissionDecision\":\"allow\",\"permissionDecisionReason\":\"Allowed from AgyDock.\"}}";
        public const string LegacyPreDeny = "{\"hookSpecificOutput\":{\"hookEventName\":\"PreToolUse\",\"permissionDecision\":\"deny\",\"permissionDecisionReason\":\"Denied from AgyDock.\"}}";

        // Raised on the UI thread. Pending is set for a request that is waiting for an answer.
        public event Action<Dictionary<string, object>, Pending> HookReceived;
        public event Action<string> CommandReceived;
        public event Action<Pending> PendingGone;

        Dispatcher ui;

        public class Pending
        {
            static int nextId;
            public readonly int Id = Interlocked.Increment(ref nextId);
            public string SessionId, Tool, Detail, FullDetail, Cwd;
            public string AllowReply = Allow, DenyReply = Deny;
            public Action<bool> Decided; // a request of the notch's own, with no hook waiting
            public DateTime At = DateTime.Now;
            internal NamedPipeServerStream Pipe;
            int settled;

            public bool Settled { get { return settled != 0; } }

            // Sends the answer back to the waiting hook. Only the first call counts.
            public void Respond(string json)
            {
                if (Interlocked.Exchange(ref settled, 1) == 1) return;
                var pipe = Pipe;
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    try { WriteFrame(pipe, json); pipe.Flush(); pipe.WaitForPipeDrain(); }
                    catch { }
                    finally { try { pipe.Dispose(); } catch { } }
                });
            }

            internal bool MarkGone() { return Interlocked.Exchange(ref settled, 1) == 0; }
        }

        public static bool IsRunning()
        {
            Mutex m;
            if (Mutex.TryOpenExisting(MutexName, out m)) { m.Dispose(); return true; }
            if (Mutex.TryOpenExisting("Local\\AgyDock", out m)) { m.Dispose(); return true; }
            return false;
        }

        public void Start(Dispatcher dispatcher)
        {
            ui = dispatcher;
            new Thread(AcceptLoop) { IsBackground = true, Name = "hook pipe" }.Start();
        }

        static PipeSecurity Security()
        {
            var ps = new PipeSecurity();
            ps.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User, PipeAccessRights.FullControl, AccessControlType.Allow));
            ps.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid, null), PipeAccessRights.FullControl, AccessControlType.Deny));
            return ps;
        }

        void AcceptLoop()
        {
            var security = Security();
            while (true)
            {
                NamedPipeServerStream pipe = null;
                try
                {
                    pipe = new NamedPipeServerStream(PipeName, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances,
                        PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 64 * 1024, 64 * 1024, security);
                    pipe.WaitForConnection();
                    var conn = pipe;
                    pipe = null;
                    ThreadPool.QueueUserWorkItem(_ => Serve(conn));
                }
                catch (Exception e)
                {
                    if (pipe != null) pipe.Dispose();
                    Log.Write("Hook pipe: " + e.Message);
                    Thread.Sleep(1000);
                }
            }
        }

        void Serve(NamedPipeServerStream pipe)
        {
            bool keepOpen = false;
            try
            {
                string kind = ReadFrame(pipe);
                string body = ReadFrame(pipe);
                if (kind == null || body == null) return;

                if (kind == "cmd")
                {
                    ui.BeginInvoke(new Action(() => { if (CommandReceived != null) CommandReceived(body); }));
                    return;
                }
                if (kind != "hook" && kind != "hook-wait") return;

                Dictionary<string, object> d;
                try { d = Json.ParseObject(body); } catch { d = null; }
                if (d == null) { if (kind == "hook-wait") WriteFrame(pipe, NoDecision); return; }

                // Normalize Antigravity fields to standard properties
                string eventName = Json.Str(d, "hookEventName");
                if (string.IsNullOrEmpty(eventName)) eventName = Json.Str(d, "hook_event_name");

                string sessionId = Json.Str(d, "conversationId");
                if (string.IsNullOrEmpty(sessionId)) sessionId = Json.Str(d, "session_id");
                if (string.IsNullOrEmpty(sessionId)) sessionId = "default";
                d["session_id"] = sessionId;
                d["conversationId"] = sessionId;

                string cwd = "";
                var paths = d.ContainsKey("workspacePaths") ? d["workspacePaths"] as System.Collections.IList : null;
                if (paths != null && paths.Count > 0 && paths[0] is string) cwd = (string)paths[0];
                if (string.IsNullOrEmpty(cwd)) cwd = Json.Str(d, "cwd");
                d["cwd"] = cwd;

                string toolName = "";
                Dictionary<string, object> toolInput = null;
                var toolCall = Json.Obj(d, "toolCall");
                if (toolCall != null)
                {
                    toolName = Json.Str(toolCall, "name");
                    toolInput = Json.Obj(toolCall, "args");
                }
                if (string.IsNullOrEmpty(toolName)) toolName = Json.Str(d, "tool_name");
                if (toolInput == null) toolInput = Json.Obj(d, "tool_input");

                d["tool_name"] = toolName;
                if (toolInput != null) d["tool_input"] = toolInput;
                if (!string.IsNullOrEmpty(eventName))
                {
                    d["hook_event_name"] = eventName;
                    d["hookEventName"] = eventName;
                }

                Pending pending = null;
                if (kind == "hook-wait")
                {
                    bool isLegacy = body.IndexOf("\"PermissionRequest\"", StringComparison.Ordinal) >= 0 ||
                                    body.IndexOf("\"hookSpecificOutput\"", StringComparison.Ordinal) >= 0;
                    pending = new Pending
                    {
                        Pipe = pipe,
                        SessionId = sessionId,
                        Tool = toolName,
                        Cwd = cwd,
                        AllowReply = isLegacy ? LegacyAllow : Allow,
                        DenyReply = isLegacy ? LegacyDeny : Deny,
                    };
                    keepOpen = true;
                    WatchForHangUp(pending);
                }
                ui.BeginInvoke(new Action(() =>
                {
                    if (HookReceived != null) HookReceived(d, pending);
                    else if (pending != null) pending.Respond(NoDecision);
                }));
            }
            catch { }
            finally { if (!keepOpen) try { pipe.Dispose(); } catch { } }
        }

        void WatchForHangUp(Pending pending)
        {
            var buf = new byte[1];
            try
            {
                pending.Pipe.BeginRead(buf, 0, 1, ar =>
                {
                    int n = 0;
                    try { n = pending.Pipe.EndRead(ar); } catch { }
                    if (n == 0 && pending.MarkGone())
                    {
                        try { pending.Pipe.Dispose(); } catch { }
                        ui.BeginInvoke(new Action(() => { if (PendingGone != null) PendingGone(pending); }));
                    }
                }, null);
            }
            catch { }
        }

        // ---- client side ---------------------------------------------------

        // `AgyDock.exe --hook [event]`: forwards hook JSON on stdin to the running notch.
        // For PreToolUse or PermissionRequest, it waits for the notch's decision (allow / deny / {}).
        public static void RunHookClient(string hookEvent, bool alwaysWait)
        {
            try
            {
                string input = ReadStdin(MaxFrame);
                if (input == null) return;

                bool isLegacy = input.IndexOf("\"PermissionRequest\"", StringComparison.Ordinal) >= 0;
                bool isPreTool = string.Equals(hookEvent, "PreToolUse", StringComparison.OrdinalIgnoreCase) ||
                                 input.IndexOf("\"toolCall\"", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 input.IndexOf("\"PreToolUse\"", StringComparison.OrdinalIgnoreCase) >= 0;
                bool wait = alwaysWait || isLegacy || isPreTool;

                // Inject event name if passed on CLI and missing from input payload
                if (!string.IsNullOrEmpty(hookEvent) && input.IndexOf("\"hook_event_name\"", StringComparison.OrdinalIgnoreCase) < 0 &&
                    input.IndexOf("\"hookEventName\"", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    int brace = input.IndexOf('{');
                    if (brace >= 0)
                    {
                        input = input.Substring(0, brace + 1) + "\"hookEventName\":\"" + hookEvent + "\",\"hook_event_name\":\"" + hookEvent + "\"," + input.Substring(brace + 1);
                    }
                }

                using (var pipe = Connect(500))
                {
                    if (Log.Verbose) Log.Write("Hook relay: connected=" + (pipe != null) + " wait=" + wait + " event=" + hookEvent + " bytes=" + input.Length);
                    if (pipe == null) return;
                    WriteFrame(pipe, wait ? "hook-wait" : "hook");
                    WriteFrame(pipe, input);
                    pipe.Flush();
                    if (!wait) return;

                    string reply = ReadFrame(pipe);
                    if (Log.Verbose) Log.Write("Hook relay reply: " + (reply ?? "(none)"));
                    var stdout = Console.OpenStandardOutput();
                    byte[] bytes;
                    if (!string.IsNullOrEmpty(reply) && reply != NoDecision)
                        bytes = new UTF8Encoding(false).GetBytes(reply);
                    else
                        bytes = new UTF8Encoding(false).GetBytes(NoDecision);
                    stdout.Write(bytes, 0, bytes.Length);
                    stdout.Flush();
                }
            }
            catch (Exception e) { Log.Write("Hook relay: " + e.Message); }
        }

        public static bool SendCommand(string command)
        {
            try
            {
                using (var pipe = Connect(1000))
                {
                    if (pipe == null) return false;
                    WriteFrame(pipe, "cmd");
                    WriteFrame(pipe, command);
                    pipe.Flush();
                    return true;
                }
            }
            catch { return false; }
        }

        static NamedPipeClientStream Connect(int timeoutMs)
        {
            string userSid = WindowsIdentity.GetCurrent().User.Value;
            foreach (string name in new[] { PipeName, "AgyDock-" + userSid })
            {
                var pipe = new NamedPipeClientStream(".", name, PipeDirection.InOut);
                try
                {
                    pipe.Connect(timeoutMs);
                    uint pid;
                    if (!GetNamedPipeServerProcessId(pipe.SafePipeHandle.DangerousGetHandle(), out pid)) throw new IOException();
                    using (var server = Process.GetProcessById((int)pid))
                    {
                        string pName = server.ProcessName;
                        if (!string.Equals(pName, "AgyDock", StringComparison.OrdinalIgnoreCase) &&
                            !string.Equals(pName, "AgyDock", StringComparison.OrdinalIgnoreCase))
                            throw new IOException();
                    }
                    return pipe;
                }
                catch
                {
                    pipe.Dispose();
                }
            }
            return null;
        }

        static string ReadStdin(int limit)
        {
            var stdin = Console.OpenStandardInput();
            var ms = new MemoryStream();
            var buf = new byte[8192];
            int n;
            while ((n = stdin.Read(buf, 0, buf.Length)) > 0)
            {
                if (ms.Length + n > limit) return null;
                ms.Write(buf, 0, n);
            }
            return Encoding.UTF8.GetString(ms.ToArray()).TrimStart('\uFEFF');
        }

        static void WriteFrame(Stream s, string text)
        {
            var bytes = Encoding.UTF8.GetBytes(text);
            s.Write(BitConverter.GetBytes(bytes.Length), 0, 4);
            s.Write(bytes, 0, bytes.Length);
        }

        static string ReadFrame(Stream s)
        {
            var len = ReadExactly(s, 4);
            if (len == null) return null;
            int n = BitConverter.ToInt32(len, 0);
            if (n < 0 || n > MaxFrame) return null;
            var body = ReadExactly(s, n);
            return body == null ? null : Encoding.UTF8.GetString(body);
        }

        static byte[] ReadExactly(Stream s, int n)
        {
            var buf = new byte[n];
            int got = 0;
            while (got < n)
            {
                int r = s.Read(buf, got, n - got);
                if (r <= 0) return null;
                got += r;
            }
            return buf;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GetNamedPipeServerProcessId(IntPtr pipe, out uint pid);
    }
}
