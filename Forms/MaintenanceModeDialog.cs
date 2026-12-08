using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using EasyHos.Services;

namespace EasyHos.Forms
{
    public class MaintenanceModeDialog : Form
    {
        private readonly string _targetDirectory;
        private readonly StorageService _storage;
        private readonly SshDeploymentService _sshService;
        private readonly Action<string> _onLog;

        private readonly ComboBox _cmbPhp;
        private readonly TextBox _txtSecret;
        private readonly Button _btnDown;
        private readonly Button _btnUp;
        private readonly Label _lblStatus;

        public MaintenanceModeDialog(
            string targetDirectory,
            StorageService storage,
            SshDeploymentService sshService,
            Action<string> onLog)
        {
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            _targetDirectory = SshDeploymentService.NormalizePath(targetDirectory);
            _storage = storage;
            _sshService = sshService;
            _onLog = onLog;

            Text = "EasyHos — Laravel Maintenance Mode";
            Size = new Size(500, 290);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Font = new Font("Segoe UI", 9.5F);

            var lblDir = new Label
            {
                Text = $"Project Folder: {_targetDirectory}",
                Location = new Point(22, 16),
                Size = new Size(440, 22),
                ForeColor = Color.FromArgb(37, 99, 235),
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                AutoEllipsis = true
            };

            var lblPhp = new Label { Text = "PHP Command / Path", Location = new Point(22, 48), AutoSize = true };
            _cmbPhp = new ComboBox
            {
                Location = new Point(22, 71),
                Size = new Size(440, 28),
                DropDownStyle = ComboBoxStyle.DropDown
            };
            _cmbPhp.Items.AddRange(_storage.GetPhpPaths().ToArray());
            if (_cmbPhp.Items.Count > 0)
                _cmbPhp.SelectedIndex = 0;

            var lblSecret = new Label
            {
                Text = "Optional Bypass Secret (visit yourdomain.com/<secret> while down)",
                Location = new Point(22, 110),
                AutoSize = true
            };
            _txtSecret = new TextBox
            {
                Location = new Point(22, 133),
                Size = new Size(440, 27),
                PlaceholderText = "Leave empty or enter e.g. admin-preview-2026"
            };

            _lblStatus = new Label
            {
                Text = "Choose an action below.",
                Location = new Point(22, 170),
                Size = new Size(440, 22),
                ForeColor = Color.FromArgb(71, 85, 105)
            };

            _btnDown = new Button
            {
                Text = "Put Site Down (artisan down)",
                Location = new Point(22, 202),
                Size = new Size(212, 36),
                BackColor = Color.FromArgb(180, 83, 9),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            _btnDown.FlatAppearance.BorderSize = 0;
            _btnDown.Click += async (_, _) => await ToggleMaintenanceAsync(bringDown: true);

            _btnUp = new Button
            {
                Text = "Bring Site Live (artisan up)",
                Location = new Point(250, 202),
                Size = new Size(212, 36),
                BackColor = Color.FromArgb(22, 163, 74),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            _btnUp.FlatAppearance.BorderSize = 0;
            _btnUp.Click += async (_, _) => await ToggleMaintenanceAsync(bringDown: false);

            Controls.AddRange(new Control[]
            {
                lblDir, lblPhp, _cmbPhp, lblSecret, _txtSecret,
                _lblStatus, _btnDown, _btnUp
            });
        }

        private async Task ToggleMaintenanceAsync(bool bringDown)
        {
            try
            {
                if (!_sshService.IsInsideDomainSubtree(_targetDirectory))
                {
                    MessageBox.Show("Action restricted to domain folders.", "Path Guardrail",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                string phpCmd = _cmbPhp.Text.Trim();
                if (string.IsNullOrWhiteSpace(phpCmd))
                {
                    MessageBox.Show("Please select or enter a PHP path.", "Validation",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                _storage.AddPhpPathIfNew(phpCmd);
                SetBusy(true);

                string escapedDir = SshDeploymentService.EscapeShellArg(_targetDirectory);
                string artisanCmd;

                if (bringDown)
                {
                    string secret = _txtSecret.Text.Trim();
                    artisanCmd = string.IsNullOrWhiteSpace(secret)
                        ? $"{phpCmd} artisan down"
                        : $"{phpCmd} artisan down --secret={SshDeploymentService.EscapeShellArg(secret)}";
                }
                else
                {
                    artisanCmd = $"{phpCmd} artisan up";
                }

                _lblStatus.Text = $"Running: {artisanCmd}...";
                _onLog($"[MAINTENANCE] Executing: {artisanCmd}");

                var (exitCode, _, error) = await _sshService.RunCommandAsync(
                    $"cd {escapedDir} && {artisanCmd}",
                    _onLog);

                if (exitCode != 0)
                    throw new InvalidOperationException($"Artisan command failed:\n{error}");

                _lblStatus.Text = bringDown
                    ? "Site is now in Maintenance Mode (503)."
                    : "Site is now LIVE.";
                _onLog($"[SUCCESS] {_lblStatus.Text}");
            }
            catch (Exception ex)
            {
                _lblStatus.Text = "Failed to update maintenance state.";
                _onLog($"[ERROR] {ex.Message}");
                MessageBox.Show($"Maintenance mode command failed:\n{ex.Message}", "Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                if (!IsDisposed)
                    SetBusy(false);
            }
        }

        private void SetBusy(bool busy)
        {
            _btnDown.Enabled = !busy;
            _btnUp.Enabled = !busy;
            _cmbPhp.Enabled = !busy;
            _txtSecret.Enabled = !busy;
            Cursor = busy ? Cursors.WaitCursor : Cursors.Default;
        }
    }
}