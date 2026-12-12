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

    public override void Draw()
    {
        var advisor = this.advisor;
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

        if (ImGui.Button("Check again"))
            this.entries = advisor.Scan();
        if (this.entries is null)
            return;

        ImGui.SameLine();
        ImGui.TextUnformatted($"{this.entries.Count} pieces of gear.");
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
