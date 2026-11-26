using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace AgyDock
{
    // Keeps Antigravity's lifecycle hooks in ~/.gemini/config/hooks.json pointing at the installed exe.
    //
    // Under the Antigravity Customization System, lifecycle hooks are configured in hooks.json
    // where each top-level key is a hook name (e.g. "agydock").
    // Everything else in the file (other hooks from other plugins/tools) is preserved as it was read.
    // The first time the file is changed, a backup is created as hooks.json.agydock-backup.
    static class HookInstaller
    {
        public enum State { Installed, Missing, Outdated, Unreadable }

        static readonly string GeminiConfigDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".gemini", "config");
        public static readonly string SettingsPath = Path.Combine(GeminiConfigDir, "hooks.json");
        static readonly string BackupPath = SettingsPath + ".agydock-backup";

        // Antigravity hook events: (event name, matcher or null, timeout in seconds, isGrouped)
        // Session state and tool moods are read natively from SQLite + transcript.jsonl without spawning processes,
        // so only PreToolUse for interactive prompts/commands is registered when hooks are enabled.
        static readonly object[][] AntigravityHooks =
        {
            new object[] { "PreToolUse", "ask_question|run_command", 600, true },
        };

        // Legacy grouped events for backwards compatibility with older settings files
        static readonly object[][] LegacyHooks =
        {
            new object[] { "UserPromptSubmit", null, 5, true },
            new object[] { "Stop", null, 5, true },
            new object[] { "SessionEnd", null, 5, true },
            new object[] { "PostToolUse", "TodoWrite|TaskCreate|TaskUpdate", 5, true },
            new object[] { "Notification", "permission_prompt", 5, true },
            new object[] { "PermissionRequest", "*", 600, true },
        };

        public static string Command(string exePath, string ev = null)
        {
            string cmd = "\"" + exePath.Replace('\\', '/') + "\" --hook";
            return string.IsNullOrEmpty(ev) ? cmd : cmd + " " + ev;
        }

        static bool IsOurs(object handler)
        {
            var h = handler as IDictionary<string, object>;
            if (h == null) return false;
            string cmd = Json.Str(h, "command");
            return (cmd.IndexOf("AgyDock.exe", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    cmd.IndexOf("Wrenlet.exe", StringComparison.OrdinalIgnoreCase) >= 0)
                && cmd.IndexOf("--hook", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static State Check(string exePath)
        {
            Dictionary<string, object> root;
            if (!TryRead(out root)) return State.Unreadable;
            var expected = Merge(Copy(root), exePath, true);
            if (Json.Write(expected) == Json.Write(root)) return State.Installed;
            return CountOurs(root) == 0 ? State.Missing : State.Outdated;
        }

        // Adds or repairs our handlers in ~/.gemini/config/hooks.json.
        public static bool Install(string exePath) { return Rewrite(exePath, true); }

        public static bool Uninstall() { return Rewrite(null, false); }

        static bool Rewrite(string exePath, bool add)
        {
            for (int attempt = 0; attempt < 3; attempt++)
            {
                Dictionary<string, object> root;
                string raw;
                if (!TryRead(out root, out raw))
                {
                    Log.Write("Hooks not changed: " + SettingsPath + " could not be read as JSON.");
                    return false;
                }
                string before = Json.Write(root);
                var after = Merge(Copy(root), exePath, add);
                string text = Json.Write(after);
                if (text == before) return true;

                string tmp = SettingsPath + ".agydock-tmp";
                try
                {
                    Directory.CreateDirectory(GeminiConfigDir);
                    if (File.Exists(SettingsPath) && !File.Exists(BackupPath)) File.Copy(SettingsPath, BackupPath);
                    File.WriteAllText(tmp, text);
                    if (CurrentText() != raw) { File.Delete(tmp); Thread.Sleep(200); continue; }
                    if (File.Exists(SettingsPath)) File.Replace(tmp, SettingsPath, null);
                    else File.Move(tmp, SettingsPath);
                    return true;
                }
                catch (Exception e)
                {
                    try { File.Delete(tmp); } catch { }
                    Log.Write("Hooks not changed: " + e.Message);
                    return false;
                }
            }
            Log.Write("Hooks not changed: " + SettingsPath + " kept changing.");
            return false;
        }

        static string CurrentText()
        {
            return File.Exists(SettingsPath) ? File.ReadAllText(SettingsPath) : null;
        }

        static bool TryRead(out Dictionary<string, object> root)
        {
            string raw;
            return TryRead(out root, out raw);
        }

        static bool TryRead(out Dictionary<string, object> root, out string raw)
        {
            root = null;
            raw = null;
            try
            {
                raw = CurrentText();
                if (raw == null || raw.Trim().Length == 0) { root = new Dictionary<string, object>(); return true; }
                root = Json.ParseObject(raw);
                return root != null;
            }
            catch { return false; }
        }

        // Merges AgyDock hook definitions into root.
        // Handles both Antigravity's root["agydock"] schema and legacy root["hooks"] schema.
        internal static Dictionary<string, object> Merge(Dictionary<string, object> root, string exePath, bool add)
        {
            bool hadLegacyHooks = root.ContainsKey("hooks");

            // 1. Antigravity hooks.json format: top-level named hook "agydock"
            if (add)
            {
                var agy = new Dictionary<string, object>();
                agy["enabled"] = true;
                foreach (var hookSpec in AntigravityHooks)
                {
                    string ev = (string)hookSpec[0];
                    string matcher = (string)hookSpec[1];
                    long timeout = Convert.ToInt64(hookSpec[2]);
                    bool isGrouped = (bool)hookSpec[3];

                    var handler = new Dictionary<string, object>
                    {
                        { "type", "command" },
                        { "command", Command(exePath, ev) },
                        { "timeout", timeout }
                    };

                    if (isGrouped)
                    {
                        var group = new Dictionary<string, object>
                        {
                            { "matcher", matcher ?? "*" },
                            { "hooks", new List<object> { handler } }
                        };
                        agy[ev] = new List<object> { group };
                    }
                    else
                    {
                        agy[ev] = new List<object> { handler };
                    }
                }
                root["agydock"] = agy;
            }
            else
            {
                root.Remove("agydock");
            }

            // 2. Legacy settings format: root["hooks"] (only when input already had "hooks")
            if (hadLegacyHooks)
            {
                var hooks = Json.Obj(root, "hooks");
                if (hooks != null)
                {
                    var rebuilt = new Dictionary<string, object>();
                    foreach (var kv in hooks)
                    {
                        string ev = kv.Key;
                        var groups = kv.Value as IList;
                        if (groups == null) { rebuilt[ev] = kv.Value; continue; }
                        var keptGroups = new List<object>();
                        foreach (object g in groups)
                        {
                            var group = g as Dictionary<string, object>;
                            var handlers = group != null && group.ContainsKey("hooks") ? group["hooks"] as IList : null;
                            if (handlers == null) { keptGroups.Add(g); continue; }
                            var kept = new List<object>();
                            foreach (object h in handlers) if (!IsOurs(h)) kept.Add(h);
                            if (kept.Count == handlers.Count) { keptGroups.Add(g); continue; }
                            if (kept.Count == 0) continue;
                            group["hooks"] = kept;
                            keptGroups.Add(group);
                        }
                        if (keptGroups.Count > 0) rebuilt[ev] = keptGroups;
                    }
                    hooks = rebuilt;
                    root["hooks"] = hooks;

                    if (add)
                    {
                        foreach (var w in LegacyHooks)
                        {
                            string ev = (string)w[0];
                            var group = new Dictionary<string, object>();
                            if (w[1] != null) group["matcher"] = w[1];
                            group["hooks"] = new List<object>
                            {
                                new Dictionary<string, object> { { "type", "command" }, { "command", Command(exePath) }, { "timeout", w[2] } },
                            };
                            var groups = hooks.ContainsKey(ev) ? hooks[ev] as IList : null;
                            var list = groups != null ? new List<object>(Enumerate(groups)) : new List<object>();
                            list.Add(group);
                            hooks[ev] = list;
                        }
                    }
                    else if (hooks.Count == 0) root.Remove("hooks");
                }
            }

            return root;
        }

        internal static int CountOurs(Dictionary<string, object> root)
        {
            int n = 0;

            // Count in Legacy hooks block first if present
            var hooks = Json.Obj(root, "hooks");
            if (hooks != null)
            {
                foreach (var groups in hooks.Values)
                {
                    var gl = groups as IList;
                    if (gl == null) continue;
                    foreach (object g in gl)
                    {
                        var group = g as Dictionary<string, object>;
                        var handlers = group != null && group.ContainsKey("hooks") ? group["hooks"] as IList : null;
                        if (handlers != null) foreach (object h in handlers) if (IsOurs(h)) n++;
                    }
                }
                if (n > 0) return n;
            }

            // Count in Antigravity agydock block
            var agy = Json.Obj(root, "agydock");
            if (agy != null)
            {
                foreach (var kv in agy)
                {
                    var list = kv.Value as IList;
                    if (list == null) continue;
                    foreach (object item in list)
                    {
                        var group = item as Dictionary<string, object>;
                        if (group != null)
                        {
                            if (IsOurs(group)) n++;
                            var inner = group.ContainsKey("hooks") ? group["hooks"] as IList : null;
                            if (inner != null) foreach (object h in inner) if (IsOurs(h)) n++;
                        }
                    }
                }
            }
            return n;
        }

        static IEnumerable<object> Enumerate(IList list) { foreach (object o in list) yield return o; }

        static Dictionary<string, object> Copy(Dictionary<string, object> d)
        {
            return Json.ParseObject(Json.Write(d));
        }
    }
}
