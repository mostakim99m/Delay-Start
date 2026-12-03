// Entries + settings, stored in the same file as the Python version
// (%USERPROFILE%\.delayed_startup_manager.json), plus the launcher.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Suite.Core;

namespace DelayStart
{
    sealed class Entry
    {
        public string Id = Guid.NewGuid().ToString("N");
        public string Name = "", Path = "", Args = "";
        public int Delay = 10;
        public bool Enabled = true;

        public Entry Copy() => (Entry)MemberwiseClone();
    }

    sealed class DsmSettings
    {
        public bool MinimizeToTray = true;
        public bool StartMinimized = false;
        public bool StartWithWindows = false;
        public bool RunOnStartup = true;
    }

    sealed class DataStore
    {
        public static readonly string FilePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".delayed_startup_manager.json");

        public List<Entry> Entries = new List<Entry>();
        public DsmSettings Settings = new DsmSettings();
        public string LoadWarning;

        public static DataStore Load()
        {
            var store = new DataStore();
            if (!File.Exists(FilePath)) return store;
            try
            {
                var root = MiniJson.Obj(MiniJson.Parse(File.ReadAllText(FilePath)));
                foreach (var o in MiniJson.Arr(root.ContainsKey("entries") ? root["entries"] : null) ?? new List<object>())
                {
                    var d = MiniJson.Obj(o);
                    if (d == null) continue;
                    store.Entries.Add(new Entry
                    {
                        Id = MiniJson.GetString(d, "id", Guid.NewGuid().ToString("N")),
                        Name = MiniJson.GetString(d, "name", "Unnamed"),
                        Path = MiniJson.GetString(d, "path", ""),
                        Args = MiniJson.GetString(d, "args", ""),
                        Delay = MiniJson.GetInt(d, "delay", 0),
                        Enabled = MiniJson.GetBool(d, "enabled", true),
                    });
                }
                var s = MiniJson.Obj(root.ContainsKey("settings") ? root["settings"] : null);
                if (s != null)
                {
                    store.Settings.MinimizeToTray = MiniJson.GetBool(s, "minimize_to_tray", true);
                    store.Settings.StartMinimized = MiniJson.GetBool(s, "start_minimized", false);
                    store.Settings.StartWithWindows = MiniJson.GetBool(s, "start_with_windows", false);
                    store.Settings.RunOnStartup = MiniJson.GetBool(s, "run_on_startup", true);
                }
            }
            catch
            {
                // Never overwrite an unreadable file with an empty list — keep a copy.
                string backup = FilePath + DateTime.Now.ToString(".'broken'-yyyyMMdd-HHmmss");
                try { File.Copy(FilePath, backup, true); store.LoadWarning = "Data file was unreadable — a copy was saved as " + backup; }
                catch { store.LoadWarning = "Data file was unreadable."; }
            }
            return store;
        }

        public bool Save()
        {
            var entries = new List<object>();
            foreach (var e in Entries)
                entries.Add(new Dictionary<string, object>
                {
                    ["id"] = e.Id, ["name"] = e.Name, ["path"] = e.Path, ["args"] = e.Args,
                    ["delay"] = (double)e.Delay, ["enabled"] = e.Enabled,
                });
            var root = new Dictionary<string, object>
            {
                ["entries"] = entries,
                ["settings"] = new Dictionary<string, object>
                {
                    ["minimize_to_tray"] = Settings.MinimizeToTray,
                    ["start_minimized"] = Settings.StartMinimized,
                    ["start_with_windows"] = Settings.StartWithWindows,
                    ["run_on_startup"] = Settings.RunOnStartup,
                },
            };
            try
            {
                string tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, MiniJson.Serialize(root));
                if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null); else File.Move(tmp, FilePath);
                return true;
            }
            catch { return false; }
        }

        public Entry Find(string id) => Entries.Find(e => e.Id == id);
    }

    static class Launcher
    {
        /// <summary>Starts the program in its own folder. Returns a note for the log; throws on failure.</summary>
        public static string Start(Entry e)
        {
            string path = Environment.ExpandEnvironmentVariables((e.Path ?? "").Trim().Trim('"'));
            if (!File.Exists(path)) throw new FileNotFoundException("file not found: " + path);
            var plan = LaunchPlan.For(path, e.Args, FindPythonw());
            var psi = new ProcessStartInfo(plan.FileName, plan.Arguments)
            {
                WorkingDirectory = plan.WorkingDirectory,
                UseShellExecute = plan.UseShellExecute,
                CreateNoWindow = plan.Hidden,
            };
            if (plan.Hidden) psi.WindowStyle = ProcessWindowStyle.Hidden;
            using (Process.Start(psi)) { }
            return "";
        }

        static string pythonw;

        static string FindPythonw()
        {
            if (pythonw != null) return pythonw;
            var dirs = new List<string>((Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'));
            string progs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Python");
            try { if (Directory.Exists(progs)) dirs.AddRange(Directory.GetDirectories(progs)); } catch { }
            foreach (var d in dirs)
            {
                try
                {
                    string p = Path.Combine(d.Trim().Trim('"'), "pythonw.exe");
                    if (d.Trim().Length > 0 && File.Exists(p) && !p.ToLowerInvariant().Contains("windowsapps")) return pythonw = p;
                }
                catch { }
            }
            return pythonw = "pythonw.exe";
        }
    }
}
