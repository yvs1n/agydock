using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace AgyDock
{
    // What a running session is doing right now, for the mascot: the tail of its transcript says
    // whether Antigravity is in the middle of a tool, searching, reading files, or thinking about what to do next.
    // Read at most every couple of seconds, and only for the session on the notch.
    class SessionActivity
    {
        static readonly TimeSpan Every = TimeSpan.FromSeconds(1.5);
        const int TailBytes = 64 * 1024;

        string lastId;
        DateTime lastRead;
        MascotMood mood = MascotMood.Working;

        public MascotMood For(string sessionId, string cwd)
        {
            var now = DateTime.Now;
            if (sessionId == lastId && now - lastRead < Every) return mood;
            lastId = sessionId;
            lastRead = now;
            try { mood = Read(Transcript(sessionId, cwd)); }
            catch { mood = MascotMood.Working; }
            return mood;
        }

        // Locates the session's transcript.jsonl under Antigravity's brain folder,
        // or falls back to legacy Antigravity projects folder.
        public static string Transcript(string sessionId, string cwd)
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrEmpty(sessionId))
            {
                // 1. Antigravity Desktop
                string agyFile = Path.Combine(home, ".gemini", "antigravity", "brain", sessionId, ".system_generated", "logs", "transcript.jsonl");
                if (File.Exists(agyFile)) return agyFile;

                // 2. Antigravity CLI
                string cliFile = Path.Combine(home, ".gemini", "antigravity-cli", "brain", sessionId, ".system_generated", "logs", "transcript.jsonl");
                if (File.Exists(cliFile)) return cliFile;
            }

            // 3. Legacy Antigravity transcript
            if (!string.IsNullOrEmpty(cwd))
            {
                var dir = new StringBuilder();
                foreach (char c in cwd) dir.Append(char.IsLetterOrDigit(c) ? c : '-');
                string legacy = Path.Combine(home, ".agent", "projects", dir.ToString(), (sessionId ?? "") + ".jsonl");
                if (File.Exists(legacy)) return legacy;
            }

            return Path.Combine(home, ".gemini", "antigravity", "brain", sessionId ?? "", ".system_generated", "logs", "transcript.jsonl");
        }

        static MascotMood Read(string file)
        {
            if (!File.Exists(file)) return MascotMood.Working;
            string[] lines;
            using (var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                long start = Math.Max(0, f.Length - TailBytes);
                f.Seek(start, SeekOrigin.Begin);
                var buf = new byte[f.Length - start];
                int got = f.Read(buf, 0, buf.Length);
                lines = Encoding.UTF8.GetString(buf, 0, got).Split('\n');
            }
            for (int i = lines.Length - 1; i >= 0; i--)
            {
                Dictionary<string, object> d;
                try { d = Json.ParseObject(lines[i]); } catch { continue; } // the first one is cut off
                if (d == null) continue;
                string type = Json.Str(d, "type");

                // Antigravity format
                if (type == "USER_INPUT") return MascotMood.Thinking;
                if (type == "GENERIC") return MascotMood.Thinking;
                if (type == "PLANNER_RESPONSE")
                {
                    object toolCallsObj;
                    if (d.TryGetValue("tool_calls", out toolCallsObj) && toolCallsObj is IEnumerable && !(toolCallsObj is string))
                    {
                        string tool = null;
                        foreach (object o in (IEnumerable)toolCallsObj)
                        {
                            var tc = o as Dictionary<string, object>;
                            if (tc != null) tool = Json.Str(tc, "name");
                        }
                        if (!string.IsNullOrEmpty(tool)) return ForTool(tool);
                    }
                    string status = Json.Str(d, "status");
                    if (status == "DONE") return MascotMood.Done;
                    return MascotMood.Thinking;
                }

                // Legacy Antigravity format
                if (type == "user") return MascotMood.Thinking;
                if (type != "assistant") continue;
                var message = Json.Obj(d, "message");
                var content = message != null && message.ContainsKey("content") ? message["content"] as IEnumerable : null;
                string legacyTool = null;
                if (content != null && !(content is string))
                    foreach (object o in content)
                    {
                        var block = o as Dictionary<string, object>;
                        if (block != null && Json.Str(block, "type") == "tool_use") legacyTool = Json.Str(block, "name");
                    }
                return legacyTool == null ? MascotMood.Thinking : ForTool(legacyTool);
            }
            return MascotMood.Working;
        }

        public static MascotMood ForTool(string tool)
        {
            if (string.IsNullOrEmpty(tool)) return MascotMood.Working;
            string lower = tool.ToLowerInvariant();
            if (lower.Contains("search") || lower.Contains("fetch") || lower.Contains("marketplace") || lower.Contains("browse") || lower.Contains("find"))
                return MascotMood.Searching;
            if (lower.Contains("read") || lower.Contains("view") || lower.Contains("glob") || lower.Contains("grep") || lower.Contains("list") || lower.Contains("resource"))
                return MascotMood.Reading;
            if (lower.Contains("question") || lower.Contains("ask"))
                return MascotMood.Question;
            if (lower.Contains("alert") || lower.Contains("error"))
                return MascotMood.Alert;
            return MascotMood.Working;
        }
    }
}
