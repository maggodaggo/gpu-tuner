// Seiten: Übersicht, Leistung, DLSS
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace GpuTuner
{
    // ===================================================================== Übersicht
    public class OverviewPage : Page
    {
        FlowLayoutPanel _cards;
        readonly Dictionary<string, Label> _vals = new Dictionary<string, Label>();
        Label _hint;
        Timer _timer;
        bool _busy;

        public OverviewPage()
        {
            Stack.Controls.Add(Theme.L(L.T("Übersicht"), Theme.H1));
            Stack.Controls.Add(Theme.Para(L.T("Live-Werte deiner Grafikkarte und eine Schnell-Optimierung mit einem Klick."), ContentWidth));

            _cards = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, WrapContents = true, AutoSize = true, Width = ContentWidth, MaximumSize = new Size(ContentWidth, 0), Margin = new Padding(0, 12, 0, 6), BackColor = Theme.Bg };
            foreach (var k in new[] { L.T("Temperatur"), L.T("GPU-Takt"), L.T("Speichertakt"), L.T("Verbrauch"), L.T("Auslastung"), L.T("Lüfter") }) AddTile(k);
            Stack.Controls.Add(_cards);

            var info = Theme.Section(Stack, L.T("Grafikkarte"), ContentWidth);
            foreach (var k in new[] { L.T("Modell"), L.T("Architektur"), L.T("Geräte-ID"), L.T("Grafikspeicher"), L.T("Treiber"), L.T("PCIe-Anbindung"), L.T("Resizable BAR"), L.T("Power-Limit"), L.T("Max. Boost-Takt") })
            {
                var row = new Panel { Width = ContentWidth - 40, Height = 24, BackColor = Color.Transparent, Margin = new Padding(0) };
                row.Controls.Add(new Label { Text = k, Font = Theme.Base, ForeColor = Theme.Dim, Location = new Point(0, 3), AutoSize = true });
                var v = new Label { Text = "–", Font = Theme.Base, ForeColor = Theme.Text, Location = new Point(200, 3), AutoSize = true };
                row.Controls.Add(v);
                _vals[k] = v;
                info.Controls.Add(row);
            }
            _hint = Theme.Para("", ContentWidth - 40, Theme.Warn);
            info.Controls.Add(_hint);

            var quick = Theme.Section(Stack, L.T("⚡ Schnell-Optimierung"), ContentWidth,
                L.T("Setzt in einem Schritt: alle ★-Empfehlungen aus \"Leistung\" global, Windows-Spielmodus, Hardware-GPU-Planung, Fenstermodus-Optimierung, Game-DVR aus und den Energiesparplan \"Höchstleistung\". ") +
                L.T("Vorher wird automatisch eine Komplettsicherung aller NVIDIA-Profile angelegt. DLSS und Freischalt-Optionen bleiben unverändert."));
            var go = Theme.Btn(L.T("Jetzt optimieren"), true);
            go.Click += (s, e) => QuickOptimize();
            var bench = Theme.Btn(L.T("Erst messen (A/B-Test im Benchmark)"));
            bench.Click += (s, e) => App.Form.ShowPage(typeof(BenchmarkPage));
            quick.Controls.Add(Theme.Row(go, bench));

            _timer = new Timer { Interval = 2000 };
            _timer.Tick += async (s, e) => await RefreshLive();
        }

        void AddTile(string name)
        {
            var p = new Panel { Width = 135, Height = 78, BackColor = Theme.Card, Margin = new Padding(0, 0, 8, 8) };
            p.Controls.Add(new Label { Text = name, Font = Theme.Small, ForeColor = Theme.Dim, Location = new Point(12, 10), AutoSize = true });
            var v = new Label { Text = "–", Font = Theme.Big, ForeColor = Theme.Text, Location = new Point(10, 30), AutoSize = true };
            p.Controls.Add(v);
            _vals["live:" + name] = v;
            _cards.Controls.Add(p);
        }

        public override void OnShown()
        {
            var g = App.Gpu;
            _vals[L.T("Modell")].Text = g.Name.Length > 0 ? g.Name : "–";
            _vals[L.T("Architektur")].Text = g.Arch;
            _vals[L.T("Geräte-ID")].Text = g.DeviceId != 0 ? "0x" + g.DeviceId.ToString("X4") : "–";
            _vals[L.T("Grafikspeicher")].Text = Theme.Fmt(g.VramMiB / 1024.0, L.T("GB"), "0.#");
            _vals[L.T("Treiber")].Text = g.Driver.Length > 0 ? g.Driver : (Nv.Available ? Nv.DriverVersion() : "–");
            _vals[L.T("PCIe-Anbindung")].Text = double.IsNaN(g.PcieGenCur) ? "–" :
                string.Format(L.T("Gen {0} x{1}  (max. Gen {2} x{3}; im Leerlauf taktet PCIe herunter)"), g.PcieGenCur, g.PcieWidthCur, g.PcieGenMax, g.PcieWidthMax);
            _vals[L.T("Resizable BAR")].Text = double.IsNaN(g.Bar1MiB) ? "–" : (g.RebarActive ? L.T("aktiv  (BAR1 = ") + g.Bar1MiB + L.T(" MiB)") : L.T("inaktiv  (BAR1 = ") + g.Bar1MiB + L.T(" MiB) – im BIOS \"Above 4G Decoding\" + \"Re-Size BAR\" einschalten"));
            _vals[L.T("Resizable BAR")].ForeColor = g.RebarActive ? Theme.Accent : (double.IsNaN(g.Bar1MiB) ? Theme.Text : Theme.Warn);
            _vals[L.T("Power-Limit")].Text = double.IsNaN(g.PowerLimit) ? "–" : string.Format(L.T("{0:0} W  (Standard {1:0} W, erlaubt {2:0}–{3:0} W)"), g.PowerLimit, g.PowerDefault, g.PowerMin, g.PowerMax);
            _vals[L.T("Max. Boost-Takt")].Text = Theme.Fmt(g.ClockMaxGr, L.T("MHz")) + L.T("  /  Speicher ") + Theme.Fmt(g.ClockMaxMem, L.T("MHz"));
            _hint.Text = (!Smi.Available ? L.T("nvidia-smi.exe wurde nicht gefunden – Live-Werte und Power-Limit sind nicht verfügbar. ") : "") +
                         (!Nv.Available ? L.T("NVAPI: ") + Nv.LoadError : "");
            _timer.Start();
            var _ = RefreshLive();
        }

        public override void OnHidden() { _timer.Stop(); }

        async Task RefreshLive()
        {
            if (_busy || !Smi.Available) return;
            _busy = true;
            try
            {
                var l = await Task.Run(() => Smi.GetLive());
                _vals[("live:" + L.T("Temperatur"))].Text = Theme.Fmt(l.Temp, L.T("°C"));
                _vals[("live:" + L.T("Temperatur"))].ForeColor = l.Temp >= 83 ? Theme.Bad : (l.Temp >= 75 ? Theme.Warn : Theme.Text);
                _vals[("live:" + L.T("GPU-Takt"))].Text = Theme.Fmt(l.ClockGr, "");
                _vals[("live:" + L.T("Speichertakt"))].Text = Theme.Fmt(l.ClockMem, "");
                _vals[("live:" + L.T("Verbrauch"))].Text = Theme.Fmt(l.Power, L.T("W"));
                _vals[("live:" + L.T("Auslastung"))].Text = Theme.Fmt(l.Util, "%");
                _vals[("live:" + L.T("Lüfter"))].Text = Theme.Fmt(l.Fan, "%");
            }
            finally { _busy = false; }
        }

        void QuickOptimize()
        {
            if (!Nv.Available) { App.Error(L.T("NVAPI nicht verfügbar:\n") + Nv.LoadError); return; }
            if (!App.Confirm(L.T("Schnell-Optimierung jetzt anwenden?\n\n• Treiber (global): alle ★-Empfehlungen aus \"Leistung\"\n• Windows: Spielmodus, HAGS, Fenstermodus-Optimierung, Game-DVR aus\n• Energiesparplan: Höchstleistung\n\nEine Komplettsicherung der NVIDIA-Profile wird vorher angelegt."))) return;
            var log = new List<string>();
            App.Try(() => { int n = SettingsTable.ApplyBestDirect(Catalog.Performance, DrsTarget.Global(), App.Gpu); log.Add("✔ " + n + L.T(" Treiber-Einstellungen global gesetzt")); }, L.T("Treiber-Einstellungen"));
            bool reboot = false;
            foreach (var tw in WinTweaks.All)
            {
                try
                {
                    bool? cur = tw.IsOn();
                    if (cur != true) { tw.Set(true); log.Add("✔ " + tw.Name); if (tw.NeedsReboot) reboot = true; }
                    else log.Add("• " + tw.Name + L.T(" (war schon aktiv)"));
                }
                catch (Exception ex) { log.Add("✖ " + tw.Name + ": " + ex.Message); }
            }
            string pc = WinTweaks.ActivateBest(false);
            log.Add(pc.Trim().Length == 0 ? L.T("✔ Energiesparplan Höchstleistung") : L.T("• Energiesparplan: ") + pc.Trim());
            if (reboot) log.Add(L.T("\nHinweis: Für die Hardware-GPU-Planung ist ein Neustart nötig."));
            App.Info(string.Join("\n", log));
            App.Status(L.T("Schnell-Optimierung abgeschlossen."), false);
        }
    }

    // ===================================================================== Leistung
    public class PerformancePage : Page
    {
        SettingsTable _table;
        Label _targetLbl;
        Button _apply;

        public PerformancePage()
        {
            Stack.Controls.Add(Theme.L(L.T("Leistung – Treiber-Einstellungen"), Theme.H1));
            _targetLbl = Theme.L("", Theme.Bold, Theme.Accent);
            Stack.Controls.Add(_targetLbl);
            Stack.Controls.Add(Theme.Para(L.T("Diese Werte entsprechen der NVIDIA-Systemsteuerung (\"3D-Einstellungen verwalten\"). Oben rechts wählst du, ob sie global oder nur für ein Spiel gelten. ") +
                L.T("Spielprofile überschreiben Global. Geänderte Zeilen werden grün markiert und erst mit \"Übernehmen\" geschrieben."), ContentWidth));

            var bar = Theme.Row();
            var best = Theme.Btn(L.T("★ Best Performance vorauswählen"));
            _apply = Theme.Btn(L.T("Übernehmen"), true);
            var reset = Theme.Btn(L.T("Alle auf Standard"));
            var reload = Theme.Btn(L.T("Neu laden"));
            bar.Controls.AddRange(new Control[] { best, _apply, reset, reload });
            foreach (Control c in bar.Controls) c.Margin = new Padding(0, 0, 8, 0);
            bar.Margin = new Padding(0, 10, 0, 10);
            Stack.Controls.Add(bar);

            _table = new SettingsTable(Catalog.Performance, ContentWidth) { Gpu = () => App.Gpu };
            _table.ChangedStateUpdated += UpdateApply;
            Stack.Controls.Add(_table);

            best.Click += (s, e) => _table.SelectBest();
            reset.Click += (s, e) => _table.SelectAllDefault();
            reload.Click += (s, e) => Reload();
            _apply.Click += (s, e) =>
            {
                int n = 0;
                if (App.Try(() => n = _table.Apply(App.Target), L.T("Übernehmen")))
                {
                    App.Status(n + L.T(" Einstellung(en) für ") + App.Target.Display + L.T(" gespeichert. Laufende Spiele bitte neu starten."), false);
                    Reload();
                }
            };
        }

        void UpdateApply() { int n = _table.ChangedCount; _apply.Text = n > 0 ? L.T("Übernehmen (") + n + ")" : L.T("Übernehmen"); }

        void Reload()
        {
            _targetLbl.Text = L.T("Ziel: ") + App.Target.Display;
            if (!Nv.Available) { _table.ShowUnavailable(Nv.LoadError); App.Status(L.T("NVAPI nicht verfügbar: ") + Nv.LoadError, true); return; }
            try { _table.LoadFrom(App.Target); }
            catch (Exception ex) { App.Status(L.T("Lesen fehlgeschlagen: ") + ex.Message, true); }
            UpdateApply();
        }

        public override void OnShown() { Reload(); }
        public override void OnTargetChanged() { Reload(); }
    }

    // ===================================================================== DLSS
    public class DlssPage : Page
    {
        SettingsTable _table;
        Label _targetLbl, _gpuNote;
        Button _apply;

        public DlssPage()
        {
            Stack.Controls.Add(Theme.L(L.T("DLSS – Override und Modell-Presets"), Theme.H1));
            _targetLbl = Theme.L("", Theme.Bold, Theme.Accent);
            Stack.Controls.Add(_targetLbl);
            Stack.Controls.Add(Theme.Para(L.T("Mit dem DLSS-Override nutzen Spiele das neueste DLSS-Modell aus dem Treiber, auch wenn sie mit einer alten DLSS-Version ausgeliefert wurden. ") +
                L.T("Das bringt vor allem bessere Bildqualität – oder du stellst im Spiel eine niedrigere DLSS-Stufe ein und bekommst bei gleicher Optik mehr FPS. ") +
                L.T("Am besten pro Spiel einstellen (oben rechts \"+ Spiel hinzufügen\"). DLSS muss im Spiel selbst aktiviert sein. Die Wirkung misst du unter \"Spiel messen\"."), ContentWidth));
            _gpuNote = Theme.Para("", ContentWidth, Theme.Warn, Theme.Base);
            Stack.Controls.Add(_gpuNote);

            var bar = Theme.Row();
            var rec = Theme.Btn(L.T("★ Empfehlung für meine GPU"));
            _apply = Theme.Btn(L.T("Übernehmen"), true);
            var reset = Theme.Btn(L.T("Alle auf Standard"));
            bar.Controls.AddRange(new Control[] { rec, _apply, reset });
            foreach (Control c in bar.Controls) c.Margin = new Padding(0, 0, 8, 0);
            bar.Margin = new Padding(0, 10, 0, 10);
            Stack.Controls.Add(bar);

            _table = new SettingsTable(Catalog.Dlss, ContentWidth) { Gpu = () => App.Gpu };
            _table.ChangedStateUpdated += () => { int n = _table.ChangedCount; _apply.Text = n > 0 ? L.T("Übernehmen (") + n + ")" : L.T("Übernehmen"); };
            _table.AfterWrite = (s, p, ch) =>
            {
                // Laut Profile Inspector braucht ein erzwungener Preset-Buchstabe "Forced Model Preset Profile = Custom".
                ulong v;
                if (ch.TryGetValue("dlss_sr_preset", out v) || ch.TryGetValue("dlss_rr_preset", out v))
                {
                    var sr = Drs.Read(s, p, Catalog.DLSS_SR_PRESET);
                    var rr = Drs.Read(s, p, Catalog.DLSS_RR_PRESET);
                    bool letter = (sr.InProfile && sr.Value >= 1 && sr.Value <= 15) || (rr.InProfile && rr.Value >= 1 && rr.Value <= 15);
                    bool latest = (sr.InProfile && sr.Value == 0x00FFFFFF) || (rr.InProfile && rr.Value == 0x00FFFFFF);
                    if (letter) Drs.Write(s, p, Catalog.DLSS_PRESET_PROFILE, 2);
                    else if (latest) Drs.Write(s, p, Catalog.DLSS_PRESET_PROFILE, 1);
                    else Drs.Reset(s, p, Catalog.DLSS_PRESET_PROFILE);
                }
            };
            Stack.Controls.Add(_table);

            var tips = Theme.Section(Stack, L.T("Welches Preset?"), ContentWidth);
            tips.Controls.Add(Theme.Para(
                L.T("• RTX 20/30: Preset K (Transformer Gen 1) – deutlich schärfer als die alten CNN-Modelle bei nur wenig Mehraufwand.\n") +
                L.T("• RTX 40/50: \"Neuestes Modell\" (aktuell Transformer Gen 2, Presets L/M).\n") +
                L.T("• Gen-2-Presets (L/M) laufen auf RTX 20/30 ohne FP8-Einheiten – das kostet dort spürbar FPS.\n") +
                L.T("• Tipp für mehr FPS: Override an + im Spiel DLSS \"Leistung\" statt \"Qualität\" – mit Preset K sieht \"Leistung\" oft so gut aus wie früher \"Qualität\".\n") +
                L.T("• Frame Generation gibt NVIDIA nur für RTX 40/50 frei – auf RTX 30 lässt sie sich per Treiber-Einstellung nicht aktivieren."),
                ContentWidth - 40, Theme.Text, Theme.Base));

            rec.Click += (s, e) => Recommend();
            reset.Click += (s, e) => _table.SelectAllDefault();
            _apply.Click += (s, e) =>
            {
                int n = 0;
                if (App.Try(() => n = _table.Apply(App.Target), L.T("Übernehmen")))
                {
                    App.Status(n + L.T(" DLSS-Einstellung(en) für ") + App.Target.Display + L.T(" gespeichert. Spiel neu starten."), false);
                    Reload();
                }
            };
        }

        void Recommend()
        {
            var g = App.Gpu;
            _table.Select("dlss_sr", 1);
            _table.Select("dlss_sr_mode", 3);
            _table.Select("dlaa", 0);
            _table.Select("dlss_rr", 1);
            bool newGen = g.HasFrameGen;
            _table.Select("dlss_sr_preset", newGen ? 0x00FFFFFFul : 11ul);
            _table.Select("dlss_rr_preset", newGen ? 0x00FFFFFFul : 4ul);
            if (newGen) _table.Select("dlss_fg", 1);
            App.Status(L.T("Empfehlung für ") + (g.Name.Length > 0 ? g.Name : L.T("deine GPU")) + L.T(" vorausgewählt – mit \"Übernehmen\" speichern."), false);
        }

        void Reload()
        {
            _targetLbl.Text = L.T("Ziel: ") + App.Target.Display;
            var g = App.Gpu;
            _gpuNote.Text = g.IsRtx30 ? L.T("Deine ") + g.Name + L.T(" unterstützt DLSS Super Resolution und Ray Reconstruction inkl. Transformer-Modellen. DLSS Frame Generation gibt NVIDIA nur für RTX 40/50 frei.") :
                            (App.Target.IsGlobal ? L.T("Hinweis: Global wirkt der Override auf alle Spiele. Bei Problemen in einem Spiel dort ein eigenes Profil mit \"Aus\" anlegen.") : "");
            if (!Nv.Available) { _table.ShowUnavailable(Nv.LoadError); App.Status(L.T("NVAPI nicht verfügbar: ") + Nv.LoadError, true); return; }
            try { _table.LoadFrom(App.Target); }
            catch (Exception ex) { App.Status(L.T("Lesen fehlgeschlagen: ") + ex.Message, true); }
        }

        public override void OnShown() { Reload(); }
        public override void OnTargetChanged() { Reload(); }
    }
}
