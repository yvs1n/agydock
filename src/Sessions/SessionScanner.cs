using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace AgyDock
{
    // Reads active sessions for Google Antigravity.
    // Antigravity maintains its conversation state and summaries in SQLite:
    //   ~/.gemini/antigravity/conversation_summaries.db (Desktop IDE)
    //   ~/.gemini/antigravity-cli/conversation_summaries.db (agy CLI)
    // We query this natively using Windows built-in winsqlite3.dll without external dependencies.
    // Also falls back to ~/.agent/sessions/<pid>.json if present.
    class SessionScanner
    {
        public class Entry
        {
            public string Id, Name, Cwd, Status;
            public int Pid;
            public bool Desktop;
            public DateTime StatusSince, Updated;
            public IntPtr Host; // terminal window running a CLI session (IntPtr.Zero if unknown)
        }

        static readonly string LegacyDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".agent", "sessions");
        static readonly string AgyDb = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".gemini", "antigravity", "conversation_summaries.db");
        static readonly string AgyCliDb = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".gemini", "antigravity-cli", "conversation_summaries.db");
        static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        volatile List<Entry> latest = new List<Entry>();
        readonly Dictionary<int, IntPtr> hosts = new Dictionary<int, IntPtr>();

        public List<Entry> Latest { get { return latest; } }

        public void Start()
        {
            new Thread(() =>
            {
                while (true)
                {
                    try { latest = Scan(); } catch (Exception e) { Log.Write("Session scan: " + e.Message); }
                    Thread.Sleep(1000);
                }
            }) { IsBackground = true, Name = "session scanner", Priority = ThreadPriority.BelowNormal }.Start();
        }

        public static class SqliteNative
        {
            [DllImport("winsqlite3.dll", EntryPoint = "sqlite3_open_v2", CallingConvention = CallingConvention.Cdecl)]
            public static extern int Open(byte[] filename, out IntPtr db, int flags, IntPtr vfs);

            [DllImport("winsqlite3.dll", EntryPoint = "sqlite3_prepare_v2", CallingConvention = CallingConvention.Cdecl)]
            public static extern int Prepare(IntPtr db, byte[] sql, int numBytes, out IntPtr stmt, IntPtr pzTail);

            [DllImport("winsqlite3.dll", EntryPoint = "sqlite3_step", CallingConvention = CallingConvention.Cdecl)]
            public static extern int Step(IntPtr stmt);

            [DllImport("winsqlite3.dll", EntryPoint = "sqlite3_column_text", CallingConvention = CallingConvention.Cdecl)]
            public static extern IntPtr ColumnText(IntPtr stmt, int col);

            [DllImport("winsqlite3.dll", EntryPoint = "sqlite3_column_int", CallingConvention = CallingConvention.Cdecl)]
            public static extern int ColumnInt(IntPtr stmt, int col);

            [DllImport("winsqlite3.dll", EntryPoint = "sqlite3_finalize", CallingConvention = CallingConvention.Cdecl)]
            public static extern int Finalize(IntPtr stmt);

            [DllImport("winsqlite3.dll", EntryPoint = "sqlite3_close", CallingConvention = CallingConvention.Cdecl)]
            public static extern int Close(IntPtr db);

            public const int SQLITE_OK = 0;
            public const int SQLITE_ROW = 100;
            public const int SQLITE_OPEN_READONLY = 1;

            public static string Utf8String(IntPtr ptr)
            {
                if (ptr == IntPtr.Zero) return "";
                int len = 0;
                while (Marshal.ReadByte(ptr, len) != 0) len++;
                if (len == 0) return "";
                byte[] bytes = new byte[len];
                Marshal.Copy(ptr, bytes, 0, len);
                return Encoding.UTF8.GetString(bytes);
            }
        }

        List<Entry> Scan()
        {
            var list = new List<Entry>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // 1. Antigravity Desktop sessions
            int agyDesktopPid = GetAgyDesktopPid();
            if (File.Exists(AgyDb))
            {
                ScanDb(AgyDb, list, seen, isDesktop: true, defaultPid: agyDesktopPid);
            }

            // 2. Antigravity CLI sessions
            int agyCliPid = GetAgyCliPid();
            if (File.Exists(AgyCliDb))
            {
                ScanDb(AgyCliDb, list, seen, isDesktop: false, defaultPid: agyCliPid);
            }

            // 3. Legacy file scanning (~/.agent/sessions/*.json)
            ScanLegacyFiles(list, seen);

            return list;
        }

        static int GetAgyDesktopPid()
        {
            try
            {
                var procs = Process.GetProcessesByName("Antigravity");
                if (procs.Length == 0) procs = Process.GetProcessesByName("antigravity");
                if (procs.Length > 0) return procs[0].Id;
            }
            catch { }
            return 0;
        }

        static int GetAgyCliPid()
        {
            try
            {
                var procs = Process.GetProcessesByName("agy");
                if (procs.Length > 0) return procs[0].Id;
            }
            catch { }
            return 0;
        }

        void ScanDb(string dbPath, List<Entry> list, HashSet<string> seen, bool isDesktop, int defaultPid)
        {
            IntPtr db;
            byte[] pathBytes = Encoding.UTF8.GetBytes(dbPath + "\0");
            if (SqliteNative.Open(pathBytes, out db, SqliteNative.SQLITE_OPEN_READONLY, IntPtr.Zero) != SqliteNative.SQLITE_OK)
                return;

            try
            {
                string query = "SELECT conversation_id, title, status, not_fully_idle, last_modified_time, workspace_uris, killed " +
                               "FROM conversation_summaries WHERE killed = 0 ORDER BY last_modified_time DESC LIMIT 30;\0";
                byte[] sqlBytes = Encoding.UTF8.GetBytes(query);
                IntPtr stmt;
                if (SqliteNative.Prepare(db, sqlBytes, sqlBytes.Length, out stmt, IntPtr.Zero) != SqliteNative.SQLITE_OK)
                    return;

                try
                {
                    DateTime now = DateTime.Now;
                    while (SqliteNative.Step(stmt) == SqliteNative.SQLITE_ROW)
                    {
                        string id = SqliteNative.Utf8String(SqliteNative.ColumnText(stmt, 0));
                        if (string.IsNullOrEmpty(id) || seen.Contains(id)) continue;

                        string title = SqliteNative.Utf8String(SqliteNative.ColumnText(stmt, 1));
                        string rawStatus = SqliteNative.Utf8String(SqliteNative.ColumnText(stmt, 2));
                        int notIdle = SqliteNative.ColumnInt(stmt, 3);
                        string lastModStr = SqliteNative.Utf8String(SqliteNative.ColumnText(stmt, 4));
                        string urisJson = SqliteNative.Utf8String(SqliteNative.ColumnText(stmt, 5));
                        int killed = SqliteNative.ColumnInt(stmt, 6);

                        if (killed != 0) continue;

                        bool isBusy = notIdle == 1 || rawStatus == "CASCADE_RUN_STATUS_RUNNING";

                        DateTime updated = DateTime.MinValue;
                        if (!string.IsNullOrEmpty(lastModStr))
                            DateTime.TryParse(lastModStr, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out updated);

                        // If not busy, only include sessions if the process is running and active recently (within 24 hours)
                        if (!isBusy)
                        {
                            if (defaultPid == 0) continue;
                            if (updated > DateTime.MinValue && (now - updated.ToLocalTime()).TotalHours > 24) continue;
                        }

                        seen.Add(id);
                        string cwd = CwdFromWorkspaceUris(urisJson);
                        var e = new Entry
                        {
                            Id = id,
                            Name = !string.IsNullOrEmpty(title) ? title : SessionBrief.Project(cwd),
                            Cwd = cwd,
                            Status = isBusy ? "busy" : "idle",
                            Pid = defaultPid,
                            Desktop = isDesktop,
                            StatusSince = updated > DateTime.MinValue ? updated.ToLocalTime() : now,
                            Updated = updated > DateTime.MinValue ? updated.ToLocalTime() : now,
                        };

                        if (!e.Desktop && defaultPid > 0)
                            e.Host = HostFor(defaultPid);

                        list.Add(e);
                    }
                }
                finally
                {
                    SqliteNative.Finalize(stmt);
                }
            }
            finally
            {
                SqliteNative.Close(db);
            }
        }

        public static string CwdFromWorkspaceUris(string urisJson)
        {
            if (string.IsNullOrEmpty(urisJson)) return "";
            try
            {
                var parsed = Json.Parse(urisJson);
                var list = parsed as System.Collections.IEnumerable;
                if (list != null)
                {
                    foreach (object item in list)
                    {
                        string uriStr = item as string;
                        if (!string.IsNullOrEmpty(uriStr))
                        {
                            string unescaped = Uri.UnescapeDataString(uriStr);
                            if (unescaped.StartsWith("file:///", StringComparison.OrdinalIgnoreCase))
                                unescaped = unescaped.Substring(8);
                            return unescaped.Replace('/', '\\');
                        }
                    }
                }
            }
            catch { }
            return "";
        }

        void ScanLegacyFiles(List<Entry> list, HashSet<string> seen)
        {
            if (!Directory.Exists(LegacyDir)) return;
            var alive = new HashSet<int>();

            foreach (string file in Directory.GetFiles(LegacyDir, "*.json"))
            {
                Dictionary<string, object> d;
                try
                {
                    var info = new FileInfo(file);
                    if (info.Length > 256 * 1024) continue;
                    using (var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (var r = new StreamReader(fs)) d = Json.ParseObject(r.ReadToEnd());
                }
                catch { continue; } // being written right now; next round
                if (d == null) continue;

                string id = Json.Str(d, "sessionId");
                if (string.IsNullOrEmpty(id) || seen.Contains(id)) continue;

                int pid = (int)Json.Long(d, "pid");
                if (pid <= 0 || !IsAlive(pid, Json.Str(d, "procStart"))) continue;
                alive.Add(pid);
                seen.Add(id);

                var e = new Entry
                {
                    Id = id,
                    Name = Json.Str(d, "name"),
                    Cwd = Json.Str(d, "cwd"),
                    Status = Json.Str(d, "status"),
                    Pid = pid,
                    Desktop = Json.Str(d, "entrypoint") == "agent-desktop" || Json.Str(d, "entrypoint") == "antigravity",
                    StatusSince = FromMs(Json.Long(d, "statusUpdatedAt")),
                    Updated = FromMs(Math.Max(Json.Long(d, "updatedAt"), Json.Long(d, "statusUpdatedAt"))),
                };
                if (!e.Desktop) e.Host = HostFor(pid);
                list.Add(e);
            }

            foreach (int pid in new List<int>(hosts.Keys)) if (!alive.Contains(pid)) hosts.Remove(pid);
        }

        IntPtr HostFor(int pid)
        {
            IntPtr h;
            if (hosts.TryGetValue(pid, out h) && (h == IntPtr.Zero || Native.IsWindow(h))) return h;
            h = TerminalFocus.FindHostWindow(pid);
            hosts[pid] = h;
            return h;
        }

        static bool IsAlive(int pid, string procStart)
        {
            try
            {
                using (var p = Process.GetProcessById(pid))
                {
                    string name = p.ProcessName.ToLowerInvariant();
                    if (name != "agent" && name != "node" && name != "bun" && name != "antigravity" && name != "agy") return false;
                    long expected;
                    if (long.TryParse(procStart, out expected) && expected > 0)
                    {
                        long actual = p.StartTime.ToFileTimeUtc();
                        if (Math.Abs(actual - expected) > TimeSpan.TicksPerSecond * 5) return false;
                    }
                    return !p.HasExited;
                }
            }
            catch { return false; } // gone, or not ours to look at
        }

        static DateTime FromMs(long ms)
        {
            return ms <= 0 ? DateTime.MinValue : Epoch.AddMilliseconds(ms).ToLocalTime();
        }
    }
}
