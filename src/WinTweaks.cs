// Windows-Einstellungen, die die Spieleleistung beeinflussen.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace GpuTuner
{
    public class Tweak
    {
        public string Key, Name, Help;
        public bool NeedsReboot;
        public Func<bool?> IsOn;         // null = unbekannt
        public Action<bool> Set;
    }

    public static class WinTweaks
    {
        const string GfxDrivers = @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers";
        const string DxUser = @"Software\Microsoft\DirectX\UserGpuPreferences";

        static object Get(RegistryHive hive, string path, string name)
        {
            try
            {
                using (var b = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64))
                using (var k = b.OpenSubKey(path))
                    return k == null ? null : k.GetValue(name);
            }
            catch { return null; }
        }

        static void SetDword(RegistryHive hive, string path, string name, int value)
        {
            using (var b = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64))
            using (var k = b.CreateSubKey(path))
                k.SetValue(name, value, RegistryValueKind.DWord);
        }

        static int? Dw(RegistryHive hive, string path, string name)
        {
            var v = Get(hive, path, name);
            if (v is int) return (int)v;
            return null;
        }

        // DirectXUserGlobalSettings: "Key=Value;Key2=Value2;"
        static Dictionary<string, string> DxGlobal()
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var s = Get(RegistryHive.CurrentUser, DxUser, "DirectXUserGlobalSettings") as string;
            if (s != null)
                foreach (var part in s.Split(';'))
                {
                    int eq = part.IndexOf('=');
                    if (eq > 0) d[part.Substring(0, eq).Trim()] = part.Substring(eq + 1).Trim();
                }
            return d;
        }

        static void SetDxGlobal(string key, string value)
        {
            var d = DxGlobal();
            d[key] = value;
            var sb = new StringBuilder();
            foreach (var kv in d) sb.Append(kv.Key).Append('=').Append(kv.Value).Append(';');
            using (var b = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64))
            using (var k = b.CreateSubKey(DxUser))
                k.SetValue("DirectXUserGlobalSettings", sb.ToString(), RegistryValueKind.String);
        }

        public static readonly List<Tweak> All = new List<Tweak>
        {
            new Tweak
            {
                Key = "hags", Name = L.T("Hardwarebeschleunigte GPU-Planung (HAGS)"), NeedsReboot = true,
                Help = L.T("Lässt die GPU ihren Speicher selbst planen. Senkt die Latenz leicht und ist für DLSS Frame Generation (RTX 40/50) Pflicht. Neustart nötig."),
                IsOn = () => { var v = Dw(RegistryHive.LocalMachine, GfxDrivers, "HwSchMode"); return v.HasValue ? (bool?)(v.Value == 2) : null; },
                Set = on => SetDword(RegistryHive.LocalMachine, GfxDrivers, "HwSchMode", on ? 2 : 1)
            },
            new Tweak
            {
                Key = "gamemode", Name = L.T("Windows-Spielmodus"),
                Help = L.T("Windows priorisiert das Spiel im Vordergrund und verschiebt Updates/Hintergrundarbeit."),
                IsOn = () => { var v = Dw(RegistryHive.CurrentUser, @"Software\Microsoft\GameBar", "AutoGameModeEnabled"); return v.HasValue ? v.Value == 1 : true; },
                Set = on => { SetDword(RegistryHive.CurrentUser, @"Software\Microsoft\GameBar", "AutoGameModeEnabled", on ? 1 : 0); SetDword(RegistryHive.CurrentUser, @"Software\Microsoft\GameBar", "AllowAutoGameMode", on ? 1 : 0); }
            },
            new Tweak
            {
                Key = "windowed", Name = L.T("Optimierungen für Spiele im Fenstermodus"),
                Help = L.T("Schaltet ältere DX10/11-Spiele im (randlosen) Fenster auf das moderne Flip-Modell: weniger Latenz, VRR/Auto-HDR möglich."),
                IsOn = () => { string v; return DxGlobal().TryGetValue("SwapEffectUpgradeEnable", out v) ? v == "1" : false; },
                Set = on => SetDxGlobal("SwapEffectUpgradeEnable", on ? "1" : "0")
            },
            new Tweak
            {
                Key = "gamedvr", Name = L.T("Xbox-Hintergrundaufnahme (Game DVR) AUS"),
                Help = L.T("Die ständige Hintergrundaufzeichnung der Xbox Game Bar kostet etwas GPU-Leistung. Häkchen = Aufnahme ausgeschaltet."),
                IsOn = () =>
                {
                    var a = Dw(RegistryHive.CurrentUser, @"System\GameConfigStore", "GameDVR_Enabled");
                    var b = Dw(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled");
                    return (a.HasValue && a.Value == 0) && (!b.HasValue || b.Value == 0);
                },
                Set = on =>
                {
                    SetDword(RegistryHive.CurrentUser, @"System\GameConfigStore", "GameDVR_Enabled", on ? 0 : 1);
                    SetDword(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", on ? 0 : 1);
                }
            },
        };

        // ---------------- Energiesparplan ----------------
        public const string GUID_BALANCED = "381b4222-f694-41f0-9685-ff5bb260df2e";
        public const string GUID_HIGH = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
        public const string GUID_ULTIMATE_TEMPLATE = "e9a42b02-d5df-448d-aa00-03f14749eb61";

        public static string PowerCfg(string args)
        {
            try
            {
                var psi = new ProcessStartInfo("powercfg.exe", args)
                {
                    UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.GetEncoding(850)
                };
                using (var p = Process.Start(psi))
                {
                    string o = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
                    p.WaitForExit(10000);
                    return o;
                }
            }
            catch (Exception ex) { return ex.Message; }
        }

        public class Plan { public string Guid, Name; public bool Active; public override string ToString() { return Name + (Active ? L.T("  (aktiv)") : ""); } }

        public static List<Plan> Plans()
        {
            var list = new List<Plan>();
            string o = PowerCfg("/list");
            foreach (Match m in Regex.Matches(o, @"([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})\s+\((.+?)\)\s*(\*)?"))
                list.Add(new Plan { Guid = m.Groups[1].Value.ToLowerInvariant(), Name = m.Groups[2].Value.Trim(), Active = m.Groups[3].Success });
            return list;
        }

        public static string ActivatePlan(string guid) { return PowerCfg("/setactive " + guid); }

        /// <summary>Höchstleistung oder Ultimative Leistung aktivieren (legt den Plan bei Bedarf an).</summary>
        public static string ActivateBest(bool ultimate)
        {
            var plans = Plans();
            if (ultimate)
            {
                foreach (var p in plans)
                    if (p.Name.IndexOf("Ultimat", StringComparison.OrdinalIgnoreCase) >= 0) return ActivatePlan(p.Guid);
                string o = PowerCfg("-duplicatescheme " + GUID_ULTIMATE_TEMPLATE);
                var m = Regex.Match(o, @"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}");
                if (m.Success) return ActivatePlan(m.Value);
                return L.T("Ultimative Leistung nicht verfügbar: ") + o;
            }
            foreach (var p in plans) if (p.Guid == GUID_HIGH) return ActivatePlan(p.Guid);
            string d = PowerCfg("-duplicatescheme " + GUID_HIGH);
            var m2 = Regex.Match(d, @"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}");
            if (m2.Success) return ActivatePlan(m2.Value);
            return ActivatePlan(GUID_HIGH);
        }

        // ---------------- Power-Limit beim Anmelden ----------------
        public const string TaskName = "GPU Tuner Power-Limit";

        public static string Schtasks(string args)
        {
            try
            {
                var psi = new ProcessStartInfo("schtasks.exe", args)
                {
                    UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.GetEncoding(850)
                };
                using (var p = Process.Start(psi))
                {
                    string o = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
                    p.WaitForExit(15000);
                    return (p.ExitCode == 0 ? "" : "Fehler: ") + o.Trim();
                }
            }
            catch (Exception ex) { return "Fehler: " + ex.Message; }
        }

        public static bool AutostartTaskExists() { return !Schtasks("/Query /TN \"" + TaskName + "\"").StartsWith("Fehler"); }

        public static string CreateAutostartTask(string smiPath, int watts)
        {
            string tr = "\\\"" + smiPath + "\\\" -i 0 -pl " + watts;
            return Schtasks("/Create /F /TN \"" + TaskName + "\" /SC ONLOGON /RL HIGHEST /DELAY 0000:30 /TR \"" + tr + "\"");
        }

        public static string DeleteAutostartTask() { return Schtasks("/Delete /F /TN \"" + TaskName + "\""); }
    }
}
