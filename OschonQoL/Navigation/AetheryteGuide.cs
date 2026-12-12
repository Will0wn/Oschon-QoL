using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace OschonQoL.Navigation;

/// <summary>An aetheryte worth teleporting to.</summary>
/// <param name="Name">Its name, as the teleport window shows it.</param>
/// <param name="Territory">Territory it stands in.</param>
public readonly record struct AetheryteTip(string Name, uint Territory);

/// <summary>
/// Picks the aetheryte to teleport to for a destination: one the player has unlocked, in the destination's
/// zone or as few zone lines away from it as possible.
/// </summary>
public sealed class AetheryteGuide
{
    // In the MapMarker sheet, markers of this type are aetherytes and their key is the aetheryte's row.
    private const byte AetheryteMarkerType = 3;
    private const float MapHalf = 1024f;

    private readonly IDataManager data;
    private readonly IAetheryteList unlocked;
    private Dictionary<uint, Place>? places;

    public AetheryteGuide(IDataManager data, IAetheryteList unlocked)
    {
        this.data = data;
        this.unlocked = unlocked;
    }

    /// <summary>Call on the game thread. Null when no unlocked aetheryte gets closer on foot.</summary>
    public AetheryteTip? Suggest(uint territory, Vector3 destination, ZoneGraph? zones)
    {
        this.places ??= this.ReadPlaces();

        Place? best = null;
        var bestHops = int.MaxValue;
        var bestDistance = float.MaxValue;
        for (var i = 0; i < this.unlocked.Length; i++)
        {
            var entry = this.unlocked[i];
            if (entry is null || !this.places.TryGetValue(entry.AetheryteId, out var place))
                continue;
            var hops = place.Territory == territory ? 0 : zones?.HopsBetween(place.Territory, territory) ?? -1;
            if (hops < 0)
                continue;

            // Inside the destination's zone the nearest one wins; further away, fewer zone lines win.
            var distance = hops == 0 ? Vector2.Distance(place.Position, new Vector2(destination.X, destination.Z)) : 0f;
            if (hops > bestHops || (hops == bestHops && distance >= bestDistance))
                continue;
            best = place;
            bestHops = hops;
            bestDistance = distance;
        }

        return best is null ? null : new AetheryteTip(best.Name, best.Territory);
    }

    // Every real aetheryte (not the aethernet shards of a city) with its place on its zone's map.
    private Dictionary<uint, Place> ReadPlaces()
    {
        var found = new Dictionary<uint, Place>();
        var markers = this.data.GetSubrowExcelSheet<MapMarker>();
        foreach (var aetheryte in this.data.GetExcelSheet<Aetheryte>())
        {
            if (!aetheryte.IsAetheryte || aetheryte.Territory.ValueNullable is not { } territory || territory.Map.ValueNullable is not { } map)
                continue;
            var name = aetheryte.PlaceName.ValueNullable?.Name.ToString();
            if (string.IsNullOrEmpty(name) || map.SizeFactor == 0 || !markers.HasRow(map.MapMarkerRange))
                continue;

            var scale = map.SizeFactor / 100f;
            foreach (var marker in markers.GetRow(map.MapMarkerRange).Where(m => m.DataType == AetheryteMarkerType && m.DataKey.RowId == aetheryte.RowId))
            {
                var position = new Vector2(((marker.X - MapHalf) / scale) - map.OffsetX, ((marker.Y - MapHalf) / scale) - map.OffsetY);
                found[aetheryte.RowId] = new Place(name, territory.RowId, position);
                break;
            }
        }

        return found;
    }

    private sealed record Place(string Name, uint Territory, Vector2 Position);
}
