using System;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Plugin.Services;

namespace OschonQoL.Crosshair;

/// <summary>
/// Crosshair mode: while it is on, the camera follows the mouse and the
/// crosshair is shown. A tap of the toggle key turns it on and off.
/// </summary>
public sealed class CrosshairMode : IDisposable
{
    private readonly Configuration configuration;
    private readonly IFramework framework;
    private readonly IClientState clientState;
    private readonly ICondition condition;
    private readonly MouseLook mouseLook = new();
    private readonly TapDetector tap = new();
    private bool escapeWasDown;

    public CrosshairMode(Configuration configuration, IFramework framework, IClientState clientState, ICondition condition)
    {
        this.configuration = configuration;
        this.framework = framework;
        this.clientState = clientState;
        this.condition = condition;
        this.framework.Update += this.OnUpdate;
    }

    /// <summary>The player turned the mode on.</summary>
    public bool Active { get; private set; }

    /// <summary>The mode is on and the camera is really following the mouse right now.</summary>
    public bool Engaged { get; private set; }

    public void Toggle() => this.Active = !this.Active;

    /// <summary>The key being held was pressed for something else (choosing the toggle key): do not count it.</summary>
    public void IgnoreCurrentPress() => this.tap.Reset();

    public void Dispose()
    {
        this.framework.Update -= this.OnUpdate;
        this.mouseLook.Release();
    }

    private void OnUpdate(IFramework _)
    {
        bool focused = this.mouseLook.IsGameFocused;

        if (!this.clientState.IsLoggedIn)
            this.Active = false;

        if (!focused || GameWindow.IsTyping())
            this.tap.Reset();
        else if (this.tap.Update(this.configuration.ToggleKey, this.configuration.TapMaxMilliseconds))
            this.Toggle();

        // Esc leaves the mode; the game still gets the key and does what it always does with it.
        bool escapeDown = focused && MouseLook.IsKeyDown(KeyNames.Escape);
        if (escapeDown && !this.escapeWasDown && this.configuration.ExitOnEscape)
            this.Active = false;

        this.escapeWasDown = escapeDown;

        this.Engaged = this.Active && focused && !this.IsSuspended();
        if (this.Engaged)
            this.mouseLook.Refresh(this.configuration.Input);
        else
            this.mouseLook.Release();
    }

    /// <summary>Moments when the game owns the camera: the mode waits, it does not turn off.</summary>
    private bool IsSuspended() =>
        this.condition[ConditionFlag.WatchingCutscene]
        || this.condition[ConditionFlag.OccupiedInCutSceneEvent]
        || this.condition[ConditionFlag.BetweenAreas];
}
