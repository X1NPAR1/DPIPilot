using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using DPIPilot.Engine;

namespace DPIPilot.App.Infrastructure;

public sealed class BoolToVisibility : IValueConverter
{
    public bool Invert { get; set; }
    public object Convert(object? value, Type t, object? p, CultureInfo c)
    {
        var b = value switch { bool x => x, null => false, string s => s.Length > 0, int i => i > 0, _ => true };
        return b ^ Invert ? Visibility.Visible : Visibility.Collapsed;
    }
    public object ConvertBack(object? value, Type t, object? p, CultureInfo c) => throw new NotSupportedException();
}

public sealed class InverseBool : IValueConverter
{
    public object Convert(object? value, Type t, object? p, CultureInfo c) => value is not true;
    public object ConvertBack(object? value, Type t, object? p, CultureInfo c) => value is not true;
}

/// <summary>Durum rengi: yeşil = açık, gri = kapalı, sarı = başlatılıyor, kırmızı = hata.</summary>
public sealed class StateToBrush : IValueConverter
{
    public static readonly SolidColorBrush On = Freeze(Color.FromRgb(22, 163, 74));
    public static readonly SolidColorBrush Off = Freeze(Color.FromRgb(113, 113, 122));
    public static readonly SolidColorBrush Busy = Freeze(Color.FromRgb(234, 179, 8));
    public static readonly SolidColorBrush Error = Freeze(Color.FromRgb(220, 38, 38));

    public object Convert(object? value, Type t, object? p, CultureInfo c) => value switch
    {
        DpiState.On => On,
        DpiState.Starting or DpiState.Stopping => Busy,
        DpiState.Error => Error,
        _ => Off,
    };
    public object ConvertBack(object? value, Type t, object? p, CultureInfo c) => throw new NotSupportedException();

    private static SolidColorBrush Freeze(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
}

/// <summary>true → yeşil, false → kırmızı, null → nötr.</summary>
public sealed class OkToBrush : IValueConverter
{
    public object Convert(object? value, Type t, object? p, CultureInfo c) => value switch
    {
        true => StateToBrush.On,
        false => StateToBrush.Error,
        _ => StateToBrush.Off,
    };
    public object ConvertBack(object? value, Type t, object? p, CultureInfo c) => throw new NotSupportedException();
}

public sealed class OkToGlyph : IValueConverter
{
    public object Convert(object? value, Type t, object? p, CultureInfo c) => value switch { true => "✓", false => "✗", _ => "•" };
    public object ConvertBack(object? value, Type t, object? p, CultureInfo c) => throw new NotSupportedException();
}

public sealed class EqualsToBool : IValueConverter
{
    public object Convert(object? value, Type t, object? p, CultureInfo c) => Equals(value?.ToString(), p?.ToString());
    public object ConvertBack(object? value, Type t, object? p, CultureInfo c) =>
        value is true && p is string s && t.IsEnum ? Enum.Parse(t, s) : Binding.DoNothing;
}

/// <summary>[oran 0..1, genişlik] → oran × genişlik (çubuk grafikler için).</summary>
public sealed class ScaleConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type t, object? p, CultureInfo c) =>
        values is [double r, double w] && w > 0 ? Math.Max(0, r * w) : 0d;
    public object[] ConvertBack(object value, Type[] t, object? p, CultureInfo c) => throw new NotSupportedException();
}
