using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;

namespace OschonQoL.Objectives;

/// <summary>
/// Shows the path on the minimap as a row of small markers. The markers are the game's own minimap markers,
/// so the game places them: zoom, rotation and the shape of the minimap need no measuring.
/// </summary>
public sealed class MinimapTrail : IDisposable
{
    // Slots left free for the game's own markers.
    private const int ReservedSlots = 20;

    private readonly Configuration configuration;
    private readonly IFramework framework;
    private readonly IClientState clientState;
    private readonly IPluginLog log;
    private readonly PathTracker tracker;

    private readonly List<Vector3> shown = new();
    private IReadOnlyList<Vector3>? shownPath;
    private (float Spacing, float Length, int Icon, int Scale) shownLook;
    private int countAfterOurs = -1;
    private long nextUpdateTick;
    private bool failed;

    public MinimapTrail(Configuration configuration, IFramework framework, IClientState clientState, IPluginLog log, PathTracker tracker)
    {
        this.configuration = configuration;
        this.framework = framework;
        this.clientState = clientState;
        this.log = log;
        this.tracker = tracker;
        framework.Update += this.OnUpdate;
    }

    public void Dispose()
    {
        this.framework.Update -= this.OnUpdate;
        this.Clear();
    }

    private void OnUpdate(IFramework _)
    {
        if (this.failed)
            return;
        try
        {
            this.Update();
        }
        catch (Exception error)
        {
            // Never let a problem here repeat every frame.
            this.failed = true;
            this.log.Error(error, "Minimap trail stopped.");
        }
    }

    private unsafe void Update()
    {
        var path = this.tracker.Path;
        var wanted = this.configuration.ObjectiveEnabled && this.configuration.ObjectiveMinimap
            && this.clientState.IsLoggedIn && path is { Count: > 1 };
        if (!wanted)
        {
            this.Clear();
            return;
        }

        var agent = AgentMap.Instance();
        if (agent == null)
            return;

        // The game rebuilds its minimap markers now and then, which drops ours: put them back.
        var dropped = this.countAfterOurs >= 0 && agent->MiniMapMarkerCount != this.countAfterOurs;
        // A new path, or a change in the settings that decide how the trail looks.
        var look = (this.configuration.ObjectiveMinimapSpacing, this.configuration.ObjectiveMinimapLength,
            this.configuration.ObjectiveMinimapIcon, this.configuration.ObjectiveMinimapScale);
        var changed = !ReferenceEquals(path, this.shownPath) || look != this.shownLook;
        if (Environment.TickCount64 < this.nextUpdateTick || (!dropped && !changed))
            return;

        this.nextUpdateTick = Environment.TickCount64 + this.configuration.ObjectiveMinimapMilliseconds;
        this.shownPath = path;
        this.shownLook = look;
        this.Collect(path!);
        this.Place(agent);
    }

    // Points along the path, one every few metres, up to the configured length.
    private void Collect(IReadOnlyList<Vector3> path)
    {
        this.shown.Clear();
        var spacing = this.configuration.ObjectiveMinimapSpacing;
        var remaining = this.configuration.ObjectiveMinimapLength;
        var untilNext = spacing;
        for (var i = 1; i < path.Count && remaining > 0f; i++)
        {
            var from = path[i - 1];
            var segment = path[i] - from;
            var length = segment.Length();
            if (length <= float.Epsilon)
                continue;
            var direction = segment / length;
            var walked = 0f;
            while (walked + untilNext <= length && remaining > 0f)
            {
                walked += untilNext;
                remaining -= untilNext;
                untilNext = spacing;
                this.shown.Add(from + (direction * walked));
            }

            untilNext -= length - walked;
            remaining -= length - walked;
        }
    }

    private unsafe void Place(AgentMap* agent)
    {
        Restore(agent);
        var room = agent->MiniMapMarkers.Length - ReservedSlots - agent->MiniMapMarkerCount;
        var icon = (uint)this.configuration.ObjectiveMinimapIcon;
        var scale = this.configuration.ObjectiveMinimapScale;
        for (var i = 0; i < this.shown.Count && i < room; i++)
        {
            if (!agent->AddMiniMapMarker(this.shown[i], icon, scale))
                break;
        }

        this.countAfterOurs = agent->MiniMapMarkerCount;
        this.Placed = $"{Math.Min(this.shown.Count, Math.Max(0, room))} of {this.shown.Count} markers placed ({agent->MiniMapMarkers.Length} slots in the game, {agent->MiniMapMarkerCount} in use).";
    }

    /// <summary>How many markers the last refresh could place, for the settings window.</summary>
    public string Placed { get; private set; } = "No trail on the minimap right now.";

    private unsafe void Clear()
    {
        if (this.countAfterOurs < 0)
            return;
        this.countAfterOurs = -1;
        this.shownPath = null;
        this.shown.Clear();
        var agent = AgentMap.Instance();
        if (agent != null && this.clientState.IsLoggedIn)
            Restore(agent);
    }

    // Back to the game's own set of minimap markers, without ours.
    private static unsafe void Restore(AgentMap* agent)
    {
        agent->ResetMiniMapMarkers();
        agent->CreateMiniMapMarkers(false);
    }
}
