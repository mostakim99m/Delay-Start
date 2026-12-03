// Delay Start (formerly Delayed Startup Manager) main window: entry list, console log, status bar,
// tray icon, and the delayed-launch countdowns.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Suite.Shared;

namespace DelayStart
{
    sealed class EntryRow : Panel
    {
        public readonly Label Status;
        readonly Label nameLbl;
        readonly Palette P;

        public static readonly Dictionary<string, (string Text, Color Color)> StatusLook = new Dictionary<string, (string, Color)>
        {
            ["idle"] = ("● Idle", Palette.Dark.Muted),
            ["waiting"] = ("◌ Waiting", Palette.Dark.Yellow),
            ["done"] = ("✓ Done", Palette.Dark.Accent),
            ["error"] = ("✗ Error", Palette.Dark.Red),
        };

        public EntryRow(Palette p, int idx, Entry e, string status, Action<bool> toggle, Action run, Action edit, Action delete)
        {
            P = p;
            Height = 46;
            Dock = DockStyle.Top;
            BackColor = idx % 2 == 1 ? P.Surface2 : P.Surface;
            var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 10, RowCount = 1, Padding = new Padding(8, 0, 8, 0) };
            foreach (var w in new float[] { 28, 50, 30, 150, 58, -1, 86, 34, 34, 34 })
                t.ColumnStyles.Add(w < 0 ? new ColumnStyle(SizeType.Percent, 100) : new ColumnStyle(SizeType.Absolute, w));
            t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            Label L(string text, Color c, Font f, ContentAlignment align = ContentAlignment.MiddleLeft) =>
                new Label { Text = text, ForeColor = c, Font = f, Dock = DockStyle.Fill, TextAlign = align, AutoEllipsis = true };

            t.Controls.Add(L((idx + 1).ToString(), P.Muted, Fonts.Mono(9f)), 0, 0);
            var chk = new ToggleSwitch(P) { Checked = e.Enabled, Anchor = AnchorStyles.None, Size = new Size(40, 22) };
            chk.CheckedChanged += (s, a) => { nameLbl.ForeColor = chk.Checked ? P.Text : P.Muted; toggle(chk.Checked); };
            t.Controls.Add(chk, 1, 0);
            t.Controls.Add(new PictureBox { Image = FileIcon(e.Path, p), SizeMode = PictureBoxSizeMode.Zoom, Size = new Size(22, 22),
                                            Anchor = AnchorStyles.None, BackColor = Color.Transparent }, 2, 0);
            nameLbl = L(e.Name, e.Enabled ? P.Text : P.Muted, Fonts.Ui(10f, FontStyle.Bold));
            t.Controls.Add(nameLbl, 3, 0);
            Color dc = e.Delay > 30 ? P.Yellow : e.Delay > 0 ? P.Green : P.Muted;
            var delay = L($"{e.Delay}s", dc, Fonts.Mono(9f, FontStyle.Bold), ContentAlignment.MiddleCenter);
            delay.BackColor = P.AccentDim;
            delay.Margin = new Padding(3, 11, 3, 11);
            t.Controls.Add(delay, 4, 0);
            var path = L(e.Path, P.Muted, Fonts.Mono(9f));
            new ToolTip().SetToolTip(path, e.Path);
            t.Controls.Add(path, 5, 0);
            var look = StatusLook.ContainsKey(status) ? StatusLook[status] : StatusLook["idle"];
            Status = L(look.Text, look.Color, Fonts.Ui(9.5f), ContentAlignment.MiddleCenter);
            t.Controls.Add(Status, 6, 0);
            int col = 7;
            foreach (var (txt, color, act) in new[] { ("▶", P.Green, run), ("✎", P.Accent, edit), ("✕", P.Red, delete) })
            {
                var b = Ui.Button(P, txt, color, P.AccentDim, true);
                b.AutoSize = false;
                b.Size = new Size(30, 28);
                b.Anchor = AnchorStyles.None;
                b.Click += (s, a) => act();
                t.Controls.Add(b, col++, 0);
            }
            Controls.Add(t);
        }

        static readonly Dictionary<string, Image> iconCache = new Dictionary<string, Image>(StringComparer.OrdinalIgnoreCase);

        /// <summary>The file's own icon (same as Explorer shows); a plain window icon if it can't be read.</summary>
        static Image FileIcon(string path, Palette p)
        {
            string f = Environment.ExpandEnvironmentVariables((path ?? "").Trim().Trim('"'));
            if (iconCache.TryGetValue(f, out var img)) return img;
            img = null;
            try
            {
                if (f != "" && System.IO.File.Exists(f))
                    using (var ico = Icon.ExtractAssociatedIcon(f)) img = new Bitmap(ico.ToBitmap(), 32, 32);
            }
            catch { }
            img = img ?? TrayMenu.Paint("window", p.Muted, 32);
            iconCache[f] = img;
            return img;
        }

        public void SetStatus(string status)
        {
            var look = StatusLook.ContainsKey(status) ? StatusLook[status] : StatusLook["idle"];
            Status.Text = look.Text;
            Status.ForeColor = look.Color;
        }
    }

    sealed class MainForm : DarkForm
    {
        public const string Version = "2.2";
        public const string AutostartFlag = "--autostart";
        const string StartupName = "DelayStart";
        public const string OldStartupName = "DelayedStartupManager";   // name before the rename (also the Python app)

        readonly DataStore store;
        readonly bool startedByWindows;
        readonly Dictionary<string, CancellationTokenSource> active = new Dictionary<string, CancellationTokenSource>();
        readonly Dictionary<string, string> status = new Dictionary<string, string>();
        readonly Dictionary<string, (string Name, int Left)> countdowns = new Dictionary<string, (string, int)>();
        readonly Dictionary<string, EntryRow> rows = new Dictionary<string, EntryRow>();
        readonly NotifyIcon tray;
        readonly Icon appIcon;
        readonly System.Windows.Forms.Timer clockTimer = new System.Windows.Forms.Timer { Interval = 1000 };
        bool quitting;

        Panel rowsHost;
        RichTextBox log;
        ToolStripStatusLabel statusLbl, clockLbl;

        public MainForm(DataStore store, bool startedByWindows) : base(Palette.Dark)
        {
            this.store = store;
            this.startedByWindows = startedByWindows;
            appIcon = AppIcons.ToIcon(AppIcons.Clock(64));
            Text = "Delay Start";
            Icon = appIcon;
            MinimumSize = new Size(800, 480);
            ClientSize = new Size(920, 580);

            BuildUi();
            Populate();

            tray = new NotifyIcon { Icon = appIcon, Text = "Delay Start", Visible = true, ContextMenuStrip = BuildTrayMenu() };
            tray.DoubleClick += (s, e) => ShowFromTray();
            clockTimer.Tick += (s, e) => clockLbl.Text = DateTime.Now.ToString("hh:mm:ss tt   dd MMM yyyy");
            clockTimer.Start();
            FinishLayout();

            Log($"Delay Start v{Version} ready.", P.Accent);
            if (store.LoadWarning != null) Log(store.LoadWarning, P.Yellow);

            if (store.Settings.StartMinimized) { WindowState = FormWindowState.Minimized; ShowInTaskbar = false; Log("Started minimized to tray.", P.Accent); }
        }

        public static string StartupCommand => StartupRegistry.CommandFor(Application.ExecutablePath, AutostartFlag);

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            // Move the startup entry from the old name ("DelayedStartupManager", also used by
            // the Python app) to the new one, then keep the command current.
            string oldReg = StartupRegistry.Get(OldStartupName);
            if (oldReg != null)
            {
                StartupRegistry.Set(OldStartupName, null);
                if (store.Settings.StartWithWindows) StartupRegistry.Set(StartupName, StartupCommand);
            }
            string reg = StartupRegistry.Get(StartupName);
            if (store.Settings.StartWithWindows && reg != null && reg != StartupCommand) StartupRegistry.Set(StartupName, StartupCommand);
            if (startedByWindows && store.Settings.RunOnStartup)
            {
                var t = new System.Windows.Forms.Timer { Interval = 500 };
                t.Tick += (s, a) => { t.Stop(); t.Dispose(); RunAll(); };
                t.Start();
            }
        }

        // ── layout ───────────────────────────────────────────────────────
        void BuildUi()
        {
            var header = new Panel { Dock = DockStyle.Top, Height = 58, BackColor = P.Surface };
            var icon = new PictureBox { Image = AppIcons.Clock(28), Size = new Size(28, 28), Location = new Point(18, 15) };
            var title = Ui.Label("Delay Start", P.Text, 13f, FontStyle.Bold);
            title.Location = new Point(54, 15);
            var ver = Ui.Label("v" + Version, P.Muted, 9f);
            ver.Location = new Point(title.Left + title.PreferredWidth + 6, 22);
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, WrapContents = false, Padding = new Padding(0, 13, 12, 0) };
            var runAll = Ui.Button(P, "▶  Run All", P.Bg, P.Green);
            runAll.Click += (s, e) => RunAll();
            var add = Ui.Button(P, "⊕  Add Entry", P.Bg, P.Accent);
            add.Click += (s, e) => OpenAdd();
            var set = Ui.Button(P, "⚙  Settings", P.Muted, P.Surface2);
            set.Click += (s, e) => OpenSettings();
            foreach (var b in new[] { runAll, add, set }) { b.Margin = new Padding(4, 0, 0, 0); buttons.Controls.Add(b); }
            header.Controls.Add(buttons);
            header.Controls.Add(icon);
            header.Controls.Add(title);
            header.Controls.Add(ver);

            var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterWidth = 3, BackColor = P.Border };
            split.Panel1.BackColor = P.Bg;
            split.Panel2.BackColor = P.Surface;

            var colHdr = new TableLayoutPanel { Dock = DockStyle.Top, Height = 28, ColumnCount = 8, BackColor = P.Surface2, Padding = new Padding(8, 0, 8, 0) };
            var cols = new (string, float)[] { ("#", 28), ("On", 50), ("", 30), ("Name", 150), ("Delay", 58), ("Path", -1), ("Status", 86), ("Actions", 102) };
            foreach (var (txt, w) in cols)
            {
                colHdr.ColumnStyles.Add(w < 0 ? new ColumnStyle(SizeType.Percent, 100) : new ColumnStyle(SizeType.Absolute, w));
                colHdr.Controls.Add(new Label { Text = txt, ForeColor = P.Muted, Font = Fonts.Ui(9f, FontStyle.Bold), Dock = DockStyle.Fill,
                                                TextAlign = ContentAlignment.MiddleCenter });
            }
            rowsHost = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = P.Bg };
            split.Panel1.Controls.Add(rowsHost);
            split.Panel1.Controls.Add(colHdr);
            rowsHost.BringToFront();

            var logHdr = new Panel { Dock = DockStyle.Top, Height = 28, BackColor = P.Surface2 };
            var lt = Ui.Label("  Console Output", P.Muted, 9f, FontStyle.Bold);
            lt.Location = new Point(8, 6);
            var clr = Ui.Label("Clear", P.Accent, 9f);
            clr.Cursor = Cursors.Hand;
            clr.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            clr.Click += (s, e) => log.Clear();
            logHdr.Controls.Add(lt);
            logHdr.Controls.Add(clr);
            logHdr.Layout += (s, e) => clr.Location = new Point(logHdr.Width - clr.Width - 12, 6);
            log = new RichTextBox { Dock = DockStyle.Fill, ReadOnly = true, BorderStyle = BorderStyle.None, BackColor = P.Bg, ForeColor = P.Muted, Font = Fonts.Mono(9f) };
            split.Panel2.Controls.Add(log);
            split.Panel2.Controls.Add(logHdr);
            log.BringToFront();

            var bar = new StatusStrip { BackColor = P.Surface2, SizingGrip = false };
            statusLbl = new ToolStripStatusLabel("Ready") { ForeColor = P.Muted, Spring = true, TextAlign = ContentAlignment.MiddleLeft };
            clockLbl = new ToolStripStatusLabel(DateTime.Now.ToString("hh:mm:ss tt   dd MMM yyyy")) { ForeColor = P.Muted };
            bar.Items.Add(statusLbl);
            bar.Items.Add(clockLbl);

            Controls.Add(split);
            Controls.Add(header);
            Controls.Add(bar);
            split.BringToFront();
            // Console gets a fixed, small height; the list gets the rest (also when resizing).
            // Set it once the window has its real size — when started minimized, Load runs
            // with a tiny window, which made the console far too tall.
            split.FixedPanel = FixedPanel.Panel2;
            bool splitDone = false;
            void FitSplit()
            {
                if (splitDone || WindowState == FormWindowState.Minimized || !Visible || split.Height < 300) return;
                try { split.SplitterDistance = split.Height - (int)(140 * Dpi); splitDone = true; } catch { }
            }
            Load += (s, e) => FitSplit();
            Resize += (s, e) => FitSplit();
            VisibleChanged += (s, e) => FitSplit();
        }

        ContextMenuStrip BuildTrayMenu()
        {
            var m = new TrayMenu(P);
            m.Add("Show Window", "window", P.Accent, ShowFromTray);
            m.Add("Run All", "play", P.Green, RunAll);
            m.Separator();
            m.Add("Settings", "gear", P.Muted, () => { ShowFromTray(); OpenSettings(); });
            m.Add("About", "info", P.Accent, () => DarkMessage.Show(Visible ? this : null, P, "About",
                $"Delay Start\nVersion {Version} · native Windows build\n\nDeveloped by Mostakim Alam", AppIcons.Clock(96)));
            m.Add("Quit", "close", P.Red, Quit);
            return m.Strip;
        }

        void Populate()
        {
            rowsHost.SuspendLayout();
            var old = new Control[rowsHost.Controls.Count];
            rowsHost.Controls.CopyTo(old, 0);
            rowsHost.Controls.Clear();
            foreach (var c in old) c.Dispose();
            rows.Clear();
            if (store.Entries.Count == 0)
            {
                rowsHost.Controls.Add(new Label
                {
                    Text = "\n\n  No startup entries yet.\n  Click  ⊕ Add Entry  to get started.",
                    ForeColor = P.Muted, Dock = DockStyle.Fill, Font = Fonts.Ui(10f),
                });
            }
            else
            {
                // Dock=Top stacks in reverse add order, so add from last to first.
                for (int i = store.Entries.Count - 1; i >= 0; i--)
                {
                    var e = store.Entries[i];
                    int idx = i;
                    string id = e.Id;
                    var row = new EntryRow(P, i, e, status.ContainsKey(id) ? status[id] : "idle",
                        on => ToggleEnabled(id, on), () => Launch(store.Find(id)), () => OpenEdit(id), () => Delete(id));
                    rows[id] = row;
                    rowsHost.Controls.Add(row);
                }
            }
            rowsHost.ResumeLayout();
        }

        /// <summary>Rebuild the list after the current click handler has returned
        /// (the clicked row's own button must not be disposed while it is running).</summary>
        void RefreshList() => BeginInvoke((Action)Populate);

        // ── actions ──────────────────────────────────────────────────────
        void ToggleEnabled(string id, bool on)
        {
            var e = store.Find(id);
            if (e == null) return;
            e.Enabled = on;
            store.Save();
            if (!on && active.TryGetValue(id, out var cts))
            {
                cts.Cancel();
                Log("Cancelled (disabled): " + e.Name, P.Yellow);
            }
        }

        void Delete(string id)
        {
            var e = store.Find(id);
            if (e == null) return;
            if (!DarkMessage.Ask(this, P, "Delete", $"Remove '{e.Name}'?", "Delete")) return;
            if (active.TryGetValue(id, out var cts)) cts.Cancel();
            store.Entries.Remove(e);
            store.Save();
            RefreshList();
            Log("Deleted: " + e.Name, P.Yellow);
        }

        void OpenAdd()
        {
            using (var d = new EntryDialog(null))
            {
                if (d.ShowDialog(this) != DialogResult.OK || d.Result == null) return;
                store.Entries.Add(d.Result);
                store.Save();
                RefreshList();
                Log($"Added: {d.Result.Name}  (delay {d.Result.Delay}s)", P.Accent);
            }
        }

        void OpenEdit(string id)
        {
            var e = store.Find(id);
            if (e == null) return;
            using (var d = new EntryDialog(e))
            {
                if (d.ShowDialog(this) != DialogResult.OK || d.Result == null) return;
                int i = store.Entries.IndexOf(e);
                if (i < 0) return;
                store.Entries[i] = d.Result;   // same id + enabled state
                store.Save();
                RefreshList();
                Log("Updated: " + d.Result.Name, P.Accent);
            }
        }

        void OpenSettings()
        {
            bool reg = StartupRegistry.Get(StartupName) != null;
            using (var d = new SettingsDialog(store.Settings, reg))
            {
                if (d.ShowDialog(Visible ? this : null) != DialogResult.OK) return;
                var n = d.Read(store.Settings);
                store.Settings = n;
                store.Save();
                if (n.StartWithWindows != reg)
                {
                    bool ok = StartupRegistry.Set(StartupName, n.StartWithWindows ? StartupCommand : null);
                    Log(ok ? $"Start with Windows {(n.StartWithWindows ? "enabled" : "disabled")}." : "Could not update the startup registry.",
                        ok ? P.Accent : P.Yellow);
                }
                Log("Settings saved.", P.Accent);
            }
        }

        // ── launching ────────────────────────────────────────────────────
        void RunAll()
        {
            var enabled = store.Entries.FindAll(e => e.Enabled);
            if (enabled.Count == 0) { Log("No enabled entries to run.", P.Yellow); return; }
            Log($"Starting {enabled.Count} entr{(enabled.Count == 1 ? "y" : "ies")}…", P.Accent);
            foreach (var e in enabled) Launch(e);
        }

        async void Launch(Entry e)
        {
            if (e == null) return;
            if (!e.Enabled) { Log("Skipped (disabled): " + e.Name, P.Yellow); return; }
            string id = e.Id, name = e.Name;
            if (active.ContainsKey(id)) { Log("Already waiting: " + name, P.Yellow); return; }
            var cts = new CancellationTokenSource();
            active[id] = cts;
            try
            {
                if (e.Delay > 0)
                {
                    Log($"Waiting {e.Delay}s → {name}", P.Accent);
                    SetStatus(id, "waiting");
                    for (int left = e.Delay; left > 0; left--)
                    {
                        countdowns[id] = (name, left);
                        UpdateStatusBar();
                        await Task.Delay(1000, cts.Token);
                    }
                    countdowns.Remove(id);
                }
                var cur = store.Find(id);
                if (cur == null) { Log("Cancelled (deleted): " + name, P.Yellow); return; }
                if (!cur.Enabled) { Log("Skipped (disabled): " + cur.Name, P.Yellow); SetStatus(id, "idle"); return; }
                Log("Launching: " + cur.Name, P.Accent);
                try
                {
                    string note = Launcher.Start(cur.Copy());
                    SetStatus(id, "done");
                    Log(("✓ Launched: " + cur.Name + " " + note).TrimEnd(), P.Green);
                }
                catch (Exception ex)
                {
                    SetStatus(id, "error");
                    Log($"✗ Error: {cur.Name}: {ex.Message}", P.Red);
                }
            }
            catch (TaskCanceledException)
            {
                SetStatus(id, "idle");
            }
            finally
            {
                active.Remove(id);
                countdowns.Remove(id);
                cts.Dispose();
                UpdateStatusBar();
            }
        }

        void SetStatus(string id, string st)
        {
            status[id] = st;
            if (rows.TryGetValue(id, out var row) && !row.IsDisposed) row.SetStatus(st);
        }

        void UpdateStatusBar()
        {
            if (countdowns.Count == 0) { statusLbl.Text = "Ready"; return; }
            (string Name, int Left) best = ("", int.MaxValue);
            foreach (var c in countdowns.Values) if (c.Left < best.Left) best = c;
            int more = countdowns.Count - 1;
            statusLbl.Text = $"{best.Name}: launching in {best.Left}s…" + (more > 0 ? $"  (+{more} more waiting)" : "");
        }

        void Log(string msg, Color color)
        {
            if (log == null || log.IsDisposed) return;
            log.SelectionStart = log.TextLength;
            log.SelectionColor = P.Muted;
            log.AppendText($"[{DateTime.Now:HH:mm:ss}] ");
            log.SelectionColor = color;
            log.AppendText(msg + "\n");
            log.ScrollToCaret();
        }

        // ── window / tray ────────────────────────────────────────────────
        void ShowFromTray()
        {
            ShowInTaskbar = true;
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (WindowState == FormWindowState.Minimized && !ShowInTaskbar) Hide();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!quitting && e.CloseReason == CloseReason.UserClosing && store.Settings.MinimizeToTray)
            {
                e.Cancel = true;
                Hide();
                Log("Minimized to tray.", P.Accent);
                return;
            }
            foreach (var c in active.Values) c.Cancel();
            tray.Visible = false;
            base.OnFormClosing(e);
        }

        void Quit()
        {
            quitting = true;
            Close();
            Application.Exit();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { clockTimer.Dispose(); tray.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
