using System;

namespace OschonQoL.Crosshair;

/// <summary>
/// Detects a tap of one key: pressed and released quickly, with no other key
/// or mouse button pressed in the meantime, so combinations (Alt+1, Alt+Tab,
/// AltGr) are never taken for a tap. Keys already held when the tap starts
/// (walking with W, both mouse buttons) do not count.
/// </summary>
public sealed class TapDetector
{
    private const int VkRightButton = 0x02;
    private const int KeyCount = 255;

    /// <summary>Keys that were down when the tap started and have stayed down since.</summary>
    private readonly bool[] heldBefore = new bool[KeyCount];

    private bool wasDown;
    private bool spoiled;
    private bool ignoring;
    private long pressedAt;

    /// <summary>Call once per frame. True on the frame a tap ends.</summary>
    public bool Update(int key, int maxMilliseconds)
    {
        bool down = MouseLook.IsKeyDown(key);

        if (this.ignoring)
        {
            this.ignoring = down;
            this.wasDown = false;
            return false;
        }

        bool tapped = false;
        if (down)
        {
            if (!this.wasDown)
            {
                this.pressedAt = Environment.TickCount64;
                this.spoiled = false;
                this.ScanOtherKeys(key, starting: true);
            }
            else
            {
                this.spoiled |= this.ScanOtherKeys(key, starting: false);
            }
        }
        else if (this.wasDown)
        {
            tapped = !this.spoiled && Environment.TickCount64 - this.pressedAt <= maxMilliseconds;
        }

        this.wasDown = down;
        return tapped;
    }

    /// <summary>Forget the press in progress: nothing counts until the key is up again.</summary>
    public void Reset()
    {
        this.ignoring = true;
        this.wasDown = false;
    }

    /// <summary>
    /// When the tap starts, remember which other keys are down. Afterwards,
    /// true when a key that was not down then (or was let go since) is pressed.
    /// </summary>
    private bool ScanOtherKeys(int key, bool starting)
    {
        bool pressed = false;

        for (int other = 1; other < KeyCount; other++)
        {
            // The camera button is held by crosshair mode itself.
            if (other == VkRightButton || KeyNames.Normalize(other) == key)
                continue;

            bool down = MouseLook.IsKeyDown(other);
            if (starting)
                this.heldBefore[other] = down;
            else if (!down)
                this.heldBefore[other] = false;
            else if (!this.heldBefore[other])
                pressed = true;
        }

        return pressed;
    }
}
