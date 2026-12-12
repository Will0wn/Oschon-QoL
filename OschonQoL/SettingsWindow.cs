using System;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using OschonQoL.Crosshair;
using OschonQoL.SpamF;

namespace OschonQoL;

public sealed class SettingsWindow : Window
{
    private readonly Configuration configuration;
    private readonly CrosshairMode crosshairMode;
    private readonly SpamFFeature spamF;
    private readonly Action save;
    private readonly KeyPicker toggleKey = new("ToggleKey", "Toggle key (tap)");
    private readonly KeyPicker spamKey = new("SpamFKey", "Key to press");
    private readonly KeyPicker confirmKey = new("SpamFConfirmKey", "The game's Confirm key");

    public SettingsWindow(Configuration configuration, CrosshairMode crosshairMode, SpamFFeature spamF, Action save)
        : base("Oschon QoL###OschonQoLSettings", ImGuiWindowFlags.AlwaysAutoResize)
    {
        this.configuration = configuration;
        this.crosshairMode = crosshairMode;
        this.spamF = spamF;
        this.save = save;
    }

    public override void OnClose()
    {
        this.toggleKey.Cancel();
        this.spamKey.Cancel();
        this.confirmKey.Cancel();
    }

    public override void Draw()
    {
        if (!ImGui.BeginTabBar("OschonQoLCategories"))
            return;

        bool changed = false;

        if (ImGui.BeginTabItem("Crosshair mode"))
        {
            changed |= this.DrawCrosshair();
            ImGui.EndTabItem();
        }

        if (ImGui.BeginTabItem("Spam F"))
        {
            changed |= this.DrawSpamF();
            ImGui.EndTabItem();
        }

        ImGui.EndTabBar();

        if (changed)
        {
            this.configuration.Validate();
            this.save();
        }
    }

    private static string TargetingLabel(TargetingMode mode) => mode switch
    {
        TargetingMode.Click => "Left click: target under the crosshair",
        TargetingMode.Aim => "Aim: enemy under the crosshair",
        _ => "Off",
    };

    private bool DrawSpamF()
    {
        bool changed = false;

        ImGui.TextUnformatted("Press the key to talk to the nearest NPC, go on through dialogs,");
        ImGui.TextUnformatted("accept and hand in quests. It does nothing when the game asks you to choose.");
        ImGui.Separator();

        bool enabled = this.configuration.SpamFEnabled;
        if (ImGui.Checkbox("Enabled", ref enabled))
        {
            this.configuration.SpamFEnabled = enabled;
            changed = true;
        }

        int key = this.configuration.SpamFKey;
        if (this.spamKey.Draw(ref key, out bool pressed))
        {
            this.configuration.SpamFKey = key;
            changed = true;
        }

        // The press that chose a key must not also fire the feature.
        if (pressed)
            this.spamF.IgnoreCurrentPress();

        int confirm = this.configuration.SpamFConfirmKey;
        if (this.confirmKey.Draw(ref confirm, out _))
        {
            this.configuration.SpamFConfirmKey = confirm;
            changed = true;
        }

        return changed;
    }

    private bool DrawCrosshair()
    {
        bool changed = false;

        int toggle = this.configuration.ToggleKey;
        if (this.toggleKey.Draw(ref toggle, out bool pressed))
        {
            this.configuration.ToggleKey = toggle;
            changed = true;
        }

        // The press that chose a key must not also toggle the mode.
        if (pressed)
            this.crosshairMode.IgnoreCurrentPress();

        bool exitOnEscape = this.configuration.ExitOnEscape;
        if (ImGui.Checkbox("Esc also leaves crosshair mode", ref exitOnEscape))
        {
            this.configuration.ExitOnEscape = exitOnEscape;
            changed = true;
        }

        int tap = this.configuration.TapMaxMilliseconds;
        if (ImGui.SliderInt("Tap time (ms)", ref tap, 50, 1000))
        {
            this.configuration.TapMaxMilliseconds = tap;
            changed = true;
        }

        float size = this.configuration.CrosshairSize;
        if (ImGui.SliderFloat("Crosshair size", ref size, 16f, 256f, "%.0f px"))
        {
            this.configuration.CrosshairSize = size;
            changed = true;
        }

        float opacity = this.configuration.CrosshairOpacity;
        if (ImGui.SliderFloat("Crosshair opacity", ref opacity, 0.05f, 1f, "%.2f"))
        {
            this.configuration.CrosshairOpacity = opacity;
            changed = true;
        }

        float offsetX = this.configuration.CrosshairOffsetX;
        if (ImGui.SliderFloat("Horizontal offset", ref offsetX, -Configuration.MaxOffsetPercent, Configuration.MaxOffsetPercent, "%.1f %%"))
        {
            this.configuration.CrosshairOffsetX = offsetX;
            changed = true;
        }

        float offsetY = this.configuration.CrosshairOffsetY;
        if (ImGui.SliderFloat("Height", ref offsetY, -Configuration.MaxOffsetPercent, Configuration.MaxOffsetPercent, "%.1f %%"))
        {
            this.configuration.CrosshairOffsetY = offsetY;
            changed = true;
        }

        float tolerance = this.configuration.TargetTolerance;
        if (ImGui.SliderFloat("Target tolerance", ref tolerance, 0f, 100f, "%.0f px"))
        {
            this.configuration.TargetTolerance = tolerance;
            changed = true;
        }

        if (ImGui.BeginCombo("Targeting", TargetingLabel(this.configuration.Targeting)))
        {
            foreach (var targeting in Enum.GetValues<TargetingMode>())
            {
                if (ImGui.Selectable(TargetingLabel(targeting), targeting == this.configuration.Targeting))
                {
                    this.configuration.Targeting = targeting;
                    changed = true;
                }
            }

            ImGui.EndCombo();
        }

        if (ImGui.BeginCombo("Camera input", this.configuration.Input.ToString()))
        {
            foreach (var input in Enum.GetValues<MouseLookInput>())
            {
                if (ImGui.Selectable(input.ToString(), input == this.configuration.Input))
                {
                    this.configuration.Input = input;
                    changed = true;
                }
            }

            ImGui.EndCombo();
        }

        return changed;
    }
}
