using Mtf.Games.Interfaces;

namespace Mtf.Games.Console;

/// <summary>
/// Collects the key events of the console. A console reports key up as well, so a key stays pressed as long as it is held.
/// The game thread reads it: every call of <see cref="Poll"/> takes the events that arrived since the previous one.
/// </summary>
internal sealed class ConsoleInput
{
    private const ushort Escape = 0x1B;
    private const ushort Space = 0x20;
    private const ushort Left = 0x25;
    private const ushort Up = 0x26;
    private const ushort Right = 0x27;
    private const ushort Down = 0x28;
    private const ushort Enter = 0x0D;

    private readonly IntPtr handle = NativeConsole.GetStdHandle(NativeConsole.StandardInput);
    private readonly HashSet<ushort> pressed = [];

    // The keys that went down since the start of the game moment. A key that is tapped faster than a game moment is already up
    // when the game asks, but the game has to see it once, and every reader of the buttons in the moment has to see the same.
    private readonly HashSet<ushort> tapped = [];
    private readonly NativeConsole.InputRecord[] buffer = new NativeConsole.InputRecord[64];
    private uint originalMode;
    private bool modeChanged;

    /// <summary>
    /// No line input, no echo and no quick edit (a click on the window would freeze the game).
    /// Ctrl+C still ends the program.
    /// </summary>
    public void Start()
    {
        if (NativeConsole.GetConsoleMode(handle, out originalMode))
        {
            modeChanged = NativeConsole.SetConsoleMode(
                handle,
                NativeConsole.EnableProcessedInput | NativeConsole.EnableWindowInput | NativeConsole.EnableExtendedFlags);
        }
    }

    public void Stop()
    {
        if (modeChanged)
        {
            NativeConsole.SetConsoleMode(handle, originalMode);
            modeChanged = false;
        }
    }

    /// <summary>
    /// Starts a game moment: the keys that were tapped in the previous one are forgotten.
    /// </summary>
    public void BeginMoment()
    {
        tapped.Clear();
    }

    public IButtonStates Poll()
    {
        while (NativeConsole.GetNumberOfConsoleInputEvents(handle, out var count) && count > 0)
        {
            if (!NativeConsole.ReadConsoleInput(handle, buffer, (uint)buffer.Length, out var read))
            {
                break;
            }

            for (var i = 0; i < read; i++)
            {
                Apply(buffer[i]);
            }
        }

        var keys = new HashSet<ushort>(pressed);
        keys.UnionWith(tapped);
        return new ConsoleButtonStates(keys);
    }

    private void Apply(NativeConsole.InputRecord record)
    {
        if (record.EventType == NativeConsole.KeyEvent)
        {
            if (record.KeyDown != 0)
            {
                pressed.Add(record.VirtualKeyCode);
                tapped.Add(record.VirtualKeyCode);
            }
            else
            {
                pressed.Remove(record.VirtualKeyCode);
            }
        }
        else if (record.EventType == NativeConsole.FocusEvent && record.SetFocus == 0)
        {
            // The key up of a held key goes to another window when the console loses the focus.
            pressed.Clear();
        }
    }

    private sealed class ConsoleButtonStates(HashSet<ushort> keys) : IButtonStates, ISecondaryButtonStates, IKeyButtonStates
    {
        public bool IsUpButtonPressed() => keys.Contains(Up);

        public bool IsDownButtonPressed() => keys.Contains(Down);

        public bool IsLeftButtonPressed() => keys.Contains(Left);

        public bool IsRightButtonPressed() => keys.Contains(Right);

        public bool IsCenterButtonPressed() => keys.Contains(Space);

        public bool IsBackButtonPressed() => keys.Contains(Escape);

        public bool IsSecondaryButtonPressed() => keys.Contains(Enter);

        public bool IsAnyButtonPressed() => keys.Count > 0;

        // The virtual key codes of the letters and the digits are their upper case characters.
        public bool IsKeyPressed(char key) => Char.IsAsciiLetterOrDigit(key) && keys.Contains(Char.ToUpperInvariant(key));
    }
}
