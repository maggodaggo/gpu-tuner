// Logik-Selbsttest gegen den Mock (GT_MOCK=1 GT_SELFTEST=1).
using System;
using System.IO;

namespace GpuTuner
{
    public static class SelfTest
    {
        static int _fail;
        static void Ok(bool cond, string what) { Console.WriteLine((cond ? "  OK   " : "  FAIL ") + what); if (!cond) _fail++; }

        public static int Run()
        {
            Console.WriteLine("== Selbsttest ==");
            Ok(Nv.Load(), "NVAPI (Mock) geladen");
            var g = DrsTarget.Global();

            // Lesen: Default + Base
            Drs.Session(s =>
            {
                IntPtr p = Drs.Resolve(s, g);
                var st = Drs.Read(s, p, Catalog.PREFERRED_PSTATE);
                Ok(st.Found && st.Value == 5 && st.InProfile, "Global: Energiemodus = 5 (im Basisprofil)");
                var vs = Drs.Read(s, p, Catalog.VSYNCMODE);
                Ok(vs.Found && !vs.InProfile && vs.Location == Nv.LOC_DEFAULT, "Global: VSync = Treiber-Standard");
                var none = Drs.Read(s, p, Catalog.MFAA);
                Ok(!none.Found, "Global: MFAA nicht gesetzt");
            }, false);

            // Best Performance global
            int n = SettingsTable.ApplyBestDirect(Catalog.Performance, g, Mock.Gpu());
            Ok(n == Catalog.Performance.Count, "ApplyBestDirect schreibt " + n + " Einstellungen");
            bool skippedUll = Drs.Skipped.Contains(Catalog.ULL_ENABLED);
            Drs.Session(s =>
            {
                IntPtr p = Drs.Resolve(s, g);
                Ok(Drs.Read(s, p, Catalog.PREFERRED_PSTATE).Value == 1, "Energiemodus jetzt 1 (Max. Leistung)");
                Ok(Drs.Read(s, p, Catalog.PRERENDERLIMIT).Value == 1 && Drs.Read(s, p, Catalog.ULL_CPL_STATE).Value == 1, "Niedrige Latenz = Ein");
                var ll = Drs.ReadDef(s, p, Catalog.Performance.Find(d => d.Key == "lowlatency"));
                Ok(ll.Value == 1, "Niedrige Latenz zusammengesetzt gelesen = Ein");
                Ok(Drs.Read(s, p, Catalog.TRILINEAR_OPT).Value == 0, "Trilineare Optimierung = Ein (0)");
            }, false);
            Ok(skippedUll, "Unbekannte Treiber-ID wurde übersprungen statt abzubrechen");
            Ok(File.Exists(Path.Combine(Drs.BackupDir, "first-full-backup.txt")), "Erste Komplettsicherung angelegt");
            Ok(Drs.HasTargetBackup(g), "Profil-Sicherung Global angelegt");

            // Ultra
            Drs.Session(s =>
            {
                IntPtr p = Drs.Resolve(s, g);
                var d = Catalog.Performance.Find(x => x.Key == "lowlatency");
                Drs.WriteDef(s, p, d, 2);
                Ok(Drs.ReadDef(s, p, d).Value == 1 && Drs.Read(s, p, Catalog.PRERENDERLIMIT).Value == 1, "Ultra ohne Treiberunterstützung → fällt sauber auf Ein zurück");
            }, true);

            // Spielprofil: vorhandenes NVIDIA-Profil
            bool created;
            var cp = Drs.ProfileForExe(@"C:\Games\Cyberpunk 2077\bin\x64\Cyberpunk2077.exe", out created);
            Ok(!created && cp.ProfileName == "Cyberpunk 2077", "Vorhandenes Profil für cyberpunk2077.exe gefunden");
            // neues Profil
            var np = Drs.ProfileForExe(@"D:\Spiele\MeinSpiel\MeinSpiel.exe", out created);
            Ok(created && np.ProfileName == "GT - MeinSpiel", "Neues Profil 'GT - MeinSpiel' angelegt");
            var np2 = Drs.ProfileForExe(@"D:\Spiele\MeinSpiel\MeinSpiel.exe", out created);
            Ok(!created && np2.ProfileName == "GT - MeinSpiel", "Zweiter Aufruf findet dasselbe Profil");

            // Vererbung im Spielprofil
            Drs.Session(s =>
            {
                IntPtr p = Drs.Resolve(s, np);
                var st = Drs.Read(s, p, Catalog.PREFERRED_PSTATE);
                Ok(st.Found && !st.InProfile && st.Value == 1, "Spielprofil erbt Energiemodus von Global");
            }, false);

            // Profil-Sicherung & Wiederherstellung (Cyberpunk: DLSS-Preset E vorhanden)
            Drs.BackupTargetIfMissing(cp);
            Drs.Session(s =>
            {
                IntPtr p = Drs.Resolve(s, cp);
                Drs.Write(s, p, Catalog.DLSS_SR_PRESET, 11);
                Drs.Write(s, p, Catalog.DLSS_SR_OVERRIDE, 1);
                Drs.Write(s, p, Catalog.RBAR_SIZE, 0x40000000UL);
            }, true);
            Drs.Session(s =>
            {
                IntPtr p = Drs.Resolve(s, cp);
                Ok(Drs.Read(s, p, Catalog.RBAR_SIZE).Value == 0x40000000UL, "QWORD (ReBAR-Größe) geschrieben/gelesen");
            }, false);
            Drs.RestoreTargetBackup(cp);
            Drs.Session(s =>
            {
                IntPtr p = Drs.Resolve(s, cp);
                Ok(Drs.Read(s, p, Catalog.DLSS_SR_PRESET).Value == 5, "Wiederherstellung: Preset wieder E (5)");
                Ok(!Drs.Read(s, p, Catalog.DLSS_SR_OVERRIDE).InProfile, "Wiederherstellung: Override entfernt");
                Ok(!Drs.Read(s, p, Catalog.RBAR_SIZE).Found, "Wiederherstellung: ReBAR-Größe entfernt");
            }, false);

            // Benchmark-Profil spiegelt Spielprofil
            Drs.Session(s => { IntPtr p = Drs.Resolve(s, np); Drs.Write(s, p, Catalog.QUALITY_ENHANCEMENTS, 0xFFFFFFF6); }, true);
            Drs.PrepareBenchProfile(@"C:\x\GTBench.exe", np);
            var bench = new DrsTarget { ProfileName = Drs.BenchProfile };
            Drs.Session(s =>
            {
                IntPtr p = Drs.Resolve(s, bench);
                Ok(Drs.Read(s, p, Catalog.QUALITY_ENHANCEMENTS).Value == 0xFFFFFFF6, "Benchmark-Profil übernimmt Wert aus Spielprofil");
                Ok(!Drs.Read(s, p, Catalog.PREFERRED_PSTATE).InProfile, "Benchmark-Profil erbt Rest von Global");
            }, false);
            Drs.PrepareBenchProfile(@"C:\x\GTBench.exe", g);
            Drs.Session(s =>
            {
                IntPtr p = Drs.Resolve(s, bench);
                Ok(!Drs.Read(s, p, Catalog.QUALITY_ENHANCEMENTS).InProfile, "Benchmark-Profil mit Ziel Global: nichts eigenes gesetzt");
            }, false);

            // Export/Import
            string f = Drs.ExportAll();
            Drs.DeleteToolProfile("GT - MeinSpiel");
            Ok(!Drs.ProfileExists("GT - MeinSpiel"), "Profil gelöscht");
            Drs.ImportAll(f);
            Ok(Drs.ProfileExists("GT - MeinSpiel"), "Komplettsicherung stellt gelöschtes Profil wieder her");
            try { Drs.DeleteToolProfile("Cyberpunk 2077"); Ok(false, "Fremdprofil-Löschschutz"); } catch (InvalidOperationException) { Ok(true, "Fremdprofil-Löschschutz greift"); }

            // DLSS mit Preset-Profil (vom Treiber unbekannt) darf nicht abbrechen
            Drs.Session(s =>
            {
                IntPtr p = Drs.Resolve(s, cp);
                Drs.Write(s, p, Catalog.DLSS_SR_OVERRIDE, 1);
                Drs.Write(s, p, Catalog.DLSS_PRESET_PROFILE, 2);
                Drs.Write(s, p, Catalog.DLSS_SR_PRESET, 11);
            }, true);
            Drs.Session(s =>
            {
                IntPtr p = Drs.Resolve(s, cp);
                Ok(Drs.Read(s, p, Catalog.DLSS_SR_PRESET).Value == 11 && Drs.Read(s, p, Catalog.DLSS_SR_OVERRIDE).Value == 1, "DLSS gespeichert, obwohl Preset-Profil unbekannt");
            }, false);

            // Ergebnisverlauf
            var r = new BenchResult { Label = "a;b", Source = "Global", Resolution = "2560×1440", AvgFps = 123.45, Low1 = 99.1, Low01 = 80, AvgClock = 1900, MaxTemp = 66, AvgPower = 210, Frames = 3700 };
            var back = BenchResult.FromLine(r.ToLine());
            Ok(back != null && Math.Abs(back.AvgFps - 123.5) < 0.06 && back.Label == "a,b" && back.Frames == 3700, "Ergebnis-CSV Hin- und Rückweg");

            Console.WriteLine();
            Console.WriteLine(Mock.Dump());
            Console.WriteLine(_fail == 0 ? "ALL TESTS PASSED" : _fail + " FAILED");
            return _fail;
        }
    }
}
