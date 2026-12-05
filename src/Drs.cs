// Höhere Ebene über NVIDIA DRS: Profile finden/anlegen, Werte lesen/schreiben, Sicherungen.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace GpuTuner
{
    public class DrsTarget
    {
        public bool IsGlobal;
        public string ProfileName; // bei Spielprofilen
        public string ExeName;     // optional, zur Anzeige
        public static DrsTarget Global() { return new DrsTarget { IsGlobal = true }; }
        public string Display
        {
            get
            {
                if (IsGlobal) return L.T("Global (alle Spiele und Programme)");
                return string.IsNullOrEmpty(ExeName) ? ProfileName : ProfileName + "  [" + ExeName + "]";
            }
        }
        public string Key { get { return IsGlobal ? "_GLOBAL_" : ProfileName; } }
        public override string ToString() { return Display; }
    }

    public class SettingState
    {
        public bool Found;        // irgendwo (Profil, Global, Treiber) definiert
        public bool InProfile;    // direkt im gewählten Profil gesetzt
        public ulong Value;
        public int Location;
        public string Origin
        {
            get
            {
                if (!Found) return L.T("Treiber-Standard");
                switch (Location)
                {
                    case Nv.LOC_CURRENT: return L.T("im Profil");
                    case Nv.LOC_GLOBAL: return "von Global";
                    case Nv.LOC_BASE: return "von Global";
                    default: return L.T("Treiber-Standard");
                }
            }
        }
    }

    public static class Drs
    {
        public const string ToolPrefix = "GT - ";
        public const string BenchProfile = "GPU Tuner Benchmark";

        public static string DataDir
        {
            get
            {
                string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GpuTuner");
                Directory.CreateDirectory(d);
                return d;
            }
        }
        public static string BackupDir { get { string d = Path.Combine(DataDir, "Backups"); Directory.CreateDirectory(d); return d; } }

        // ---------------- Übersprungene Einstellungen ----------------
        /// <summary>Einstellungen, die der installierte Treiber nicht kennt (NVAPI_SETTING_NOT_FOUND beim Schreiben).</summary>
        public static readonly List<uint> Skipped = new List<uint>();
        public static event Action<List<uint>> SkippedReported;

        // ---------------- Session ----------------
        static int _depth;
        public static T Session<T>(Func<IntPtr, T> body, bool save)
        {
            if (!Nv.Load()) throw new InvalidOperationException(Nv.LoadError);
            if (_depth == 0) Skipped.Clear();
            IntPtr s = IntPtr.Zero;
            Nv.Check(Nv.CreateSession(ref s), L.T("Sitzung anlegen"));
            _depth++;
            try
            {
                Nv.Check(Nv.LoadSettings(s), L.T("Einstellungen laden"));
                T r = body(s);
                if (save)
                {
                    int st = Nv.SaveSettings(s);
                    if (st == Nv.INVALID_USER_PRIVILEGE || st == Nv.ACCESS_DENIED)
                        throw new NvapiException(L.T("Speichern verweigert – bitte GPU Tuner als Administrator starten."), st);
                    Nv.Check(st, L.T("Einstellungen speichern"));
                    if (Skipped.Count > 0 && SkippedReported != null) SkippedReported(new List<uint>(Skipped));
                }
                return r;
            }
            finally { _depth--; Nv.DestroySession(s); }
        }
        public static void Session(Action<IntPtr> body, bool save) { Session<object>(s => { body(s); return null; }, save); }

        public static IntPtr Resolve(IntPtr s, DrsTarget t)
        {
            IntPtr p = IntPtr.Zero;
            if (t.IsGlobal) { Nv.Check(Nv.GetBaseProfile(s, ref p), L.T("Globales Profil")); return p; }
            int st = Nv.FindProfileByName(s, Nv.UStr(t.ProfileName), ref p);
            if (st == Nv.PROFILE_NOT_FOUND) throw new NvapiException(L.T("Profil \"") + t.ProfileName + L.T("\" existiert nicht (mehr)."), st);
            Nv.Check(st, L.T("Profil suchen"));
            return p;
        }

        // ---------------- Lesen/Schreiben ----------------
        public static SettingState Read(IntPtr s, IntPtr p, uint id)
        {
            var buf = Nv.NewSetting(id);
            int st = Nv.GetSetting(s, p, id, buf);
            var r = new SettingState();
            if (st == Nv.SETTING_NOT_FOUND) return r;
            Nv.Check(st, L.T("Wert lesen 0x") + id.ToString("X8"));
            r.Found = true;
            r.Value = Nv.SettingCurrent(buf);
            r.Location = Nv.SettingLocation(buf);
            r.InProfile = r.Location == Nv.LOC_CURRENT;
            return r;
        }

        public static void Write(IntPtr s, IntPtr p, uint id, ulong value)
        {
            if (value == Catalog.DEFAULT) { Reset(s, p, id); return; }
            byte[] buf = Catalog.QwordIds.Contains(id) ? Nv.MakeQword(id, value) : Nv.MakeDword(id, (uint)value);
            int st = Nv.SetSetting(s, p, buf);
            if (st == Nv.SETTING_NOT_FOUND) { if (!Skipped.Contains(id)) Skipped.Add(id); return; } // Treiber kennt die Einstellung nicht → überspringen
            Nv.Check(st, L.T("Wert setzen 0x") + id.ToString("X8"));
        }

        public static void Reset(IntPtr s, IntPtr p, uint id)
        {
            int st = Nv.RestoreProfileDefaultSetting != null ? Nv.RestoreProfileDefaultSetting(s, p, id) : -1;
            if (st == Nv.OK || st == Nv.SETTING_NOT_FOUND) return;
            st = Nv.DeleteProfileSetting(s, p, id);
            if (st == Nv.OK || st == Nv.SETTING_NOT_FOUND) return;
            Nv.Check(st, L.T("Wert zurücksetzen 0x") + id.ToString("X8"));
        }

        /// <summary>Liest den Anzeigewert einer Katalog-Einstellung (inkl. zusammengesetzter Latenz-Einstellung).</summary>
        public static SettingState ReadDef(IntPtr s, IntPtr p, SettingDef d)
        {
            if (d.Kind != SettingKind.LowLatency) return Read(s, p, d.Id);
            var ull = Read(s, p, Catalog.ULL_ENABLED);
            var pre = Read(s, p, Catalog.PRERENDERLIMIT);
            var r = new SettingState { Found = ull.Found || pre.Found, InProfile = ull.InProfile || pre.InProfile };
            r.Location = r.InProfile ? Nv.LOC_CURRENT : (ull.Found ? ull.Location : pre.Location);
            if (ull.Found && ull.Value == 1) r.Value = 2;
            else if (pre.Found && pre.Value == 1) r.Value = 1;
            else r.Value = 0;
            return r;
        }

        public static void WriteDef(IntPtr s, IntPtr p, SettingDef d, ulong value)
        {
            if (d.Kind != SettingKind.LowLatency) { Write(s, p, d.Id, value); return; }
            if (value == Catalog.DEFAULT)
            {
                Reset(s, p, Catalog.PRERENDERLIMIT); Reset(s, p, Catalog.ULL_ENABLED); Reset(s, p, Catalog.ULL_CPL_STATE);
                return;
            }
            Write(s, p, Catalog.PRERENDERLIMIT, value == 0 ? 0u : 1u);
            Write(s, p, Catalog.ULL_ENABLED, value == 2 ? 1u : 0u);
            Write(s, p, Catalog.ULL_CPL_STATE, value);
        }

        // ---------------- Profile ----------------
        static string FileName(string path) { int i = path.LastIndexOfAny(new[] { '\\', '/' }); return i >= 0 ? path.Substring(i + 1) : path; }
        static string NameNoExt(string path) { string f = FileName(path); int d = f.LastIndexOf('.'); return d > 0 ? f.Substring(0, d) : f; }
        /// <summary>Sucht das NVIDIA-Profil eines Spiels (auch vordefinierte) oder legt "GT - Name" an.</summary>
        public static DrsTarget ProfileForExe(string exePath, out bool created)
        {
            bool cr = false;
            string exe = FileName(exePath).ToLowerInvariant();
            var t = Session(s =>
            {
                IntPtr p = IntPtr.Zero;
                var app = Nv.NewApp();
                int st = Nv.FindApplicationByName(s, Nv.UStr(exe), ref p, app);
                if (st == Nv.OK && p != IntPtr.Zero)
                {
                    var info = Nv.NewProfile();
                    Nv.Check(Nv.GetProfileInfo(s, p, info), L.T("Profilinfo"));
                    return new DrsTarget { ProfileName = Nv.ProfileName(info), ExeName = exe };
                }
                string name = ToolPrefix + NameNoExt(exePath);
                IntPtr np = IntPtr.Zero;
                int fs = Nv.FindProfileByName(s, Nv.UStr(name), ref np);
                if (fs != Nv.OK)
                {
                    var prof = Nv.NewProfile();
                    Nv.SetProfileName(prof, name);
                    Nv.Check(Nv.CreateProfile(s, prof, ref np), L.T("Profil anlegen"));
                }
                var a = Nv.NewApp();
                Nv.SetAppName(a, exe);
                Nv.SetAppFriendly(a, NameNoExt(exePath));
                int ca = Nv.CreateApplication(s, np, a);
                if (ca != Nv.OK && ca != Nv.EXECUTABLE_ALREADY_IN_USE) Nv.Check(ca, L.T("Programm zum Profil hinzufügen"));
                cr = true;
                return new DrsTarget { ProfileName = name, ExeName = exe };
            }, true);
            created = cr;
            return t;
        }

        /// <summary>Alle Profile, die GPU Tuner angelegt oder schon einmal bearbeitet hat.</summary>
        public static List<string> AllProfileNames()
        {
            return Session(s =>
            {
                var list = new List<string>();
                for (uint i = 0; i < 20000; i++)
                {
                    IntPtr p = IntPtr.Zero;
                    int st = Nv.EnumProfiles(s, i, ref p);
                    if (st != Nv.OK) break;
                    var info = Nv.NewProfile();
                    if (Nv.GetProfileInfo(s, p, info) == Nv.OK) list.Add(Nv.ProfileName(info));
                }
                return list;
            }, false);
        }

        public static bool ProfileExists(string name)
        {
            return Session(s => { IntPtr p = IntPtr.Zero; return Nv.FindProfileByName(s, Nv.UStr(name), ref p) == Nv.OK; }, false);
        }

        public static void DeleteToolProfile(string name)
        {
            if (!name.StartsWith(ToolPrefix) && name != BenchProfile) throw new InvalidOperationException(L.T("Nur von GPU Tuner angelegte Profile werden gelöscht."));
            Session(s => { IntPtr p = IntPtr.Zero; Nv.Check(Nv.FindProfileByName(s, Nv.UStr(name), ref p), L.T("Profil suchen")); Nv.Check(Nv.DeleteProfile(s, p), L.T("Profil löschen")); }, true);
        }

        /// <summary>Stellt sicher, dass GTBench.exe ein eigenes Profil hat, und spiegelt die Einstellungen des Ziels hinein.</summary>
        public static void PrepareBenchProfile(string benchExe, DrsTarget source)
        {
            string exe = FileName(benchExe).ToLowerInvariant();
            Session(s =>
            {
                IntPtr bp = IntPtr.Zero;
                if (Nv.FindProfileByName(s, Nv.UStr(BenchProfile), ref bp) != Nv.OK)
                {
                    var prof = Nv.NewProfile();
                    Nv.SetProfileName(prof, BenchProfile);
                    Nv.Check(Nv.CreateProfile(s, prof, ref bp), L.T("Benchmark-Profil anlegen"));
                    var a = Nv.NewApp();
                    Nv.SetAppName(a, exe);
                    Nv.SetAppFriendly(a, "GPU Tuner Benchmark");
                    int ca = Nv.CreateApplication(s, bp, a);
                    if (ca != Nv.OK && ca != Nv.EXECUTABLE_ALREADY_IN_USE) Nv.Check(ca, L.T("Benchmark zum Profil hinzufügen"));
                }
                IntPtr src = source.IsGlobal ? IntPtr.Zero : Resolve(s, source);
                foreach (uint id in Catalog.AllManagedIds())
                {
                    if (src != IntPtr.Zero)
                    {
                        var st = Read(s, src, id);
                        if (st.InProfile) { Write(s, bp, id, st.Value); continue; }
                    }
                    Reset(s, bp, id); // erbt dann Global
                }
            }, true);
        }

        // ---------------- Sicherungen ----------------
        /// <summary>Komplette NVIDIA-Profildatenbank exportieren (einmalig vor der ersten Änderung).</summary>
        public static string ExportAll(string file = null)
        {
            if (file == null) file = Path.Combine(BackupDir, "NVIDIA-Profile_" + DateTime.Now.ToString("yyyy-MM-dd_HHmmss") + ".nvdrs");
            Session(s => Nv.Check(Nv.SaveSettingsToFile(s, Nv.UStr(file)), L.T("Export")), false);
            return file;
        }

        public static void ImportAll(string file)
        {
            if (!Nv.Load()) throw new InvalidOperationException(Nv.LoadError);
            IntPtr s = IntPtr.Zero;
            Nv.Check(Nv.CreateSession(ref s), L.T("Sitzung anlegen"));
            try
            {
                Nv.Check(Nv.LoadSettingsFromFile(s, Nv.UStr(file)), L.T("Sicherung laden"));
                Nv.Check(Nv.SaveSettings(s), L.T("Einstellungen speichern"));
            }
            finally { Nv.DestroySession(s); }
        }

        public static void EnsureInitialFullBackup()
        {
            string marker = Path.Combine(BackupDir, "first-full-backup.txt");
            if (File.Exists(marker)) return;
            string f = ExportAll(Path.Combine(BackupDir, "NVIDIA-Profile_ORIGINAL_" + DateTime.Now.ToString("yyyy-MM-dd_HHmmss") + ".nvdrs"));
            File.WriteAllText(marker, f, Encoding.UTF8);
        }

        static string SafeName(string key)
        {
            var sb = new StringBuilder();
            foreach (char c in key) sb.Append(Path.GetInvalidFileNameChars().Contains(c) ? '_' : c);
            return sb.ToString();
        }

        /// <summary>Sichert die von GPU Tuner verwalteten Werte eines Profils (nur wenn noch keine Sicherung existiert).</summary>
        public static void BackupTargetIfMissing(DrsTarget t)
        {
            string f = Path.Combine(BackupDir, "Profile_" + SafeName(t.Key) + ".txt");
            if (File.Exists(f)) return;
            var lines = new List<string> { L.T("# GPU Tuner – Originalwerte von ") + t.Display + " (" + DateTime.Now + ")" };
            Session(s =>
            {
                IntPtr p = Resolve(s, t);
                foreach (uint id in Catalog.AllManagedIds())
                {
                    var st = Read(s, p, id);
                    lines.Add("0x" + id.ToString("X8") + "=" + (st.InProfile ? "0x" + st.Value.ToString("X") : "-"));
                }
            }, false);
            File.WriteAllLines(f, lines, Encoding.UTF8);
        }

        public static bool HasTargetBackup(DrsTarget t) { return File.Exists(Path.Combine(BackupDir, "Profile_" + SafeName(t.Key) + ".txt")); }

        public static void RestoreTargetBackup(DrsTarget t)
        {
            string f = Path.Combine(BackupDir, "Profile_" + SafeName(t.Key) + ".txt");
            if (!File.Exists(f)) throw new FileNotFoundException(L.T("Keine Sicherung für dieses Profil vorhanden."));
            var vals = new List<KeyValuePair<uint, ulong>>();
            foreach (var raw in File.ReadAllLines(f))
            {
                string l = raw.Trim();
                if (l.Length == 0 || l.StartsWith("#")) continue;
                int eq = l.IndexOf('=');
                if (eq < 0) continue;
                uint id = uint.Parse(l.Substring(2, eq - 2), NumberStyles.HexNumber);
                string v = l.Substring(eq + 1);
                ulong val = v == "-" ? Catalog.DEFAULT : ulong.Parse(v.Substring(2), NumberStyles.HexNumber);
                vals.Add(new KeyValuePair<uint, ulong>(id, val));
            }
            Session(s =>
            {
                IntPtr p = Resolve(s, t);
                foreach (var kv in vals) Write(s, p, kv.Key, kv.Value);
            }, true);
        }
    }

    static class ArrExt
    {
        public static bool Contains(this char[] a, char c) { return Array.IndexOf(a, c) >= 0; }
    }
}
