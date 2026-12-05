// Low-Level-Zugriff auf die NVIDIA Driver Settings (DRS) über nvapi64.dll.
// Funktions-IDs aus NVIDIA nvapi_interface.h (github.com/NVIDIA/nvapi, MIT).
// Struktur-Layouts wurden gegen die offiziellen Header (MinGW, x64) ausgemessen:
//   NVDRS_SETTING        12320 Bytes  (name@4, id@4100, type@4104, location@4108,
//                                      isCurrentPredefined@4112, isPredefinedValid@4116,
//                                      predefined@4120, current@8220)
//   NVDRS_APPLICATION_V4 20492 Bytes  (isPredefined@4, appName@8, friendly@4104, launcher@8200,
//                                      fileInFolder@12296, flags@16392, commandLine@16396)
//   NVDRS_PROFILE         4116 Bytes  (name@4, gpuSupport@4100, isPredefined@4104,
//                                      numOfApps@4108, numOfSettings@4112)
using System;
using System.Runtime.InteropServices;
using System.Text;

namespace GpuTuner
{
    public class NvapiException : Exception
    {
        public int Status;
        public NvapiException(string msg, int status) : base(msg) { Status = status; }
    }

    public static class Nv
    {
        public const int OK = 0;
        public const int SETTING_NOT_FOUND = -160;
        public const int PROFILE_NOT_FOUND = -163;
        public const int EXECUTABLE_NOT_FOUND = -166;
        public const int EXECUTABLE_ALREADY_IN_USE = -167;
        public const int INVALID_USER_PRIVILEGE = -137;
        public const int ACCESS_DENIED = -175;

        public const int SETTING_SIZE = 12320;
        public const int APP_SIZE = 20492;
        public const int PROFILE_SIZE = 4116;
        public const uint SETTING_VER = 12320u | (1u << 16);
        public const uint APP_VER = 20492u | (4u << 16);
        public const uint PROFILE_VER = 4116u | (1u << 16);

        // Offsets NVDRS_SETTING
        const int S_NAME = 4, S_ID = 4100, S_TYPE = 4104, S_LOC = 4108, S_ISCURPRE = 4112, S_ISPREVALID = 4116, S_PRE = 4120, S_CUR = 8220;

        public const int TYPE_DWORD = 0, TYPE_BINARY = 1, TYPE_STRING = 2, TYPE_WSTRING = 3, TYPE_QWORD = 4;
        public const int LOC_CURRENT = 0, LOC_GLOBAL = 1, LOC_BASE = 2, LOC_DEFAULT = 3;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr LoadLibraryW(string name);
        [DllImport("kernel32.dll", CharSet = CharSet.Ansi)]
        static extern IntPtr GetProcAddress(IntPtr h, string name);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate IntPtr QI(uint id);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] public delegate int D_Void();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] public delegate int D_PtrOut(ref IntPtr p);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] public delegate int D_Ptr(IntPtr p);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] public delegate int D_SessPtrOut(IntPtr s, ref IntPtr p);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] public delegate int D_SessPtr(IntPtr s, IntPtr p);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] public delegate int D_SessStrPtrOut(IntPtr s, byte[] name, ref IntPtr p);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] public delegate int D_SessStr(IntPtr s, byte[] name);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] public delegate int D_SessBufPtrOut(IntPtr s, [In, Out] byte[] buf, ref IntPtr p);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] public delegate int D_SessPtrBuf(IntPtr s, IntPtr p, [In, Out] byte[] buf);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] public delegate int D_SessPtrIdBuf(IntPtr s, IntPtr p, uint id, [In, Out] byte[] buf);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] public delegate int D_SessPtrId(IntPtr s, IntPtr p, uint id);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] public delegate int D_SetEx(IntPtr s, IntPtr p, [In, Out] byte[] buf, uint a, uint b);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] public delegate int D_GetEx(IntPtr s, IntPtr p, uint id, [In, Out] byte[] buf, ref uint x);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] public delegate int D_SessIdxPtrOut(IntPtr s, uint idx, ref IntPtr p);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] public delegate int D_FindApp(IntPtr s, byte[] app, ref IntPtr profile, [In, Out] byte[] appBuf);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] public delegate int D_DelApp(IntPtr s, IntPtr p, byte[] app);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] public delegate int D_DriverVer(ref uint ver, StringBuilder branch);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] public delegate int D_ErrMsg(int status, StringBuilder msg);

        public static D_Void Initialize;
        public static D_PtrOut CreateSession;
        public static D_Ptr DestroySession, LoadSettings, SaveSettings;
        public static D_SessStr LoadSettingsFromFile, SaveSettingsToFile;
        public static D_SessPtrOut GetBaseProfile;
        public static D_SessStrPtrOut FindProfileByName;
        public static D_SessBufPtrOut CreateProfile;
        public static D_SessPtr DeleteProfile;
        public static D_SessPtrBuf GetProfileInfo, CreateApplication, SetSetting;
        public static D_SessPtrIdBuf GetSetting;
        public static D_SessPtrId DeleteProfileSetting, RestoreProfileDefaultSetting;
        public static D_SessIdxPtrOut EnumProfiles;
        public static D_FindApp FindApplicationByName;
        public static D_DelApp DeleteApplication;
        public static D_DriverVer GetDriverAndBranchVersion;
        public static D_ErrMsg GetErrorMessage;

        public static bool Available { get; private set; }
        public static string LoadError { get; private set; }

        static T Get<T>(QI qi, uint id) where T : class
        {
            IntPtr p = qi(id);
            if (p == IntPtr.Zero) return null;
            return Marshal.GetDelegateForFunctionPointer(p, typeof(T)) as T;
        }

        public static bool Load()
        {
            if (Available) return true;
            if (Mock.Enabled) { Mock.Install(); Available = true; return true; }
            try
            {
                if (IntPtr.Size != 8) { LoadError = "Programm muss als 64-Bit laufen."; return false; }
                IntPtr lib = LoadLibraryW("nvapi64.dll");
                if (lib == IntPtr.Zero) { LoadError = "nvapi64.dll nicht gefunden – ist ein NVIDIA-Treiber installiert?"; return false; }
                IntPtr qip = GetProcAddress(lib, "nvapi_QueryInterface");
                if (qip == IntPtr.Zero) { LoadError = "nvapi_QueryInterface nicht gefunden."; return false; }
                var qi = (QI)Marshal.GetDelegateForFunctionPointer(qip, typeof(QI));

                Initialize = Get<D_Void>(qi, 0x0150E828);
                if (Initialize == null) { LoadError = "NvAPI_Initialize fehlt."; return false; }
                int st = Initialize();
                if (st != OK) { LoadError = "NvAPI_Initialize fehlgeschlagen (" + st + ") – keine NVIDIA-GPU aktiv?"; return false; }

                GetErrorMessage = Get<D_ErrMsg>(qi, 0x6C2D048C);
                GetDriverAndBranchVersion = Get<D_DriverVer>(qi, 0x2926AAAD);
                CreateSession = Get<D_PtrOut>(qi, 0x0694D52E);
                DestroySession = Get<D_Ptr>(qi, 0xDAD9CFF8);
                LoadSettings = Get<D_Ptr>(qi, 0x375DBD6B);
                SaveSettings = Get<D_Ptr>(qi, 0xFCBC7E14);
                LoadSettingsFromFile = Get<D_SessStr>(qi, 0xD3EDE889);
                SaveSettingsToFile = Get<D_SessStr>(qi, 0x2BE25DF8);
                GetBaseProfile = Get<D_SessPtrOut>(qi, 0xDA8466A0);
                FindProfileByName = Get<D_SessStrPtrOut>(qi, 0x7E4A9A0B);
                CreateProfile = Get<D_SessBufPtrOut>(qi, 0xCC176068);
                DeleteProfile = Get<D_SessPtr>(qi, 0x17093206);
                GetProfileInfo = Get<D_SessPtrBuf>(qi, 0x61CD6FD6);
                CreateApplication = Get<D_SessPtrBuf>(qi, 0x4347A9DE);
                FindApplicationByName = Get<D_FindApp>(qi, 0xEEE566B2);
                DeleteApplication = Get<D_DelApp>(qi, 0x2C694BC6);
                // Neuere Varianten (wie NVIDIA Profile Inspector), Fallback auf die dokumentierten Funktionen
                var setEx = Get<D_SetEx>(qi, 0x8A2CF5F5);
                var getEx = Get<D_GetEx>(qi, 0xEA99498D);
                SetSetting = setEx != null ? (D_SessPtrBuf)((s2, p2, b2) => setEx(s2, p2, b2, 0, 0)) : Get<D_SessPtrBuf>(qi, 0x577DD202);
                GetSetting = getEx != null ? (D_SessPtrIdBuf)((s2, p2, id2, b2) => { uint x = 0; return getEx(s2, p2, id2, b2, ref x); }) : Get<D_SessPtrIdBuf>(qi, 0x73BF8338);
                DeleteProfileSetting = Get<D_SessPtrId>(qi, 0xE4A26362);
                RestoreProfileDefaultSetting = Get<D_SessPtrId>(qi, 0x53F0381E);
                EnumProfiles = Get<D_SessIdxPtrOut>(qi, 0xBC371EE0);

                if (CreateSession == null || LoadSettings == null || SaveSettings == null || GetSetting == null || SetSetting == null || GetBaseProfile == null)
                { LoadError = "Benötigte NVAPI-Funktionen fehlen (Treiber zu alt?)."; return false; }
                Available = true;
                return true;
            }
            catch (DllNotFoundException)
            {
                LoadError = "nvapi64.dll / kernel32.dll nicht ladbar – läuft das Programm unter Windows mit NVIDIA-Treiber?";
                return false;
            }
            catch (Exception ex)
            {
                LoadError = "NVAPI-Fehler: " + ex.Message;
                return false;
            }
        }

        public static string ErrText(int st)
        {
            try
            {
                if (GetErrorMessage != null)
                {
                    var sb = new StringBuilder(64);
                    if (GetErrorMessage(st, sb) == OK) return sb.ToString() + " (" + st + ")";
                }
            }
            catch { }
            return "NVAPI-Status " + st;
        }

        public static void Check(int st, string what)
        {
            if (st != OK) throw new NvapiException(what + ": " + ErrText(st), st);
        }

        public static string DriverVersion()
        {
            if (!Available || GetDriverAndBranchVersion == null) return "";
            uint v = 0;
            var sb = new StringBuilder(64);
            if (GetDriverAndBranchVersion(ref v, sb) != OK) return "";
            return (v / 100) + "." + (v % 100).ToString("00");
        }

        // ---------- Puffer-Helfer ----------
        public static byte[] NewSetting(uint id) { var b = new byte[SETTING_SIZE]; PutU32(b, 0, SETTING_VER); PutU32(b, S_ID, id); return b; }
        public static byte[] NewApp() { var b = new byte[APP_SIZE]; PutU32(b, 0, APP_VER); return b; }
        public static byte[] NewProfile() { var b = new byte[PROFILE_SIZE]; PutU32(b, 0, PROFILE_VER); return b; }

        public static void PutU32(byte[] b, int off, uint v) { Buffer.BlockCopy(BitConverter.GetBytes(v), 0, b, off, 4); }
        public static void PutU64(byte[] b, int off, ulong v) { Buffer.BlockCopy(BitConverter.GetBytes(v), 0, b, off, 8); }
        public static uint U32(byte[] b, int off) { return BitConverter.ToUInt32(b, off); }
        public static ulong U64(byte[] b, int off) { return BitConverter.ToUInt64(b, off); }
        public static void PutWStr(byte[] b, int off, string s, int maxChars = 2048)
        {
            if (s.Length > maxChars - 1) s = s.Substring(0, maxChars - 1);
            var raw = Encoding.Unicode.GetBytes(s);
            Buffer.BlockCopy(raw, 0, b, off, raw.Length);
        }
        public static string WStr(byte[] b, int off, int maxChars = 2048)
        {
            string s = Encoding.Unicode.GetString(b, off, maxChars * 2);
            int z = s.IndexOf('\0');
            return z >= 0 ? s.Substring(0, z) : s;
        }

        /// <summary>NvAPI_UnicodeString = NvU16[2048] (fester Puffer, nullterminiert)</summary>
        public static byte[] UStr(string s) { var b = new byte[4096]; PutWStr(b, 0, s ?? ""); return b; }

        // Setting-Felder
        public static int SettingType(byte[] s) { return (int)U32(s, S_TYPE); }
        public static int SettingLocation(byte[] s) { return (int)U32(s, S_LOC); }
        public static bool SettingIsPredefinedValid(byte[] s) { return U32(s, S_ISPREVALID) != 0; }
        public static bool SettingIsCurrentPredefined(byte[] s) { return U32(s, S_ISCURPRE) != 0; }
        public static ulong SettingCurrent(byte[] s) { return SettingType(s) == TYPE_QWORD ? U64(s, S_CUR) : U32(s, S_CUR); }
        public static ulong SettingPredefined(byte[] s) { return SettingType(s) == TYPE_QWORD ? U64(s, S_PRE) : U32(s, S_PRE); }
        public static byte[] MakeDword(uint id, uint value) { var s = NewSetting(id); PutU32(s, S_TYPE, TYPE_DWORD); PutU32(s, S_CUR, value); return s; }
        public static byte[] MakeQword(uint id, ulong value) { var s = NewSetting(id); PutU32(s, S_TYPE, TYPE_QWORD); PutU64(s, S_CUR, value); return s; }

        // Profil-Felder
        public static string ProfileName(byte[] p) { return WStr(p, 4); }
        public static bool ProfileIsPredefined(byte[] p) { return U32(p, 4104) != 0; }
        public static uint ProfileNumApps(byte[] p) { return U32(p, 4108); }
        public static void SetProfileName(byte[] p, string n) { PutWStr(p, 4, n); }
        public static void SetProfileGpuSupport(byte[] p, uint v) { PutU32(p, 4100, v); }

        // Anwendungs-Felder
        public static void SetAppName(byte[] a, string n) { PutWStr(a, 8, n); }
        public static void SetAppFriendly(byte[] a, string n) { PutWStr(a, 4104, n); }
    }
}
