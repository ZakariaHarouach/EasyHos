using System;
using System.Windows.Forms;
using EasyHos.Forms;
using EasyHos.Services;

namespace EasyHos
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            ApplicationConfiguration.Initialize();

            try
            {
                var security = new SecurityService();
                var storage = new StorageService(security);

                using var loginForm = new LoginForm(security);
                if (loginForm.ShowDialog() == DialogResult.OK)
                {
                    Application.Run(new MainDashboardForm(storage));
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Fatal startup error:\n{ex.Message}", "EasyHos",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}