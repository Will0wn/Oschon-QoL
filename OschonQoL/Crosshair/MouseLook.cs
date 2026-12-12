using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace OschonQoL.Crosshair;

/// <summary>
/// Keeps the game's "rotate the camera" mouse button held, so the camera
/// follows the mouse without the player holding anything.
/// </summary>
public sealed class MouseLook
{
    private const int VkRightButton = 0x02;
    private const uint InputMouse = 0;
    private const uint MouseEventRightDown = 0x0008;
    private const uint MouseEventRightUp = 0x0010;
    private const uint WmRightButtonDown = 0x0204;
    private const uint WmRightButtonUp = 0x0205;
    private const int MkRightButton = 0x0002;

    private readonly IntPtr gameWindow = Process.GetCurrentProcess().MainWindowHandle;

    /// <summary>The input method used by the press still to be released, if any.</summary>
    private MouseLookInput? heldWith;

    public bool IsGameFocused => this.gameWindow != IntPtr.Zero && GetForegroundWindow() == this.gameWindow;

    public static bool IsKeyDown(int virtualKey) => (GetAsyncKeyState(virtualKey) & 0x8000) != 0;

    /// <summary>Press the camera button with the cursor in the middle of the game window.</summary>
    public void Hold(MouseLookInput input)
    {
        if (this.heldWith is not null || !this.TryGetClientCenter(out var client, out var screen))
            return;

        SetCursorPos(screen.X, screen.Y);
        this.Send(input, down: true, client);
        this.heldWith = input;
    }

    public void Release()
    {
        if (this.heldWith is not { } input)
            return;

        this.TryGetClientCenter(out var client, out _);
        this.Send(input, down: false, client);
        this.heldWith = null;
    }

    /// <summary>
    /// Press again when the button is no longer down: the player clicked the
    /// real button and let it go, which ended the game's camera drag.
    /// </summary>
    public void Refresh(MouseLookInput input)
    {
        if (this.heldWith == MouseLookInput.SendInput && !IsKeyDown(VkRightButton))
            this.heldWith = null;

        this.Hold(input);
    }

    private void Send(MouseLookInput input, bool down, Point client)
    {
        if (input == MouseLookInput.WindowMessage)
        {
            var position = (IntPtr)((client.Y << 16) | (client.X & 0xFFFF));
            PostMessage(this.gameWindow, down ? WmRightButtonDown : WmRightButtonUp, down ? MkRightButton : 0, position);
            return;
        }

        var inputs = new Input[1];
        inputs[0].Type = InputMouse;
        inputs[0].Mouse.Flags = down ? MouseEventRightDown : MouseEventRightUp;
        SendInput(1, inputs, Marshal.SizeOf<Input>());
    }

    private bool TryGetClientCenter(out Point client, out Point screen)
    {
        client = default;
        screen = default;
        if (this.gameWindow == IntPtr.Zero || !GetClientRect(this.gameWindow, out var rect))
            return false;

        client = new Point { X = (rect.Right - rect.Left) / 2, Y = (rect.Bottom - rect.Top) / 2 };
        screen = client;
        return ClientToScreen(this.gameWindow, ref screen);
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int virtualKey);

    [DllImport("user32.dll")]
    private static extern bool SetCursorPos(int x, int y);

    [DllImport("user32.dll")]
    private static extern bool GetClientRect(IntPtr window, out Rect rect);

    [DllImport("user32.dll")]
    private static extern bool ClientToScreen(IntPtr window, ref Point point);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern uint SendInput(uint count, Input[] inputs, int size);

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MouseInput
    {
        public int X;
        public int Y;
        public uint Data;
        public uint Flags;
        public uint Time;
        public IntPtr ExtraInfo;
    }

    // The native INPUT union is as large as its biggest member, MOUSEINPUT.
    [StructLayout(LayoutKind.Sequential)]
    private struct Input
    {
        public uint Type;
        public MouseInput Mouse;
    }
}
