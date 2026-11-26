using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Speech.Recognition;
using System.Speech.Synthesis;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Threading;

namespace AgyDock
{
    // Quick voice: the background agy CLI session it asks.
    partial class QuickVoice
    {
        // ---- asking Antigravity ---------------------------------------------

        volatile bool warmingUp;

        // Pre-warms the background agy CLI process so the first voice turn has zero startup delay.
        public void WarmUp()
        {
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    EnsureAgy();
                    if (settings.QuickHistory != "history") SendWarmUp();
                }
                catch { }
            });
        }

        void SendWarmUp()
        {
            lock (gate)
            {
                if (agent == null || agent.HasExited || warmingUp) return;
                warmingUp = true;
                var msg = new Dictionary<string, object>
                {
                    { "event", "user" },
                    { "message", new Dictionary<string, object> { { "role", "user" }, { "content", "1" } } },
                };
                try { Send(msg); }
                catch { warmingUp = false; }
            }
        }

        void Ask(string text)
        {
            // When VoiceMode is "voice" or "voice-or-type", speaking into the shortcut creates
            // a new chat directly inside the Antigravity desktop app and submits the spoken prompt.
            if (settings.VoiceMode == "voice" || settings.VoiceMode == "voice-or-type")
            {
                State = Phase.Thinking;
                Status = "Opening in Antigravity…";
                Raise();
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    bool ok = AgyWatcher.StartNewChatInAntigravity(text, true, true);
                    ui.BeginInvoke(new Action(() =>
                    {
                        if (!ok) Fail("Couldn't open Antigravity new chat.");
                        else Dismiss();
                    }));
                });
                return;
            }

            State = Phase.Thinking;
            Status = "Thinking…";
            Answer = "";
            bool typed = typedTurn;
            typedTurn = false;
            ThinkingMood = MascotMood.Thinking;
            var live = Snapshot();
            string told = tellNext;
            tellNext = null;
            lock (unspoken) { unspoken.Length = 0; sourcesReached = false; fed = 0; hushed = typed; }
            lastUsed = DateTime.Now;
            Raise();
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    EnsureAgy();
                    // Wait briefly if a startup warm-up turn is still completing so its result isn't confused with this question.
                    for (int waited = 0; warmingUp && waited < 2500; waited += 50) Thread.Sleep(50);
                    warmingUp = false;
                    // An answer you cut off still ends with a result; wait for it so this one isn't mistaken
                    // for it. (If the interrupt came after that answer had finished, nothing more arrives.)
                    for (int waited = 0; ignoreTurns > 0 && waited < 3000; waited += 50) Thread.Sleep(50);
                    ignoreTurns = 0;
                    SessionArchive.RefreshSoon(Folder);
                    try { SessionBrief.Write(live, Folder); }
                    catch (Exception e) { Log.Write("Session brief: " + e.Message); }

                    bool isAgy = agent != null && IsAgy(agent.StartInfo.FileName);
                    if (isAgy)
                    {
                        var full = new StringBuilder(text);
                        full.Append("\n\n").Append(Reminder());
                        if (typed) full.Append("\n\n").Append(TypedReminder);
                        if (told != null) full.Append("\n\n<system-reminder>").Append(told).Append("</system-reminder>");
                        var msg = new Dictionary<string, object>
                        {
                            { "event", "user" },
                            { "message", new Dictionary<string, object> { { "role", "user" }, { "content", full.ToString() } } },
                        };
                        Send(msg);
                    }
                    else
                    {
                        var content = new List<object>
                        {
                            new Dictionary<string, object> { { "type", "text" }, { "text", text } },
                            new Dictionary<string, object> { { "type", "text" }, { "text", Reminder() } },
                        };
                        if (typed) content.Add(new Dictionary<string, object> { { "type", "text" }, { "text", TypedReminder } });
                        if (told != null) content.Add(new Dictionary<string, object> { { "type", "text" }, { "text", "<system-reminder>" + told + "</system-reminder>" } });
                        var msg = new Dictionary<string, object>
                        {
                            { "type", "user" },
                            { "message", new Dictionary<string, object> { { "role", "user" }, { "content", content } } },
                        };
                        Send(msg);
                    }
                }
                catch (Exception e)
                {
                    Log.Write("Quick voice: " + e.Message);
                    ui.BeginInvoke(new Action(() => Fail(e is FileNotFoundException ? "The agy CLI is not installed." : "Couldn't start agy CLI.")));
                }
            });
        }

        List<SessionBrief.Entry> Snapshot()
        {
            if (LiveSessions == null) return new List<SessionBrief.Entry>();
            return ui.CheckAccess() ? LiveSessions() : (List<SessionBrief.Entry>)ui.Invoke(LiveSessions);
        }

        // Stops the answer in progress; whatever it still sends is ignored.
        void Interrupt()
        {
            lock (gate)
            {
                if (agent == null || agent.HasExited) return;
                ignoreTurns++;
                try
                {
                    Send(new Dictionary<string, object>
                    {
                        { "type", "control_request" },
                        { "request_id", "notch-" + Guid.NewGuid().ToString("N") },
                        { "request", new Dictionary<string, object> { { "subtype", "interrupt" } } },
                    });
                }
                catch { }
            }
        }

        void Send(Dictionary<string, object> msg)
        {
            string line = Json.Write(msg).Replace("\n", "") + "\n"; // one message per line
            var bytes = new UTF8Encoding(false).GetBytes(line);
            lock (gate)
            {
                if (agentIn == null) throw new IOException("Agent CLI isn't running");
                agentIn.Write(bytes, 0, bytes.Length);
                agentIn.Flush();
            }
        }

        void EnsureAgy()
        {
            lock (gate)
            {
                string config = settings.QuickModel + "|" + settings.QuickAccess + "|" + settings.QuickHistory;
                if (agent != null && !agent.HasExited && DateTime.Now - lastUsed < IdleExit && config == runningConfig) return;
                KillAgy();
                // A private conversation starts over, so what it said before is gone from the notch too.
                if (settings.QuickHistory != "history" && runningConfig != null)
                    ui.BeginInvoke(new Action(() => { history.Clear(); Raise(); }));
                string exe = FindAgy();
                if (exe == null) throw new FileNotFoundException("agy.exe was not found");
                bool isAgy = IsAgy(exe);
                string folder = Folder;
                Directory.CreateDirectory(folder);

                var args = new List<string>();
                if (isAgy)
                {
                    args.AddRange(new[] { "--input-format", "stream-json", "--output-format", "stream-json", "--disable-slash-commands" });
                    string model = MapAgyModel(settings.QuickModel);
                    if (!string.IsNullOrEmpty(model))
                        args.AddRange(new[] { "--model", model });
                    if (settings.QuickAccess == "full")
                        args.AddRange(new[] { "--settings", ApprovalHookFile() });
                    else if (settings.QuickAccess == "auto")
                        args.AddRange(new[] { "--mode", "auto", "--dangerously-skip-permissions" });
                    if (settings.QuickHistory == "history")
                    {
                        string id = HistorySession();
                        if (id != null) args.AddRange(new[] { "--conversation", id });
                        else
                        {
                            id = Guid.NewGuid().ToString();
                            try { File.WriteAllText(HistoryIdFile, id); } catch { }
                            args.AddRange(new[] { "--conversation", id });
                        }
                    }
                }
                else
                {
                    args.AddRange(new[]
                    {
                        "-p", "--input-format", "stream-json", "--output-format", "stream-json",
                        "--include-partial-messages", "--verbose",
                        "--model", settings.QuickAccess == "auto" && settings.QuickModel == "haiku" ? "sonnet" : settings.QuickModel,
                    });
                    if (settings.QuickAccess == "full")
                    {
                        args.AddRange(new[] { "--setting-sources", "user", "--settings", ApprovalHookFile() });
                    }
                    else if (settings.QuickAccess == "auto")
                    {
                        args.AddRange(new[] { "--setting-sources", "user", "--permission-mode", "auto" });
                    }
                    else
                    {
                        args.AddRange(new[]
                        {
                            "--tools", "WebSearch,WebFetch,Read,Grep",
                            "--allowedTools", "WebSearch,WebFetch,Read(./" + SessionBrief.FileName + "),Read(./session-*.md),Read(./" + SessionArchive.IndexFile + "),Read(./" + SessionArchive.DigestFolder + "/**)",
                            "--setting-sources", "",
                            "--strict-mcp-config", "--disable-slash-commands",
                        });
                    }
                    if (settings.QuickHistory == "history")
                    {
                        string id = HistorySession();
                        if (id != null) args.AddRange(new[] { "--resume", id });
                        else
                        {
                            id = Guid.NewGuid().ToString();
                            try { File.WriteAllText(HistoryIdFile, id); } catch { }
                            args.AddRange(new[] { "--session-id", id, "-n", "VOICE_CHATS" });
                        }
                    }
                    else args.Add("--no-session-persistence");
                    args.AddRange(new[] { "--append-system-prompt", VoiceInstructions(settings.QuickAccess != "web") });
                }

                runningConfig = config;
                var psi = new ProcessStartInfo(exe, JoinArgs(args))
                {
                    UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = folder,
                    RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
                };
                var p = Process.Start(psi);
                agent = p;
                instructionsSent = settings.QuickHistory != "history";
                agentIn = p.StandardInput.BaseStream;
                ignoreTurns = 0;
                lastUsed = DateTime.Now;
                var reader = new Thread(() => ReadOutput(p)) { IsBackground = true, Name = "Quick voice output" };
                reader.Start();
                p.ErrorDataReceived += (s, e) => { if (!string.IsNullOrEmpty(e.Data) && Log.Verbose) Log.Write("Quick voice stderr: " + e.Data); };
                p.BeginErrorReadLine();
            }
        }

        static string HistoryIdFile { get { return Path.Combine(Folder, "VOICE_CHATS.id"); } }

        // The VOICE_CHATS session to resume, if it's still in history.
        static string HistorySession()
        {
            try
            {
                if (!File.Exists(HistoryIdFile)) return null;
                string id = File.ReadAllText(HistoryIdFile).Trim();
                Guid g;
                if (!Guid.TryParse(id, out g)) return null;
                if (File.Exists(SessionActivity.Transcript(id, Folder))) return id;
                if (AgyWatcher.FindConversation(id) != null) return id;
                return null;
            }
            catch { return null; }
        }

        // A settings file adding one hook: before each tool runs, ask the notch.
        string ApprovalHookFile()
        {
            string exe = string.IsNullOrEmpty(HookExe) ? Installer.CurrentExe : HookExe;
            var hook = new Dictionary<string, object> { { "type", "command" }, { "command", "\"" + exe.Replace('\\', '/') + "\" --voice-hook" }, { "timeout", 600 } };
            var root = new Dictionary<string, object>
            {
                { "hooks", new Dictionary<string, object> { { "PreToolUse", new List<object> { new Dictionary<string, object> { { "matcher", "*" }, { "hooks", new List<object> { hook } } } } } } },
            };
            string file = Path.Combine(Folder, "notch-approval.json");
            File.WriteAllText(file, Json.Write(root), new UTF8Encoding(false));
            return file;
        }

        void KillAgy()
        {
            lock (gate)
            {
                if (agent == null) return;
                try { if (!agent.HasExited) agent.Kill(); } catch { }
                try { agent.Dispose(); } catch { }
                agent = null;
                agentIn = null;
            }
        }

        void ReadOutput(Process p)
        {
            try
            {
                string line;
                while ((line = p.StandardOutput.ReadLine()) != null)
                {
                    Dictionary<string, object> d;
                    try { d = Json.ParseObject(line); } catch { continue; }
                    if (d != null) OnMessage(d);
                }
            }
            catch (Exception e) { Log.Write("Quick voice: " + e.Message); }
            ui.BeginInvoke(new Action(() =>
            {
                if (agent != p) return;
                lock (gate) { agent = null; agentIn = null; }
                if (State == Phase.Thinking || State == Phase.Answering) Fail("Agent stopped. Try again.");
            }));
        }

        // Runs on the reader thread. Handles Antigravity (agy) stream-json messages.
        void OnMessage(Dictionary<string, object> d)
        {
            string evName = Json.Str(d, "event");
            if (warmingUp)
            {
                if (evName == "result") warmingUp = false;
                return;
            }

            // 1. Antigravity (agy) events
            if (!string.IsNullOrEmpty(evName))
            {
                if (evName == "step_update")
                {
                    var su = Json.Obj(d, "step_update");
                    if (su != null)
                    {
                        string stepType = Json.Str(su, "step_type");
                        string delta = Json.Str(su, "text_delta");
                        if (!string.IsNullOrEmpty(delta) && (stepType == "agent_response" || stepType == ""))
                        {
                            ui.BeginInvoke(new Action(() => OnText(delta)));
                        }
                        else if (stepType == "thinking")
                        {
                            ui.BeginInvoke(new Action(() => { ThinkingMood = MascotMood.Thinking; OnStatus(""); }));
                        }
                        else if (!string.IsNullOrEmpty(stepType) && stepType != "agent_response")
                        {
                            ui.BeginInvoke(new Action(() => { ThinkingMood = SessionActivity.ForTool(stepType); OnStatus(ToolStatus(stepType)); }));
                        }
                    }
                    return;
                }
                else if (evName == "message")
                {
                    var msg = Json.Obj(d, "message");
                    if (msg != null)
                    {
                        object content;
                        if (msg.TryGetValue("content", out content) && content is IEnumerable && !(content is string))
                        {
                            foreach (object o in (IEnumerable)content)
                            {
                                var block = o as Dictionary<string, object>;
                                if (block == null) continue;
                                string bType = Json.Str(block, "type");
                                if (bType == "text")
                                {
                                    string t = Json.Str(block, "text");
                                    if (!string.IsNullOrEmpty(t)) ui.BeginInvoke(new Action(() => OnText(t)));
                                }
                                else if (bType == "tool_use" || bType == "tool_call")
                                {
                                    string name = Json.Str(block, "name");
                                    ui.BeginInvoke(new Action(() => { ThinkingMood = SessionActivity.ForTool(name); OnStatus(ToolStatus(name)); }));
                                }
                            }
                        }
                    }
                    return;
                }
                else if (evName == "result")
                {
                    var res = Json.Obj(d, "result");
                    string status = Json.Str(res, "status");
                    bool error = status != "SUCCESS";
                    string text = Json.Str(res, "response");
                    if (error && string.IsNullOrEmpty(text) && res != null && res.ContainsKey("error"))
                        text = Json.Str(res, "error");
                    ui.BeginInvoke(new Action(() => OnResult(error, text)));
                    return;
                }
            }

            // 2. Fallback stream_event and result
            string type = Json.Str(d, "type");
            if (type == "stream_event")
            {
                var ev = Json.Obj(d, "event");
                string evType = Json.Str(ev, "type");
                if (evType == "content_block_delta")
                {
                    var delta = Json.Obj(ev, "delta");
                    if (Json.Str(delta, "type") == "text_delta") { string t = Json.Str(delta, "text"); ui.BeginInvoke(new Action(() => OnText(t))); }
                }
                else if (evType == "content_block_start")
                {
                    string block = Json.Str(Json.Obj(ev, "content_block"), "type");
                    if (block == "tool_use" || block == "server_tool_use")
                    {
                        string name = Json.Str(Json.Obj(ev, "content_block"), "name");
                        ui.BeginInvoke(new Action(() => { ThinkingMood = SessionActivity.ForTool(name); OnStatus(name == "Read" && settings.QuickAccess == "web" ? "Checking your sessions…" : ToolStatus(name)); }));
                    }
                }
            }
            else if (type == "result")
            {
                bool error = Json.Str(d, "is_error") == "True" || Json.Str(d, "subtype") != "success";
                string text = Json.Str(d, "result");
                ui.BeginInvoke(new Action(() => OnResult(error, text)));
            }
        }

        static string ToolStatus(string tool)
        {
            if (tool == "WebFetch" || tool == "web_fetch" || tool == "read_url_content") return "Reading a page…";
            if (tool == "WebSearch" || tool == "web_search" || tool == "search_web" || tool == "find_by_name") return "Searching the web…";
            if (tool == "Skill" || tool == "search_marketplace") return "Checking skills…";
            if (tool == "Read" || tool == "Glob" || tool == "Grep" || tool == "LS" || tool == "read_file" || tool == "view_file" || tool == "view_file_outline" || tool == "view_code_item" || tool == "grep_search" || tool == "list_dir" || tool == "list_resources") return "Reading your files…";
            if (tool != null && tool.StartsWith("mcp__")) return "Using a connector…";
            return "Working on it…";
        }

        void OnStatus(string status)
        {
            if (ignoreTurns > 0 || (State != Phase.Thinking && State != Phase.Answering)) return;
            if (Answer != "" && !Answer.EndsWith(" ")) Answer += " ";
            Status = status;
            Raise();
        }

        void OnText(string t)
        {
            if (ignoreTurns > 0 || (State != Phase.Thinking && State != Phase.Answering)) return;
            if (State == Phase.Thinking && Answer != "" && !Answer.EndsWith(" ")) Answer += " ";
            State = Phase.Answering;
            Status = "";
            Answer += t;
            Feed();
            SpeakFinishedSentences(false);
            Raise();
        }

        void OnResult(bool error, string text)
        {
            if (ignoreTurns > 0) { ignoreTurns--; return; }
            if (State != Phase.Thinking && State != Phase.Answering) return;
            lastUsed = DateTime.Now;
            text = text ?? "";
            if (error || text.IndexOf("Failed to authenticate", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("/login", StringComparison.Ordinal) >= 0)
            {
                bool auth = text.IndexOf("authenticat", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("login", StringComparison.OrdinalIgnoreCase) >= 0;
                if (error || auth)
                {
                    Log.Write("Quick voice: " + (text.Length > 300 ? text.Substring(0, 300) : text));
                    Fail(auth ? "Sign in first: run  agy auth login" : (string.IsNullOrWhiteSpace(text) ? "Agent couldn't answer. Try again." : text));
                    if (auth) KillAgy();
                    return;
                }
            }
            if (Answer == "" && text != "") Answer = text;
            Feed();
            SpeakFinishedSentences(true);
            State = Phase.Done;
            Status = "";
            FinishedAt = DateTime.Now;
            followUpDue = settings.QuickFollowUp && settings.QuickSpeak && !hushed && Display(Answer).TrimEnd('"', '\u201D', ' ').EndsWith("?");
            tick.Start();
            Raise();
            var openMatch = OpenChatBlock.Match(Answer);
            if (openMatch.Success && OpenChatWanted != null)
            {
                var given = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (Match m in ProjectAttribute.Matches(openMatch.Groups[1].Value)) given[m.Groups[1].Value] = m.Groups[2].Value.Trim();
                string cid, cname, cproj;
                given.TryGetValue("id", out cid);
                given.TryGetValue("name", out cname);
                given.TryGetValue("project", out cproj);
                OpenChatWanted(cid ?? "", cname ?? "", cproj ?? "");
            }

            var typeMatch = TypeChatBlock.Match(Answer);
            if (typeMatch.Success && TypeChatWanted != null)
            {
                var given = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (Match m in ProjectAttribute.Matches(typeMatch.Groups[1].Value)) given[m.Groups[1].Value] = m.Groups[2].Value.Trim();
                string cid, cname, cproj, sendStr;
                given.TryGetValue("id", out cid);
                given.TryGetValue("name", out cname);
                given.TryGetValue("project", out cproj);
                given.TryGetValue("send", out sendStr);
                bool send = sendStr == null || !sendStr.Equals("false", StringComparison.OrdinalIgnoreCase);
                TypeChatWanted(cid ?? "", cname ?? "", cproj ?? "", typeMatch.Groups[2].Value.Trim(), send);
            }

            var ask = AskBlock.Match(Answer);
            if (ask.Success && SessionMessageWanted != null) SessionMessageWanted(ask.Groups[1].Value.Trim(), ask.Groups[2].Value.Trim());
            var project = ProjectBlock.Match(Answer);
            if (project.Success && NewProjectWanted != null)
            {
                var given = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (Match m in ProjectAttribute.Matches(project.Groups[1].Value)) given[m.Groups[1].Value] = m.Groups[2].Value.Trim();
                string wantedName, wantedModel, wantedEffort, bgStr;
                given.TryGetValue("name", out wantedName);
                given.TryGetValue("model", out wantedModel);
                given.TryGetValue("effort", out wantedEffort);
                given.TryGetValue("background", out bgStr);
                bool background = bgStr != null && bgStr.Equals("true", StringComparison.OrdinalIgnoreCase);
                NewProjectWanted(wantedName ?? "", wantedModel ?? "", wantedEffort ?? "", project.Groups[2].Value.Trim(), background);
            }
        }

        void Fail(string message)
        {
            StopSpeaking();
            State = Phase.Error;
            Status = message;
            FinishedAt = DateTime.Now;
            tick.Start();
            Raise();
        }

        // ---- finding CLI agent ---------------------------------------------

        public static string FindAgy()
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var candidates = new List<string>
            {
                Path.Combine(localAppData, "agy", "bin", "agy.exe"),
                Path.Combine(home, ".local", "bin", "agy.exe"),
            };
            foreach (string dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
                if (dir.Trim() != "") candidates.Add(Path.Combine(dir.Trim(), "agy.exe"));
            foreach (string c in candidates) { try { if (File.Exists(c)) return c; } catch { } }
            return null;
        }

        public static bool IsAgy(string exe)
        {
            return !string.IsNullOrEmpty(exe) && Path.GetFileNameWithoutExtension(exe).Equals("agy", StringComparison.OrdinalIgnoreCase);
        }

        public static string MapAgyModel(string model)
        {
            if (string.IsNullOrEmpty(model)) return "gemini-3.8-flash-low";
            string lower = model.ToLowerInvariant();
            if (lower == "haiku" || lower == "flash") return "gemini-3.8-flash-low";
            if (lower == "sonnet" || lower == "argon" || lower == "hydrogen") return "gemini-4-hydrogen-medium";
            if (lower == "opus" || lower == "pro") return "gemini-4-hydrogen-high";
            return model;
        }

        // Windows command-line quoting.
        public static string JoinArgs(List<string> args)
        {
            var sb = new StringBuilder();
            foreach (string a in args)
            {
                if (sb.Length > 0) sb.Append(' ');
                if (a != "" && a.IndexOfAny(new[] { ' ', '\t', '\n', '"' }) < 0) { sb.Append(a); continue; }
                sb.Append('"');
                int slashes = 0;
                foreach (char c in a)
                {
                    if (c == '\\') { slashes++; continue; }
                    if (c == '"') { sb.Append('\\', slashes * 2 + 1); sb.Append('"'); }
                    else { sb.Append('\\', slashes); sb.Append(c); }
                    slashes = 0;
                }
                sb.Append('\\', slashes * 2);
                sb.Append('"');
            }
            return sb.ToString();
        }
    }
}
