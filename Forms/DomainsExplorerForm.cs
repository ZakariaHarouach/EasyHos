using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using EasyHos.Models;
using EasyHos.Services;

namespace EasyHos.Forms
{
    public class DomainsExplorerForm : Form
    {
        private readonly HostProfile _host;
        private readonly StorageService _storage;
        private readonly SshDeploymentService _sshService;

        private string _currentPath = string.Empty;
        private RemoteItem? _clipboardItem;
        private List<RemoteItem> _currentFolderItems = new();
        private bool _isSearchMode;
        private CancellationTokenSource? _searchCts;

        // UI Controls
        private readonly TextBox _txtCurrentPath;
        private readonly Button _btnUp;
        private readonly Button _btnRefresh;
        private readonly TextBox _txtSearch;
        private readonly Button _btnDeepSearch;
        private readonly Button _btnClearSearch;
        private readonly ListView _listView;
        private readonly RichTextBox _txtTerminal;
        private readonly Label _lblGuardrailBanner;

        // File Management Buttons
        private readonly Button _btnViewEdit;
        private readonly Button _btnRename;
        private readonly Button _btnDelete;
        private readonly Button _btnUpload;
        private readonly Button _btnCopy;
        private readonly Button _btnPaste;

        // Deployment Wizard Buttons (Wired in Phases 4 & 5)
        private readonly Button _btnCreateProject;
        private readonly Button _btnPullChanges;
        private readonly Button _btnMigrateSeed;
        private readonly Button _btnPullAndSeed;
        private readonly Button _btnCustomCommands;
        private readonly Button _btnMaintenanceToggle;

        public DomainsExplorerForm(HostProfile host, StorageService storage, SshDeploymentService sshService)
        {
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            _host = host;
            _storage = storage;
            _sshService = sshService;

            Text = $"EasyHos Explorer — {_host.HostName}";
            Size = new Size(1220, 780);
            MinimumSize = new Size(980, 640);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(245, 247, 250);
            Font = new Font("Segoe UI", 9.5F);

            // 1. Deployment Action Toolbar (Top)
            var deployToolbar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 48,
                BackColor = Color.FromArgb(24, 34, 48),
                Padding = new Padding(12, 8, 12, 8),
                WrapContents = false,
                AutoScroll = true
            };

            _btnCreateProject = CreateActionButton("Create from Scratch", Color.FromArgb(37, 99, 235));
            _btnPullChanges = CreateActionButton("Pull Changes", Color.FromArgb(14, 116, 144));
            _btnMigrateSeed = CreateActionButton("Migrate & Seed", Color.FromArgb(22, 163, 74));
            _btnPullAndSeed = CreateActionButton("Pull + Migrate & Seed", Color.FromArgb(124, 58, 237));
            _btnCustomCommands = CreateActionButton("Custom Commands", Color.FromArgb(71, 85, 105));
            _btnMaintenanceToggle = CreateActionButton("Maintenance: Down / Up", Color.FromArgb(180, 83, 9));

            _btnCreateProject.Click += async (_, _) =>
            {
                using var wizard = new CreateProjectWizardForm(_currentPath, _storage, _sshService, AppendTerminalLog);
                if (wizard.ShowDialog(this) == DialogResult.OK)
                    await LoadDirectoryAsync(_currentPath);
            };

            _btnPullChanges.Click += async (_, _) =>
            {
                using var wizard = new DeploymentActionWizardForm(DeploymentActionMode.PullOnly, _currentPath, _storage, _sshService, AppendTerminalLog);
                if (wizard.ShowDialog(this) == DialogResult.OK)
                    await LoadDirectoryAsync(_currentPath);
            };

            _btnMigrateSeed.Click += async (_, _) =>
            {
                using var wizard = new DeploymentActionWizardForm(DeploymentActionMode.MigrateSeedOnly, _currentPath, _storage, _sshService, AppendTerminalLog);
                if (wizard.ShowDialog(this) == DialogResult.OK)
                    await LoadDirectoryAsync(_currentPath);
            };

            _btnPullAndSeed.Click += async (_, _) =>
            {
                using var wizard = new DeploymentActionWizardForm(DeploymentActionMode.PullAndMigrateSeed, _currentPath, _storage, _sshService, AppendTerminalLog);
                if (wizard.ShowDialog(this) == DialogResult.OK)
                    await LoadDirectoryAsync(_currentPath);
            };

            _btnCustomCommands.Click += async (_, _) =>
            {
                using var dialog = new CustomCommandsDialog(_currentPath, _storage, _sshService, AppendTerminalLog);
                dialog.ShowDialog(this);
                await LoadDirectoryAsync(_currentPath);
            };

            _btnMaintenanceToggle.Click += async (_, _) =>
            {
                using var dialog = new MaintenanceModeDialog(_currentPath, _storage, _sshService, AppendTerminalLog);
                dialog.ShowDialog(this);
                await LoadDirectoryAsync(_currentPath);
            };

            deployToolbar.Controls.AddRange(new Control[]
            {
                _btnCreateProject, _btnPullChanges, _btnMigrateSeed,
                _btnPullAndSeed, _btnCustomCommands, _btnMaintenanceToggle
            });

            // 2. Navigation Bar (Up, Current Path, Refresh)
            var navPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 44,
                BackColor = Color.White,
                Padding = new Padding(12, 7, 12, 7)
            };

            _btnUp = new Button { Text = "⬆ Up", Width = 75, Dock = DockStyle.Left };
            _btnUp.Click += async (_, _) => await NavigateUpAsync();

            _btnRefresh = new Button { Text = "⟳ Refresh", Width = 90, Dock = DockStyle.Right };
            _btnRefresh.Click += async (_, _) =>
            {
                if (_isSearchMode)
                    await PerformDeepSearchAsync();
                else
                    await LoadDirectoryAsync(_currentPath);
            };

            _txtCurrentPath = new TextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                BackColor = Color.FromArgb(248, 250, 252),
                Font = new Font("Consolas", 10F)
            };

            navPanel.Controls.Add(_txtCurrentPath);
            navPanel.Controls.Add(_btnUp);
            navPanel.Controls.Add(_btnRefresh);

            // 3. Search Bar (Instant Filter + Deep Subfolder Search)
            var searchPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 44,
                BackColor = Color.FromArgb(248, 250, 252),
                Padding = new Padding(12, 7, 12, 7)
            };

            var lblSearchIcon = new Label
            {
                Text = "🔍 Search:",
                Dock = DockStyle.Left,
                Width = 75,
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = Color.FromArgb(51, 65, 85)
            };

            _txtSearch = new TextBox
            {
                Dock = DockStyle.Fill,
                PlaceholderText = "Type to filter current folder, or press Enter / click Deep Search to search all subfolders..."
            };
            _txtSearch.TextChanged += TxtSearch_TextChanged;
            _txtSearch.KeyDown += async (_, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    await PerformDeepSearchAsync();
                }
                else if (e.KeyCode == Keys.Escape)
                {
                    e.SuppressKeyPress = true;
                    ClearSearch();
                }
            };

            _btnDeepSearch = new Button
            {
                Text = "Deep Search",
                Dock = DockStyle.Right,
                Width = 110,
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            _btnDeepSearch.FlatAppearance.BorderSize = 0;
            _btnDeepSearch.Click += async (_, _) => await PerformDeepSearchAsync();

            var searchSpacer = new Panel { Dock = DockStyle.Right, Width = 6 };

            _btnClearSearch = new Button
            {
                Text = "Clear",
                Dock = DockStyle.Right,
                Width = 70,
                Enabled = false
            };
            _btnClearSearch.Click += (_, _) => ClearSearch();

            searchPanel.Controls.Add(_txtSearch);
            searchPanel.Controls.Add(lblSearchIcon);
            searchPanel.Controls.Add(_btnDeepSearch);
            searchPanel.Controls.Add(searchSpacer);
            searchPanel.Controls.Add(_btnClearSearch);

            // 4. Guardrail Info Banner
            _lblGuardrailBanner = new Label
            {
                Dock = DockStyle.Top,
                Height = 28,
                BackColor = Color.FromArgb(254, 243, 199),
                ForeColor = Color.FromArgb(146, 64, 14),
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(14, 0, 14, 0),
                Text = "Domains Root: Double-click a domain folder to enter. File editing, renaming, deleting, and uploads are disabled at this level."
            };

            // 5. File Operations Toolbar
            var fileOpsBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 42,
                BackColor = Color.FromArgb(241, 245, 249),
                Padding = new Padding(12, 6, 12, 6),
                WrapContents = false
            };

            _btnViewEdit = new Button { Text = "View / Edit File", Width = 120, Height = 28 };
            _btnViewEdit.Click += async (_, _) => await OpenSelectedFileEditorAsync();

            _btnRename = new Button { Text = "Rename", Width = 85, Height = 28 };
            _btnRename.Click += async (_, _) => await RenameSelectedItemAsync();

            _btnDelete = new Button { Text = "Delete", Width = 85, Height = 28, ForeColor = Color.Firebrick };
            _btnDelete.Click += async (_, _) => await DeleteSelectedItemAsync();

            _btnUpload = new Button { Text = "Upload from PC", Width = 120, Height = 28 };
            _btnUpload.Click += async (_, _) => await UploadFileFromPcAsync();

            _btnCopy = new Button { Text = "Copy", Width = 75, Height = 28 };
            _btnCopy.Click += (_, _) => CopySelectedItem();

            _btnPaste = new Button { Text = "Paste", Width = 75, Height = 28 };
            _btnPaste.Click += async (_, _) => await PasteItemAsync();

            fileOpsBar.Controls.AddRange(new Control[]
            {
                _btnViewEdit, _btnRename, _btnDelete, _btnUpload, _btnCopy, _btnPaste
            });

            // 6. SplitContainer: Top = File Explorer ListView | Bottom = Live Terminal Output
            var splitContainer = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                SplitterDistance = 420
            };

            _listView = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = true,
                MultiSelect = false,
                Font = new Font("Segoe UI", 9.5F)
            };
            _listView.Columns.Add("Name", 300);
            _listView.Columns.Add("Type", 85);
            _listView.Columns.Add("Size", 95);
            _listView.Columns.Add("Last Modified", 145);
            _listView.Columns.Add("Location", 380);

            _listView.DoubleClick += async (_, _) => await HandleItemDoubleClickAsync();
            _listView.SelectedIndexChanged += (_, _) => UpdateActionStates();

            var ctxMenu = new ContextMenuStrip();
            ctxMenu.Items.Add("View / Edit Content", null, async (_, _) => await OpenSelectedFileEditorAsync());
            ctxMenu.Items.Add("Rename", null, async (_, _) => await RenameSelectedItemAsync());
            ctxMenu.Items.Add("Copy", null, (_, _) => CopySelectedItem());
            ctxMenu.Items.Add("Paste", null, async (_, _) => await PasteItemAsync());
            ctxMenu.Items.Add(new ToolStripSeparator());
            ctxMenu.Items.Add("Delete", null, async (_, _) => await DeleteSelectedItemAsync());
            _listView.ContextMenuStrip = ctxMenu;

            // Terminal Panel
            var terminalHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 28,
                BackColor = Color.FromArgb(30, 41, 59),
                Padding = new Padding(10, 4, 10, 4)
            };
            var lblTerm = new Label
            {
                Text = "Live SSH Terminal Output",
                ForeColor = Color.FromArgb(148, 163, 184),
                Dock = DockStyle.Left,
                AutoSize = true
            };
            var btnClearTerm = new Button
            {
                Text = "Clear",
                Dock = DockStyle.Right,
                Width = 60,
                FlatStyle = FlatStyle.Flat,
                ForeColor = Color.White,
                BackColor = Color.FromArgb(51, 65, 85)
            };
            btnClearTerm.FlatAppearance.BorderSize = 0;
            btnClearTerm.Click += (_, _) => _txtTerminal.Clear();
            terminalHeader.Controls.Add(lblTerm);
            terminalHeader.Controls.Add(btnClearTerm);

            _txtTerminal = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                BackColor = Color.FromArgb(15, 23, 42),
                ForeColor = Color.FromArgb(74, 222, 128),
                Font = new Font("Consolas", 9.5F),
                BorderStyle = BorderStyle.None
            };

            splitContainer.Panel1.Controls.Add(_listView);
            splitContainer.Panel2.Controls.Add(_txtTerminal);
            splitContainer.Panel2.Controls.Add(terminalHeader);

            Controls.Add(splitContainer);
            Controls.Add(fileOpsBar);
            Controls.Add(_lblGuardrailBanner);
            Controls.Add(searchPanel);
            Controls.Add(navPanel);
            Controls.Add(deployToolbar);

            Load += async (_, _) => await LoadDirectoryAsync(_sshService.DomainsRootPath);
            FormClosed += (_, _) =>
            {
                _searchCts?.Cancel();
                _searchCts?.Dispose();
                _sshService.Dispose();
            };
        }

        private static Button CreateActionButton(string text, Color backColor)
        {
            var btn = new Button
            {
                Text = text,
                AutoSize = true,
                Height = 32,
                Margin = new Padding(0, 0, 8, 0),
                Padding = new Padding(8, 0, 8, 0),
                BackColor = backColor,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            btn.FlatAppearance.BorderSize = 0;
            return btn;
        }

        public void AppendTerminalLog(string text)
        {
            if (IsDisposed) return;
            if (InvokeRequired)
            {
                BeginInvoke(() => AppendTerminalLog(text));
                return;
            }

            _txtTerminal.AppendText(text.EndsWith('\n') ? text : text + Environment.NewLine);
            _txtTerminal.ScrollToCaret();
        }

        private async Task LoadDirectoryAsync(string path)
        {
            try
            {
                Cursor = Cursors.WaitCursor;
                _listView.Enabled = false;

                var items = await _sshService.ListDirectoryAsync(path);
                _currentPath = SshDeploymentService.NormalizePath(path);
                _currentFolderItems = items;
                _isSearchMode = false;

                _txtCurrentPath.Text = _currentPath;
                _txtSearch.Clear();
                _btnClearSearch.Enabled = false;

                RenderItems(_currentFolderItems);
                UpdateActionStates();
            }
            catch (Exception ex)
            {
                AppendTerminalLog($"[ERROR] {ex.Message}");
                MessageBox.Show($"Failed to read directory:\n{ex.Message}", "Explorer Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                _listView.Enabled = true;
                Cursor = Cursors.Default;
            }
        }

        private void RenderItems(IEnumerable<RemoteItem> items)
        {
            _listView.BeginUpdate();
            _listView.Items.Clear();

            foreach (var item in items)
            {
                var row = new ListViewItem(item.IsDirectory ? $"📁 {item.Name}" : $"📄 {item.Name}")
                {
                    Tag = item
                };
                row.SubItems.Add(item.IsDirectory ? "Folder" : "File");
                row.SubItems.Add(item.IsDirectory || _isSearchMode ? "-" : FormatBytes(item.Size));
                row.SubItems.Add(item.LastWriteTime == DateTime.MinValue ? "-" : item.LastWriteTime.ToString("yyyy-MM-dd HH:mm"));
                row.SubItems.Add(SshDeploymentService.GetParentRemotePath(item.FullPath));
                _listView.Items.Add(row);
            }

            _listView.EndUpdate();
        }

        private void TxtSearch_TextChanged(object? sender, EventArgs e)
        {
            string query = _txtSearch.Text.Trim();
            _btnClearSearch.Enabled = !string.IsNullOrEmpty(query) || _isSearchMode;

            // Instant filter over the currently loaded folder when not in server-wide search mode
            if (!_isSearchMode)
            {
                var filtered = string.IsNullOrEmpty(query)
                    ? _currentFolderItems
                    : _currentFolderItems
                        .Where(i => i.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
                        .ToList();

                RenderItems(filtered);
                UpdateActionStates();
            }
        }

        private async Task PerformDeepSearchAsync()
        {
            string query = _txtSearch.Text.Trim();
            if (string.IsNullOrWhiteSpace(query))
            {
                ClearSearch();
                return;
            }

            try
            {
                _searchCts?.Cancel();
                _searchCts?.Dispose();
                _searchCts = new CancellationTokenSource();

                Cursor = Cursors.WaitCursor;
                _btnDeepSearch.Enabled = false;
                _btnDeepSearch.Text = "Searching...";
                AppendTerminalLog($"[SEARCH] Searching for '*{query}*' inside {_currentPath}...");

                var matches = await _sshService.SearchRemoteItemsAsync(_currentPath, query, 6, _searchCts.Token);

                _isSearchMode = true;
                _btnClearSearch.Enabled = true;
                _txtCurrentPath.Text = $"{_currentPath}  [Search: \"{query}\" — {matches.Count} match(es)]";

                RenderItems(matches);
                UpdateActionStates();
                AppendTerminalLog($"[SEARCH] Found {matches.Count} matching item(s).");
            }
            catch (OperationCanceledException)
            {
                // Ignore canceled search
            }
            catch (Exception ex)
            {
                AppendTerminalLog($"[ERROR] Search failed: {ex.Message}");
                MessageBox.Show($"Search failed:\n{ex.Message}", "Search Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                _btnDeepSearch.Enabled = true;
                _btnDeepSearch.Text = "Deep Search";
                Cursor = Cursors.Default;
            }
        }

        private void ClearSearch()
        {
            _searchCts?.Cancel();
            _txtSearch.Clear();
            _isSearchMode = false;
            _btnClearSearch.Enabled = false;
            _txtCurrentPath.Text = _currentPath;
            RenderItems(_currentFolderItems);
            UpdateActionStates();
        }

        private void UpdateActionStates()
        {
            bool insideDomain = _sshService.IsInsideDomainSubtree(_currentPath);
            RemoteItem? selected = GetSelectedItem();
            bool selectedInsideDomain = selected != null && _sshService.IsInsideDomainSubtree(selected.FullPath);

            _btnUp.Enabled = !_currentPath.Equals(
                SshDeploymentService.NormalizePath(_sshService.DomainsRootPath),
                StringComparison.Ordinal);

            _lblGuardrailBanner.Visible = !insideDomain;

            _btnUpload.Enabled = insideDomain;
            _btnRename.Enabled = selectedInsideDomain;
            _btnDelete.Enabled = selectedInsideDomain;
            _btnCopy.Enabled = selectedInsideDomain;
            _btnPaste.Enabled = insideDomain && _clipboardItem != null;
            _btnViewEdit.Enabled = selectedInsideDomain && selected is { IsDirectory: false };

            _btnCreateProject.Enabled = insideDomain;
            _btnPullChanges.Enabled = insideDomain;
            _btnMigrateSeed.Enabled = insideDomain;
            _btnPullAndSeed.Enabled = insideDomain;
            _btnCustomCommands.Enabled = insideDomain;
            _btnMaintenanceToggle.Enabled = insideDomain;
        }

        private RemoteItem? GetSelectedItem()
        {
            return _listView.SelectedItems.Count > 0
                ? _listView.SelectedItems[0].Tag as RemoteItem
                : null;
        }

        private async Task NavigateUpAsync()
        {
            string normRoot = SshDeploymentService.NormalizePath(_sshService.DomainsRootPath);
            if (_currentPath.Equals(normRoot, StringComparison.Ordinal))
                return;

            string parent = SshDeploymentService.GetParentRemotePath(_currentPath);
            if (!parent.StartsWith(normRoot, StringComparison.Ordinal))
                parent = normRoot;

            await LoadDirectoryAsync(parent);
        }

        private async Task HandleItemDoubleClickAsync()
        {
            RemoteItem? selected = GetSelectedItem();
            if (selected == null) return;

            if (selected.IsDirectory)
            {
                await LoadDirectoryAsync(selected.FullPath);
            }
            else if (_sshService.IsInsideDomainSubtree(selected.FullPath))
            {
                await OpenSelectedFileEditorAsync();
            }
        }

        private async Task OpenSelectedFileEditorAsync()
        {
            RemoteItem? selected = GetSelectedItem();
            if (selected == null || selected.IsDirectory) return;

            try
            {
                if (!_sshService.IsInsideDomainSubtree(selected.FullPath))
                {
                    MessageBox.Show("You can only view or edit files inside a domain folder.",
                        "Path Restricted", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                if (selected.Size > 2 * 1024 * 1024)
                {
                    MessageBox.Show("This file exceeds 2 MB and cannot be opened in the text editor.",
                        "File Too Large", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                Cursor = Cursors.WaitCursor;
                AppendTerminalLog($"[SFTP] Reading file: {selected.FullPath}");
                string content = await _sshService.ReadRemoteFileTextAsync(selected.FullPath);
                Cursor = Cursors.Default;

                using var editor = new FileEditorDialog(
                    $"Edit File — {selected.Name}",
                    selected.FullPath,
                    content,
                    async updatedContent =>
                    {
                        await _sshService.WriteRemoteFileTextAsync(selected.FullPath, updatedContent);
                        AppendTerminalLog($"[SFTP] Saved changes to: {selected.FullPath}");
                    });

                if (editor.ShowDialog(this) == DialogResult.OK && !_isSearchMode)
                {
                    await LoadDirectoryAsync(_currentPath);
                }
            }
            catch (Exception ex)
            {
                AppendTerminalLog($"[ERROR] {ex.Message}");
                MessageBox.Show($"Unable to open file:\n{ex.Message}", "File Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        private async Task RenameSelectedItemAsync()
        {
            RemoteItem? selected = GetSelectedItem();
            if (selected == null) return;

            try
            {
                if (!_sshService.IsInsideDomainSubtree(selected.FullPath))
                {
                    MessageBox.Show("Renaming folders or files inside the 'domains' root is not permitted.",
                        "Action Restricted", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                string? newName = PromptInput(
                    $"Rename {(selected.IsDirectory ? "Folder" : "File")}",
                    "Enter new name:",
                    selected.Name);

                if (string.IsNullOrWhiteSpace(newName) || newName.Trim() == selected.Name)
                    return;

                await _sshService.RenameRemoteItemAsync(selected.FullPath, newName.Trim());
                AppendTerminalLog($"[SFTP] Renamed '{selected.Name}' -> '{newName.Trim()}'");

                if (_isSearchMode)
                    await PerformDeepSearchAsync();
                else
                    await LoadDirectoryAsync(_currentPath);
            }
            catch (Exception ex)
            {
                AppendTerminalLog($"[ERROR] Rename failed: {ex.Message}");
                MessageBox.Show($"Rename failed:\n{ex.Message}", "Rename Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private async Task DeleteSelectedItemAsync()
        {
            RemoteItem? selected = GetSelectedItem();
            if (selected == null) return;

            try
            {
                if (!_sshService.IsInsideDomainSubtree(selected.FullPath))
                {
                    MessageBox.Show("Deleting items inside the 'domains' root is not permitted.",
                        "Action Restricted", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                string kind = selected.IsDirectory ? "folder and ALL its contents" : "file";
                var confirm = MessageBox.Show(
                    $"Are you sure you want to permanently delete the {kind} '{selected.Name}'?",
                    "Confirm Delete",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning);

                if (confirm != DialogResult.Yes)
                    return;

                Cursor = Cursors.WaitCursor;
                await _sshService.DeleteRemoteItemAsync(selected);
                AppendTerminalLog($"[SFTP] Deleted: {selected.FullPath}");

                if (_isSearchMode)
                    await PerformDeepSearchAsync();
                else
                    await LoadDirectoryAsync(_currentPath);
            }
            catch (Exception ex)
            {
                AppendTerminalLog($"[ERROR] Delete failed: {ex.Message}");
                MessageBox.Show($"Delete failed:\n{ex.Message}", "Delete Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        private async Task UploadFileFromPcAsync()
        {
            try
            {
                if (!_sshService.IsInsideDomainSubtree(_currentPath))
                {
                    MessageBox.Show("Navigate inside a domain folder before uploading files.",
                        "Action Restricted", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                using var ofd = new OpenFileDialog
                {
                    Title = "Select file(s) to upload to server",
                    Multiselect = true
                };

                if (ofd.ShowDialog(this) != DialogResult.OK)
                    return;

                Cursor = Cursors.WaitCursor;
                foreach (string file in ofd.FileNames)
                {
                    await _sshService.UploadLocalFileAsync(file, _currentPath, AppendTerminalLog);
                }

                await LoadDirectoryAsync(_currentPath);
            }
            catch (Exception ex)
            {
                AppendTerminalLog($"[ERROR] Upload failed: {ex.Message}");
                MessageBox.Show($"Upload failed:\n{ex.Message}", "Upload Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        private void CopySelectedItem()
        {
            RemoteItem? selected = GetSelectedItem();
            if (selected == null || !_sshService.IsInsideDomainSubtree(selected.FullPath))
                return;

            _clipboardItem = selected;
            UpdateActionStates();
            AppendTerminalLog($"[CLIPBOARD] Copied '{selected.FullPath}'");
        }

        private async Task PasteItemAsync()
        {
            if (_clipboardItem == null || !_sshService.IsInsideDomainSubtree(_currentPath))
                return;

            try
            {
                Cursor = Cursors.WaitCursor;
                await _sshService.CopyRemoteItemAsync(_clipboardItem.FullPath, _currentPath, AppendTerminalLog);
                await LoadDirectoryAsync(_currentPath);
            }
            catch (Exception ex)
            {
                AppendTerminalLog($"[ERROR] Paste failed: {ex.Message}");
                MessageBox.Show($"Paste failed:\n{ex.Message}", "Copy/Paste Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        private static string? PromptInput(string title, string promptText, string defaultValue)
        {
            using var form = new Form
            {
                Text = title,
                Size = new Size(400, 175),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                Font = new Font("Segoe UI", 9.5F)
            };

            var lbl = new Label { Text = promptText, Location = new Point(18, 16), AutoSize = true };
            var txt = new TextBox { Text = defaultValue, Location = new Point(18, 42), Size = new Size(345, 27) };
            var btnOk = new Button { Text = "OK", Location = new Point(205, 85), Size = new Size(75, 30), DialogResult = DialogResult.OK };
            var btnCancel = new Button { Text = "Cancel", Location = new Point(288, 85), Size = new Size(75, 30), DialogResult = DialogResult.Cancel };

            form.AcceptButton = btnOk;
            form.CancelButton = btnCancel;
            form.Controls.AddRange(new Control[] { lbl, txt, btnOk, btnCancel });

            return form.ShowDialog() == DialogResult.OK ? txt.Text : null;
        }

        private static string FormatBytes(long bytes)
        {
            if (bytes < 1024) return $"{bytes} B";
            if (bytes < 1024 * 1024) return $"{bytes / 1024.0:F1} KB";
            return $"{bytes / (1024.0 * 1024.0):F2} MB";
        }

        private void ShowPhaseNotice(string featureName)
        {
            MessageBox.Show($"{featureName} will be wired in the next phase.", "EasyHos",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}