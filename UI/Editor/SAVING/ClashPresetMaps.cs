// Persists versioned, local Test Clash scenarios through Godot's authored scene and deployment formats.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;

namespace MassiveRts;

internal readonly record struct ClashPresetPoint(float X, float Y, float Z)
{
    internal ClashPresetPoint(Vector3 point) : this(point.X, point.Y, point.Z) { }
    internal ClashPresetPoint(Vector2 point) : this(point.X, 0f, point.Y) { }
    internal Vector3 Vector => new(X, Y, Z);
    internal Vector2 Xz => new(X, Z);
}

internal static class ClashPresetMaps
{
    internal const string CampaignId = "SkirmishClash";
    private const string Root = "user://preset_maps";
    private const int Version = 1;

    internal sealed record Entry(int Version, string Id, string Name, string Description, DateTimeOffset SavedAt,
        float MapSize, int Blue, int Red);
    internal sealed record Reserve(string UnitId, int Count);
    internal sealed record Aircraft(string UnitId, ClashPresetPoint[] Starts);
    internal sealed record Setup(int Seed, Reserve[] Reserves, float ReserveSeconds, Aircraft[] Aircraft,
        bool BombOrderEdited, ClashPresetPoint? BombTarget, DeploymentOrderOverlay.PresetOrder[] Orders,
        IsometricCamera.PresetView Camera, Environment Environment);
    internal sealed record Environment(float Darkness, float DayStrength, float DayFill, float NightFill, float MoonScale,
        float LightDirection, bool DarknessDetection, BattlefieldWeather.PresetWeather Weather);
    internal sealed record Loaded(PackedScene Scene, CommandSandbox Map, Setup Setup, string DeploymentPath);

    // =========================================================
    internal static Entry[] List(out int unreadable)
    {
        unreadable = 0;
        if (!Directory.Exists(Disk(Root))) return Array.Empty<Entry>();
        var entries = new List<Entry>();
        foreach (string directory in Directory.EnumerateDirectories(Disk(Root)))
        {
            string id = Path.GetFileName(directory);
            if (!Guid.TryParseExact(id, "N", out _)) continue;
            try { entries.Add(ReadEntry(id)); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
            {
                unreadable++;
            }
        }
        return entries.OrderByDescending(entry => entry.SavedAt).ToArray();
    }

    // =========================================================
    internal static void Save(string name, string description, PackedScene scene, LevelDefinition level,
        DeploymentPainter painter, Setup setup, int blue, int red)
    {
        name = ValidateName(name);
        description = description.Trim();
        if (description.Length > 500) throw new IOException("Use a description of 500 characters or fewer.");
        using var writer = LockWrites();
        RequireUnusedName(name);
        string id = Guid.NewGuid().ToString("N");
        string stage = $"{Root}/.pending-{id}";
        Directory.CreateDirectory(Disk(stage));
        try
        {
            var metadata = (LevelDefinition)level.Duplicate();
            metadata.Id = id;
            metadata.ScenePath = "";
            metadata.MissionDialoguePath = "";
            SaveBattlefield(scene, stage + "/battlefield.tscn");
            Check(ResourceSaver.Save(metadata, stage + "/level.tres"), "save the level settings");
            string deploymentPath = stage + "/blue.json";
            string result = painter.Save(deploymentPath, null);
            string reopened = painter.ReadDeployment(deploymentPath, out var roundTrip, out _);
            if (roundTrip == null || !roundTrip.Placements.SequenceEqual(painter.Layout.Placements))
                throw new IOException($"Could not verify the Blue deployment. {result} {reopened}");
            WriteJson(stage + "/setup.json", setup);
            WriteJson(stage + "/manifest.json", new Entry(Version, id, name, description, DateTimeOffset.UtcNow,
                level.MapSize, blue, red));
            VerifyDetachedScene(stage + "/battlefield.tscn");
            var verified = ReadMap(stage, id, name, level.MapSize);
            verified.Map.Free();
            Directory.Move(Disk(stage), Disk(Folder(id)));
        }
        finally
        {
            if (Directory.Exists(Disk(stage))) Directory.Delete(Disk(stage), recursive: true);
        }
    }

    // =========================================================
    internal static Loaded Open(string id)
    {
        var entry = ReadEntry(id);
        return ReadMap(Folder(id), id, entry.Name, entry.MapSize);
    }

    internal static void Rename(string id, string name)
    {
        name = ValidateName(name);
        using var writer = LockWrites();
        var entry = ReadEntry(id);
        RequireUnusedName(name, id);
        string manifest = Folder(id) + "/manifest.json";
        string stage = manifest + ".pending";
        WriteJson(stage, entry with { Name = name });
        File.Move(Disk(stage), Disk(manifest), overwrite: true);
    }

    internal static void Delete(string id)
    {
        using var writer = LockWrites();
        string folder = Folder(id);
        string removed = $"{Root}/.deleted-{id}";
        Directory.Move(Disk(folder), Disk(removed));
        Directory.Delete(Disk(removed), recursive: true);
    }

    // =========================================================
    private static Loaded ReadMap(string folder, string id, string name, float mapSize)
    {
        var setup = ReadJson<Setup>(folder + "/setup.json");
        if (setup.Seed < 0 || setup.Reserves == null || setup.Aircraft == null || setup.Orders == null ||
            setup.Environment?.Weather == null || setup.Camera?.Valid != true || !float.IsFinite(setup.ReserveSeconds) ||
            setup.ReserveSeconds is < 0f or > 299f)
            throw new IOException("The preset has invalid starting settings.");
        string deployment = folder + "/blue.json";
        if (!File.Exists(Disk(deployment))) throw new IOException("The preset is missing its Blue deployment.");
        var level = ResourceLoader.Load<LevelDefinition>(folder + "/level.tres", cacheMode: ResourceLoader.CacheMode.IgnoreDeep);
        var scene = ResourceLoader.Load<PackedScene>(folder + "/battlefield.tscn", cacheMode: ResourceLoader.CacheMode.IgnoreDeep);
        if (level?.Id != id || level.MapSize != mapSize || scene?.CanInstantiate() != true)
            throw new IOException("The preset is missing valid battlefield or level settings.");
        var node = scene.Instantiate();
        try
        {
            if (node is not CommandSandbox map ||
                map.AutoBattlerRules?.Objective != AutoBattlerRules.ObjectiveType.EliminateEnemy)
                throw new IOException("The saved battlefield is not a Test Clash map.");
            ValidateUnitIds(map, setup);
            level.DisplayName = name;
            map.LevelSettings = level;
            return new(scene, map, setup, deployment);
        }
        catch
        {
            node?.Free();
            throw;
        }
    }

    private static void ValidateUnitIds(CommandSandbox map, Setup setup)
    {
        var roster = GD.Load<UnitCatalog>(BenchmarkArena.UnitCatalogPath).ReadRoster();
        var ground = roster.Ground.Where(unit => unit != null).Select(unit => unit.Id).ToHashSet();
        var air = roster.Air.Select(unit => unit.Id).ToHashSet();
        var formations = map.GetNodeOrNull<Node3D>("StartingUnits")?.GetChildren().OfType<CommandUnitPlacement>()
            ?? Enumerable.Empty<CommandUnitPlacement>();
        foreach (var group in formations.Concat(RedReserveFormation.Groups(map)))
            RequireUnit(ground, group.Unit?.Id);
        var rules = map.AutoBattlerRules;
        if (rules.RedReserveCount > 0 && !RedReserveFormation.Groups(map).Any()) RequireUnit(ground, rules.RedReserveUnitId);
        foreach (var reserve in setup.Reserves)
            RequireUnit(ground, reserve?.UnitId);
        foreach (string id in rules.BlueAircraftStarts.Keys.Concat(rules.RedAircraftStarts.Keys))
            RequireUnit(air, id);
        if ((!rules.BlueAircraftStarts.ContainsKey(AutoBattlerRules.LegacyVWingId) &&
             (rules.BlueVWings > 0 || rules.BlueVWingStarts.Length > 0)) ||
            (!rules.RedAircraftStarts.ContainsKey(AutoBattlerRules.LegacyVWingId) &&
             (rules.RedVWings > 0 || rules.RedVWingStarts.Length > 0)))
            RequireUnit(air, AutoBattlerRules.LegacyVWingId);
        foreach (var flight in setup.Aircraft)
            RequireUnit(air, flight?.UnitId);

        static void RequireUnit(HashSet<string> ids, string id)
        {
            if (string.IsNullOrWhiteSpace(id) || !ids.Contains(id))
                throw new IOException($"The preset uses unavailable unit ID '{id ?? "(missing)"}'.");
        }
    }

    // =========================================================
    private static void SaveBattlefield(PackedScene scene, string path)
    {
        // Take an authored-only copy so map-local exported resources can be embedded even
        // when the source level stored them externally. Catalogue and visual assets stay shared.
        var node = scene.Instantiate();
        try
        {
            if (node is not CommandSandbox map)
                throw new IOException("Could not instantiate the authored Test Clash battlefield.");
            map.SceneFilePath = "";
            map.LevelSettings = null;
            if (map.GetNodeOrNull<MeshInstance3D>("Ground") is { } ground)
            {
                ground.SetInstanceShaderParameter("terrain_replaces_ground", default);
                ground.MaterialOverride = null;
            }
            map.AutoBattlerRules = Detach(map.AutoBattlerRules);
            map.TerrainLayers = Detach(map.TerrainLayers);
            if (map.GetNodeOrNull<WorldPaint>("WorldPaint") is { } paint) paint.Data = Detach(paint.Data);
            var snapshot = new PackedScene();
            Check(snapshot.Pack(map), "pack the authored battlefield");
            Check(ResourceSaver.Save(snapshot, path), "save the battlefield");
        }
        finally { node?.Free(); }

        static T Detach<T>(T resource) where T : Resource =>
            resource != null && !string.IsNullOrEmpty(resource.ResourcePath) ? (T)resource.Duplicate() : resource;
    }

    private static void VerifyDetachedScene(string path)
    {
        // Shared scripts, unit definitions and production assets remain external.
        foreach (string dependency in ResourceLoader.GetDependencies(path))
        {
            string resource = dependency.Split("::", StringSplitOptions.None)[^1];
            if (resource.StartsWith("res://LEVELS/", StringComparison.Ordinal) &&
                (resource.EndsWith(".tscn", StringComparison.OrdinalIgnoreCase) ||
                 resource.EndsWith(".tres", StringComparison.OrdinalIgnoreCase)))
                throw new IOException($"The battlefield still references an authored level resource: {resource}");
        }
    }

    private static Entry ReadEntry(string id)
    {
        var entry = ReadJson<Entry>(Folder(id) + "/manifest.json");
        if (entry.Version != Version || entry.Id != id || string.IsNullOrWhiteSpace(entry.Name) ||
            entry.Description == null || entry.MapSize is < 64f or > LevelDefinition.DefaultMapSize ||
            entry.Blue < 0 || entry.Red < 0)
            throw new IOException("The preset manifest is invalid or uses an unsupported version.");
        return entry;
    }

    private static T ReadJson<T>(string path) where T : class =>
        JsonSerializer.Deserialize<T>(File.ReadAllText(Disk(path))) ?? throw new IOException($"Missing data in {path}.");
    private static void WriteJson<T>(string path, T value) => File.WriteAllText(Disk(path), JsonSerializer.Serialize(value));
    private static string Disk(string path) => ProjectSettings.GlobalizePath(path);
    private static string Folder(string id) => Guid.TryParseExact(id, "N", out _) ? $"{Root}/{id}" :
        throw new IOException("Invalid preset identifier.");

    private static FileStream LockWrites()
    {
        Directory.CreateDirectory(Disk(Root));
        return File.Open(Disk(Root + "/.write.lock"), FileMode.OpenOrCreate, System.IO.FileAccess.ReadWrite, FileShare.None);
    }

    private static string ValidateName(string name)
    {
        name = name.Trim();
        if (name.Length is < 1 or > 80 || name.Any(char.IsControl))
            throw new IOException("Enter a preset name between 1 and 80 characters.");
        return name;
    }

    private static void RequireUnusedName(string name, string except = null)
    {
        if (List(out _).Any(entry => entry.Id != except && string.Equals(entry.Name, name, StringComparison.OrdinalIgnoreCase)))
            throw new IOException("A preset already uses that name. Choose a different name.");
    }

    private static void Check(Error error, string action)
    {
        if (error != Error.Ok) throw new IOException($"Could not {action} ({error}).");
    }
}
