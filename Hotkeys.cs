namespace Switcher;

internal sealed class HotkeyBinding
{
    public bool Ctrl { get; set; } = true;
    public bool Alt { get; set; } = true;
    public bool Shift { get; set; }
    public Keys Key { get; set; } = Keys.None;

    public bool IsUsable => (Ctrl || Alt) && AllowedKeys.Contains(Key);

    public static IReadOnlyList<Keys> AllowedKeys { get; } = BuildAllowedKeys();

    public static HotkeyBinding CtrlAlt(Keys key)
    {
        return new HotkeyBinding
        {
            Ctrl = true,
            Alt = true,
            Shift = false,
            Key = key,
        };
    }

    public static HotkeyBinding Normalize(HotkeyBinding? binding, HotkeyBinding fallback)
    {
        if (binding is null || !binding.IsUsable)
        {
            return fallback.Clone();
        }

        return binding.Clone();
    }

    public static bool HasDuplicates(IEnumerable<HotkeyBinding> bindings)
    {
        var chords = new HashSet<(Keys Key, bool Ctrl, bool Alt, bool Shift)>();
        return bindings.Any(b => b.IsUsable && !chords.Add((b.Key, b.Ctrl, b.Alt, b.Shift)));
    }

    public static string KeyDisplayName(Keys key)
    {
        return key switch
        {
            Keys.Space => "Space",
            Keys.Enter => "Enter",
            Keys.Back => "Backspace",
            Keys.Tab => "Tab",
            Keys.Escape => "Esc",
            _ => key.ToString(),
        };
    }

    public HotkeyBinding Clone()
    {
        return new HotkeyBinding
        {
            Ctrl = Ctrl,
            Alt = Alt,
            Shift = Shift,
            Key = Key,
        };
    }

    public override string ToString()
    {
        var parts = new List<string>(4);
        if (Ctrl)
        {
            parts.Add("Ctrl");
        }

        if (Alt)
        {
            parts.Add("Alt");
        }

        if (Shift)
        {
            parts.Add("Shift");
        }

        parts.Add(KeyDisplayName(Key));
        return string.Join("+", parts);
    }

    private static Keys[] BuildAllowedKeys()
    {
        var keys = new List<Keys>
        {
            Keys.Space,
            Keys.Enter,
            Keys.Back,
            Keys.Tab,
            Keys.Escape,
        };

        for (var key = (int)Keys.A; key <= (int)Keys.Z; key++)
        {
            keys.Add((Keys)key);
        }

        for (var key = (int)Keys.F1; key <= (int)Keys.F12; key++)
        {
            keys.Add((Keys)key);
        }

        return keys.ToArray();
    }
}

internal sealed class HotkeyRow
{
    private readonly Label _action = new();
    private readonly CheckBox _ctrl = new();
    private readonly CheckBox _alt = new();
    private readonly CheckBox _shift = new();
    private readonly ComboBox _key = new();

    public HotkeyRow(string action)
    {
        _action.Text = action;
        _action.Dock = DockStyle.Fill;
        _action.TextAlign = ContentAlignment.MiddleLeft;
        _ctrl.Dock = DockStyle.Fill;
        _alt.Dock = DockStyle.Fill;
        _shift.Dock = DockStyle.Fill;
        _key.Dock = DockStyle.Fill;
        _key.DropDownStyle = ComboBoxStyle.DropDownList;
        foreach (var key in HotkeyBinding.AllowedKeys)
        {
            _key.Items.Add(new KeyOption(key));
        }
    }

    public HotkeyBinding Binding => new()
    {
        Ctrl = _ctrl.Checked,
        Alt = _alt.Checked,
        Shift = _shift.Checked,
        Key = SelectedKey,
    };

    public void AddTo(TableLayoutPanel layout, int row)
    {
        layout.Controls.Add(_action, 0, row);
        layout.Controls.Add(_ctrl, 1, row);
        layout.Controls.Add(_alt, 2, row);
        layout.Controls.Add(_shift, 3, row);
        layout.Controls.Add(_key, 4, row);
    }

    public void SetBinding(HotkeyBinding binding)
    {
        _ctrl.Checked = binding.Ctrl;
        _alt.Checked = binding.Alt;
        _shift.Checked = binding.Shift;
        foreach (var item in _key.Items.OfType<KeyOption>())
        {
            if (item.Key == binding.Key)
            {
                _key.SelectedItem = item;
                return;
            }
        }

        _key.SelectedIndex = 0;
    }

    private Keys SelectedKey => _key.SelectedItem is KeyOption option
        ? option.Key
        : HotkeyBinding.AllowedKeys[0];

    private sealed record KeyOption(Keys Key)
    {
        public override string ToString()
        {
            return HotkeyBinding.KeyDisplayName(Key);
        }
    }
}
