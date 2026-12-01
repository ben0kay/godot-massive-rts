// Holds compact, temporary procedural habitat samples; never saved or attached to battle scenes.
using System;
using Godot;

namespace MassiveRts;

internal readonly record struct HabitatCell(HabitatTags Tags, float ForestBoundaryDistance,
    float WaterDistance, float RockDistance, float Elevation, float SlopeDegrees);

internal sealed class HabitatMap
{
    private readonly HabitatCell[] cells;
    private readonly int edge, width;
    private readonly float minHeight, maxHeight;
    private static readonly Color Open = new("#a1ab72"), Interior = new("#42683e"),
        Edge = new("#83a64e"), WaterEdge = new("#65a9a6"), Rock = new("#92918a"),
        Marsh = new("#8a8351"), Steep = new("#b77c55");
    private static readonly Color Flat = new("#688c67"), Gentle = new("#d0b66b"),
        Low = new("#345b83"), High = new("#e9d8a5");
    private static readonly Color Inactive = new("#39434a");

    internal HabitatMap(int edge, HabitatCell[] cells, float minHeight, float maxHeight)
    {
        this.edge = edge;
        width = edge * 2;
        this.cells = cells;
        this.minHeight = minHeight;
        this.maxHeight = maxHeight;
    }

    // =========================================================
    internal bool TryGet(Vector2I cell, out HabitatCell sample)
    {
        if (cell.X < -edge || cell.X >= edge || cell.Y < -edge || cell.Y >= edge)
        {
            sample = default;
            return false;
        }
        sample = cells[(cell.Y + edge) * width + cell.X + edge];
        return true;
    }

    // =========================================================
    // The overview intentionally chooses a dominant diagnostic colour; the sample
    // itself retains every overlapping tag for scatter and isolated views.
    internal Color PreviewColor(HabitatCell sample, HabitatPreview mode)
    {
        if (mode == HabitatPreview.Elevation)
        {
            float range = maxHeight - minHeight;
            return Low.Lerp(High, range > .001f ? Mathf.Clamp((sample.Elevation - minHeight) / range, 0f, 1f) : .5f);
        }
        var tags = sample.Tags;
        bool Has(HabitatTags flag) => (tags & flag) != 0;
        if (mode == HabitatPreview.Slope)
            return Has(HabitatTags.SteepSlope) ? Steep : Has(HabitatTags.GentleSlope) ? Gentle : Flat;
        var focus = Focus(mode);
        if (focus.Tag != HabitatTags.None) return Has(focus.Tag) ? focus.Color : Inactive;
        if (Has(HabitatTags.WaterEdge)) return WaterEdge;
        if (Has(HabitatTags.Marshland)) return Marsh;
        if (Has(HabitatTags.WoodlandEdge)) return Edge;
        if (Has(HabitatTags.WoodlandInterior)) return Interior;
        if (Has(HabitatTags.RockyGround)) return Rock;
        if (Has(HabitatTags.SteepSlope)) return Steep;
        return Open;
    }

    // =========================================================
    private static (HabitatTags Tag, string Name, Color Color) Focus(HabitatPreview mode) => mode switch
    {
        HabitatPreview.WoodlandInterior => (HabitatTags.WoodlandInterior, "Woodland interior", Interior),
        HabitatPreview.WoodlandEdge => (HabitatTags.WoodlandEdge, "Woodland edge", Edge),
        HabitatPreview.WaterEdge => (HabitatTags.WaterEdge, "Water edge", WaterEdge),
        HabitatPreview.RockyGround => (HabitatTags.RockyGround, "Near rock", Rock),
        HabitatPreview.OpenGround => (HabitatTags.OpenGround, "Open ground", Open),
        HabitatPreview.Marshland => (HabitatTags.Marshland, "Marsh", Marsh),
        _ => (HabitatTags.None, "", Inactive)
    };

    // =========================================================
    internal static (string Name, Color Color)[] Legend(HabitatPreview mode) => mode switch
    {
        HabitatPreview.Overview => new[] { ("Water edge", WaterEdge), ("Marsh", Marsh),
            ("Woodland edge", Edge), ("Woodland interior", Interior), ("Near rock", Rock),
            ("Steep slope", Steep), ("Open / other ground", Open) },
        HabitatPreview.Slope => new[] { ("Flat", Flat), ("Gentle", Gentle), ("Steep", Steep) },
        HabitatPreview.Elevation => new[] { ("Low elevation", Low), ("High elevation", High) },
        HabitatPreview.None => Array.Empty<(string, Color)>(),
        _ => FocusLegend(mode)
    };

    private static (string Name, Color Color)[] FocusLegend(HabitatPreview mode)
    {
        var focus = Focus(mode);
        return focus.Tag == HabitatTags.None ? Array.Empty<(string, Color)>() :
            new[] { (focus.Name, focus.Color), ("Other terrain", Inactive) };
    }
}
