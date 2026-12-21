using System;
using System.Threading;
using System.Windows.Forms;

namespace ZapretGUI
{
    internal static class Program
    {
        private const string MutexName = @"Local\WISP_SingleInstance_v1";
        private const string ShowEventName = @"Local\WISP_ShowWindow_v1";

        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            UiScale.Initialize();

            bool createdNew;
            using (Mutex mutex = new Mutex(true, MutexName, out createdNew))
            using (EventWaitHandle showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName))
            {
                if (!createdNew)
                {
                    try
                    {
                        showEvent.Set();
                    }
                    catch
                    {
                    }
                    return;
                }

                ZapretSettings settings = ZapretEngine.LoadSettings();
                string zapretRoot = ZapretEngine.ResolveZapretRoot();

                if (string.IsNullOrEmpty(zapretRoot))
                {
                    using (FolderBrowserDialog fbd = new FolderBrowserDialog())
                    {
                        fbd.Description = "Выберите папку с Zapret (где находятся папка bin и профили)";
                        fbd.ShowNewFolderButton = false;
                        if (fbd.ShowDialog() == DialogResult.OK && ZapretEngine.IsValidZapretRoot(fbd.SelectedPath))
                        {
                            zapretRoot = fbd.SelectedPath;
                            settings.ZapretDir = zapretRoot;
                            ZapretEngine.SaveSettings(settings);
                        }
                        else
                        {
                            MessageBox.Show(
                                "Не найдена папка Zapret (отсутствует bin\\winws2.exe).\r\nПоместите WISP.exe в папку с Zapret или выберите её при следующем запуске.",
                                "WISP",
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Error);
                            return;
                        }
                    }
                }

                using (ZapretEngine engine = new ZapretEngine(zapretRoot))
                using (MainForm form = new MainForm(engine, settings))
                {
                    bool shuttingDown = false;
                    Thread listener = new Thread(delegate()
                    {
                        while (!shuttingDown)
                        {
                            try
                            {
                                showEvent.WaitOne();
                                if (shuttingDown)
                                {
                                    break;
                                }
                                if (!form.IsDisposed && form.IsHandleCreated)
                                {
                                    form.BeginInvoke((MethodInvoker)delegate
                                    {
                                        form.RestoreFromTray();
                                    });
                                }
                            }
                            catch
                            {
                                break;
                            }
                        }
                    });
                    listener.IsBackground = true;
                    listener.Start();

                    try
                    {
                        Application.Run(form);
                    }
                    finally
                    {
                        shuttingDown = true;
                        try { showEvent.Set(); } catch { }
                        try { engine.Stop(true); } catch { }
                    }
                }
            }
        }
    }
}
