// Benchmark (eingebautes GTBench.exe) und Spielmessung (PresentMon), Ergebnisverlauf.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;

namespace GpuTuner
{
    public class BenchResult
    {
        public DateTime When = DateTime.Now;
        public string Kind = L.T("Benchmark");   // Benchmark | Spiel
        public string Label = "";           // frei, z. B. "vorher" / "Best Performance"
        public string Source = "";          // Profil bzw. Spiel
        public string Resolution = "";
        public double AvgFps, Low1, Low01;
        public double AvgClock = double.NaN, MaxTemp = double.NaN, AvgPower = double.NaN;
        public int Frames;

        static string F(double d) { return double.IsNaN(d) ? "" : d.ToString("0.0", CultureInfo.InvariantCulture); }
        static double P(string s) { double d; return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? d : double.NaN; }
        static string Esc(string s) { return (s ?? "").Replace(";", ",").Replace("\n", " ").Replace(L.T("\r"), ""); }

        public string ToLine()
        {
            return string.Join(";", new[] { When.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), Esc(Kind), Esc(Label), Esc(Source), Esc(Resolution),
                F(AvgFps), F(Low1), F(Low01), F(AvgClock), F(MaxTemp), F(AvgPower), Frames.ToString(CultureInfo.InvariantCulture) });
        }

        public static BenchResult FromLine(string l)
        {
            var p = l.Split(';');
            if (p.Length < 12) return null;
            var r = new BenchResult();
            DateTime.TryParseExact(p[0], "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out r.When);
            r.Kind = p[1]; r.Label = p[2]; r.Source = p[3]; r.Resolution = p[4];
            r.AvgFps = P(p[5]); r.Low1 = P(p[6]); r.Low01 = P(p[7]); r.AvgClock = P(p[8]); r.MaxTemp = P(p[9]); r.AvgPower = P(p[10]);
            int f; int.TryParse(p[11], out f); r.Frames = f;
            return r;
        }
    }

    public static class Bench
    {
        public static string HistoryFile { get { return Path.Combine(Drs.DataDir, "results.csv"); } }

        public static List<BenchResult> LoadHistory()
        {
            var list = new List<BenchResult>();
            try
            {
                if (File.Exists(HistoryFile))
                    foreach (var l in File.ReadAllLines(HistoryFile, Encoding.UTF8))
                    {
                        if (l.StartsWith("Zeit")) continue;
                        var r = BenchResult.FromLine(l);
                        if (r != null) list.Add(r);
                    }
            }
            catch { }
            return list;
        }

        public static void SaveHistory(List<BenchResult> list)
        {
            var lines = new List<string> { "Zeit;Art;Bezeichnung;Profil/Spiel;Auflösung;Ø FPS;1% Low;0,1% Low;Ø Takt MHz;Max Temp °C;Ø Leistung W;Frames" };
            foreach (var r in list) lines.Add(r.ToLine());
            File.WriteAllLines(HistoryFile, lines, new UTF8Encoding(true));
        }

        /// <summary>Entpackt das eingebettete GTBench.exe nach %LOCALAPPDATA%\GpuTuner.</summary>
        public static string ExtractBench()
        {
            string target = Path.Combine(Drs.DataDir, "GTBench.exe");
            var asm = Assembly.GetExecutingAssembly();
            using (var s = asm.GetManifestResourceStream("GTBench.exe"))
            {
                if (s == null) throw new FileNotFoundException(L.T("Benchmark ist nicht im Programm enthalten."));
                var ms = new MemoryStream();
                s.CopyTo(ms);
                byte[] data = ms.ToArray();
                bool same = File.Exists(target) && new FileInfo(target).Length == data.Length;
                if (same)
                {
                    byte[] existing = File.ReadAllBytes(target);
                    for (int i = 0; i < data.Length && same; i++) if (existing[i] != data[i]) same = false;
                }
                if (!same) File.WriteAllBytes(target, data);
            }
            return target;
        }

        /// <summary>Startet den Benchmark und sammelt währenddessen GPU-Werte.</summary>
        public static BenchResult RunBench(int w, int h, int seconds, Action<string> status, out string error)
        {
            error = null;
            string exe = ExtractBench();
            string outFile = Path.Combine(Drs.DataDir, "bench_result.txt");
            try { File.Delete(outFile); } catch { }

            var samples = new List<GpuLive>();
            bool done = false;
            var sampler = new Thread(() =>
            {
                Thread.Sleep(4000); // Aufwärmphase abwarten
                while (!done)
                {
                    var l = Smi.GetLive();
                    if (!double.IsNaN(l.ClockGr)) lock (samples) samples.Add(l);
                    for (int i = 0; i < 10 && !done; i++) Thread.Sleep(100);
                }
            }) { IsBackground = true };

            var psi = new ProcessStartInfo(exe, string.Format(CultureInfo.InvariantCulture,
                "--width {0} --height {1} --seconds {2} --warmup 3 --out \"{3}\"", w, h, seconds, outFile)) { UseShellExecute = false };
            status(L.T("Benchmark läuft … (Esc im Benchmark-Fenster bricht ab)"));
            using (var p = Process.Start(psi))
            {
                sampler.Start();
                p.WaitForExit();
            }
            done = true;

            if (!File.Exists(outFile)) { error = L.T("Der Benchmark hat kein Ergebnis geschrieben."); return null; }
            var kv = new Dictionary<string, string>();
            foreach (var l in File.ReadAllLines(outFile, Encoding.UTF8))
            {
                int eq = l.IndexOf('=');
                if (eq > 0) kv[l.Substring(0, eq).Trim()] = l.Substring(eq + 1).Trim();
            }
            string stv;
            if (!kv.TryGetValue("status", out stv) || stv != "ok")
            {
                string msg;
                error = stv == "aborted" ? L.T("Benchmark abgebrochen.") : (kv.TryGetValue("message", out msg) ? msg : L.T("Unbekannter Fehler im Benchmark."));
                return null;
            }
            Func<string, double> num = k => { string v; double d; return kv.TryGetValue(k, out v) && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? d : double.NaN; };
            var r = new BenchResult
            {
                Resolution = w + "×" + h,
                AvgFps = num("avg_fps"), Low1 = num("low1_fps"), Low01 = num("low01_fps"),
                Frames = (int)num("frames")
            };
            lock (samples)
            {
                if (samples.Count > 0)
                {
                    double c = 0, pw = 0, t = 0; int np = 0;
                    foreach (var s in samples)
                    {
                        c += s.ClockGr;
                        if (!double.IsNaN(s.Power)) { pw += s.Power; np++; }
                        if (!double.IsNaN(s.Temp)) t = Math.Max(t, s.Temp);
                    }
                    r.AvgClock = c / samples.Count;
                    r.AvgPower = np > 0 ? pw / np : double.NaN;
                    r.MaxTemp = t > 0 ? t : double.NaN;
                }
            }
            return r;
        }

        /// <summary>Misst ein laufendes Spiel mit PresentMon (Konsolenversion).</summary>
        public static BenchResult RunPresentMon(string presentMonExe, string processName, int seconds, Action<string> status, out string error)
        {
            error = null;
            string csv = Path.Combine(Drs.DataDir, "presentmon.csv");
            try { File.Delete(csv); } catch { }
            string args = string.Format(CultureInfo.InvariantCulture,
                "--process_name \"{0}\" --output_file \"{1}\" --timed {2} --terminate_after_timed --stop_existing_session --session_name GpuTuner",
                processName, csv, seconds);
            var psi = new ProcessStartInfo(presentMonExe, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            status(L.T("Messe ") + processName + L.T(" für ") + seconds + L.T(" s … Spiel jetzt im Vordergrund spielen."));
            string output;
            using (var p = Process.Start(psi))
            {
                var e = p.StandardError.ReadToEndAsync();
                output = p.StandardOutput.ReadToEnd();
                if (!p.WaitForExit((seconds + 30) * 1000)) { try { p.Kill(); } catch { } }
                output += e.Result;
            }
            if (!File.Exists(csv)) { error = L.T("PresentMon hat keine Daten geliefert. Läuft das Spiel? Ausgabe: ") + Trunc(output); return null; }

            var lines = File.ReadAllLines(csv);
            if (lines.Length < 20) { error = L.T("Zu wenige Frames erfasst (") + Math.Max(0, lines.Length - 1) + ")."; return null; }
            var head = lines[0].Split(',');
            int col = -1;
            foreach (var name in new[] { "MsBetweenPresents", "FrameTime", "msBetweenPresents" })
            {
                for (int i = 0; i < head.Length; i++) if (string.Equals(head[i].Trim(), name, StringComparison.OrdinalIgnoreCase)) { col = i; break; }
                if (col >= 0) break;
            }
            if (col < 0) { error = L.T("Unbekanntes PresentMon-CSV-Format (keine Frametime-Spalte)."); return null; }
            var ft = new List<double>();
            for (int i = 1; i < lines.Length; i++)
            {
                var p = lines[i].Split(',');
                double d;
                if (p.Length > col && double.TryParse(p[col], NumberStyles.Float, CultureInfo.InvariantCulture, out d) && d > 0 && d < 5000) ft.Add(d);
            }
            if (ft.Count < 20) { error = L.T("Zu wenige gültige Frames."); return null; }
            double total = 0;
            foreach (var d in ft) total += d;
            var sorted = new List<double>(ft);
            sorted.Sort();
            Func<double, double> pct = q => sorted[(int)Math.Min(sorted.Count - 1, Math.Round(q * (sorted.Count - 1)))];
            return new BenchResult
            {
                Kind = L.T("Spiel"), Source = processName, Resolution = "-",
                AvgFps = ft.Count * 1000.0 / total, Low1 = 1000.0 / pct(0.99), Low01 = 1000.0 / pct(0.999), Frames = ft.Count
            };
        }

        static string Trunc(string s) { s = (s ?? "").Trim(); return s.Length > 300 ? s.Substring(0, 300) + " …" : s; }
    }
}
