using System.Numerics;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;

namespace OschonQoL.Objectives;

/// <summary>Where the player wants to go.</summary>
/// <param name="Position">World position. For a map flag the height is not known: see <paramref name="HasHeight"/>.</param>
/// <param name="HasHeight">False when only the horizontal position is known.</param>
/// <param name="Label">Name to show, may be empty.</param>
/// <param name="Territory">Territory the position is in.</param>
public readonly record struct Objective(Vector3 Position, bool HasHeight, string Label, uint Territory);

/// <summary>Reads the destination from the game: the flag on the map, or the objective of a tracked quest.</summary>
public sealed class ObjectiveSource
{
    private readonly Configuration configuration;

    public ObjectiveSource(Configuration configuration) => this.configuration = configuration;

    /// <summary>A destination picked by the player in the Go to window: it wins over the flag and the quests.</summary>
    public Objective? Custom { get; set; }

    /// <summary>The destination, in this territory or another, or null when there is none.</summary>
    public unsafe Objective? Current(uint territory, Vector3 player)
    {
        if (this.Custom is { } custom)
        {
            // Its height is not known: start looking from the player's own.
            return custom with { Position = new Vector3(custom.Position.X, player.Y, custom.Position.Z) };
        }

        var mode = this.configuration.ObjectiveMode;
        if (mode != ObjectiveMode.QuestOnly && Flag(territory, player) is { } flag)
            return flag;
        if (mode != ObjectiveMode.FlagOnly && NearestQuest(territory, player) is { } quest)
            return quest;
        return null;
    }

    private static unsafe Objective? Flag(uint territory, Vector3 player)
    {
        var agent = AgentMap.Instance();
        if (agent == null || agent->FlagMarkerCount == 0)
            return null;
        var flag = agent->FlagMapMarkers[0];
        return new Objective(new Vector3(flag.XFloat, player.Y, flag.YFloat), false, "Flag", flag.TerritoryId);
    }

    private static unsafe Objective? NearestQuest(uint territory, Vector3 player)
    {
        var map = Map.Instance();
        if (map == null)
            return null;

        // The nearest objective in this territory; failing that, the first one found elsewhere.
        Objective? best = null;
        Objective? elsewhere = null;
        var bestDistance = float.MaxValue;
        foreach (ref var quest in map->QuestMarkers)
        {
            if (!quest.ShouldRender)
                continue;
            foreach (ref var marker in quest.MarkerData.AsSpan())
            {
                if (marker.TerritoryTypeId != territory)
                {
                    elsewhere ??= new Objective(marker.Position, true, quest.Label.ToString(), marker.TerritoryTypeId);
                    continue;
                }

                var distance = Vector3.DistanceSquared(marker.Position, player);
                if (distance >= bestDistance)
                    continue;
                bestDistance = distance;
                best = new Objective(marker.Position, true, quest.Label.ToString(), territory);
            }
        }

        return best ?? elsewhere;
    }
}
