// One bounded, deterministic map mask. No runtime noise, extra surfaces or soldier queries.
using System;
using Godot;

namespace MassiveRts;

internal readonly record struct TerrainLayerSettings(string Id, Vector4 Parameters, float OpacityVariation)
{
    internal float Coverage => Parameters.X;
    internal float Size => Parameters.Y;
    internal float Blend => Parameters.Z;
    internal float Opacity => Parameters.W;
    private static float Clamp(float value) => float.IsFinite(value) ? Mathf.Clamp(value, 0f, 1f) : 0f;
    internal static TerrainLayerSettings Create(string id, Vector4 values, float variation) =>
        new(id ?? "", new Vector4(Clamp(values.X), Clamp(values.Y), Clamp(values.Z), Clamp(values.W)), Clamp(variation));

    internal TerrainLayerSettings Resolve(TerrainDefinition baseTerrain, TerrainLayerSlots slot, ClimateTags tags)
    {
        var entry = TerrainCatalog.Find(Id);
        return entry == null || !entry.Supports(slot) || !entry.SupportsClimate(tags) ||
            entry.Family != baseTerrain.Family || baseTerrain.Family != TerrainSurfaceFamily.NaturalEarth ||
            baseTerrain.Snowy || entry.Snowy || Coverage <= 0f
            ? default : this;
    }
}

internal readonly record struct TerrainComposition(int Seed, TerrainLayerSettings Layer1, TerrainLayerSettings Layer2)
{
    internal bool Active => !string.IsNullOrEmpty(Layer1.Id) || !string.IsNullOrEmpty(Layer2.Id);

    internal TerrainComposition Resolve(TerrainDefinition baseTerrain, ClimateTags tags) =>
        new(Seed, Layer1.Resolve(baseTerrain, TerrainLayerSlots.Layer1, tags),
            Layer2.Resolve(baseTerrain, TerrainLayerSlots.Layer2, tags));
}

internal sealed class TerrainLayerMask
{
    internal const int Resolution = 256;
    // RG: visual weights including opacity; BA: raw region membership before opacity.
    private readonly byte[] pixels = new byte[Resolution * Resolution * 4];
    internal TerrainComposition Composition { get; }
    private readonly Color? preview1, preview2;

    internal TerrainLayerMask(TerrainComposition composition)
    {
        Composition = composition;
        var first = TerrainCatalog.Find(composition.Layer1.Id);
        var second = TerrainCatalog.Find(composition.Layer2.Id);
        if (first != null) preview1 = TerrainCatalog.BlendPalette(first).Preview;
        if (second != null) preview2 = TerrainCatalog.BlendPalette(second).Preview;
        Build(composition.Layer1, unchecked((uint)composition.Seed ^ 0x2c9277b5u), 0);
        Build(composition.Layer2, unchecked((uint)composition.Seed ^ 0x9e3779b9u), 1);
    }

    private void Build(TerrainLayerSettings layer, uint seed, int channel)
    {
        if (string.IsNullOrEmpty(layer.Id)) return;
        var field = new float[Resolution * Resolution];
        float scale = Mathf.Lerp(19f, 2.5f, layer.Size);
        for (int z = 0; z < Resolution; z++)
        for (int x = 0; x < Resolution; x++)
        {
            float u = (x + .5f) / Resolution * scale, v = (z + .5f) / Resolution * scale;
            // Two independent warp axes bend the broad regions. Octaves add
            // asymmetric fingers, breaks and ragged coast-like boundaries.
            float wx = u + (Noise(u * .74f + 31f, v * .74f, seed ^ 0x73a9u) - .5f) * 1.65f;
            float wz = v + (Noise(u * .74f, v * .74f + 17f, seed ^ 0x82cbu) - .5f) * 1.65f;
            field[z * Resolution + x] = Noise(wx, wz, seed) * .68f +
                Noise(wx * 2.13f + 13f, wz * 2.13f, seed ^ 0x6abdu) * .23f +
                Noise(wx * 4.37f, wz * 4.37f + 7f, seed ^ 0x14cbu) * .09f;
        }
        var ranked = (float[])field.Clone();
        Array.Sort(ranked);
        int index = Mathf.Clamp((int)((1f - layer.Coverage) * (ranked.Length - 1)), 0, ranked.Length - 1);
        float cutoff = ranked[index], edge = Mathf.Lerp(.002f, .12f, layer.Blend);
        for (int z = 0; z < Resolution; z++)
        for (int x = 0; x < Resolution; x++)
        {
            int i = z * Resolution + x;
            float coverage = layer.Coverage >= 1f ? 1f : Mathf.SmoothStep(cutoff - edge, cutoff + edge, field[i]);
            // Smoothly varying regional intensity, independent of the shape field.
            float strengthNoise = Noise((x + .5f) / Resolution * scale * .78f + 29f,
                (z + .5f) / Resolution * scale * .78f + 47f, seed ^ 0xd1b54a35u);
            float strength = Mathf.Clamp(layer.Opacity * (1f + (strengthNoise * 2f - 1f) * layer.OpacityVariation), 0f, 1f);
            pixels[i * 4 + channel] = Quantize(coverage * strength);
            pixels[i * 4 + channel + 2] = Quantize(coverage);
        }
    }

    private static byte Quantize(float value) => (byte)Mathf.Clamp(Mathf.RoundToInt(value * 255f), 0, 255);

    private static float Noise(float x, float y, uint seed)
    {
        int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
        float fx = x - ix, fy = y - iy;
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);
        return Mathf.Lerp(Mathf.Lerp(Hash(ix, iy, seed), Hash(ix + 1, iy, seed), fx),
            Mathf.Lerp(Hash(ix, iy + 1, seed), Hash(ix + 1, iy + 1, seed), fx), fy);
    }

    private static float Hash(int x, int y, uint seed)
    {
        unchecked
        {
            uint h = seed ^ ((uint)x * 0x85ebca6bu) ^ ((uint)y * 0xc2b2ae35u);
            h ^= h >> 16; h *= 0x7feb352du; h ^= h >> 15; h *= 0x846ca68bu; h ^= h >> 16;
            return (h >> 8) * (1f / 16777215f);
        }
    }

    internal ImageTexture CreateTexture()
    {
        using var image = Image.CreateFromData(Resolution, Resolution, false, Image.Format.Rgba8, pixels);
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    // Same normalized XZ coordinates as the ground shader, clamped at map edges.
    // Z and W provide raw region membership for future generation-time scenery.
    internal Vector4 Sample(Vector2 point, float mapSize)
    {
        float x = Mathf.Clamp((point.X / mapSize + .5f) * Resolution - .5f, 0, Resolution - 1);
        float z = Mathf.Clamp((point.Y / mapSize + .5f) * Resolution - .5f, 0, Resolution - 1);
        int ix = (int)x, iz = (int)z, nx = Math.Min(ix + 1, Resolution - 1), nz = Math.Min(iz + 1, Resolution - 1);
        Vector4 Read(int px, int pz)
        {
            int i = (pz * Resolution + px) * 4;
            return new Vector4(pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3]) / 255f;
        }
        return Read(ix, iz).Lerp(Read(nx, iz), x - ix).Lerp(Read(ix, nz).Lerp(Read(nx, nz), x - ix), z - iz);
    }

    internal Color PreviewColor(Vector2 point, float mapSize, Color baseColor)
    {
        var weights = Sample(point, mapSize);
        if (preview1 is Color first) baseColor = baseColor.Lerp(first, weights.X);
        if (preview2 is Color second) baseColor = baseColor.Lerp(second, weights.Y);
        return baseColor;
    }
}
