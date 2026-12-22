using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using FireGuardAI.ViewModels;

namespace FireGuardAI;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm;

    public MainWindow()
    {
        InitializeComponent();
        _vm = new MainViewModel();
        DataContext = _vm;

        Loaded += MainWindow_Loaded;
        Closing += (_, _) => _vm.Dispose();
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        await _vm.InitializeAsync(App.CliArgs);

        if (App.CliArgs.TryGetValue("screenshot", out var outPath) && !string.IsNullOrWhiteSpace(outPath))
        {
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            await Task.Delay(550);
            CaptureWindowToPng(outPath);
            _vm.Dispose();
            Application.Current.Shutdown(0);
            Environment.Exit(0);
        }
        else if (App.CliArgs.ContainsKey("benchmark") && App.CliArgs.ContainsKey("bench-out"))
        {
            _vm.Dispose();
            Application.Current.Shutdown(0);
            Environment.Exit(0);
        }
    }

    private void CaptureWindowToPng(string outputPath)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(outputPath));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        UpdateLayout();

        FrameworkElement target = RootShellGrid;
        int width = Math.Max(1, (int)Math.Round(target.ActualWidth));
        int height = Math.Max(1, (int)Math.Round(target.ActualHeight));

        var rtb = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(target);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(rtb));
        using var fs = new FileStream(outputPath, FileMode.Create, FileAccess.Write);
        encoder.Save(fs);
    }

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        // Don't hijack typing inside TextBox controls
        if (Keyboard.FocusedElement is TextBox) return;

        if (e.Key == Key.S && Keyboard.Modifiers == ModifierKeys.None)
        {
            _vm.TakeSnapshot();
        }
        else if (e.Key == Key.Escape)
        {
            _vm.StopStreaming();
        }
    }
}
