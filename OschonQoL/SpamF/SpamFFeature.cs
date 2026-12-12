using System;
using Dalamud.Plugin.Services;
using OschonQoL.Crosshair;

namespace OschonQoL.SpamF;

/// <summary>
/// Spam F: each press of the key sends the game's Confirm key, which talks to
/// the nearest NPC, goes on through dialogs and accepts or hands in quests.
/// When the game asks the player to choose, the key does nothing: choices
/// stay the player's.
/// </summary>
public sealed class SpamFFeature : IDisposable
{
    private const int VkShift = 0x10;
    private const int VkControl = 0x11;
    private const int VkAlt = 0x12;

    /// <summary>Game windows that ask for a choice or for items.</summary>
    private static readonly string[] ChoiceAddons =
    [
        "SelectString",
        "SelectIconString",
        "CutSceneSelectString",
        "SelectYesno",
        "Request",
    ];

    private readonly Configuration configuration;
    private readonly IFramework framework;
    private readonly IClientState clientState;
    private readonly IGameGui gameGui;
    private bool wasDown;

    /// <summary>Confirm key sent on the last frame and still to be released, or 0.</summary>
    private int keyToRelease;

    public SpamFFeature(Configuration configuration, IFramework framework, IClientState clientState, IGameGui gameGui)
    {
        this.configuration = configuration;
        this.framework = framework;
        this.clientState = clientState;
        this.gameGui = gameGui;
        this.framework.Update += this.OnUpdate;
    }

    /// <summary>The key being held was pressed for something else (choosing the key): do not count it.</summary>
    public void IgnoreCurrentPress() => this.wasDown = true;

    public void Dispose()
    {
        this.framework.Update -= this.OnUpdate;
        this.ReleaseKey();
    }

    private static bool IsModifierDown() =>
        MouseLook.IsKeyDown(VkShift) || MouseLook.IsKeyDown(VkControl) || MouseLook.IsKeyDown(VkAlt);

    private void OnUpdate(IFramework _)
    {
        this.ReleaseKey();

        bool down = MouseLook.IsKeyDown(this.configuration.SpamFKey);
        bool pressed = down && !this.wasDown;
        this.wasDown = down;

        if (!pressed || !this.configuration.SpamFEnabled || !this.clientState.IsLoggedIn)
            return;

        if (!GameWindow.IsFocused || GameWindow.IsTyping() || IsModifierDown() || this.IsChoiceOpen())
            return;

        GameWindow.PostKey(this.configuration.SpamFConfirmKey, down: true);
        this.keyToRelease = this.configuration.SpamFConfirmKey;
    }

    private void ReleaseKey()
    {
        if (this.keyToRelease == 0)
            return;

        GameWindow.PostKey(this.keyToRelease, down: false);
        this.keyToRelease = 0;
    }

    private bool IsChoiceOpen()
    {
        foreach (string name in ChoiceAddons)
        {
            var addon = this.gameGui.GetAddonByName(name);
            if (!addon.IsNull && addon.IsVisible)
                return true;
        }

        return false;
    }
}
