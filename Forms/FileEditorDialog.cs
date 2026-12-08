using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace EasyHos.Forms
{
    public class FileEditorDialog : Form
    {
        private readonly TextBox _txtContent;
        private readonly Button _btnSave;
        private readonly Label _lblInfo;
        private readonly Func<string, Task>? _onSaveAsync;
        private bool _isDirty;

        public string FileContent => _txtContent.Text;

        public FileEditorDialog(string title, string remotePath, string initialContent, Func<string, Task>? onSaveAsync = null)
        {
            _onSaveAsync = onSaveAsync;
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);

            Text = title;
            Size = new Size(860, 620);
            MinimumSize = new Size(640, 440);
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 9.5F);
            KeyPreview = true;

            // Top Path Bar
            var topBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 40,
                BackColor = Color.FromArgb(241, 245, 249),
                Padding = new Padding(14, 9, 14, 9)
            };

            var lblPath = new Label
            {
                Text = $"Remote Path: {remotePath}",
                ForeColor = Color.FromArgb(51, 65, 85),
                Dock = DockStyle.Fill,
                AutoEllipsis = true
            };
            topBar.Controls.Add(lblPath);

            // Code / File Content Editor
            _txtContent = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ScrollBars = ScrollBars.Both,
                WordWrap = false,
                AcceptsTab = true,
                Font = new Font("Consolas", 10.5F),
                BackColor = Color.FromArgb(15, 23, 42),
                ForeColor = Color.FromArgb(226, 232, 240),
                Text = initialContent.Replace("\r\n", "\n").Replace("\n", Environment.NewLine)
            };
            _txtContent.TextChanged += (_, _) =>
            {
                _isDirty = true;
                UpdateStatusLabel();
            };

            // Bottom Action Bar with Guaranteed-Visible Save & Close Buttons
            var bottomBar = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 56,
                BackColor = Color.FromArgb(248, 250, 252),
                Padding = new Padding(14, 10, 14, 10)
            };

            _lblInfo = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = Color.FromArgb(100, 116, 139)
            };

            _btnSave = new Button
            {
                Text = _onSaveAsync != null ? "Save Changes" : "Confirm & Continue",
                Dock = DockStyle.Right,
                Width = 155,
                BackColor = Color.FromArgb(22, 163, 74),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            _btnSave.FlatAppearance.BorderSize = 0;
            _btnSave.Click += BtnSave_Click;

            var spacer = new Panel
            {
                Dock = DockStyle.Right,
                Width = 10
            };

            var btnCancel = new Button
            {
                Text = "Close",
                Dock = DockStyle.Right,
                Width = 95,
                Cursor = Cursors.Hand
            };
            btnCancel.Click += (_, _) =>
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };

            // Reverse Z-order docking: Close (far right) -> Save Changes -> Spacer -> Info label (fill)
            bottomBar.Controls.Add(_lblInfo);
            bottomBar.Controls.Add(_btnSave);
            bottomBar.Controls.Add(spacer);
            bottomBar.Controls.Add(btnCancel);

            Controls.Add(_txtContent);
            Controls.Add(topBar);
            Controls.Add(bottomBar);

            KeyDown += (_, e) =>
            {
                if (e.Control && e.KeyCode == Keys.S && _btnSave.Enabled)
                {
                    e.SuppressKeyPress = true;
                    _btnSave.PerformClick();
                }
            };

            FormClosing += FileEditorDialog_FormClosing;
            UpdateStatusLabel();
        }

        private void UpdateStatusLabel()
        {
            int lines = _txtContent.Lines.Length;
            int chars = _txtContent.Text.Length;
            _lblInfo.Text = $"{lines} line(s) | {chars} character(s)  (Ctrl+S to save)" + (_isDirty ? " • Unsaved changes" : "");
        }

        private async void BtnSave_Click(object? sender, EventArgs e)
        {
            try
            {
                if (_onSaveAsync != null)
                {
                    _btnSave.Enabled = false;
                    _btnSave.Text = "Saving...";

                    // Normalize line endings to Unix LF before uploading to Linux
                    string unixContent = _txtContent.Text.Replace("\r\n", "\n");
                    await _onSaveAsync(unixContent);
                    _isDirty = false;
                }

                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to save file:\n{ex.Message}", "Save Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                if (!IsDisposed)
                {
                    _btnSave.Enabled = true;
                    _btnSave.Text = _onSaveAsync != null ? "Save Changes" : "Confirm & Continue";
                }
            }
        }

        private void FileEditorDialog_FormClosing(object? sender, FormClosingEventArgs e)
        {
            if (_isDirty && DialogResult != DialogResult.OK)
            {
                var choice = MessageBox.Show("You have unsaved changes. Discard changes and close?",
                    "Unsaved Changes", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (choice != DialogResult.Yes)
                {
                    e.Cancel = true;
                }
            }
        }
    }
}