using System;
using System.Windows;

namespace ns_ytdlp_gui
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            try
            {
                var mainWindow = new MainWindow();
                mainWindow.Show();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.ToString(), "Erro ao iniciar", MessageBoxButton.OK, MessageBoxImage.Error);
                Shutdown();
            }
        }
    }
}