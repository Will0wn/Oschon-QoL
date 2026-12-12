using System;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using OschonQoL.Crosshair;
using OschonQoL.Navigation;
using OschonQoL.SpamF;

namespace OschonQoL;

public sealed class SettingsWindow : Window
{
    private readonly Configuration configuration;
    private readonly CrosshairMode crosshairMode;
    private readonly SpamFFeature spamF;
    private readonly NavService navigation;
    private readonly Action save;

    /// <summary>Text shown under the menu button settings: what its position was worked out from.</summary>
    public Func<string>? MenuButtonMeasured { get; set; }
    private readonly KeyPicker toggleKey = new("ToggleKey", "Toggle key (tap)");
    private readonly KeyPicker spamKey = new("SpamFKey", "Key to press");
    private readonly KeyPicker confirmKey = new("SpamFConfirmKey", "The game's Confirm key");

    public SettingsWindow(Configuration configuration, CrosshairMode crosshairMode, SpamFFeature spamF, NavService navigation, Action save)
        : base("Oschon QoL###OschonQoLSettings", ImGuiWindowFlags.AlwaysAutoResize)
    {
        this.configuration = configuration;
        this.crosshairMode = crosshairMode;
        this.spamF = spamF;
        this.navigation = navigation;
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

        if (ImGui.BeginTabItem("Objective Tracker"))
        {
            changed |= this.DrawObjectives();
            ImGui.EndTabItem();
        }

        if (ImGui.BeginTabItem("Menu button"))
        {
            changed |= this.DrawMenuButton();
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

    // Small dots among the game's own map icons.
    private static readonly (int Icon, string Name)[] MinimapIcons =
    [
        (60424, "Orange dot"),
        (60422, "Red dot"),
        (60403, "Green dot"),
        (60421, "Blue dot"),
        (60444, "Grey dot"),
    ];

    private static string MinimapIconLabel(int icon)
    {
        foreach (var (known, name) in MinimapIcons)
        {
            if (known == icon)
                return name;
        }

        return "Icon " + icon;
    }

    private static string ObjectiveLabel(ObjectiveMode mode) => mode switch
    {
        ObjectiveMode.FlagOnly => "The flag on the map",
        ObjectiveMode.QuestOnly => "The nearest quest objective",
        _ => "Flag if there is one, otherwise the nearest quest objective",
    };

    // One button at the bottom of each tab.
    private static bool DrawReset(string id, Action reset)
    {
        ImGui.Separator();
        if (!ImGui.Button("Reset to defaults##" + id))
            return false;
        reset();
        return true;
    }

    private bool DrawMenuButton()
    {
        bool changed = false;

        ImGui.TextUnformatted("A button on the rim of the minimap. Click it to open the plugin's menu.");
        ImGui.Spacing();

        bool enabled = this.configuration.MenuButtonEnabled;
        if (ImGui.Checkbox("Show the button", ref enabled))
        {
            this.configuration.MenuButtonEnabled = enabled;
            changed = true;
        }

        float angle = this.configuration.MenuButtonAngle;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.SliderFloat("Position around the minimap (degrees)", ref angle, 0f, 360f, "%.0f"))
        {
            this.configuration.MenuButtonAngle = angle;
            changed = true;
        }

        float distance = this.configuration.MenuButtonDistance;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.SliderFloat("Distance from the middle", ref distance, 0.2f, 2f, "%.2f"))
        {
            this.configuration.MenuButtonDistance = distance;
            changed = true;
        }

        if (ImGui.Button("Auto adjust"))
        {
            this.configuration.MenuButtonDistance = Configuration.MenuButtonOnRim;
            changed = true;
        }

        ImGui.SameLine();
        ImGui.TextUnformatted("Puts the button on the rim of the map.");

        float size = this.configuration.MenuButtonSize;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.SliderFloat("Button size", ref size, 16f, 96f, "%.0f"))
        {
            this.configuration.MenuButtonSize = size;
            changed = true;
        }

        ImGui.TextUnformatted("With the button hidden, \"/oschon config\" still opens these settings.");
        if (this.MenuButtonMeasured is { } measured)
            ImGui.TextWrapped(measured());
        changed |= DrawReset("MenuButton", this.configuration.ResetMenuButton);

        return changed;
    }

    private bool DrawObjectives()
    {
        bool changed = false;

        ImGui.TextUnformatted("Shows the walking path to where you are going as dots on the ground,");
        ImGui.TextUnformatted("on the minimap, and a marker over the destination. To another zone it leads to the zone line.");
        ImGui.Spacing();

        bool enabled = this.configuration.ObjectiveEnabled;
        if (ImGui.Checkbox("Enabled##Objectives", ref enabled))
        {
            this.configuration.ObjectiveEnabled = enabled;
            changed = true;
        }

        ImGui.SetNextItemWidth(360f);
        if (ImGui.BeginCombo("Destination", ObjectiveLabel(this.configuration.ObjectiveMode)))
        {
            foreach (var mode in Enum.GetValues<ObjectiveMode>())
            {
                if (ImGui.Selectable(ObjectiveLabel(mode), mode == this.configuration.ObjectiveMode))
                {
                    this.configuration.ObjectiveMode = mode;
                    changed = true;
                }
            }

            ImGui.EndCombo();
        }

        bool trail = this.configuration.ObjectiveTrail;
        if (ImGui.Checkbox("Dots along the path", ref trail))
        {
            this.configuration.ObjectiveTrail = trail;
            changed = true;
        }

        bool marker = this.configuration.ObjectiveMarker;
        if (ImGui.Checkbox("Marker over the destination", ref marker))
        {
            this.configuration.ObjectiveMarker = marker;
            changed = true;
        }

        bool minimap = this.configuration.ObjectiveMinimap;
        if (ImGui.Checkbox("Trail on the minimap", ref minimap))
        {
            this.configuration.ObjectiveMinimap = minimap;
            changed = true;
        }

        ImGui.SetNextItemWidth(220f);
        if (ImGui.BeginCombo("Minimap marker", MinimapIconLabel(this.configuration.ObjectiveMinimapIcon)))
        {
            foreach (var (icon, _) in MinimapIcons)
            {
                if (ImGui.Selectable(MinimapIconLabel(icon), icon == this.configuration.ObjectiveMinimapIcon))
                {
                    this.configuration.ObjectiveMinimapIcon = icon;
                    changed = true;
                }
            }

            ImGui.EndCombo();
        }

        float minimapSpacing = this.configuration.ObjectiveMinimapSpacing;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.SliderFloat("Distance between minimap markers (m)", ref minimapSpacing, 2f, 50f, "%.0f"))
        {
            this.configuration.ObjectiveMinimapSpacing = minimapSpacing;
            changed = true;
        }

        int minimapScale = this.configuration.ObjectiveMinimapScale;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.SliderInt("Minimap marker scale (0 = default)", ref minimapScale, 0, 400))
        {
            this.configuration.ObjectiveMinimapScale = minimapScale;
            changed = true;
        }

        ImGui.Separator();

        float length = this.configuration.ObjectiveTrailLength;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.SliderFloat("Path length shown (m)", ref length, 10f, 500f, "%.0f"))
        {
            this.configuration.ObjectiveTrailLength = length;
            changed = true;
        }

        float spacing = this.configuration.ObjectiveDotSpacing;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.SliderFloat("Distance between dots (m)", ref spacing, 0.5f, 20f, "%.1f"))
        {
            this.configuration.ObjectiveDotSpacing = spacing;
            changed = true;
        }

        float dot = this.configuration.ObjectiveDotSize;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.SliderFloat("Dot size", ref dot, 1f, 20f, "%.1f"))
        {
            this.configuration.ObjectiveDotSize = dot;
            changed = true;
        }

        var colour = this.configuration.ObjectiveColor;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.ColorEdit4("Colour", ref colour))
        {
            this.configuration.ObjectiveColor = colour;
            changed = true;
        }

        ImGui.Separator();
        ImGui.TextUnformatted(this.navigation.Status);
        ImGui.TextUnformatted("The first visit to a zone takes up to a minute to map; later visits are instant.");
        if (ImGui.Button("Map this zone again"))
            this.navigation.Rebuild();

        changed |= DrawReset("Objectives", this.configuration.ResetObjectives);

        return changed;
    }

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

        changed |= DrawReset("SpamF", this.configuration.ResetSpamF);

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

        changed |= DrawReset("Crosshair", this.configuration.ResetCrosshair);

        return changed;
    }
}
