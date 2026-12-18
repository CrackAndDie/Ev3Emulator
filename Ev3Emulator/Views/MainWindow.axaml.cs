using Avalonia.Controls;
using Avalonia.Interactivity;
using Hypocrite.Core.Interfaces.Presentation;
using System.Diagnostics;

namespace Ev3Emulator.Views;

public partial class MainWindow : Window, IBaseWindow
{
    public MainWindow()
    {
        InitializeComponent();
	}

    private async void OnSettingsButtonClick(object sender, RoutedEventArgs e)
    {
        SettingsWindow settingsWindow = new SettingsWindow();
        await settingsWindow.ShowDialog(this);
    }

    private void OnGitHubButtonClick(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "https://github.com/handouLegend/Ev3Emulator",
                UseShellExecute = true
            });
        }
        catch
        {
            // Opening the browser is optional.
        }
    }
}
