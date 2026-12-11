using System.Globalization;
using EssApp.Models;

namespace EssApp.Converters;

public class InvertedBoolConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is bool b ? !b : value;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is bool b ? !b : value;
}

/// <summary>
/// Menyembunyikan nominal gaji. Sebagai IValueConverter selalu menampilkan masker;
/// sebagai IMultiValueConverter (nilai, bool tampilkan) menampilkan nominal hanya bila diizinkan.
/// ConverterParameter opsional dipakai sebagai awalan (mis. "-" untuk potongan).
/// </summary>
public class MaskedAmountConverter : IValueConverter, IMultiValueConverter
{
    private static string Mask(CultureInfo culture) => $"{culture.NumberFormat.CurrencySymbol} ••••••";

    private static string Format(object? value, object? parameter, CultureInfo culture) =>
        value is decimal d ? $"{parameter}{d.ToString("C0", culture)}" : Mask(culture);

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => Mask(culture);

    public object? Convert(object[] values, Type targetType, object? parameter, CultureInfo culture) =>
        values.Length > 1 && values[1] is true ? Format(values[0], parameter, culture) : Mask(culture);

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();

    public object[] ConvertBack(object? value, Type[] targetTypes, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>
/// Warna badge status (LeaveStatus maupun ClaimStatus).
/// IsBackground=true menghasilkan warna latar yang lebih terang.
/// </summary>
public class LeaveStatusToColorConverter : IValueConverter
{
    public bool IsBackground { get; set; }

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var key = value switch
        {
            LeaveStatus s => s.ToString(),
            ClaimStatus c => c.ToString(),
            _ => string.Empty
        };

        var (fg, bg) = key switch
        {
            "Pending" => ("#B45309", "#FEF3C7"),
            "Approved" => ("#15803D", "#DCFCE7"),
            "Paid" => ("#1D4ED8", "#DBEAFE"),
            "Rejected" => ("#B91C1C", "#FEE2E2"),
            _ => ("#4B5563", "#F3F4F6")
        };
        return Color.FromArgb(IsBackground ? bg : fg);
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
