using System;
using System.Drawing;
using System.Windows.Forms;
using EasyHos.Models;

namespace EasyHos.Forms
{
    public class HostEditorDialog : Form
    {
        private readonly TextBox _txtHostName;
        private readonly TextBox _txtSshUser;
        private readonly TextBox _txtSshPass;

        public HostProfile Host { get; private set; }

        public HostEditorDialog(HostProfile? existingHost = null)
        {
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Host = existingHost ?? new HostProfile();
            bool isEdit = existingHost != null;

            Text = isEdit ? "Edit Server Host" : "Add New Server Host";
            Size = new Size(450, 325);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Font = new Font("Segoe UI", 9.5F);

            var lblHost = new Label { Text = "Host Display Name (shown on dashboard card)", Location = new Point(25, 20), AutoSize = true };
            _txtHostName = new TextBox { Location = new Point(25, 43), Size = new Size(380, 27), Text = Host.HostName };

            var lblUser = new Label { Text = "SSH Command / Username (e.g., ssh -p 65002 u000000000@000.00.000.000)", Location = new Point(25, 82), AutoSize = true };
            _txtSshUser = new TextBox { Location = new Point(25, 105), Size = new Size(380, 27), Text = Host.SshUsername };

            var lblPass = new Label { Text = "SSH Password", Location = new Point(25, 144), AutoSize = true };
            _txtSshPass = new TextBox { Location = new Point(25, 167), Size = new Size(380, 27), Text = Host.SshPassword, UseSystemPasswordChar = true };

            var chkShow = new CheckBox { Text = "Show password", Location = new Point(25, 200), AutoSize = true };
            chkShow.CheckedChanged += (_, _) => _txtSshPass.UseSystemPasswordChar = !chkShow.Checked;

            var btnSave = new Button
            {
                Text = "Save Host",
                Location = new Point(305, 238),
                Size = new Size(100, 32),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.Click += BtnSave_Click;

            var btnCancel = new Button
            {
                Text = "Cancel",
                Location = new Point(195, 238),
                Size = new Size(100, 32),
                DialogResult = DialogResult.Cancel
            };

            AcceptButton = btnSave;
            CancelButton = btnCancel;

            Controls.AddRange(new Control[]
            {
                lblHost, _txtHostName, lblUser, _txtSshUser,
                lblPass, _txtSshPass, chkShow, btnSave, btnCancel
            });
        }

        private void BtnSave_Click(object? sender, EventArgs e)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(_txtHostName.Text) ||
                    string.IsNullOrWhiteSpace(_txtSshUser.Text) ||
                    string.IsNullOrEmpty(_txtSshPass.Text))
                {
                    MessageBox.Show("All three fields (Host Name, SSH Command/Username, and Password) are required.",
                        "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                Host.HostName = _txtHostName.Text.Trim();
                Host.SshUsername = _txtSshUser.Text.Trim();
                Host.SshPassword = _txtSshPass.Text;

                string parsedHost = Host.GetCleanHost();
                string parsedUser = Host.GetCleanUsername();
                if (string.IsNullOrWhiteSpace(parsedHost) || parsedHost.Contains(' ') || string.IsNullOrWhiteSpace(parsedUser))
                {
                    MessageBox.Show("Could not detect a valid server IP/address. Enter 'ssh -p PORT user@ip' in the SSH field or a valid domain/IP in Host Name.",
                        "Invalid SSH Format", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to validate host details:\n{ex.Message}", "Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}