using System.IO;
using System.Text;
using Microsoft.UI.Xaml;

namespace Y700FlashTool;

public partial class App : Application
{
    private Window? _window;

    public App()
    {
        InitializeComponent();
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        string[] cmdArgs = Environment.GetCommandLineArgs();
        if (cmdArgs.Length > 1 && string.Equals(cmdArgs[1], "--self-test", StringComparison.OrdinalIgnoreCase))
        {
            string? outFile = cmdArgs.Length > 2 ? cmdArgs[2] : null;
            try
            {
                MainWindow testWin = new();
                string report = testWin.RunSelfTestDiagnostics();
                if (!string.IsNullOrEmpty(outFile))
                {
                    File.WriteAllText(outFile, report + Environment.NewLine, Encoding.UTF8);
                }
                testWin.Close();
                Environment.Exit(0);
            }
            catch (Exception ex)
            {
                if (!string.IsNullOrEmpty(outFile))
                {
                    File.WriteAllText(outFile, $"SelfTest FAILED: {ex}{Environment.NewLine}", Encoding.UTF8);
                }
                Environment.Exit(2);
            }
            return;
        }

        if (cmdArgs.Length > 1 && string.Equals(cmdArgs[1], "--test-update", StringComparison.OrdinalIgnoreCase))
        {
            string? outFile = cmdArgs.Length > 2 ? cmdArgs[2] : null;
            try
            {
                UpdateCheckResult res = Task.Run(() => UpdateChecker.CheckLatestReleaseAsync()).GetAwaiter().GetResult();
                string report = $"Success={res.Success}{Environment.NewLine}"
                    + $"HasUpdate={res.HasUpdate}{Environment.NewLine}"
                    + $"IsForceUpdate={res.IsForceUpdate}{Environment.NewLine}"
                    + $"LatestVersion={res.LatestVersion}{Environment.NewLine}"
                    + $"DownloadUrl={res.DownloadUrl}{Environment.NewLine}"
                    + $"Error={res.ErrorMessage}";
                if (!string.IsNullOrEmpty(outFile))
                {
                    File.WriteAllText(outFile, report + Environment.NewLine, Encoding.UTF8);
                }
                Environment.Exit(res.Success ? 0 : 1);
            }
            catch (Exception ex)
            {
                if (!string.IsNullOrEmpty(outFile))
                {
                    File.WriteAllText(outFile, $"TestUpdate FAILED: {ex}{Environment.NewLine}", Encoding.UTF8);
                }
                Environment.Exit(2);
            }
            return;
        }

        _window = new MainWindow();
        _window.Activate();
    }
}
