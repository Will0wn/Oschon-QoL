using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace OschonQoL;

/// <summary>One button on the rim of the minimap; a click opens the plugin's menu.</summary>
public sealed class MinimapMenu
{
    private const string MinimapAddon = "_NaviMap";
    private const string PopupId = "OschonQoLMenu";

    // The rim of the minimap, in the window's own unscaled units (the window is 218x218): the owner found it
    // by hand at 0.81 of the half window from its middle. Confirmed in game on 2026-12-12 once the on-screen
    // scale was used. The live map node (18) is only shown as a measurement.
    private const uint MapNodeId = 18;
    private static readonly Vector2 RimCentre = new(109f, 109f);
    private const float RimRadius = 88f;

    private readonly Configuration configuration;
    private readonly IGameGui gameGui;
    private readonly IClientState clientState;
    private readonly ITextureProvider textures;
    private readonly string iconPath;
    private readonly Action openSettings;
    private readonly Action openGoTo;
    private readonly Action openGlamour;

    public MinimapMenu(Configuration configuration, IGameGui gameGui, IClientState clientState, ITextureProvider textures, string iconPath, Action openSettings, Action openGoTo, Action openGlamour)
    {
        this.configuration = configuration;
        this.gameGui = gameGui;
        this.clientState = clientState;
        this.textures = textures;
        this.iconPath = iconPath;
        this.openSettings = openSettings;
        this.openGoTo = openGoTo;
        this.openGlamour = openGlamour;
    }

    /// <summary>What the button's position was worked out from, for the settings window.</summary>
    public string Measured { get; private set; } = "The minimap has not been measured yet.";

    public void Draw()
    {
        if (!this.configuration.MenuButtonEnabled || !this.clientState.IsLoggedIn)
            return;
        var minimap = this.gameGui.GetAddonByName(MinimapAddon);
        if (minimap.IsNull || !minimap.IsVisible)
            return;

        // The button sits on a circle around the middle of the minimap, at the configured angle
        // (0 = right, 90 = top, counter-clockwise).
        // Distance 1 puts the middle of the button on the rim of the round map.
        var size = this.configuration.MenuButtonSize;
        var (mapCentre, mapRadius) = MapCircle(minimap.Address);
        // The size on screen divided by the size in window units is the real scale: it includes the scale set
        // in the HUD layout, which the window's own Scale value did not show.
        var scale = minimap.Size.X > 0f ? minimap.ScaledSize.X / minimap.Size.X : minimap.Scale;
        var centre = minimap.Position + (RimCentre * scale);
        var radius = RimRadius * scale * this.configuration.MenuButtonDistance;
        this.Measured = $"window at {minimap.Position.X:0},{minimap.Position.Y:0} size {minimap.Size.X:0}x{minimap.Size.Y:0} scale {minimap.Scale:0.00} used {scale:0.00} "
            + $"scaled {minimap.ScaledSize.X:0}x{minimap.ScaledSize.Y:0}; live map node middle {mapCentre.X:0.0},{mapCentre.Y:0.0} radius {mapRadius:0.0}; "
            + $"viewport {ImGui.GetMainViewport().Pos.X:0},{ImGui.GetMainViewport().Pos.Y:0}";
        var angle = this.configuration.MenuButtonAngle * MathF.PI / 180f;
        var position = centre + new Vector2(MathF.Cos(angle) * radius, -MathF.Sin(angle) * radius) - new Vector2(size / 2f);

        ImGui.SetNextWindowPos(position);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0f);
        const ImGuiWindowFlags Flags = ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoBackground | ImGuiWindowFlags.NoMove
            | ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoNav;
        if (ImGui.Begin("###OschonQoLMenuButton", Flags))
        {
            var icon = this.textures.GetFromFile(this.iconPath).GetWrapOrEmpty();
            ImGui.Image(icon.Handle, new Vector2(size));
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip("Oschon QoL");
            if (ImGui.IsItemClicked(ImGuiMouseButton.Left) || ImGui.IsItemClicked(ImGuiMouseButton.Right))
                ImGui.OpenPopup(PopupId);

            ImGui.PopStyleVar(2);
            if (ImGui.BeginPopup(PopupId))
            {
                if (ImGui.MenuItem("Settings"))
                    this.openSettings();
                if (ImGui.MenuItem("Go to..."))
                    this.openGoTo();
                if (ImGui.MenuItem("Glamour advisor"))
                    this.openGlamour();
                ImGui.EndPopup();
            }
        }
        else
        {
            ImGui.PopStyleVar(2);
        }

        ImGui.End();
    }

    // Middle and radius of the map node as the live window reports them (zero when it is not found).
    private static unsafe (Vector2 Centre, float Radius) MapCircle(nint address)
    {
        var window = (AtkUnitBase*)address;
        var map = window == null ? null : window->GetNodeById(MapNodeId);
        if (map == null || map->Width == 0 || map->Height == 0)
            return (Vector2.Zero, 0f);
        var half = new Vector2(map->Width, map->Height) / 2f;
        return (new Vector2(map->X, map->Y) + half, MathF.Min(half.X, half.Y));
    }
}
