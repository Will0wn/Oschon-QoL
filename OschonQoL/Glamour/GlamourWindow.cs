using System.Collections.Generic;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace OschonQoL.Glamour;

/// <summary>The glamour advisor's window: a button to check the gear, and the advice piece by piece.</summary>
public sealed class GlamourWindow : Window
{
    private readonly GlamourAdvisor advisor;
    private List<GlamourEntry>? entries;

    public GlamourWindow(GlamourAdvisor advisor)
        : base("Glamour advisor###OschonQoLGlamour", ImGuiWindowFlags.AlwaysAutoResize)
    {
        this.advisor = advisor;
    }

    // Look again every time the window opens: the bags change between two visits.
    public override void OnOpen() => this.entries = this.advisor.Scan();

    private static string AdviceLabel(GlamourAdvice advice) => advice switch
    {
        GlamourAdvice.TakeBack => "Take it back",
        GlamourAdvice.Wear => "Wear it",
        GlamourAdvice.Keep => "Keep",
        GlamourAdvice.Check => "Look first",
        GlamourAdvice.Armoire => "Armoire",
        _ => "Glamour Dresser",
    };

    private static System.Numerics.Vector4 AdviceColour(GlamourAdvice advice) => advice switch
    {
        GlamourAdvice.TakeBack => new System.Numerics.Vector4(1f, 0.3f, 0.3f, 1f),
        GlamourAdvice.Wear => new System.Numerics.Vector4(1f, 0.45f, 0.4f, 1f),
        GlamourAdvice.Keep => new System.Numerics.Vector4(1f, 0.6f, 0.3f, 1f),
        GlamourAdvice.Check => new System.Numerics.Vector4(1f, 0.85f, 0.35f, 1f),
        GlamourAdvice.Armoire => new System.Numerics.Vector4(0.5f, 0.9f, 0.55f, 1f),
        _ => new System.Numerics.Vector4(0.55f, 0.75f, 1f, 1f),
    };

    public override void Draw()
    {
        var advisor = this.advisor;
        ImGui.TextUnformatted("What to do with the gear in your inventory and Armoury Chest, looking at all your jobs.");
        ImGui.TextColored(AdviceColour(GlamourAdvice.TakeBack), "Take it back");
        ImGui.SameLine();
        ImGui.TextUnformatted("it is in the Armoire, but a job of yours still needs it.");
        ImGui.TextColored(AdviceColour(GlamourAdvice.Wear), "Wear it");
        ImGui.SameLine();
        ImGui.TextUnformatted("better than what one of your jobs wears: do not store it.");
        ImGui.TextColored(AdviceColour(GlamourAdvice.Keep), "Keep");
        ImGui.SameLine();
        ImGui.TextUnformatted("part of a saved gear set: a job still uses it.");
        ImGui.TextColored(AdviceColour(GlamourAdvice.Check), "Look first");
        ImGui.SameLine();
        ImGui.TextUnformatted("a job without a saved gear set could be wearing it.");
        ImGui.TextColored(AdviceColour(GlamourAdvice.Armoire), "Armoire");
        ImGui.SameLine();
        ImGui.TextUnformatted("free, no Glamour Prism, no limit of space.");
        ImGui.TextColored(AdviceColour(GlamourAdvice.Dresser), "Glamour Dresser");
        ImGui.SameLine();
        ImGui.TextUnformatted("one Glamour Prism for each piece.");
        ImGui.Spacing();

        if (ImGui.Button("Check again"))
            this.entries = advisor.Scan();
        if (this.entries is null)
            return;

        ImGui.SameLine();
        ImGui.TextUnformatted($"{this.entries.Count} pieces of gear.");
        if (!advisor.ArmoireRead)
            ImGui.TextColored(AdviceColour(GlamourAdvice.Check), "Open the Armoire once, then press Check again: only then can I see what is stored in it.");
        const ImGuiTableFlags Flags = ImGuiTableFlags.RowBg | ImGuiTableFlags.BordersInnerH | ImGuiTableFlags.ScrollY | ImGuiTableFlags.SizingStretchProp;
        if (!ImGui.BeginTable("GlamourAdvice", 4, Flags, new System.Numerics.Vector2(760f, 360f)))
            return;
        ImGui.TableSetupScrollFreeze(0, 1);
        ImGui.TableSetupColumn("Advice", ImGuiTableColumnFlags.None, 1.1f);
        ImGui.TableSetupColumn("Item", ImGuiTableColumnFlags.None, 2.4f);
        ImGui.TableSetupColumn("Where", ImGuiTableColumnFlags.None, 1.1f);
        ImGui.TableSetupColumn("Why", ImGuiTableColumnFlags.None, 3f);
        ImGui.TableHeadersRow();
        foreach (var entry in this.entries)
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
}
