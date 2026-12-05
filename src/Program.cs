using System;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Runtime.Versioning;
using System.Windows.Forms;

[assembly: AssemblyTitle("GPU Tuner")]
[assembly: AssemblyProduct("GPU Tuner")]
[assembly: AssemblyDescription("NVIDIA-Treiberprofile, DLSS-Override, Power-Limit und Benchmark")]
[assembly: AssemblyVersion("1.1.0.0")]
[assembly: TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]
[assembly: AssemblyFileVersion("1.1.0.0")]

namespace GpuTuner
{
    static class Program
    {
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

        static bool IsAdmin()
        {
            try { return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator); }
            catch { return false; }
        }

        [STAThread]
        static void Main(string[] args)
        {
            if (Mock.Enabled && Environment.GetEnvironmentVariable("GT_SELFTEST") == "1") { Environment.Exit(SelfTest.Run()); return; }
            try { if (Environment.OSVersion.Platform == PlatformID.Win32NT) SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            // Treiberprofile, Power-Limit und HAGS brauchen Administratorrechte.
            if (Environment.OSVersion.Platform == PlatformID.Win32NT && !IsAdmin())
            {
                try
                {
                    Process.Start(new ProcessStartInfo(Application.ExecutablePath) { Verb = "runas", UseShellExecute = true });
                    return;
                }
                catch
                {
                    MessageBox.Show(L.T("GPU Tuner braucht Administratorrechte, um NVIDIA-Profile und das Power-Limit zu ändern.\nEs startet jetzt nur mit Lesezugriff."),
                        "GPU Tuner", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            App.Load();
            if (App.DisclaimerAccepted < Disclaimer.Version)
            {
                if (!Disclaimer.Show(null, true)) return;
                App.DisclaimerAccepted = Disclaimer.Version;
                if (App.ChosenLang != null) L.Set(App.ChosenLang);
                App.Save();
            }
            Application.ThreadException += (s, e) => Report(e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Report(e.ExceptionObject as Exception);
            Application.Run(new MainForm());
        }

        static void Report(Exception ex)
        {
            try
            {
                string f = System.IO.Path.Combine(Drs.DataDir, "error.log");
                System.IO.File.AppendAllText(f, DateTime.Now + "\r\n" + ex + L.T("\r\n\r\n"));
                MessageBox.Show(L.T("Unerwarteter Fehler:\n\n") + (ex != null ? ex.Message : "?") + L.T("\n\nDetails: ") + f, "GPU Tuner", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch { }
        }
    }
}
