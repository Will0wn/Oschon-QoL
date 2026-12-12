using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DotRecast.Core.Numerics;
using DotRecast.Recast;
using DotRecast.Recast.Geom;

namespace OschonQoL.Navigation;

/// <summary>Hands a triangle soup to the navmesh builder.</summary>
public sealed class NavGeometry : IRcInputGeomProvider
{
    private readonly RcTriMesh mesh;
    private readonly RcVec3f min;
    private readonly RcVec3f max;
    private readonly List<RcConvexVolume> volumes = new();
    private readonly List<RcOffMeshConnection> connections = new();

    public NavGeometry(float[] vertices, int[] triangles)
    {
        this.mesh = new RcTriMesh(vertices, triangles);
        this.min = new RcVec3f(float.MaxValue, float.MaxValue, float.MaxValue);
        this.max = new RcVec3f(float.MinValue, float.MinValue, float.MinValue);
        for (var i = 0; i < vertices.Length; i += 3)
        {
            this.min = new RcVec3f(MathF.Min(this.min.X, vertices[i]), MathF.Min(this.min.Y, vertices[i + 1]), MathF.Min(this.min.Z, vertices[i + 2]));
            this.max = new RcVec3f(MathF.Max(this.max.X, vertices[i]), MathF.Max(this.max.Y, vertices[i + 1]), MathF.Max(this.max.Z, vertices[i + 2]));
        }
    }

    public RcTriMesh GetMesh() => this.mesh;

    public RcVec3f GetMeshBoundsMin() => this.min;

    public RcVec3f GetMeshBoundsMax() => this.max;

    public IEnumerable<RcTriMesh> Meshes() => [this.mesh];

    public void AddConvexVolume(RcConvexVolume convexVolume) => this.volumes.Add(convexVolume);

    public IList<RcConvexVolume> ConvexVolumes() => this.volumes;

    public List<RcOffMeshConnection> GetOffMeshConnections() => this.connections;

    public void AddOffMeshConnection(RcVec3f start, RcVec3f end, float radius, bool bidir, int area, int flags)
    {
    }

    public void RemoveOffMeshConnections(Predicate<RcOffMeshConnection> filter) => this.connections.RemoveAll(filter);
}
