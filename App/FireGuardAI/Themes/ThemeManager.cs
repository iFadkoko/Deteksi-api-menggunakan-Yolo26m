using System.Windows;
using FireGuardAI.Core.Models;

namespace FireGuardAI.Themes;

public static class ThemeManager
{
    private static ResourceDictionary? _currentAccent;

    public static PlatformTheme ActiveResolvedTheme { get; private set; } = PlatformTheme.NvidiaGreen;

    public static event Action<PlatformTheme>? AccentChanged;

    public static void ApplyAccent(PlatformTheme theme)
    {
        var resolved = theme == PlatformTheme.Auto ? PlatformTheme.NvidiaGreen : theme;
        string uriStr = resolved switch
        {
            PlatformTheme.AmdRed => "pack://application:,,,/Themes/AccentAmd.xaml",
            PlatformTheme.IntelBlue => "pack://application:,,,/Themes/AccentIntel.xaml",
            _ => "pack://application:,,,/Themes/AccentNvidia.xaml"
        };

        var app = Application.Current;
        if (app == null)
        {
            ActiveResolvedTheme = resolved;
            return;
        }

        void Swap()
        {
            var newDict = new ResourceDictionary { Source = new Uri(uriStr, UriKind.Absolute) };
            var merged = app.Resources.MergedDictionaries;

            if (_currentAccent != null)
            {
                merged.Remove(_currentAccent);
            }
            else
            {
                var existing = merged.FirstOrDefault(d =>
                    d.Source != null &&
                    d.Source.OriginalString.Contains("Accent", StringComparison.OrdinalIgnoreCase));
                if (existing != null)
                {
                    merged.Remove(existing);
                }
            }

            merged.Add(newDict);
            _currentAccent = newDict;
            ActiveResolvedTheme = resolved;
            AccentChanged?.Invoke(resolved);
        }

        if (app.Dispatcher.CheckAccess())
        {
            Swap();
        }
        else
        {
            app.Dispatcher.Invoke(Swap);
        }
    }

    public static PlatformTheme ResolveForBackend(BackendType backend, HardwareProfile hardware)
    {
        return backend switch
        {
            BackendType.OpenVino => PlatformTheme.IntelBlue,
            BackendType.TensorRt => PlatformTheme.NvidiaGreen,
            BackendType.Cpu => hardware.CpuVendor == GpuVendor.Amd ? PlatformTheme.AmdRed : PlatformTheme.IntelBlue,
            BackendType.DirectML => hardware.GpuVendor switch
            {
                GpuVendor.Nvidia => PlatformTheme.NvidiaGreen,
                GpuVendor.Amd => PlatformTheme.AmdRed,
                GpuVendor.Intel => PlatformTheme.IntelBlue,
                _ => PlatformTheme.NvidiaGreen
            },
            _ => hardware.RecommendedTheme
        };
    }

    public static string GetAccentHex(PlatformTheme theme) => theme switch
    {
        PlatformTheme.AmdRed => "#ED1C24",
        PlatformTheme.IntelBlue => "#0071C5",
        _ => "#76B900"
    };
}
