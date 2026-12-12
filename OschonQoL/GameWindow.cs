using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using FFXIVClientStructs.FFXIV.Client.UI;

namespace OschonQoL;

/// <summary>The game's window: focus, typing state, and keys posted to it alone.</summary>
public static class GameWindow
{
    private const uint WmKeyDown = 0x0100;
    private const uint WmKeyUp = 0x0101;
    private const uint MapVirtualKeyToScanCode = 0;

    private static readonly IntPtr Handle = Process.GetCurrentProcess().MainWindowHandle;

    public static bool IsFocused => Handle != IntPtr.Zero && GetForegroundWindow() == Handle;

    /// <summary>The player is writing in a text field (chat, search boxes).</summary>
    public static unsafe bool IsTyping()
    {
        var module = RaptureAtkModule.Instance();
        return module != null && module->AtkModule.IsTextInputActive();
    }

    /// <summary>Post one key press or release to the game window; no other program sees it.</summary>
    public static void PostKey(int virtualKey, bool down)
    {
        if (Handle == IntPtr.Zero)
            return;

        // lParam: repeat count 1, scan code, and for a release the "was down" and "going up" bits.
        long details = 1 | ((long)MapVirtualKey((uint)virtualKey, MapVirtualKeyToScanCode) << 16);
        if (!down)
            details |= 0xC0000000L;

        PostMessage(Handle, down ? WmKeyDown : WmKeyUp, virtualKey, (IntPtr)details);
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint MapVirtualKey(uint code, uint mapType);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
}
