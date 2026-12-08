using System;
using System.Drawing;
using System.Windows.Forms;
using EasyHos.Services;

namespace EasyHos.Forms
{
    public class LoginForm : Form
    {
        private readonly SecurityService _security;
        private readonly TextBox _txtUsername;
        private readonly TextBox _txtPassword;
        private readonly CheckBox _chkShowPassword;
        private readonly Button _btnLogin;
        private readonly Label _lblStatus;
        private readonly System.Windows.Forms.Timer _lockoutTimer;

        public LoginForm(SecurityService security)
        {
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            _security = security;

            Text = "EasyHos — Sign In";
            Size = new Size(420, 330);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = Color.FromArgb(245, 247, 250);
            Font = new Font("Segoe UI", 9.5F, FontStyle.Regular);

            var lblTitle = new Label
            {
                Text = "EasyHos Deployment Manager",
                Font = new Font("Segoe UI", 13F, FontStyle.Bold),
                ForeColor = Color.FromArgb(24, 34, 48),
                Location = new Point(30, 22),
                AutoSize = true
            };

            var lblSub = new Label
            {
                Text = "Authenticate using your system environment credentials.",
                ForeColor = Color.FromArgb(100, 112, 128),
                Location = new Point(30, 50),
                AutoSize = true
            };

            var lblUser = new Label
            {
                Text = "Username",
                Location = new Point(30, 88),
                AutoSize = true
            };

            _txtUsername = new TextBox
            {
                Location = new Point(30, 110),
                Size = new Size(340, 27)
            };

            var lblPass = new Label
            {
                Text = "Password",
                Location = new Point(30, 148),
                AutoSize = true
            };

            _txtPassword = new TextBox
            {
                Location = new Point(30, 170),
                Size = new Size(340, 27),
                UseSystemPasswordChar = true
            };

            _chkShowPassword = new CheckBox
            {
                Text = "Show password",
                Location = new Point(30, 203),
                AutoSize = true
            };
            _chkShowPassword.CheckedChanged += (_, _) =>
                _txtPassword.UseSystemPasswordChar = !_chkShowPassword.Checked;

            _lblStatus = new Label
            {
                Text = string.Empty,
                ForeColor = Color.Firebrick,
                Location = new Point(30, 230),
                Size = new Size(340, 22)
            };

            _btnLogin = new Button
            {
                Text = "Sign In",
                Location = new Point(250, 256),
                Size = new Size(120, 32),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            _btnLogin.FlatAppearance.BorderSize = 0;
            _btnLogin.Click += BtnLogin_Click;

            AcceptButton = _btnLogin;

            Controls.AddRange(new Control[]
            {
                lblTitle, lblSub, lblUser, _txtUsername,
                lblPass, _txtPassword, _chkShowPassword, _lblStatus, _btnLogin
            });

            _lockoutTimer = new System.Windows.Forms.Timer { Interval = 1000 };
            _lockoutTimer.Tick += (_, _) => RefreshLockoutState();
            FormClosed += (_, _) => _lockoutTimer.Dispose();

            RefreshLockoutState();
        }

        private void RefreshLockoutState()
        {
            try
            {
                if (_security.IsLockedOut(out TimeSpan remaining))
                {
                    _btnLogin.Enabled = false;
                    _txtUsername.Enabled = false;
                    _txtPassword.Enabled = false;
                    _lblStatus.Text = $"Locked out. Try again in {(int)remaining.TotalMinutes}m {remaining.Seconds}s.";
                    if (!_lockoutTimer.Enabled)
                        _lockoutTimer.Start();
                }
                else
                {
                    if (_lockoutTimer.Enabled)
                        _lockoutTimer.Stop();

                    if (!_btnLogin.Enabled)
                    {
                        _btnLogin.Enabled = true;
                        _txtUsername.Enabled = true;
                        _txtPassword.Enabled = true;
                        _lblStatus.Text = string.Empty;
                    }
                }
            }
            catch (Exception ex)
            {
                _lblStatus.Text = $"Security check error: {ex.Message}";
            }
        }

        private void BtnLogin_Click(object? sender, EventArgs e)
        {
            try
            {
                string user = _txtUsername.Text.Trim();
                string pass = _txtPassword.Text;

                if (string.IsNullOrWhiteSpace(user) || string.IsNullOrEmpty(pass))
                {
                    _lblStatus.Text = "Please enter both username and password.";
                    return;
                }

                if (_security.ValidateLogin(user, pass, out string statusMessage))
                {
                    DialogResult = DialogResult.OK;
                    Close();
                }
                else
                {
                    _lblStatus.Text = statusMessage;
                    _txtPassword.Clear();
                    RefreshLockoutState();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Unexpected authentication error:\n{ex.Message}", "EasyHos Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}