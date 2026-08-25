using System;
using System.Linq;
using System.Windows;

namespace ShaderPurge
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : System.Windows.Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            if (e.Args.Any(a => a.Equals("--minimized", StringComparison.OrdinalIgnoreCase)))
            {
                var mainWindow = new MainWindow();
                mainWindow.WindowState = WindowState.Minimized;
                mainWindow.Hide();
            }
        }
    }
}
