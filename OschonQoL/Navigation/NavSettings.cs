using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
namespace OschonQoL.Navigation;

/// <summary>Size of the walker and resolution of the navmesh, in game units (metres).</summary>
public sealed record NavSettings
{
    public float CellSize { get; init; } = 0.3f;
    public float CellHeight { get; init; } = 0.2f;
    public float AgentHeight { get; init; } = 2.0f;
    public float AgentRadius { get; init; } = 0.5f;
    public float AgentMaxClimb { get; init; } = 0.5f;
    public float AgentMaxSlope { get; init; } = 55f;
    public int TileSize { get; init; } = 128;
    public int VertsPerPoly { get; init; } = 6;
    public float SnapHorizontal { get; init; } = 3f;
    public float SnapVertical { get; init; } = 5f;
    public int MaxPathPolys { get; init; } = 4096;
}
