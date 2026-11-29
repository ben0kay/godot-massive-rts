// Defines the authored continent, its shared borders and stable battlefield references.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace MassiveRts;

internal enum ConquestFaction { Neutral, Blue, Red }
internal enum ConquestBiome { Plains, Woodland, Wetlands, Highlands, Volcanic }

internal sealed class ConquestTerritory
{
    public string Id { get; }
    public string Name { get; }
    public ConquestBiome Biome { get; }
    public ConquestFaction InitialOwner { get; }
    public int BattlefieldSeed { get; }
    public IReadOnlyList<string> Neighbors { get; }
    public IReadOnlyList<Vector2> Outline { get; }
    public Vector2 Center { get; }

    public ConquestTerritory(string id, string name, ConquestBiome biome, ConquestFaction owner,
        int seed, string neighbors, Vector2[] outline)
    {
        Id = id;
        Name = name;
        Biome = biome;
        InitialOwner = owner;
        BattlefieldSeed = seed;
        Neighbors = Array.AsReadOnly(neighbors.Split(' '));
        Outline = Array.AsReadOnly(outline);
        Center = (outline[0] + outline[2] + outline[4] + outline[6]) / 4;
    }
}

internal static class ConquestWorld
{
    public const string Id = "vesper";
    public const int Revision = 1;
    public static readonly Vector2 Size = new(1080, 670);
    public static IReadOnlyDictionary<string, ConquestTerritory> Territories { get; } = Build();

    // =========================================================
    // A shared vertex lattice gives every land border exactly the same outline on both sides.
    private static IReadOnlyDictionary<string, ConquestTerritory> Build()
    {
        Vector2[] vertices =
        {
            new(202, 143), new(355, 52), new(544, 94), new(754, 34), new(870, 118),
            new(105, 282), new(334, 243), new(527, 208), new(735, 248), new(972, 223),
            new(66, 441), new(314, 441), new(561, 424), new(774, 394), new(1027, 410),
            new(185, 545), new(380, 617), new(565, 561), new(800, 636), new(920, 542)
        };
        var territories = new Dictionary<string, ConquestTerritory>(StringComparer.Ordinal);
        void Add(int cell, string id, string name, ConquestBiome biome, int seed,
            string neighbors, ConquestFaction owner = ConquestFaction.Neutral)
        {
            int corner = cell + cell / 4;
            int[] corners = { corner, corner + 1, corner + 6, corner + 5 };
            var outline = new Vector2[8];
            for (int i = 0; i < corners.Length; i++)
            {
                int a = Math.Min(corners[i], corners[(i + 1) % 4]);
                int b = Math.Max(corners[i], corners[(i + 1) % 4]);
                Vector2 edge = vertices[b] - vertices[a];
                float bend = ((a * 23 + b * 11) % 37) - 18;
                outline[i * 2] = vertices[corners[i]];
                outline[i * 2 + 1] = vertices[a] + edge * .48f + edge.Normalized().Orthogonal() * bend;
            }
            territories.Add(id, new(id, name, biome, owner, seed, neighbors, outline));
        }

        Add(0, "ash", "Ash Coast", ConquestBiome.Volcanic, 37571, "caldera pine");
        Add(1, "caldera", "Ember Caldera", ConquestBiome.Volcanic, 12703, "ash basalt pass");
        Add(2, "basalt", "Basalt Crown", ConquestBiome.Volcanic, 71913, "caldera cinder basin");
        Add(3, "cinder", "Cinder Reach", ConquestBiome.Highlands, 23117, "basalt iron", ConquestFaction.Red);
        Add(4, "pine", "Pine March", ConquestBiome.Woodland, 30761, "ash pass haven");
        Add(5, "pass", "Grey Pass", ConquestBiome.Highlands, 46181, "caldera pine basin reed");
        Add(6, "basin", "Copper Basin", ConquestBiome.Plains, 15881, "basalt pass iron steppe");
        Add(7, "iron", "Iron Gate", ConquestBiome.Highlands, 56921, "cinder basin salt", ConquestFaction.Red);
        Add(8, "haven", "Westhaven", ConquestBiome.Woodland, 42071, "pine reed", ConquestFaction.Blue);
        Add(9, "reed", "Reed Delta", ConquestBiome.Wetlands, 83737, "pass haven steppe");
        Add(10, "steppe", "South Steppe", ConquestBiome.Plains, 68879, "basin reed salt");
        Add(11, "salt", "Salt Flats", ConquestBiome.Plains, 32801, "iron steppe", ConquestFaction.Red);

        var visited = new HashSet<string>();
        var remaining = new Queue<string>();
        remaining.Enqueue("haven");
        while (remaining.TryDequeue(out string id))
        {
            if (!visited.Add(id)) continue;
            var neighbors = territories[id].Neighbors;
            if (neighbors.Distinct().Count() != neighbors.Count)
                throw new InvalidOperationException($"Duplicate neighbor in {id}.");
            foreach (string neighbor in neighbors)
            {
                if (neighbor == id || !territories.TryGetValue(neighbor, out var other) || !other.Neighbors.Contains(id))
                    throw new InvalidOperationException($"Invalid Conquest border from {id} to {neighbor}.");
                remaining.Enqueue(neighbor);
            }
        }
        if (visited.Count != territories.Count) throw new InvalidOperationException("The Conquest map is disconnected.");
        return new System.Collections.ObjectModel.ReadOnlyDictionary<string, ConquestTerritory>(territories);
    }
}
