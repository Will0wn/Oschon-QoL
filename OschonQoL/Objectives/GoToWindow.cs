using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace OschonQoL.Objectives;

/// <summary>Pick a zone and map coordinates, press Track, and the objective tracker leads there.</summary>
public sealed class GoToWindow : Window
{
    // Map coordinates run from 1 to about 42 on a map at scale 1; the game shows them with one decimal.
    private const float MapUnits = 2048f;
    private const float MapCoordinateSpan = 41f;
    private const float MapHalf = 1024f;
    private const float MinCoordinate = 1f;
    private const float MaxCoordinate = 45f;
    private const int VisibleZones = 10;

    private readonly IDataManager data;
    private readonly IClientState clientState;
    private readonly ObjectiveSource source;
    private List<Zone>? zones;
    private Zone? selected;
    private string search = string.Empty;
    private float x = 20f;
    private float y = 20f;

    public GoToWindow(IDataManager data, IClientState clientState, ObjectiveSource source)
        : base("Go to###OschonQoLGoTo", ImGuiWindowFlags.AlwaysAutoResize)
    {
        this.data = data;
        this.clientState = clientState;
        this.source = source;
    }

    public override void OnOpen()
    {
        // Start from the zone the player is in.
        this.zones ??= this.ReadZones();
        this.selected = this.zones.FirstOrDefault(zone => zone.Territory == this.clientState.TerritoryType) ?? this.selected;
        this.search = string.Empty;
    }

    public override void Draw()
    {
        this.zones ??= this.ReadZones();

        ImGui.TextUnformatted("Location");
        ImGui.SetNextItemWidth(320f);
        ImGui.InputTextWithHint("##ZoneSearch", "Type to search a zone", ref this.search, 64);
        if (ImGui.BeginListBox("##Zones", new Vector2(320f, ImGui.GetTextLineHeightWithSpacing() * VisibleZones)))
        {
            foreach (var zone in this.zones)
            {
                if (this.search.Length > 0 && !zone.Name.Contains(this.search, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (ImGui.Selectable($"{zone.Name}##{zone.Territory}", ReferenceEquals(zone, this.selected)))
                    this.selected = zone;
            }

            ImGui.EndListBox();
        }

        ImGui.TextUnformatted("Coordinates, as the map shows them");
        ImGui.SetNextItemWidth(100f);
        ImGui.InputFloat("X", ref this.x, 0f, 0f, "%.1f");
        ImGui.SameLine();
        ImGui.SetNextItemWidth(100f);
        ImGui.InputFloat("Y", ref this.y, 0f, 0f, "%.1f");
        this.x = Math.Clamp(this.x, MinCoordinate, MaxCoordinate);
        this.y = Math.Clamp(this.y, MinCoordinate, MaxCoordinate);

        ImGui.Spacing();
        if (this.selected is null)
            ImGui.BeginDisabled();
        if (ImGui.Button("Track") && this.selected is { } target)
        {
            var position = new Vector3(ToWorld(this.x, target.Scale, target.OffsetX), 0f, ToWorld(this.y, target.Scale, target.OffsetY));
            this.source.Custom = new Objective(position, false, $"{target.Name} ({this.x:0.0}, {this.y:0.0})", target.Territory);
        }

        if (this.selected is null)
            ImGui.EndDisabled();

        ImGui.SameLine();
        if (this.source.Custom is null)
            ImGui.BeginDisabled();
        var stop = ImGui.Button("Stop tracking");
        if (this.source.Custom is null)
            ImGui.EndDisabled();
        else if (stop)
            this.source.Custom = null;

        if (this.source.Custom is { } tracked)
            ImGui.TextUnformatted("Tracking: " + tracked.Label);
    }

    // Map coordinate to world position, the reverse of what the game does to show coordinates.
    private static float ToWorld(float coordinate, float scale, float offset) =>
        ((((coordinate - 1f) * scale * MapUnits / MapCoordinateSpan) - MapHalf) / scale) - offset;

    // Every place with scenery and a map, one entry per name, sorted by name.
    private List<Zone> ReadZones()
    {
        var found = new Dictionary<string, Zone>(StringComparer.OrdinalIgnoreCase);
        foreach (var territory in this.data.GetExcelSheet<TerritoryType>())
        {
            var name = territory.PlaceName.ValueNullable?.Name.ToString();
            if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(territory.Bg.ToString()))
                continue;
            if (territory.Map.ValueNullable is not { } map || map.SizeFactor == 0 || found.ContainsKey(name))
                continue;
            found[name] = new Zone(territory.RowId, name, map.SizeFactor / 100f, map.OffsetX, map.OffsetY);
        }

        return found.Values.OrderBy(zone => zone.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private sealed record Zone(uint Territory, string Name, float Scale, float OffsetX, float OffsetY);
}
