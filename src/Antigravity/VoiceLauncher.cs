using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Automation;
using Microsoft.Win32;

namespace AgyDock
{
    // Launches or brings up the Antigravity desktop app and checks microphone availability.
    static class VoiceLauncher
    {
        const string VoiceButton = "Use voice mode";
        static int running; // 1 while a launch is in progress

        public static void StartAsync(string newChatLink)
        {
            ThreadPool.QueueUserWorkItem(_ =>
            {
                if (Interlocked.Exchange(ref running, 1) == 1) return; // already handling a press
                try { Start(newChatLink); }
                catch (Exception e) { Log.Write("Voice: " + e.Message); }
                finally { Interlocked.Exchange(ref running, 0); }
            });
        }

        // A capture device exists and Windows isn't blocking apps from using it.
        public static bool HasMicrophone()
        {
            try
            {
                if (waveInGetNumDevs() == 0) return false;
                foreach (var hive in new[] { Registry.CurrentUser, Registry.LocalMachine })
                    using (var key = hive.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone"))
                        if (key != null && string.Equals(key.GetValue("Value") as string, "Deny", StringComparison.OrdinalIgnoreCase)) return false;
                return true;
            }
            catch { return true; }
        }

        static void Start(string newChatLink)
        {
            AgyWatcher.StartNewChatInAntigravity("", false, true);
        }

        public static string FindAntigravityExe()
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string progFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string[] candidates =
            {
                Path.Combine(localAppData, "Programs", "Antigravity", "Antigravity.exe"),
                Path.Combine(localAppData, "Antigravity", "Antigravity.exe"),
                Path.Combine(progFiles, "Antigravity", "Antigravity.exe"),
            };
            foreach (string c in candidates) { try { if (File.Exists(c)) return c; } catch { } }
            return null;
        }

        public static void OpenLink(string link)
        {
            try
            {
                string exe = FindAntigravityExe();
                if (exe != null && (string.IsNullOrEmpty(link) || link == "antigravity://open"))
                {
                    Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true });
                    return;
                }
                if (link == null || !link.StartsWith("antigravity://", StringComparison.OrdinalIgnoreCase))
                    link = "antigravity://open";
                Process.Start(new ProcessStartInfo(link) { UseShellExecute = true });
            }
            catch (Exception e)
            {
                Log.Write("OpenLink: " + e.Message);
            }
        }

        public static IntPtr WaitForAgyWindow(int timeoutMs)
        {
            for (int waited = 0; waited < timeoutMs; waited += 500)
            {
                Thread.Sleep(500);
                IntPtr h = Native.FindAgyWindow();
                if (h != IntPtr.Zero) { Thread.Sleep(1500); return h; }
            }
            return IntPtr.Zero;
        }

        [DllImport("winmm.dll")] static extern uint waveInGetNumDevs();
    }
}
