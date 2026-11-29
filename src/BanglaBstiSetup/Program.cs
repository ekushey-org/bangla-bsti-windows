using System;
using System.Windows.Forms;

namespace BanglaBstiSetup
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            bool silentInstall = false;
            bool silentUninstall = false;
            bool uiUninstall = false;

            if (args != null)
            {
                foreach (string raw in args)
                {
                    if (string.IsNullOrWhiteSpace(raw)) continue;
                    string arg = raw.Trim().ToLowerInvariant();
                    if (arg == "/install" || arg == "--install" || arg == "-install" || arg == "/s" || arg == "/silent" || arg == "/quiet")
                    {
                        silentInstall = true;
                    }
                    else if (arg == "/uninstall" || arg == "--uninstall" || arg == "-uninstall")
                    {
                        silentUninstall = true;
                    }
                    else if (arg == "/uninstall-ui" || arg == "--uninstall-ui")
                    {
                        uiUninstall = true;
                    }
                    else if (arg == "/?" || arg == "/help" || arg == "--help" || arg == "-h")
                    {
                        MessageBox.Show(
                            "Bangla BSTI (Jatiya) Keyboard Layout Setup V" + InstallerCore.AppVersion + "\n\n" +
                            "Usage:\n" +
                            "  Bangla-BSTI-Setup.exe                Open graphical installer\n" +
                            "  Bangla-BSTI-Setup.exe /install       Silent install\n" +
                            "  Bangla-BSTI-Setup.exe /uninstall     Silent uninstall\n" +
                            "  Bangla-BSTI-Setup.exe /uninstall-ui  Open uninstaller prompt\n\n" +
                            "Log file: " + InstallerCore.LogFilePath,
                            "Bangla BSTI Setup — Command-Line Help",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Information);
                        return 0;
                    }
                }
            }

            if (silentUninstall)
            {
                try
                {
                    bool rebootNeeded;
                    InstallerCore core = new InstallerCore(null);
                    core.Uninstall(out rebootNeeded);
                    return rebootNeeded ? 3010 : 0; // 3010 = ERROR_SUCCESS_REBOOT_REQUIRED
                }
                catch
                {
                    return 1;
                }
            }

            if (silentInstall)
            {
                try
                {
                    InstallerCore core = new InstallerCore(null);
                    core.Install();
                    return 0;
                }
                catch
                {
                    return 1;
                }
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm(uiUninstall));
            return 0;
        }
    }
}
