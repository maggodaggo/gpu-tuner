// Test-Modus (nur mit Umgebungsvariable GT_MOCK=1): bildet NVAPI-DRS und nvidia-smi im Speicher nach,
// damit Oberfläche und Logik ohne NVIDIA-Treiber geprüft werden können.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace GpuTuner
{
    public static class Mock
    {
        public static bool Enabled { get { return Environment.GetEnvironmentVariable("GT_MOCK") == "1"; } }

        class P { public string Name; public bool Predef; public List<string> Apps = new List<string>(); public Dictionary<uint, KeyValuePair<int, ulong>> S = new Dictionary<uint, KeyValuePair<int, ulong>>(); }
        static List<P> _profiles;
        static readonly Dictionary<uint, ulong> Defaults = new Dictionary<uint, ulong>
        {
            { Catalog.PREFERRED_PSTATE, 5 }, { Catalog.VSYNCMODE, 0x60925292 }, { Catalog.QUALITY_ENHANCEMENTS, 0 }, { Catalog.SHADERCACHE_SIZE, 0x1000 }
        };

        static readonly HashSet<uint> Unknown = new HashSet<uint> { Catalog.ULL_ENABLED, Catalog.DLSS_PRESET_PROFILE };
        static P ByHandle(IntPtr h) { int i = (int)h - 1; return i >= 0 && i < _profiles.Count ? _profiles[i] : null; }
        static IntPtr Handle(P p) { return (IntPtr)(_profiles.IndexOf(p) + 1); }
        static string U(byte[] b) { return Nv.WStr(b, 0); }

        public static void Install()
        {
            _profiles = new List<P> { new P { Name = "Base Profile", Predef = true } };
            var cp = new P { Name = "Cyberpunk 2077", Predef = true };
            cp.Apps.Add("cyberpunk2077.exe");
            cp.S[Catalog.DLSS_SR_PRESET] = new KeyValuePair<int, ulong>(0, 5);
            _profiles.Add(cp);
            _profiles[0].S[Catalog.PREFERRED_PSTATE] = new KeyValuePair<int, ulong>(0, 5);

            Nv.Initialize = () => 0;
            Nv.GetErrorMessage = (st, sb) => { sb.Append("MOCK_ERROR"); return 0; };
            Nv.GetDriverAndBranchVersion = (ref uint v, StringBuilder sb) => { v = 59186; sb.Append("r590"); return 0; };
            Nv.CreateSession = (ref IntPtr s) => { s = (IntPtr)999; return 0; };
            Nv.DestroySession = s => 0;
            Nv.LoadSettings = s => 0;
            Nv.SaveSettings = s => 0;
            Nv.SaveSettingsToFile = (s, f) =>
            {
                var sb = new StringBuilder();
                foreach (var p in _profiles)
                {
                    sb.Append("P|" + p.Name + "|" + p.Predef + "|" + string.Join(",", p.Apps) + "\n");
                    foreach (var kv in p.S) sb.Append("S|" + kv.Key + "|" + kv.Value.Key + "|" + kv.Value.Value + "\n");
                }
                File.WriteAllText(U(f), sb.ToString());
                return 0;
            };
            Nv.LoadSettingsFromFile = (s, f) =>
            {
                var list = new List<P>();
                foreach (var l in File.ReadAllLines(U(f)))
                {
                    var x = l.Split('|');
                    if (x[0] == "P") { var p = new P { Name = x[1], Predef = bool.Parse(x[2]) }; if (x[3].Length > 0) p.Apps.AddRange(x[3].Split(',')); list.Add(p); }
                    else if (x[0] == "S") list[list.Count - 1].S[uint.Parse(x[1])] = new KeyValuePair<int, ulong>(int.Parse(x[2]), ulong.Parse(x[3]));
                }
                _profiles = list;
                return 0;
            };
            Nv.GetBaseProfile = (IntPtr s, ref IntPtr p) => { p = (IntPtr)1; return 0; };
            Nv.FindProfileByName = (IntPtr s, byte[] n, ref IntPtr p) =>
            {
                string name = U(n);
                var f = _profiles.FirstOrDefault(x => x.Name == name);
                if (f == null) return Nv.PROFILE_NOT_FOUND;
                p = Handle(f); return 0;
            };
            Nv.CreateProfile = (IntPtr s, byte[] buf, ref IntPtr p) =>
            {
                string name = Nv.ProfileName(buf);
                if (_profiles.Any(x => x.Name == name)) return -164;
                var np = new P { Name = name };
                _profiles.Add(np);
                p = Handle(np); return 0;
            };
            Nv.DeleteProfile = (s, p) => { var x = ByHandle(p); if (x == null) return -8; _profiles.Remove(x); return 0; };
            Nv.GetProfileInfo = (s, p, buf) =>
            {
                var x = ByHandle(p); if (x == null) return -8;
                if (Nv.U32(buf, 0) != Nv.PROFILE_VER) return -9;
                Nv.SetProfileName(buf, x.Name); Nv.PutU32(buf, 4104, x.Predef ? 1u : 0u); Nv.PutU32(buf, 4108, (uint)x.Apps.Count);
                return 0;
            };
            Nv.CreateApplication = (s, p, buf) =>
            {
                if (Nv.U32(buf, 0) != Nv.APP_VER) return -9;
                var x = ByHandle(p); if (x == null) return -8;
                string app = Nv.WStr(buf, 8).ToLowerInvariant();
                if (_profiles.Any(o => o.Apps.Contains(app))) return Nv.EXECUTABLE_ALREADY_IN_USE;
                x.Apps.Add(app); return 0;
            };
            Nv.FindApplicationByName = (IntPtr s, byte[] app, ref IntPtr p, byte[] buf) =>
            {
                string a = U(app).ToLowerInvariant();
                var f = _profiles.FirstOrDefault(x => x.Apps.Contains(a));
                if (f == null) return Nv.EXECUTABLE_NOT_FOUND;
                p = Handle(f); return 0;
            };
            Nv.DeleteApplication = (s, p, a) => 0;
            Nv.SetSetting = (s, p, buf) =>
            {
                var x = ByHandle(p); if (x == null) return -8;
                if (Nv.U32(buf, 0) != Nv.SETTING_VER) return -9;
                uint id = Nv.U32(buf, 4100); int type = (int)Nv.U32(buf, 4104);
                if (Unknown.Contains(id)) return Nv.SETTING_NOT_FOUND;
                ulong v = type == Nv.TYPE_QWORD ? Nv.U64(buf, 8220) : Nv.U32(buf, 8220);
                x.S[id] = new KeyValuePair<int, ulong>(type, v);
                return 0;
            };
            Nv.GetSetting = (s, p, id, buf) =>
            {
                var x = ByHandle(p); if (x == null) return -8;
                if (Nv.U32(buf, 0) != Nv.SETTING_VER) return -9;
                KeyValuePair<int, ulong> v; int loc;
                if (x.S.TryGetValue(id, out v)) loc = Nv.LOC_CURRENT;
                else if (x != _profiles[0] && _profiles[0].S.TryGetValue(id, out v)) loc = Nv.LOC_BASE;
                else if (Defaults.ContainsKey(id)) { v = new KeyValuePair<int, ulong>(0, Defaults[id]); loc = Nv.LOC_DEFAULT; }
                else return Nv.SETTING_NOT_FOUND;
                Nv.PutU32(buf, 4100, id); Nv.PutU32(buf, 4104, (uint)v.Key); Nv.PutU32(buf, 4108, (uint)loc);
                if (v.Key == Nv.TYPE_QWORD) Nv.PutU64(buf, 8220, v.Value); else Nv.PutU32(buf, 8220, (uint)v.Value);
                return 0;
            };
            Nv.D_SessPtrId del = (s, p, id) => { var x = ByHandle(p); if (x == null) return -8; return x.S.Remove(id) ? 0 : Nv.SETTING_NOT_FOUND; };
            Nv.DeleteProfileSetting = del;
            Nv.RestoreProfileDefaultSetting = del;
            Nv.EnumProfiles = (IntPtr s, uint i, ref IntPtr p) => { if (i >= _profiles.Count) return -7; p = (IntPtr)(i + 1); return 0; };
        }

        public static string Dump()
        {
            var sb = new StringBuilder();
            foreach (var p in _profiles)
            {
                sb.AppendLine("[" + p.Name + "] apps=" + string.Join(",", p.Apps));
                foreach (var kv in p.S) sb.AppendLine("   0x" + kv.Key.ToString("X8") + " = 0x" + kv.Value.Value.ToString("X") + (kv.Value.Key == Nv.TYPE_QWORD ? " (qword)" : ""));
            }
            return sb.ToString();
        }

        public static GpuInfo Gpu()
        {
            return new GpuInfo
            {
                Name = "NVIDIA GeForce RTX 3070", Driver = "591.86", Arch = "Ampere (RTX 30)", DeviceId = 0x2484, VramMiB = 8192, Bar1MiB = 8192,
                PcieGenCur = 4, PcieGenMax = 4, PcieWidthCur = 16, PcieWidthMax = 16, PowerLimit = 220, PowerDefault = 220, PowerMin = 100, PowerMax = 240,
                ClockMaxGr = 2100, ClockMaxMem = 7001
            };
        }

        static readonly Random R = new Random();
        public static GpuLive Live()
        {
            return new GpuLive { Temp = 58 + R.Next(6), ClockGr = 1890 + R.Next(60), ClockMem = 7001, Power = 180 + R.Next(30), Util = 95 + R.Next(5), Fan = 52, MemUsed = 5100, PState = "P0" };
        }
    }
}
