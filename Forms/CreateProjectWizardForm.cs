using System;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using EasyHos.Models;
using EasyHos.Services;

namespace EasyHos.Forms
{
    public class CreateProjectWizardForm : Form
    {
        private readonly string _targetDirectory;
        private readonly StorageService _storage;
        private readonly SshDeploymentService _sshService;
        private readonly Action<string> _onLog;

        private readonly TextBox _txtRepoUrl;
        private readonly ComboBox _cmbComposer;
        private readonly ComboBox _cmbPhp;
        private readonly ComboBox _cmbGitCred;
        private readonly Label _lblStepStatus;
        private readonly ProgressBar _progressBar;
        private readonly Button _btnRun;
        private readonly Button _btnCancel;

        private const string DefaultLaravelHtaccess =
@"<IfModule mod_rewrite.c>
    RewriteEngine On

    # Block access to hidden dotfiles (.env, .git, etc.)
    RewriteRule ^\. - [F,L]

    # Route all requests to Laravel's public directory
    RewriteCond %{REQUEST_URI} !^/public/
    RewriteRule ^(.*)$ public/$1 [L]
</IfModule>
";

        public CreateProjectWizardForm(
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

            Text = "EasyHos — Create Laravel Project from Scratch";
            Size = new Size(560, 445);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Font = new Font("Segoe UI", 9.5F);

            var lblTarget = new Label
            {
                Text = $"Target Domain Folder: {_targetDirectory}",
                Location = new Point(24, 16),
                Size = new Size(495, 22),
                ForeColor = Color.FromArgb(37, 99, 235),
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                AutoEllipsis = true
            };

            // 1. Repository URL
            var lblRepo = new Label { Text = "Repository URL (GitHub / GitLab / Git HTTPS URL)", Location = new Point(24, 48), AutoSize = true };
            _txtRepoUrl = new TextBox
            {
                Location = new Point(24, 71),
                Size = new Size(495, 27),
                PlaceholderText = "https://github.com/username/repository.git"
            };

            // 2. Composer Command / Path (Editable Dropdown saved to composer_paths.txt)
            var lblComposer = new Label { Text = "Composer Command / Path (select or type custom)", Location = new Point(24, 110), AutoSize = true };
            _cmbComposer = new ComboBox
            {
                Location = new Point(24, 133),
                Size = new Size(495, 28),
                DropDownStyle = ComboBoxStyle.DropDown
            };
            _cmbComposer.Items.AddRange(_storage.GetComposerPaths().ToArray());
            if (_cmbComposer.Items.Count > 0)
                _cmbComposer.SelectedIndex = 0;

            // 3. PHP Command / Path (Editable Dropdown saved to php_paths.txt)
            var lblPhp = new Label { Text = "PHP Command / Path (select or type custom)", Location = new Point(24, 172), AutoSize = true };
            _cmbPhp = new ComboBox
            {
                Location = new Point(24, 195),
                Size = new Size(495, 28),
                DropDownStyle = ComboBoxStyle.DropDown
            };
            _cmbPhp.Items.AddRange(_storage.GetPhpPaths().ToArray());
            if (_cmbPhp.Items.Count > 0)
                _cmbPhp.SelectedIndex = 0;

            // 4. Git Credential Profile
            var lblGit = new Label { Text = "Git Credential Profile (Token & Username)", Location = new Point(24, 234), AutoSize = true };
            _cmbGitCred = new ComboBox
            {
                Location = new Point(24, 257),
                Size = new Size(495, 28),
                DropDownStyle = ComboBoxStyle.DropDownList
            };

            var creds = _storage.GetAllGitCredentials();
            _cmbGitCred.Items.Add(new GitCredentialOption(null, "-- Public Repository / No Token --"));
            foreach (var c in creds)
            {
                _cmbGitCred.Items.Add(new GitCredentialOption(c, $"{c.ProfileName} ({c.GitUsername})"));
            }
            _cmbGitCred.SelectedIndex = creds.Count > 0 ? 1 : 0;

            // Progress & Status
            _lblStepStatus = new Label
            {
                Text = "Ready to deploy.",
                Location = new Point(24, 300),
                Size = new Size(495, 22),
                ForeColor = Color.FromArgb(71, 85, 105)
            };

            _progressBar = new ProgressBar
            {
                Location = new Point(24, 326),
                Size = new Size(495, 16),
                Minimum = 0,
                Maximum = 7,
                Value = 0
            };

            // Buttons
            _btnRun = new Button
            {
                Text = "Run Deployment",
                Location = new Point(379, 358),
                Size = new Size(140, 34),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            _btnRun.FlatAppearance.BorderSize = 0;
            _btnRun.Click += BtnRun_Click;

            _btnCancel = new Button
            {
                Text = "Cancel",
                Location = new Point(275, 358),
                Size = new Size(94, 34)
            };
            _btnCancel.Click += (_, _) =>
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };

            Controls.AddRange(new Control[]
            {
                lblTarget, lblRepo, _txtRepoUrl, lblComposer, _cmbComposer,
                lblPhp, _cmbPhp, lblGit, _cmbGitCred, _lblStepStatus,
                _progressBar, _btnRun, _btnCancel
            });
        }

        private async void BtnRun_Click(object? sender, EventArgs e)
        {
            try
            {
                // Guardrail: Ensure target path is strictly inside domains/<domain>/...
                if (!_sshService.IsInsideDomainSubtree(_targetDirectory))
                {
                    MessageBox.Show("Deployment rejected: You must navigate inside a specific domain folder under 'domains/' before creating a project.",
                        "Path Guardrail", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                string repoUrl = _txtRepoUrl.Text.Trim();
                string composerCmd = _cmbComposer.Text.Trim();
                string phpCmd = _cmbPhp.Text.Trim();

                if (string.IsNullOrWhiteSpace(repoUrl) ||
                    string.IsNullOrWhiteSpace(composerCmd) ||
                    string.IsNullOrWhiteSpace(phpCmd))
                {
                    MessageBox.Show("Please fill in the Repository URL, Composer path, and PHP path.",
                        "Missing Fields", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                // Persist any custom PHP / Composer paths to their text files
                _storage.AddComposerPathIfNew(composerCmd);
                _storage.AddPhpPathIfNew(phpCmd);

                SetBusy(true);

                // Step 1: Non-empty folder check
                UpdateStep(1, "Checking target directory...");
                bool hasItems = await _sshService.DirectoryHasAnyItemsAsync(_targetDirectory);
                if (hasItems)
                {
                    var warn = MessageBox.Show(
                        "If there is any folder or file inside the current folder it will be deleted.\n\nDo you want to proceed?",
                        "Non-Empty Folder Warning",
                        MessageBoxButtons.OKCancel,
                        MessageBoxIcon.Warning);

                    if (warn != DialogResult.OK)
                    {
                        _onLog("[ABORTED] Deployment canceled by user (target folder was not empty).");
                        SetBusy(false);
                        return;
                    }

                    await _sshService.ClearDirectoryContentsAsync(_targetDirectory, _onLog);
                }

                // Step 2: Git Clone
                UpdateStep(2, "Cloning repository...");
                var selectedCred = (_cmbGitCred.SelectedItem as GitCredentialOption)?.Credential;
                string authRepoUrl = SshDeploymentService.BuildAuthenticatedGitUrl(repoUrl, selectedCred);
                string cleanRepoUrl = SshDeploymentService.StripCredentialsFromGitUrl(repoUrl);
                string escapedDir = SshDeploymentService.EscapeShellArg(_targetDirectory);

                _onLog($"[GIT] Cloning {cleanRepoUrl} into {_targetDirectory}...");
                string cloneCmd = $"cd {escapedDir} && git clone {SshDeploymentService.EscapeShellArg(authRepoUrl)} . && git remote set-url origin {SshDeploymentService.EscapeShellArg(cleanRepoUrl)}";
                var (cloneExit, _, cloneErr) = await _sshService.RunCommandAsync(cloneCmd, _onLog);
                if (cloneExit != 0)
                    throw new InvalidOperationException($"Git clone failed (exit code {cloneExit}). Check repository URL and credentials.\n{cloneErr}");

                // Step 3: Composer Install
                UpdateStep(3, "Running composer install...");
                string fullComposerCmd = $"cd {escapedDir} && {composerCmd} install";
                _onLog($"[COMPOSER] Executing: {composerCmd} install");
                var (compExit, _, compErr) = await _sshService.RunCommandAsync(fullComposerCmd, _onLog);
                if (compExit != 0)
                    throw new InvalidOperationException($"Composer install failed (exit code {compExit}).\n{compErr}");

                // Step 4: Copy .env.example -> .env and open editor for DB configuration
                UpdateStep(4, "Preparing .env file...");
                string envRemotePath = SshDeploymentService.CombineRemotePath(_targetDirectory, ".env");
                string prepEnvCmd = $"cd {escapedDir} && if [ -f .env.example ]; then cp .env.example .env; else touch .env; fi";
                await _sshService.RunCommandAsync(prepEnvCmd, _onLog);

                string envContent = await _sshService.ReadRemoteFileTextAsync(envRemotePath);
                using (var envEditor = new FileEditorDialog(
                    "Step 2/3 — Configure .env File (Database & App Settings)",
                    envRemotePath,
                    envContent,
                    async updatedEnv =>
                    {
                        await _sshService.WriteRemoteFileTextAsync(envRemotePath, updatedEnv);
                        _onLog("[ENV] Saved .env configuration to server.");
                    }))
                {
                    if (envEditor.ShowDialog(this) != DialogResult.OK)
                    {
                        var cont = MessageBox.Show(
                            "You closed the .env editor without saving. Continue running Artisan commands anyway?",
                            "Continue Deployment?",
                            MessageBoxButtons.YesNo,
                            MessageBoxIcon.Question);
                        if (cont != DialogResult.Yes)
                        {
                            _onLog("[ABORTED] Deployment stopped at .env configuration.");
                            SetBusy(false);
                            return;
                        }
                    }
                }

                // Step 5: Key Generate + Forced Migrate & Seed + Storage Symlink + Permissions
                var forceWarn = MessageBox.Show(
                    "Warning: 'php artisan migrate --seed' will be executed with '--force' enabled.\n\nClick OK to run key:generate, migrate --seed --force, and storage symlink.",
                    "Forced Migration & Seeding Warning",
                    MessageBoxButtons.OKCancel,
                    MessageBoxIcon.Warning);

                if (forceWarn != DialogResult.OK)
                {
                    _onLog("[ABORTED] Deployment stopped before Artisan commands.");
                    SetBusy(false);
                    return;
                }

                UpdateStep(5, "Generating APP_KEY & running migrate --seed --force...");
                _onLog($"[ARTISAN] Running: {phpCmd} artisan key:generate");
                var (keyExit, _, keyErr) = await _sshService.RunCommandAsync($"cd {escapedDir} && {phpCmd} artisan key:generate", _onLog);
                if (keyExit != 0)
                    throw new InvalidOperationException($"artisan key:generate failed:\n{keyErr}");

                _onLog($"[ARTISAN] Running: {phpCmd} artisan migrate --seed --force");
                var (migExit, _, migErr) = await _sshService.RunCommandAsync($"cd {escapedDir} && {phpCmd} artisan migrate --seed --force", _onLog);
                if (migExit != 0)
                    throw new InvalidOperationException($"artisan migrate --seed --force failed:\n{migErr}");

                UpdateStep(6, "Creating storage symlink & setting permissions...");
                string linkAndPermCmd = $"cd {escapedDir} && rm -rf public/storage && ln -s ../storage/app/public public/storage && chmod -R 775 storage bootstrap/cache";
                _onLog("[SYSTEM] Creating symlink: ln -s ../storage/app/public public/storage");
                var (linkExit, _, linkErr) = await _sshService.RunCommandAsync(linkAndPermCmd, _onLog);
                if (linkExit != 0)
                    _onLog($"[WARN] Symlink/chmod returned non-zero status: {linkErr}");

                // Step 7: Create/Edit .htaccess
                UpdateStep(7, "Configuring .htaccess...");
                string htaccessRemotePath = SshDeploymentService.CombineRemotePath(_targetDirectory, ".htaccess");
                string existingHtaccess = string.Empty;
                try
                {
                    existingHtaccess = await _sshService.ReadRemoteFileTextAsync(htaccessRemotePath);
                }
                catch
                {
                    // File does not exist yet; use pre-filled Laravel shared-hosting template
                }

                string initialHtaccess = string.IsNullOrWhiteSpace(existingHtaccess)
                    ? DefaultLaravelHtaccess
                    : existingHtaccess;

                using (var htEditor = new FileEditorDialog(
                    "Step 3/3 — Configure Root .htaccess File",
                    htaccessRemotePath,
                    initialHtaccess,
                    async updatedHtaccess =>
                    {
                        await _sshService.WriteRemoteFileTextAsync(htaccessRemotePath, updatedHtaccess);
                        _onLog("[HTACCESS] Saved .htaccess file to server.");
                    }))
                {
                    htEditor.ShowDialog(this);
                }

                _lblStepStatus.Text = "Deployment completed successfully!";
                _onLog("[SUCCESS] Project deployment finished.");
                MessageBox.Show("Laravel project deployed successfully!", "EasyHos — Deployment Complete",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);

                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                _onLog($"[ERROR] Deployment failed: {ex.Message}");
                MessageBox.Show($"Deployment failed:\n{ex.Message}", "Deployment Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                if (!IsDisposed)
                    SetBusy(false);
            }
        }

        private void UpdateStep(int step, string message)
        {
            _progressBar.Value = Math.Min(step, _progressBar.Maximum);
            _lblStepStatus.Text = $"Step {step}/7: {message}";
        }

        private void SetBusy(bool busy)
        {
            _btnRun.Enabled = !busy;
            _btnCancel.Enabled = !busy;
            _txtRepoUrl.Enabled = !busy;
            _cmbComposer.Enabled = !busy;
            _cmbPhp.Enabled = !busy;
            _cmbGitCred.Enabled = !busy;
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