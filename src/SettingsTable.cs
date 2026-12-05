// Tabelle "Einstellung | Aktuell | Neuer Wert" für Treiber-Einstellungen.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace GpuTuner
{
    public class SettingsTable : FlowLayoutPanel
    {
        class RowCtl
        {
            public SettingDef Def;
            public Panel Panel;
            public Label Current, Origin;
            public ComboBox Combo;
            public int InitialIndex;
            public bool Disabled;
        }

        readonly List<SettingDef> _defs;
        readonly List<RowCtl> _rows = new List<RowCtl>();
        readonly ToolTip _tip = new ToolTip { AutoPopDelay = 20000 };
        public Func<GpuInfo> Gpu;
        /// <summary>Wird innerhalb der Schreib-Sitzung nach dem Setzen aufgerufen (Key → neuer Wert).</summary>
        public Action<IntPtr, IntPtr, Dictionary<string, ulong>> AfterWrite;
        public event Action ChangedStateUpdated;

        public SettingsTable(List<SettingDef> defs, int width)
        {
            _defs = defs;
            FlowDirection = FlowDirection.TopDown; WrapContents = false; AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
            BackColor = Theme.Bg; Margin = new Padding(0, 0, 0, 10);

            var head = new Panel { Width = width, Height = 26, BackColor = Theme.Bg, Margin = new Padding(0) };
            head.Controls.Add(new Label { Text = L.T("Einstellung"), Font = Theme.Small, ForeColor = Theme.Dim, Location = new Point(14, 6), AutoSize = true });
            head.Controls.Add(new Label { Text = L.T("Aktuell"), Font = Theme.Small, ForeColor = Theme.Dim, Location = new Point(width - 470, 6), AutoSize = true });
            head.Controls.Add(new Label { Text = L.T("Neuer Wert   (★ = empfohlen für Best Performance)"), Font = Theme.Small, ForeColor = Theme.Dim, Location = new Point(width - 290, 6), AutoSize = true });
            Controls.Add(head);

            bool alt = false;
            foreach (var d in defs)
            {
                var r = new RowCtl { Def = d };
                var p = new Panel { Width = width, BackColor = alt ? Theme.CardAlt : Theme.Card, Margin = new Padding(0, 0, 0, 1) };
                alt = !alt;
                var name = new Label { UseMnemonic = false, Text = d.Name + (d.Experimental ? L.T("  (experimentell)") : ""), Font = Theme.Bold, ForeColor = Theme.Text, Location = new Point(14, 8), AutoSize = true, BackColor = Color.Transparent };
                int helpW = width - 510;
                int helpH = TextRenderer.MeasureText(d.Help, Theme.Small, new Size(helpW, 0), TextFormatFlags.WordBreak).Height + 4;
                var help = new Label { UseMnemonic = false, Text = d.Help, Font = Theme.Small, ForeColor = Theme.Dim, Location = new Point(14, 30), AutoSize = false, Size = new Size(helpW, helpH), BackColor = Color.Transparent };
                r.Current = new Label { Text = "…", Font = Theme.Base, ForeColor = Theme.Text, Location = new Point(width - 470, 10), AutoSize = false, Size = new Size(175, 20), AutoEllipsis = true, BackColor = Color.Transparent };
                r.Origin = new Label { Text = "", Font = Theme.Small, ForeColor = Theme.Dim, Location = new Point(width - 470, 30), AutoSize = false, Size = new Size(175, 18), AutoEllipsis = true, BackColor = Color.Transparent };
                r.Combo = Theme.Combo(276);
                r.Combo.Location = new Point(width - 290, 8);
                r.Combo.DropDownWidth = 360;
                p.Controls.Add(name); p.Controls.Add(help); p.Controls.Add(r.Current); p.Controls.Add(r.Origin); p.Controls.Add(r.Combo);
                int h = 30 + helpH + 8;
                p.Height = Math.Max(h, 52);
                _tip.SetToolTip(name, d.Help);
                r.Panel = p;
                var rr = r;
                r.Combo.SelectedIndexChanged += (s, e) => MarkChanged(rr);
                _rows.Add(r);
                Controls.Add(p);
            }
        }

        void MarkChanged(RowCtl r)
        {
            bool ch = r.Combo.SelectedIndex != r.InitialIndex;
            r.Panel.BackColor = ch ? Theme.Changed : ((_rows.IndexOf(r) % 2 == 1) ? Theme.CardAlt : Theme.Card);
            if (ChangedStateUpdated != null) ChangedStateUpdated();
        }

        public int ChangedCount { get { int n = 0; foreach (var r in _rows) if (!r.Disabled && r.Combo.SelectedIndex != r.InitialIndex) n++; return n; } }

        static bool ArchOk(SettingDef d, GpuInfo g)
        {
            if (string.IsNullOrEmpty(d.MinArch) || g == null || g.Name.Length == 0) return true;
            if (d.MinArch == "ada") return g.HasFrameGen;
            if (d.MinArch == "blackwell") return g.Arch.StartsWith("Blackwell");
            return true;
        }

        public void LoadFrom(DrsTarget t)
        {
            var gpu = Gpu != null ? Gpu() : null;
            var states = new Dictionary<SettingDef, SettingState>();
            string err = null;
            try
            {
                Drs.Session(s =>
                {
                    IntPtr p = Drs.Resolve(s, t);
                    foreach (var d in _defs) states[d] = Drs.ReadDef(s, p, d);
                }, false);
            }
            catch (Exception ex) { err = ex.Message; }

            foreach (var r in _rows)
            {
                var d = r.Def;
                r.Combo.Items.Clear();
                SettingState st;
                states.TryGetValue(d, out st);
                if (st == null) st = new SettingState();
                bool inProfile = st.Found && (st.InProfile || (t.IsGlobal && st.Location != Nv.LOC_DEFAULT));

                r.Combo.Items.Add(new Opt(t.IsGlobal ? L.T("Treiber-Standard") : L.T("nicht gesetzt (erbt Global)"), Catalog.DEFAULT));
                foreach (var o in d.Options) r.Combo.Items.Add(new Opt(o.Label + (d.HasBest && d.Best == o.Value ? "  ★" : ""), o.Value));

                int sel = 0;
                if (inProfile)
                {
                    sel = -1;
                    for (int i = 1; i < r.Combo.Items.Count; i++) if (((Opt)r.Combo.Items[i]).Value == st.Value) { sel = i; break; }
                    if (sel < 0) { r.Combo.Items.Add(new Opt(d.LabelFor(st.Value) + L.T(" (aktuell)"), st.Value)); sel = r.Combo.Items.Count - 1; }
                }
                r.Combo.SelectedIndex = sel;
                r.InitialIndex = sel;

                string valText = st.Found ? d.LabelFor(st.Value).Replace(L.T(" (Standard)"), "") : L.T("Standard");
                r.Current.Text = err != null ? L.T("Fehler") : valText;
                r.Origin.Text = err != null ? "" : (!st.Found ? L.T("Treiber-Standard") : (t.IsGlobal && inProfile ? L.T("global gesetzt") : st.Origin));
                r.Current.ForeColor = inProfile ? Theme.Accent : Theme.Text;
                _tip.SetToolTip(r.Current, valText);

                r.Disabled = !ArchOk(d, gpu);
                r.Combo.Enabled = !r.Disabled && err == null;
                if (r.Disabled) { r.Current.Text = L.T("nicht verfügbar"); r.Origin.Text = L.T("GPU unterstützt es nicht"); r.Current.ForeColor = Theme.Dim; }
                MarkChanged(r);
            }
            if (err != null) throw new Exception(err);
        }

        /// <summary>Ohne NVAPI: Optionen anzeigen, aber alles sperren.</summary>
        public void ShowUnavailable(string reason)
        {
            foreach (var r in _rows)
            {
                r.Combo.Items.Clear();
                r.Combo.Items.Add(new Opt("–", Catalog.DEFAULT));
                foreach (var o in r.Def.Options) r.Combo.Items.Add(new Opt(o.Label + (r.Def.HasBest && r.Def.Best == o.Value ? "  ★" : ""), o.Value));
                r.Combo.SelectedIndex = 0;
                r.InitialIndex = 0;
                r.Combo.Enabled = false;
                r.Disabled = true;
                r.Current.Text = L.T("nicht lesbar");
                r.Origin.Text = "";
                r.Current.ForeColor = Theme.Dim;
                MarkChanged(r);
            }
        }

        public void SelectBest()
        {
            foreach (var r in _rows)
            {
                if (r.Disabled || !r.Def.HasBest) continue;
                for (int i = 0; i < r.Combo.Items.Count; i++)
                    if (((Opt)r.Combo.Items[i]).Value == r.Def.Best) { r.Combo.SelectedIndex = i; break; }
            }
        }

        public void Select(string key, ulong value)
        {
            foreach (var r in _rows)
            {
                if (r.Def.Key != key || r.Disabled) continue;
                for (int i = 0; i < r.Combo.Items.Count; i++)
                    if (((Opt)r.Combo.Items[i]).Value == value) { r.Combo.SelectedIndex = i; break; }
            }
        }

        public void SelectAllDefault() { foreach (var r in _rows) if (!r.Disabled) r.Combo.SelectedIndex = 0; }

        /// <summary>Schreibt alle geänderten Zeilen. Gibt die Anzahl zurück.</summary>
        public int Apply(DrsTarget t)
        {
            var changes = new Dictionary<string, ulong>();
            var defs = new List<SettingDef>();
            foreach (var r in _rows)
            {
                if (r.Disabled || r.Combo.SelectedIndex == r.InitialIndex || r.Combo.SelectedIndex < 0) continue;
                changes[r.Def.Key] = ((Opt)r.Combo.SelectedItem).Value;
                defs.Add(r.Def);
            }
            if (changes.Count == 0) return 0;
            Drs.EnsureInitialFullBackup();
            Drs.BackupTargetIfMissing(t);
            Drs.Session(s =>
            {
                IntPtr p = Drs.Resolve(s, t);
                foreach (var d in defs) Drs.WriteDef(s, p, d, changes[d.Key]);
                if (AfterWrite != null) AfterWrite(s, p, changes);
            }, true);
            return changes.Count;
        }

        /// <summary>Schreibt die Best-Performance-Werte direkt (ohne Anzeige), z. B. für die Schnell-Optimierung.</summary>
        public static int ApplyBestDirect(List<SettingDef> defs, DrsTarget t, GpuInfo g)
        {
            Drs.EnsureInitialFullBackup();
            Drs.BackupTargetIfMissing(t);
            int n = 0;
            Drs.Session(s =>
            {
                IntPtr p = Drs.Resolve(s, t);
                foreach (var d in defs)
                {
                    if (!d.HasBest || !ArchOk(d, g)) continue;
                    Drs.WriteDef(s, p, d, d.Best); n++;
                }
            }, true);
            return n;
        }
    }
}
