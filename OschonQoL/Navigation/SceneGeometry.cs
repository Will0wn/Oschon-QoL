using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Numerics;
using Lumina;
using Lumina.Data.Files;
using Lumina.Data.Files.Pcb;
using Lumina.Data.Parsing.Layer;

namespace OschonQoL.Navigation;

/// <summary>Collects the collision triangles of one territory from the game files.</summary>
public sealed class SceneGeometry
{
    private const int MaxSharedGroupDepth = 8;
    private static readonly string[] LayerFiles = ["bg.lgb", "planmap.lgb", "planevent.lgb"];

    private readonly GameData data;
    private readonly Dictionary<string, PcbMesh?> meshCache = new();

    /// <summary>
    /// Collision boxes are barriers the game switches on and off (quests, events). Taken as walls they cut the
    /// ground at its passages: measured on Limsa and Coerthas Western Highlands, so they are left out by default.
    /// </summary>
    public bool IncludeCollisionBoxes { get; init; }

    public List<Vector3> Vertices { get; } = new();
    public List<int> Indices { get; } = new();
    public int TerrainMeshes { get; private set; }
    public int ObjectMeshes { get; private set; }
    public int MissingMeshes { get; private set; }
    public HashSet<string> MissingPaths { get; } = new();
    public HashSet<string> UnreadableMeshes { get; } = new();
    public Dictionary<int, int> TriangleSizes { get; } = new();
    public string TerrainListState { get; private set; } = "not looked for";
    public int Boxes { get; private set; }
    public Dictionary<string, int> SkippedShapes { get; } = new();

    public SceneGeometry(GameData data) => this.data = data;

    /// <param name="bgPath">Value of TerritoryType.Bg, e.g. "ffxiv/sea_s1/twn/s1t2/level/s1t2".</param>
    public void Load(string bgPath)
    {
        var levelIndex = bgPath.IndexOf("/level/", StringComparison.Ordinal);
        if (levelIndex < 0)
            throw new ArgumentException($"Unexpected territory path: {bgPath}");

        var root = "bg/" + bgPath[..levelIndex];
        this.LoadTerrain(root);
        foreach (var layerFile in LayerFiles)
        {
            var lgb = this.data.GetFile<LgbFile>($"{root}/level/{layerFile}");
            if (lgb == null)
                continue;
            foreach (var layer in lgb.Layers)
                this.AddInstances(layer.InstanceObjects, Matrix4x4.Identity, 0);
        }
    }

    private void LoadTerrain(string root)
    {
        // collision/list.pcb names the terrain collision files of the zone: tr<id>.pcb.
        var listPath = root + "/collision/list.pcb";
        var list = this.data.FileExists(listPath) ? this.data.GetFile<PcbListFile>(listPath) : null;
        this.TerrainListState = list == null ? "no terrain list" : $"{list.Nodes.Children.Length} entries";
        if (list == null)
            return;
        foreach (var entry in list.Nodes.Children)
        {
            if (this.AddMesh($"{root}/collision/tr{entry.Id:D4}.pcb", Matrix4x4.Identity))
                this.TerrainMeshes++;
        }
    }

    private void AddInstances(LayerCommon.InstanceObject[] instances, Matrix4x4 parent, int depth)
    {
        foreach (var instance in instances)
        {
            var world = ToMatrix(instance.Transform) * parent;
            switch (instance.Object)
            {
                case LayerCommon.BGInstanceObject bg when !string.IsNullOrEmpty(bg.CollisionAssetPath):
                    if (this.AddMesh(bg.CollisionAssetPath, world))
                        this.ObjectMeshes++;
                    break;
                case LayerCommon.SharedGroupInstanceObject group when depth < MaxSharedGroupDepth:
                    this.AddSharedGroup(group.AssetPath, world, depth + 1);
                    break;
                case LayerCommon.CollisionBoxInstanceObject box when this.IncludeCollisionBoxes:
                    this.AddCollisionBox(box, world);
                    break;
            }
        }
    }

    private void AddSharedGroup(string path, Matrix4x4 world, int depth)
    {
        if (string.IsNullOrEmpty(path))
            return;
        var sgb = this.data.GetFile<SgbFile>(path);
        if (sgb == null)
            return;
        foreach (var group in sgb.LayerGroups)
        {
            foreach (var layer in group.Layers)
                this.AddInstances(layer.InstanceObjects, world, depth);
        }
    }

    private void AddCollisionBox(LayerCommon.CollisionBoxInstanceObject box, Matrix4x4 world)
    {
        if (box.CollisionAssetPath is { } meshPath && meshPath.EndsWith(".pcb", StringComparison.OrdinalIgnoreCase))
        {
            if (this.AddMesh(box.CollisionAssetPath, world))
                this.ObjectMeshes++;
            return;
        }

        var shape = box.ParentData.TriggerBoxShape;
        if (shape != TriggerBoxShape.TriggerBoxShapeBox)
        {
            var key = shape.ToString();
            this.SkippedShapes[key] = this.SkippedShapes.GetValueOrDefault(key) + 1;
            return;
        }

        this.AddUnitBox(world);
        this.Boxes++;
    }

    private bool AddMesh(string path, Matrix4x4 world)
    {
        if (!this.meshCache.TryGetValue(path, out var mesh))
        {
            var file = this.data.FileExists(path) ? this.data.GetFile(path) : null;
            mesh = file == null ? null : PcbMesh.Parse(file.Data);
            if (file != null && mesh == null)
                this.UnreadableMeshes.Add(path);
            if (mesh != null)
                this.TriangleSizes[mesh.TriangleSize] = this.TriangleSizes.GetValueOrDefault(mesh.TriangleSize) + 1;
            this.meshCache[path] = mesh;
        }

        if (mesh == null)
        {
            this.MissingPaths.Add(path);
            this.MissingMeshes++;
            return false;
        }

        var first = this.Vertices.Count;
        foreach (var vertex in mesh.Vertices)
            this.Vertices.Add(Vector3.Transform(vertex, world));
        foreach (var index in mesh.Indices)
            this.Indices.Add(first + index);
        return true;
    }

    private void AddUnitBox(Matrix4x4 world)
    {
        var first = this.Vertices.Count;
        for (var i = 0; i < 8; i++)
        {
            var corner = new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1);
            this.Vertices.Add(Vector3.Transform(corner, world));
        }

        int[] faces = [0, 2, 1, 1, 2, 3, 4, 5, 6, 5, 7, 6, 0, 1, 4, 1, 5, 4, 2, 6, 3, 3, 6, 7, 0, 4, 2, 2, 4, 6, 1, 3, 5, 3, 7, 5];
        foreach (var index in faces)
            this.Indices.Add(first + index);
    }

    // Rotation order X, Y, Z is not confirmed: on three zones the six orders scored the same.
    private static Matrix4x4 ToMatrix(Lumina.Data.Parsing.Common.Transformation t) =>
        Matrix4x4.CreateScale(t.Scale.X, t.Scale.Y, t.Scale.Z)
        * Matrix4x4.CreateRotationX(t.Rotation.X)
        * Matrix4x4.CreateRotationY(t.Rotation.Y)
        * Matrix4x4.CreateRotationZ(t.Rotation.Z)
        * Matrix4x4.CreateTranslation(t.Translation.X, t.Translation.Y, t.Translation.Z);
}
