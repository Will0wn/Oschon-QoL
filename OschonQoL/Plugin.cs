using System;
using System.Globalization;
using System.IO;
using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using OschonQoL.Crosshair;
using OschonQoL.Navigation;
using OschonQoL.Objectives;
using OschonQoL.SpamF;

namespace OschonQoL;

public sealed class Plugin : IDalamudPlugin
{
    private const string Command = "/oschon";

    private readonly IDalamudPluginInterface pluginInterface;
    private readonly ICommandManager commands;
    private readonly IChatGui chat;
    private readonly Configuration configuration;
    private readonly CrosshairMode crosshairMode;
    private readonly CrosshairOverlay crosshairOverlay;
    private readonly SpamFFeature spamF;
    private readonly NavService navigation;
    private readonly PathTracker pathTracker;
    private readonly ObjectiveOverlay objectiveOverlay;
    private readonly MinimapTrail minimapTrail;
    private readonly MinimapMenu minimapMenu;
    private readonly WindowSystem windows = new("OschonQoL");
    private readonly SettingsWindow settings;
    private readonly GoToWindow goTo;
    private readonly OschonQoL.Glamour.GlamourWindow glamour;

    public Plugin(
        IDalamudPluginInterface pluginInterface,
        ICommandManager commands,
        IChatGui chat,
        IFramework framework,
        IClientState clientState,
        ICondition condition,
        IObjectTable objects,
        IGameGui gameGui,
        ITextureProvider textures,
        ITargetManager targets,
        IDataManager data,
        IPluginLog log,
        IAetheryteList aetherytes,
        IGameInventory inventory)
    {
        this.pluginInterface = pluginInterface;
        this.commands = commands;
        this.chat = chat;

        this.configuration = pluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        this.configuration.Validate();

        string mediaDirectory = Path.Combine(pluginInterface.AssemblyLocation.DirectoryName!, "Media");
        this.crosshairMode = new CrosshairMode(this.configuration, framework, clientState, condition);
        var aim = new CrosshairAim(this.configuration, objects, gameGui);
        var targeting = new CrosshairTargeting(this.configuration, aim, targets);
        this.crosshairOverlay = new CrosshairOverlay(this.configuration, this.crosshairMode, aim, targeting, textures, mediaDirectory);

        this.spamF = new SpamFFeature(this.configuration, framework, clientState, gameGui);

        this.navigation = new NavService(data, clientState, log, Path.Combine(pluginInterface.ConfigDirectory.FullName, "navmesh"), () => this.configuration.ObjectiveOffInDuty);
        var objectiveSource = new ObjectiveSource(this.configuration);
        this.pathTracker = new PathTracker(this.configuration, framework, clientState, objects, this.navigation, objectiveSource, territory =>
            data.GetExcelSheet<Lumina.Excel.Sheets.TerritoryType>().TryGetRow(territory, out var row) ? row.PlaceName.Value.Name.ToString() : "another zone", new AetheryteGuide(data, aetherytes));
        this.minimapTrail = new MinimapTrail(this.configuration, framework, clientState, log, this.pathTracker);
        this.objectiveOverlay = new ObjectiveOverlay(this.configuration, this.pathTracker, this.navigation, gameGui, objects);

        this.settings = new SettingsWindow(this.configuration, this.crosshairMode, this.spamF, this.navigation, this.Save);
        this.windows.AddWindow(this.settings);
        this.goTo = new GoToWindow(data, clientState, objectiveSource);
        this.windows.AddWindow(this.goTo);
        this.glamour = new OschonQoL.Glamour.GlamourWindow(new OschonQoL.Glamour.GlamourAdvisor(data, inventory, objects));
        this.windows.AddWindow(this.glamour);
        string iconFile = Path.Combine(mediaDirectory, "icon.png");
        this.minimapMenu = new MinimapMenu(this.configuration, gameGui, clientState, textures, iconFile, () => this.settings.IsOpen = true, () => this.goTo.IsOpen = true, () => this.glamour.IsOpen = true);
        this.settings.MenuButtonMeasured = () => this.minimapMenu.Measured;
        this.settings.MinimapTrailPlaced = () => this.minimapTrail.Placed;

        pluginInterface.UiBuilder.Draw += this.Draw;
        pluginInterface.UiBuilder.OpenConfigUi += this.settings.Toggle;
        pluginInterface.UiBuilder.OpenMainUi += this.settings.Toggle;
        commands.AddHandler(Command, new CommandInfo(this.OnCommand)
        {
            HelpMessage = "Toggle crosshair mode. \"/oschon config\" opens the settings, \"/oschon goto\" the Go to window, \"/oschon glamour\" the glamour advisor.",
        });
    }

    public void Dispose()
    {
        this.commands.RemoveHandler(Command);
        this.pluginInterface.UiBuilder.Draw -= this.Draw;
        this.pluginInterface.UiBuilder.OpenConfigUi -= this.settings.Toggle;
        this.pluginInterface.UiBuilder.OpenMainUi -= this.settings.Toggle;
        this.windows.RemoveAllWindows();
        this.minimapTrail.Dispose();
        this.pathTracker.Dispose();
        this.navigation.Dispose();
        this.spamF.Dispose();
        this.crosshairMode.Dispose();
        this.crosshairOverlay.Dispose();
    }

    private void Draw()
    {
        this.objectiveOverlay.Draw();
        this.crosshairOverlay.Draw();
        this.minimapMenu.Draw();
        this.windows.Draw();
    }

    private void Save() => this.pluginInterface.SavePluginConfig(this.configuration);

    private void OnCommand(string command, string arguments)
    {
        var parts = arguments.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0)
        {
            this.crosshairMode.Toggle();
            return;
        }

        if (parts.Length == 1 && parts[0] == "glamour")
        {
            this.glamour.Toggle();
            return;
        }

        if (parts.Length == 1 && parts[0] == "goto")
        {
            this.goTo.Toggle();
            return;
        }

        if (parts.Length == 1 && parts[0] is "config" or "settings")
        {
            this.settings.Toggle();
            return;
        }

        if (parts.Length == 2 && parts[0] == "size"
            && float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float size))
        {
            this.configuration.CrosshairSize = size;
        }
        else if (parts.Length == 2 && parts[0] == "input" && parts[1] == "sendinput")
        {
            this.configuration.Input = MouseLookInput.SendInput;
        }
        else if (parts.Length == 2 && parts[0] == "input" && parts[1] == "message")
        {
            this.configuration.Input = MouseLookInput.WindowMessage;
        }
        else
        {
            this.chat.PrintError($"Oschon QoL: unknown option \"{arguments}\".");
            return;
        }

        this.configuration.Validate();
        this.Save();
        this.chat.Print($"Oschon QoL: crosshair size {this.configuration.CrosshairSize:0}, input {this.configuration.Input}.");
    }
}
