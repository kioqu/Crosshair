namespace Crosshair.Models;

public sealed record CrosshairPreset(
    string Id,
    string Name,
    string Hint,
    CrosshairShape Shape,
    double Size,
    double Thickness,
    double Gap)
{
    public void ApplyTo(CrosshairStyle style)
    {
        style.Shape = Shape;
        style.Size = Size;
        style.Thickness = Thickness;
        style.Gap = Gap;
    }
}

public static class CrosshairCatalog
{
    public static IReadOnlyList<CrosshairPreset> Presets { get; } =
    [
        new("plus", "Мини-плюс", "Маленький белый плюсик, как на референсе.", CrosshairShape.Plus, 16, 4, 0),
        new("cross-gap", "Крест с просветом", "Четыре луча с небольшим промежутком в центре.", CrosshairShape.Cross, 22, 2, 4),
        new("cross-dot", "Крест с точкой", "Крест с просветом и точкой по центру.", CrosshairShape.CrossDot, 24, 2, 4),
        new("wide-cross", "Широкий крест", "Большой крест для стрельбы на дальние дистанции.", CrosshairShape.Cross, 32, 2, 8),
        new("ring", "Кольцо", "Тонкое кольцо без центральной точки.", CrosshairShape.Ring, 18, 2, 0),
        new("ring-dot", "Кольцо с точкой", "Кольцо с точкой по центру.", CrosshairShape.RingDot, 20, 2, 0),
        new("corners", "Уголки", "Четыре уголка по краям прицела.", CrosshairShape.Corners, 26, 2, 0),
        new("dot", "Точка", "Минималистичная точка по центру экрана.", CrosshairShape.Dot, 4, 2, 0)
    ];

    public static CrosshairPreset DefaultPreset => Presets[0];

    public static CrosshairStyle CreateDefaultStyle()
    {
        var style = new CrosshairStyle();
        DefaultPreset.ApplyTo(style);
        return style;
    }

    public static CrosshairPreset Find(string? id)
    {
        return Presets.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase)) ?? DefaultPreset;
    }
}
