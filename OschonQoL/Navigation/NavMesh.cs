using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Numerics;
using DotRecast.Core.Numerics;
using DotRecast.Core;
using DotRecast.Detour;
using DotRecast.Detour.Io;
using DotRecast.Recast;

namespace OschonQoL.Navigation;

/// <summary>A tiled navmesh of one territory: built from triangles or read from disk, it answers path queries.</summary>
public sealed class NavMesh
{
    private const int WalkableFlag = 1;
    private const int WalkableArea = 63;

    private readonly NavSettings settings;
    private readonly object gate = new();
    private readonly DtNavMesh mesh;
    private readonly DtNavMeshQuery query;
    private readonly DtQueryDefaultFilter filter = new();

    public int Tiles { get; private set; }
    public int Polygons { get; private set; }

    private NavMesh(DtNavMesh mesh, NavSettings settings)
    {
        this.mesh = mesh;
        this.settings = settings;
        this.query = new DtNavMeshQuery(mesh);
        for (var t = 0; t < mesh.GetMaxTiles(); t++)
        {
            var tile = mesh.GetTile(t);
            if (tile?.data?.header == null)
                continue;
            this.Tiles++;
            this.Polygons += tile.data.header.polyCount;
        }
    }

    /// <summary>Reads a navmesh saved with <see cref="Save"/>.</summary>
    public static NavMesh Load(string path, NavSettings settings)
    {
        using var stream = File.OpenRead(path);
        using var reader = new BinaryReader(stream);
        return new NavMesh(new DtMeshSetReader().Read(reader, settings.VertsPerPoly), settings);
    }

    public void Save(string path)
    {
        using var stream = File.Create(path);
        using var writer = new BinaryWriter(stream);
        new DtMeshSetWriter().Write(writer, this.mesh, RcByteOrder.LITTLE_ENDIAN, false);
    }

    /// <summary>Builds the navmesh from collision triangles. Slow: seconds to a minute for a large zone.</summary>
    public static NavMesh Build(List<Vector3> vertices, List<int> indices, NavSettings settings, int threads, CancellationToken cancellation, Action<int, int>? progress = null)
    {
        var mesh = new DtNavMesh();
        var flat = new float[vertices.Count * 3];
        for (var i = 0; i < vertices.Count; i++)
        {
            flat[i * 3] = vertices[i].X;
            flat[(i * 3) + 1] = vertices[i].Y;
            flat[(i * 3) + 2] = vertices[i].Z;
        }

        var geometry = new NavGeometry(flat, indices.ToArray());
        var config = new RcConfig(
            true, settings.TileSize, settings.TileSize, RcConfig.CalcBorder(settings.AgentRadius, settings.CellSize),
            RcPartition.WATERSHED, settings.CellSize, settings.CellHeight, settings.AgentMaxSlope,
            settings.AgentHeight, settings.AgentRadius, settings.AgentMaxClimb,
            8, 20, 12f, 1.3f, settings.VertsPerPoly, 6f, 1f,
            true, true, true, new RcAreaModification(WalkableArea), true);

        var results = new RcBuilder(new ProgressListener(progress)).BuildTiles(geometry, config, false, true, threads, Task.Factory, cancellation);

        var min = geometry.GetMeshBoundsMin();
        var max = geometry.GetMeshBoundsMax();
        var tileWorld = settings.TileSize * settings.CellSize;
        var parameters = new DtNavMeshParams
        {
            orig = min,
            tileWidth = tileWorld,
            tileHeight = tileWorld,
            maxTiles = Math.Max(1, results.Count),
            maxPolys = 1 << 14,
        };
        mesh.Init(in parameters, settings.VertsPerPoly);

        foreach (var result in results)
        {
            var poly = result.Mesh;
            if (poly == null || poly.npolys == 0)
                continue;
            for (var i = 0; i < poly.npolys; i++)
                poly.flags[i] = WalkableFlag;

            var detail = result.MeshDetail;
            var create = new DtNavMeshCreateParams
            {
                verts = poly.verts, vertCount = poly.nverts, polys = poly.polys, polyFlags = poly.flags,
                polyAreas = poly.areas, polyCount = poly.npolys, nvp = poly.nvp,
                detailMeshes = detail?.meshes, detailVerts = detail?.verts, detailVertsCount = detail?.nverts ?? 0,
                detailTris = detail?.tris, detailTriCount = detail?.ntris ?? 0,
                tileX = result.TileX, tileZ = result.TileZ, bmin = poly.bmin, bmax = poly.bmax,
                walkableHeight = settings.AgentHeight, walkableRadius = settings.AgentRadius,
                walkableClimb = settings.AgentMaxClimb, cs = settings.CellSize, ch = settings.CellHeight, buildBvTree = true,
            };
            var data = DtNavMeshBuilder.CreateNavMeshData(create);
            if (data == null)
                continue;
            mesh.AddTile(data, 0, 0, out _);
        }

        return new NavMesh(mesh, settings);
    }

    /// <summary>Nearest walkable point, or null when nothing walkable is close.</summary>
    public Vector3? Snap(Vector3 point) => this.Snap(point, this.settings.SnapHorizontal, this.settings.SnapVertical);

    /// <summary>Nearest walkable point within the given reach, or null.</summary>
    public Vector3? Snap(Vector3 point, float horizontal, float vertical)
    {
        lock (this.gate)
        {
            this.query.FindNearestPoly(new RcVec3f(point.X, point.Y, point.Z), new RcVec3f(horizontal, vertical, horizontal), this.filter, out var reference, out var nearest, out _);
            return reference == 0 ? null : new Vector3(nearest.X, nearest.Y, nearest.Z);
        }
    }

    /// <summary>Walking path between two points, or null when there is none.</summary>
    public List<Vector3>? FindPath(Vector3 from, Vector3 to, out bool partial)
    {
        lock (this.gate)
            return this.FindPathLocked(from, to, out partial);
    }

    private List<Vector3>? FindPathLocked(Vector3 from, Vector3 to, out bool partial)
    {
        partial = false;
        var extents = new RcVec3f(this.settings.SnapHorizontal, this.settings.SnapVertical, this.settings.SnapHorizontal);
        this.query.FindNearestPoly(new RcVec3f(from.X, from.Y, from.Z), extents, this.filter, out var startRef, out var startPoint, out _);
        this.query.FindNearestPoly(new RcVec3f(to.X, to.Y, to.Z), extents, this.filter, out var endRef, out var endPoint, out _);
        if (startRef == 0 || endRef == 0)
            return null;

        var polys = new long[this.settings.MaxPathPolys];
        var status = this.query.FindPath(startRef, endRef, startPoint, endPoint, this.filter, polys, out var polyCount, polys.Length);
        this.LastSearchRanOutOfNodes = status.Has(DtStatus.DT_OUT_OF_NODES);
        if (status.Failed() || polyCount == 0)
            return null;
        partial = polys[polyCount - 1] != endRef;

        var straight = new DtStraightPath[this.settings.MaxPathPolys];
        this.query.FindStraightPath(startPoint, endPoint, polys, polyCount, straight, out var straightCount, straight.Length, 0);
        var path = new List<Vector3>(straightCount);
        for (var i = 0; i < straightCount; i++)
            path.Add(new Vector3(straight[i].pos.X, straight[i].pos.Y, straight[i].pos.Z));
        return path;
    }

    /// <summary>Every polygon of the navmesh as a fan of triangles, with the index of its connected part.</summary>
    public IEnumerable<(Vector3 A, Vector3 B, Vector3 C, int Island)> Triangles()
    {
        this.islands ??= this.FindIslands();
        for (var t = 0; t < this.mesh.GetMaxTiles(); t++)
        {
            var tile = this.mesh.GetTile(t);
            if (tile?.data?.polys == null)
                continue;
            var baseRef = this.mesh.GetPolyRefBase(tile);
            for (var p = 0; p < tile.data.header.polyCount; p++)
            {
                var poly = tile.data.polys[p];
                var island = this.islands.GetValueOrDefault(baseRef | (long)p, -1);
                Vector3 Corner(int i) => new(tile.data.verts[poly.verts[i] * 3], tile.data.verts[(poly.verts[i] * 3) + 1], tile.data.verts[(poly.verts[i] * 3) + 2]);
                for (var i = 2; i < poly.vertCount; i++)
                    yield return (Corner(0), Corner(i - 1), Corner(i), island);
            }
        }
    }

    private Dictionary<long, int>? islands;

    /// <summary>Sizes of the connected parts of the navmesh, largest first (in polygons).</summary>
    public List<int> IslandSizes { get; } = new();

    /// <summary>Index of the connected part a point stands on (0 = the largest), or -1.</summary>
    public int IslandOf(Vector3 point)
    {
        this.islands ??= this.FindIslands();
        var extents = new RcVec3f(this.settings.SnapHorizontal, this.settings.SnapVertical, this.settings.SnapHorizontal);
        this.query.FindNearestPoly(new RcVec3f(point.X, point.Y, point.Z), extents, this.filter, out var reference, out _, out _);
        return reference != 0 && this.islands.TryGetValue(reference, out var island) ? island : -1;
    }

    /// <summary>Why the last path search stopped early, for diagnostics.</summary>
    public bool LastSearchRanOutOfNodes { get; private set; }

    private Dictionary<long, int> FindIslands()
    {
        var raw = new Dictionary<long, int>();
        var sizes = new List<int>();
        var pending = new Stack<long>();
        for (var t = 0; t < this.mesh.GetMaxTiles(); t++)
        {
            var tile = this.mesh.GetTile(t);
            if (tile?.data?.polys == null)
                continue;
            var baseRef = this.mesh.GetPolyRefBase(tile);
            for (var p = 0; p < tile.data.header.polyCount; p++)
            {
                var start = baseRef | (long)p;
                if (raw.ContainsKey(start))
                    continue;
                var id = sizes.Count;
                var size = 0;
                raw[start] = id;
                pending.Push(start);
                while (pending.Count > 0)
                {
                    var current = pending.Pop();
                    size++;
                    this.mesh.GetTileAndPolyByRefUnsafe(current, out var currentTile, out var currentPoly);
                    for (var link = currentPoly.firstLink; link != DtDetour.DT_NULL_LINK; link = currentTile.links[link].next)
                    {
                        var next = currentTile.links[link].refs;
                        if (next != 0 && raw.TryAdd(next, id))
                            pending.Push(next);
                    }
                }

                sizes.Add(size);
            }
        }

        var order = Enumerable.Range(0, sizes.Count).OrderByDescending(i => sizes[i]).ToList();
        var rank = new int[sizes.Count];
        for (var i = 0; i < order.Count; i++)
            rank[order[i]] = i;
        this.IslandSizes.AddRange(order.Select(i => sizes[i]));
        return raw.ToDictionary(pair => pair.Key, pair => rank[pair.Value]);
    }

    // Passes the builder's "tiles done of tiles in all" on to whoever wants to show it.
    private sealed class ProgressListener(Action<int, int>? report) : IRcBuilderProgressListener
    {
        public void OnProgress(int completed, int total) => report?.Invoke(completed, total);
    }
}
