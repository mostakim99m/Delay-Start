// Delay Start: Add/Edit entry dialog, Settings dialog.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;
using Suite.Shared;

namespace DelayStart
{
    abstract class SectionDialog : DarkForm
    {
        protected readonly Panel Body;
        protected readonly Button SaveBtn;

        protected SectionDialog(string title, string header, int w, int h) : base(Palette.Dark)
        {
            Text = title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(w, h);

            var top = new Panel { Dock = DockStyle.Top, Height = 48, BackColor = P.Surface };
            var t = Ui.Label(header, P.Text, 12.5f, FontStyle.Bold);
            t.Location = new Point(20, 12);
            top.Controls.Add(t);

            var foot = new Panel { Dock = DockStyle.Bottom, Height = 56, BackColor = P.Bg };
            SaveBtn = Ui.Button(P, "  Save  ", P.Bg, P.Accent);
            var cancel = Ui.Button(P, "Cancel", P.Muted, P.Surface2);
            cancel.DialogResult = DialogResult.Cancel;
            foot.Controls.Add(SaveBtn);
            foot.Controls.Add(cancel);
            foot.Layout += (s, e) =>
            {
                SaveBtn.Location = new Point(foot.Width - 24 - SaveBtn.Width, (foot.Height - SaveBtn.Height) / 2);
                cancel.Location = new Point(SaveBtn.Left - 8 - cancel.Width, SaveBtn.Top);
            };
            foot.Paint += (s, e) => { using (var pen = new Pen(P.Border)) e.Graphics.DrawLine(pen, 0, 0, foot.Width, 0); };
            CancelButton = cancel;

            Body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(24, 14, 24, 8) };
            Controls.Add(Body);
            Controls.Add(foot);
            Controls.Add(top);
            Body.BringToFront();
        }
    }

    sealed class EntryDialog : SectionDialog
    {
        readonly TextBox name, path, args;
        readonly NumericUpDown delay;
        public Entry Result;

        public EntryDialog(Entry e) : base(e == null ? "Add Entry" : "Edit Entry", e == null ? "⊕  Add Entry" : "✎  Edit Entry", 540, 390)
        {
            e = e ?? new Entry { Delay = 10 };
            int y = 14;
            Label Field(string text)
            {
                var l = Ui.Label(text, P.Muted, 9f);
                l.Location = new Point(24, y);
                Body.Controls.Add(l);
                y += 20;
                return l;
            }
            Field("Name");
            name = new TextBox { Text = e.Name, Location = new Point(24, y), Width = 488 };
            Ui.StyleInput(name, P);
            Body.Controls.Add(name);
            y += 34;
            Field("Executable Path");
            path = new TextBox { Text = e.Path, Location = new Point(24, y), Width = 398 };
            Ui.StyleInput(path, P);
            path.Leave += (s, a) => AutoFill();
            Body.Controls.Add(path);
            var browse = Ui.Button(P, "Browse", P.Accent, P.AccentDim, true);
            browse.AutoSize = false;
            browse.SetBounds(430, y - 1, 82, 26);
            browse.Click += (s, a) => Browse();
            Body.Controls.Add(browse);
            y += 34;
            Field("Arguments  (optional)");
            args = new TextBox { Text = e.Args, Location = new Point(24, y), Width = 488 };
            Ui.StyleInput(args, P);
            Body.Controls.Add(args);
            y += 34;
            Field("Delay (seconds)");
            delay = new NumericUpDown { Minimum = 0, Maximum = 3600, Value = Math.Max(0, Math.Min(3600, e.Delay)), Location = new Point(24, y), Width = 90 };
            Ui.StyleInput(delay, P);
            Body.Controls.Add(delay);
            int x = 210;
            foreach (var (sec, txt) in new[] { (0, "0s"), (5, "5s"), (10, "10s"), (30, "30s"), (60, "1m"), (120, "2m") })
            {
                var b = Ui.Button(P, txt, P.Muted, P.Surface2, true);
                b.AutoSize = false;
                b.SetBounds(x, y - 1, 46, 26);
                int v = sec;
                b.Click += (s, a) => delay.Value = v;
                Body.Controls.Add(b);
                x += 51;
            }
            SaveBtn.Click += (s, a) => DoSave(e);
            AcceptButton = SaveBtn;
            FinishLayout();
        }

        void Browse()
        {
            using (var d = new OpenFileDialog
            {
                Title = "Select Program",
                Filter = "Programs (*.exe;*.lnk;*.bat;*.cmd;*.ps1;*.py;*.pyw)|*.exe;*.lnk;*.bat;*.cmd;*.ps1;*.py;*.pyw|All Files (*.*)|*.*",
                DereferenceLinks = false,
            })
            {
                if (d.ShowDialog(this) == DialogResult.OK) { path.Text = d.FileName; AutoFill(); }
            }
        }

        void AutoFill()
        {
            if (name.Text.Trim().Length > 0 || path.Text.Trim().Length == 0) return;
            string b = Path.GetFileNameWithoutExtension(path.Text.Trim().Trim('"')).Replace('_', ' ').Replace('-', ' ');
            var words = b.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < words.Length; i++)
                if (words[i] != words[i].ToUpperInvariant())
                    words[i] = char.ToUpperInvariant(words[i][0]) + words[i].Substring(1).ToLowerInvariant();
            name.Text = string.Join(" ", words);
        }

        void DoSave(Entry original)
        {
            if (name.Text.Trim().Length == 0) { DarkMessage.Show(this, P, "Error", "Name is required."); return; }
            if (path.Text.Trim().Length == 0) { DarkMessage.Show(this, P, "Error", "Path is required."); return; }
            Result = original.Copy();   // keeps id and enabled state
            Result.Name = name.Text.Trim();
            Result.Path = path.Text.Trim();
            Result.Args = args.Text.Trim();
            Result.Delay = (int)delay.Value;
            DialogResult = DialogResult.OK;
            Close();
        }
    }

    sealed class SettingsDialog : SectionDialog
    {
        readonly ToggleSwitch tray, startMin, withWindows, runAll;

        public SettingsDialog(DsmSettings s, bool registryStartup) : base("Settings", "⚙  Settings", 440, 430)
        {
            int y = 14;
            ToggleSwitch Row(string label, string desc, bool value, string note = null)
            {
                var l = Ui.Label(label, P.Text, 10f, FontStyle.Bold);
                l.Location = new Point(24, y);
                var d = Ui.Label(desc, P.Muted, 8.5f);
                d.Location = new Point(24, y + 22);
                Body.Controls.Add(l);
                Body.Controls.Add(d);
                int h = 42;
                if (note != null)
                {
                    var n = Ui.Label(note, P.Yellow, 8.5f);
                    n.Location = new Point(24, y + 40);
                    Body.Controls.Add(n);
                    h += 18;
                }
                var sw = new ToggleSwitch(P) { Checked = value, Location = new Point(368, y + 6) };
                Body.Controls.Add(sw);
                Body.Controls.Add(new Panel { BackColor = P.Border, Location = new Point(24, y + h + 6), Size = new Size(388, 1) });
                y += h + 20;
                return sw;
            }
            tray = Row("Minimize to Tray", "Close button hides the app to the system tray", s.MinimizeToTray);
            startMin = Row("Start Minimized", "App starts hidden in the system tray", s.StartMinimized);
            withWindows = Row("Start with Windows", "Launch automatically when you sign in", registryStartup, "Writes to HKCU\\...\\Run registry key");
            runAll = Row("Run All at Windows Startup", "Launch all enabled entries when the app starts with Windows", s.RunOnStartup,
                         "Opening the app yourself does not launch anything");
            SaveBtn.Click += (a, b) => { DialogResult = DialogResult.OK; Close(); };
            FinishLayout();
        }

        public DsmSettings Read(DsmSettings old) => new DsmSettings
        {
            MinimizeToTray = tray.Checked,
            StartMinimized = startMin.Checked,
            StartWithWindows = withWindows.Checked,
            RunOnStartup = runAll.Checked,
        };
    }
}
