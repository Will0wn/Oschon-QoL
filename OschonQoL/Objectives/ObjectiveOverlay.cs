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
    private const float MarkerSize = 11f;
    private const float EdgeMargin = 48f;
    private const float DirectionProbe = 3f;
    private const float DotLift = 0.15f;
    private const float StatusTop = 0.12f;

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
            DrawStatus(draw, "Oschon QoL: mapping this zone, the path will appear when it is done.", colour, shadow);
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
                var point = from + (direction * walked) + new Vector3(0f, DotLift, 0f);
                if (!this.gameGui.WorldToScreen(point, out var screen))
                    continue;
                draw.AddCircleFilled(screen, radius + 1.5f, shadow);
                draw.AddCircleFilled(screen, radius, colour);
            }

            untilNextDot -= length - walked;
            remaining -= length - walked;
        }
    }

    // A diamond over the destination with the distance; when it is off screen, the diamond sits on the
    // screen edge in its direction.
    private void DrawMarker(ImDrawListPtr draw, Vector3 player, Objective objective, uint colour, uint shadow)
    {
        var destination = this.tracker.Destination;
        var distance = Vector3.Distance(player, destination);
        var label = string.IsNullOrEmpty(objective.Label) ? $"{distance:0} m" : $"{objective.Label}  {distance:0} m";
        var viewport = ImGuiHelpers.MainViewport;
        var min = viewport.Pos + new Vector2(EdgeMargin);
        var max = viewport.Pos + viewport.Size - new Vector2(EdgeMargin);

        var onScreen = this.gameGui.WorldToScreen(destination + new Vector3(0f, MarkerHeight, 0f), out var position)
            && position.X >= min.X && position.X <= max.X && position.Y >= min.Y && position.Y <= max.Y;
        if (!onScreen)
        {
            if (this.EdgePosition(player, destination, min, max) is not { } edge)
                return;
            position = edge;
        }

        var size = MarkerSize * (onScreen ? 1f : 0.8f);
        Vector2[] corners = [position + new Vector2(0f, -size), position + new Vector2(size, 0f), position + new Vector2(0f, size), position + new Vector2(-size, 0f)];
        draw.AddQuadFilled(corners[0] + Vector2.One, corners[1] + Vector2.One, corners[2] + Vector2.One, corners[3] + Vector2.One, shadow);
        draw.AddQuadFilled(corners[0], corners[1], corners[2], corners[3], colour);
        var textSize = ImGui.CalcTextSize(label);
        var textPosition = position + new Vector2(-textSize.X / 2f, size + 4f);
        draw.AddText(textPosition + Vector2.One, shadow, label);
        draw.AddText(textPosition, colour, label);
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
