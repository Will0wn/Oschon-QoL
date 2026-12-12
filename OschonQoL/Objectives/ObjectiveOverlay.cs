using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Plugin.Services;
using OschonQoL.Navigation;

namespace OschonQoL.Objectives;

/// <summary>Draws the path as dots on the ground and a marker over the destination.</summary>
public sealed class ObjectiveOverlay
{
    private const float MarkerHeight = 2.2f;
    // Proportions and colours of the kite, taken from the crosshair picture.
    private const float KiteShoulderAt = 0.72f;
    private const float KiteHalfWidth = 0.3f;
    private const float KiteOutline = 2f;
    private const float KiteLit = 0.3f;
    private const float KiteShaded = 0.78f;
    private const float KiteTextGap = 6f;
    private static readonly Vector4 KiteOutlineColour = new(0.16f, 0.1f, 0.04f, 1f);
    private static readonly Vector2 KiteShadowOffset = new(2f, 2f);
    private const float EdgeMargin = 48f;
    private const float DirectionProbe = 3f;
    private const float DotLift = 0.15f;
    private const float StatusTop = 0.12f;

    // Glow style: a sparkle. Thin spikes of light around a bright core and a small halo, with a wave of
    // light running towards the destination.
    private const int GlowRings = 6;
    private const float GlowSpread = 3.4f;
    private const float GlowRingAlpha = 0.09f;
    private const float GlowCore = 0.4f;
    private const float GlowWaveSpeed = 3.5f;
    private const float GlowWaveStep = 0.55f;
    private const float GlowDimmest = 0.45f;
    private const int GlowSpikes = 8;
    private const float GlowLongSpike = 4.2f;
    private const float GlowShortSpike = 2.1f;
    private const float GlowSpikeWidth = 0.28f;
    private const float GlowSpikeAlpha = 0.85f;
    private const float GlowSpikeHaloWidth = 3.6f;
    private const float GlowSpikeHaloAlpha = 0.18f;
    private const float GlowTurnSpeed = 0.35f;

    // The glow is a paler version of the chosen colour: this much of the way to white, and the core further.
    private const float GlowPale = 0.5f;
    private const float GlowCorePale = 0.85f;

    private readonly Configuration configuration;
    private readonly PathTracker tracker;
    private readonly NavService navigation;
    private readonly IGameGui gameGui;
    private readonly IObjectTable objects;

    public ObjectiveOverlay(Configuration configuration, PathTracker tracker, NavService navigation, IGameGui gameGui, IObjectTable objects)
    {
        this.configuration = configuration;
        this.tracker = tracker;
        this.navigation = navigation;
        this.gameGui = gameGui;
        this.objects = objects;
    }

    public void Draw()
    {
        var player = this.objects.LocalPlayer;
        if (!this.configuration.ObjectiveEnabled || player is null)
            return;

        var draw = ImGui.GetBackgroundDrawList();
        var colour = ImGui.GetColorU32(this.configuration.ObjectiveColor);
        var shadow = ImGui.GetColorU32(new Vector4(0f, 0f, 0f, 0.7f * this.configuration.ObjectiveColor.W));
        if (this.tracker.Notice is { } notice)
            DrawStatus(draw, notice, colour, shadow);
        if (this.tracker.Objective is not { } objective)
            return;

        if (this.configuration.ObjectiveTrail && this.tracker.Path is { Count: > 1 } path)
            this.DrawTrail(draw, path, colour, shadow);
        if (this.configuration.ObjectiveMarker)
            this.DrawMarker(draw, player.Position, objective, colour, shadow);
        if (this.navigation.State == NavState.Loading)
            DrawStatus(draw, $"Oschon QoL: mapping this zone, {this.navigation.Progress}%. The path will appear when it is done.", colour, shadow);
        else if (this.tracker.Path is not null && this.tracker.Partial)
            DrawStatus(draw, "Oschon QoL: no walking path all the way; showing the closest point.", colour, shadow);
    }

    private static void DrawStatus(ImDrawListPtr draw, string text, uint colour, uint shadow)
    {
        var viewport = ImGuiHelpers.MainViewport;
        var size = ImGui.CalcTextSize(text);
        var position = viewport.Pos + new Vector2((viewport.Size.X - size.X) / 2f, viewport.Size.Y * StatusTop);
        draw.AddText(position + Vector2.One, shadow, text);
        draw.AddText(position, colour, text);
    }

    // One dot every few metres along the path, up to the configured length.
    private void DrawTrail(ImDrawListPtr draw, System.Collections.Generic.IReadOnlyList<Vector3> path, uint colour, uint shadow)
    {
        var spacing = this.configuration.ObjectiveDotSpacing;
        var remaining = this.configuration.ObjectiveTrailLength;
        var untilNextDot = spacing;
        var radius = this.configuration.ObjectiveDotSize;
        var index = 0;
        for (var i = 1; i < path.Count && remaining > 0f; i++)
        {
            var from = path[i - 1];
            var segment = path[i] - from;
            var length = segment.Length();
            if (length <= float.Epsilon)
                continue;
            var direction = segment / length;
            var walked = 0f;
            while (walked + untilNextDot <= length && remaining > 0f)
            {
                walked += untilNextDot;
                remaining -= untilNextDot;
                untilNextDot = spacing;
                index++;
                var point = from + (direction * walked) + new Vector3(0f, DotLift, 0f);
                if (!this.gameGui.WorldToScreen(point, out var screen))
                    continue;
                if (this.configuration.ObjectiveDotStyle == GroundDotStyle.Glow)
                {
                    this.DrawGlow(draw, screen, radius, index);
                }
                else
                {
                    draw.AddCircleFilled(screen, radius + 1.5f, shadow);
                    draw.AddCircleFilled(screen, radius, colour);
                }
            }

            untilNextDot -= length - walked;
            remaining -= length - walked;
        }
    }

    // One sparkle: a small halo, spikes of light (long and short ones alternating, slowly turning), a bright
    // core, and a brightness that travels along the dots so the trail seems to flow towards the destination.
    private void DrawGlow(ImDrawListPtr draw, Vector2 screen, float radius, int index)
    {
        var chosen = this.configuration.ObjectiveColor;
        var tint = Vector4.Lerp(chosen, Vector4.One, GlowPale) with { W = chosen.W };
        var time = (float)ImGui.GetTime();
        var wave = 0.5f + (0.5f * MathF.Sin((time * GlowWaveSpeed) - (index * GlowWaveStep)));
        var strength = (GlowDimmest + ((1f - GlowDimmest) * wave)) * tint.W;
        var bright = Vector4.Lerp(chosen, Vector4.One, GlowCorePale);

        for (var ring = GlowRings; ring >= 1; ring--)
        {
            var size = radius * (1f + ((GlowSpread - 1f) * ring / GlowRings));
            draw.AddCircleFilled(screen, size, ImGui.GetColorU32(new Vector4(tint.X, tint.Y, tint.Z, GlowRingAlpha * strength)));
        }

        var turn = (time * GlowTurnSpeed) + (index * 0.4f);
        var halo = ImGui.GetColorU32(new Vector4(tint.X, tint.Y, tint.Z, GlowSpikeHaloAlpha * strength));
        var light = ImGui.GetColorU32(new Vector4(bright.X, bright.Y, bright.Z, GlowSpikeAlpha * strength));
        for (var spike = 0; spike < GlowSpikes; spike++)
        {
            var angle = turn + (spike * MathF.Tau / GlowSpikes);
            var along = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            var across = new Vector2(-along.Y, along.X);
            var length = radius * (spike % 2 == 0 ? GlowLongSpike : GlowShortSpike) * (0.75f + (0.25f * wave));
            var width = radius * GlowSpikeWidth;
            var tip = screen + (along * length);
            draw.AddTriangleFilled(screen + (across * width * GlowSpikeHaloWidth), screen - (across * width * GlowSpikeHaloWidth), tip, halo);
            draw.AddTriangleFilled(screen + (across * width), screen - (across * width), tip, light);
        }

        draw.AddCircleFilled(screen, radius * GlowCore * (0.8f + (0.4f * wave)), ImGui.GetColorU32(new Vector4(bright.X, bright.Y, bright.Z, strength)));
    }

    // A pointer in the style of the crosshair (a golden kite with a dark outline) that points down at the
    // destination, with the distance over it; when the destination is off screen, the pointer sits on the
    // screen edge and points towards it.
    private void DrawMarker(ImDrawListPtr draw, Vector3 player, Objective objective, uint colour, uint shadow)
    {
        var destination = this.tracker.Destination;
        var distance = Vector3.Distance(player, destination);
        var label = string.IsNullOrEmpty(objective.Label) ? $"{distance:0} m" : $"{objective.Label}  {distance:0} m";
        var viewport = ImGuiHelpers.MainViewport;
        var min = viewport.Pos + new Vector2(EdgeMargin);
        var max = viewport.Pos + viewport.Size - new Vector2(EdgeMargin);

        var pointing = new Vector2(0f, 1f);
        var onScreen = this.gameGui.WorldToScreen(destination + new Vector3(0f, MarkerHeight, 0f), out var tip)
            && tip.X >= min.X && tip.X <= max.X && tip.Y >= min.Y && tip.Y <= max.Y;
        if (!onScreen)
        {
            if (this.EdgePosition(player, destination, min, max) is not { } edge)
                return;
            tip = edge;
            pointing = Vector2.Normalize(edge - ((min + max) / 2f));
        }

        var length = this.configuration.ObjectiveMarkerSize * (onScreen ? 1f : 0.85f);
        this.DrawKite(draw, tip, pointing, length);

        // The text goes behind the pointer, on the side away from where it points.
        var textSize = ImGui.CalcTextSize(label);
        var behind = tip - (pointing * (length + KiteTextGap + (MathF.Abs(pointing.Y) * textSize.Y / 2f) + (MathF.Abs(pointing.X) * textSize.X / 2f)));
        var textPosition = behind - (textSize / 2f);
        draw.AddText(textPosition + Vector2.One, shadow, label);
        draw.AddText(textPosition, colour, label);
    }

    // The kite of the crosshair: a long point, wide shoulders near the back, a lit facet and a shaded one.
    private void DrawKite(ImDrawListPtr draw, Vector2 tip, Vector2 pointing, float length)
    {
        var tint = this.configuration.ObjectiveColor;
        var across = new Vector2(-pointing.Y, pointing.X);
        var back = tip - (pointing * length);
        var shoulders = tip - (pointing * length * KiteShoulderAt);
        var left = shoulders - (across * length * KiteHalfWidth);
        var right = shoulders + (across * length * KiteHalfWidth);

        var centre = (tip + back + left + right) / 4f;
        Vector2 Grow(Vector2 point) => point + (Vector2.Normalize(point - centre) * KiteOutline);
        var outline = ImGui.GetColorU32(new Vector4(KiteOutlineColour.X, KiteOutlineColour.Y, KiteOutlineColour.Z, tint.W));
        draw.AddQuadFilled(Grow(tip) + KiteShadowOffset, Grow(right) + KiteShadowOffset, Grow(back) + KiteShadowOffset, Grow(left) + KiteShadowOffset, ImGui.GetColorU32(new Vector4(0f, 0f, 0f, 0.45f * tint.W)));
        draw.AddQuadFilled(Grow(tip), Grow(right), Grow(back), Grow(left), outline);

        var lit = Vector4.Lerp(tint, Vector4.One, KiteLit) with { W = tint.W };
        var shaded = new Vector4(tint.X * KiteShaded, tint.Y * KiteShaded, tint.Z * KiteShaded, tint.W);
        draw.AddTriangleFilled(tip, back, left, ImGui.GetColorU32(lit));
        draw.AddTriangleFilled(tip, right, back, ImGui.GetColorU32(shaded));
    }

    // Direction on screen from the player towards the destination, pushed out to the screen edge.
    private Vector2? EdgePosition(Vector3 player, Vector3 destination, Vector2 min, Vector2 max)
    {
        var toward = destination - player;
        toward.Y = 0f;
        if (toward.LengthSquared() < 0.01f)
            return null;
        toward = Vector3.Normalize(toward) * DirectionProbe;
        if (!this.gameGui.WorldToScreen(player, out var start) || !this.gameGui.WorldToScreen(player + toward, out var step))
            return null;
        var direction = step - start;
        if (direction.LengthSquared() < 1f)
            return null;
        direction = Vector2.Normalize(direction);

        var centre = (min + max) / 2f;
        var half = (max - min) / 2f;
        var scale = MathF.Min(
            MathF.Abs(direction.X) > 0.001f ? half.X / MathF.Abs(direction.X) : float.MaxValue,
            MathF.Abs(direction.Y) > 0.001f ? half.Y / MathF.Abs(direction.Y) : float.MaxValue);
        return centre + (direction * scale);
    }
}
