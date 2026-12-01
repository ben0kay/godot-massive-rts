// Retains pass-through unit wrecks in independently bounded, per-type visual batches.
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

internal sealed class CosmeticWrecks
{
    private const int Capacity = 1024;
    private const float SettleSeconds = .24f;
    private const float SinkSeconds = 2f;
    private readonly Node3D parent;
    private readonly RuntimeUnitCatalog catalog;
    private readonly Batch[] batches;
    private readonly LinkedList<Wreck> active = new();
    private readonly Stack<LinkedListNode<Wreck>> free = new(Capacity);
    private uint sequence;

    private record struct Wreck(byte Type, int Slot, Vector3 Ground, float Height, float Burial,
        float Lifetime, float Yaw, float Tilt, float Age = 0);

    private sealed class Batch
    {
        internal MultiMesh Mesh, Shadows;
        internal UnitLodMeshes.WreckBatch Lod;
        internal Vector2 ShadowRadius;
        internal readonly List<LinkedListNode<Wreck>> Slots = new();
    }

    internal CosmeticWrecks(Node3D parent, RuntimeUnitCatalog catalog)
    {
        this.parent = parent;
        this.catalog = catalog;
        batches = new Batch[catalog.Count];
        for (int i = 0; i < Capacity; i++)
            free.Push(new LinkedListNode<Wreck>(default));
    }

    // =========================================================
    internal void Add(Vector3 ground, byte type, float yaw, UnitDefinition definition)
    {
        if (free.Count == 0) Remove(active.First);
        var batch = batches[type] ??= CreateBatch(type);
        var node = free.Pop();
        uint noise = unchecked(++sequence * 2654435761u);
        float variation = (noise >> 16) / 65535f;
        float burial = float.IsFinite(definition.WreckBurialPercent)
            ? Mathf.Clamp(definition.WreckBurialPercent, 0f, 95f) * .01f : .65f;
        float lifetime = float.IsFinite(definition.VisualWreckLifetime)
            ? Mathf.Clamp(definition.VisualWreckLifetime, 1f, 120f) : 30f;
        node.Value = new Wreck(type, batch.Slots.Count, ground, catalog[type].Height, burial,
            lifetime, yaw + Mathf.Lerp(-.25f, .25f, variation), Mathf.Lerp(-.4363f, .4363f, variation));
        active.AddLast(node);
        batch.Slots.Add(node);
        Write(batch, node.Value);
        batch.Mesh.VisibleInstanceCount = batch.Shadows.VisibleInstanceCount = batch.Slots.Count;
    }

    // =========================================================
    internal void Advance(float delta)
    {
        if (delta <= 0f) return;
        for (var node = active.First; node != null;)
        {
            var next = node.Next;
            var wreck = node.Value;
            float previous = wreck.Age;
            wreck.Age += delta;
            if (wreck.Age >= wreck.Lifetime) Remove(node);
            else
            {
                node.Value = wreck;
                if (previous < SettleSeconds || wreck.Age > SinkStart(wreck))
                    Write(batches[wreck.Type], wreck);
            }
            node = next;
        }
    }

    internal void UpdateMeshLod(UnitLodThresholds thresholds, bool enabled, float pixelsPerUnit)
    {
        if (active.Count == 0) return;
        foreach (var batch in batches)
            if (batch != null && batch.Slots.Count > 0)
                batch.Lod.Update(batch.Mesh, thresholds, enabled, pixelsPerUnit);
    }

    private static float SinkStart(in Wreck wreck) =>
        wreck.Lifetime - Mathf.Min(SinkSeconds, wreck.Lifetime * .25f);

    private static void Write(Batch batch, in Wreck wreck)
    {
        float progress = Mathf.Clamp(wreck.Age / SettleSeconds, 0f, 1f);
        float settle = progress * (2f - progress);
        float sinkStart = SinkStart(wreck);
        float sink = Mathf.Clamp((wreck.Age - sinkStart) / (wreck.Lifetime - sinkStart), 0f, 1f);
        float height = Mathf.Lerp(.38f, .5f - wreck.Burial, settle) - sink * (1.1f + Mathf.Max(batch.ShadowRadius.X, batch.ShadowRadius.Y) / Mathf.Max(.01f, wreck.Height) * .44f);
        var basis = new Basis(Vector3.Up, wreck.Yaw) * new Basis(Vector3.Forward, wreck.Tilt * (.5f + settle * .5f));
        batch.Mesh.SetInstanceTransform(wreck.Slot, new Transform3D(basis, wreck.Ground + Vector3.Up * (height * wreck.Height)));
        float shadowScale = 1f - sink;
        var shadowBasis = new Basis(Vector3.Up, wreck.Yaw) * Basis.FromScale(new Vector3(batch.ShadowRadius.X * shadowScale, 1f, batch.ShadowRadius.Y * shadowScale));
        batch.Shadows.SetInstanceTransform(wreck.Slot, new Transform3D(shadowBasis, wreck.Ground + Vector3.Up * .025f));
    }

    private void Remove(LinkedListNode<Wreck> node)
    {
        var wreck = node.Value;
        var batch = batches[wreck.Type];
        int last = batch.Slots.Count - 1;
        if (wreck.Slot != last)
        {
            var moved = batch.Slots[last];
            moved.Value = moved.Value with { Slot = wreck.Slot };
            batch.Slots[wreck.Slot] = moved;
            Write(batch, moved.Value);
        }
        batch.Slots.RemoveAt(last);
        batch.Mesh.VisibleInstanceCount = batch.Shadows.VisibleInstanceCount = last;
        active.Remove(node);
        free.Push(node);
    }

    private Batch CreateBatch(byte type)
    {
        var mesh = new MultiMesh
        {
            Mesh = FacetedSoldierMeshes.CreateUnitWreck(catalog.Definition(type)),
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            InstanceCount = Capacity, VisibleInstanceCount = 0
        };
        parent.AddChild(new MultiMeshInstance3D { Multimesh = mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        var shadows = new MultiMesh
        {
            Mesh = GroundShadowMeshes.Soldier(.38f), TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            InstanceCount = Capacity, VisibleInstanceCount = 0
        };
        parent.AddChild(new MultiMeshInstance3D { Multimesh = shadows, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        var outline = catalog[type].Outline;
        return new Batch { Mesh = mesh, Shadows = shadows,
            Lod = new UnitLodMeshes.WreckBatch(catalog[type], catalog.Definition(type), mesh.Mesh),
            ShadowRadius = new Vector2(outline.RadiusX * 1.12f, outline.RadiusZ * 1.12f) };
    }
}
