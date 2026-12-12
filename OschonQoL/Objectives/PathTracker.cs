using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Dalamud.Plugin.Services;
using OschonQoL.Navigation;

namespace OschonQoL.Objectives;

/// <summary>The walking path from the player to the destination, kept up to date as both move.</summary>
public sealed class PathTracker : IDisposable
{
    // A flag has no height: look for walkable ground anywhere above or below it.
    private const float FlagVerticalReach = 2000f;
    private const float FlagHorizontalReach = 10f;
    private const float ObjectiveMovedDistance = 0.5f;

    // The tip is worked out again now and then: the list of unlocked aetherytes fills in a little after login.
    private const int NoticeLifetimeMilliseconds = 10000;

    private readonly Configuration configuration;
    private readonly IFramework framework;
    private readonly IClientState clientState;
    private readonly IObjectTable objects;
    private readonly NavService navigation;
    private readonly ObjectiveSource source;
    private readonly Func<uint, string> zoneName;
    private readonly AetheryteGuide aetherytes;
    private (uint From, uint To, bool ZonesKnown) noticeFor;
    private string? noWayNotice;
    private long noticeExpiresTick;

    private NavMesh? pathMesh;
    private Vector3 pathOrigin;
    private Vector3 pathTarget;
    private long nextSearchTick;
    private Task? search;

    public PathTracker(Configuration configuration, IFramework framework, IClientState clientState, IObjectTable objects, NavService navigation, ObjectiveSource source, Func<uint, string> zoneName, AetheryteGuide aetherytes)
    {
        this.configuration = configuration;
        this.framework = framework;
        this.clientState = clientState;
        this.objects = objects;
        this.navigation = navigation;
        this.source = source;
        this.zoneName = zoneName;
        this.aetherytes = aetherytes;
        framework.Update += this.OnUpdate;
    }

    /// <summary>The destination, or null when there is none in this zone.</summary>
    public Objective? Objective { get; private set; }

    /// <summary>What cannot be done right now, to tell the player, or null.</summary>
    public string? Notice { get; private set; }

    /// <summary>Where the destination is, on walkable ground when that is known.</summary>
    public Vector3 Destination { get; private set; }

    /// <summary>Points to walk through, from the player on. Null when no path is known.</summary>
    public IReadOnlyList<Vector3>? Path { get; private set; }

    /// <summary>True when the path stops before the destination because the ground does not connect.</summary>
    public bool Partial { get; private set; }

    public void Dispose() => this.framework.Update -= this.OnUpdate;

    private void OnUpdate(IFramework _)
    {
        var player = this.objects.LocalPlayer;
        var offInDuty = this.configuration.ObjectiveOffInDuty && this.navigation.InDuty;
        if (!this.configuration.ObjectiveEnabled || offInDuty || !this.clientState.IsLoggedIn || player is null)
        {
            this.Clear();
            return;
        }

        var territory = this.clientState.TerritoryType;
        var objective = this.source.Current(territory, player.Position);
        if (objective is null)
        {
            this.Clear();
            return;
        }

        this.Notice = null;
        if (objective.Value.Territory != territory)
        {
            // The destination is in another zone: lead to the zone line that gets closer to it.
            var zones = this.navigation.Zones;
            var exit = zones?.NextExit(territory, objective.Value.Territory, player.Position);
            if (exit is null)
            {
                this.Clear();
                this.Notice = zones is null
                    ? "Oschon QoL: reading how the zones connect..."
                    : this.NoWayNotice(territory, objective.Value, zones);
                return;
            }

            objective = new Objective(exit.Value.Position, true, "To " + this.zoneName(exit.Value.Destination), territory);
        }

        this.Objective = objective;
        var mesh = this.navigation.Mesh;
        if (mesh is null || this.navigation.Territory != territory)
        {
            // No map yet: the destination can still be shown, without a path.
            this.Destination = objective.Value.Position;
            this.Path = null;
            this.pathMesh = null;
            return;
        }

        var origin = player.Position;
        var target = objective.Value.Position;
        var stale = !ReferenceEquals(mesh, this.pathMesh)
            || Vector3.Distance(target, this.pathTarget) > ObjectiveMovedDistance
            || Vector3.Distance(origin, this.pathOrigin) > this.configuration.ObjectiveRepathDistance;
        if (!stale || this.search is { IsCompleted: false } || Environment.TickCount64 < this.nextSearchTick)
            return;

        this.pathMesh = mesh;
        this.pathOrigin = origin;
        this.pathTarget = target;
        this.nextSearchTick = Environment.TickCount64 + this.configuration.ObjectiveRepathMilliseconds;
        var hasHeight = objective.Value.HasHeight;
        this.search = Task.Run(() => this.Search(mesh, origin, target, hasHeight));
    }

    // "No way on foot", with the aetheryte to teleport to when the player has a useful one. Worked out once
    // per pair of zones, not every frame.
    private string NoWayNotice(uint territory, Objective objective, ZoneGraph zones)
    {
        var key = (territory, objective.Territory, true);
        if (this.noWayNotice is not null && this.noticeFor == key && Environment.TickCount64 < this.noticeExpiresTick)
            return this.noWayNotice;

        var text = $"Oschon QoL: no way on foot from here to {this.zoneName(objective.Territory)}.";
        if (this.aetherytes.Suggest(objective.Territory, objective.Position, zones) is { } tip)
        {
            text += tip.Territory == objective.Territory
                ? $" Tip: teleport to {tip.Name}."
                : $" Tip: teleport to {tip.Name} ({this.zoneName(tip.Territory)}) and walk from there.";
        }

        this.noticeFor = key;
        this.noWayNotice = text;
        this.noticeExpiresTick = Environment.TickCount64 + NoticeLifetimeMilliseconds;
        return text;
    }

    private void Search(NavMesh mesh, Vector3 origin, Vector3 target, bool hasHeight)
    {
        var destination = hasHeight ? target : mesh.Snap(target, FlagHorizontalReach, FlagVerticalReach) ?? target;
        var path = mesh.FindPath(origin, destination, out var partial);
        this.Destination = destination;
        this.Partial = partial;
        this.Path = path;
    }

    private void Clear()
    {
        this.Notice = null;
        this.Objective = null;
        this.Path = null;
        this.pathMesh = null;
    }
}
