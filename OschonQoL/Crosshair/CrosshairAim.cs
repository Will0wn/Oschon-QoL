using System;
using System.Numerics;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Interface.Utility;
using Dalamud.Plugin.Services;

namespace OschonQoL.Crosshair;

/// <summary>Where the crosshair is on screen and what is under it.</summary>
public sealed class CrosshairAim
{
    /// <summary>Height used for a target, in yalms, when its hitbox is smaller.</summary>
    private const float MinTargetHeight = 1.6f;

    /// <summary>Share of a target's on-screen height counted as its half width.</summary>
    private const float TargetWidthRatio = 0.3f;

    private readonly Configuration configuration;
    private readonly IObjectTable objects;
    private readonly IGameGui gameGui;

    public CrosshairAim(Configuration configuration, IObjectTable objects, IGameGui gameGui)
    {
        this.configuration = configuration;
        this.objects = objects;
        this.gameGui = gameGui;
    }

    /// <summary>The crosshair's place on screen: the middle, moved by the configured offsets.</summary>
    public Vector2 ScreenPoint()
    {
        var viewport = ImGuiHelpers.MainViewport;
        var offset = new Vector2(this.configuration.CrosshairOffsetX, -this.configuration.CrosshairOffsetY) / 100f;
        return viewport.Pos + (viewport.Size * (new Vector2(0.5f) + offset));
    }

    /// <summary>
    /// The targetable object covering the screen point, each one seen as a
    /// standing capsule; the one closest to the point wins. Walls are ignored.
    /// </summary>
    public IGameObject? Find(Vector2 point, bool enemiesOnly)
    {
        var player = this.objects.LocalPlayer;
        IGameObject? best = null;
        float bestDistance = float.MaxValue;

        foreach (var obj in this.objects)
        {
            if (!obj.IsTargetable || obj.IsDead || obj.Address == player?.Address)
                continue;

            if (enemiesOnly && !IsEnemy(obj))
                continue;

            float height = Math.Max(MinTargetHeight, obj.HitboxRadius * 2f);
            if (!this.gameGui.WorldToScreen(obj.Position, out var feet)
                || !this.gameGui.WorldToScreen(obj.Position + new Vector3(0f, height, 0f), out var head))
                continue;

            float reach = (Vector2.Distance(feet, head) * TargetWidthRatio) + this.configuration.TargetTolerance;
            float distance = DistanceToSegment(point, feet, head);
            if (distance <= reach && distance < bestDistance)
            {
                best = obj;
                bestDistance = distance;
            }
        }

        return best;
    }

    private static bool IsEnemy(IGameObject obj) =>
        obj is IBattleNpc { BattleNpcKind: BattleNpcSubKind.Combatant or BattleNpcSubKind.BNpcPart };

    private static float DistanceToSegment(Vector2 point, Vector2 start, Vector2 end)
    {
        var segment = end - start;
        float lengthSquared = segment.LengthSquared();
        if (lengthSquared <= float.Epsilon)
            return Vector2.Distance(point, start);

        float along = Math.Clamp(Vector2.Dot(point - start, segment) / lengthSquared, 0f, 1f);
        return Vector2.Distance(point, start + (segment * along));
    }
}
