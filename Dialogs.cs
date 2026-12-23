namespace Switcher;

internal enum ListImportTarget
{
    ExcludedProcesses,
    RussianWords,
    EnglishWords,
    NeverCorrectWords,
}

internal sealed class ListImportTargetDialog : Form
{
    private readonly ComboBox _target = new();

    public ListImportTarget Target => _target.SelectedItem is TargetOption option
        ? option.Target
        : ListImportTarget.NeverCorrectWords;

    public ListImportTargetDialog(bool darkTheme)
    {
        SuspendLayout();
        Text = "Импорт списка";
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        MinimumSize = new Size(420, 210);
        ClientSize = new Size(460, 220);
        Font = new Font("Segoe UI", 10F);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16),
            RowCount = 3,
            ColumnCount = 1,
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        Controls.Add(root);

        root.Controls.Add(new Label
        {
            Text = "Куда добавить строки из файла?",
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(71, 85, 105),
        }, 0, 0);

        _target.Dock = DockStyle.Fill;
        _target.AccessibleName = "Куда добавить строки";
        _target.DropDownStyle = ComboBoxStyle.DropDownList;
        _target.Items.AddRange(
        [
            new TargetOption(ListImportTarget.ExcludedProcesses, "Исключённые процессы"),
            new TargetOption(ListImportTarget.RussianWords, "Русские слова"),
            new TargetOption(ListImportTarget.EnglishWords, "Английские слова"),
            new TargetOption(ListImportTarget.NeverCorrectWords, "Не исправлять"),
        ]);
        _target.SelectedIndex = 0;
        root.Controls.Add(_target, 0, 1);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
        };
        var ok = new Button
        {
            Text = "Импортировать",
            DialogResult = DialogResult.OK,
            Width = 150,
            Height = 36,
            AutoEllipsis = true,
        };
        var cancel = new Button
        {
            Text = "Отмена",
            DialogResult = DialogResult.Cancel,
            Width = 110,
            Height = 36,
            AutoEllipsis = true,
        };
        buttons.Controls.Add(ok);
        buttons.Controls.Add(cancel);
        root.Controls.Add(buttons, 0, 2);

        AcceptButton = ok;
        CancelButton = cancel;
        ApplyTheme(this, darkTheme);
        ResumeLayout(true);
    }

    private static void ApplyTheme(Control control, bool darkTheme)
    {
        var back = darkTheme ? Color.FromArgb(15, 23, 42) : Color.FromArgb(247, 249, 252);
        var surface = darkTheme ? Color.FromArgb(30, 41, 59) : Color.White;
        var text = darkTheme ? Color.FromArgb(226, 232, 240) : Color.FromArgb(24, 32, 43);
        control.BackColor = control is TextBox or ComboBox or Button ? surface : back;
        control.ForeColor = text;
        foreach (Control child in control.Controls)
        {
            ApplyTheme(child, darkTheme);
        }
    }

    private sealed record TargetOption(ListImportTarget Target, string Text)
    {
        public override string ToString()
        {
            return Text;
        }
    }
}

internal sealed class ProcessPickerDialog : Form
{
    private readonly ListBox _processes = new();

    public ProcessPickerDialog(
        IReadOnlyList<ProcessOption> options,
        IEnumerable<string> excludedProcesses,
        bool darkTheme)
    {
        SuspendLayout();
        Text = "Выбрать процессы";
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        MinimumSize = new Size(620, 520);
        ClientSize = new Size(720, 560);
        Font = new Font("Segoe UI", 10F);

        var excluded = new HashSet<string>(excludedProcesses, StringComparer.OrdinalIgnoreCase);
        var available = options.Where(option => !excluded.Contains(option.ProcessName)).ToArray();
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16),
            RowCount = 4,
            ColumnCount = 1,
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        Controls.Add(root);

        root.Controls.Add(new Label
        {
            Text = "Выберите приложения для исключения. Чтобы выбрать несколько, удерживайте Ctrl.",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
        }, 0, 0);

        var search = new TextBox
        {
            Dock = DockStyle.Fill,
            AccessibleName = "Поиск процессов",
            PlaceholderText = "Имя процесса или заголовок окна",
        };
        root.Controls.Add(search, 0, 1);
        _processes.Dock = DockStyle.Fill;
        _processes.AccessibleName = "Процессы для исключения";
        _processes.SelectionMode = SelectionMode.MultiExtended;
        _processes.HorizontalScrollbar = true;
        _processes.IntegralHeight = false;
        _processes.Items.AddRange(available);
        root.Controls.Add(_processes, 0, 2);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
        };
        var ok = new Button
        {
            Text = "Добавить",
            Enabled = false,
            Width = 160,
            Height = 34,
        };
        var cancel = new Button
        {
            Text = "Отмена",
            Width = 110,
            Height = 34,
            DialogResult = DialogResult.Cancel,
        };
        // A selection remains in effect when a different filter hides its rows.
        var selected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var filtering = false;
        _processes.SelectedIndexChanged += (_, _) =>
        {
            if (filtering) return;
            foreach (ProcessOption option in _processes.Items) selected.Remove(option.ProcessName);
            foreach (ProcessOption option in _processes.SelectedItems) selected.Add(option.ProcessName);
            ok.Enabled = selected.Count > 0;
            ok.Text = selected.Count == 0 ? "Добавить" : $"Добавить ({selected.Count})";
        };
        search.TextChanged += (_, _) =>
        {
            var query = search.Text.Trim();
            filtering = true;
            _processes.BeginUpdate();
            try
            {
                _processes.Items.Clear();
                foreach (var option in available)
                {
                    if (!option.ProcessName.Contains(query, StringComparison.OrdinalIgnoreCase)
                        && !option.Title.Contains(query, StringComparison.OrdinalIgnoreCase)) continue;

                    var index = _processes.Items.Add(option);
                    if (selected.Contains(option.ProcessName)) _processes.SetSelected(index, true);
                }
            }
            finally
            {
                _processes.EndUpdate();
                filtering = false;
            }
        };
        ok.Click += (_, _) =>
        {
            SelectedProcessNames = selected.ToArray();
            DialogResult = DialogResult.OK;
            Close();
        };
        buttons.Controls.Add(ok);
        buttons.Controls.Add(cancel);
        root.Controls.Add(buttons, 0, 3);

        AcceptButton = ok;
        CancelButton = cancel;
        ApplyTheme(darkTheme);
        ResumeLayout(true);
    }

    public IReadOnlyList<string> SelectedProcessNames { get; private set; } = [];

    private void ApplyTheme(bool darkTheme)
    {
        var back = darkTheme ? Color.FromArgb(18, 24, 32) : Color.FromArgb(247, 249, 252);
        var surface = darkTheme ? Color.FromArgb(30, 41, 59) : Color.White;
        var text = darkTheme ? Color.FromArgb(226, 232, 240) : Color.FromArgb(24, 32, 43);
        BackColor = back;
        ForeColor = text;
        foreach (Control control in Controls)
        {
            ApplyThemeTo(control, back, surface, text);
        }
    }

    private static void ApplyThemeTo(Control control, Color back, Color surface, Color text)
    {
        control.BackColor = control is TextBox or ListBox or ComboBox or Button ? surface : back;
        control.ForeColor = text;
        foreach (Control child in control.Controls)
        {
            ApplyThemeTo(child, back, surface, text);
        }
    }
}
