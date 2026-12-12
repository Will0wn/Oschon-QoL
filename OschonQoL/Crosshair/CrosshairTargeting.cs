using System.Numerics;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Plugin.Services;

namespace OschonQoL.Crosshair;

/// <summary>Turns what is under the crosshair into the player's target, as the configured mode says.</summary>
public sealed class CrosshairTargeting
{
    private const int VkLeftButton = 0x01;

    private readonly Configuration configuration;
    private readonly CrosshairAim aim;
    private readonly ITargetManager targets;
    private bool leftWasDown;

    public CrosshairTargeting(Configuration configuration, CrosshairAim aim, ITargetManager targets)
    {
        this.configuration = configuration;
        this.aim = aim;
        this.targets = targets;
    }

    /// <summary>Call every frame crosshair mode is engaged.</summary>
    public void Update(Vector2 point, IGameObject? under)
    {
        bool leftDown = MouseLook.IsKeyDown(VkLeftButton);
        bool clicked = leftDown && !this.leftWasDown;
        this.leftWasDown = leftDown;

        switch (this.configuration.Targeting)
        {
            case TargetingMode.Click when clicked && under is not null:
                this.Target(under);
                break;

            // Aiming at nothing keeps the current target.
            case TargetingMode.Aim when this.aim.Find(point, enemiesOnly: true) is { } enemy:
                this.Target(enemy);
                break;
        }
    }

    /// <summary>Call every frame crosshair mode is not engaged, so a button already held is not a click.</summary>
    public void Idle() => this.leftWasDown = MouseLook.IsKeyDown(VkLeftButton);

    private void Target(IGameObject obj)
    {
        if (this.targets.Target?.Address != obj.Address)
            this.targets.Target = obj;
    }
}
