using Dalamud.Game.ClientState.Keys;

namespace OschonQoL.Crosshair;

/// <summary>Helpers for Windows virtual key codes.</summary>
public static class KeyNames
{
    public const int Escape = 0x1B;

    private const int FirstMouseButton = 0x01;
    private const int LastMouseButton = 0x06;

    /// <summary>Shift, Ctrl and Alt are also reported as left and right keys: fold them into one.</summary>
    public static int Normalize(int key) => key switch
    {
        0xA0 or 0xA1 => 0x10,
        0xA2 or 0xA3 => 0x11,
        0xA4 or 0xA5 => 0x12,
        _ => key,
    };

    public static bool IsMouseButton(int key) => key is >= FirstMouseButton and <= LastMouseButton;

    public static string Describe(int key)
    {
        string name = ((VirtualKey)key).GetFancyName();
        return string.IsNullOrWhiteSpace(name) ? $"Key 0x{key:X2}" : name;
    }

    /// <summary>The keyboard key held down right now, or 0.</summary>
    public static int FindPressedKey()
    {
        for (int key = 1; key <= 254; key++)
        {
            if (!IsMouseButton(key) && MouseLook.IsKeyDown(key))
                return Normalize(key);
        }

        return 0;
    }
}
