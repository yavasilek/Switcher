namespace Switcher;

internal static class KeyboardState
{
    private static readonly Keys[] TextInputModifiers = [Keys.ControlKey, Keys.Menu, Keys.ShiftKey];

    public static bool Matches(HotkeyBinding binding, Keys key)
    {
        return key == binding.Key
            && binding.IsUsable
            && IsKeyDown(Keys.ControlKey) == binding.Ctrl
            && IsKeyDown(Keys.Menu) == binding.Alt
            && IsKeyDown(Keys.ShiftKey) == binding.Shift;
    }

    public static bool HasCommandModifierDown()
    {
        return IsKeyDown(Keys.ControlKey) || IsKeyDown(Keys.Menu) || IsKeyDown(Keys.LWin) || IsKeyDown(Keys.RWin);
    }

    public static Keys[] GetPressedTextInputModifiers()
    {
        return TextInputModifiers
            .Where(IsKeyDown)
            .ToArray();
    }

    public static Keys[] GetStillPhysicallyPressedModifiers(IEnumerable<Keys> modifiers)
    {
        return modifiers
            .Where(IsKeyPhysicallyDown)
            .ToArray();
    }

    public static bool IsNavigationOrEditingKey(Keys key)
    {
        return key is Keys.Left or Keys.Right or Keys.Up or Keys.Down or Keys.Home or Keys.End
            or Keys.Delete or Keys.PageDown or Keys.PageUp or Keys.Escape or Keys.Tab or Keys.Enter;
    }

    private static bool IsKeyDown(Keys key)
    {
        return (NativeMethods.GetKeyState((int)key) & 0x8000) != 0;
    }

    private static bool IsKeyPhysicallyDown(Keys key)
    {
        return (NativeMethods.GetAsyncKeyState((int)key) & 0x8000) != 0;
    }
}

internal static class InputSender
{
    private const uint InputKeyboard = 1;
    private const uint KeyeventfKeyup = 0x0002;
    private const uint KeyeventfUnicode = 0x0004;

    public static bool ReplaceText(int backspaceCount, string text) =>
        ReplaceText(backspaceCount, text, out _);

    public static bool ReplaceText(int backspaceCount, string text, out bool noneSent)
    {
        noneSent = false;
        if (backspaceCount <= 0 && string.IsNullOrEmpty(text))
        {
            return true;
        }

        var modifiers = KeyboardState.GetPressedTextInputModifiers();
        if (!ReleaseModifiers(modifiers))
        {
            return false;
        }

        try
        {
            return NativeMethods.SendKeyboardInput(BuildReplacementInputs(backspaceCount, text).ToArray(), out noneSent);
        }
        finally
        {
            RestoreStillPressedModifiers(modifiers);
        }
    }

    public static bool ReplaceTextViaClipboard(int backspaceCount, string text, Func<bool> canSend)
    {
        using var clipboard = ClipboardBackup.Capture();
        if (!clipboard.TrySetText(text) || !canSend() || !clipboard.IsCurrent)
        {
            return false;
        }

        var modifiers = KeyboardState.GetPressedTextInputModifiers();
        if (!ReleaseModifiers(modifiers))
        {
            return false;
        }

        try
        {
            var inputs = BuildReplacementInputs(backspaceCount, "")
                .Concat(BuildChordInputs([Keys.ControlKey, Keys.V])).ToArray();
            if (!clipboard.IsCurrent || !NativeMethods.SendKeyboardInput(inputs))
            {
                return false;
            }
            Thread.Sleep(90);
            return true;
        }
        finally
        {
            RestoreStillPressedModifiers(modifiers);
        }
    }

    internal static NativeMethods.Input[] BuildModifierKeyUpsForSelfTest(IReadOnlyList<Keys> modifiers)
    {
        return BuildModifierKeyUps(modifiers).ToArray();
    }

    internal static NativeMethods.Input[] BuildModifierKeyDownsForSelfTest(IReadOnlyList<Keys> modifiers)
    {
        return BuildModifierKeyDowns(modifiers).ToArray();
    }

    internal static bool IsKeyUpInputForSelfTest(NativeMethods.Input input, Keys key)
    {
        return input.U.Ki.WVk == (ushort)key && (input.U.Ki.DwFlags & KeyeventfKeyup) != 0;
    }

    internal static bool IsKeyDownInputForSelfTest(NativeMethods.Input input, Keys key)
    {
        return input.U.Ki.WVk == (ushort)key && (input.U.Ki.DwFlags & KeyeventfKeyup) == 0;
    }

    public static bool SendChord(params Keys[] keys)
    {
        if (keys.Length == 0)
        {
            return true;
        }

        var modifiers = KeyboardState.GetPressedTextInputModifiers();
        if (!ReleaseModifiers(modifiers))
        {
            return false;
        }

        try
        {
            return NativeMethods.SendKeyboardInput(BuildChordInputs(keys).ToArray());
        }
        finally
        {
            RestoreStillPressedModifiers(modifiers);
        }
    }

    public static bool SendKey(Keys key)
    {
        return SendChord(key);
    }

    internal static NativeMethods.Input[] BuildChordInputsForSelfTest(IReadOnlyList<Keys> keys)
    {
        return BuildChordInputs(keys).ToArray();
    }

    private static bool ReleaseModifiers(IReadOnlyList<Keys> modifiers)
    {
        return modifiers.Count == 0
            || NativeMethods.SendKeyboardInput(BuildModifierKeyUps(modifiers).ToArray());
    }

    private static void RestoreStillPressedModifiers(IReadOnlyList<Keys> modifiers)
    {
        if (modifiers.Count == 0)
        {
            return;
        }

        var stillPressed = KeyboardState.GetStillPhysicallyPressedModifiers(modifiers);
        if (stillPressed.Length > 0)
        {
            NativeMethods.SendKeyboardInput(BuildModifierKeyDowns(stillPressed).ToArray());
        }
    }

    private static IEnumerable<NativeMethods.Input> BuildModifierKeyUps(IEnumerable<Keys> modifiers)
    {
        foreach (var modifier in modifiers.Reverse())
        {
            yield return KeyboardInput((ushort)modifier, 0, KeyeventfKeyup);
        }
    }

    private static IEnumerable<NativeMethods.Input> BuildModifierKeyDowns(IEnumerable<Keys> modifiers)
    {
        foreach (var modifier in modifiers)
        {
            yield return KeyboardInput((ushort)modifier, 0, 0);
        }
    }

    private static IEnumerable<NativeMethods.Input> BuildReplacementInputs(int backspaceCount, string text)
    {
        for (var i = 0; i < backspaceCount; i++)
        {
            yield return KeyboardInput((ushort)Keys.Back, 0, 0);
            yield return KeyboardInput((ushort)Keys.Back, 0, KeyeventfKeyup);
        }

        foreach (var ch in text)
        {
            yield return KeyboardInput(0, ch, KeyeventfUnicode);
            yield return KeyboardInput(0, ch, KeyeventfUnicode | KeyeventfKeyup);
        }
    }

    private static IEnumerable<NativeMethods.Input> BuildChordInputs(IReadOnlyList<Keys> keys)
    {
        foreach (var key in keys)
        {
            yield return KeyboardInput((ushort)key, 0, 0);
        }

        for (var i = keys.Count - 1; i >= 0; i--)
        {
            yield return KeyboardInput((ushort)keys[i], 0, KeyeventfKeyup);
        }
    }

    private static NativeMethods.Input KeyboardInput(ushort virtualKey, ushort scanCode, uint flags)
    {
        return new NativeMethods.Input
        {
            Type = InputKeyboard,
            U = new NativeMethods.InputUnion
            {
                Ki = new NativeMethods.Keybdinput
                {
                    WVk = virtualKey,
                    WScan = scanCode,
                    DwFlags = flags,
                    Time = 0,
                    DwExtraInfo = UIntPtr.Zero,
                },
            },
        };
    }
}
