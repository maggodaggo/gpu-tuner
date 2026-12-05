// Seiten: Freischalten, Windows, Benchmark, Spiel messen, Sicherung
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace GpuTuner
{
    // ===================================================================== Freischalten
    public class UnlockPage : Page
    {
        Label _plInfo, _plValue, _rebarState, _rebarProfile, _smState, _uefiDevice;
        TrackBar _pl;
        Button _rbOn;
        CheckBox _plAuto;
        bool _loading;

        public UnlockPage()
        {
            Stack.Controls.Add(Theme.L(L.T("Freischalten"), Theme.H1));
            Stack.Controls.Add(Theme.Para(L.T("Was sich bei einer GeForce per Software sicher freischalten lässt – innerhalb der Grenzen, die das Karten-BIOS erlaubt."), ContentWidth));

            // ---------- Power-Limit ----------
            var pl = Theme.Section(Stack, L.T("Power-Limit anheben"), ContentWidth,
                L.T("Mehr erlaubte Leistungsaufnahme = die GPU hält ihren Boost-Takt länger. Bringt je nach Karte 0–5 % mehr FPS, dafür mehr Wärme und Lüftergeräusch. ") +
                L.T("Das Maximum legt das BIOS deiner Karte fest – mehr ist per Software nicht möglich. Der Wert gilt bis zum Neustart; mit dem Häkchen unten wird er bei jeder Anmeldung neu gesetzt."));
            _plInfo = Theme.L("–", Theme.Base, Theme.Dim);
            pl.Controls.Add(_plInfo);
            _pl = new TrackBar { Width = 520, TickStyle = TickStyle.None, BackColor = Theme.Card, Margin = new Padding(0, 8, 0, 0) };
            _plValue = Theme.L("–", Theme.H2, Theme.Accent);
            _pl.ValueChanged += (s, e) => { if (!_loading) _plValue.Text = _pl.Value + L.T(" W"); };
            var r1 = Theme.Row(_pl, _plValue);
            pl.Controls.Add(r1);
            var bMax = Theme.Btn(L.T("Auf Maximum"));
            var bDef = Theme.Btn(L.T("Standard"));
            var bApply = Theme.Btn(L.T("Anwenden"), true);
            pl.Controls.Add(Theme.Row(bMax, bDef, bApply));
            _plAuto = Theme.Check(L.T("Bei jeder Windows-Anmeldung setzen (geplante Aufgabe)"));
            _plAuto.Margin = new Padding(0, 10, 0, 0);
            pl.Controls.Add(_plAuto);
            bMax.Click += (s, e) => { if (_pl.Enabled) _pl.Value = _pl.Maximum; };
            bDef.Click += (s, e) => { if (_pl.Enabled && !double.IsNaN(App.Gpu.PowerDefault)) _pl.Value = Clamp((int)Math.Round(App.Gpu.PowerDefault)); };
            bApply.Click += (s, e) => ApplyPowerLimit();

            // ---------- Resizable BAR ----------
            var rb = Theme.Section(Stack, L.T("Resizable BAR erzwingen"), ContentWidth,
                L.T("Resizable BAR lässt die CPU auf den ganzen Grafikspeicher zugreifen. NVIDIA schaltet es nur für eine Liste geprüfter Spiele ein. ") +
                L.T("Hier erzwingst du es für das gewählte Profil – das bringt in manchen Spielen 2–10 % (v. a. bei CPU-Limit), in wenigen kostet es Leistung. ") +
                L.T("Darum pro Spiel testen und am besten nicht global setzen. Voraussetzung: im BIOS \"Above 4G Decoding\" und \"Re-Size BAR Support\" an."));
            _rebarState = Theme.L("–", Theme.Base);
            _rebarProfile = Theme.L("–", Theme.Base, Theme.Dim);
            rb.Controls.Add(_rebarState); rb.Controls.Add(_rebarProfile);
            _rbOn = Theme.Btn(L.T("Für Ziel-Profil erzwingen"), true);
            var rbOn = _rbOn;
            var rbOff = Theme.Btn(L.T("Zurücksetzen"));
            rb.Controls.Add(Theme.Row(rbOn, rbOff));
            rbOn.Click += (s, e) => SetRebar(true);
            rbOff.Click += (s, e) => SetRebar(false);

            // ---------- Smooth Motion ----------
            var sm = Theme.Section(Stack, L.T("Smooth Motion (experimentell)"), ContentWidth,
                L.T("Treiberseitige Bildverdopplung für Spiele ohne DLSS Frame Generation. Offiziell gibt NVIDIA sie nur für RTX 40/50 frei – ob sie auf RTX 30 greift, ist nicht garantiert. ") +
                L.T("Mit \"Spiel messen\" siehst du sofort, ob es wirkt. Erhöht die Latenz etwas."));
            _smState = Theme.L("–", Theme.Base, Theme.Dim);
            sm.Controls.Add(_smState);
            var smOn = Theme.Btn(L.T("Für Ziel-Profil einschalten"));
            var smOff = Theme.Btn(L.T("Ausschalten"));
            sm.Controls.Add(Theme.Row(smOn, smOff));
            smOn.Click += (s, e) => SetSmooth(true);
            smOff.Click += (s, e) => SetSmooth(false);

            // ---------- UEFI-Unlock ----------
            var ue = Theme.Section(Stack, L.T("windows-gpu-unlock (UEFI) – nur Info"), ContentWidth);
            ue.Controls.Add(Theme.Para(
                L.T("Das GitHub-Projekt \"windows-gpu-unlock\" hebt per eigenem UEFI-Programm vor dem Windows-Start die Tensor-Kern-Drosselung der GeForce auf ") +
                L.T("(FP16/BF16/TF32 mit FP32-Akkumulation, im dokumentierten Test ca. 1,9× schneller). Das hilft bei KI-Rechenlast (ComfyUI, Stable Diffusion, LLMs) – ") +
                L.T("nicht in Spielen: Im erprobten Modus läuft die Karte \"headless\", also ohne Bildausgabe.\n\n") +
                L.T("GPU Tuner baut das bewusst nicht ein: Es braucht Secure Boot aus, ein komplett entschlüsseltes Laufwerk (BitLocker aus), eine eigene EFI-Partition, ") +
                L.T("selbst ausgelesene NVIDIA-Firmware-Dateien und muss für deine Kombination aus Karte und Mainboard selbst gebaut werden. Es gibt keine fertige EXE, ") +
                L.T("und laut Projekt kann das Bild nach einem Fehlschlag weg bleiben."), ContentWidth - 40, Theme.Text, Theme.Base));
            _uefiDevice = Theme.Para("", ContentWidth - 40, Theme.Warn, Theme.Base);
            ue.Controls.Add(_uefiDevice);
            var link = new LinkLabel { Text = L.T("Projekt auf GitHub öffnen"), AutoSize = true, LinkColor = Theme.Accent, ActiveLinkColor = Theme.Text, Font = Theme.Base, Margin = new Padding(0, 8, 0, 0) };
            link.LinkClicked += (s, e) => { try { Process.Start("https://github.com/windows-gpu-unlock/windows-gpu-unlock"); } catch { } };
            ue.Controls.Add(link);
        }

        int Clamp(int v) { return Math.Max(_pl.Minimum, Math.Min(_pl.Maximum, v)); }

        public override void OnShown()
        {
            _loading = true;
            var g = App.Gpu;
            if (double.IsNaN(g.PowerMin) || double.IsNaN(g.PowerMax) || g.PowerMax <= g.PowerMin)
            {
                _pl.Enabled = false;
                _plInfo.Text = Smi.Available ? L.T("Dein Treiber meldet keinen einstellbaren Bereich für das Power-Limit.") : L.T("nvidia-smi nicht gefunden.");
                _plValue.Text = "–";
            }
            else
            {
                _pl.Enabled = true;
                _pl.Minimum = (int)Math.Floor(g.PowerMin);
                _pl.Maximum = (int)Math.Ceiling(g.PowerMax);
                _pl.Value = Clamp((int)Math.Round(double.IsNaN(g.PowerLimit) ? g.PowerDefault : g.PowerLimit));
                _plValue.Text = _pl.Value + L.T(" W");
                _plInfo.Text = string.Format(L.T("Aktuell {0:0} W   ·   Standard {1:0} W   ·   erlaubt {2:0}–{3:0} W"), g.PowerLimit, g.PowerDefault, g.PowerMin, g.PowerMax) +
                               (g.PowerMax - g.PowerDefault < 1 ? L.T("\nDas BIOS deiner Karte erlaubt kein höheres Limit als den Standard.") : "");
            }
            _loading = false;
            Task.Run(() => WinTweaks.AutostartTaskExists()).ContinueWith(t => { _loading = true; _plAuto.Checked = t.Result; _loading = false; }, TaskScheduler.FromCurrentSynchronizationContext());

            _rebarState.Text = double.IsNaN(g.Bar1MiB) ? L.T("BIOS-Status: unbekannt") :
                (g.RebarActive ? L.T("BIOS-Status: Resizable BAR ist aktiv (BAR1 = ") + g.Bar1MiB + L.T(" MiB) ✔") : L.T("BIOS-Status: NICHT aktiv (BAR1 = ") + g.Bar1MiB + L.T(" MiB) – erzwingen wirkt erst nach Aktivierung im BIOS."));
            _rebarState.ForeColor = g.RebarActive ? Theme.Accent : Theme.Warn;
            bool biosOff = !double.IsNaN(g.Bar1MiB) && !g.RebarActive;
            _rbOn.Enabled = !biosOff;
            if (biosOff) _rebarState.Text = L.T("BIOS-Status: Resizable BAR ist AUS (BAR1 = ") + g.Bar1MiB + L.T(" MiB). Erzwingen ist erst möglich, wenn du es im Mainboard-BIOS einschaltest: ") +
                L.T("\"Above 4G Decoding\" = Enabled, \"Re-Size BAR Support\" = Enabled/Auto, \"CSM\" = Disabled (Windows muss im UEFI-Modus auf einer GPT-Platte laufen).");

            string dev;
            switch (g.DeviceId)
            {
                case 0x2484: dev = L.T("RTX 3070 (2484): Im Projekt gibt es einen Erfolgsbericht eines Mitwirkenden, Profil experimentell."); break;
                case 0x24C9: dev = L.T("RTX 3060 Ti (24c9): Im Projekt gibt es einen Erfolgsbericht eines Mitwirkenden, Profil experimentell."); break;
                case 0x2503: case 0x2504: case 0x2487: dev = L.T("RTX 3060: Im Projekt auf bestimmten Mainboards erfolgreich (nur Headless über USB-Start)."); break;
                case 0x2488: dev = L.T("RTX 3070 LHR (2488): Diese Geräte-ID ist im Projekt nicht dokumentiert."); break;
                default: dev = g.DeviceId != 0 ? L.T("Deine Geräte-ID 0x") + g.DeviceId.ToString("X4") + L.T(" ist im Projekt nicht als getestet aufgeführt.") : ""; break;
            }
            _uefiDevice.Text = dev.Length > 0 ? L.T("Deine Karte: ") + dev + L.T(" Erfolg gilt laut Projekt nur für exakt die getestete Karte + Mainboard-Kombination.") : "";
            ReadProfileStates();
        }

        public override void OnTargetChanged() { ReadProfileStates(); }

        void ReadProfileStates()
        {
            if (!Nv.Available) { _rebarProfile.Text = _smState.Text = L.T("NVAPI nicht verfügbar."); return; }
            try
            {
                Drs.Session(s =>
                {
                    IntPtr p = Drs.Resolve(s, App.Target);
                    var rb = Drs.Read(s, p, Catalog.RBAR_ENABLE);
                    var smv = Drs.Read(s, p, Catalog.SMOOTH_MOTION);
                    _rebarProfile.Text = L.T("Profil \"") + App.Target.Display + "\": " + (rb.Found && rb.Value == 1 ? L.T("Resizable BAR erzwungen") + (rb.InProfile ? "" : L.T(" (geerbt)")) : L.T("Treiber entscheidet (Standard)"));
                    _smState.Text = L.T("Profil \"") + App.Target.Display + "\": " + (smv.Found && smv.Value == 1 ? L.T("Smooth Motion an") + (smv.InProfile ? "" : L.T(" (geerbt)")) : L.T("aus"));
                }, false);
            }
            catch (Exception ex) { _rebarProfile.Text = L.T("Lesen fehlgeschlagen: ") + ex.Message; }
        }

        void ApplyPowerLimit()
        {
            if (!_pl.Enabled) return;
            int w = _pl.Value;
            string o = "";
            int rc = Smi.SetPowerLimit(w, out o);
            if (rc != 0) { App.Error(L.T("Power-Limit konnte nicht gesetzt werden:\n\n") + o); return; }
            string taskMsg = "";
            if (_plAuto.Checked) taskMsg = WinTweaks.CreateAutostartTask(Smi.ExePath, w);
            else if (WinTweaks.AutostartTaskExists()) taskMsg = WinTweaks.DeleteAutostartTask();
            if (taskMsg.StartsWith("Fehler")) App.Error(L.T("Power-Limit gesetzt, aber die Anmelde-Aufgabe konnte nicht angelegt werden:\n") + taskMsg.Substring(7));
            App.Gpu = Smi.GetInfo();
            OnShown();
            App.Status(L.T("Power-Limit auf ") + w + L.T(" W gesetzt") + (_plAuto.Checked ? L.T(" (wird bei jeder Anmeldung erneut gesetzt).") : L.T(" (gilt bis zum Neustart).")), false);
        }

        void SetRebar(bool on)
        {
            if (!Nv.Available) { App.Error(Nv.LoadError); return; }
            if (on && App.Target.IsGlobal && !App.Confirm(L.T("Resizable BAR wirklich GLOBAL für alle Spiele erzwingen?\n\nEinige Spiele laufen damit langsamer. Empfohlen ist, es pro Spiel zu testen."))) return;
            if (App.Try(() =>
            {
                Drs.EnsureInitialFullBackup();
                Drs.BackupTargetIfMissing(App.Target);
                Drs.Session(s =>
                {
                    IntPtr p = Drs.Resolve(s, App.Target);
                    if (on)
                    {
                        Drs.Write(s, p, Catalog.RBAR_ENABLE, 1);
                        Drs.Write(s, p, Catalog.RBAR_ENABLE_V2, 2);
                        Drs.Write(s, p, Catalog.RBAR_OPTIONS, 1);
                        Drs.Write(s, p, Catalog.RBAR_SIZE, 0x40000000UL); // 1 GB, wie bei NVIDIAs freigegebenen Spielen
                    }
                    else
                    {
                        Drs.Reset(s, p, Catalog.RBAR_ENABLE); Drs.Reset(s, p, Catalog.RBAR_ENABLE_V2);
                        Drs.Reset(s, p, Catalog.RBAR_OPTIONS); Drs.Reset(s, p, Catalog.RBAR_SIZE);
                    }
                }, true);
            }, L.T("Resizable BAR")))
            {
                bool allSkipped = on && Drs.Skipped.Contains(Catalog.RBAR_ENABLE) && Drs.Skipped.Contains(Catalog.RBAR_OPTIONS);
                if (allSkipped) App.Error(L.T("Dein Treiber nimmt die Resizable-BAR-Profilwerte nicht an – erzwingen ist mit dieser Treiberversion nicht möglich."));
                else App.Status(on ? L.T("Resizable BAR für ") + App.Target.Display + L.T(" erzwungen. Spiel neu starten.") : L.T("Resizable BAR zurückgesetzt."), false);
                ReadProfileStates();
            }
        }

        void SetSmooth(bool on)
        {
            if (!Nv.Available) { App.Error(Nv.LoadError); return; }
            if (App.Try(() =>
            {
                Drs.EnsureInitialFullBackup();
                Drs.BackupTargetIfMissing(App.Target);
                Drs.Session(s =>
                {
                    IntPtr p = Drs.Resolve(s, App.Target);
                    if (on) { Drs.Write(s, p, Catalog.SMOOTH_MOTION, 1); Drs.Write(s, p, Catalog.SMOOTH_MOTION_APIS, 7); }
                    else { Drs.Reset(s, p, Catalog.SMOOTH_MOTION); Drs.Reset(s, p, Catalog.SMOOTH_MOTION_APIS); }
                }, true);
            }, L.T("Smooth Motion")))
            {
                if (on && Drs.Skipped.Contains(Catalog.SMOOTH_MOTION)) App.Error(L.T("Dein Treiber bietet Smooth Motion für diese Grafikkarte nicht an – die Einstellung wurde nicht übernommen."));
                else App.Status(on ? L.T("Smooth Motion für ") + App.Target.Display + L.T(" eingeschaltet (experimentell).") : L.T("Smooth Motion ausgeschaltet."), false);
                ReadProfileStates();
            }
        }
    }

    // ===================================================================== Windows
    public class WindowsPage : Page
    {
        readonly Dictionary<string, CheckBox> _checks = new Dictionary<string, CheckBox>();
        readonly Dictionary<string, bool> _initial = new Dictionary<string, bool>();
        ComboBox _plans;

        public WindowsPage()
        {
            Stack.Controls.Add(Theme.L(L.T("Windows-Einstellungen für Spiele"), Theme.H1));
            Stack.Controls.Add(Theme.Para(L.T("Systemeinstellungen, die mit der Grafikkarte zusammenspielen. Häkchen setzen und \"Übernehmen\" klicken."), ContentWidth));

            var sec = Theme.Section(Stack, L.T("Grafik & Spiele"), ContentWidth);
            foreach (var t in WinTweaks.All)
            {
                var c = Theme.Check(t.Name + (t.NeedsReboot ? L.T("   (Neustart nötig)") : ""));
                c.Font = Theme.Bold;
                c.Margin = new Padding(0, 10, 0, 0);
                sec.Controls.Add(c);
                var h = Theme.Para(t.Help, ContentWidth - 70);
                h.Margin = new Padding(22, 0, 0, 0);
                sec.Controls.Add(h);
                _checks[t.Key] = c;
            }
            var apply = Theme.Btn(L.T("Übernehmen"), true);
            apply.Margin = new Padding(0, 14, 0, 0);
            sec.Controls.Add(apply);
            apply.Click += (s, e) => Apply();

            var pw = Theme.Section(Stack, L.T("Energiesparplan"), ContentWidth,
                L.T("\"Höchstleistung\" verhindert, dass CPU und PCIe-Link in Spielen heruntertakten. \"Ultimative Leistung\" geht noch einen Schritt weiter (sinnvoll für Desktop-PCs, nicht für Laptops im Akkubetrieb)."));
            _plans = Theme.Combo(380);
            var act = Theme.Btn(L.T("Aktivieren"));
            var high = Theme.Btn(L.T("Höchstleistung"), true);
            var ult = Theme.Btn(L.T("Ultimative Leistung"));
            pw.Controls.Add(Theme.Row(_plans, act));
            pw.Controls.Add(Theme.Row(high, ult));
            act.Click += (s, e) => { var p = _plans.SelectedItem as WinTweaks.Plan; if (p != null) Done(WinTweaks.ActivatePlan(p.Guid)); };
            high.Click += (s, e) => Done(WinTweaks.ActivateBest(false));
            ult.Click += (s, e) => Done(WinTweaks.ActivateBest(true));
        }

        void Done(string output)
        {
            LoadPlans();
            var active = _plans.Items.Cast<WinTweaks.Plan>().FirstOrDefault(p => p.Active);
            App.Status(L.T("Energiesparplan: ") + (active != null ? active.Name : output.Trim()), false);
        }

        void LoadPlans()
        {
            _plans.Items.Clear();
            foreach (var p in WinTweaks.Plans()) _plans.Items.Add(p);
            for (int i = 0; i < _plans.Items.Count; i++) if (((WinTweaks.Plan)_plans.Items[i]).Active) _plans.SelectedIndex = i;
        }

        public override void OnShown()
        {
            foreach (var t in WinTweaks.All)
            {
                bool? on = null;
                try { on = t.IsOn(); } catch { }
                _checks[t.Key].Checked = on == true;
                _initial[t.Key] = on == true;
            }
            LoadPlans();
        }

        void Apply()
        {
            var log = new List<string>();
            bool reboot = false;
            foreach (var t in WinTweaks.All)
            {
                bool want = _checks[t.Key].Checked;
                if (want == _initial[t.Key]) continue;
                try { t.Set(want); log.Add((want ? L.T("✔ an: ") : L.T("✖ aus: ")) + t.Name); if (t.NeedsReboot) reboot = true; }
                catch (Exception ex) { log.Add(L.T("Fehler bei ") + t.Name + ": " + ex.Message); }
            }
            if (log.Count == 0) { App.Status(L.T("Keine Änderungen."), false); return; }
            if (reboot) log.Add(L.T("\nBitte Windows neu starten, damit die GPU-Planung wirksam wird."));
            App.Info(string.Join("\n", log));
            OnShown();
        }
    }

    // ===================================================================== Benchmark
    public class BenchmarkPage : Page
    {
        ComboBox _res, _dur;
        TextBox _label;
        Button _run, _ab, _del;
        ListView _list;
        Label _cmp, _note;
        BarChart _chart;
        List<BenchResult> _history = new List<BenchResult>();
        bool _running;

        public BenchmarkPage()
        {
            Stack.Controls.Add(Theme.L(L.T("Benchmark"), Theme.H1));
            Stack.Controls.Add(Theme.Para(L.T("Ein eingebauter DirectX-11-Test (Raymarching-Szene mit vielen Lichtberechnungen und anisotrop gefilterter Bodentextur) misst Ø FPS und 1 % Low. ") +
                L.T("Vor jedem Lauf übernimmt der Benchmark automatisch die Treiber-Einstellungen des oben gewählten Ziel-Profils. ") +
                L.T("Er zeigt die Wirkung von Energiemodus, Texturfilterung, Power-Limit, Takt und Temperatur. DLSS-Effekte lassen sich nur in echten Spielen messen (\"Spiel messen\")."), ContentWidth));

            var sec = Theme.Section(Stack, L.T("Test starten"), ContentWidth);
            _res = Theme.Combo(150); _res.Items.AddRange(new object[] { "1920×1080", "2560×1440", "3840×2160" }); _res.SelectedIndex = 1;
            _dur = Theme.Combo(110); _dur.Items.AddRange(new object[] { L.T("20 s"), L.T("30 s"), L.T("60 s") }); _dur.SelectedIndex = 1;
            _label = new TextBox { Width = 220, BackColor = Theme.CardAlt, ForeColor = Theme.Text, BorderStyle = BorderStyle.FixedSingle, Font = Theme.Base, Text = "" };
            sec.Controls.Add(Theme.Row(Theme.L(L.T("Auflösung"), Theme.Base, Theme.Dim), _res, Theme.L(L.T("Dauer"), Theme.Base, Theme.Dim), _dur, Theme.L(L.T("Bezeichnung"), Theme.Base, Theme.Dim), _label));
            _run = Theme.Btn(L.T("▶ Benchmark starten"), true);
            _ab = Theme.Btn(L.T("A/B-Test: vorher → Best Performance → nachher"));
            sec.Controls.Add(Theme.Row(_run, _ab));
            _note = Theme.Para(L.T("Tipp: Für vergleichbare Werte Browser/Videos schließen und nach einem Lauf kurz warten, damit die Karte gleich warm startet. Schwankungen von ±1–2 % sind normal."), ContentWidth - 40);
            sec.Controls.Add(_note);

            var res = Theme.Section(Stack, L.T("Ergebnisse"), ContentWidth, L.T("Zwei oder mehr Zeilen markieren (Strg + Klick) zum Vergleichen."));
            _list = new ListView
            {
                View = View.Details, FullRowSelect = true, Width = ContentWidth - 34, Height = 220, BackColor = Theme.CardAlt, ForeColor = Theme.Text,
                BorderStyle = BorderStyle.None, Font = Theme.Base, HideSelection = false, MultiSelect = true
            };
            foreach (var c in new[] { L.T("Zeit:104"), L.T("Art:78"), L.T("Bezeichnung:114"), L.T("Profil / Spiel:128"), L.T("Auflösung:78"), L.T("Ø FPS:56"), L.T("1% Low:56"), L.T("0,1% Low:62"), L.T("Ø Takt:52"), L.T("°C:40"), L.T("Ø W:44") })
            {
                var p = c.Split(':');
                _list.Columns.Add(p[0], int.Parse(p[1]));
            }
            res.Controls.Add(_list);
            _cmp = Theme.L("", Theme.Base, Theme.Text);
            _cmp.MaximumSize = new Size(ContentWidth - 40, 0);
            _cmp.Margin = new Padding(0, 8, 0, 0);
            res.Controls.Add(_cmp);
            _chart = new BarChart { Width = ContentWidth - 34, Height = 200, Margin = new Padding(0, 8, 0, 0) };
            res.Controls.Add(_chart);
            _del = Theme.Btn(L.T("Markierte löschen"));
            var open = Theme.Btn(L.T("CSV öffnen"));
            res.Controls.Add(Theme.Row(_del, open));

            _list.SelectedIndexChanged += (s, e) => Compare();
            _del.Click += (s, e) => DeleteSelected();
            open.Click += (s, e) => { try { Bench.SaveHistory(_history); Process.Start(Bench.HistoryFile); } catch (Exception ex) { App.Error(ex.Message); } };
            _run.Click += async (s, e) => await RunOne(_label.Text.Trim().Length > 0 ? _label.Text.Trim() : L.T("Test"));
            _ab.Click += async (s, e) => await RunAB();
        }

        public override void OnShown()
        {
            _history = Bench.LoadHistory();
            Fill();
        }

        void Fill()
        {
            _list.BeginUpdate();
            _list.Items.Clear();
            for (int i = _history.Count - 1; i >= 0; i--)
            {
                var r = _history[i];
                var it = new ListViewItem(new[]
                {
                    r.When.ToString("dd.MM. HH:mm:ss"), r.Kind, r.Label, r.Source, r.Resolution,
                    Theme.Fmt(r.AvgFps, "", "0.0"), Theme.Fmt(r.Low1, "", "0.0"), Theme.Fmt(r.Low01, "", "0.0"),
                    Theme.Fmt(r.AvgClock, ""), Theme.Fmt(r.MaxTemp, ""), Theme.Fmt(r.AvgPower, "")
                }) { Tag = r, BackColor = Theme.CardAlt, ForeColor = Theme.Text };
                _list.Items.Add(it);
            }
            _list.EndUpdate();
            Compare();
        }

        void Compare()
        {
            var sel = _list.SelectedItems.Cast<ListViewItem>().Select(i => (BenchResult)i.Tag).OrderBy(r => r.When).ToList();
            bool auto = sel.Count < 2;
            if (auto)
            {
                // Ohne Auswahl: Diagramm = letzte 6 Ergebnisse; Vergleich = letzte zwei gleichartigen Messungen
                _chart.SetData(_history.Skip(Math.Max(0, _history.Count - 6)).ToList());
                sel = new List<BenchResult>();
                if (_history.Count > 0)
                {
                    var last = _history[_history.Count - 1];
                    for (int i = _history.Count - 2; i >= 0; i--)
                    {
                        var h = _history[i];
                        if (h.Kind == last.Kind && h.Source == last.Source && h.Resolution == last.Resolution) { sel.Add(h); sel.Add(last); break; }
                    }
                }
            }
            else _chart.SetData(sel);
            if (sel.Count >= 2)
            {
                var a = sel[0]; var b = sel[sel.Count - 1];
                Func<double, double, string> d = (x, y) => (double.IsNaN(x) || double.IsNaN(y) || x <= 0) ? "–" : ((y - x) / x * 100).ToString("+0.0;-0.0;0.0") + " %";
                string warn = (a.Resolution != b.Resolution || a.Kind != b.Kind || a.Source != b.Source) ? L.T("\n⚠ Unterschiedliche Auflösung, Art oder Quelle – Vergleich nur bedingt aussagekräftig.") : "";
                _cmp.Text = (auto ? L.T("Letzte zwei gleichartige Messungen – ") : "") + string.Format(L.T("\"{0}\" → \"{1}\":   Ø FPS {2}   ·   1% Low {3}   ·   0,1% Low {4}   ·   Takt {5}{6}"),
                    a.Label, b.Label, d(a.AvgFps, b.AvgFps), d(a.Low1, b.Low1), d(a.Low01, b.Low01), d(a.AvgClock, b.AvgClock), warn);
            }
            else _cmp.Text = "";
        }

        void DeleteSelected()
        {
            var sel = _list.SelectedItems.Cast<ListViewItem>().Select(i => (BenchResult)i.Tag).ToList();
            if (sel.Count == 0) return;
            foreach (var r in sel) _history.Remove(r);
            Bench.SaveHistory(_history);
            Fill();
        }

        void SetBusy(bool b) { _running = b; _run.Enabled = _ab.Enabled = _del.Enabled = !b; }

        int[] Res() { var p = ((string)_res.SelectedItem).Split('×'); return new[] { int.Parse(p[0]), int.Parse(p[1]) }; }
        int Dur() { return int.Parse(((string)_dur.SelectedItem).Split(' ')[0]); }

        async Task<BenchResult> RunCore(string label)
        {
            var target = App.Target;
            if (Nv.Available)
            {
                try { Drs.PrepareBenchProfile(Path.Combine(Drs.DataDir, "GTBench.exe"), target); }
                catch (Exception ex) { App.Status(L.T("Benchmark-Profil konnte nicht vorbereitet werden: ") + ex.Message, true); }
            }
            int[] r = Res(); int dur = Dur();
            string err = null;
            var res = await Task.Run(() => Bench.RunBench(r[0], r[1], dur, m => App.Status(m, false), out err));
            if (res == null) { App.Status(err ?? L.T("Fehler"), true); if (err != L.T("Benchmark abgebrochen.")) App.Error(err); return null; }
            res.Label = label;
            res.Source = target.IsGlobal ? "Global" : target.ProfileName;
            _history.Add(res);
            Bench.SaveHistory(_history);
            Fill();
            App.Status(string.Format(L.T("Benchmark fertig: Ø {0:0.0} FPS, 1% Low {1:0.0} FPS"), res.AvgFps, res.Low1), false);
            return res;
        }

        async Task RunOne(string label)
        {
            if (_running) return;
            SetBusy(true);
            try { Bench.ExtractBench(); await RunCore(label); }
            catch (Exception ex) { App.Error(L.T("Benchmark-Fehler:\n") + ex.Message); }
            finally { SetBusy(false); }
        }

        async Task RunAB()
        {
            if (_running) return;
            if (!Nv.Available) { App.Error(L.T("NVAPI nicht verfügbar:\n") + Nv.LoadError); return; }
            if (!App.Confirm(L.T("A/B-Test für \"") + App.Target.Display + L.T("\":\n\n1. Benchmark mit den aktuellen Einstellungen (\"vorher\")\n2. ★ Best-Performance-Werte aus \"Leistung\" werden gespeichert\n3. Benchmark erneut (\"nachher\")\n\nDauer ca. ") + (Dur() * 2 + 20) + L.T(" Sekunden. Fortfahren?"))) return;
            SetBusy(true);
            try
            {
                Bench.ExtractBench();
                var a = await RunCore(L.T("vorher"));
                if (a == null) return;
                SettingsTable.ApplyBestDirect(Catalog.Performance, App.Target, App.Gpu);
                App.Status(L.T("Best Performance gespeichert – kurze Pause, dann zweiter Lauf …"), false);
                await Task.Delay(5000);
                var b = await RunCore(L.T("nachher (Best Performance)"));
                if (b == null) return;
                _list.SelectedItems.Clear();
                foreach (ListViewItem it in _list.Items) if (it.Tag == a || it.Tag == b) it.Selected = true;
                Compare();
            }
            catch (Exception ex) { App.Error(L.T("A/B-Test-Fehler:\n") + ex.Message); }
            finally { SetBusy(false); }
        }
    }

    /// <summary>Einfaches Balkendiagramm: Ø FPS (grün) und 1 % Low (grau) je Ergebnis.</summary>
    public class BarChart : Control
    {
        List<BenchResult> _data = new List<BenchResult>();
        public BarChart() { DoubleBuffered = true; BackColor = Theme.CardAlt; ForeColor = Theme.Text; }
        public void SetData(List<BenchResult> d) { _data = d ?? new List<BenchResult>(); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            if (_data.Count == 0) { TextRenderer.DrawText(g, L.T("Noch keine Ergebnisse."), Theme.Base, new Point(12, 12), Theme.Dim); return; }
            var d = _data.Skip(Math.Max(0, _data.Count - 8)).ToList();
            double max = d.Max(r => double.IsNaN(r.AvgFps) ? 0 : r.AvgFps);
            if (max <= 0) max = 1;
            int left = 12, top = 30, bottom = Height - 40, w = Width - 24;
            int slot = w / d.Count;
            int bw = Math.Max(10, Math.Min(46, slot / 3));
            using (var green = new SolidBrush(Theme.Accent))
            using (var grey = new SolidBrush(Color.FromArgb(120, 126, 134)))
            {
                TextRenderer.DrawText(g, L.T("■ Ø FPS   "), Theme.Small, new Point(12, 6), Theme.Accent);
                TextRenderer.DrawText(g, L.T("■ 1 % Low"), Theme.Small, new Point(80, 6), Color.FromArgb(160, 166, 174));
                for (int i = 0; i < d.Count; i++)
                {
                    var r = d[i];
                    int x = left + i * slot + slot / 2 - bw - 2;
                    int h1 = (int)((bottom - top) * (double.IsNaN(r.AvgFps) ? 0 : r.AvgFps) / max);
                    int h2 = (int)((bottom - top) * (double.IsNaN(r.Low1) ? 0 : r.Low1) / max);
                    g.FillRectangle(green, x, bottom - h1, bw, h1);
                    g.FillRectangle(grey, x + bw + 4, bottom - h2, bw, h2);
                    TextRenderer.DrawText(g, r.AvgFps.ToString("0"), Theme.Small, new Point(x - 4, bottom - h1 - 16), Theme.Text);
                    string lbl = r.Label.Length > 18 ? r.Label.Substring(0, 17) + "…" : r.Label;
                    TextRenderer.DrawText(g, lbl, Theme.Small, new Rectangle(left + i * slot, bottom + 4, slot, 16), Theme.Text, TextFormatFlags.HorizontalCenter);
                    TextRenderer.DrawText(g, r.When.ToString("HH:mm"), Theme.Small, new Rectangle(left + i * slot, bottom + 19, slot, 16), Theme.Dim, TextFormatFlags.HorizontalCenter);
                }
            }
        }
    }

    // ===================================================================== Spiel messen
    public class GameMeasurePage : Page
    {
        TextBox _pmPath, _label;
        ComboBox _proc, _dur;
        Button _start;
        Label _last;
        bool _running;

        public GameMeasurePage()
        {
            Stack.Controls.Add(Theme.L(L.T("Spiel messen"), Theme.H1));
            Stack.Controls.Add(Theme.Para(L.T("Misst Ø FPS, 1 % Low und 0,1 % Low eines laufenden Spiels – ideal, um DLSS-Presets, Resizable BAR oder Smooth Motion direkt im Spiel zu vergleichen. ") +
                L.T("Ablauf: Spiel starten → hier auswählen → \"Messung starten\" → zurück ins Spiel und eine gleichbleibende Szene spielen (z. B. denselben Weg laufen oder einen Spiel-Benchmark). ") +
                L.T("Die Ergebnisse erscheinen zusätzlich im Reiter \"Benchmark\" zum Vergleichen."), ContentWidth));

            var pm = Theme.Section(Stack, L.T("1. PresentMon einrichten (einmalig)"), ContentWidth,
                L.T("Die Messung nutzt Intel PresentMon (kostenlos, Open Source, MIT-Lizenz) – das Standardwerkzeug für Frametime-Messungen. Lade die Konsolenversion \"PresentMon-…-x64.exe\" herunter und wähle sie hier aus."));
            _pmPath = new TextBox { Width = 520, BackColor = Theme.CardAlt, ForeColor = Theme.Text, BorderStyle = BorderStyle.FixedSingle, Font = Theme.Base };
            var browse = Theme.Btn(L.T("Auswählen …"));
            var dl = Theme.Btn(L.T("Download-Seite öffnen"));
            pm.Controls.Add(Theme.Row(_pmPath, browse));
            pm.Controls.Add(Theme.Row(dl));
            browse.Click += (s, e) =>
            {
                using (var d = new OpenFileDialog { Title = L.T("PresentMon (Konsolenversion) auswählen"), Filter = L.T("PresentMon|PresentMon*.exe|Programme (*.exe)|*.exe") })
                    if (d.ShowDialog(this) == DialogResult.OK) { _pmPath.Text = d.FileName; App.PresentMonPath = d.FileName; App.Save(); }
            };
            dl.Click += (s, e) => { try { Process.Start("https://github.com/GameTechDev/PresentMon/releases"); } catch { } };

            var run = Theme.Section(Stack, L.T("2. Messen"), ContentWidth);
            _proc = Theme.Combo(420);
            _proc.DropDownWidth = 520;
            var refresh = Theme.Btn(L.T("Aktualisieren"));
            run.Controls.Add(Theme.Row(Theme.L(L.T("Spiel"), Theme.Base, Theme.Dim), _proc, refresh));
            _dur = Theme.Combo(100); _dur.Items.AddRange(new object[] { L.T("30 s"), L.T("60 s"), L.T("90 s"), L.T("120 s") }); _dur.SelectedIndex = 1;
            _label = new TextBox { Width = 260, BackColor = Theme.CardAlt, ForeColor = Theme.Text, BorderStyle = BorderStyle.FixedSingle, Font = Theme.Base };
            run.Controls.Add(Theme.Row(Theme.L(L.T("Dauer"), Theme.Base, Theme.Dim), _dur, Theme.L(L.T("Bezeichnung"), Theme.Base, Theme.Dim), _label));
            run.Controls.Add(Theme.Para(L.T("Beispiel-Bezeichnungen: \"DLSS Qualität, Preset E\" → \"DLSS Leistung, Preset K\" oder \"ReBAR aus\" → \"ReBAR an\". Die Messung startet nach einem 5-Sekunden-Countdown."), ContentWidth - 40));
            _start = Theme.Btn(L.T("▶ Messung starten"), true);
            run.Controls.Add(Theme.Row(_start));
            _last = Theme.L("", Theme.H2, Theme.Accent);
            _last.Margin = new Padding(0, 10, 0, 0);
            run.Controls.Add(_last);

            refresh.Click += (s, e) => LoadProcs();
            _start.Click += async (s, e) => await Measure();
        }

        public override void OnShown()
        {
            _pmPath.Text = App.PresentMonPath;
            LoadProcs();
        }

        class ProcItem { public string Exe, Title; public override string ToString() { return Exe + (Title.Length > 0 ? "   –   " + Title : ""); } }

        void LoadProcs()
        {
            string prev = _proc.SelectedItem is ProcItem ? ((ProcItem)_proc.SelectedItem).Exe : (App.Target.ExeName ?? "");
            _proc.Items.Clear();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var skip = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "explorer", "GpuTuner", "ApplicationFrameHost", "TextInputHost", "SystemSettings", "ShellExperienceHost", "SearchHost", "StartMenuExperienceHost" };
            foreach (var p in Process.GetProcesses().OrderBy(x => x.ProcessName))
            {
                try
                {
                    if (p.MainWindowHandle == IntPtr.Zero || skip.Contains(p.ProcessName)) continue;
                    string exe = p.ProcessName + ".exe";
                    if (!seen.Add(exe)) continue;
                    _proc.Items.Add(new ProcItem { Exe = exe, Title = p.MainWindowTitle ?? "" });
                }
                catch { }
                finally { p.Dispose(); }
            }
            for (int i = 0; i < _proc.Items.Count; i++)
                if (string.Equals(((ProcItem)_proc.Items[i]).Exe, prev, StringComparison.OrdinalIgnoreCase)) _proc.SelectedIndex = i;
            if (_proc.SelectedIndex < 0 && _proc.Items.Count > 0) _proc.SelectedIndex = 0;
        }

        async Task Measure()
        {
            if (_running) return;
            string pm = _pmPath.Text.Trim();
            if (pm.Length == 0 || !File.Exists(pm)) { App.Error(L.T("Bitte zuerst die PresentMon-Konsolenversion auswählen (Schritt 1).")); return; }
            App.PresentMonPath = pm; App.Save();
            var item = _proc.SelectedItem as ProcItem;
            if (item == null) { App.Error(L.T("Bitte ein laufendes Spiel auswählen.")); return; }
            int dur = int.Parse(((string)_dur.SelectedItem).Split(' ')[0]);
            string label = _label.Text.Trim().Length > 0 ? _label.Text.Trim() : L.T("Messung");
            _running = true; _start.Enabled = false;
            try
            {
                for (int i = 5; i > 0; i--) { App.Status(L.T("Messung startet in ") + i + L.T(" s – wechsle jetzt ins Spiel …"), false); await Task.Delay(1000); }
                string err = null;
                var r = await Task.Run(() => Bench.RunPresentMon(pm, item.Exe, dur, m => App.Status(m, false), out err));
                if (r == null) { App.Error(err); App.Status(err, true); return; }
                r.Label = label;
                var hist = Bench.LoadHistory();
                hist.Add(r);
                Bench.SaveHistory(hist);
                _last.Text = string.Format(L.T("{0}:  Ø {1:0.0} FPS   ·   1% Low {2:0.0}   ·   0,1% Low {3:0.0}   ({4} Frames)"), item.Exe, r.AvgFps, r.Low1, r.Low01, r.Frames);
                App.Status(L.T("Messung gespeichert – Vergleich im Reiter \"Benchmark\"."), false);
            }
            catch (Exception ex) { App.Error(L.T("Messung fehlgeschlagen:\n") + ex.Message); }
            finally { _running = false; _start.Enabled = true; }
        }
    }

    // ===================================================================== Sicherung
    public class BackupPage : Page
    {
        ListBox _profiles;
        Label _info;

        public BackupPage()
        {
            Stack.Controls.Add(Theme.L(L.T("Sicherung & Wiederherstellung"), Theme.H1));
            Stack.Controls.Add(Theme.Para(L.T("Vor der ersten Änderung legt GPU Tuner automatisch eine Komplettsicherung aller NVIDIA-Profile an. Zusätzlich werden pro Profil die Originalwerte gesichert, bevor sie das erste Mal geändert werden."), ContentWidth));

            var full = Theme.Section(Stack, L.T("Komplettsicherung (alle NVIDIA-Profile)"), ContentWidth);
            _info = Theme.Para("", ContentWidth - 40, Theme.Text, Theme.Base);
            full.Controls.Add(_info);
            var mk = Theme.Btn(L.T("Jetzt sichern"));
            var rs = Theme.Btn(L.T("Sicherung wiederherstellen …"));
            var open = Theme.Btn(L.T("Ordner öffnen"));
            full.Controls.Add(Theme.Row(mk, rs, open));
            mk.Click += (s, e) => { string f = null; if (App.Try(() => f = Drs.ExportAll(), L.T("Sichern"))) { App.Status(L.T("Gesichert: ") + f, false); OnShown(); } };
            rs.Click += (s, e) => RestoreFull();
            open.Click += (s, e) => { try { Process.Start("explorer.exe", "\"" + Drs.BackupDir + "\""); } catch { } };

            var prof = Theme.Section(Stack, L.T("Ziel-Profil zurücksetzen"), ContentWidth,
                L.T("Setzt alle von GPU Tuner verwalteten Werte des oben gewählten Ziel-Profils auf den Stand vor der ersten Änderung zurück (Leistung, DLSS, ReBAR, Smooth Motion)."));
            var rp = Theme.Btn(L.T("Originalwerte wiederherstellen"), true);
            prof.Controls.Add(Theme.Row(rp));
            rp.Click += (s, e) =>
            {
                if (!Nv.Available) { App.Error(Nv.LoadError); return; }
                if (!Drs.HasTargetBackup(App.Target)) { App.Info(L.T("Für \"") + App.Target.Display + L.T("\" gibt es keine Sicherung – es wurde noch nichts geändert.")); return; }
                if (!App.Confirm(L.T("Originalwerte für \"") + App.Target.Display + L.T("\" wiederherstellen?"))) return;
                if (App.Try(() => Drs.RestoreTargetBackup(App.Target), L.T("Wiederherstellen"))) App.Status(L.T("Originalwerte wiederhergestellt."), false);
            };

            var own = Theme.Section(Stack, L.T("Von GPU Tuner angelegte Profile"), ContentWidth);
            _profiles = new ListBox { Width = ContentWidth - 40, Height = 120, BackColor = Theme.CardAlt, ForeColor = Theme.Text, BorderStyle = BorderStyle.None, Font = Theme.Base };
            own.Controls.Add(_profiles);
            var del = Theme.Btn(L.T("Markiertes Profil löschen"));
            own.Controls.Add(Theme.Row(del));
            del.Click += (s, e) =>
            {
                var n = _profiles.SelectedItem as string;
                if (n == null) return;
                if (!App.Confirm(L.T("Profil \"") + n + L.T("\" löschen? Das Spiel nutzt danach wieder die globalen Einstellungen."))) return;
                if (App.Try(() => Drs.DeleteToolProfile(n), L.T("Profil löschen")))
                {
                    App.Targets.RemoveAll(t => t.ProfileName == n);
                    App.Save();
                    App.Form.RefreshTargets(App.Target.IsGlobal || App.Target.ProfileName == n ? DrsTarget.Global() : App.Target);
                    OnShown();
                }
            };
        }

        public override void OnShown()
        {
            var files = Directory.GetFiles(Drs.BackupDir, L.T("*.nvdrs")).OrderByDescending(f => f).ToList();
            _info.Text = files.Count == 0 ? L.T("Noch keine Komplettsicherung vorhanden.") :
                files.Count + L.T(" Sicherung(en), neueste: ") + Path.GetFileName(files[0]) + L.T("\nOrdner: ") + Drs.BackupDir;
            _profiles.Items.Clear();
            if (Nv.Available)
            {
                try { foreach (var n in Drs.AllProfileNames()) if (n.StartsWith(Drs.ToolPrefix) || n == Drs.BenchProfile) _profiles.Items.Add(n); }
                catch (Exception ex) { App.Status(L.T("Profile lesen: ") + ex.Message, true); }
            }
        }

        void RestoreFull()
        {
            if (!Nv.Available) { App.Error(Nv.LoadError); return; }
            using (var d = new OpenFileDialog { Title = L.T("Komplettsicherung auswählen"), InitialDirectory = Drs.BackupDir, Filter = L.T("NVIDIA-Profilsicherung (*.nvdrs)|*.nvdrs|Alle Dateien|*.*") })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                if (!App.Confirm(L.T("ALLE NVIDIA-Profile durch den Stand aus\n") + Path.GetFileName(d.FileName) + L.T("\nersetzen?"))) return;
                if (App.Try(() => Drs.ImportAll(d.FileName), L.T("Wiederherstellen")))
                {
                    App.Status(L.T("Komplettsicherung wiederhergestellt."), false);
                    App.Form.RefreshTargets(App.Target);
                }
            }
        }
    }
}
