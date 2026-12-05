// GPU-Informationen über nvidia-smi (wird mit jedem NVIDIA-Treiber installiert).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;

namespace GpuTuner
{
    public class GpuInfo
    {
        public string Name = "", Driver = "", Arch = "unbekannt";
        public ushort DeviceId;
        public double VramMiB = double.NaN, Bar1MiB = double.NaN;
        public double PcieGenCur = double.NaN, PcieGenMax = double.NaN, PcieWidthCur = double.NaN, PcieWidthMax = double.NaN;
        public double PowerLimit = double.NaN, PowerDefault = double.NaN, PowerMin = double.NaN, PowerMax = double.NaN;
        public double ClockMaxGr = double.NaN, ClockMaxMem = double.NaN;
        public bool IsRtx30 { get { return Arch == "Ampere (RTX 30)"; } }
        public bool HasFrameGen { get { return Arch.StartsWith("Ada") || Arch.StartsWith("Blackwell"); } }
        public bool RebarActive { get { return !double.IsNaN(Bar1MiB) && Bar1MiB > 256; } }
    }

    public class GpuLive
    {
        public double Temp = double.NaN, ClockGr = double.NaN, ClockMem = double.NaN, Power = double.NaN, Util = double.NaN, Fan = double.NaN, MemUsed = double.NaN;
        public string PState = "";
    }

    public static class Smi
    {
        static string _path;
        public static string ExePath
        {
            get
            {
                if (_path != null) return _path;
                var cands = new List<string>
                {
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "nvidia-smi.exe"),
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"NVIDIA Corporation\NVSMI\nvidia-smi.exe"),
                };
                foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
                    if (dir.Trim().Length > 0) cands.Add(Path.Combine(dir.Trim(), "nvidia-smi.exe"));
                foreach (var c in cands) { try { if (File.Exists(c)) { _path = c; return c; } } catch { } }
                _path = "";
                return _path;
            }
        }
        public static bool Available { get { return Mock.Enabled || ExePath.Length > 0; } }

        public static int Run(string args, out string output, int timeoutMs = 15000)
        {
            output = "";
            if (!Available) { output = L.T("nvidia-smi.exe nicht gefunden."); return -1; }
            try
            {
                var psi = new ProcessStartInfo(ExePath, args)
                {
                    UseShellExecute = false, CreateNoWindow = true,
                    RedirectStandardOutput = true, RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8
                };
                using (var p = Process.Start(psi))
                {
                    var err = p.StandardError.ReadToEndAsync();
                    string o = p.StandardOutput.ReadToEnd();
                    if (!p.WaitForExit(timeoutMs)) { try { p.Kill(); } catch { } output = L.T("Zeitüberschreitung"); return -2; }
                    output = (o + err.Result).Trim();
                    return p.ExitCode;
                }
            }
            catch (Exception ex) { output = ex.Message; return -3; }
        }

        static double Num(string s)
        {
            s = (s ?? "").Trim();
            double d;
            if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) return d;
            return double.NaN;
        }

        static string[] Query(string[] fields)
        {
            string o;
            string q = string.Join(",", fields);
            if (Run("--query-gpu=" + q + " --format=csv,noheader,nounits -i 0", out o) == 0)
            {
                var parts = o.Split('\n')[0].Split(',');
                if (parts.Length == fields.Length) { for (int i = 0; i < parts.Length; i++) parts[i] = parts[i].Trim(); return parts; }
            }
            // Fallback: Feld für Feld (falls ein Feld vom Treiber nicht unterstützt wird)
            var res = new string[fields.Length];
            for (int i = 0; i < fields.Length; i++)
                res[i] = Run("--query-gpu=" + fields[i] + " --format=csv,noheader,nounits -i 0", out o) == 0 ? o.Split('\n')[0].Trim() : "";
            return res;
        }

        public static GpuInfo GetInfo()
        {
            if (Mock.Enabled) return Mock.Gpu();
            var g = new GpuInfo();
            if (!Available) return g;
            var f = Query(new[] { "name", "pci.device_id", "driver_version", "memory.total", "pcie.link.gen.current", "pcie.link.gen.max",
                "pcie.link.width.current", "pcie.link.width.max", "power.limit", "power.default_limit", "power.min_limit", "power.max_limit",
                "clocks.max.graphics", "clocks.max.memory" });
            g.Name = f[0];
            string dev = f[1].Trim();
            if (dev.StartsWith("0x", StringComparison.OrdinalIgnoreCase) && dev.Length >= 6)
            {
                ushort d;
                if (ushort.TryParse(dev.Substring(2, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out d)) g.DeviceId = d;
            }
            g.Driver = f[2];
            g.VramMiB = Num(f[3]);
            g.PcieGenCur = Num(f[4]); g.PcieGenMax = Num(f[5]); g.PcieWidthCur = Num(f[6]); g.PcieWidthMax = Num(f[7]);
            g.PowerLimit = Num(f[8]); g.PowerDefault = Num(f[9]); g.PowerMin = Num(f[10]); g.PowerMax = Num(f[11]);
            g.ClockMaxGr = Num(f[12]); g.ClockMaxMem = Num(f[13]);

            string n = g.Name.ToUpperInvariant();
            if (n.Contains("RTX 50")) g.Arch = "Blackwell (RTX 50)";
            else if (n.Contains("RTX 40")) g.Arch = "Ada Lovelace (RTX 40)";
            else if (n.Contains("RTX 30")) g.Arch = "Ampere (RTX 30)";
            else if (n.Contains("RTX 20") || n.Contains("GTX 16")) g.Arch = "Turing (RTX 20 / GTX 16)";
            else if (n.Length > 0) g.Arch = "andere";

            // BAR1-Größe (> 256 MiB = Resizable BAR aktiv)
            string mem;
            if (Run("-q -d MEMORY -i 0", out mem) == 0)
            {
                var lines = mem.Split('\n');
                for (int i = 0; i < lines.Length; i++)
                {
                    if (lines[i].Contains("BAR1"))
                    {
                        for (int j = i + 1; j < Math.Min(lines.Length, i + 4); j++)
                        {
                            string l = lines[j].Trim();
                            if (l.StartsWith("Total"))
                            {
                                string v = l.Substring(l.IndexOf(':') + 1).Replace("MiB", "").Trim();
                                g.Bar1MiB = Num(v);
                                break;
                            }
                        }
                        break;
                    }
                }
            }
            return g;
        }

        public static GpuLive GetLive()
        {
            if (Mock.Enabled) return Mock.Live();
            var l = new GpuLive();
            if (!Available) return l;
            string o;
            if (Run("--query-gpu=temperature.gpu,clocks.gr,clocks.mem,power.draw,utilization.gpu,fan.speed,memory.used,pstate --format=csv,noheader,nounits -i 0", out o, 5000) != 0)
                return l;
            var p = o.Split('\n')[0].Split(',');
            if (p.Length < 8) return l;
            l.Temp = Num(p[0]); l.ClockGr = Num(p[1]); l.ClockMem = Num(p[2]); l.Power = Num(p[3]);
            l.Util = Num(p[4]); l.Fan = Num(p[5]); l.MemUsed = Num(p[6]); l.PState = p[7].Trim();
            return l;
        }

        public static int SetPowerLimit(double watts, out string output)
        {
            return Run("-i 0 -pl " + watts.ToString("0", CultureInfo.InvariantCulture), out output);
        }
    }
}
