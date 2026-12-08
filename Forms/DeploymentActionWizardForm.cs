using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using EasyHos.Models;
using EasyHos.Services;

namespace EasyHos.Forms
{
    public enum DeploymentActionMode
    {
        PullOnly,
        MigrateSeedOnly,
        PullAndMigrateSeed
    }

    public class DeploymentActionWizardForm : Form
    {
        private readonly DeploymentActionMode _mode;
        private readonly string _targetDirectory;
        private readonly StorageService _storage;
        private readonly SshDeploymentService _sshService;
        private readonly Action<string> _onLog;

        private readonly ComboBox? _cmbGitCred;
        private readonly ComboBox? _cmbPhp;
        private readonly CheckBox? _chkMaintenance;
        private readonly Label _lblStatus;
        private readonly Button _btnExecute;
        private readonly Button _btnCancel;

        public DeploymentActionWizardForm(
            DeploymentActionMode mode,
            string targetDirectory,
            StorageService storage,
            SshDeploymentService sshService,
            Action<string> onLog)
        {
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            _mode = mode;
            _targetDirectory = SshDeploymentService.NormalizePath(targetDirectory);
            _storage = storage;
            _sshService = sshService;
            _onLog = onLog;

            bool needsGit = _mode is DeploymentActionMode.PullOnly or DeploymentActionMode.PullAndMigrateSeed;
            bool needsPhp = _mode is DeploymentActionMode.MigrateSeedOnly or DeploymentActionMode.PullAndMigrateSeed;

            Text = _mode switch
            {
                DeploymentActionMode.PullOnly => "EasyHos — Pull Changes (git pull)",
                DeploymentActionMode.MigrateSeedOnly => "EasyHos — Migrate & Seed Database",
                _ => "EasyHos — Pull Changes + Migrate & Seed"
            };

            int currentY = 18;
            Size = new Size(510, _mode == DeploymentActionMode.PullAndMigrateSeed ? 315 : 245);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Font = new Font("Segoe UI", 9.5F);

            var lblPath = new Label
            {
                Text = $"Folder: {_targetDirectory}",
                Location = new Point(22, currentY),
                Size = new Size(450, 22),
                ForeColor = Color.FromArgb(37, 99, 235),
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                AutoEllipsis = true
            };
            Controls.Add(lblPath);
            currentY += 32;

            if (needsGit)
            {
                var lblGit = new Label { Text = "Git Credential Profile (for git pull)", Location = new Point(22, currentY), AutoSize = true };
                currentY += 23;

                _cmbGitCred = new ComboBox
                {
                    Location = new Point(22, currentY),
                    Size = new Size(450, 28),
                    DropDownStyle = ComboBoxStyle.DropDownList
                };

                var creds = _storage.GetAllGitCredentials();
                _cmbGitCred.Items.Add(new GitCredentialOption(null, "-- Use Existing Remote / Public Repo --"));
                foreach (var c in creds)
                {
                    _cmbGitCred.Items.Add(new GitCredentialOption(c, $"{c.ProfileName} ({c.GitUsername})"));
                }
                _cmbGitCred.SelectedIndex = creds.Count > 0 ? 1 : 0;

                Controls.Add(lblGit);
                Controls.Add(_cmbGitCred);
                currentY += 38;
            }

            if (needsPhp)
            {
                var lblPhp = new Label { Text = "PHP Command / Path (select or type custom)", Location = new Point(22, currentY), AutoSize = true };
                currentY += 23;

                _cmbPhp = new ComboBox
                {
                    Location = new Point(22, currentY),
                    Size = new Size(450, 28),
                    DropDownStyle = ComboBoxStyle.DropDown
                };
                _cmbPhp.Items.AddRange(_storage.GetPhpPaths().ToArray());
                if (_cmbPhp.Items.Count > 0)
                    _cmbPhp.SelectedIndex = 0;

                Controls.Add(lblPhp);
                Controls.Add(_cmbPhp);
                currentY += 38;
            }

            if (_mode == DeploymentActionMode.PullAndMigrateSeed)
            {
                _chkMaintenance = new CheckBox
                {
                    Text = "Put app in Maintenance Mode (artisan down / up) during update",
                    Location = new Point(22, currentY),
                    AutoSize = true,
                    Checked = true
                };
                Controls.Add(_chkMaintenance);
                currentY += 32;
            }

            _lblStatus = new Label
            {
                Text = "Ready.",
                Location = new Point(22, currentY),
                Size = new Size(450, 22),
                ForeColor = Color.FromArgb(71, 85, 105)
            };
            Controls.Add(_lblStatus);
            currentY += 32;

            _btnExecute = new Button
            {
                Text = "Run Now",
                Location = new Point(352, currentY),
                Size = new Size(120, 33),
                BackColor = Color.FromArgb(22, 163, 74),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            _btnExecute.FlatAppearance.BorderSize = 0;
            _btnExecute.Click += BtnExecute_Click;

            _btnCancel = new Button
            {
                Text = "Cancel",
                Location = new Point(252, currentY),
                Size = new Size(90, 33)
            };
            _btnCancel.Click += (_, _) =>
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };

            Controls.Add(_btnExecute);
            Controls.Add(_btnCancel);
        }

        private async void BtnExecute_Click(object? sender, EventArgs e)
        {
            try
            {
                if (!_sshService.IsInsideDomainSubtree(_targetDirectory))
                {
                    MessageBox.Show("Action rejected: You must be inside a specific domain folder.",
                        "Path Guardrail", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                string phpCmd = _cmbPhp?.Text.Trim() ?? string.Empty;
                if (_cmbPhp != null)
                {
                    if (string.IsNullOrWhiteSpace(phpCmd))
                    {
                        MessageBox.Show("Please select or enter a PHP path.", "Validation",
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    _storage.AddPhpPathIfNew(phpCmd);
                }

                // Show forced migration warning whenever migrate --seed --force will run
                if (_mode is DeploymentActionMode.MigrateSeedOnly or DeploymentActionMode.PullAndMigrateSeed)
                {
                    var warn = MessageBox.Show(
                        "Warning: 'php artisan migrate --seed' will be executed with '--force' enabled.\n\nDo you want to continue?",
                        "Forced Migration & Seeding Warning",
                        MessageBoxButtons.OKCancel,
                        MessageBoxIcon.Warning);

                    if (warn != DialogResult.OK)
                        return;
                }

                SetBusy(true);
                string escapedDir = SshDeploymentService.EscapeShellArg(_targetDirectory);
                bool useMaintenance = _chkMaintenance is { Checked: true } && !string.IsNullOrWhiteSpace(phpCmd);

                if (useMaintenance)
                {
                    _lblStatus.Text = "Enabling maintenance mode...";
                    _onLog($"[ARTISAN] {phpCmd} artisan down");
                    await _sshService.RunCommandAsync($"cd {escapedDir} && {phpCmd} artisan down", _onLog);
                }

                try
                {
                    // 1. Git Pull
                    if (_mode is DeploymentActionMode.PullOnly or DeploymentActionMode.PullAndMigrateSeed)
                    {
                        _lblStatus.Text = "Pulling latest changes from Git...";
                        await RunAuthenticatedGitPullAsync(escapedDir);
                    }

                    // 2. Migrate & Seed --force
                    if (_mode is DeploymentActionMode.MigrateSeedOnly or DeploymentActionMode.PullAndMigrateSeed)
                    {
                        _lblStatus.Text = "Running artisan migrate --seed --force...";
                        _onLog($"[ARTISAN] Executing: {phpCmd} artisan migrate --seed --force");
                        var (migExit, _, migErr) = await _sshService.RunCommandAsync(
                            $"cd {escapedDir} && {phpCmd} artisan migrate --seed --force",
                            _onLog);

                        if (migExit != 0)
                            throw new InvalidOperationException($"Migration/Seeding failed:\n{migErr}");
                    }
                }
                finally
                {
                    if (useMaintenance)
                    {
                        _lblStatus.Text = "Bringing application back online...";
                        _onLog($"[ARTISAN] {phpCmd} artisan up");
                        await _sshService.RunCommandAsync($"cd {escapedDir} && {phpCmd} artisan up", _onLog);
                    }
                }

                _lblStatus.Text = "Completed successfully!";
                _onLog("[SUCCESS] Operation completed.");
                MessageBox.Show("Operation completed successfully!", "EasyHos",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);

                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                _onLog($"[ERROR] {ex.Message}");
                MessageBox.Show($"Operation failed:\n{ex.Message}", "Execution Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                if (!IsDisposed)
                    SetBusy(false);
            }
        }

        private async Task RunAuthenticatedGitPullAsync(string escapedDir)
        {
            var selectedCred = (_cmbGitCred?.SelectedItem as GitCredentialOption)?.Credential;

            if (selectedCred == null)
            {
                _onLog("[GIT] Executing: git pull");
                var (exitCode, _, error) = await _sshService.RunCommandAsync($"cd {escapedDir} && git pull", _onLog);
                if (exitCode != 0)
                    throw new InvalidOperationException($"git pull failed:\n{error}");
                return;
            }

            // Read current origin URL, inject token temporarily for pull, then restore clean URL
            var (urlExit, rawOrigin, urlErr) = await _sshService.RunCommandAsync($"cd {escapedDir} && git remote get-url origin");
            if (urlExit != 0 || string.IsNullOrWhiteSpace(rawOrigin))
                throw new InvalidOperationException($"Could not read 'origin' git remote URL:\n{urlErr}");

            string cleanUrl = SshDeploymentService.StripCredentialsFromGitUrl(rawOrigin.Trim());
            string authUrl = SshDeploymentService.BuildAuthenticatedGitUrl(cleanUrl, selectedCred);

            _onLog($"[GIT] Pulling latest changes using credential '{selectedCred.ProfileName}'...");
            string pullCmd = $"cd {escapedDir} && git remote set-url origin {SshDeploymentService.EscapeShellArg(authUrl)} && git pull; status=$?; git remote set-url origin {SshDeploymentService.EscapeShellArg(cleanUrl)}; exit $status";

            var (pullExit, _, pullErr) = await _sshService.RunCommandAsync(pullCmd, _onLog);
            if (pullExit != 0)
                throw new InvalidOperationException($"git pull failed:\n{pullErr}");
        }

        private void SetBusy(bool busy)
        {
            _btnExecute.Enabled = !busy;
            _btnCancel.Enabled = !busy;
            if (_cmbGitCred != null) _cmbGitCred.Enabled = !busy;
            if (_cmbPhp != null) _cmbPhp.Enabled = !busy;
            if (_chkMaintenance != null) _chkMaintenance.Enabled = !busy;
            Cursor = busy ? Cursors.WaitCursor : Cursors.Default;
        }

        private sealed class GitCredentialOption
        {
            public GitCredentialProfile? Credential { get; }
            public string Display { get; }

            public GitCredentialOption(GitCredentialProfile? credential, string display)
            {
                Credential = credential;
                Display = display;
            }

            public override string ToString() => Display;
        }
    }
}