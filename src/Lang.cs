// Sprachumschaltung Deutsch/Englisch.
// Quelltexte sind deutsch; L.T() liefert im englischen Modus die Übersetzung aus der eingebetteten Datei en.tsv.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;

namespace GpuTuner
{
    public static class L
    {
        static Dictionary<string, string> _en;
        static string _code;
        public static readonly HashSet<string> Missing = new HashSet<string>();

        public static string SettingsFile { get { return Path.Combine(Drs.DataDir, "settings.txt"); } }

        /// <summary>"de" oder "en". Reihenfolge: Umgebungsvariable GPUTUNER_LANG, settings.txt, Windows-Sprache.</summary>
        public static string Code
        {
            get
            {
                if (_code != null) return _code;
                string env = Environment.GetEnvironmentVariable("GPUTUNER_LANG");
                if (env == "de" || env == "en") return _code = env;
                try
                {
                    if (File.Exists(SettingsFile))
                        foreach (var l in File.ReadAllLines(SettingsFile, Encoding.UTF8))
                            if (l.StartsWith("lang=")) { string v = l.Substring(5).Trim(); if (v == "de" || v == "en") return _code = v; }
                }
                catch { }
                return _code = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "de" ? "de" : "en";
            }
        }

        public static bool En { get { return Code == "en"; } }

        /// <summary>Sprache festlegen (nur vor dem Aufbau der Oberfläche sinnvoll).</summary>
        public static void Set(string code) { if (code == "de" || code == "en") _code = code; }

        public static string T(string de)
        {
            if (de == null || !En) return de;
            if (_en == null) Load();
            string en;
            if (_en.TryGetValue(de, out en)) return en;
            if (de.Trim().Length > 0) lock (Missing) Missing.Add(de);
            return de;
        }

        static string Unescape(string s) { return s.Replace("\\n", "\n").Replace("\\t", "\t"); }

        static void Load()
        {
            _en = new Dictionary<string, string>();
            try
            {
                using (var st = Assembly.GetExecutingAssembly().GetManifestResourceStream("en.tsv"))
                using (var r = new StreamReader(st, Encoding.UTF8))
                {
                    string line;
                    while ((line = r.ReadLine()) != null)
                    {
                        if (line.Length == 0 || line.StartsWith("#")) continue;
                        int tab = line.IndexOf('\t');
                        if (tab <= 0) continue;
                        _en[Unescape(line.Substring(0, tab))] = Unescape(line.Substring(tab + 1));
                    }
                }
            }
            catch { }
        }
    }
}
