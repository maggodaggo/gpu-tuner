// Hauptfenster: Kopfzeile mit Ziel-Profil, Navigation links, Seiten rechts, Statuszeile.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace GpuTuner
{
    public static class App
    {
        public static GpuInfo Gpu = new GpuInfo();
        public static DrsTarget Target = DrsTarget.Global();
        public static List<DrsTarget> Targets = new List<DrsTarget>();
        public static string PresentMonPath = "";
        public static int DisclaimerAccepted;
        public static string ChosenLang;
        public static Action<string, bool> Status = (m, e) => { };
        public static event Action TargetChanged;
        public static MainForm Form;
        public const string Version = "1.1.0";

        static string SettingsFile { get { return L.SettingsFile; } }

        public static void Load()
        {
            Targets.Clear();
            try
            {
                if (File.Exists(SettingsFile))
                    foreach (var l in File.ReadAllLines(SettingsFile, Encoding.UTF8))
                    {
                        if (l.StartsWith("presentmon=")) PresentMonPath = l.Substring(11);
                        else if (l.StartsWith("disclaimer=")) int.TryParse(l.Substring(11), out DisclaimerAccepted);
                        else if (l.StartsWith("target="))
                        {
                            var p = l.Substring(7).Split('|');
                            if (p[0].Length > 0) Targets.Add(new DrsTarget { ProfileName = p[0], ExeName = p.Length > 1 ? p[1] : "" });
                        }
                    }
            }
            catch { }
        }

        public static void Save()
        {
            try
            {
                var lines = new List<string> { "lang=" + (ChosenLang ?? L.Code), "disclaimer=" + DisclaimerAccepted, "presentmon=" + PresentMonPath };
                foreach (var t in Targets) lines.Add("target=" + t.ProfileName + "|" + (t.ExeName ?? ""));
                File.WriteAllLines(SettingsFile, lines, Encoding.UTF8);
            }
            catch { }
        }

        public static void SetTarget(DrsTarget t)
        {
            Target = t;
            if (TargetChanged != null) TargetChanged();
        }

        public static bool Confirm(string text, string title = "GPU Tuner")
        {
            return MessageBox.Show(Form, text, title, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
        }
        public static void Info(string text) { MessageBox.Show(Form, text, "GPU Tuner", MessageBoxButtons.OK, MessageBoxIcon.Information); }
        public static void Error(string text) { MessageBox.Show(Form, text, "GPU Tuner", MessageBoxButtons.OK, MessageBoxIcon.Warning); }

        /// <summary>Führt eine Aktion aus und zeigt Fehler verständlich an.</summary>
        public static bool Try(Action a, string what)
        {
            try { a(); return true; }
            catch (Exception ex) { Status(what + L.T(" fehlgeschlagen: ") + ex.Message, true); Error(what + L.T(" fehlgeschlagen:\n\n") + ex.Message); return false; }
        }
    }

    public class MainForm : Form
    {
        Panel _content;
        Label _status, _gpuLabel;
        ComboBox _target;
        bool _loadingTargets;
        readonly List<Button> _navButtons = new List<Button>();
        readonly List<Page> _pages = new List<Page>();
        Page _current;

        public MainForm()
        {
            App.Form = this;
            SuspendLayout();
            // Layout ist für 96 DPI entworfen; WinForms skaliert bei 125 %/150 % automatisch hoch.
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "GPU Tuner " + App.Version;
            BackColor = Theme.Bg; ForeColor = Theme.Text; Font = Theme.Base;
            ClientSize = new Size(1180, 800);
            MinimumSize = new Size(1000, 640);
            StartPosition = FormStartPosition.CenterScreen;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            // ---------- Statuszeile ----------
            var statusBar = new Panel { Dock = DockStyle.Bottom, Height = 28, BackColor = Theme.Side };
            _status = new Label { Dock = DockStyle.Fill, ForeColor = Theme.Dim, Font = Theme.Small, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(12, 0, 0, 0), Text = L.T("Bereit.") };
            statusBar.Controls.Add(_status);
            App.Status = (m, err) =>
            {
                if (InvokeRequired) { BeginInvoke(new Action(() => App.Status(m, err))); return; }
                _status.Text = DateTime.Now.ToString("HH:mm:ss") + "   " + m;
                _status.ForeColor = err ? Theme.Warn : Theme.Dim;
            };

            // ---------- Kopfzeile ----------
            var header = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = Theme.Side };
            var title = new Label { Text = "GPU Tuner", Font = Theme.H1, ForeColor = Theme.Accent, AutoSize = true, Location = new Point(18, 8) };
            _gpuLabel = new Label { Text = L.T("GPU wird erkannt …"), Font = Theme.Small, ForeColor = Theme.Dim, AutoSize = true, Location = new Point(20, 40) };
            header.Controls.Add(title); header.Controls.Add(_gpuLabel);

            var tl = new Label { Text = L.T("Ziel-Profil:"), Font = Theme.Bold, ForeColor = Theme.Text, AutoSize = true, Anchor = AnchorStyles.Top | AnchorStyles.Right };
            _target = Theme.Combo(330);
            _target.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _target.DropDownWidth = 420;
            var addBtn = Theme.Btn(L.T("+ Spiel hinzufügen …"));
            addBtn.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            var langBox = Theme.Combo(96);
            langBox.Items.AddRange(new object[] { "Deutsch", "English" });
            langBox.SelectedIndex = L.En ? 1 : 0;
            langBox.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            langBox.SelectedIndexChanged += (s, e) =>
            {
                string code = langBox.SelectedIndex == 1 ? "en" : "de";
                if (code == L.Code) return;
                App.ChosenLang = code;
                App.Save();
                Application.Restart();
                Environment.Exit(0);
            };
            header.Controls.Add(tl); header.Controls.Add(_target); header.Controls.Add(addBtn); header.Controls.Add(langBox);
            header.Resize += (s, e) =>
            {
                langBox.Location = new Point(header.Width - langBox.Width - 16, 20);
                addBtn.Location = new Point(langBox.Left - addBtn.Width - 10, 16);
                _target.Location = new Point(addBtn.Left - _target.Width - 10, 20);
                tl.Location = new Point(_target.Left - tl.Width - 8, 23);
            };
            _target.SelectedIndexChanged += (s, e) =>
            {
                if (_loadingTargets || _target.SelectedItem == null) return;
                App.SetTarget((DrsTarget)_target.SelectedItem);
            };
            addBtn.Click += (s, e) => AddGame();

            // ---------- Navigation ----------
            var nav = new Panel { Dock = DockStyle.Left, Width = 196, BackColor = Theme.Side, Padding = new Padding(0, 10, 0, 0) };
            _content = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg };

            AddPage(nav, L.T("Übersicht"), new OverviewPage());
            AddPage(nav, L.T("Leistung"), new PerformancePage());
            AddPage(nav, L.T("DLSS"), new DlssPage());
            AddPage(nav, L.T("Freischalten"), new UnlockPage());
            AddPage(nav, L.T("Windows"), new WindowsPage());
            AddPage(nav, L.T("Benchmark"), new BenchmarkPage());
            AddPage(nav, L.T("Spiel messen"), new GameMeasurePage());
            AddPage(nav, L.T("Sicherung"), new BackupPage());

            var ver = new Label { Text = "v" + App.Version + L.T("  ·  Änderungen sind\njederzeit umkehrbar\n(Reiter Sicherung)"), Font = Theme.Small, ForeColor = Theme.Dim, AutoSize = true, Dock = DockStyle.Bottom, Padding = new Padding(16, 0, 0, 12) };
            var disc = new Label { Text = "§  " + L.T("Haftungsausschluss"), AutoSize = false, Height = 26, Dock = DockStyle.Bottom, TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(14, 0, 0, 0), ForeColor = Theme.Dim, Font = new Font(Theme.Small, FontStyle.Underline), Cursor = Cursors.Hand, UseMnemonic = false };
            disc.MouseEnter += (s, e) => disc.ForeColor = Theme.Accent;
            disc.MouseLeave += (s, e) => disc.ForeColor = Theme.Dim;
            disc.Click += (s, e) => Disclaimer.Show(this, false);
            nav.Controls.Add(ver);
            nav.Controls.Add(disc);

            Controls.Add(_content);
            Controls.Add(nav);
            Controls.Add(header);
            Controls.Add(statusBar);

            App.TargetChanged += () => { if (_current != null) _current.OnTargetChanged(); App.Status(L.T("Ziel-Profil: ") + App.Target.Display, false); };
            Shown += (s, e) => Init();
            Drs.SkippedReported += list =>
            {
                var names = new List<string>();
                foreach (var id in list) { string n = Catalog.NameOf(id) + "  (0x" + id.ToString("X8") + ")"; if (!names.Contains(n)) names.Add(n); }
                App.Status(L.T("Gespeichert. ") + list.Count + L.T(" Einstellung(en) kennt dein Treiber nicht – übersprungen."), true);
                if (InvokeRequired) return;
                MessageBox.Show(this, L.T("Gespeichert.\n\nDiese Einstellung(en) kennt dein installierter Treiber nicht und wurden übersprungen:\n\n• ") +
                    string.Join(L.T("\n• "), names) + L.T("\n\nAlles andere wurde normal übernommen."), "GPU Tuner", MessageBoxButtons.OK, MessageBoxIcon.Information);
            };

            ResumeLayout(false);
            PerformLayout();

            // Fenster an den Bildschirm anpassen (z. B. 1080p mit 150 % Skalierung)
            var wa = Screen.PrimaryScreen.WorkingArea;
            MinimumSize = new Size(Math.Min(MinimumSize.Width, wa.Width), Math.Min(MinimumSize.Height, wa.Height));
            Size = new Size(Math.Min(Width, (int)(wa.Width * 0.96)), Math.Min(Height, (int)(wa.Height * 0.96)));
        }

        void AddPage(Panel nav, string text, Page page)
        {
            var b = new Button
            {
                Text = "   " + text, Dock = DockStyle.Top, Height = 42, FlatStyle = FlatStyle.Flat, TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = Theme.Text, BackColor = Theme.Side, Font = Theme.Base, Cursor = Cursors.Hand, UseVisualStyleBackColor = false
            };
            b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.MouseOverBackColor = Theme.Card;
            int idx = _pages.Count;
            b.Click += (s, e) => ShowPage(idx);
            _navButtons.Add(b);
            _pages.Add(page);
            page.Visible = false;
            _content.Controls.Add(page); // alle Seiten im Baum, damit die DPI-Skalierung sie erfasst
            nav.Controls.Add(b);
            b.BringToFront(); // Dock.Top: zuletzt hinzugefügte nach unten
        }

        public void ShowPage(int idx)
        {
            if (_current != null && _current != _pages[idx]) { _current.OnHidden(); _current.Visible = false; }
            _current = _pages[idx];
            _current.Visible = true;
            _current.BringToFront();
            for (int i = 0; i < _navButtons.Count; i++)
            {
                _navButtons[i].BackColor = i == idx ? Theme.Card : Theme.Side;
                _navButtons[i].ForeColor = i == idx ? Theme.Accent : Theme.Text;
                _navButtons[i].Font = i == idx ? Theme.Bold : Theme.Base;
            }
            try { _current.OnShown(); } catch (Exception ex) { App.Status(L.T("Fehler beim Laden: ") + ex.Message, true); }
            if (Mock.Enabled) try { System.IO.File.WriteAllLines(System.IO.Path.Combine(Drs.DataDir, "missing-translations.txt"), L.Missing); } catch { }
        }

        public void ShowPage(Type t) { for (int i = 0; i < _pages.Count; i++) if (_pages[i].GetType() == t) { ShowPage(i); return; } }

        async void Init()
        {
            App.Load();
            if (!Nv.Load())
                App.Status(L.T("NVAPI nicht verfügbar: ") + Nv.LoadError + L.T("  –  Treiber-Einstellungen sind deaktiviert."), true);
            RefreshTargets(App.Target);
            int startPage;
            ShowPage(int.TryParse(Environment.GetEnvironmentVariable("GT_PAGE"), out startPage) && startPage >= 0 && startPage < _pages.Count ? startPage : 0);
            App.Status(L.T("Lese GPU-Daten …"), false);
            App.Gpu = await Task.Run(() => Smi.GetInfo());
            string drv = Nv.Available ? Nv.DriverVersion() : App.Gpu.Driver;
            _gpuLabel.Text = App.Gpu.Name.Length > 0
                ? App.Gpu.Name + "   ·   " + App.Gpu.Arch + L.T("   ·   Treiber ") + (drv.Length > 0 ? drv : App.Gpu.Driver)
                : (Nv.Available ? L.T("NVIDIA-GPU (nvidia-smi nicht gefunden)   ·   Treiber ") + drv : L.T("Keine NVIDIA-GPU / kein NVIDIA-Treiber gefunden"));
            App.Status(App.Gpu.Name.Length > 0 ? L.T("Bereit.") : L.T("nvidia-smi nicht gefunden – Live-Werte und Power-Limit nicht verfügbar."), App.Gpu.Name.Length == 0);
            if (_current != null) _current.OnShown();
        }

        public void RefreshTargets(DrsTarget select)
        {
            _loadingTargets = true;
            _target.Items.Clear();
            var g = DrsTarget.Global();
            _target.Items.Add(g);
            int sel = 0;
            // Nur noch existierende Profile anzeigen
            var keep = new List<DrsTarget>();
            foreach (var t in App.Targets)
            {
                bool exists = true;
                if (Nv.Available) { try { exists = Drs.ProfileExists(t.ProfileName); } catch { } }
                if (!exists) continue;
                keep.Add(t);
                _target.Items.Add(t);
                if (select != null && !select.IsGlobal && select.ProfileName == t.ProfileName) sel = _target.Items.Count - 1;
            }
            if (keep.Count != App.Targets.Count) { App.Targets = keep; App.Save(); }
            _target.SelectedIndex = sel;
            App.Target = (DrsTarget)_target.SelectedItem;
            _loadingTargets = false;
        }

        void AddGame()
        {
            if (!Nv.Available) { App.Error(L.T("NVAPI ist nicht verfügbar:\n") + Nv.LoadError); return; }
            using (var d = new OpenFileDialog { Title = L.T("Spiel (.exe) auswählen"), Filter = L.T("Programme (*.exe)|*.exe") })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                DrsTarget t = null; bool created = false;
                if (!App.Try(() => { t = Drs.ProfileForExe(d.FileName, out created); }, L.T("Profil anlegen"))) return;
                App.Targets.RemoveAll(x => x.ProfileName == t.ProfileName);
                App.Targets.Add(t);
                App.Save();
                RefreshTargets(t);
                App.SetTarget(t);
                App.Status(created ? L.T("Neues Profil \"") + t.ProfileName + L.T("\" angelegt.") : L.T("Vorhandenes NVIDIA-Profil \"") + t.ProfileName + L.T("\" wird verwendet."), false);
            }
        }
    }
}
