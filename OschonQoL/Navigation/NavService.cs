using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace OschonQoL.Navigation;

public enum NavState
{
    /// <summary>No map for this place (not logged in, or a place without scenery).</summary>
    Idle,

    /// <summary>Reading the saved map or working it out.</summary>
    Loading,

    Ready,

    Failed,
}

/// <summary>
/// Keeps the navmesh of the territory the player is in. The first visit works it out from the game files in
/// the background and saves it; later visits read the saved copy.
/// </summary>
public sealed class NavService : IDisposable
{
    // Bump when the way a navmesh is worked out changes, so saved copies are redone.
    private const int CacheFormat = 1;
    private const int BuildThreadDivisor = 4;

    private readonly IDataManager data;
    private readonly IClientState clientState;
    private readonly IPluginLog log;
    private readonly string cacheDirectory;
    private readonly NavSettings settings = new();
    private CancellationTokenSource? cancellation;

    public NavService(IDataManager data, IClientState clientState, IPluginLog log, string cacheDirectory)
    {
        this.data = data;
        this.clientState = clientState;
        this.log = log;
        this.cacheDirectory = cacheDirectory;
        Directory.CreateDirectory(cacheDirectory);
        Task.Run(this.LoadZones);
        clientState.TerritoryChanged += this.OnTerritoryChanged;
        if (clientState.TerritoryType != 0)
            this.Start(clientState.TerritoryType, rebuild: false);
    }

    public NavState State { get; private set; } = NavState.Idle;

    /// <summary>One line for the settings window.</summary>
    public string Status { get; private set; } = "No zone loaded.";

    public uint Territory { get; private set; }

    /// <summary>The navmesh of <see cref="Territory"/>, or null while it is not ready.</summary>
    public NavMesh? Mesh { get; private set; }

    /// <summary>How the zones connect on foot, or null while it is being read.</summary>
    public ZoneGraph? Zones { get; private set; }

    /// <summary>Works the current zone out again, ignoring the saved copy.</summary>
    public void Rebuild()
    {
        if (this.Territory != 0)
            this.Start(this.Territory, rebuild: true);
    }

    public void Dispose()
    {
        this.clientState.TerritoryChanged -= this.OnTerritoryChanged;
        this.cancellation?.Cancel();
    }

    private void OnTerritoryChanged(uint territory) => this.Start(territory, rebuild: false);

    private void Start(uint territory, bool rebuild)
    {
        this.cancellation?.Cancel();
        var source = new CancellationTokenSource();
        this.cancellation = source;
        this.Territory = territory;
        this.Mesh = null;

        if (!this.data.GetExcelSheet<TerritoryType>().TryGetRow(territory, out var row) || string.IsNullOrEmpty(row.Bg.ToString()))
        {
            this.State = NavState.Idle;
            this.Status = "No map for this place.";
            return;
        }

        var bgPath = row.Bg.ToString();
        var cacheFile = Path.Combine(this.cacheDirectory, $"{territory}-v{CacheFormat}-{this.GameVersion()}.nav");
        this.State = NavState.Loading;
        this.Status = "Mapping this zone...";
        Task.Run(() => this.Load(territory, bgPath, cacheFile, rebuild, source.Token), source.Token);
    }

    private void Load(uint territory, string bgPath, string cacheFile, bool rebuild, CancellationToken token)
    {
        try
        {
            NavMesh mesh;
            var timer = Stopwatch.StartNew();
            if (!rebuild && File.Exists(cacheFile))
            {
                mesh = NavMesh.Load(cacheFile, this.settings);
                this.log.Information($"Navmesh of territory {territory} read from disk in {timer.ElapsedMilliseconds} ms.");
            }
            else
            {
                var scene = new SceneGeometry(this.data.GameData);
                scene.Load(bgPath);
                token.ThrowIfCancellationRequested();
                var threads = Math.Max(1, Environment.ProcessorCount / BuildThreadDivisor);
                mesh = NavMesh.Build(scene.Vertices, scene.Indices, this.settings, threads, token);
                token.ThrowIfCancellationRequested();
                mesh.Save(cacheFile);
                this.log.Information($"Navmesh of territory {territory} built in {timer.ElapsedMilliseconds} ms: {scene.Indices.Count / 3} triangles, {mesh.Polygons} polygons.");
            }

            if (token.IsCancellationRequested)
                return;
            this.Mesh = mesh;
            this.State = NavState.Ready;
            this.Status = $"Zone mapped: {mesh.Polygons} walkable polygons.";
        }
        catch (OperationCanceledException)
        {
            // The player left the zone: the next one is already being loaded.
        }
        catch (Exception error)
        {
            if (token.IsCancellationRequested)
                return;
            this.log.Error(error, $"Navmesh of territory {territory} failed.");
            this.State = NavState.Failed;
            this.Status = "Could not map this zone: " + error.Message;
        }
    }

    private void LoadZones()
    {
        try
        {
            var timer = Stopwatch.StartNew();
            var zones = ZoneGraph.Build(this.data.GameData);
            this.Zones = zones;
            this.log.Information($"Zone lines read in {timer.ElapsedMilliseconds} ms: {zones.ZoneCount} zones with exits.");
        }
        catch (Exception error)
        {
            this.log.Error(error, "Reading the zone lines failed.");
        }
    }

    // Saved maps are tied to the game version: a patch can move the scenery.
    private string GameVersion()
    {
        try
        {
            var file = Path.Combine(this.data.GameData.DataPath.Parent!.FullName, "ffxivgame.ver");
            return File.ReadAllText(file).Trim();
        }
        catch (Exception)
        {
            return "unknown";
        }
    }
}
