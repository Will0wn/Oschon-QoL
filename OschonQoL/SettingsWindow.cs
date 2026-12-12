using System;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using OschonQoL.Crosshair;
using OschonQoL.Glamour;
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

    /// <summary>The glamour advisor behind the Glamour tab.</summary>
    public GlamourAdvisor? Glamour { get; set; }

    private System.Collections.Generic.List<GlamourEntry>? glamourEntries;

    /// <summary>Text shown under the menu button settings: what its position was worked out from.</summary>
    public Func<string>? MenuButtonMeasured { get; set; }

    /// <summary>Text shown under the minimap trail settings: how many markers could be placed.</summary>
    public Func<string>? MinimapTrailPlaced { get; set; }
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

        if (this.Glamour is not null && ImGui.BeginTabItem("Glamour"))
        {
            this.DrawGlamour(this.Glamour);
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

    private static readonly System.Numerics.Vector4 SectionColour = new(1f, 0.82f, 0.25f, 1f);

    // Small dots among the game's own map icons.
    private static readonly (int Icon, string Name)[] MinimapIcons =
    [
        (60403, "Green dot"),
        (60424, "Orange dot"),
        (60422, "Red dot"),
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

    private static string GroundStyleLabel(GroundDotStyle style) => style switch
    {
        GroundDotStyle.Glow => "Glow",
        _ => "Dots",
    };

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

    private static string AdviceLabel(GlamourAdvice advice) => advice switch
    {
        GlamourAdvice.Wear => "Wear it",
        GlamourAdvice.Armoire => "Armoire",
        _ => "Glamour Dresser",
    };

    private static System.Numerics.Vector4 AdviceColour(GlamourAdvice advice) => advice switch
    {
        GlamourAdvice.Wear => new System.Numerics.Vector4(1f, 0.45f, 0.4f, 1f),
        GlamourAdvice.Armoire => new System.Numerics.Vector4(0.5f, 0.9f, 0.55f, 1f),
        _ => new System.Numerics.Vector4(0.55f, 0.75f, 1f, 1f),
    };

    // Nothing here changes a setting: it reads the bags and gives advice.
    private void DrawGlamour(GlamourAdvisor advisor)
    {
        ImGui.TextUnformatted("What to do with the gear in your inventory and Armoury Chest.");
        ImGui.TextColored(AdviceColour(GlamourAdvice.Wear), "Wear it");
        ImGui.SameLine();
        ImGui.TextUnformatted("better than what your current job wears: do not store it.");
        ImGui.TextColored(AdviceColour(GlamourAdvice.Armoire), "Armoire");
        ImGui.SameLine();
        ImGui.TextUnformatted("free, no Glamour Prism, no limit of space.");
        ImGui.TextColored(AdviceColour(GlamourAdvice.Dresser), "Glamour Dresser");
        ImGui.SameLine();
        ImGui.TextUnformatted("one Glamour Prism for each piece.");
        ImGui.Spacing();

        if (ImGui.Button("Check my gear"))
            this.glamourEntries = advisor.Scan();
        if (this.glamourEntries is null)
            return;

        ImGui.SameLine();
        ImGui.TextUnformatted($"{this.glamourEntries.Count} pieces of gear.");
        const ImGuiTableFlags Flags = ImGuiTableFlags.RowBg | ImGuiTableFlags.BordersInnerH | ImGuiTableFlags.ScrollY | ImGuiTableFlags.SizingStretchProp;
        if (!ImGui.BeginTable("GlamourAdvice", 4, Flags, new System.Numerics.Vector2(760f, 360f)))
            return;
        ImGui.TableSetupScrollFreeze(0, 1);
        ImGui.TableSetupColumn("Advice", ImGuiTableColumnFlags.None, 1.1f);
        ImGui.TableSetupColumn("Item", ImGuiTableColumnFlags.None, 2.4f);
        ImGui.TableSetupColumn("Where", ImGuiTableColumnFlags.None, 1.1f);
        ImGui.TableSetupColumn("Why", ImGuiTableColumnFlags.None, 3f);
        ImGui.TableHeadersRow();
        foreach (var entry in this.glamourEntries)
        {
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            ImGui.TextColored(AdviceColour(entry.Advice), AdviceLabel(entry.Advice));
            ImGui.TableNextColumn();
            ImGui.TextUnformatted(entry.Name);
            ImGui.TableNextColumn();
            ImGui.TextUnformatted(entry.Where);
            ImGui.TableNextColumn();
            ImGui.TextUnformatted(entry.Why);
        }

        ImGui.EndTable();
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
        var c = this.configuration;

        ImGui.TextUnformatted("Leads you to where you are going: the flag on the map, or a quest objective.");
        ImGui.TextUnformatted("To another zone it leads to the zone line.");
        ImGui.Spacing();

        changed |= Check("Enabled##Objectives", c.ObjectiveEnabled, v => c.ObjectiveEnabled = v);
        ImGui.SetNextItemWidth(360f);
        if (ImGui.BeginCombo("Destination", ObjectiveLabel(c.ObjectiveMode)))
        {
            foreach (var mode in Enum.GetValues<ObjectiveMode>())
            {
                if (ImGui.Selectable(ObjectiveLabel(mode), mode == c.ObjectiveMode))
                {
                    c.ObjectiveMode = mode;
                    changed = true;
                }
            }

            ImGui.EndCombo();
        }

        if (Check("Off inside instanced duties (dungeons, trials, raids, PvP)", c.ObjectiveOffInDuty, v => c.ObjectiveOffInDuty = v))
        {
            changed = true;
            this.navigation.Refresh();
        }

        Section("Minimap trail");
        changed |= Check("Show the path on the minimap", c.ObjectiveMinimap, v => c.ObjectiveMinimap = v);
        ImGui.SetNextItemWidth(220f);
        if (ImGui.BeginCombo("Marker##Minimap", MinimapIconLabel(c.ObjectiveMinimapIcon)))
        {
            foreach (var (icon, _) in MinimapIcons)
            {
                if (ImGui.Selectable(MinimapIconLabel(icon), icon == c.ObjectiveMinimapIcon))
                {
                    c.ObjectiveMinimapIcon = icon;
                    changed = true;
                }
            }

            ImGui.EndCombo();
        }

        changed |= Slide("Distance between markers (m)##Minimap", c.ObjectiveMinimapSpacing, 2f, 50f, "%.0f", v => c.ObjectiveMinimapSpacing = v);
        changed |= Slide("Length shown (m)##Minimap", c.ObjectiveMinimapLength, 20f, 1000f, "%.0f", v => c.ObjectiveMinimapLength = v);
        int minimapScale = c.ObjectiveMinimapScale;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.SliderInt("Marker scale (0 = default)##Minimap", ref minimapScale, 0, 400))
        {
            c.ObjectiveMinimapScale = minimapScale;
            changed = true;
        }

        if (this.MinimapTrailPlaced is { } placed)
            ImGui.TextUnformatted(placed());

        Section("Dots along the path (on the ground)");
        changed |= Check("Show dots on the ground", c.ObjectiveTrail, v => c.ObjectiveTrail = v);
        ImGui.SetNextItemWidth(220f);
        if (ImGui.BeginCombo("Style##Ground", GroundStyleLabel(c.ObjectiveDotStyle)))
        {
            foreach (var style in Enum.GetValues<GroundDotStyle>())
            {
                if (ImGui.Selectable(GroundStyleLabel(style), style == c.ObjectiveDotStyle))
                {
                    c.ObjectiveDotStyle = style;
                    changed = true;
                }
            }

            ImGui.EndCombo();
        }

        changed |= Slide("Distance between dots (m)##Ground", c.ObjectiveDotSpacing, 0.5f, 20f, "%.1f", v => c.ObjectiveDotSpacing = v);
        changed |= Slide("Length shown (m)##Ground", c.ObjectiveTrailLength, 10f, 500f, "%.0f", v => c.ObjectiveTrailLength = v);
        changed |= Slide("Dot size##Ground", c.ObjectiveDotSize, 1f, 20f, "%.1f", v => c.ObjectiveDotSize = v);

        Section("Destination marker");
        changed |= Check("Show a marker over the destination", c.ObjectiveMarker, v => c.ObjectiveMarker = v);
        changed |= Slide("Marker size##Destination", c.ObjectiveMarkerSize, 10f, 120f, "%.0f", v => c.ObjectiveMarkerSize = v);

        Section("Colour");
        var colour = c.ObjectiveColor;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.ColorEdit4("Dots on the ground and destination marker", ref colour))
        {
            c.ObjectiveColor = colour;
            changed = true;
        }

        Section("Zone map");
        ImGui.TextUnformatted(this.navigation.Status);
        ImGui.TextUnformatted("The first visit to a zone takes up to a minute to map; later visits are instant.");
        if (ImGui.Button("Map this zone again"))
            this.navigation.Rebuild();

        changed |= DrawReset("Objectives", this.configuration.ResetObjectives);

        return changed;
    }

    // A titled divider between groups of settings.
    private static void Section(string title)
    {
        ImGui.Spacing();
        ImGui.Separator();
        ImGui.TextColored(SectionColour, title);
    }

    private static bool Check(string label, bool value, Action<bool> set)
    {
        if (!ImGui.Checkbox(label, ref value))
            return false;
        set(value);
        return true;
    }

    private static bool Slide(string label, float value, float min, float max, string format, Action<float> set)
    {
        ImGui.SetNextItemWidth(220f);
        if (!ImGui.SliderFloat(label, ref value, min, max, format))
            return false;
        set(value);
        return true;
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
