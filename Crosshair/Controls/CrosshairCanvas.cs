using System.Windows;
using System.Windows.Media;
using Crosshair.Models;

namespace Crosshair.Controls;

/// <summary>
/// Рисует прицел по описанию <see cref="CrosshairStyle"/>.
/// Размеры заданы в физических пикселях и умножаются на <see cref="PixelScale"/>.
/// </summary>
public sealed class CrosshairCanvas : FrameworkElement
{
    private CrosshairStyle? _crosshair;
    private double _pixelScale = 1.0;

    public CrosshairCanvas()
    {
        IsHitTestVisible = false;
        Focusable = false;
        SnapsToDevicePixels = false;
        UseLayoutRounding = false;
    }

    public CrosshairStyle? Crosshair
    {
        get => _crosshair;
        set
        {
            _crosshair = value;
            UpdateEdgeMode();
            InvalidateVisual();
        }
    }

    /// <summary>Сколько DIP приходится на один физический пиксель.</summary>
    public double PixelScale
    {
        get => _pixelScale;
        set
        {
            if (Math.Abs(_pixelScale - value) < 0.0001)
            {
                return;
            }

            _pixelScale = value;
            InvalidateVisual();
        }
    }

    private void UpdateEdgeMode()
    {
        RenderOptions.SetEdgeMode(this, _crosshair?.IsSmooth == true ? EdgeMode.Unspecified : EdgeMode.Aliased);
    }

    protected override void OnRender(DrawingContext dc)
    {
        CrosshairStyle? style = _crosshair;
        if (style is null || ActualWidth <= 0 || ActualHeight <= 0)
        {
            return;
        }

        double scale = Math.Max(0.05, _pixelScale);
        double originX = ActualWidth / 2.0;
        double originY = ActualHeight / 2.0;

        double size = style.Size * scale;
        double thickness = style.Thickness * scale;
        double gap = style.Gap * scale;

        Color color = ColorHelper.WithOpacity(ColorHelper.ParseColor(style.Color), style.Opacity);
        SolidColorBrush fill = ColorHelper.CreateBrush(color);

        Pen? outlinePen = null;
        if (style.Outline)
        {
            Color outlineColor = ColorHelper.WithOpacity(Color.FromRgb(0, 0, 0), 0.9 * style.Opacity);
            outlinePen = CreatePen(outlineColor, 2.0 * scale);
        }

        dc.PushTransform(new TranslateTransform(originX, originY));

        switch (style.Shape)
        {
            case CrosshairShape.Plus:
                DrawCross(dc, size, thickness, gap, fill, outlinePen, scale);
                break;

            case CrosshairShape.Cross:
                DrawCross(dc, size, thickness, gap, fill, outlinePen, scale);
                break;

            case CrosshairShape.CrossDot:
                DrawCrossDot(dc, size, thickness, gap, fill, outlinePen, scale, style.Opacity);
                break;

            case CrosshairShape.Dot:
                DrawFilledEllipse(dc, size, size, fill, outlinePen);
                break;

            case CrosshairShape.Ring:
                DrawRing(dc, size, thickness, fill, outlinePen, scale, style.Opacity, withDot: false);
                break;

            case CrosshairShape.RingDot:
                DrawRing(dc, size, thickness, fill, outlinePen, scale, style.Opacity, withDot: true);
                break;

            case CrosshairShape.Corners:
                DrawCorners(dc, size, thickness, fill, outlinePen);
                break;
        }

        dc.Pop();
    }

    private static void DrawCross(
        DrawingContext dc,
        double size,
        double thickness,
        double gap,
        Brush fill,
        Pen? outlinePen,
        double scale)
    {
        double half = size / 2.0;

        if (gap <= 0.01)
        {
            Geometry horizontal = new RectangleGeometry(new Rect(-half, -thickness / 2.0, size, thickness));
            Geometry vertical = new RectangleGeometry(new Rect(-thickness / 2.0, -half, thickness, size));
            Geometry solid = Geometry.Combine(horizontal, vertical, GeometryCombineMode.Union, null);
            solid.Freeze();
            DrawFilledGeometry(dc, solid, fill, outlinePen);
            return;
        }

        double arm = (size - gap) / 2.0;
        if (arm <= 0.01)
        {
            return;
        }

        DrawRect(dc, new Rect(-gap / 2.0 - arm, -thickness / 2.0, arm, thickness), fill, outlinePen);
        DrawRect(dc, new Rect(gap / 2.0, -thickness / 2.0, arm, thickness), fill, outlinePen);
        DrawRect(dc, new Rect(-thickness / 2.0, -gap / 2.0 - arm, thickness, arm), fill, outlinePen);
        DrawRect(dc, new Rect(-thickness / 2.0, gap / 2.0, thickness, arm), fill, outlinePen);
    }

    private static void DrawCrossDot(
        DrawingContext dc,
        double size,
        double thickness,
        double gap,
        Brush fill,
        Pen? outlinePen,
        double scale,
        double opacity)
    {
        DrawCross(dc, size, thickness, gap, fill, outlinePen, scale);

        if (gap <= 0.01)
        {
            return;
        }

        double dot = Math.Max(2.0 * scale, thickness);
        DrawFilledEllipse(dc, dot, dot, fill, outlinePen);
    }

    private static void DrawRing(
        DrawingContext dc,
        double size,
        double thickness,
        Brush fill,
        Pen? outlinePen,
        double scale,
        double opacity,
        bool withDot)
    {
        double outerRadius = size / 2.0;
        double effectiveThickness = Math.Min(thickness, size);

        // Если кольцо вырождается в диск, рисуем точку.
        if (effectiveThickness >= size - 1.5 * scale || outerRadius <= 0.01)
        {
            DrawFilledEllipse(dc, size, size, fill, outlinePen);
            return;
        }

        double ringRadius = outerRadius - effectiveThickness / 2.0;
        Color ringColor = ColorHelper.WithOpacity(GetColor(fill), opacity);
        Pen ringPen = CreatePen(ringColor, effectiveThickness);

        if (outlinePen is not null)
        {
            Pen outlineRingPen = CreatePen(outlinePen.Brush, effectiveThickness + outlinePen.Thickness);
            dc.DrawEllipse(null, outlineRingPen, new Point(0, 0), ringRadius, ringRadius);
        }

        dc.DrawEllipse(null, ringPen, new Point(0, 0), ringRadius, ringRadius);

        if (!withDot)
        {
            return;
        }

        double innerDiameter = size - 2.0 * effectiveThickness;
        if (innerDiameter <= 2.0 * scale)
        {
            return;
        }

        double dot = Math.Min(Math.Max(2.0 * scale, effectiveThickness), innerDiameter - 2.0 * scale);
        if (dot < 1.2 * scale)
        {
            return;
        }

        double dotRadius = dot / 2.0;
        if (outlinePen is not null)
        {
            // Контур точки выступает наружу, не уменьшая её заметность.
            double dotOutline = Math.Min(scale, dot * 0.3);
            Pen dotPen = CreatePen(outlinePen.Brush, 2.0 * dotOutline);
            dc.DrawEllipse(null, dotPen, new Point(0, 0), dotRadius, dotRadius);
        }

        dc.DrawEllipse(fill, null, new Point(0, 0), dotRadius, dotRadius);
    }

    private static void DrawCorners(
        DrawingContext dc,
        double size,
        double thickness,
        Brush fill,
        Pen? outlinePen)
    {
        double half = size / 2.0;
        double t = Math.Min(thickness, size);
        double arm = Math.Min(half, Math.Max(t, size * 0.30));

        // Верхний левый
        DrawCorner(dc,
            new Rect(-half, -half, arm, t),
            new Rect(-half, -half, t, arm),
            fill, outlinePen);

        // Верхний правый
        DrawCorner(dc,
            new Rect(half - arm, -half, arm, t),
            new Rect(half - t, -half, t, arm),
            fill, outlinePen);

        // Нижний левый
        DrawCorner(dc,
            new Rect(-half, half - t, arm, t),
            new Rect(-half, half - arm, t, arm),
            fill, outlinePen);

        // Нижний правый
        DrawCorner(dc,
            new Rect(half - arm, half - t, arm, t),
            new Rect(half - t, half - arm, t, arm),
            fill, outlinePen);
    }

    private static void DrawCorner(DrawingContext dc, Rect horizontal, Rect vertical, Brush fill, Pen? outlinePen)
    {
        Geometry geometry = Geometry.Combine(
            new RectangleGeometry(horizontal),
            new RectangleGeometry(vertical),
            GeometryCombineMode.Union,
            null);
        geometry.Freeze();
        DrawFilledGeometry(dc, geometry, fill, outlinePen);
    }

    private static void DrawFilledGeometry(DrawingContext dc, Geometry geometry, Brush fill, Pen? outlinePen)
    {
        // Сначала контур, затем заливка поверх него: так обводка остаётся только снаружи
        // и не «съедает» тонкие лучи прицела.
        if (outlinePen is not null)
        {
            dc.DrawGeometry(null, outlinePen, geometry);
        }

        dc.DrawGeometry(fill, null, geometry);
    }

    private static void DrawFilledEllipse(DrawingContext dc, double width, double height, Brush fill, Pen? outlinePen)
    {
        double radiusX = width / 2.0;
        double radiusY = height / 2.0;

        if (outlinePen is not null)
        {
            // Контур рисуется первым и выступает наружу ровно на свою толщину,
            // а заливка полностью закрывает его внутреннюю половину.
            dc.DrawEllipse(null, outlinePen, new Point(0, 0), radiusX, radiusY);
        }

        dc.DrawEllipse(fill, null, new Point(0, 0), radiusX, radiusY);
    }

    private static void DrawRect(DrawingContext dc, Rect rect, Brush fill, Pen? outlinePen)
    {
        var geometry = new RectangleGeometry(rect);
        geometry.Freeze();
        DrawFilledGeometry(dc, geometry, fill, outlinePen);
    }

    private static Color GetColor(Brush brush)
    {
        return brush is SolidColorBrush solid ? solid.Color : Colors.White;
    }

    private static Pen CreatePen(Color color, double thickness)
    {
        return CreatePen(ColorHelper.CreateBrush(color), thickness);
    }

    private static Pen CreatePen(Brush brush, double thickness)
    {
        var pen = new Pen(brush, thickness);
        pen.Freeze();
        return pen;
    }
}
