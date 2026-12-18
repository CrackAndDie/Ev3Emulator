using Avalonia.Controls;
using Avalonia.Interactivity;
using Hypocrite.Core.Interfaces.Presentation;
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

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
        OpenGitHub();
    }

    private static void OpenGitHub()
    {
        const string url = "https://github.com/handouLegend/Ev3Emulator";

        try
        {
            IntPtr result = ShellExecuteW(IntPtr.Zero, "open", url, null, null, 1);
            if (result.ToInt64() > 32)
                return;
        }
        catch
        {
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = url,
                UseShellExecute = true
            });
            return;
        }
        catch
        {
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = url,
                UseShellExecute = false,
                CreateNoWindow = true
            });
        }
        catch
        {
        }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr ShellExecuteW(
        IntPtr hwnd,
        string lpOperation,
        string lpFile,
        string lpParameters,
        string lpDirectory,
        int nShowCmd);
}
