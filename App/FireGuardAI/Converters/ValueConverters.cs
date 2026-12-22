using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace FireGuardAI.Converters;

public sealed class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        bool flag = value is bool b && b;
        if (parameter is string s && s.Equals("invert", StringComparison.OrdinalIgnoreCase))
            flag = !flag;
        return flag ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => value is Visibility v && v == Visibility.Visible;
}

public sealed class InverseBoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        bool flag = value is bool b && b;
        return flag ? Visibility.Collapsed : Visibility.Visible;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => value is Visibility v && v != Visibility.Visible;
}

public sealed class InverseBoolConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is bool b ? !b : true;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => value is bool b ? !b : false;
}

public sealed class FpsToThresholdBrushConverter : IValueConverter
{
    private static readonly SolidColorBrush CritBrush = CreateFrozen(0xEF, 0x44, 0x44);
    private static readonly SolidColorBrush WarnBrush = CreateFrozen(0xEA, 0xB3, 0x08);
    private static readonly SolidColorBrush OkBrush = CreateFrozen(0x22, 0xC5, 0x5E);
    private static readonly SolidColorBrush MutedBrush = CreateFrozen(0x82, 0x82, 0x8C);

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (!TryExtractDouble(value, out double fps))
            return MutedBrush;

        if (fps < 5.0) return CritBrush;
        if (fps < 30.0) return WarnBrush;
        return OkBrush;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => Binding.DoNothing;

    private static bool TryExtractDouble(object? value, out double result)
    {
        switch (value)
        {
            case double d when !double.IsNaN(d) && !double.IsInfinity(d):
                result = d;
                return true;
            case float f when !float.IsNaN(f) && !float.IsInfinity(f):
                result = f;
                return true;
            case int i:
                result = i;
                return true;
            case long l:
                result = l;
                return true;
            case decimal m:
                result = (double)m;
                return true;
            case string s when double.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed):
                result = parsed;
                return true;
            default:
                result = 0;
                return false;
        }
    }

    private static SolidColorBrush CreateFrozen(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}

public sealed class EqualityToBoolConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => ValuesMatch(value, parameter);

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not true || parameter == null)
            return Binding.DoNothing;

        if (targetType.IsEnum && parameter is string enumStr)
        {
            if (Enum.TryParse(targetType, enumStr, ignoreCase: true, out object? parsed))
                return parsed!;
        }

        if (targetType == typeof(int) && parameter is string intStr && int.TryParse(intStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out int iv))
            return iv;

        return parameter;
    }

    internal static bool ValuesMatch(object? value, object? parameter)
    {
        if (value == null && parameter == null) return true;
        if (value == null || parameter == null) return false;
        if (Equals(value, parameter)) return true;

        string? vStr = value.ToString();
        string? pStr = parameter.ToString();
        return string.Equals(vStr, pStr, StringComparison.OrdinalIgnoreCase);
    }
}

public sealed class EqualityToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        bool invert = false;
        object? target = parameter;
        if (parameter is string s && s.StartsWith('!'))
        {
            invert = true;
            target = s[1..];
        }

        bool match = EqualityToBoolConverter.ValuesMatch(value, target);
        if (invert) match = !match;
        return match ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => Binding.DoNothing;
}

public sealed class StringToBrushConverter : IValueConverter
{
    private static readonly SolidColorBrush FallbackBrush = CreateFrozen(0xF4, 0xF4, 0xF5);

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not string s || string.IsNullOrWhiteSpace(s))
            return FallbackBrush;

        s = s.Trim();

        // Allow passing a ResourceDictionary brush key directly (e.g., "FireBrush").
        if (!s.StartsWith('#') && Application.Current?.TryFindResource(s) is Brush resBrush)
            return resBrush;

        try
        {
            var color = (Color)ColorConverter.ConvertFromString(s);
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }
        catch
        {
            return FallbackBrush;
        }
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => Binding.DoNothing;

    private static SolidColorBrush CreateFrozen(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}

public sealed class CountToFireBrushConverter : IValueConverter
{
    private static readonly SolidColorBrush FireBrush = CreateFrozen(0xFF, 0x3B, 0x30);
    private static readonly SolidColorBrush SmokeBrush = CreateFrozen(0xA8, 0x55, 0xF7);
    private static readonly SolidColorBrush ClearBrush = CreateFrozen(0x22, 0xC5, 0x5E);
    private static readonly SolidColorBrush FireDimBrush = CreateFrozen(0x2A, 0x0B, 0x0A);
    private static readonly SolidColorBrush ClearDimBrush = CreateFrozen(0x0A, 0x21, 0x14);
    private static readonly SolidColorBrush MutedBrush = CreateFrozen(0x82, 0x82, 0x8C);

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        int count = value switch
        {
            int i => i,
            long l => (int)l,
            double d => (int)d,
            float f => (int)f,
            string s when int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int p) => p,
            _ => 0
        };

        string mode = (parameter as string)?.Trim().ToLowerInvariant() ?? string.Empty;
        return mode switch
        {
            "smoke" => count > 0 ? SmokeBrush : MutedBrush,
            "status" => count > 0 ? FireBrush : ClearBrush,
            "status-bg" => count > 0 ? FireDimBrush : ClearDimBrush,
            _ => count > 0 ? FireBrush : MutedBrush
        };
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => Binding.DoNothing;

    private static SolidColorBrush CreateFrozen(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}

public sealed class IndexToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is int idx && parameter is string s && int.TryParse(s, out int target))
            return idx == target ? Visibility.Visible : Visibility.Collapsed;
        return Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => Binding.DoNothing;
}

public sealed class IndexToTabBackgroundConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is int idx && parameter is string s && int.TryParse(s, out int target) && idx == target)
            return Application.Current?.TryFindResource("AccentDimBrush") ?? Brushes.Transparent;
        return Brushes.Transparent;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => Binding.DoNothing;
}

public sealed class IndexToTabBorderConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is int idx && parameter is string s && int.TryParse(s, out int target) && idx == target)
            return Application.Current?.TryFindResource("AccentBrush") ?? Brushes.Transparent;
        return Brushes.Transparent;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => Binding.DoNothing;
}

public sealed class IndexToTabForegroundConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is int idx && parameter is string s && int.TryParse(s, out int target) && idx == target)
            return Application.Current?.TryFindResource("AccentBrightBrush") ?? Brushes.White;
        return Application.Current?.TryFindResource("TextSecondaryBrush") ?? Brushes.Gray;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => Binding.DoNothing;
}

public sealed class HexToBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is string hex && !string.IsNullOrWhiteSpace(hex))
        {
            try
            {
                var color = (Color)ColorConverter.ConvertFromString(hex);
                var brush = new SolidColorBrush(color);
                brush.Freeze();
                return brush;
            }
            catch { }
        }
        return Brushes.White;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => Binding.DoNothing;
}

public sealed class BoolToAccentBgConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        bool active = value is bool b && b;
        if (!active) return Application.Current?.TryFindResource("BgElevatedBrush") ?? Brushes.Transparent;
        if (parameter is string hex && !string.IsNullOrWhiteSpace(hex))
        {
            try
            {
                var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
                brush.Freeze();
                return brush;
            }
            catch { }
        }
        return Application.Current?.TryFindResource("AccentBrush") ?? Brushes.Green;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => Binding.DoNothing;
}

public sealed class IntEqualsConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is int v && parameter is string s && int.TryParse(s, out int t) && v == t;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => Binding.DoNothing;
}
