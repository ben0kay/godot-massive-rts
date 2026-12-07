// Loads older text maps without the retired terrain marker resource.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Godot;

namespace MassiveRts;

internal static class LevelSceneLoader
{
    private const string RemovedScript = "res://WORLD/TERRAIN/AUTHORING/TerrainTrench.cs";
    private const string RemovedUid = "uid://bqkmsu5axm274";

    internal static PackedScene Load(string path, ResourceLoader.CacheMode cacheMode = ResourceLoader.CacheMode.Reuse)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        if (path.EndsWith(".tscn", StringComparison.OrdinalIgnoreCase) && Godot.FileAccess.FileExists(path))
        {
            string text = Godot.FileAccess.GetFileAsString(path);
            if (TryStripRetiredMarkers(text, out string migrated))
                return LoadTemporaryCopy(path, migrated);
        }
        return ResourceLoader.Load<PackedScene>(path, cacheMode: cacheMode);
    }

    private static PackedScene LoadTemporaryCopy(string original, string text)
    {
        // A sibling preserves relative resource paths. Leave the original
        // untouched so an interrupted load cannot damage a user map.
        string folder = original[..(original.LastIndexOf('/') + 1)];
        string temporary = folder + ".map-migration-" + Guid.NewGuid().ToString("N") + ".tscn";
        try
        {
            using (var file = Godot.FileAccess.Open(temporary, Godot.FileAccess.ModeFlags.Write))
            {
                if (file == null)
                    throw new IOException($"Could not stage the map migration: {Godot.FileAccess.GetOpenError()}");
                file.StoreString(text);
                if (file.GetError() != Error.Ok)
                    throw new IOException($"Could not write the migrated map: {file.GetError()}");
            }
            var scene = ResourceLoader.Load<PackedScene>(temporary, cacheMode: ResourceLoader.CacheMode.IgnoreDeep);
            // Instantiation uses this path to resolve sibling level metadata.
            scene?.SetPathCache(original);
            return scene;
        }
        finally
        {
            DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(temporary));
        }
    }

    internal static bool TryStripRetiredMarkers(string text, out string migrated)
    {
        migrated = text;
        if (!text.Contains(RemovedScript, StringComparison.Ordinal) &&
            !text.Contains(RemovedUid, StringComparison.Ordinal)) return false;

        var sections = Regex.Split(text,
            @"(?m)(?=^\[(?:gd_scene|ext_resource|sub_resource|node|connection|editable)(?:\s|\]))");
        var obsoleteIds = new HashSet<string>(StringComparer.Ordinal);
        var removedPaths = new HashSet<string>(StringComparer.Ordinal);
        foreach (string section in sections)
        {
            if (!section.StartsWith("[ext_resource ", StringComparison.Ordinal)) continue;
            string header = Header(section);
            if (Attribute(header, "path") == RemovedScript || Attribute(header, "uid") == RemovedUid)
            {
                var id = Attribute(header, "id");
                if (id != null) obsoleteIds.Add(id);
            }
        }
        if (obsoleteIds.Count == 0) return false;

        foreach (string section in sections)
        {
            if (!section.StartsWith("[node ", StringComparison.Ordinal)) continue;
            var script = Regex.Match(section, "(?m)^script\\s*=\\s*ExtResource\\(\\s*\"([^\"]+)\"\\s*\\)");
            if (!script.Success || !obsoleteIds.Contains(script.Groups[1].Value)) continue;
            string header = Header(section);
            string parent = Attribute(header, "parent");
            string name = Attribute(header, "name");
            if (parent != null && name != null) removedPaths.Add(parent == "." ? name : parent + "/" + name);
        }

        migrated = string.Concat(sections.Where(Keep).Select(section =>
            section.StartsWith("[gd_scene ", StringComparison.Ordinal)
                ? Regex.Replace(section, " uid=\"[^\"]+\"", "", RegexOptions.None, TimeSpan.FromSeconds(1))
                : section));
        return true;

        bool IsRemoved(string path) => path != null && removedPaths.Any(removed =>
            path == removed || path.StartsWith(removed + "/", StringComparison.Ordinal));

        bool Keep(string section)
        {
            string header = Header(section);
            if (section.StartsWith("[ext_resource ", StringComparison.Ordinal))
                return !obsoleteIds.Contains(Attribute(header, "id") ?? "");
            if (section.StartsWith("[node ", StringComparison.Ordinal))
            {
                string parent = Attribute(header, "parent");
                if (parent == null) return true;
                string name = Attribute(header, "name");
                return !IsRemoved(parent == "." ? name : parent + "/" + name);
            }
            if (section.StartsWith("[connection ", StringComparison.Ordinal))
                return !IsRemoved(Attribute(header, "from")) && !IsRemoved(Attribute(header, "to"));
            if (section.StartsWith("[editable ", StringComparison.Ordinal))
                return !IsRemoved(Attribute(header, "path"));
            return true;
        }
    }

    private static string Header(string section)
    {
        int end = section.IndexOf('\n');
        return end < 0 ? section : section[..end];
    }

    private static string Attribute(string header, string name)
    {
        var match = Regex.Match(header, $"(?:^| ){name}=\"([^\"\r\n]*)\"");
        return match.Success ? match.Groups[1].Value : null;
    }
}
