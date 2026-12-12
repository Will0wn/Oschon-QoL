using System.Diagnostics;
using System.Numerics;
using Lumina;
using Lumina.Excel.Sheets;
using NavProbe;
using OschonQoL.Navigation;

// Offline probe: reads the installed game and checks, without the game
// running, that a territory's collision geometry can be extracted, turned
// into a navmesh and used to find walking paths between known positions.
// Usage: NavProbe <sqpack folder> <territory id>
if (args.Length >= 3 && args[1] == "zones")
{
    // Zone lines: NavProbe <sqpack> zones <from territory> <to territory> [<to> ...]
    var gameData = new GameData(args[0], new LuminaOptions { PanicOnSheetChecksumMismatch = false });
    var names = gameData.GetExcelSheet<TerritoryType>()!;
    var watch = Stopwatch.StartNew();
    var zones = ZoneGraph.Build(gameData);
    Console.WriteLine($"Zone lines read in {watch.ElapsedMilliseconds} ms: {zones.ZoneCount} zones with exits");
    var start = uint.Parse(args[2]);
    foreach (var goal in args.Skip(3).Select(uint.Parse))
    {
        var chain = new List<string> { names.GetRow(start).PlaceName.Value.Name.ToString() };
        var at = start;
        for (var hop = 0; hop < 30 && at != goal; hop++)
        {
            var exit = zones.NextExit(at, goal, Vector3.Zero);
            if (exit is null) { chain.Add("(no way on foot)"); break; }
            at = exit.Value.Destination;
            chain.Add($"{names.GetRow(at).PlaceName.Value.Name} [{at}]");
        }

        Console.WriteLine($"  to {names.GetRow(goal).PlaceName.Value.Name} [{goal}]: " + string.Join(" > ", chain));
    }

    return 0;
}

if (args.Length < 2 || !uint.TryParse(args[1], out var territoryId))
{
    Console.Error.WriteLine("Usage: NavProbe <sqpack folder> <territory id>");
    return 2;
}

var data = new GameData(args[0], new LuminaOptions { PanicOnSheetChecksumMismatch = false });
var territory = data.GetExcelSheet<TerritoryType>()!.GetRow(territoryId);
var bgPath = territory.Bg.ToString();
Console.WriteLine($"Territory {territoryId}: {territory.PlaceName.Value.Name} ({bgPath})");

var timer = Stopwatch.StartNew();
var scene = new SceneGeometry(data);
scene.Load(bgPath);
Console.WriteLine($"Terrain list: {scene.TerrainListState}");
Console.WriteLine($"Terrain meshes: {scene.TerrainMeshes}, object meshes: {scene.ObjectMeshes}, boxes: {scene.Boxes}, missing: {scene.MissingMeshes}");
Console.WriteLine($"Missing examples: {string.Join(" | ", scene.MissingPaths.Take(4))}");
Console.WriteLine($"Collision files by triangle size: {string.Join(", ", scene.TriangleSizes.Select(t => $"{t.Key} bytes={t.Value}"))}; unreadable: {scene.UnreadableMeshes.Count} {string.Join(" | ", scene.UnreadableMeshes.Take(3))}");
Console.WriteLine($"Skipped shapes: {string.Join(", ", scene.SkippedShapes.Select(p => $"{p.Key}={p.Value}"))}");
Console.WriteLine($"Triangles: {scene.Indices.Count / 3}, extraction {timer.ElapsedMilliseconds} ms");

timer.Restart();
var settings = ReadSettings();
var nav = NavMesh.Build(scene.Vertices, scene.Indices, settings, Math.Max(1, Environment.ProcessorCount / 2), CancellationToken.None, (done, total) => { if (done % 500 == 0 || done == total) Console.WriteLine($"  progress {done}/{total}"); });
Console.WriteLine($"Navmesh: {nav.Tiles} tiles, {nav.Polygons} polygons, build {timer.ElapsedMilliseconds} ms");

// Round trip through the disk format the plugin uses as its cache.
var cacheFile = Path.Combine(Path.GetTempPath(), $"navprobe-{territoryId}.nav");
timer.Restart();
nav.Save(cacheFile);
var saved = timer.ElapsedMilliseconds;
timer.Restart();
var reloaded = NavMesh.Load(cacheFile, settings);
Console.WriteLine($"Cache: {new FileInfo(cacheFile).Length / 1024} KB, save {saved} ms, load {timer.ElapsedMilliseconds} ms, {reloaded.Tiles} tiles, {reloaded.Polygons} polygons after reload");
File.Delete(cacheFile);
nav = reloaded;

// Known positions of the territory (NPCs, objects, exits) from the game's own Level sheet.
var points = data.GetExcelSheet<Level>()!
    .Where(l => l.Territory.RowId == territoryId)
    .Select(l => new Vector3(l.X, l.Y, l.Z))
    .ToList();
var snapped = points.Count(p => nav.Snap(p) != null);
Console.WriteLine($"Level positions: {points.Count}, on the navmesh: {snapped}");

var islandOf = points.Select(nav.IslandOf).ToList();
Console.WriteLine($"Islands: {nav.IslandSizes.Count}, largest {string.Join(", ", nav.IslandSizes.Take(6))} polygons");
Console.WriteLine($"Positions by island: main {islandOf.Count(i => i == 0)}, second {islandOf.Count(i => i == 1)}, third {islandOf.Count(i => i == 2)}, smaller {islandOf.Count(i => i > 2)}, none {islandOf.Count(i => i < 0)}");
// Places a player certainly reaches on foot: aetherytes and FATE locations.
var levels = data.GetExcelSheet<Level>()!;
var anchors = new List<(string Name, Vector3 Position)>();
foreach (var aetheryte in data.GetExcelSheet<Aetheryte>()!.Where(a => a.Territory.RowId == territoryId))
foreach (var level in aetheryte.Level.Where(l => l.RowId != 0 && l.IsValid))
    anchors.Add(($"aetheryte {aetheryte.AethernetName.ValueNullable?.Name}{aetheryte.PlaceName.ValueNullable?.Name}", new Vector3(level.Value.X, level.Value.Y, level.Value.Z)));
foreach (var fate in data.GetExcelSheet<Fate>()!.Where(f => f.Location != 0))
{
    if (levels.TryGetRow(fate.Location, out var level) && level.Territory.RowId == territoryId)
        anchors.Add(($"fate {fate.Name}", new Vector3(level.X, level.Y, level.Z)));
}

var anchorIslands = anchors.Select(a => nav.IslandOf(a.Position)).ToList();
Console.WriteLine($"Anchors (aetherytes, FATEs): {anchors.Count}; by island: {string.Join(", ", anchorIslands.GroupBy(i => i).OrderByDescending(g => g.Count()).Select(g => $"#{g.Key}={g.Count()}"))}");
if (args.Length > 3)
{
    // Picture of the navmesh: NavProbe <sqpack> <territory> <rotation> <png path> [pixels per metre] [minX minZ maxX maxZ]
    var perMetre = args.Length > 4 ? float.Parse(args[4], System.Globalization.CultureInfo.InvariantCulture) : 1f;
    var all = nav.Triangles().ToList();
    var lo = new Vector2(all.Min(t => MathF.Min(t.A.X, MathF.Min(t.B.X, t.C.X))), all.Min(t => MathF.Min(t.A.Z, MathF.Min(t.B.Z, t.C.Z))));
    var hi = new Vector2(all.Max(t => MathF.Max(t.A.X, MathF.Max(t.B.X, t.C.X))), all.Max(t => MathF.Max(t.A.Z, MathF.Max(t.B.Z, t.C.Z))));
    if (args.Length > 8)
    {
        float F(int i) => float.Parse(args[i], System.Globalization.CultureInfo.InvariantCulture);
        lo = new Vector2(F(5), F(6));
        hi = new Vector2(F(7), F(8));
    }

    var image = new MapImage(lo, hi, perMetre);
    // Parts nobody stands on (sea floor, roofs) in grey; parts holding known positions in colour, drawn last.
    var used = islandOf.Where(i => i >= 0).GroupBy(i => i).OrderByDescending(g => g.Count()).Select(g => g.Key).ToList();
    var busiest = used.Count > 0 ? used[0] : -1;
    foreach (var t in all.Where(t => !used.Contains(t.Island)).OrderBy(t => t.A.Y))
        image.FillTriangle(t.A, t.B, t.C, (45, 45, 50));
    foreach (var t in all.Where(t => used.Contains(t.Island)).OrderBy(t => t.A.Y))
        image.FillTriangle(t.A, t.B, t.C, MapImage.IslandColour(used.IndexOf(t.Island) + 1));
    for (var i = 0; i < points.Count; i++)
        image.Dot(points[i], 2, islandOf[i] == busiest ? ((byte)255, (byte)255, (byte)255) : islandOf[i] < 0 ? ((byte)255, (byte)0, (byte)255) : ((byte)255, (byte)40, (byte)40));
    Console.WriteLine($"Parts holding positions: {used.Count}; white dots = on the busiest part, red = on another part, magenta = on none");
    image.Save(args[3]);
    Console.WriteLine($"Picture: {args[3]} ({lo} .. {hi})");
}

int sameIslandPartial = 0, outOfNodes = 0;
var gaps = new List<float>();
var random = new Random(7);
int found = 0, partialCount = 0, none = 0;
double ratio = 0;
timer.Restart();
const int Samples = 200;
for (var i = 0; i < Samples && points.Count > 1; i++)
{
    var from = points[random.Next(points.Count)];
    var to = points[random.Next(points.Count)];
    var path = nav.FindPath(from, to, out var partial);
    if (path == null) { none++; continue; }
    if (partial) { partialCount++; gaps.Add(Vector3.Distance(path[^1], to)); if (nav.LastSearchRanOutOfNodes) outOfNodes++; if (nav.IslandOf(from) == nav.IslandOf(to)) sameIslandPartial++; continue; }
    found++;
    double length = 0;
    for (var p = 1; p < path.Count; p++)
        length += Vector3.Distance(path[p - 1], path[p]);
    var direct = Vector3.Distance(from, to);
    if (direct > 1)
        ratio += length / direct;
    if (found <= 3)
        Console.WriteLine($"  path {from} -> {to}: {path.Count} points, {length:F0} m walked, {direct:F0} m straight");
}

Console.WriteLine($"Partial paths, metres left between the end of the path and the target: under 5: {gaps.Count(g => g < 5)}, 5-15: {gaps.Count(g => g is >= 5 and < 15)}, 15-50: {gaps.Count(g => g is >= 15 and < 50)}, over 50: {gaps.Count(g => g >= 50)}");
Console.WriteLine($"Partial paths on the same island: {sameIslandPartial}, out of nodes: {outOfNodes}");
Console.WriteLine($"Paths: {found} complete, {partialCount} partial, {none} none, {timer.ElapsedMilliseconds / (double)Samples:F1} ms each, walked/straight {(found > 0 ? ratio / found : 0):F2}");
return 0;

// Temporary: overrides for experiments, e.g. NAV=slope:70,climb:0.8,radius:0.3,cell:0.25
static NavSettings ReadSettings()
{
    var settings = new NavSettings();
    foreach (var part in (Environment.GetEnvironmentVariable("NAV") ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries))
    {
        var pair = part.Split(':');
        var value = float.Parse(pair[1], System.Globalization.CultureInfo.InvariantCulture);
        settings = pair[0] switch
        {
            "slope" => settings with { AgentMaxSlope = value },
            "climb" => settings with { AgentMaxClimb = value },
            "radius" => settings with { AgentRadius = value },
            "height" => settings with { AgentHeight = value },
            "cell" => settings with { CellSize = value },
            "cellh" => settings with { CellHeight = value },
            _ => settings,
        };
    }

    return settings;
}
