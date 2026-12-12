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

[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    /// <summary>How far the crosshair can be moved from the middle, in percent of the screen.</summary>
    public const float MaxOffsetPercent = 45f;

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
    public float CrosshairOffsetY { get; set; }

    public TargetingMode Targeting { get; set; } = TargetingMode.Off;

    public MouseLookInput Input { get; set; } = MouseLookInput.SendInput;

    public bool SpamFEnabled { get; set; } = true;

    /// <summary>Virtual key the player presses (0x46 = F).</summary>
    public int SpamFKey { get; set; } = 0x46;

    /// <summary>Virtual key bound to Confirm in the game (0x60 = numeric keypad 0, the game default).</summary>
    public int SpamFConfirmKey { get; set; } = 0x60;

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
    }
}
