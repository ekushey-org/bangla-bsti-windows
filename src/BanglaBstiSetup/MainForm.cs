using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BanglaBstiSetup
{
    public sealed class MainForm : Form
    {
        private readonly PictureBox _logoBox;
        private readonly Label _titleLabel;
        private readonly Label _subtitleLabel;
        private readonly Label _statusLabel;
        private readonly TextBox _logBox;
        private readonly Button _installButton;
        private readonly Button _uninstallButton;
        private readonly Button _closeButton;
        private readonly bool _promptUninstallOnLoad;
        private bool _busy;

        public MainForm(bool promptUninstallOnLoad)
        {
            _promptUninstallOnLoad = promptUninstallOnLoad;

            Text = InstallerCore.ProductDisplayName + " — Setup";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(540, 410);
            BackColor = Color.White;
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);

            try
            {
                Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch
            {
            }

            _logoBox = new PictureBox
            {
                Location = new Point(20, 18),
                Size = new Size(64, 64),
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.Transparent
            };
            LoadEmbeddedLogo();

            _titleLabel = new Label
            {
                Location = new Point(98, 18),
                Size = new Size(420, 28),
                Text = "Bangla BSTI (Jatiya) Keyboard Layout",
                Font = new Font("Segoe UI Semibold", 13.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(24, 30, 38)
            };

            _subtitleLabel = new Label
            {
                Location = new Point(98, 48),
                Size = new Size(420, 36),
                Text = "BDS 1738:2018 National Standard for Windows (x86 / x64 / ARM64)\nPublisher: ekushey.org  •  Version " + InstallerCore.AppVersion,
                Font = new Font("Segoe UI", 9f),
                ForeColor = Color.FromArgb(90, 98, 110)
            };

            _statusLabel = new Label
            {
                Location = new Point(20, 98),
                Size = new Size(500, 40),
                Padding = new Padding(10, 6, 10, 6),
                BackColor = Color.FromArgb(244, 247, 250),
                BorderStyle = BorderStyle.FixedSingle,
                ForeColor = Color.FromArgb(30, 40, 50),
                TextAlign = ContentAlignment.MiddleLeft
            };

            _logBox = new TextBox
            {
                Location = new Point(20, 150),
                Size = new Size(500, 194),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = Color.FromArgb(250, 251, 252),
                Font = new Font("Consolas", 8.5f)
            };

            _installButton = new Button
            {
                Location = new Point(20, 358),
                Size = new Size(160, 34),
                Text = "Install Jatiya BSTI",
                BackColor = Color.FromArgb(196, 68, 36),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI Semibold", 9.5f, FontStyle.Bold)
            };
            _installButton.FlatAppearance.BorderSize = 0;
            _installButton.Click += async (s, e) => await RunInstallAsync();

            _uninstallButton = new Button
            {
                Location = new Point(192, 358),
                Size = new Size(126, 34),
                Text = "Uninstall",
                FlatStyle = FlatStyle.System
            };
            _uninstallButton.Click += async (s, e) => await RunUninstallAsync();

            _closeButton = new Button
            {
                Location = new Point(420, 358),
                Size = new Size(100, 34),
                Text = "Close",
                FlatStyle = FlatStyle.System
            };
            _closeButton.Click += (s, e) => Close();

            Controls.AddRange(new Control[]
            {
                _logoBox, _titleLabel, _subtitleLabel, _statusLabel,
                _logBox, _installButton, _uninstallButton, _closeButton
            });

            RefreshStatus();
            Shown += async (s, e) =>
            {
                if (_promptUninstallOnLoad)
                {
                    DialogResult dr = MessageBox.Show(
                        this,
                        "Remove the Bangla BSTI (Jatiya) keyboard layout from this PC?",
                        "Uninstall Bangla BSTI (Jatiya)",
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Question);
                    if (dr == DialogResult.Yes)
                    {
                        await RunUninstallAsync();
                    }
                }
            };
        }

        private void LoadEmbeddedLogo()
        {
            try
            {
                using (Stream s = Assembly.GetExecutingAssembly()
                    .GetManifestResourceStream("BanglaBstiSetup.Resources.icon.png"))
                {
                    if (s != null)
                    {
                        _logoBox.Image = Image.FromStream(s);
                    }
                }
            }
            catch
            {
            }
        }

        private void AppendLog(string line)
        {
            if (InvokeRequired)
            {
                BeginInvoke(new Action<string>(AppendLog), line);
                return;
            }
            _logBox.AppendText(line + Environment.NewLine);
        }

        private void SetBusy(bool busy)
        {
            _busy = busy;
            _installButton.Enabled = !busy;
            _uninstallButton.Enabled = !busy;
            _closeButton.Enabled = !busy;
            Cursor = busy ? Cursors.WaitCursor : Cursors.Default;
        }

        private void RefreshStatus()
        {
            InstallerCore core = new InstallerCore(null);
            InstallStatus st = core.GetStatus();
            string arch = InstallerCore.ArchLabel(st.Architecture);

            if (st.IsInstalled)
            {
                _statusLabel.Text = string.Format(
                    "Status: Installed ({0}) — KLID {1}, Layout Id {2}. Switch with Win + Space.",
                    arch, st.Klid, st.LayoutId ?? "—");
                _installButton.Text = "Reinstall / Repair";
                _uninstallButton.Enabled = !_busy;
            }
            else
            {
                _statusLabel.Text = string.Format(
                    "Status: Not installed  •  Detected Windows architecture: {0}  •  Zero background processes.",
                    arch);
                _installButton.Text = "Install Jatiya BSTI";
                _uninstallButton.Enabled = false;
            }
        }

        private async Task RunInstallAsync()
        {
            if (_busy) return;
            SetBusy(true);
            _logBox.Clear();

            try
            {
                InstallerCore core = new InstallerCore(AppendLog);
                await Task.Run(() => core.Install());
                RefreshStatus();
                MessageBox.Show(
                    this,
                    "Bangla BSTI (Jatiya) has been installed under Bangla (Bangladesh).\n\nPress Win + Space to switch between English and Bangla (বাং).",
                    "Installation Complete",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                AppendLog("ERROR: " + ex.Message);
                MessageBox.Show(
                    this,
                    "Installation failed:\n\n" + ex.Message + "\n\nSee log: " + InstallerCore.LogFilePath,
                    "Installation Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
            finally
            {
                SetBusy(false);
                RefreshStatus();
            }
        }

        private async Task RunUninstallAsync()
        {
            if (_busy) return;
            SetBusy(true);
            _logBox.Clear();

            try
            {
                bool rebootNeeded = false;
                InstallerCore core = new InstallerCore(AppendLog);
                await Task.Run(() => core.Uninstall(out rebootNeeded));
                RefreshStatus();
                string msg = rebootNeeded
                    ? "Bangla BSTI (Jatiya) has been uninstalled.\n\nPlease restart Windows to finish removing the previously loaded DLL file."
                    : "Bangla BSTI (Jatiya) has been cleanly uninstalled.";
                MessageBox.Show(
                    this,
                    msg,
                    "Uninstall Complete",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                AppendLog("ERROR: " + ex.Message);
                MessageBox.Show(
                    this,
                    "Uninstall failed:\n\n" + ex.Message + "\n\nSee log: " + InstallerCore.LogFilePath,
                    "Uninstall Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
            finally
            {
                SetBusy(false);
                RefreshStatus();
            }
        }
    }
}
