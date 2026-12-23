using System.Text;

namespace Switcher;

internal sealed class SettingsForm : Form
{
    private readonly SwitcherApplicationContext _context;
    private readonly Icon _windowIcon = TrayIconFactory.Create();
    private readonly TabControl _tabs = new();
    private TabPage? _installTab;
    private readonly Label _statusLabel = new();
    private readonly Label _lastActionLabel = new();
    private readonly Label _contextHotkey = new() { AutoSize = true, Margin = new Padding(10, 8, 3, 3) };
    private readonly CheckBox _autoSwitch = new();
    private readonly CheckBox _sound = new();
    private readonly CheckBox _paused = new();
    private readonly CheckBox _startup = new();
    private readonly CheckBox _autoCheckUpdates = new();
    private readonly CheckBox _learnFromManualCorrections = new();
    private readonly CheckBox _aggressiveShortWords = new();
    private readonly CheckBox _clipboardFallback = new();
    private readonly CheckBox _autoHealKeyboardHook = new();
    private readonly CheckBox _ignorePasswordFields = new();
    private readonly CheckBox _darkTheme = new();
    private readonly ComboBox _correctionProfile = new();
    private readonly ComboBox _enToRuSound = new();
    private readonly ComboBox _ruToEnSound = new();
    private readonly Label _hotkeysLabel = new();
    private readonly HotkeyRow _convertLineHotkey = new("Последние несколько слов");
    private readonly HotkeyRow _convertWordHotkey = new("Текущее или последнее слово");
    private readonly HotkeyRow _convertSelectionHotkey = new("Выделенный текст");
    private readonly HotkeyRow _undoHotkey = new("Откат автозамены");
    private readonly HotkeyRow _pauseHotkey = new("Пауза");
    private readonly TextBox _excludedProcesses = new();
    private readonly TextBox _russianWords = new();
    private readonly TextBox _englishWords = new();
    private readonly TextBox _neverCorrectWords = new();
    private readonly DataGridView _autoReplacementsGrid = new();
    private readonly TextBox _diagnostics = new();
    private readonly ListBox _history = new();
    private readonly ListBox _decisionLog = new();
    private readonly TextBox _decisionDetails = new();
    private readonly TextBox _decisionSearch = new();
    private readonly ComboBox _decisionFilter = new();
    private readonly Label _installStatus = new();
    private readonly Label _updateStatus = new();
    private readonly ProgressBar _updateProgress = new();
    private readonly Button _pauseTwoMinutesButton = new();
    private readonly Button _addActiveProcessButton = new();
    private readonly Button _pickProcessesButton = new();
    private readonly Button _importListsButton = new();
    private readonly Button _installButton = new();
    private readonly Button _uninstallButton = new();
    private readonly Button _checkUpdateButton = new();
    private readonly Button _installUpdateButton = new();
    private readonly Button _saveHotkeysButton = new();
    private readonly Button _resetHotkeysButton = new();
    private readonly Button _saveReplacementsButton = new();
    private readonly Button _deleteReplacementButton = new();
    private readonly Button _clearLearnedReplacementsButton = new();
    private readonly Button _alwaysCorrectDecisionButton = new();
    private readonly Button _neverCorrectDecisionButton = new();
    private readonly Button _clearDecisionLogButton = new();
    private readonly Button _clearDecisionFilterButton = new();
    private readonly Button _refreshDiagnosticsButton = new();
    private readonly Button _reinstallHookButton = new();
    private readonly Button _exportSettingsButton = new();
    private readonly Button _importSettingsButton = new();
    private readonly Button _showFirstRunHintButton = new();
    private Action _loadContextSettings = null!;
    private bool? _appliedDarkTheme;
    private bool _replacementsEdited;
    private AutoReplacementRule[]? _displayedRules;
    private bool _updating;
    private bool _installingUpdate;

    public SettingsForm(SwitcherApplicationContext context)
    {
        _context = context;
        SuspendLayout();
        Text = "Настройки Switcher";
        Icon = _windowIcon;
        ShowIcon = true;
        FormClosed += (_, _) => _windowIcon.Dispose();
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        MinimumSize = new Size(900, 560);
        ClientSize = new Size(1040, 704);
        Font = new Font("Segoe UI", 10F);
        BackColor = Color.FromArgb(247, 249, 252);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(14, 8, 14, 8),
            RowCount = 3,
            ColumnCount = 1,
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
        Controls.Add(root);

        var header = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.Controls.Add(new Label
        {
            Text = "Switcher",
            Anchor = AnchorStyles.Left,
            AutoSize = true,
            Font = new Font("Segoe UI Semibold", 20F),
            ForeColor = Color.FromArgb(24, 32, 43),
        }, 0, 0);

        _statusLabel.Dock = DockStyle.Fill;
        _statusLabel.TextAlign = ContentAlignment.MiddleRight;
        _statusLabel.AutoEllipsis = true;
        _statusLabel.UseMnemonic = false;
        _statusLabel.ForeColor = Color.FromArgb(71, 85, 105);
        header.Controls.Add(_statusLabel, 1, 0);
        root.Controls.Add(header, 0, 0);

        _tabs.Dock = DockStyle.Fill;
        _tabs.AccessibleName = "Разделы настроек";
        _tabs.Multiline = true;
        _tabs.SizeMode = TabSizeMode.Normal;
        _tabs.TabPages.Add(CreateGeneralTab());
        _tabs.TabPages.Add(CreateContextTab());
        _tabs.TabPages.Add(CreateListsTab());
        _tabs.TabPages.Add(CreateReplacementsTab());
        _tabs.TabPages.Add(CreateSettingsTab());
        _tabs.TabPages.Add(CreateDecisionLogTab());
        _tabs.TabPages.Add(CreateHistoryTab());
        _tabs.TabPages.Add(CreateDiagnosticsTab());
        _tabs.TabPages.Add(CreateInstallTab());
        root.Controls.Add(_tabs, 0, 1);

        var footer = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _lastActionLabel.Dock = DockStyle.Fill;
        _lastActionLabel.AutoEllipsis = true;
        _lastActionLabel.TextAlign = ContentAlignment.MiddleLeft;
        _lastActionLabel.UseMnemonic = false;
        footer.Controls.Add(_lastActionLabel, 0, 0);
        var close = new Button
        {
            Text = "Закрыть окно",
            AccessibleDescription = "Switcher продолжит работать в трее",
            Anchor = AnchorStyles.Right,
            Width = 150,
            Height = 36,
        };
        close.Click += (_, _) => Close();
        footer.Controls.Add(close, 1, 0);
        root.Controls.Add(footer, 0, 2);

        BindEvents();
        ReloadEditors();
        RefreshFromSettings();
        ResumeLayout(true);
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        foreach (TabPage tab in _tabs.TabPages)
        {
            if (tab.AutoScroll && tab.Controls.Count > 0)
            {
                tab.AutoScrollMinSize = tab.Controls[0].MinimumSize;
            }
        }

        var area = Screen.FromControl(this).WorkingArea;
        MinimumSize = new Size(Math.Min(MinimumSize.Width, area.Width), Math.Min(MinimumSize.Height, area.Height));
        Size = new Size(Math.Min(Width, area.Width), Math.Min(Height, area.Height));
        CenterToScreen();
    }

    // Preserve drafts while changing unrelated settings or pausing via the tray.
    private void ReloadEditors()
    {
        _loadContextSettings();
        LoadHotkeys();
        _replacementsEdited = false;
        _displayedRules = null;
        _excludedProcesses.Text = LinesFrom(_context.Settings.ExcludedProcesses);
        _russianWords.Text = LinesFrom(_context.Settings.CustomRussianWords);
        _englishWords.Text = LinesFrom(_context.Settings.CustomEnglishWords);
        _neverCorrectWords.Text = LinesFrom(_context.Settings.CustomNeverCorrectWords);
        RefreshReplacementRules();
    }

    private void LoadHotkeys()
    {
        _convertWordHotkey.SetBinding(_context.Settings.ConvertWordHotkey);
        _convertSelectionHotkey.SetBinding(_context.Settings.ConvertSelectionHotkey);
        _convertLineHotkey.SetBinding(_context.Settings.ConvertLineHotkey);
        _undoHotkey.SetBinding(_context.Settings.UndoHotkey);
        _pauseHotkey.SetBinding(_context.Settings.PauseHotkey);
    }

    public void RefreshFromSettings()
    {
        _updating = true;
        try
        {
            RefreshSwitches();
        }
        finally
        {
            _updating = false;
        }

        UpdateStatus();
        UpdateHotkeysLabel();
        RefreshActiveTab();
        if (_appliedDarkTheme != _context.Settings.DarkTheme)
        {
            ApplyTheme();
            _appliedDarkTheme = _context.Settings.DarkTheme;
        }
    }

    private void RefreshSwitches()
    {
        _autoSwitch.Checked = _context.Settings.AutoSwitch;
        _sound.Checked = _context.Settings.Sound;
        _paused.Checked = _context.Settings.Paused;
        _startup.Checked = StartupManager.IsEnabledForPath(InstallManager.PreferredStartupPath);
        _autoCheckUpdates.Checked = _context.Settings.AutoCheckUpdates;
        _learnFromManualCorrections.Checked = _context.Settings.LearnFromManualCorrections;
        _aggressiveShortWords.Checked = _context.Settings.AggressiveShortWords;
        _clipboardFallback.Checked = _context.Settings.ClipboardFallback;
        _autoHealKeyboardHook.Checked = _context.Settings.AutoHealKeyboardHook;
        _ignorePasswordFields.Checked = _context.Settings.IgnorePasswordFields;
        _darkTheme.Checked = _context.Settings.DarkTheme;
        SetProfileComboValue(_context.Settings.CorrectionProfile);
        SetComboValue(_enToRuSound, _context.Settings.EnToRuSound);
        SetComboValue(_ruToEnSound, _context.Settings.RuToEnSound);
    }

    private void RefreshActiveTab()
    {
        if (_tabs.SelectedTab is not { } tab)
        {
            return;
        }

        if (tab.Contains(_autoReplacementsGrid)) RefreshReplacementRules();
        else if (tab.Contains(_history)) RefreshHistory();
        else if (tab.Contains(_decisionLog)) RefreshDecisionLog();
        else if (tab.Contains(_diagnostics)) RefreshDiagnostics();
        else if (tab == _installTab) RefreshInstallState();
    }

    public void ShowInstallTab()
    {
        if (InvokeRequired)
        {
            BeginInvoke(ShowInstallTab);
            return;
        }

        if (_installTab is not null)
        {
            _tabs.SelectedTab = _installTab;
        }

        if (WindowState == FormWindowState.Minimized)
        {
            WindowState = FormWindowState.Normal;
        }

        Show();
        Activate();
    }

    public void RefreshReplacementRules()
    {
        if (IsDisposed)
        {
            return;
        }

        if (InvokeRequired)
        {
            BeginInvoke(RefreshReplacementRules);
            return;
        }

        if (_tabs.SelectedTab?.Contains(_autoReplacementsGrid) != true || _replacementsEdited
            || _autoReplacementsGrid.IsCurrentCellInEditMode
            || (_displayedRules is not null && _displayedRules.SequenceEqual(_context.Settings.CustomAutoReplacements)))
        {
            return;
        }

        _displayedRules = _context.Settings.CustomAutoReplacements.Select(rule => rule with { }).ToArray();
        PopulateReplacementGrid(_displayedRules);
    }

    public void RefreshHistory()
    {
        if (IsDisposed)
        {
            return;
        }

        if (InvokeRequired)
        {
            BeginInvoke(RefreshHistory);
            return;
        }

        if (_tabs.SelectedTab?.Contains(_history) == true)
        {
            RefreshList(_history, _context.History);
        }
    }

    public void RefreshDecisionLog()
    {
        if (IsDisposed)
        {
            return;
        }

        if (InvokeRequired)
        {
            BeginInvoke(RefreshDecisionLog);
            return;
        }

        if (_tabs.SelectedTab?.Contains(_decisionLog) == true)
        {
            RefreshList(_decisionLog, FilterDecisionLog(_context.DecisionLog));
            _clearDecisionFilterButton.Enabled = _decisionSearch.TextLength != 0 || _decisionFilter.SelectedIndex > 0;
            _clearDecisionLogButton.Enabled = _context.DecisionLog.Count != 0;
            UpdateDecisionButtons();
        }
    }

    private static void RefreshList(ListBox list, IEnumerable<object> items)
    {
        var next = items.ToArray();
        if (list.Items.Cast<object>().SequenceEqual(next))
        {
            return;
        }

        var selected = list.SelectedItem;
        var top = list.TopIndex;
        var first = top > 0 && top < list.Items.Count ? list.Items[top] : null;
        list.BeginUpdate();
        try
        {
            list.Items.Clear();
            list.Items.AddRange(next);
            if (selected is not null) list.SelectedItem = selected;
            if (first is not null)
            {
                var index = list.Items.IndexOf(first);
                if (index >= 0) list.TopIndex = index;
            }
        }
        finally
        {
            list.EndUpdate();
        }
    }

    private IEnumerable<DecisionLogItem> FilterDecisionLog(IEnumerable<DecisionLogItem> items)
    {
        var query = _decisionSearch.Text.Trim();
        var filter = _decisionFilter.SelectedItem as string ?? "Все";
        foreach (var item in items)
        {
            if (!MatchesDecisionFilter(item, filter))
            {
                continue;
            }

            if (query.Length > 0 && !MatchesDecisionSearch(item, query))
            {
                continue;
            }

            yield return item;
        }
    }

    private static bool MatchesDecisionFilter(DecisionLogItem item, string filter)
    {
        return filter switch
        {
            "Исправлено" => item.Applied,
            "Пропущено" => !item.Applied,
            "Авто" => item.Kind.Contains("авто", StringComparison.OrdinalIgnoreCase),
            "Ручная" => item.Kind.Contains("руч", StringComparison.OrdinalIgnoreCase),
            "Выделение" => item.Kind.Contains("выдел", StringComparison.OrdinalIgnoreCase),
            _ => true,
        };
    }

    private static bool MatchesDecisionSearch(DecisionLogItem item, string query)
    {
        return item.Original.Contains(query, StringComparison.OrdinalIgnoreCase)
            || item.Corrected.Contains(query, StringComparison.OrdinalIgnoreCase)
            || item.Reason.Contains(query, StringComparison.OrdinalIgnoreCase)
            || item.Kind.Contains(query, StringComparison.OrdinalIgnoreCase)
            || item.ToString().Contains(query, StringComparison.OrdinalIgnoreCase);
    }

    public void SetLastAction(string text)
    {
        if (IsDisposed)
        {
            return;
        }

        if (InvokeRequired)
        {
            BeginInvoke(() => SetLastAction(text));
            return;
        }

        _lastActionLabel.Text = "Последнее действие: " + text;
        UpdateStatus();
    }

    public void RefreshDiagnostics()
    {
        if (IsDisposed)
        {
            return;
        }

        if (InvokeRequired)
        {
            BeginInvoke(RefreshDiagnostics);
            return;
        }

        if (_tabs.SelectedTab?.Contains(_diagnostics) == true && !_diagnostics.Focused)
        {
            _diagnostics.Text = _context.DiagnosticsText;
        }
    }

    private TabPage CreateGeneralTab()
    {
        var page = new TabPage("Основное") { AutoScroll = true };
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(14),
            MinimumSize = new Size(760, 518),
            RowCount = 6,
            ColumnCount = 1,
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 166));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 132));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 90));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        page.Controls.Add(layout);

        var profileGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
        };
        profileGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190));
        profileGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        profileGrid.Controls.Add(new Label
        {
            Text = "Профиль",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
        }, 0, 0);
        _correctionProfile.AccessibleName = "Профиль исправления";
        ConfigureProfileCombo(_correctionProfile);
        profileGrid.Controls.Add(_correctionProfile, 1, 0);
        layout.Controls.Add(profileGrid, 0, 0);

        ConfigureCheckBox(_autoSwitch, "Исправлять после пробела или знака");
        ConfigureCheckBox(_sound, "Звук при смене раскладки");
        ConfigureCheckBox(_paused, "Пауза");
        ConfigureCheckBox(_startup, "Запуск вместе с Windows");
        ConfigureCheckBox(_ignorePasswordFields, "Пропускать поля паролей");
        ConfigureCheckBox(_aggressiveShortWords, "Чаще исправлять короткие слова");
        ConfigureCheckBox(_clipboardFallback, "Запасная вставка через буфер");
        ConfigureCheckBox(_autoHealKeyboardHook, "Восстанавливать обработчик клавиатуры");
        ConfigureCheckBox(_darkTheme, "Тёмная тема");

        var optionGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 5,
        };
        optionGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        optionGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        for (var row = 0; row < 5; row++)
        {
            optionGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        }

        optionGrid.Controls.Add(_autoSwitch, 0, 0);
        optionGrid.Controls.Add(_sound, 1, 0);
        optionGrid.Controls.Add(_paused, 0, 1);
        optionGrid.Controls.Add(_startup, 1, 1);
        optionGrid.Controls.Add(_ignorePasswordFields, 0, 2);
        optionGrid.Controls.Add(_aggressiveShortWords, 1, 2);
        optionGrid.Controls.Add(_clipboardFallback, 0, 3);
        optionGrid.Controls.Add(_autoHealKeyboardHook, 1, 3);
        optionGrid.Controls.Add(_darkTheme, 0, 4);
        layout.Controls.Add(optionGrid, 0, 1);

        var pauseButtons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
        };
        ConfigureButton(_pauseTwoMinutesButton, "Пауза на 2 минуты", 190);
        pauseButtons.Controls.Add(_pauseTwoMinutesButton);
        layout.Controls.Add(pauseButtons, 0, 2);

        _hotkeysLabel.Dock = DockStyle.Fill;
        _hotkeysLabel.ForeColor = Color.FromArgb(51, 65, 85);
        layout.Controls.Add(_hotkeysLabel, 0, 3);

        var soundGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 2,
        };
        soundGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
        soundGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        soundGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 160));
        ConfigureCombo(_enToRuSound);
        ConfigureCombo(_ruToEnSound);
        AddSoundRow(soundGrid, 0, "EN → RU", _enToRuSound, () => _context.TestSound(LayoutDirection.LatinToCyrillic));
        AddSoundRow(soundGrid, 1, "RU → EN", _ruToEnSound, () => _context.TestSound(LayoutDirection.CyrillicToLatin));
        layout.Controls.Add(soundGrid, 0, 4);

        return page;
    }

    private TabPage CreateSettingsTab()
    {
        var page = new TabPage("Настройки") { AutoScroll = true };
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            MinimumSize = new Size(760, 540),
            Padding = new Padding(14),
            RowCount = 8,
            ColumnCount = 1,
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 238));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 92));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        page.Controls.Add(layout);

        layout.Controls.Add(new Label
        {
            Text = "Горячие клавиши",
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI Semibold", 10F),
            ForeColor = Color.FromArgb(24, 32, 43),
        }, 0, 0);

        var hotkeyGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 5,
            RowCount = 6,
        };
        hotkeyGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 280));
        hotkeyGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 70));
        hotkeyGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 70));
        hotkeyGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 70));
        hotkeyGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var row = 0; row < 6; row++)
        {
            hotkeyGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        }

        AddHeader(hotkeyGrid, 0, "Действие");
        AddHeader(hotkeyGrid, 1, "Ctrl");
        AddHeader(hotkeyGrid, 2, "Alt");
        AddHeader(hotkeyGrid, 3, "Shift");
        AddHeader(hotkeyGrid, 4, "Клавиша");
        _convertWordHotkey.AddTo(hotkeyGrid, 1);
        _convertSelectionHotkey.AddTo(hotkeyGrid, 2);
        _convertLineHotkey.AddTo(hotkeyGrid, 3);
        _undoHotkey.AddTo(hotkeyGrid, 4);
        _pauseHotkey.AddTo(hotkeyGrid, 5);
        for (var row = 1; row <= 5; row++)
        {
            var action = hotkeyGrid.GetControlFromPosition(0, row)?.Text;
            for (var column = 1; column <= 4; column++)
            {
                var key = hotkeyGrid.GetControlFromPosition(column, 0)?.Text;
                if (hotkeyGrid.GetControlFromPosition(column, row) is { } control)
                {
                    control.AccessibleName = $"{action}, {key}";
                }
            }
        }
        layout.Controls.Add(hotkeyGrid, 0, 1);

        var hotkeyButtons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
        };
        ConfigureButton(_saveHotkeysButton, "Сохранить клавиши", 260);
        ConfigureButton(_resetHotkeysButton, "Вернуть стандартные", 290);
        hotkeyButtons.Controls.Add(_saveHotkeysButton);
        hotkeyButtons.Controls.Add(_resetHotkeysButton);
        layout.Controls.Add(hotkeyButtons, 0, 2);

        layout.Controls.Add(new Label
        {
            Text = "Перенос настроек",
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI Semibold", 10F),
            ForeColor = Color.FromArgb(24, 32, 43),
        }, 0, 4);

        var dataButtons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
        };
        ConfigureButton(_exportSettingsButton, "Экспорт JSON", 160);
        ConfigureButton(_importSettingsButton, "Импорт JSON", 160);
        ConfigureButton(_showFirstRunHintButton, "Показать подсказку", 210);
        dataButtons.Controls.Add(_exportSettingsButton);
        dataButtons.Controls.Add(_importSettingsButton);
        dataButtons.Controls.Add(_showFirstRunHintButton);
        layout.Controls.Add(dataButtons, 0, 5);

        layout.Controls.Add(new Label
        {
            Text = "В JSON попадут ваши слова, замены и тексты сниппетов. Храните файл в безопасном месте. История, журнал решений и сведения о проверке обновлений в него не входят. Импорт заменит настройки, сохранив автозапуск Windows.",
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(71, 85, 105),
        }, 0, 6);

        return page;
    }

    private TabPage CreateContextTab()
    {
        var page = new TabPage("Контекст") { AutoScroll = true, Padding = new Padding(14) };
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 1,
            RowCount = 0,
        };

        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var memory = new CheckBox { AutoSize = true, Text = "Запоминать раскладку каждого окна" };
        var appRulesEnabled = new CheckBox { AutoSize = true, Text = "Применять правила раскладки приложений" };
        var latinFields = new CheckBox { AutoSize = true, Text = "Включать EN в адресных строках и полях электронной почты" };
        var escapeUndo = new CheckBox { AutoSize = true, Text = "Esc отменяет последнее исправление и запоминает отказ" };
        var caps = new CheckBox { AutoSize = true, Text = "Caps Lock переключает RU/EN" };
        var snippetsEnabled = new CheckBox { AutoSize = true, Text = "Включить многострочные сниппеты" };
        foreach (var control in new Control[] { memory, appRulesEnabled, latinFields, escapeUndo, caps, snippetsEnabled })
        {
            layout.Controls.Add(control);
        }

        layout.Controls.Add(new Label { AutoSize = true, Margin = new Padding(3, 14, 3, 3), Text = "По одному правилу на строку. Примеры — chrome=EN, telegram=RU, code=AUTO" });
        var rules = new TextBox { AccessibleName = "Правила раскладки приложений", Multiline = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Top, Height = 94 };
        layout.Controls.Add(rules);

        layout.Controls.Add(new Label { AutoSize = true, Margin = new Padding(3, 14, 3, 3), Text = "Сниппеты в формате «триггер => текст». Новая строка — \\n, обратная косая черта — \\\\. Чтобы отключить сниппет, добавьте «# » в начале строки." });
        var snippets = new TextBox { AccessibleName = "Сниппеты", Multiline = true, ScrollBars = ScrollBars.Both, WordWrap = false, Dock = DockStyle.Top, Height = 115 };
        layout.Controls.Add(snippets);

        var wordsPanel = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight };
        wordsPanel.Controls.Add(new Label { AutoSize = true, Margin = new Padding(3, 8, 6, 3), Text = "Сколько последних слов исправлять" });
        var wordCount = new NumericUpDown { AccessibleName = "Количество последних слов", Minimum = 1, Maximum = 20, Width = 60 };
        wordsPanel.Controls.Add(wordCount);
        wordsPanel.Controls.Add(_contextHotkey);
        layout.Controls.Add(wordsPanel);

        _loadContextSettings = () =>
        {
            var current = _context.Settings;
            memory.Checked = current.EnableWindowLayoutMemory;
            appRulesEnabled.Checked = current.EnableApplicationLayoutRules;
            latinFields.Checked = current.ForceLatinInWebFields;
            escapeUndo.Checked = current.EscapeUndo;
            caps.Checked = current.CapsLockSwitch;
            snippetsEnabled.Checked = current.EnableSnippets;
            wordCount.Value = current.ConvertRecentWordCount;
            rules.Text = string.Join(Environment.NewLine, current.ApplicationLayoutRules);
            snippets.Text = string.Join(Environment.NewLine, current.Snippets);
        };

        var save = new Button { AutoSize = true, Text = "Сохранить контекстные настройки", Margin = new Padding(3, 14, 3, 3) };
        save.Click += (_, _) =>
        {
            var ruleLines = rules.Lines.Where(line => !string.IsNullOrWhiteSpace(line)).ToArray();
            var snippetLines = snippets.Lines.Where(line => !string.IsNullOrWhiteSpace(line)).ToArray();
            var parsedRules = ApplicationLayoutRule.Parse(ruleLines);
            var parsedSnippets = SnippetRule.Parse(snippetLines);
            if (parsedRules.Count != ruleLines.Length || parsedSnippets.Count != snippetLines.Length)
            {
                var ruleError = parsedRules.Count != ruleLines.Length;
                MessageBox.Show(this, ruleError
                    ? "Проверьте правила приложений. Каждое приложение должно встречаться один раз с раскладкой RU, EN или AUTO."
                    : "Проверьте сниппеты. Для каждой строки нужен уникальный триггер без пробелов и текст длиной до 4000 символов.",
                    "Настройки не сохранены", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                (ruleError ? rules : snippets).Focus();
                return;
            }

            _context.UpdateSettings(settings =>
            {
                settings.EnableWindowLayoutMemory = memory.Checked;
                settings.EnableApplicationLayoutRules = appRulesEnabled.Checked;
                settings.ForceLatinInWebFields = latinFields.Checked;
                settings.EscapeUndo = escapeUndo.Checked;
                settings.CapsLockSwitch = caps.Checked;
                settings.EnableSnippets = snippetsEnabled.Checked;
                settings.ConvertRecentWordCount = (int)wordCount.Value;
                settings.ApplicationLayoutRules = parsedRules;
                settings.Snippets = parsedSnippets;
            });
            SetLastAction("Контекстные настройки сохранены");
        };
        layout.Controls.Add(save);
        layout.Controls.Add(new Label
        {
            AutoSize = true,
            MaximumSize = new Size(780, 0),
            Margin = new Padding(3, 16, 3, 3),
            Text = "Источники идей: KeyboardSwitcher — память окон и Esc-откат; Mahou — CapsLock, строки и сниппеты; Kright — правила приложений и контекст полей.",
        });
        page.Controls.Add(layout);
        return page;
    }

    private TabPage CreateListsTab()
    {
        var page = new TabPage("Списки") { AutoScroll = true };
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            MinimumSize = new Size(800, 260),
            Padding = new Padding(14),
            ColumnCount = 4,
            RowCount = 3,
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        page.Controls.Add(layout);

        AddHeader(layout, 0, "Исключённые процессы");
        AddHeader(layout, 1, "Русские слова");
        AddHeader(layout, 2, "Английские слова");
        AddHeader(layout, 3, "Не исправлять");
        ConfigureTextArea(_excludedProcesses, "Исключённые процессы");
        ConfigureTextArea(_russianWords, "Русские слова");
        ConfigureTextArea(_englishWords, "Английские слова");
        ConfigureTextArea(_neverCorrectWords, "Слова без исправления");
        layout.Controls.Add(_excludedProcesses, 0, 1);
        layout.Controls.Add(_russianWords, 1, 1);
        layout.Controls.Add(_englishWords, 2, 1);
        layout.Controls.Add(_neverCorrectWords, 3, 1);

        var excludeButtons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
        };
        ConfigureButton(_addActiveProcessButton, "Добавить активное", 180);
        ConfigureButton(_pickProcessesButton, "Выбрать процессы", 180);
        ConfigureButton(_importListsButton, "Импорт TXT/CSV", 160);
        excludeButtons.Controls.Add(_addActiveProcessButton);
        excludeButtons.Controls.Add(_pickProcessesButton);
        excludeButtons.Controls.Add(_importListsButton);
        layout.Controls.Add(excludeButtons, 0, 2);
        layout.SetColumnSpan(excludeButtons, 3);

        var save = new Button
        {
            Text = "Сохранить списки",
            Dock = DockStyle.Right,
            Width = 150,
            Height = 32,
        };
        save.Click += (_, _) => SaveLists();
        layout.Controls.Add(save, 3, 2);

        return page;
    }

    private TabPage CreateReplacementsTab()
    {
        var page = new TabPage("Замены") { AutoScroll = true };
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            MinimumSize = new Size(720, 360),
            Padding = new Padding(14),
            RowCount = 5,
            ColumnCount = 1,
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
        page.Controls.Add(layout);

        ConfigureCheckBox(_learnFromManualCorrections, "Учиться на ручной конвертации слов");
        layout.Controls.Add(_learnFromManualCorrections, 0, 0);

        layout.Controls.Add(new Label
        {
            Text = "Точечные автозамены применяются до эвристики и словаря. Выключенные правила остаются в списке, но не применяются.",
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(71, 85, 105),
        }, 0, 1);

        ConfigureReplacementGrid(_autoReplacementsGrid);
        _autoReplacementsGrid.CellValueChanged += (_, _) => _replacementsEdited = true;
        _autoReplacementsGrid.UserDeletedRow += (_, _) => _replacementsEdited = true;
        layout.Controls.Add(_autoReplacementsGrid, 0, 2);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
        };
        ConfigureButton(_saveReplacementsButton, "Сохранить замены", 200);
        ConfigureButton(_deleteReplacementButton, "Удалить выбранные", 190);
        ConfigureButton(_clearLearnedReplacementsButton, "Очистить выученные", 220);
        buttons.Controls.Add(_saveReplacementsButton);
        buttons.Controls.Add(_deleteReplacementButton);
        buttons.Controls.Add(_clearLearnedReplacementsButton);
        layout.Controls.Add(buttons, 0, 3);

        layout.Controls.Add(new Label
        {
            Text = "Обучение добавляет только ручные исправления одиночных слов в разных раскладках. Выделенный текст не добавляется в правила.",
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(71, 85, 105),
        }, 0, 4);

        return page;
    }

    private TabPage CreateDecisionLogTab()
    {
        var page = new TabPage("Журнал") { AutoScroll = true };
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            MinimumSize = new Size(760, 372),
            Padding = new Padding(14),
            RowCount = 5,
            ColumnCount = 1,
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 76));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        page.Controls.Add(layout);

        layout.Controls.Add(new Label
        {
            Text = "Журнал хранится в памяти до выхода из Switcher. Выберите строку, чтобы увидеть причину решения, добавить замену или запретить исправление.",
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(71, 85, 105),
        }, 0, 0);

        var filterBar = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 5,
            RowCount = 1,
        };
        filterBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 76));
        filterBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        filterBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 104));
        filterBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190));
        filterBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 126));
        filterBar.Controls.Add(new Label
        {
            Text = "Поиск",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
        }, 0, 0);
        _decisionSearch.Dock = DockStyle.Fill;
        _decisionSearch.AccessibleName = "Поиск в журнале";
        _decisionSearch.PlaceholderText = "слово, причина или тип";
        filterBar.Controls.Add(_decisionSearch, 1, 0);
        filterBar.Controls.Add(new Label
        {
            Text = "Показать",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
        }, 2, 0);
        _decisionFilter.Dock = DockStyle.Fill;
        _decisionFilter.AccessibleName = "Тип решения";
        _decisionFilter.DropDownStyle = ComboBoxStyle.DropDownList;
        if (_decisionFilter.Items.Count == 0)
        {
            _decisionFilter.Items.AddRange(["Все", "Исправлено", "Пропущено", "Авто", "Ручная", "Выделение"]);
            _decisionFilter.SelectedIndex = 0;
        }

        filterBar.Controls.Add(_decisionFilter, 3, 0);
        ConfigureButton(_clearDecisionFilterButton, "Сброс", 100);
        _clearDecisionFilterButton.Dock = DockStyle.Fill;
        filterBar.Controls.Add(_clearDecisionFilterButton, 4, 0);
        layout.Controls.Add(filterBar, 0, 1);

        _decisionLog.Dock = DockStyle.Fill;
        _decisionLog.AccessibleName = "Решения Switcher";
        _decisionLog.HorizontalScrollbar = false;
        _decisionLog.IntegralHeight = false;
        layout.Controls.Add(_decisionLog, 0, 2);

        _decisionDetails.Dock = DockStyle.Fill;
        _decisionDetails.AccessibleName = "Подробности решения";
        _decisionDetails.Multiline = true;
        _decisionDetails.ReadOnly = true;
        _decisionDetails.ScrollBars = ScrollBars.Vertical;
        _decisionDetails.WordWrap = true;
        _decisionDetails.BackColor = Color.FromArgb(248, 250, 252);
        _decisionDetails.ForeColor = Color.FromArgb(51, 65, 85);
        _decisionDetails.PlaceholderText = "Выберите строку — здесь полностью отобразятся слово, преобразование и причина решения.";
        layout.Controls.Add(_decisionDetails, 0, 3);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
        };
        ConfigureButton(_alwaysCorrectDecisionButton, "Всегда исправлять так", 230);
        ConfigureButton(_neverCorrectDecisionButton, "Никогда не исправлять", 230);
        ConfigureButton(_clearDecisionLogButton, "Очистить журнал", 190);
        buttons.Controls.Add(_alwaysCorrectDecisionButton);
        buttons.Controls.Add(_neverCorrectDecisionButton);
        buttons.Controls.Add(_clearDecisionLogButton);
        layout.Controls.Add(buttons, 0, 4);
        return page;
    }

    private TabPage CreateHistoryTab()
    {
        var page = new TabPage("История");
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(14),
            RowCount = 3,
            ColumnCount = 1,
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        page.Controls.Add(layout);

        layout.Controls.Add(new Label
        {
            Text = "История хранится в памяти до выхода из Switcher.",
            Dock = DockStyle.Fill,
        }, 0, 0);
        _history.Dock = DockStyle.Fill;
        _history.AccessibleName = "История исправлений";
        _history.IntegralHeight = false;
        _history.HorizontalScrollbar = true;
        layout.Controls.Add(_history, 0, 1);

        var clear = new Button
        {
            Text = "Очистить историю",
            Dock = DockStyle.Right,
            Width = 200,
            Height = 32,
        };
        clear.Click += (_, _) => _context.ClearHistory();
        layout.Controls.Add(clear, 0, 2);
        return page;
    }

    private TabPage CreateDiagnosticsTab()
    {
        var page = new TabPage("Диагностика");
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(14),
            RowCount = 2,
            ColumnCount = 1,
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        page.Controls.Add(layout);

        ConfigureTextArea(_diagnostics, "Диагностика Switcher");
        _diagnostics.ReadOnly = true;
        layout.Controls.Add(_diagnostics, 0, 0);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
        };
        ConfigureButton(_refreshDiagnosticsButton, "Обновить диагностику", 220);
        ConfigureButton(_reinstallHookButton, "Перезапустить обработчик клавиатуры", 340);
        buttons.Controls.Add(_refreshDiagnosticsButton);
        buttons.Controls.Add(_reinstallHookButton);
        layout.Controls.Add(buttons, 0, 1);
        return page;
    }

    private TabPage CreateInstallTab()
    {
        var page = new TabPage("Установка") { AutoScroll = true };
        _installTab = page;
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            MinimumSize = new Size(740, 510),
            Padding = new Padding(14),
            RowCount = 10,
            ColumnCount = 1,
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 92));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 88));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        page.Controls.Add(layout);

        layout.Controls.Add(new Label
        {
            Text = $"Версия: v{ApplicationInfo.CurrentVersionText}",
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI Semibold", 10F),
        }, 0, 0);

        _installStatus.Dock = DockStyle.Fill;
        _installStatus.ForeColor = Color.FromArgb(51, 65, 85);
        _installStatus.AutoEllipsis = false;
        layout.Controls.Add(_installStatus, 0, 1);

        var installButtons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
        };
        ConfigureButton(_installButton, "Установить в систему", 230);
        ConfigureButton(_uninstallButton, "Удалить установку", 190);
        installButtons.Controls.Add(_installButton);
        installButtons.Controls.Add(_uninstallButton);
        layout.Controls.Add(installButtons, 0, 2);

        layout.Controls.Add(new Label
        {
            Text = "Обновления",
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI Semibold", 10F),
        }, 0, 3);

        ConfigureCheckBox(_autoCheckUpdates, "Проверять новые версии автоматически в фоне");
        layout.Controls.Add(_autoCheckUpdates, 0, 4);

        _updateStatus.Dock = DockStyle.Fill;
        _updateStatus.ForeColor = Color.FromArgb(51, 65, 85);
        _updateStatus.AutoEllipsis = false;
        layout.Controls.Add(_updateStatus, 0, 5);

        _updateProgress.Dock = DockStyle.Fill;
        _updateProgress.Minimum = 0;
        _updateProgress.Maximum = 100;
        _updateProgress.Style = ProgressBarStyle.Continuous;
        _updateProgress.Visible = false;
        _updateProgress.Margin = new Padding(0, 6, 0, 6);
        layout.Controls.Add(_updateProgress, 0, 6);

        var updateButtons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
        };
        ConfigureButton(_checkUpdateButton, "Проверить обновления", 230);
        ConfigureButton(_installUpdateButton, "Установить обновление", 240);
        _installUpdateButton.Enabled = false;
        updateButtons.Controls.Add(_checkUpdateButton);
        updateButtons.Controls.Add(_installUpdateButton);
        layout.Controls.Add(updateButtons, 0, 7);

        layout.Controls.Add(new Label
        {
            Text = "Установка выполняется без прав администратора в профиль пользователя. Обновление скачивает последний Switcher.exe из GitHub Releases и заменяет текущий файл после закрытия приложения.",
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(71, 85, 105),
        }, 0, 8);

        return page;
    }

    private void BindEvents()
    {
        _tabs.SelectedIndexChanged += (_, _) => RefreshActiveTab();
        _autoSwitch.CheckedChanged += (_, _) =>
        {
            if (!_updating)
            {
                _context.UpdateSettings(s => s.AutoSwitch = _autoSwitch.Checked);
            }
        };
        _sound.CheckedChanged += (_, _) =>
        {
            if (!_updating)
            {
                _context.UpdateSettings(s => s.Sound = _sound.Checked);
            }
        };
        _paused.CheckedChanged += (_, _) =>
        {
            if (!_updating)
            {
                _context.UpdateSettings(s => s.Paused = _paused.Checked);
            }
        };
        _startup.CheckedChanged += (_, _) =>
        {
            if (_updating)
            {
                return;
            }

            StartupManager.SetEnabled(_startup.Checked, InstallManager.PreferredStartupPath);
            _context.UpdateSettings(s => s.StartWithWindows = _startup.Checked);
        };
        _autoCheckUpdates.CheckedChanged += (_, _) =>
        {
            if (!_updating)
            {
                _context.SetAutoCheckUpdates(_autoCheckUpdates.Checked);
            }
        };
        _correctionProfile.SelectedIndexChanged += (_, _) =>
        {
            if (!_updating && _correctionProfile.SelectedItem is ProfileOption option)
            {
                _context.UpdateSettings(s => s.CorrectionProfile = option.Profile);
            }
        };
        _learnFromManualCorrections.CheckedChanged += (_, _) =>
        {
            if (!_updating)
            {
                _context.UpdateSettings(s => s.LearnFromManualCorrections = _learnFromManualCorrections.Checked);
            }
        };
        _aggressiveShortWords.CheckedChanged += (_, _) =>
        {
            if (!_updating)
            {
                _context.UpdateSettings(s => s.AggressiveShortWords = _aggressiveShortWords.Checked);
            }
        };
        _clipboardFallback.CheckedChanged += (_, _) =>
        {
            if (!_updating)
            {
                _context.UpdateSettings(s => s.ClipboardFallback = _clipboardFallback.Checked);
            }
        };
        _autoHealKeyboardHook.CheckedChanged += (_, _) =>
        {
            if (!_updating)
            {
                _context.UpdateSettings(s => s.AutoHealKeyboardHook = _autoHealKeyboardHook.Checked);
            }
        };
        _ignorePasswordFields.CheckedChanged += (_, _) =>
        {
            if (!_updating)
            {
                _context.UpdateSettings(s => s.IgnorePasswordFields = _ignorePasswordFields.Checked);
            }
        };
        _darkTheme.CheckedChanged += (_, _) =>
        {
            if (!_updating)
            {
                _context.UpdateSettings(s => s.DarkTheme = _darkTheme.Checked);
            }
        };
        _enToRuSound.SelectedIndexChanged += (_, _) =>
        {
            if (!_updating && _enToRuSound.SelectedItem is string value)
            {
                _context.UpdateSettings(s => s.EnToRuSound = value);
            }
        };
        _ruToEnSound.SelectedIndexChanged += (_, _) =>
        {
            if (!_updating && _ruToEnSound.SelectedItem is string value)
            {
                _context.UpdateSettings(s => s.RuToEnSound = value);
            }
        };
        _pauseTwoMinutesButton.Click += (_, _) => _context.PauseTemporarily(TimeSpan.FromMinutes(2));
        _addActiveProcessButton.Click += (_, _) => AddActiveProcessToExclusions();
        _pickProcessesButton.Click += async (_, _) => await PickProcessesForExclusionsAsync();
        _importListsButton.Click += async (_, _) => await ImportListFromTextFilesAsync();
        _installButton.Click += (_, _) =>
        {
            _context.InstallToSystem();
            RefreshInstallState();
        };
        _uninstallButton.Click += (_, _) =>
        {
            _context.UninstallFromSystem();
            RefreshInstallState();
        };
        _checkUpdateButton.Click += async (_, _) =>
        {
            await CheckUpdatesFromFormAsync();
        };
        _installUpdateButton.Click += async (_, _) =>
        {
            if (_context.AvailableUpdate is { IsNewer: true } update)
            {
                await _context.InstallUpdateAsync(update);
            }
        };
        _saveHotkeysButton.Click += (_, _) => SaveHotkeys();
        _resetHotkeysButton.Click += (_, _) => ResetHotkeys();
        _saveReplacementsButton.Click += (_, _) => SaveReplacements();
        _deleteReplacementButton.Click += (_, _) => DeleteSelectedReplacements();
        _clearLearnedReplacementsButton.Click += (_, _) => ClearLearnedReplacements();
        _decisionLog.SelectedIndexChanged += (_, _) => UpdateDecisionButtons();
        _decisionSearch.TextChanged += (_, _) => RefreshDecisionLog();
        _decisionFilter.SelectedIndexChanged += (_, _) => RefreshDecisionLog();
        _clearDecisionFilterButton.Click += (_, _) =>
        {
            _decisionSearch.Clear();
            _decisionFilter.SelectedIndex = 0;
            _decisionSearch.Focus();
        };
        _alwaysCorrectDecisionButton.Click += (_, _) => AddSelectedDecisionReplacement();
        _neverCorrectDecisionButton.Click += (_, _) => AddSelectedDecisionNeverCorrect();
        _clearDecisionLogButton.Click += (_, _) => _context.ClearDecisionLog();
        _refreshDiagnosticsButton.Click += (_, _) => RefreshDiagnostics();
        _reinstallHookButton.Click += (_, _) => _context.ReinstallKeyboardHook();
        _exportSettingsButton.Click += (_, _) => ExportSettings();
        _importSettingsButton.Click += (_, _) => ImportSettings();
        _showFirstRunHintButton.Click += (_, _) => _context.ShowFirstRunHint(force: true);
    }

    private void UpdateStatus()
    {
        _statusLabel.Text = "Состояние: " + _context.CurrentStatus;
        if (string.IsNullOrWhiteSpace(_lastActionLabel.Text))
        {
            _lastActionLabel.Text = "После закрытия окна Switcher останется в трее.";
        }
    }

    private void UpdateHotkeysLabel()
    {
        _contextHotkey.Text = $"Горячая клавиша: {_context.Settings.ConvertLineHotkey}";
        _hotkeysLabel.Text =
            $"{_context.Settings.ConvertWordHotkey} - конвертировать текущее/последнее слово\r\n" +
            $"{_context.Settings.ConvertSelectionHotkey} - конвертировать выделенный текст\r\n" +
            $"{_context.Settings.ConvertLineHotkey} - конвертировать последние {_context.Settings.ConvertRecentWordCount} слов\r\n" +
            $"{_context.Settings.UndoHotkey} - откатить последнее автоисправление\r\n" +
            $"{_context.Settings.PauseHotkey} - включить или выключить паузу";
    }

    private void SaveHotkeys()
    {
        var hotkeys = new[]
        {
            _convertWordHotkey.Binding,
            _convertSelectionHotkey.Binding,
            _convertLineHotkey.Binding,
            _undoHotkey.Binding,
            _pauseHotkey.Binding,
        };

        if (hotkeys.Any(binding => !binding.IsUsable))
        {
            MessageBox.Show(
                this,
                "Каждая комбинация должна содержать Ctrl или Alt и основную клавишу.",
                "Switcher",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return;
        }

        if (HotkeyBinding.HasDuplicates(hotkeys))
        {
            MessageBox.Show(
                this,
                "Комбинации не должны повторяться.",
                "Switcher",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return;
        }

        _context.UpdateSettings(s =>
        {
            s.ConvertWordHotkey = _convertWordHotkey.Binding;
            s.ConvertSelectionHotkey = _convertSelectionHotkey.Binding;
            s.ConvertLineHotkey = _convertLineHotkey.Binding;
            s.UndoHotkey = _undoHotkey.Binding;
            s.PauseHotkey = _pauseHotkey.Binding;
        });
        SetLastAction("Горячие клавиши сохранены");
    }

    private void ResetHotkeys()
    {
        _context.UpdateSettings(s =>
        {
            s.ConvertWordHotkey = AppSettings.DefaultConvertWordHotkey();
            s.ConvertSelectionHotkey = AppSettings.DefaultConvertSelectionHotkey();
            s.ConvertLineHotkey = AppSettings.DefaultConvertLineHotkey();
            s.UndoHotkey = AppSettings.DefaultUndoHotkey();
            s.PauseHotkey = AppSettings.DefaultPauseHotkey();
        });
        LoadHotkeys();
        SetLastAction("Восстановлены стандартные горячие клавиши");
    }

    private void SaveReplacements()
    {
        if (!_autoReplacementsGrid.EndEdit()) return;
        var replacements = ReadReplacementRulesFromGrid(out var errors);
        if (errors.Count > 0)
        {
            MessageBox.Show(
                this,
                "Не удалось сохранить замены:\r\n" + string.Join("\r\n", errors.Take(8)),
                "Switcher",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return;
        }

        // Keep rules learned in the background while this grid was being edited.
        var existing = (_displayedRules ?? []).Select(rule => rule.Original).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var edited = replacements.Select(rule => rule.Original).ToHashSet(StringComparer.OrdinalIgnoreCase);
        replacements.AddRange(_context.Settings.CustomAutoReplacements.Where(rule =>
            !existing.Contains(rule.Original) && !edited.Contains(rule.Original)));
        _context.UpdateSettings(s => s.CustomAutoReplacements = AutoReplacementRule.Normalize(replacements));
        _replacementsEdited = false;
        RefreshReplacementRules();
        SetLastAction("Замены сохранены");
    }

    private void DeleteSelectedReplacements()
    {
        foreach (DataGridViewRow row in _autoReplacementsGrid.SelectedRows)
        {
            if (!row.IsNewRow)
            {
                _autoReplacementsGrid.Rows.Remove(row);
                _replacementsEdited = true;
            }
        }
    }

    private void ClearLearnedReplacements()
    {
        if (_replacementsEdited)
        {
            MessageBox.Show(this, "Сначала сохраните изменения в таблице.", "Switcher", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var learnedCount = _context.Settings.CustomAutoReplacements.Count(rule => rule.Learned);
        if (learnedCount == 0)
        {
            MessageBox.Show(this, "Выученных замен пока нет.", "Switcher", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var result = MessageBox.Show(
            this,
            $"Удалить выученные замены: {learnedCount}?",
            "Switcher",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);
        if (result != DialogResult.Yes)
        {
            return;
        }

        _context.UpdateSettings(s => s.CustomAutoReplacements =
            AutoReplacementRule.Normalize(s.CustomAutoReplacements.Where(rule => !rule.Learned)));
    }

    private void SaveLists()
    {
        _context.UpdateSettings(s =>
        {
            s.ExcludedProcesses = ParseLines(_excludedProcesses.Text);
            s.CustomRussianWords = ParseLines(_russianWords.Text);
            s.CustomEnglishWords = ParseLines(_englishWords.Text);
            s.CustomNeverCorrectWords = ParseLines(_neverCorrectWords.Text);
        });
        SetLastAction("Списки сохранены");
    }

    private void AddActiveProcessToExclusions()
    {
        var processName = _context.AddLastActiveProcessToExclusions();
        if (processName is null)
        {
            MessageBox.Show(this, "Активное внешнее приложение не найдено. Используйте выбор из списка процессов.", "Switcher", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        AppendImportedLines(_excludedProcesses, [processName]);
        SetLastAction($"Добавлено в исключения: {processName}");
    }

    private async Task PickProcessesForExclusionsAsync()
    {
        IReadOnlyList<ProcessOption> options;
        _pickProcessesButton.Enabled = false;
        try
        {
            options = await Task.Run(_context.GetProcessOptions);
        }
        catch (Exception ex)
        {
            if (!IsDisposed) MessageBox.Show(this, $"Не удалось получить список процессов.\r\n{ex.Message}", "Switcher", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        finally
        {
            if (!IsDisposed) _pickProcessesButton.Enabled = true;
        }

        if (IsDisposed) return;
        using var dialog = new ProcessPickerDialog(options, ParseLines(_excludedProcesses.Text), _context.Settings.DarkTheme);
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        _context.AddProcessesToExclusions(dialog.SelectedProcessNames);
        AppendImportedLines(_excludedProcesses, dialog.SelectedProcessNames);
        SetLastAction($"Добавлено исключений: {dialog.SelectedProcessNames.Count}");
    }

    private async Task ImportListFromTextFilesAsync()
    {
        using var targetDialog = new ListImportTargetDialog(_context.Settings.DarkTheme);
        if (targetDialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        using var dialog = new OpenFileDialog
        {
            Title = "Импорт списка Switcher",
            Filter = "Текстовые файлы (*.txt;*.csv)|*.txt;*.csv|Все файлы (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = true,
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        var files = dialog.FileNames;
        _importListsButton.Enabled = false;
        _importSettingsButton.Enabled = false;
        try
        {
            var (valid, invalid, duplicates) = await Task.Run(() => ReadImportedLists(files));
            if (IsDisposed) return;
            var textBox = GetImportTargetTextBox(targetDialog.Target);
            var added = AppendImportedLines(textBox, valid);
            SaveLists();

            var message = $"Импортировано: {added}. Уже было: {valid.Count - added}.";
            if (duplicates > 0)
            {
                message += $"\r\nДубли в файлах: {duplicates}.";
            }

            if (invalid > 0)
            {
                message += $"\r\nПропущено строк с пробелами или слишком длинных: {invalid}.";
            }

            MessageBox.Show(this, message, GetImportTargetName(targetDialog.Target), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            if (!IsDisposed) MessageBox.Show(this, $"Не удалось импортировать список:\r\n{ex.Message}", "Switcher", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            if (!IsDisposed)
            {
                _importListsButton.Enabled = true;
                _importSettingsButton.Enabled = true;
            }
        }
    }

    private static (List<string> Values, int Invalid, int Duplicates) ReadImportedLists(string[] files)
    {
        var accepted = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var invalid = 0;
        var duplicates = 0;
        long remaining = SettingsStore.MaxBytes;
        foreach (var fileName in files)
        {
            using var file = new FileStream(fileName, FileMode.Open, FileAccess.Read, FileShare.Read);
            remaining -= file.Length;
            if (remaining < 0)
            {
                throw new InvalidDataException($"Общий размер выбранных файлов превышает {SettingsStore.MaxBytes / (1024 * 1024)} МБ.");
            }

            using var reader = new StreamReader(file, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            foreach (var value in ListImportParser.Parse(reader.ReadToEnd()))
            {
                if (!IsValidListItem(value)) invalid++;
                else if (!seen.Add(value)) duplicates++;
                else accepted.Add(value);
            }
        }

        return (accepted, invalid, duplicates);
    }

    private TextBox GetImportTargetTextBox(ListImportTarget target)
    {
        return target switch
        {
            ListImportTarget.ExcludedProcesses => _excludedProcesses,
            ListImportTarget.RussianWords => _russianWords,
            ListImportTarget.EnglishWords => _englishWords,
            ListImportTarget.NeverCorrectWords => _neverCorrectWords,
            _ => _neverCorrectWords,
        };
    }

    private static string GetImportTargetName(ListImportTarget target)
    {
        return target switch
        {
            ListImportTarget.ExcludedProcesses => "Исключённые процессы",
            ListImportTarget.RussianWords => "Русские слова",
            ListImportTarget.EnglishWords => "Английские слова",
            ListImportTarget.NeverCorrectWords => "Не исправлять",
            _ => "Список",
        };
    }

    private static int AppendImportedLines(TextBox textBox, IEnumerable<string> values)
    {
        var merged = ParseLines(textBox.Text);
        var existing = new HashSet<string>(merged, StringComparer.OrdinalIgnoreCase);
        var added = 0;
        foreach (var value in values)
        {
            if (!existing.Add(value))
            {
                continue;
            }

            merged.Add(value);
            added++;
        }

        textBox.Text = LinesFrom(merged);
        return added;
    }

    private static bool IsValidListItem(string value)
    {
        return value.Length is > 0 and <= 128 && !value.Any(char.IsWhiteSpace);
    }

    private void UpdateDecisionButtons()
    {
        var selected = _decisionLog.SelectedItem as DecisionLogItem;
        _decisionDetails.Text = selected?.ToString() ?? "";
        _alwaysCorrectDecisionButton.Enabled = selected is not null
            && TextHeuristics.CanLearnAutoReplacement(selected.Original, selected.Corrected);
        _neverCorrectDecisionButton.Enabled = selected is not null
            && AutoReplacementRule.IsValidText(selected.Original);
    }

    private void AddSelectedDecisionReplacement()
    {
        if (_decisionLog.SelectedItem is not DecisionLogItem selected)
        {
            return;
        }

        if (!_context.AddAutoReplacement(selected.Original, selected.Corrected, learned: false))
        {
            MessageBox.Show(this, "Для этой строки нельзя создать точную замену.", "Switcher", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        MessageBox.Show(this, "Точная замена добавлена.", "Switcher", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    public void AppendNeverCorrectWord(string word)
    {
        if (!IsDisposed) AppendImportedLines(_neverCorrectWords, [word]);
    }

    private void AddSelectedDecisionNeverCorrect()
    {
        if (_decisionLog.SelectedItem is not DecisionLogItem selected)
        {
            return;
        }

        if (!_context.AddNeverCorrectWord(selected.Original))
        {
            MessageBox.Show(this, "Для этой строки нельзя добавить запрет исправления.", "Switcher", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        AppendNeverCorrectWord(selected.Original);
        SetLastAction("Слово добавлено в список «Не исправлять»");
    }

    private void ExportSettings()
    {
        using var dialog = new SaveFileDialog
        {
            Title = "Экспорт настроек Switcher",
            Filter = "JSON (*.json)|*.json|Все файлы (*.*)|*.*",
            FileName = $"Switcher-settings-{DateTime.Now:yyyyMMdd-HHmm}.json",
            AddExtension = true,
            DefaultExt = "json",
        };

        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        try
        {
            _context.ExportSettings(dialog.FileName);
            MessageBox.Show(this, "Настройки экспортированы.", "Switcher", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Не удалось экспортировать настройки:\r\n{ex.Message}", "Switcher", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ImportSettings()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Импорт настроек Switcher",
            Filter = "JSON (*.json)|*.json|Все файлы (*.*)|*.*",
            CheckFileExists = true,
        };

        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        var result = MessageBox.Show(
            this,
            "Настройки из файла заменят текущие настройки и несохранённые правки. Автозапуск Windows не изменится. Продолжить?",
            "Switcher",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning);
        if (result != DialogResult.Yes)
        {
            return;
        }

        try
        {
            _context.ImportSettings(dialog.FileName);
            ReloadEditors();
            MessageBox.Show(this, "Настройки импортированы.", "Switcher", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Не удалось импортировать настройки:\r\n{ex.Message}", "Switcher", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void RefreshInstallButtons()
    {
        var idle = !_context.IsUpdateCheckInProgress && !_installingUpdate;
        _installButton.Enabled = idle && !InstallManager.IsCurrentInstanceInstalled;
        _uninstallButton.Enabled = idle && InstallManager.IsInstalled;
        _checkUpdateButton.Enabled = idle;
        _installUpdateButton.Enabled = idle && _context.AvailableUpdate?.IsNewer == true;
    }

    public void RefreshInstallState()
    {
        if (IsDisposed) return;
        RefreshInstallButtons();
        _installStatus.Text = _context.InstallationStatus;
        if (_installingUpdate)
        {
            return;
        }

        var checking = _context.IsUpdateCheckInProgress;
        _updateProgress.Visible = checking;
        _updateProgress.Value = 0;
        _updateProgress.Style = checking ? ProgressBarStyle.Marquee : ProgressBarStyle.Continuous;
        _updateProgress.MarqueeAnimationSpeed = checking ? 30 : 0;
        _updateStatus.Text = BuildUpdateStatusText();
    }

    public void BeginUpdateInstall(string status)
    {
        if (IsDisposed) return;
        if (InvokeRequired)
        {
            BeginInvoke(new Action(() => BeginUpdateInstall(status)));
            return;
        }

        ShowInstallTab();
        _installingUpdate = true;
        _updateStatus.Text = status;
        _updateProgress.Visible = true;
        _updateProgress.Style = ProgressBarStyle.Marquee;
        _updateProgress.MarqueeAnimationSpeed = 30;
        _updateProgress.Value = 0;
        RefreshInstallButtons();
    }

    public void ReportUpdateProgress(DownloadProgress progress)
    {
        if (IsDisposed) return;
        if (InvokeRequired)
        {
            BeginInvoke(new Action(() => ReportUpdateProgress(progress)));
            return;
        }

        if (!_installingUpdate)
        {
            if (!_context.IsUpdateCheckInProgress) return;
            _installingUpdate = true;
            RefreshInstallButtons();
        }

        _updateProgress.Visible = true;
        if (progress.Percent is { } percent)
        {
            _updateProgress.Style = ProgressBarStyle.Continuous;
            _updateProgress.MarqueeAnimationSpeed = 0;
            _updateProgress.Value = Math.Clamp(percent, _updateProgress.Minimum, _updateProgress.Maximum);
        }
        else
        {
            _updateProgress.Style = ProgressBarStyle.Marquee;
            _updateProgress.MarqueeAnimationSpeed = 30;
        }

        _updateStatus.Text = $"Скачиваю обновление: {progress.StatusText}";
    }

    public void CompleteUpdateInstall(string status, bool keepBusy)
    {
        if (IsDisposed) return;
        if (InvokeRequired)
        {
            BeginInvoke(new Action(() => CompleteUpdateInstall(status, keepBusy)));
            return;
        }

        _updateStatus.Text = status;
        _installingUpdate = keepBusy;
        RefreshInstallButtons();
        if (keepBusy)
        {
            _updateProgress.Visible = true;
            _updateProgress.Style = ProgressBarStyle.Continuous;
            _updateProgress.MarqueeAnimationSpeed = 0;
            _updateProgress.Value = _updateProgress.Maximum;
            return;
        }

        _updateProgress.Visible = false;
        _updateProgress.Style = ProgressBarStyle.Continuous;
        _updateProgress.MarqueeAnimationSpeed = 0;
        _updateProgress.Value = 0;
    }

    private string BuildUpdateStatusText()
    {
        if (_context.IsUpdateCheckInProgress)
        {
            return "Проверяю GitHub Releases...";
        }

        if (_context.AvailableUpdate is { IsNewer: true } update)
        {
            return $"Доступна версия {update.TagName}. Можно установить обновление.";
        }

        var settings = _context.Settings;
        if (!settings.AutoCheckUpdates)
        {
            return "Автопроверка выключена. Можно проверить обновления вручную.";
        }

        if (settings.LastUpdateCheckUtc is not { } lastCheck)
        {
            return "Автопроверка включена. Первая проверка начнётся через несколько секунд.";
        }

        var checkedAt = lastCheck.ToLocalTime().ToString("dd.MM.yyyy HH:mm");
        var nextCheck = FormatNextUpdateCheck();
        if (settings.LastUpdateCheckFailed)
        {
            var message = string.IsNullOrWhiteSpace(settings.LastUpdateCheckMessage)
                ? "неизвестная ошибка"
                : settings.LastUpdateCheckMessage;
            return $"Последняя проверка: {checkedAt}. Ошибка: {message}\r\nСледующая попытка: {nextCheck}.";
        }

        if (!string.IsNullOrWhiteSpace(settings.LastAvailableUpdateTagName))
        {
            return $"Последняя проверка: {checkedAt}. Доступна версия {settings.LastAvailableUpdateTagName}.\r\nНажмите «Проверить обновления», чтобы обновить данные.";
        }

        return $"Последняя проверка: {checkedAt}. Новых версий не найдено.\r\nСледующая проверка: {nextCheck}.";
    }

    private string FormatNextUpdateCheck()
    {
        var nextCheck = _context.NextUpdateCheckUtc;
        if (nextCheck is null)
        {
            return "не запланирована";
        }

        var utc = nextCheck.Value.ToUniversalTime();
        if (utc <= DateTime.UtcNow.AddMinutes(1))
        {
            return "скоро";
        }

        return utc.ToLocalTime().ToString("dd.MM.yyyy HH:mm");
    }

    private async Task CheckUpdatesFromFormAsync()
    {
        if (_installingUpdate || _context.IsUpdateCheckInProgress)
        {
            return;
        }

        await _context.CheckForUpdatesAsync(showResult: true);
        if (!IsDisposed) RefreshInstallState();
    }

    private static void ConfigureCheckBox(CheckBox checkBox, string text)
    {
        checkBox.Text = text;
        checkBox.Dock = DockStyle.Fill;
        checkBox.ForeColor = Color.FromArgb(24, 32, 43);
        checkBox.AutoSize = false;
        checkBox.AutoEllipsis = true;
        checkBox.TextAlign = ContentAlignment.MiddleLeft;
    }

    private static void ConfigureCombo(ComboBox combo)
    {
        combo.DropDownStyle = ComboBoxStyle.DropDownList;
        combo.Dock = DockStyle.Fill;
        combo.Items.AddRange(SoundPlayerNames.All.Cast<object>().ToArray());
    }

    private static void ConfigureProfileCombo(ComboBox combo)
    {
        combo.DropDownStyle = ComboBoxStyle.DropDownList;
        combo.Dock = DockStyle.Fill;
        if (combo.Items.Count == 0)
        {
            combo.Items.AddRange(
            [
                new ProfileOption(CorrectionProfile.Careful, "Осторожный - меньше ложных срабатываний"),
                new ProfileOption(CorrectionProfile.Balanced, "Обычный - текущий баланс"),
                new ProfileOption(CorrectionProfile.Bold, "Смелый - активнее исправляет короткие слова"),
            ]);
        }
    }

    private void SetProfileComboValue(CorrectionProfile profile)
    {
        foreach (var item in _correctionProfile.Items.OfType<ProfileOption>())
        {
            if (item.Profile == profile)
            {
                _correctionProfile.SelectedItem = item;
                return;
            }
        }

        _correctionProfile.SelectedIndex = 1;
    }

    private static void ConfigureReplacementGrid(DataGridView grid)
    {
        grid.AccessibleName = "Точечные замены";
        grid.Dock = DockStyle.Fill;
        grid.AllowUserToAddRows = true;
        grid.AllowUserToDeleteRows = true;
        grid.AutoGenerateColumns = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.MultiSelect = true;
        grid.RowHeadersVisible = false;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        grid.Columns.Clear();
        grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "Original",
            HeaderText = "Исходное",
            FillWeight = 34,
        });
        grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "Corrected",
            HeaderText = "Исправленное",
            FillWeight = 34,
        });
        grid.Columns.Add(new DataGridViewCheckBoxColumn
        {
            Name = "Enabled",
            HeaderText = "Вкл.",
            FillWeight = 14,
        });
        grid.Columns.Add(new DataGridViewCheckBoxColumn
        {
            Name = "Learned",
            HeaderText = "Выучено",
            FillWeight = 18,
            ReadOnly = true,
        });
    }

    private void PopulateReplacementGrid(IEnumerable<AutoReplacementRule> rules)
    {
        _autoReplacementsGrid.SuspendLayout();
        try
        {
            _autoReplacementsGrid.Rows.Clear();
            foreach (var rule in rules)
            {
                var index = _autoReplacementsGrid.Rows.Add(rule.Original, rule.Corrected, rule.Enabled, rule.Learned);
                _autoReplacementsGrid.Rows[index].Tag = rule;
            }

            _replacementsEdited = false;
        }
        finally
        {
            _autoReplacementsGrid.ResumeLayout();
        }
    }

    private List<AutoReplacementRule> ReadReplacementRulesFromGrid(out List<string> errors)
    {
        errors = [];
        var rules = new List<AutoReplacementRule>();
        var rowNumber = 0;
        foreach (DataGridViewRow row in _autoReplacementsGrid.Rows)
        {
            if (row.IsNewRow)
            {
                continue;
            }

            rowNumber++;
            var original = Convert.ToString(row.Cells["Original"].Value)?.Trim() ?? "";
            var corrected = Convert.ToString(row.Cells["Corrected"].Value)?.Trim() ?? "";
            if (original.Length == 0 && corrected.Length == 0)
            {
                continue;
            }

            if (!AutoReplacementRule.IsValidText(original) || !AutoReplacementRule.IsValidText(corrected))
            {
                errors.Add($"Строка {rowNumber}: слова должны быть без пробелов и не длиннее 64 символов.");
                continue;
            }

            if (string.Equals(original, corrected, StringComparison.OrdinalIgnoreCase))
            {
                errors.Add($"Строка {rowNumber}: исходное и исправленное слово совпадают.");
                continue;
            }

            var originalRule = row.Tag as AutoReplacementRule;
            rules.Add(new AutoReplacementRule
            {
                Original = original,
                Corrected = corrected,
                Enabled = row.Cells["Enabled"].Value is not bool enabled || enabled,
                Learned = row.Cells["Learned"].Value is bool learned && learned,
                CreatedAt = originalRule?.CreatedAt ?? DateTime.Now,
            });
        }

        return rules;
    }

    private static void ConfigureButton(Button button, string text, int width)
    {
        button.Text = text;
        button.Width = width;
        button.Height = 36;
        button.AutoEllipsis = true;
    }

    private static void ConfigureTextArea(TextBox textBox, string accessibleName)
    {
        textBox.AccessibleName = accessibleName;
        textBox.Dock = DockStyle.Fill;
        textBox.Multiline = true;
        textBox.ScrollBars = ScrollBars.Both;
        textBox.AcceptsReturn = true;
        textBox.AcceptsTab = false;
        textBox.WordWrap = false;
        textBox.Font = new Font("Consolas", 10F);
    }

    private static void AddSoundRow(TableLayoutPanel grid, int row, string label, ComboBox combo, Action test)
    {
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        grid.Controls.Add(new Label
        {
            Text = label,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
        }, 0, row);
        combo.AccessibleName = $"Звук {label}";
        grid.Controls.Add(combo, 1, row);
        var button = new Button
        {
            Text = "Проверить",
            AccessibleName = $"Проверить звук {label}",
            Dock = DockStyle.Fill,
            MinimumSize = new Size(140, 34),
        };
        button.Click += (_, _) => test();
        grid.Controls.Add(button, 2, row);
    }

    private static void AddHeader(TableLayoutPanel layout, int column, string text)
    {
        layout.Controls.Add(new Label
        {
            Text = text,
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI Semibold", 10F),
            ForeColor = Color.FromArgb(24, 32, 43),
            AutoEllipsis = true,
        }, column, 0);
    }

    private static void SetComboValue(ComboBox combo, string value)
    {
        combo.SelectedItem = SoundPlayerNames.All.Contains(value) ? value : combo.Items[0];
    }

    private static List<string> ParseLines(string text)
    {
        return text
            .Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static string LinesFrom(IEnumerable<string> values)
    {
        return string.Join(Environment.NewLine, values);
    }

    private void ApplyTheme()
    {
        var dark = _context.Settings.DarkTheme;
        var back = dark ? Color.FromArgb(18, 24, 32) : Color.FromArgb(247, 249, 252);
        var surface = dark ? Color.FromArgb(30, 41, 59) : Color.White;
        var text = dark ? Color.FromArgb(226, 232, 240) : Color.FromArgb(24, 32, 43);
        var muted = dark ? Color.FromArgb(148, 163, 184) : Color.FromArgb(71, 85, 105);
        var border = dark ? Color.FromArgb(71, 85, 105) : Color.FromArgb(203, 213, 225);

        ApplyThemeTo(this, back, surface, text, border);
        _statusLabel.ForeColor = muted;
        _lastActionLabel.ForeColor = muted;
        _hotkeysLabel.ForeColor = muted;
        _installStatus.ForeColor = muted;
        _updateStatus.ForeColor = muted;
    }

    private static void ApplyThemeTo(Control control, Color back, Color surface, Color text, Color border)
    {
        switch (control)
        {
            case TextBox textBox:
                textBox.BackColor = surface;
                textBox.ForeColor = text;
                textBox.BorderStyle = BorderStyle.FixedSingle;
                break;
            case ListBox listBox:
                listBox.BackColor = surface;
                listBox.ForeColor = text;
                break;
            case ComboBox comboBox:
                comboBox.BackColor = surface;
                comboBox.ForeColor = text;
                break;
            case DataGridView grid:
                grid.BackgroundColor = surface;
                grid.GridColor = border;
                grid.DefaultCellStyle.BackColor = surface;
                grid.DefaultCellStyle.ForeColor = text;
                grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(15, 118, 110);
                grid.DefaultCellStyle.SelectionForeColor = Color.White;
                grid.ColumnHeadersDefaultCellStyle.BackColor = back;
                grid.ColumnHeadersDefaultCellStyle.ForeColor = text;
                grid.EnableHeadersVisualStyles = false;
                break;
            case Button button:
                button.BackColor = surface;
                button.ForeColor = text;
                button.FlatStyle = FlatStyle.Standard;
                break;
            default:
                control.BackColor = back;
                control.ForeColor = text;
                break;
        }

        foreach (Control child in control.Controls)
        {
            ApplyThemeTo(child, back, surface, text, border);
        }
    }

    private sealed record ProfileOption(CorrectionProfile Profile, string Text)
    {
        public override string ToString()
        {
            return Text;
        }
    }
}
