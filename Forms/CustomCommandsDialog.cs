using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using EasyHos.Models;
using EasyHos.Services;

namespace EasyHos.Forms
{
    public class CustomCommandsDialog : Form
    {
        private readonly string _targetDirectory;
        private readonly StorageService _storage;
        private readonly SshDeploymentService _sshService;
        private readonly Action<string> _onLog;

        private readonly ComboBox _cmbPresets;
        private readonly Panel _rowsContainer;
        private readonly List<CommandRow> _rows = new();
        private readonly RichTextBox _txtLocalOutput;
        private readonly Button _btnAddCommand;
        private readonly Button _btnRun;
        private readonly Button _btnClose;
        private readonly Label _lblStatus;

        public CustomCommandsDialog(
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

            Text = "EasyHos — Run Custom SSH Commands";
            Size = new Size(720, 620);
            MinimumSize = new Size(580, 480);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            Font = new Font("Segoe UI", 9.5F);

            // 1. Top Info & Presets Bar
            var topPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 84,
                BackColor = Color.FromArgb(241, 245, 249),
                Padding = new Padding(16, 10, 16, 10)
            };

            var lblDir = new Label
            {
                Text = $"Working Directory: {_targetDirectory}",
                Location = new Point(16, 10),
                Size = new Size(670, 22),
                ForeColor = Color.FromArgb(37, 99, 235),
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                AutoEllipsis = true
            };

            var lblPreset = new Label
            {
                Text = "Saved Presets:",
                Location = new Point(16, 46),
                AutoSize = true
            };

            _cmbPresets = new ComboBox
            {
                Location = new Point(118, 42),
                Size = new Size(310, 28),
                DropDownStyle = ComboBoxStyle.DropDownList
            };

            var btnLoadPreset = new Button
            {
                Text = "Load",
                Location = new Point(436, 41),
                Size = new Size(75, 29)
            };
            btnLoadPreset.Click += BtnLoadPreset_Click;

            var btnSavePreset = new Button
            {
                Text = "Save Preset",
                Location = new Point(518, 41),
                Size = new Size(110, 29)
            };
            btnSavePreset.Click += BtnSavePreset_Click;

            topPanel.Controls.AddRange(new Control[]
            {
                lblDir, lblPreset, _cmbPresets, btnLoadPreset, btnSavePreset
            });

            // 2. Center Split: Dynamic Command Inputs (Top) + Live Command Output (Bottom)
            var split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                SplitterDistance = 210
            };

            _rowsContainer = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                Padding = new Padding(16, 12, 16, 12),
                BackColor = Color.White
            };

            var outputHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 28,
                BackColor = Color.FromArgb(30, 41, 59),
                Padding = new Padding(12, 4, 12, 4)
            };
            var lblOutTitle = new Label
            {
                Text = "Command Output",
                ForeColor = Color.FromArgb(148, 163, 184),
                Dock = DockStyle.Left,
                AutoSize = true
            };
            var btnClearOut = new Button
            {
                Text = "Clear",
                Dock = DockStyle.Right,
                Width = 60,
                FlatStyle = FlatStyle.Flat,
                ForeColor = Color.White,
                BackColor = Color.FromArgb(51, 65, 85)
            };
            btnClearOut.FlatAppearance.BorderSize = 0;
            btnClearOut.Click += (_, _) => _txtLocalOutput.Clear();
            outputHeader.Controls.Add(lblOutTitle);
            outputHeader.Controls.Add(btnClearOut);

            _txtLocalOutput = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                BackColor = Color.FromArgb(15, 23, 42),
                ForeColor = Color.FromArgb(74, 222, 128),
                Font = new Font("Consolas", 9.5F),
                BorderStyle = BorderStyle.None
            };

            split.Panel1.Controls.Add(_rowsContainer);
            split.Panel2.Controls.Add(_txtLocalOutput);
            split.Panel2.Controls.Add(outputHeader);

            // 3. Bottom Action Bar (Dock-based so buttons never clip on high DPI)
            var bottomPanel = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 82,
                BackColor = Color.FromArgb(248, 250, 252),
                Padding = new Padding(16, 8, 16, 12)
            };

            _lblStatus = new Label
            {
                Text = "Enter command(s) above and click Run (or press Enter).",
                Dock = DockStyle.Top,
                Height = 22,
                ForeColor = Color.FromArgb(71, 85, 105)
            };

            var buttonsBar = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 36
            };

            _btnAddCommand = new Button
            {
                Text = "+ Add Command",
                Dock = DockStyle.Left,
                Width = 140,
                BackColor = Color.FromArgb(51, 65, 85),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            _btnAddCommand.FlatAppearance.BorderSize = 0;
            _btnAddCommand.Click += (_, _) => AddCommandRow(string.Empty, allowDelete: true);

            _btnRun = new Button
            {
                Text = "Run",
                Dock = DockStyle.Right,
                Width = 115,
                BackColor = Color.FromArgb(22, 163, 74),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            _btnRun.FlatAppearance.BorderSize = 0;
            _btnRun.Click += BtnRun_Click;

            var spacer = new Panel { Dock = DockStyle.Right, Width = 8 };

            _btnClose = new Button
            {
                Text = "Close",
                Dock = DockStyle.Right,
                Width = 90
            };
            _btnClose.Click += (_, _) => Close();

            buttonsBar.Controls.Add(_btnAddCommand);
            buttonsBar.Controls.Add(_btnRun);
            buttonsBar.Controls.Add(spacer);
            buttonsBar.Controls.Add(_btnClose);

            bottomPanel.Controls.Add(_lblStatus);
            bottomPanel.Controls.Add(buttonsBar);

            Controls.Add(split);
            Controls.Add(topPanel);
            Controls.Add(bottomPanel);

            AcceptButton = _btnRun;

            RefreshPresetsDropdown();
            // First command input has no Delete button per design
            AddCommandRow(string.Empty, allowDelete: false);
        }

        private void AddCommandRow(string initialCommand, bool allowDelete)
        {
            var rowPanel = new Panel
            {
                Height = 38,
                Dock = DockStyle.Top,
                Padding = new Padding(0, 0, 0, 8)
            };

            var txtCommand = new TextBox
            {
                Dock = DockStyle.Fill,
                Font = new Font("Consolas", 10F),
                Text = initialCommand,
                PlaceholderText = "e.g., /opt/alt/php84/usr/bin/php artisan optimize:clear"
            };

            Button? btnDelete = null;
            if (allowDelete)
            {
                var deleteSpacer = new Panel { Dock = DockStyle.Right, Width = 8 };
                btnDelete = new Button
                {
                    Text = "Delete",
                    Dock = DockStyle.Right,
                    Width = 78,
                    ForeColor = Color.Firebrick
                };

                rowPanel.Controls.Add(txtCommand);
                rowPanel.Controls.Add(deleteSpacer);
                rowPanel.Controls.Add(btnDelete);
            }
            else
            {
                rowPanel.Controls.Add(txtCommand);
            }

            var entry = new CommandRow(rowPanel, txtCommand, btnDelete);
            if (btnDelete != null)
            {
                btnDelete.Click += (_, _) =>
                {
                    _rows.Remove(entry);
                    _rowsContainer.Controls.Remove(rowPanel);
                    rowPanel.Dispose();
                };
            }

            _rows.Add(entry);
            _rowsContainer.Controls.Add(rowPanel);
            rowPanel.BringToFront();
            txtCommand.Focus();
        }

        private void LogToBoth(string text)
        {
            _onLog(text);
            if (IsDisposed) return;

            if (InvokeRequired)
            {
                BeginInvoke(() => LogToBoth(text));
                return;
            }

            _txtLocalOutput.AppendText(text.EndsWith('\n') ? text : text + Environment.NewLine);
            _txtLocalOutput.ScrollToCaret();
        }

        private async void BtnRun_Click(object? sender, EventArgs e)
        {
            try
            {
                if (!_sshService.IsInsideDomainSubtree(_targetDirectory))
                {
                    MessageBox.Show("Command execution is restricted to domain folders.",
                        "Path Guardrail", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                var commands = _rows
                    .Select(r => r.TextBox.Text.Trim())
                    .Where(c => !string.IsNullOrWhiteSpace(c))
                    .ToList();

                if (commands.Count == 0)
                {
                    MessageBox.Show("Enter at least one command before clicking Run.",
                        "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                SetBusy(true);
                _lblStatus.Text = $"Executing {commands.Count} command(s)...";

                // Chain all commands in one shell session so 'cd' and exports carry across rows
                var scriptBuilder = new StringBuilder();
                scriptBuilder.Append($"cd {SshDeploymentService.EscapeShellArg(_targetDirectory)}");

                for (int i = 0; i < commands.Count; i++)
                {
                    string escapedCmdDisplay = SshDeploymentService.EscapeShellArg(commands[i]);
                    scriptBuilder.Append($" && printf '\\n=== [{i + 1}/{commands.Count}] %s ===\\n' {escapedCmdDisplay}");
                    scriptBuilder.Append($" && {commands[i]}");
                }

                var (exitCode, _, error) = await _sshService.RunCommandAsync(
                    scriptBuilder.ToString(),
                    LogToBoth);

                if (exitCode != 0)
                {
                    throw new InvalidOperationException(
                        $"Command sequence exited with code {exitCode}.\n{error}");
                }

                _lblStatus.Text = $"All {commands.Count} command(s) completed successfully.";
                LogToBoth("[SUCCESS] Custom command sequence finished.");
            }
            catch (Exception ex)
            {
                _lblStatus.Text = "Execution stopped due to an error.";
                LogToBoth($"[ERROR] {ex.Message}");
                MessageBox.Show($"Command execution failed:\n{ex.Message}", "Command Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                if (!IsDisposed)
                    SetBusy(false);
            }
        }

        private void RefreshPresetsDropdown()
        {
            _cmbPresets.DataSource = null;
            var presets = _storage.GetPresets();
            _cmbPresets.DataSource = presets;
            _cmbPresets.DisplayMember = nameof(CommandPreset.Name);
        }

        private void BtnLoadPreset_Click(object? sender, EventArgs e)
        {
            try
            {
                if (_cmbPresets.SelectedItem is not CommandPreset preset || preset.Commands.Count == 0)
                    return;

                foreach (var row in _rows)
                {
                    _rowsContainer.Controls.Remove(row.RowPanel);
                    row.RowPanel.Dispose();
                }
                _rows.Clear();

                for (int i = 0; i < preset.Commands.Count; i++)
                {
                    AddCommandRow(preset.Commands[i], allowDelete: i > 0);
                }

                _lblStatus.Text = $"Loaded preset '{preset.Name}'.";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to load preset:\n{ex.Message}", "Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnSavePreset_Click(object? sender, EventArgs e)
        {
            try
            {
                var commands = _rows
                    .Select(r => r.TextBox.Text.Trim())
                    .Where(c => !string.IsNullOrWhiteSpace(c))
                    .ToList();

                if (commands.Count == 0)
                {
                    MessageBox.Show("Enter at least one command to save as a preset.",
                        "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                string? presetName = PromptPresetName();
                if (string.IsNullOrWhiteSpace(presetName))
                    return;

                _storage.SavePreset(new CommandPreset
                {
                    Name = presetName.Trim(),
                    Commands = commands
                });

                RefreshPresetsDropdown();
                _lblStatus.Text = $"Saved preset '{presetName.Trim()}'.";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to save preset:\n{ex.Message}", "Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static string? PromptPresetName()
        {
            using var form = new Form
            {
                Text = "Save Command Preset",
                Size = new Size(380, 170),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                Font = new Font("Segoe UI", 9.5F)
            };

            var lbl = new Label { Text = "Preset Name (e.g., Clear All Caches):", Location = new Point(16, 16), AutoSize = true };
            var txt = new TextBox { Location = new Point(16, 42), Size = new Size(330, 27) };
            var btnOk = new Button { Text = "Save", Location = new Point(188, 84), Size = new Size(75, 30), DialogResult = DialogResult.OK };
            var btnCancel = new Button { Text = "Cancel", Location = new Point(271, 84), Size = new Size(75, 30), DialogResult = DialogResult.Cancel };

            form.AcceptButton = btnOk;
            form.CancelButton = btnCancel;
            form.Controls.AddRange(new Control[] { lbl, txt, btnOk, btnCancel });

            return form.ShowDialog() == DialogResult.OK ? txt.Text : null;
        }

        private void SetBusy(bool busy)
        {
            _btnRun.Enabled = !busy;
            _btnAddCommand.Enabled = !busy;
            _btnClose.Enabled = !busy;
            foreach (var r in _rows)
            {
                r.TextBox.Enabled = !busy;
                if (r.DeleteButton != null)
                    r.DeleteButton.Enabled = !busy;
            }
            Cursor = busy ? Cursors.WaitCursor : Cursors.Default;
        }

        private sealed record CommandRow(Panel RowPanel, TextBox TextBox, Button? DeleteButton);
    }
}