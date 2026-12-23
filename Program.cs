using System;
using System.IO;
using System.Windows.Forms;
using DJGopMixer.Forms;

namespace DJGopMixer
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) => LogAndShowCrash("UI Thread Error", e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            {
                if (e.ExceptionObject is Exception ex)
                    LogAndShowCrash("Fatal Error", ex);
            };

            try
            {
                ApplicationConfiguration.Initialize();
                Application.Run(new MainForm());
            }
            catch (Exception ex)
            {
                LogAndShowCrash("Startup Error", ex);
            }
        }

        private static void LogAndShowCrash(string title, Exception ex)
        {
            try
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "DJ_GOP_Ovidiu_Mixer");
                Directory.CreateDirectory(dir);
                string logPath = Path.Combine(dir, "crash_log.txt");
                string msg = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {title}\r\n{ex}\r\n\r\n";
                File.AppendAllText(logPath, msg);
                MessageBox.Show(
                    $"Aplicația a întâmpinat o eroare ({title}):\n\n{ex.Message}\n\nDetaliile au fost salvate în:\n{logPath}",
                    "DJ GOP Ovidiu Mixer - Eroare",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
            catch
            {
                MessageBox.Show(ex.ToString(), "Eroare critică", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
