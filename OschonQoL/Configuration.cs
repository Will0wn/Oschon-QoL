using System;
using Dalamud.Configuration;

namespace OschonQoL;

/// <summary>How the "hold the camera button" input reaches the game.</summary>
public enum MouseLookInput
{
    /// <summary>System-wide synthetic input (what an external macro tool does).</summary>
    SendInput,

    /// <summary>Window messages posted to the game window only.</summary>
    WindowMessage,
}

/// <summary>How crosshair mode picks a target.</summary>
public enum TargetingMode
{
    /// <summary>The crosshair only shows what is under it.</summary>
    Off,

    /// <summary>A left click targets what is under the crosshair.</summary>
    Click,

    /// <summary>The enemy under the crosshair is targeted by itself.</summary>
    Aim,
}

/// <summary>What the objective tracker leads to.</summary>
public enum ObjectiveMode
{
    /// <summary>The flag on the map when there is one, otherwise the nearest objective of a tracked quest.</summary>
    Auto,

    FlagOnly,

    QuestOnly,
}

/// <summary>How the dots on the ground look.</summary>
public enum GroundDotStyle
{
    /// <summary>Plain filled dots.</summary>
    Dots,

    /// <summary>Glowing motes with light flowing towards the destination.</summary>
    Glow,
}

[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    /// <summary>How far the crosshair can be moved from the middle, in percent of the screen.</summary>
    public const float MaxOffsetPercent = 45f;

    /// <summary>Menu button distance that puts it on the rim of the round map.</summary>
    public const float MenuButtonOnRim = 1f;

    public int Version { get; set; } = 1;

    /// <summary>Virtual key that enters and leaves crosshair mode with a tap (0x12 = Alt).</summary>
    public int ToggleKey { get; set; } = 0x12;

    /// <summary>Esc also leaves crosshair mode.</summary>
    public bool ExitOnEscape { get; set; } = true;

    /// <summary>Longest press, in milliseconds, still counted as a tap.</summary>
    public int TapMaxMilliseconds { get; set; } = 300;

    /// <summary>Crosshair side on screen, in pixels.</summary>
    public float CrosshairSize { get; set; } = 64f;

    /// <summary>Crosshair opacity, 0 to 1.</summary>
    public float CrosshairOpacity { get; set; } = 0.9f;

    /// <summary>Extra pixels around a target that still count as "under the crosshair".</summary>
    public float TargetTolerance { get; set; } = 12f;

    /// <summary>Crosshair shift to the right, in percent of the screen width (negative = left).</summary>
    public float CrosshairOffsetX { get; set; }

    /// <summary>Crosshair shift upwards, in percent of the screen height (negative = down).</summary>
    public float CrosshairOffsetY { get; set; } = 5f;

    public TargetingMode Targeting { get; set; } = TargetingMode.Aim;

    public MouseLookInput Input { get; set; } = MouseLookInput.SendInput;

    public bool SpamFEnabled { get; set; } = true;

    /// <summary>Virtual key the player presses (0x46 = F).</summary>
    public int SpamFKey { get; set; } = 0x46;

    /// <summary>Virtual key bound to Confirm in the game (0x60 = numeric keypad 0, the game default).</summary>
    public int SpamFConfirmKey { get; set; } = 0x60;

    /// <summary>The plugin's button on the rim of the minimap.</summary>
    public bool MenuButtonEnabled { get; set; } = true;

    /// <summary>Where on the rim, in degrees: 0 = right, 90 = top, counter-clockwise.</summary>
    public float MenuButtonAngle { get; set; } = 224f;

    /// <summary>Distance from the middle of the round map, in map radii: <see cref="MenuButtonOnRim"/> is on its rim.</summary>
    public float MenuButtonDistance { get; set; } = MenuButtonOnRim;

    /// <summary>Button side, in pixels.</summary>
    public float MenuButtonSize { get; set; } = 32f;

    public bool ObjectiveEnabled { get; set; } = true;

    public ObjectiveMode ObjectiveMode { get; set; } = ObjectiveMode.Auto;

    /// <summary>No tracking and no zone mapping inside instanced duties (dungeons, trials, raids, PvP).</summary>
    public bool ObjectiveOffInDuty { get; set; } = true;

    /// <summary>Dots on the ground along the walking path. Off unless the player turns it on.</summary>
    public bool ObjectiveTrail { get; set; }

    /// <summary>Marker over the destination, or on the screen edge towards it.</summary>
    public bool ObjectiveMarker { get; set; } = true;

    public GroundDotStyle ObjectiveDotStyle { get; set; } = GroundDotStyle.Glow;

    /// <summary>Length of the destination pointer, in pixels.</summary>
    public float ObjectiveMarkerSize { get; set; } = 30f;

    /// <summary>How far ahead the dots go, in metres.</summary>
    public float ObjectiveTrailLength { get; set; } = 80f;

    /// <summary>Metres between two dots.</summary>
    public float ObjectiveDotSpacing { get; set; } = 10f;

    /// <summary>Dot radius, in pixels.</summary>
    public float ObjectiveDotSize { get; set; } = 3.5f;

    public System.Numerics.Vector4 ObjectiveColor { get; set; } = new(1f, 0.82f, 0.25f, 0.95f);

    /// <summary>The path as a row of small markers on the minimap.</summary>
    public bool ObjectiveMinimap { get; set; } = true;

    /// <summary>Game icon used for each marker of the minimap trail (60403 = small green dot).</summary>
    public int ObjectiveMinimapIcon { get; set; } = 60403;

    /// <summary>Scale handed to the game for those markers (0 = the game's default size).</summary>
    public int ObjectiveMinimapScale { get; set; }

    /// <summary>Metres between two markers of the minimap trail.</summary>
    public float ObjectiveMinimapSpacing { get; set; } = 16f;

    /// <summary>How far ahead the minimap trail goes, in metres.</summary>
    public float ObjectiveMinimapLength { get; set; } = 200f;

    /// <summary>Shortest pause between two refreshes of the minimap trail, in milliseconds.</summary>
    public int ObjectiveMinimapMilliseconds { get; set; } = 1000;

    /// <summary>The path is searched again after the player walked this far, in metres.</summary>
    public float ObjectiveRepathDistance { get; set; } = 3f;

    /// <summary>Shortest pause between two path searches, in milliseconds.</summary>
    public int ObjectiveRepathMilliseconds { get; set; } = 250;

    /// <summary>Puts the Crosshair settings back to what a fresh install has.</summary>
    public void ResetCrosshair()
    {
        var fresh = new Configuration();
        ToggleKey = fresh.ToggleKey;
        ExitOnEscape = fresh.ExitOnEscape;
        TapMaxMilliseconds = fresh.TapMaxMilliseconds;
        CrosshairSize = fresh.CrosshairSize;
        CrosshairOpacity = fresh.CrosshairOpacity;
        TargetTolerance = fresh.TargetTolerance;
        CrosshairOffsetX = fresh.CrosshairOffsetX;
        CrosshairOffsetY = fresh.CrosshairOffsetY;
        Targeting = fresh.Targeting;
        Input = fresh.Input;
    }

    /// <summary>Puts the SpamF settings back to what a fresh install has.</summary>
    public void ResetSpamF()
    {
        var fresh = new Configuration();
        SpamFEnabled = fresh.SpamFEnabled;
        SpamFKey = fresh.SpamFKey;
        SpamFConfirmKey = fresh.SpamFConfirmKey;
    }

    /// <summary>Puts the Objectives settings back to what a fresh install has.</summary>
    public void ResetObjectives()
    {
        var fresh = new Configuration();
        ObjectiveEnabled = fresh.ObjectiveEnabled;
        ObjectiveMode = fresh.ObjectiveMode;
        ObjectiveOffInDuty = fresh.ObjectiveOffInDuty;
        ObjectiveTrail = fresh.ObjectiveTrail;
        ObjectiveDotStyle = fresh.ObjectiveDotStyle;
        ObjectiveMarker = fresh.ObjectiveMarker;
        ObjectiveMarkerSize = fresh.ObjectiveMarkerSize;
        ObjectiveTrailLength = fresh.ObjectiveTrailLength;
        ObjectiveDotSpacing = fresh.ObjectiveDotSpacing;
        ObjectiveDotSize = fresh.ObjectiveDotSize;
        ObjectiveColor = fresh.ObjectiveColor;
        ObjectiveMinimap = fresh.ObjectiveMinimap;
        ObjectiveMinimapIcon = fresh.ObjectiveMinimapIcon;
        ObjectiveMinimapScale = fresh.ObjectiveMinimapScale;
        ObjectiveMinimapSpacing = fresh.ObjectiveMinimapSpacing;
        ObjectiveMinimapLength = fresh.ObjectiveMinimapLength;
        ObjectiveMinimapMilliseconds = fresh.ObjectiveMinimapMilliseconds;
        ObjectiveRepathDistance = fresh.ObjectiveRepathDistance;
        ObjectiveRepathMilliseconds = fresh.ObjectiveRepathMilliseconds;
    }

    /// <summary>Puts the MenuButton settings back to what a fresh install has.</summary>
    public void ResetMenuButton()
    {
        var fresh = new Configuration();
        MenuButtonEnabled = fresh.MenuButtonEnabled;
        MenuButtonAngle = fresh.MenuButtonAngle;
        MenuButtonDistance = fresh.MenuButtonDistance;
        MenuButtonSize = fresh.MenuButtonSize;
    }

    /// <summary>Clamp values read from the file to a usable range.</summary>
    public void Validate()
    {
        if (ToggleKey is < 1 or > 254) ToggleKey = 0x12;
        TapMaxMilliseconds = Math.Clamp(TapMaxMilliseconds, 50, 2000);
        CrosshairSize = Math.Clamp(CrosshairSize, 8f, 512f);
        CrosshairOpacity = Math.Clamp(CrosshairOpacity, 0.05f, 1f);
        TargetTolerance = Math.Clamp(TargetTolerance, 0f, 200f);
        CrosshairOffsetX = Math.Clamp(CrosshairOffsetX, -MaxOffsetPercent, MaxOffsetPercent);
        CrosshairOffsetY = Math.Clamp(CrosshairOffsetY, -MaxOffsetPercent, MaxOffsetPercent);
        if (!Enum.IsDefined(Targeting)) Targeting = TargetingMode.Off;
        if (!Enum.IsDefined(Input)) Input = MouseLookInput.SendInput;
        if (SpamFKey is < 1 or > 254) SpamFKey = 0x46;
        if (SpamFConfirmKey is < 1 or > 254) SpamFConfirmKey = 0x60;
        MenuButtonAngle = Math.Clamp(MenuButtonAngle, 0f, 360f);
        MenuButtonDistance = Math.Clamp(MenuButtonDistance, 0.2f, 2f);
        MenuButtonSize = Math.Clamp(MenuButtonSize, 16f, 96f);
        if (!Enum.IsDefined(ObjectiveMode)) ObjectiveMode = ObjectiveMode.Auto;
        if (!Enum.IsDefined(ObjectiveDotStyle)) ObjectiveDotStyle = GroundDotStyle.Glow;
        ObjectiveTrailLength = Math.Clamp(ObjectiveTrailLength, 10f, 500f);
        ObjectiveDotSpacing = Math.Clamp(ObjectiveDotSpacing, 0.5f, 20f);
        ObjectiveDotSize = Math.Clamp(ObjectiveDotSize, 1f, 20f);
        ObjectiveMarkerSize = Math.Clamp(ObjectiveMarkerSize, 10f, 120f);
        if (ObjectiveMinimapIcon is < 1 or > 999999) ObjectiveMinimapIcon = 60403;
        ObjectiveMinimapScale = Math.Clamp(ObjectiveMinimapScale, 0, 400);
        ObjectiveMinimapSpacing = Math.Clamp(ObjectiveMinimapSpacing, 2f, 50f);
        ObjectiveMinimapLength = Math.Clamp(ObjectiveMinimapLength, 20f, 1000f);
        ObjectiveMinimapMilliseconds = Math.Clamp(ObjectiveMinimapMilliseconds, 200, 10000);
        ObjectiveRepathDistance = Math.Clamp(ObjectiveRepathDistance, 0.5f, 50f);
        ObjectiveRepathMilliseconds = Math.Clamp(ObjectiveRepathMilliseconds, 50, 5000);
    }
}
