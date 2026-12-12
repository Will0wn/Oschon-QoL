using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Lumina;
using Lumina.Data.Files;
using Lumina.Data.Parsing.Layer;
using Lumina.Excel.Sheets;

namespace OschonQoL.Navigation;

/// <summary>A way out of a zone on foot.</summary>
/// <param name="Position">Where the zone line is.</param>
/// <param name="Destination">Territory it leads to.</param>
public readonly record struct ZoneExit(Vector3 Position, uint Destination);

/// <summary>
/// Which zones connect on foot, read from the zone lines in the game files (the exit ranges in each zone's
/// layer files). Teleports, ferries, airships and lifts are not in it.
/// </summary>
public sealed class ZoneGraph
{
    // Zone lines live in planmap: reading planevent and bg too found no more of them and took 4 s instead of 0.3.
    private static readonly string[] ExitLayerFiles = ["planmap.lgb"];

    // Several territory rows can share one scenery (instances of the same place): they are treated as one zone.
    private readonly Dictionary<uint, uint> zoneOfTerritory = new();
    private readonly Dictionary<uint, List<ZoneExit>> exits = new();

    public int ZoneCount => this.exits.Count;

    public static ZoneGraph Build(GameData data)
    {
        var graph = new ZoneGraph();
        var zoneOfScenery = new Dictionary<string, uint>();
        foreach (var row in data.GetExcelSheet<TerritoryType>()!)
        {
            var scenery = row.Bg.ToString();
            var cut = scenery.IndexOf("/level/", StringComparison.Ordinal);
            if (cut < 0)
                continue;
            if (zoneOfScenery.TryGetValue(scenery, out var known))
            {
                graph.zoneOfTerritory[row.RowId] = known;
                continue;
            }

            zoneOfScenery[scenery] = row.RowId;
            graph.zoneOfTerritory[row.RowId] = row.RowId;
            var found = ExitLayerFiles.SelectMany(file => ReadExits(data, $"bg/{scenery[..cut]}/level/{file}")).ToList();
            if (found.Count > 0)
                graph.exits[row.RowId] = found;
        }

        return graph;
    }

    /// <summary>
    /// The exit to take from one territory to get closer to another: the one on a shortest chain of zones,
    /// the nearest to the player among equals. Null when no chain of zone lines connects them.
    /// </summary>
    public ZoneExit? NextExit(uint from, uint to, Vector3 player)
    {
        if (!this.zoneOfTerritory.TryGetValue(from, out var start) || !this.zoneOfTerritory.TryGetValue(to, out var goal))
            return null;
        if (start == goal || !this.exits.TryGetValue(start, out var ways))
            return null;

        var hops = this.HopsTo(goal);
        ZoneExit? best = null;
        var bestHops = int.MaxValue;
        var bestDistance = float.MaxValue;
        foreach (var way in ways)
        {
            if (!this.zoneOfTerritory.TryGetValue(way.Destination, out var next) || !hops.TryGetValue(next, out var count))
                continue;
            var distance = Vector3.DistanceSquared(way.Position, player);
            if (count > bestHops || (count == bestHops && distance >= bestDistance))
                continue;
            best = way;
            bestHops = count;
            bestDistance = distance;
        }

        return best;
    }

    /// <summary>How many zone lines lie between two territories on foot: 0 for the same zone, -1 when there is no way.</summary>
    public int HopsBetween(uint from, uint to)
    {
        if (!this.zoneOfTerritory.TryGetValue(from, out var start) || !this.zoneOfTerritory.TryGetValue(to, out var goal))
            return -1;
        if (start == goal)
            return 0;
        return this.HopsTo(goal).TryGetValue(start, out var hops) ? hops : -1;
    }

    // Number of zone lines to cross from every zone to the goal (walking the graph backwards from it).
    private Dictionary<uint, int> HopsTo(uint goal)
    {
        var into = new Dictionary<uint, List<uint>>();
        foreach (var (zone, ways) in this.exits)
        {
            foreach (var way in ways)
            {
                if (!this.zoneOfTerritory.TryGetValue(way.Destination, out var next))
                    continue;
                if (!into.TryGetValue(next, out var sources))
                    into[next] = sources = new List<uint>();
                sources.Add(zone);
            }
        }

        var hops = new Dictionary<uint, int> { [goal] = 0 };
        var queue = new Queue<uint>();
        queue.Enqueue(goal);
        while (queue.Count > 0)
        {
            var zone = queue.Dequeue();
            if (!into.TryGetValue(zone, out var sources))
                continue;
            foreach (var source in sources.Where(s => !hops.ContainsKey(s)))
            {
                hops[source] = hops[zone] + 1;
                queue.Enqueue(source);
            }
        }

        return hops;
    }

    private static List<ZoneExit> ReadExits(GameData data, string path)
    {
        var found = new List<ZoneExit>();
        if (!data.FileExists(path))
            return found;
        LgbFile? file;
        try
        {
            file = data.GetFile<LgbFile>(path);
        }
        catch (Exception)
        {
            // A layer file the library cannot read: that zone simply has no known exits.
            return found;
        }

        if (file == null)
            return found;
        foreach (var layer in file.Layers)
        {
            foreach (var instance in layer.InstanceObjects)
            {
                if (instance.Object is not LayerCommon.ExitRangeInstanceObject exit || exit.TerritoryType == 0)
                    continue;
                var at = instance.Transform.Translation;
                found.Add(new ZoneExit(new Vector3(at.X, at.Y, at.Z), exit.TerritoryType));
            }
        }

        return found;
    }
}
