using System.Collections;
using System.Collections.Generic;

namespace AgyDock.Tests
{
    // Only the merge: Install and Uninstall write to the real hooks file.
    static class HookInstallerTests
    {
        const string Exe = @"C:\Apps\AgyDock.exe";

        static IList Groups(Dictionary<string, object> root, string ev) { return Json.Obj(root, "hooks")[ev] as IList; }

        static Dictionary<string, object> Add(string json) { return HookInstaller.Merge(Check.Obj(json), Exe, true); }
        static Dictionary<string, object> Remove(string json) { return HookInstaller.Merge(Check.Obj(json), null, false); }

        public static void Command_uses_forward_slashes_and_quotes()
        {
            Check.Equal("\"C:/Apps/AgyDock/AgyDock.exe\" --hook", HookInstaller.Command(@"C:\Apps\AgyDock\AgyDock.exe"));
            Check.Equal("\"C:/Apps/AgyDock/AgyDock.exe\" --hook PreToolUse", HookInstaller.Command(@"C:\Apps\AgyDock\AgyDock.exe", "PreToolUse"));
        }

        public static void Adds_a_hook_for_every_event()
        {
            var root = Add("{'hooks':{}}");
            foreach (string ev in new[] { "UserPromptSubmit", "Stop", "SessionEnd", "PostToolUse", "Notification", "PermissionRequest" })
                Check.Equal(1, Groups(root, ev).Count, ev);
            Check.Equal(6, HookInstaller.CountOurs(root));
            Check.Has(Json.Write(root), "C:/Apps/AgyDock.exe");
        }

        public static void Antigravity_hooks_json_adds_agydock_block_with_all_events()
        {
            var root = Add("{}");
            var agy = Json.Obj(root, "agydock");
            Check.That(agy != null, "agydock key present");
            Check.Equal(true, agy["enabled"], "agydock enabled");
            Check.That(agy.ContainsKey("PreToolUse"), "contains event PreToolUse");
            Check.That(!agy.ContainsKey("PostToolUse"), "omits noisy PostToolUse hook");
            Check.That(!root.ContainsKey("hooks"), "does not add legacy hooks block to clean hooks.json");

            var preToolList = agy["PreToolUse"] as IList;
            Check.That(preToolList != null && preToolList.Count > 0, "PreToolUse list");
            var preToolGroup = preToolList[0] as Dictionary<string, object>;
            Check.Equal("ask_question|run_command", Json.Str(preToolGroup, "matcher"));
            var innerHooks = preToolGroup["hooks"] as IList;
            var handler = innerHooks[0] as Dictionary<string, object>;
            Check.Equal(600L, Json.Long(handler, "timeout"));
            Check.Has(Json.Str(handler, "command"), "--hook PreToolUse");
        }

        public static void Antigravity_hooks_json_preserves_other_user_hooks()
        {
            var root = Add("{'lint-checker':{'enabled':true,'PostToolUse':[{'matcher':'run_command','hooks':[{'command':'npm test'}]}]}}");
            Check.That(root.ContainsKey("lint-checker"), "preserves lint-checker");
            Check.That(root.ContainsKey("agydock"), "contains agydock");

            var clean = Remove(Json.Write(root));
            Check.That(clean.ContainsKey("lint-checker"), "preserves lint-checker after remove");
            Check.That(!clean.ContainsKey("agydock"), "agydock removed");
        }

        public static void Permission_requests_wait_long_enough_to_answer()
        {
            var group = Groups(Add("{'hooks':{}}"), "PermissionRequest")[0] as Dictionary<string, object>;
            Check.Equal("*", Json.Str(group, "matcher"));
            Check.Equal(600L, Json.Long((group["hooks"] as IList)[0] as Dictionary<string, object>, "timeout"));
        }

        public static void Leaves_everything_else_in_the_file_alone()
        {
            string text = Json.Write(Add("{'model':'argon','hooks':{'Stop':[{'hooks':[{'type':'command','command':'my-script.cmd'}]}],'PreCompact':[{'hooks':[{'type':'command','command':'other.cmd'}]}]}}"));
            Check.Has(text, "\"model\": \"argon\"");
            Check.Has(text, "my-script.cmd");
            Check.Has(text, "other.cmd");
        }

        public static void Adding_twice_changes_nothing()
        {
            var once = Add("{'hooks':{'Stop':[{'hooks':[{'type':'command','command':'mine.cmd'}]}]}}");
            string first = Json.Write(once);
            var again = HookInstaller.Merge(Json.ParseObject(first), Exe, true);
            Check.Equal(first, Json.Write(again));
            Check.Equal(6, HookInstaller.CountOurs(again));
        }

        public static void Replaces_a_hook_from_an_old_install_or_the_old_name()
        {
            foreach (string old in new[] { "C:/Old/AgyDock.exe --hook", "C:/Old/Wrenlet.exe --hook" })
            {
                var root = Add("{'hooks':{'Stop':[{'hooks':[{'type':'command','command':'" + old + "'}]}]}}");
                Check.HasNot(Json.Write(root), "C:/Old/");
                Check.Equal(1, Groups(root, "Stop").Count);
            }
        }

        public static void Never_counts_someone_elses_hook_as_ours()
        {
            foreach (string other in new[] { "other.exe --hook", "AgyDock.exe --version", "notify.cmd" })
            {
                string json = "{'hooks':{'Stop':[{'hooks':[{'type':'command','command':'" + other + "'}]}]}}";
                Check.Equal(0, HookInstaller.CountOurs(Check.Obj(json)), other);
                Check.Has(Json.Write(Remove(json)), other);
            }
        }

        public static void Uninstall_removes_ours_and_the_empty_parts_left_behind()
        {
            var root = Add("{'model':'argon'}");
            var clean = HookInstaller.Merge(root, null, false);
            Check.That(!clean.ContainsKey("hooks"), "no empty hooks left: " + Json.Write(clean));
            Check.That(!clean.ContainsKey("agydock"), "no agydock left: " + Json.Write(clean));
            Check.Equal("argon", Json.Str(clean, "model"));
        }

        public static void Uninstall_keeps_a_neighbor_in_the_same_group()
        {
            var root = Remove("{'hooks':{'Stop':[{'matcher':'x','hooks':[{'type':'command','command':'AgyDock.exe --hook'},{'type':'command','command':'mine.cmd'}]}]}}");
            string text = Json.Write(root);
            Check.Has(text, "mine.cmd");
            Check.Has(text, "\"matcher\": \"x\"");
            Check.HasNot(text, "AgyDock");
        }

        public static void Survives_a_strange_file()
        {
            string text = Json.Write(Add("{'hooks':{'Odd':'not a list','Stop':['not a group',{'hooks':'not a list'}]}}"));
            Check.Has(text, "not a list");
            Check.Has(text, "not a group");
        }
    }
}
