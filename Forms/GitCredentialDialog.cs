using System;
using System.Drawing;
using System.Windows.Forms;
using EasyHos.Models;

namespace EasyHos.Forms
{
    public class GitCredentialDialog : Form
    {
        private readonly TextBox _txtProfileName;
        private readonly TextBox _txtGitUser;
        private readonly TextBox _txtToken;

        public GitCredentialProfile Credential { get; private set; }

        public GitCredentialDialog(GitCredentialProfile? existingCred = null)
        {
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Credential = existingCred ?? new GitCredentialProfile();
            bool isEdit = existingCred != null;

            Text = isEdit ? "Edit Git Credential" : "Add Git Credential";
            Size = new Size(430, 320);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Font = new Font("Segoe UI", 9.5F);

            var lblName = new Label { Text = "Credential Label (e.g., GitHub Personal / GitLab Work)", Location = new Point(25, 20), AutoSize = true };
            _txtProfileName = new TextBox { Location = new Point(25, 43), Size = new Size(360, 27), Text = Credential.ProfileName };

            var lblUser = new Label { Text = "Git Username", Location = new Point(25, 82), AutoSize = true };
            _txtGitUser = new TextBox { Location = new Point(25, 105), Size = new Size(360, 27), Text = Credential.GitUsername };

            var lblToken = new Label { Text = "Personal Access Token", Location = new Point(25, 144), AutoSize = true };
            _txtToken = new TextBox { Location = new Point(25, 167), Size = new Size(360, 27), Text = Credential.AccessToken, UseSystemPasswordChar = true };

            var chkShow = new CheckBox { Text = "Show token", Location = new Point(25, 200), AutoSize = true };
            chkShow.CheckedChanged += (_, _) => _txtToken.UseSystemPasswordChar = !chkShow.Checked;

            var btnSave = new Button
            {
                Text = "Save Credential",
                Location = new Point(270, 235),
                Size = new Size(115, 32),
                BackColor = Color.FromArgb(22, 163, 74),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.Click += BtnSave_Click;

            var btnCancel = new Button
            {
                Text = "Cancel",
                Location = new Point(160, 235),
                Size = new Size(100, 32),
                DialogResult = DialogResult.Cancel
            };

            AcceptButton = btnSave;
            CancelButton = btnCancel;

            Controls.AddRange(new Control[]
            {
                lblName, _txtProfileName, lblUser, _txtGitUser,
                lblToken, _txtToken, chkShow, btnSave, btnCancel
            });
        }

        private void BtnSave_Click(object? sender, EventArgs e)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(_txtProfileName.Text) ||
                    string.IsNullOrWhiteSpace(_txtGitUser.Text) ||
                    string.IsNullOrWhiteSpace(_txtToken.Text))
                {
                    MessageBox.Show("All three fields (Label, Git Username, and Access Token) are required.",
                        "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                Credential.ProfileName = _txtProfileName.Text.Trim();
                Credential.GitUsername = _txtGitUser.Text.Trim();
                Credential.AccessToken = _txtToken.Text.Trim();

                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to save Git credential:\n{ex.Message}", "Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}