using Dalamud.Bindings.ImGui;
using OschonQoL.Crosshair;

namespace OschonQoL;

/// <summary>A settings button that shows a key and lets the player choose another by pressing it.</summary>
public sealed class KeyPicker
{
    private readonly string id;
    private readonly string label;

    /// <summary>Waiting for the player to press the new key.</summary>
    private bool capturing;

    /// <summary>The key that was down when capture started must be let go first.</summary>
    private bool waitingForRelease;

    public KeyPicker(string id, string label)
    {
        this.id = id;
        this.label = label;
    }

    public void Cancel() => this.capturing = false;

    /// <summary>
    /// Draw the button. True when a new key was chosen; <paramref name="pressed"/>
    /// is true on the frame a key press ended the capture (chosen or cancelled).
    /// </summary>
    public bool Draw(ref int key, out bool pressed)
    {
        pressed = false;

        if (!this.capturing)
        {
            if (ImGui.Button($"{KeyNames.Describe(key)}###{this.id}"))
            {
                this.capturing = true;
                this.waitingForRelease = true;
            }

            ImGui.SameLine();
            ImGui.TextUnformatted(this.label);
            return false;
        }

        ImGui.Button($"Press a key...###{this.id}");
        ImGui.SameLine();
        ImGui.TextUnformatted("Esc to cancel");

        int held = KeyNames.FindPressedKey();
        if (this.waitingForRelease)
        {
            this.waitingForRelease = held != 0;
            return false;
        }

        if (held == 0)
            return false;

        this.capturing = false;
        pressed = true;
        if (held == KeyNames.Escape)
            return false;

        key = held;
        return true;
    }
}
