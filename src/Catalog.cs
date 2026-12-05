// Katalog der Treiber-Einstellungen, die GPU Tuner verwaltet.
// IDs/Werte: NVIDIA NvApiDriverSettings.h (offiziell) bzw. – wo markiert – NVIDIA Profile Inspector (MIT).
using System.Collections.Generic;

namespace GpuTuner
{
    public class Opt
    {
        public string Label;
        public ulong Value;
        public Opt(string label, ulong value) { Label = label; Value = value; }
        public override string ToString() { return Label; }
    }

    public enum SettingKind { Dword, Qword, LowLatency }

    public class SettingDef
    {
        public string Key;
        public uint Id;
        public string Name;
        public string Help;
        public SettingKind Kind = SettingKind.Dword;
        public List<Opt> Options = new List<Opt>();
        public bool HasBest;
        public ulong Best;
        public string MinArch = "";   // "ada" = nur RTX 40+, "blackwell" = nur RTX 50
        public bool Experimental;

        public SettingDef(string key, uint id, string name, string help) { Key = key; Id = id; Name = name; Help = help; }
        public SettingDef O(string label, ulong value) { Options.Add(new Opt(label, value)); return this; }
        public SettingDef B(ulong best) { HasBest = true; Best = best; return this; }

        public string LabelFor(ulong v)
        {
            foreach (var o in Options) if (o.Value == v) return o.Label;
            if (Id == Catalog.FRL_FPS) return v + L.T(" FPS");
            return "0x" + v.ToString("X8");
        }
    }

    public static class Catalog
    {
        /// <summary>Sonderwert: Einstellung aus dem Profil entfernen (Treiber-/Global-Standard).</summary>
        public const ulong DEFAULT = ulong.MaxValue;

        public const uint PREFERRED_PSTATE = 0x1057EB71;
        public const uint PRERENDERLIMIT = 0x007BA09E;
        public const uint ULL_ENABLED = 0x10835000;    // Profile Inspector
        public const uint ULL_CPL_STATE = 0x0005F543;  // Profile Inspector
        public const uint VSYNCMODE = 0x00A879CF;
        public const uint FRL_FPS = 0x10835002;
        public const uint QUALITY_ENHANCEMENTS = 0x00CE2691;
        public const uint TRILINEAR_OPT = 0x002ECAF2;
        public const uint ANISO_SAMPLE_OPT = 0x00E73211;
        public const uint ANISO_FILTER_OPT = 0x0084CD70;
        public const uint THREADED_OPT = 0x20C1221E;
        public const uint SHADERCACHE_SIZE = 0x00AC8497;
        public const uint MFAA = 0x0098C1AC;

        public const uint DLSS_SR_OVERRIDE = 0x10E41E01;
        public const uint DLSS_SR_PRESET = 0x10E41DF3;
        public const uint DLSS_PRESET_PROFILE = 0x00634291; // Profile Inspector
        public const uint DLSS_SR_MODE = 0x10AFB768;
        public const uint DLAA_OVERRIDE = 0x10E41DF4;
        public const uint DLSS_RR_OVERRIDE = 0x10E41E02;
        public const uint DLSS_RR_PRESET = 0x10E41DF7;
        public const uint DLSS_FG_OVERRIDE = 0x10E41E03;

        public const uint RBAR_ENABLE = 0x000F00BA;    // Profile Inspector
        public const uint RBAR_ENABLE_V2 = 0x000BFA21; // Profile Inspector (ab Treiber 616.56)
        public const uint RBAR_OPTIONS = 0x000F00BB;   // Profile Inspector
        public const uint RBAR_SIZE = 0x000F00FF;      // Profile Inspector (QWORD)
        public const uint SMOOTH_MOTION = 0xB0D384C0;  // Profile Inspector
        public const uint SMOOTH_MOTION_APIS = 0xB0CC0875;

        public static readonly List<SettingDef> Performance = new List<SettingDef>
        {
            new SettingDef("pstate", PREFERRED_PSTATE, L.T("Energieverwaltungsmodus"),
                L.T("\"Maximale Leistung bevorzugen\" hält den GPU-Takt hoch und vermeidet Taktwechsel (weniger Ruckler, etwas höherer Verbrauch im Leerlauf von Spielen)."))
                .O(L.T("Optimale Leistung (Standard)"), 5).O(L.T("Adaptiv"), 0).O(L.T("Maximale Leistung bevorzugen"), 1).B(1),

            new SettingDef("lowlatency", 0, L.T("Modus mit niedriger Latenz"),
                L.T("Begrenzt die Warteschlange vorgerenderter Bilder. \"Ein\" = 1 Bild, \"Ultra\" = Just-in-time. Spiele mit NVIDIA Reflex ignorieren diese Einstellung. Bei reinem GPU-Limit kann Ultra minimal FPS kosten."))
                { Kind = SettingKind.LowLatency }
                .O(L.T("Aus"), 0).O(L.T("Ein"), 1).O(L.T("Ultra"), 2).B(1),

            new SettingDef("vsync", VSYNCMODE, L.T("Vertikale Synchronisierung"),
                L.T("Für maximale FPS und Benchmarks \"Aus\". Mit G-SYNC-Monitor ist \"Ein\" + FPS-Limit knapp unter der Bildwiederholrate die übliche Empfehlung."))
                .O(L.T("Anwendungsgesteuert (Standard)"), 0x60925292).O(L.T("Aus"), 0x08416747).O(L.T("Ein"), 0x47814940)
                .O(L.T("Schnell (Fast Sync)"), 0x18888888).O(L.T("Halbe Bildwiederholrate"), 0x32610244).B(0x08416747),

            new SettingDef("frl", FRL_FPS, L.T("Max. Bildrate (FPS-Limit)"),
                L.T("Treiberseitiges FPS-Limit. \"Aus\" für maximale Leistung; mit G-SYNC ca. 3 FPS unter der Monitorfrequenz."))
                .O(L.T("Aus"), 0).O(L.T("30 FPS"), 30).O(L.T("60 FPS"), 60).O(L.T("90 FPS"), 90).O(L.T("117 FPS"), 117).O(L.T("120 FPS"), 120)
                .O(L.T("141 FPS"), 141).O(L.T("144 FPS"), 144).O(L.T("162 FPS"), 162).O(L.T("165 FPS"), 165).O(L.T("237 FPS"), 237).O(L.T("240 FPS"), 240).B(0),

            new SettingDef("texq", QUALITY_ENHANCEMENTS, L.T("Texturfilterung – Qualität"),
                L.T("\"Hohe Leistung\" erlaubt alle Filter-Optimierungen. Meist 0–3 % mehr FPS, bei genauem Hinsehen etwas unschärfere Texturen in der Ferne."))
                .O(L.T("Hohe Qualität"), 0xFFFFFFF6).O(L.T("Qualität (Standard)"), 0).O(L.T("Leistung"), 0x0A).O(L.T("Hohe Leistung"), 0x14).B(0x14),

            new SettingDef("trilin", TRILINEAR_OPT, L.T("Texturfilterung – Trilineare Optimierung"),
                L.T("Spart Texturbandbreite. Wird bei \"Hohe Qualität\" ignoriert."))
                .O(L.T("Ein (Standard)"), 0).O(L.T("Aus"), 1).B(0),

            new SettingDef("anisosample", ANISO_SAMPLE_OPT, L.T("Texturfilterung – Anisotrope Muster-Optimierung"),
                L.T("Reduziert die Zahl der Texturproben bei anisotroper Filterung."))
                .O(L.T("Aus (Standard)"), 0).O(L.T("Ein"), 1).B(1),

            new SettingDef("anisofilter", ANISO_FILTER_OPT, L.T("Texturfilterung – Anisotrope Filter-Optimierung"),
                L.T("Nutzt bilineare statt trilineare Filterung innerhalb der anisotropen Filterung. Spart Leistung, kann Übergänge sichtbarer machen."))
                .O(L.T("Aus (Standard)"), 0).O(L.T("Ein"), 1).B(1),

            new SettingDef("threaded", THREADED_OPT, L.T("Threaded Optimization"),
                L.T("Verteilt Treiberarbeit auf mehrere CPU-Kerne (v. a. OpenGL). \"Auto\" ist in fast allen Fällen richtig."))
                .O(L.T("Auto (Standard)"), 0).O(L.T("Ein"), 1).O(L.T("Aus"), 2).B(0),

            new SettingDef("shadercache", SHADERCACHE_SIZE, L.T("Shader-Cache-Größe"),
                L.T("Größerer Cache = weniger Nachladeruckler (Shader-Kompilierung) bei großen Spielen."))
                .O(L.T("Aus"), 0).O(L.T("1 GB"), 0x400).O(L.T("5 GB"), 0x1400).O(L.T("10 GB"), 0x2800).O(L.T("100 GB"), 0x19000).O(L.T("Unbegrenzt"), 0xFFFFFFFF).B(0x2800),

            new SettingDef("mfaa", MFAA, L.T("MFAA (Multi-Frame-Antialiasing)"),
                L.T("Nur bei MSAA aktiv; kann mit manchen Spielen flackern."))
                .O(L.T("Aus (Standard)"), 0).O(L.T("Ein"), 1).B(0),
        };

        static SettingDef Presets(SettingDef d, bool rr)
        {
            d.O(L.T("Aus (Spiel entscheidet)"), 0).O(L.T("Neuestes / empfohlenes Modell"), 0x00FFFFFF);
            if (!rr)
            {
                d.O(L.T("Preset K (Transformer Gen 1 – gut für RTX 20/30)"), 11)
                 .O(L.T("Preset J (Transformer Gen 1)"), 10)
                 .O(L.T("Preset L (Transformer Gen 2 – schwerer auf RTX 20/30)"), 12)
                 .O(L.T("Preset M (Transformer Gen 2 – schwerer auf RTX 20/30)"), 13)
                 .O(L.T("Preset E (CNN)"), 5).O(L.T("Preset C (CNN)"), 3).O(L.T("Preset A (CNN)"), 1);
            }
            else
            {
                d.O(L.T("Preset D (Transformer Gen 1)"), 4).O(L.T("Preset E (Transformer Gen 1)"), 5).O(L.T("Preset F (Transformer Gen 2)"), 6)
                 .O(L.T("Preset A (CNN)"), 1).O(L.T("Preset B (CNN)"), 2).O(L.T("Preset C (CNN)"), 3);
            }
            return d;
        }

        public static readonly List<SettingDef> Dlss = new List<SettingDef>
        {
            new SettingDef("dlss_sr", DLSS_SR_OVERRIDE, L.T("DLSS Super Resolution: Override"),
                L.T("Ersetzt die DLSS-Version des Spiels durch die neueste im Treiber installierte (wie \"DLSS Override\" in der NVIDIA App). Funktioniert auf RTX 20/30/40/50 in Spielen mit DLSS 2 oder neuer."))
                .O(L.T("Aus (Standard)"), 0).O(L.T("Ein"), 1).B(1),
            Presets(new SettingDef("dlss_sr_preset", DLSS_SR_PRESET, L.T("DLSS Super Resolution: Modell-Preset"),
                L.T("Erzwingt ein KI-Modell. Für RTX 30 ist Preset K der beste Kompromiss aus Bild und Leistung; L/M (Gen 2) sehen besser aus, kosten auf RTX 20/30 aber spürbar mehr Leistung (kein FP8).")), false).B(11),
            new SettingDef("dlss_sr_mode", DLSS_SR_MODE, L.T("DLSS Super Resolution: Qualitätsstufe erzwingen"),
                L.T("Überschreibt die im Spiel gewählte DLSS-Stufe. \"Spiel entscheidet\" ist Standard."))
                .O(L.T("Spiel entscheidet (Standard)"), 3).O(L.T("DLAA (native Auflösung)"), 4).O(L.T("Qualität (67 %)"), 2).O(L.T("Ausgewogen (58 %)"), 1)
                .O(L.T("Leistung (50 %)"), 0).O(L.T("Ultra-Leistung (33 %)"), 5).B(3),
            new SettingDef("dlaa", DLAA_OVERRIDE, L.T("Alle DLSS-Stufen als DLAA rendern"),
                L.T("Bessere Bildqualität, aber deutlich weniger FPS – das Gegenteil von \"Best Performance\"."))
                .O(L.T("Aus (Standard)"), 0).O(L.T("Ein"), 1).B(0),
            new SettingDef("dlss_rr", DLSS_RR_OVERRIDE, L.T("DLSS Ray Reconstruction: Override"),
                L.T("Neueste Ray-Reconstruction-Version verwenden (nur Spiele mit DLSS-RR, z. B. Cyberpunk 2077, Alan Wake 2)."))
                .O(L.T("Aus (Standard)"), 0).O(L.T("Ein"), 1).B(1),
            Presets(new SettingDef("dlss_rr_preset", DLSS_RR_PRESET, L.T("DLSS Ray Reconstruction: Modell-Preset"),
                L.T("Erzwingt ein Ray-Reconstruction-Modell.")), true).B(0x00FFFFFF),
            new SettingDef("dlss_fg", DLSS_FG_OVERRIDE, L.T("DLSS Frame Generation: Override"),
                L.T("Nur RTX 40/50 – NVIDIA gibt Frame Generation nur für diese Generationen frei. Auf RTX 30 wirkungslos."))
                { MinArch = "ada" }
                .O(L.T("Aus (Standard)"), 0).O(L.T("Ein"), 1).B(1),
        };

        /// <summary>Alle Einstellungen, die in Sicherungen pro Profil erfasst werden.</summary>
        public static IEnumerable<uint> AllManagedIds()
        {
            foreach (var d in Performance) if (d.Kind != SettingKind.LowLatency) yield return d.Id;
            yield return PRERENDERLIMIT; yield return ULL_ENABLED; yield return ULL_CPL_STATE;
            foreach (var d in Dlss) yield return d.Id;
            yield return DLSS_PRESET_PROFILE;
            yield return RBAR_ENABLE; yield return RBAR_ENABLE_V2; yield return RBAR_OPTIONS; yield return RBAR_SIZE;
            yield return SMOOTH_MOTION; yield return SMOOTH_MOTION_APIS;
        }

        public static string NameOf(uint id)
        {
            foreach (var d in Performance) if (d.Id == id) return d.Name;
            foreach (var d in Dlss) if (d.Id == id) return d.Name;
            switch (id)
            {
                case ULL_ENABLED: case ULL_CPL_STATE: return L.T("Niedrige Latenz \"Ultra\" (es wird \"Ein\" verwendet)");
                case PRERENDERLIMIT: return "Max. vorgerenderte Bilder";
                case DLSS_PRESET_PROFILE: return L.T("DLSS-Preset-Profil (Zusatzschalter, nicht nötig)");
                case RBAR_ENABLE: case RBAR_ENABLE_V2: case RBAR_OPTIONS: case RBAR_SIZE: return "Resizable BAR (Teilwert)";
                case SMOOTH_MOTION: case SMOOTH_MOTION_APIS: return "Smooth Motion";
            }
            return L.T("Einstellung 0x") + id.ToString("X8");
        }

        public static readonly HashSet<uint> QwordIds = new HashSet<uint> { RBAR_SIZE };
    }
}
