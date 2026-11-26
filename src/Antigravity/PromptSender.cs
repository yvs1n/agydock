using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Automation;

namespace AgyDock
{
    // Puts text into the Antigravity app's prompt box (or opens a new conversation in Antigravity)
    // and submits it, using Antigravity's CDP bridge first and UI Automation as a fallback.
    static class PromptSender
    {
        // Reports a problem on the UI thread (shown under the notch).
        public static event Action<string> Failed;

        // Opens Antigravity on a new conversation with the prompt input focused.
        public static void OpenQuickEntry(string newChatLink)
        {
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    if (AgyWatcher.StartNewChatInAntigravity("", false, true)) return;
                    if (!DesktopAppRunning())
                    {
                        VoiceLauncher.OpenLink(newChatLink);
                        return;
                    }
                    IntPtr h = Native.FindAgyWindow();
                    if (h != IntPtr.Zero) Native.ForceForeground(h);
                }
                catch (Exception e) { Log.Write("Quick entry: " + e.Message); }
            });
        }

        static bool DesktopAppRunning()
        {
            if (Native.FindAgyWindow() != IntPtr.Zero) return true;
            foreach (var p in Process.GetProcessesByName("Antigravity"))
            {
                try { return true; }
                finally { p.Dispose(); }
            }
            return false;
        }

        public static void ToDesktop(string text, string newChatLink)
        {
            var t = new Thread(() =>
            {
                try { if (!SendToDesktop(text, newChatLink)) Fail("Couldn't find Antigravity's prompt box. Your text is on the clipboard."); }
                catch (Exception e) { Log.Write("Prompt: " + e.Message); Fail("Couldn't send to Antigravity."); }
            }) { IsBackground = true };
            t.SetApartmentState(ApartmentState.STA); // the clipboard needs STA
            t.Start();
        }

        // Several messages to the open chat, one after another. Stops at the first that can't be sent.
        public static void ToDesktopInOrder(IList<string> messages)
        {
            var t = new Thread(() =>
            {
                try
                {
                    for (int i = 0; i < messages.Count; i++)
                    {
                        if (i > 0) Thread.Sleep(1500);
                        if (!SendToDesktop(messages[i], null)) { Fail("Couldn't find Antigravity's prompt box. Your text is on the clipboard."); return; }
                    }
                }
                catch (Exception e) { Log.Write("Prompt: " + e.Message); Fail("Couldn't send to Antigravity."); }
            }) { IsBackground = true };
            t.SetApartmentState(ApartmentState.STA); // the clipboard needs STA
            t.Start();
        }

        static bool SendToDesktop(string text, string newChatLink)
        {
            if (newChatLink == null)
            {
                if (AgyWatcher.TypeInAntigravity(text, true)) return true;
            }
            else
            {
                if (AgyWatcher.StartNewChatInAntigravity(text, true, true)) return true;
            }
            if (TypeViaUiAutomation(text, true, false, newChatLink != null, newChatLink)) return true;
            if (!string.IsNullOrEmpty(text)) SetClipboard(text);
            return false;
        }

        // UI Automation fallback for when Antigravity's CDP DevTools port isn't open.
        // Pastes via STA thread (restoring previous clipboard) and only presses Enter when submit is true.
        public static bool TypeViaUiAutomation(string text, bool submit, bool focusOnly = false, bool clickNewConversation = false, string launchLink = "antigravity://open")
        {
            bool ok = false;
            var done = new ManualResetEvent(false);
            var t = new Thread(() =>
            {
                try { ok = TypeViaUiAutomationSta(text, submit, focusOnly, clickNewConversation, launchLink); }
                catch (Exception e) { Log.Write("UIA type: " + e.Message); }
                finally { done.Set(); }
            }) { IsBackground = true };
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            done.WaitOne(18000);
            return ok;
        }

        static bool TypeViaUiAutomationSta(string text, bool submit, bool focusOnly, bool clickNewConversation, string launchLink)
        {
            IntPtr hwnd = Native.FindAgyWindow();
            if (hwnd == IntPtr.Zero)
            {
                if (string.IsNullOrEmpty(launchLink)) return false;
                VoiceLauncher.OpenLink(launchLink);
                hwnd = VoiceLauncher.WaitForAgyWindow(15000);
                if (hwnd == IntPtr.Zero) return false;
            }

            Native.ForceForeground(hwnd);
            if (!Native.WaitForForeground(hwnd, 2000)) return false;
            var win = AutomationElement.FromHandle(hwnd);

            if (clickNewConversation)
            {
                ClickNamedControl(win, "New Conversation");
                Thread.Sleep(250);
            }

            var box = FindPromptBox(win, clickNewConversation ? 5000 : 1200);
            if (box == null && clickNewConversation && !string.IsNullOrEmpty(launchLink))
            {
                VoiceLauncher.OpenLink(launchLink);
                box = FindPromptBox(win, 8000);
            }
            if (box == null) return false;

            Native.ForceForeground(hwnd);
            if (!Native.WaitForForeground(hwnd, 1500)) return false;
            try { box.SetFocus(); } catch { }
            if (focusOnly || string.IsNullOrEmpty(text)) return true;

            Thread.Sleep(80);
            var previous = GetClipboard();
            SetClipboard(text);
            if (Native.GetForegroundWindow() != hwnd) return false;
            Native.PressKeys(Native.VK_CONTROL, Native.VK_A);
            Thread.Sleep(30);
            Native.PressKeys(Native.VK_CONTROL, Native.VK_V);
            Thread.Sleep(150);
            if (submit)
            {
                if (Native.GetForegroundWindow() != hwnd) return false;
                Native.PressKeys(Native.VK_RETURN);
                Thread.Sleep(250);
            }
            if (previous != null) SetClipboard(previous);
            return true;
        }

        internal static bool ClickNamedControl(AutomationElement win, string exactOrPartialName)
        {
            if (win == null || string.IsNullOrEmpty(exactOrPartialName)) return false;
            try
            {
                string want = exactOrPartialName.Trim().ToLowerInvariant();
                AutomationElement partial = null;
                foreach (AutomationElement e in win.FindAll(TreeScope.Descendants, System.Windows.Automation.Condition.TrueCondition))
                {
                    var ct = e.Current.ControlType;
                    if (ct != ControlType.Button && ct != ControlType.Hyperlink && ct != ControlType.ListItem && ct != ControlType.TreeItem) continue;
                    string n = (e.Current.Name ?? "").Trim();
                    if (n == "") continue;
                    if (n.Equals(exactOrPartialName, StringComparison.OrdinalIgnoreCase)) return InvokeElement(e);
                    if (partial == null && n.ToLowerInvariant().Contains(want)) partial = e;
                }
                if (partial != null) return InvokeElement(partial);
            }
            catch { }
            return false;
        }

        static bool InvokeElement(AutomationElement el)
        {
            object pattern;
            if (el.TryGetCurrentPattern(InvokePattern.Pattern, out pattern)) { ((InvokePattern)pattern).Invoke(); return true; }
            if (el.TryGetCurrentPattern(SelectionItemPattern.Pattern, out pattern)) { ((SelectionItemPattern)pattern).Select(); return true; }
            return false;
        }

        // Antigravity's prompt box is a Lexical editor with aria-label="Message input" and role="combobox".
        static AutomationElement FindPromptBox(AutomationElement win, int timeoutMs)
        {
            var cond = new OrCondition(
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit),
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ComboBox));
            var clock = Stopwatch.StartNew();
            do
            {
                try
                {
                    AutomationElement fallback = null;
                    foreach (AutomationElement e in win.FindAll(TreeScope.Descendants, cond))
                    {
                        var c = e.Current;
                        if (!c.IsKeyboardFocusable || !c.IsEnabled || c.IsOffscreen) continue;
                        string n = (c.Name ?? "").ToLowerInvariant();
                        if (n.Contains("message input")) return e;
                        if (fallback == null && (n.Contains("prompt") || n.Contains("message") || n.Contains("reply"))) fallback = e;
                    }
                    if (fallback != null) return fallback;
                }
                catch { }
                Thread.Sleep(150);
            } while (clock.ElapsedMilliseconds < timeoutMs);
            return null;
        }

        static DataObject GetClipboard()
        {
            try
            {
                var current = Clipboard.GetDataObject();
                if (current == null) return null;
                var copy = new DataObject();
                int kept = 0;
                foreach (string format in current.GetFormats(false))
                {
                    try
                    {
                        object value = current.GetData(format, false);
                        if (value == null) continue;
                        copy.SetData(format, value, false);
                        kept++;
                    }
                    catch { }
                }
                return kept > 0 ? copy : null;
            }
            catch { return null; }
        }

        static void SetClipboard(string text)
        {
            var data = new DataObject();
            data.SetText(text);
            SetClipboard(data);
        }

        static void SetClipboard(DataObject data)
        {
            data.SetData("ExcludeClipboardContentFromMonitorProcessing", new System.IO.MemoryStream(new byte[4]));
            data.SetData("CanIncludeInClipboardHistory", new System.IO.MemoryStream(BitConverter.GetBytes(0)));
            data.SetData("CanUploadToCloudClipboard", new System.IO.MemoryStream(BitConverter.GetBytes(0)));
            for (int i = 0; i < 5; i++)
            {
                try { Clipboard.SetDataObject(data, true); return; } catch { Thread.Sleep(50); }
            }
        }

        static void Fail(string message)
        {
            var app = Application.Current;
            if (app == null) return;
            app.Dispatcher.BeginInvoke(new Action(() => { if (Failed != null) Failed(message); }));
        }
    }
}
