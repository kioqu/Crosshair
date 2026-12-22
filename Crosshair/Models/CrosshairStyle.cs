using System.Globalization;
using System.Text.Json.Serialization;
using System.Windows.Media;

namespace Crosshair.Models;

public enum CrosshairShape
{
    Plus,
    Cross,
    CrossDot,
    Dot,
    Ring,
    RingDot,
    Corners
}

/// <summary>
/// Описание прицела. Все размеры хранятся в физических пикселях экрана.
/// </summary>
public sealed class CrosshairStyle
{
    public CrosshairShape Shape { get; set; } = CrosshairShape.Plus;

    public double Size { get; set; } = 16;

    public double Thickness { get; set; } = 4;

    public double Gap { get; set; }

    public string Color { get; set; } = "#FFFFFF";

    public bool Outline { get; set; } = true;

    public double Opacity { get; set; } = 1.0;

    [JsonIgnore]
    public bool SupportsThickness => Shape != CrosshairShape.Dot;

    [JsonIgnore]
    public bool SupportsGap => Shape is CrosshairShape.Cross or CrosshairShape.CrossDot;

    [JsonIgnore]
    public bool IsSmooth => Shape is CrosshairShape.Dot or CrosshairShape.Ring or CrosshairShape.RingDot or CrosshairShape.CrossDot;

    public CrosshairStyle Clone() => (CrosshairStyle)MemberwiseClone();

    public void Normalize()
    {
        Size = Math.Clamp(Math.Round(Size, 1), 4, 48);
        Thickness = Math.Clamp(Math.Round(Thickness, 1), 1, 8);
        Gap = Math.Clamp(Math.Round(Gap, 1), 0, 20);

        if (Shape == CrosshairShape.Plus)
        {
            // «Мини-плюс» — всегда цельный, без просвета.
            Gap = 0;
        }

        if (Gap > Size - 2)
        {
            Gap = Math.Max(0, Size - 2);
        }

        Opacity = Math.Clamp(Opacity, 0.2, 1.0);

        if (!ColorHelper.TryParseHex(Color, out string normalized))
        {
            normalized = "#FFFFFF";
        }

        Color = normalized;
    }
}

public static class ColorHelper
{
    public static bool TryParseHex(string? input, out string normalized)
    {
        normalized = "#FFFFFF";

        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        string text = input.Trim().TrimStart('#');

        if (text.Length == 3)
        {
            text = string.Concat(text[0], text[0], text[1], text[1], text[2], text[2]);
        }

        if (text.Length != 6 ||
            !uint.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint value))
        {
            return false;
        }

        normalized = $"#{value:X6}";
        return true;
    }

    public static Color ParseColor(string? hex)
    {
        if (!TryParseHex(hex, out string normalized))
        {
            normalized = "#FFFFFF";
        }

        uint value = uint.Parse(normalized.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return Color.FromRgb((byte)(value >> 16), (byte)(value >> 8), (byte)value);
    }

    public static Color WithOpacity(Color color, double opacity)
    {
        byte alpha = (byte)Math.Round(255 * Math.Clamp(opacity, 0, 1));
        return Color.FromArgb(alpha, color.R, color.G, color.B);
    }

    public static SolidColorBrush CreateBrush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
