using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using EasyHos.Models;
using EasyHos.Services;

namespace EasyHos.Forms
{
    public class MainDashboardForm : Form
    {
        private readonly StorageService _storage;
        private readonly FlowLayoutPanel _hostsFlowPanel;
        private readonly ListBox _lstGitCredentials;
        private readonly ToolStripStatusLabel _statusLabel;

        public MainDashboardForm(StorageService storage)
        {
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            _storage = storage;

            Text = "EasyHos — Server & Credential Dashboard";
            Size = new Size(1020, 650);
            MinimumSize = new Size(860, 540);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(245, 247, 250);
            Font = new Font("Segoe UI", 9.5F);

            // Top Header Bar
            var headerPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 58,
                BackColor = Color.FromArgb(24, 34, 48),
                Padding = new Padding(18, 12, 18, 12)
            };

            var lblBrand = new Label
            {
                Text = "EasyHos",
                Font = new Font("Segoe UI", 14F, FontStyle.Bold),
                ForeColor = Color.White,
                Dock = DockStyle.Left,
                AutoSize = true
            };

            var btnExport = CreateHeaderButton("Export Backup");
            btnExport.Click += BtnExport_Click;

            var btnImport = CreateHeaderButton("Import Backup");
            btnImport.Click += BtnImport_Click;

            var rightHeaderFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                FlowDirection = FlowDirection.RightToLeft,
                AutoSize = true,
                WrapContents = false
            };
            rightHeaderFlow.Controls.Add(btnExport);
            rightHeaderFlow.Controls.Add(btnImport);

            headerPanel.Controls.Add(lblBrand);
            headerPanel.Controls.Add(rightHeaderFlow);

            // Status Strip
            var statusStrip = new StatusStrip();
            _statusLabel = new ToolStripStatusLabel("Ready.");
            statusStrip.Items.Add(_statusLabel);

            // Main 2-Column Layout (65% Hosts | 35% Git Credentials)
            var mainLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Padding = new Padding(16)
            };
            mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65F));
            mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35F));

            // Left Panel: Server Hosts Cards
            var hostsGroup = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Padding = new Padding(14),
                Margin = new Padding(0, 0, 8, 0)
            };

            var hostsTopBar = new Panel { Dock = DockStyle.Top, Height = 38 };
            var lblHostsTitle = new Label
            {
                Text = "SSH Server Hosts",
                Font = new Font("Segoe UI", 11.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59),
                Dock = DockStyle.Left,
                AutoSize = true
            };

            var btnAddHost = new Button
            {
                Text = "+ Add Host",
                Dock = DockStyle.Right,
                Width = 110,
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            btnAddHost.FlatAppearance.BorderSize = 0;
            btnAddHost.Click += BtnAddHost_Click;

            hostsTopBar.Controls.Add(lblHostsTitle);
            hostsTopBar.Controls.Add(btnAddHost);

            _hostsFlowPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                Padding = new Padding(0, 10, 0, 0)
            };

            hostsGroup.Controls.Add(_hostsFlowPanel);
            hostsGroup.Controls.Add(hostsTopBar);

            // Right Panel: Git Credentials
            var gitGroup = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Padding = new Padding(14),
                Margin = new Padding(8, 0, 0, 0)
            };

            var gitTopBar = new Panel { Dock = DockStyle.Top, Height = 38 };
            var lblGitTitle = new Label
            {
                Text = "Git Credentials",
                Font = new Font("Segoe UI", 11.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59),
                Dock = DockStyle.Left,
                AutoSize = true
            };

            var btnAddGit = new Button
            {
                Text = "+ Add Token",
                Dock = DockStyle.Right,
                Width = 110,
                BackColor = Color.FromArgb(22, 163, 74),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            btnAddGit.FlatAppearance.BorderSize = 0;
            btnAddGit.Click += BtnAddGit_Click;

            gitTopBar.Controls.Add(lblGitTitle);
            gitTopBar.Controls.Add(btnAddGit);

            _lstGitCredentials = new ListBox
            {
                Dock = DockStyle.Fill,
                DisplayMember = nameof(GitCredentialProfile.ProfileName),
                Font = new Font("Segoe UI", 10F),
                BorderStyle = BorderStyle.FixedSingle,
                IntegralHeight = false
            };

            var gitBottomBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 40,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(0, 6, 0, 0)
            };

            var btnDeleteGit = new Button { Text = "Delete", Width = 85, Height = 28 };
            btnDeleteGit.Click += BtnDeleteGit_Click;

            var btnEditGit = new Button { Text = "Edit", Width = 85, Height = 28 };
            btnEditGit.Click += BtnEditGit_Click;

            gitBottomBar.Controls.Add(btnDeleteGit);
            gitBottomBar.Controls.Add(btnEditGit);

            gitGroup.Controls.Add(_lstGitCredentials);
            gitGroup.Controls.Add(gitBottomBar);
            gitGroup.Controls.Add(gitTopBar);

            mainLayout.Controls.Add(hostsGroup, 0, 0);
            mainLayout.Controls.Add(gitGroup, 1, 0);

            Controls.Add(mainLayout);
            Controls.Add(headerPanel);
            Controls.Add(statusStrip);

            Load += (_, _) =>
            {
                LoadHosts();
                LoadGitCredentials();
            };
        }

        private static Button CreateHeaderButton(string text)
        {
            var btn = new Button
            {
                Text = text,
                AutoSize = true,
                Height = 32,
                Margin = new Padding(8, 0, 0, 0),
                BackColor = Color.FromArgb(51, 65, 85),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            btn.FlatAppearance.BorderSize = 0;
            return btn;
        }

        private void LoadHosts()
        {
            try
            {
                _hostsFlowPanel.SuspendLayout();
                _hostsFlowPanel.Controls.Clear();

                var hosts = _storage.GetAllHosts();
                if (hosts.Count == 0)
                {
                    _hostsFlowPanel.Controls.Add(new Label
                    {
                        Text = "No server hosts configured yet. Click '+ Add Host' to create one.",
                        ForeColor = Color.Gray,
                        AutoSize = true,
                        Margin = new Padding(6, 12, 6, 6)
                    });
                }
                else
                {
                    foreach (var host in hosts)
                    {
                        _hostsFlowPanel.Controls.Add(CreateHostCard(host));
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error loading hosts:\n{ex.Message}", "Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                _hostsFlowPanel.ResumeLayout();
            }
        }

        private Panel CreateHostCard(HostProfile host)
        {
            var card = new Panel
            {
                Size = new Size(265, 118),
                BackColor = Color.FromArgb(248, 250, 252),
                BorderStyle = BorderStyle.FixedSingle,
                Margin = new Padding(6),
                Padding = new Padding(12)
            };

            // Shows ONLY the Host Name as specified
            var lblHostName = new Label
            {
                Text = host.HostName,
                Font = new Font("Segoe UI", 10.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                Location = new Point(12, 14),
                Size = new Size(238, 26),
                AutoEllipsis = true
            };

            var btnConnect = new Button
            {
                Text = "Connect",
                Location = new Point(12, 68),
                Size = new Size(92, 30),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            btnConnect.FlatAppearance.BorderSize = 0;
            btnConnect.Click += async (_, _) => await ConnectToHostAsync(host);

            var btnEdit = new Button
            {
                Text = "Edit",
                Location = new Point(112, 68),
                Size = new Size(64, 30)
            };
            btnEdit.Click += (_, _) =>
            {
                using var dialog = new HostEditorDialog(host);
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    _storage.SaveHost(dialog.Host);
                    LoadHosts();
                    _statusLabel.Text = $"Updated host '{dialog.Host.HostName}'.";
                }
            };

            var btnDelete = new Button
            {
                Text = "Delete",
                Location = new Point(182, 68),
                Size = new Size(68, 30),
                ForeColor = Color.Firebrick
            };
            btnDelete.Click += (_, _) =>
            {
                var confirm = MessageBox.Show($"Delete host '{host.HostName}'?", "Confirm Delete",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (confirm == DialogResult.Yes)
                {
                    _storage.DeleteHost(host.Id);
                    LoadHosts();
                    _statusLabel.Text = $"Deleted host '{host.HostName}'.";
                }
            };

            card.Controls.AddRange(new Control[] { lblHostName, btnConnect, btnEdit, btnDelete });
            return card;
        }

        private async Task ConnectToHostAsync(HostProfile host)
        {
            SshDeploymentService? sshService = null;
            try
            {
                Enabled = false;
                Cursor = Cursors.WaitCursor;
                _statusLabel.Text = $"Connecting to {host.HostName}...";

                sshService = new SshDeploymentService(host);
                await sshService.ConnectAsync();

                var explorer = new DomainsExplorerForm(host, _storage, sshService);
                explorer.FormClosed += (_, _) =>
                {
                    if (!IsDisposed)
                    {
                        Show();
                        _statusLabel.Text = "Ready.";
                    }
                };

                Hide();
                explorer.Show();
            }
            catch (Exception ex)
            {
                sshService?.Dispose();
                MessageBox.Show($"Connection to '{host.HostName}' failed:\n{ex.Message}",
                    "SSH Connection Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                Enabled = true;
                Cursor = Cursors.Default;
                _statusLabel.Text = "Ready.";
            }
        }

        private void BtnAddHost_Click(object? sender, EventArgs e)
        {
            try
            {
                using var dialog = new HostEditorDialog();
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    _storage.SaveHost(dialog.Host);
                    LoadHosts();
                    _statusLabel.Text = $"Added host '{dialog.Host.HostName}'.";
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error saving host:\n{ex.Message}", "Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void LoadGitCredentials()
        {
            try
            {
                _lstGitCredentials.DataSource = null;
                _lstGitCredentials.DataSource = _storage.GetAllGitCredentials();
                _lstGitCredentials.DisplayMember = nameof(GitCredentialProfile.ProfileName);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error loading Git credentials:\n{ex.Message}", "Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnAddGit_Click(object? sender, EventArgs e)
        {
            try
            {
                using var dialog = new GitCredentialDialog();
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    _storage.SaveGitCredential(dialog.Credential);
                    LoadGitCredentials();
                    _statusLabel.Text = $"Saved Git credential '{dialog.Credential.ProfileName}'.";
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error adding Git credential:\n{ex.Message}", "Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnEditGit_Click(object? sender, EventArgs e)
        {
            try
            {
                if (_lstGitCredentials.SelectedItem is not GitCredentialProfile selected)
                {
                    MessageBox.Show("Select a Git credential first.", "EasyHos",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                using var dialog = new GitCredentialDialog(selected);
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    _storage.SaveGitCredential(dialog.Credential);
                    LoadGitCredentials();
                    _statusLabel.Text = $"Updated Git credential '{dialog.Credential.ProfileName}'.";
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error updating Git credential:\n{ex.Message}", "Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnDeleteGit_Click(object? sender, EventArgs e)
        {
            try
            {
                if (_lstGitCredentials.SelectedItem is not GitCredentialProfile selected)
                {
                    MessageBox.Show("Select a Git credential first.", "EasyHos",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                var confirm = MessageBox.Show($"Delete Git credential '{selected.ProfileName}'?",
                    "Confirm Delete", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (confirm == DialogResult.Yes)
                {
                    _storage.DeleteGitCredential(selected.Id);
                    LoadGitCredentials();
                    _statusLabel.Text = $"Deleted Git credential '{selected.ProfileName}'.";
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error deleting Git credential:\n{ex.Message}", "Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnExport_Click(object? sender, EventArgs e)
        {
            try
            {
                using var sfd = new SaveFileDialog
                {
                    Filter = "EasyHos Encrypted Backup (*.ehbak)|*.ehbak",
                    FileName = $"EasyHos_Backup_{DateTime.Now:yyyyMMdd}.ehbak"
                };

                if (sfd.ShowDialog(this) == DialogResult.OK)
                {
                    _storage.ExportEncryptedBackup(sfd.FileName);
                    _statusLabel.Text = "Encrypted backup exported successfully.";
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Backup export failed:\n{ex.Message}", "Export Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnImport_Click(object? sender, EventArgs e)
        {
            try
            {
                using var ofd = new OpenFileDialog
                {
                    Filter = "EasyHos Encrypted Backup (*.ehbak)|*.ehbak"
                };

                if (ofd.ShowDialog(this) == DialogResult.OK)
                {
                    _storage.ImportEncryptedBackup(ofd.FileName);
                    LoadHosts();
                    LoadGitCredentials();
                    _statusLabel.Text = "Encrypted backup imported successfully.";
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Backup import failed:\n{ex.Message}", "Import Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}