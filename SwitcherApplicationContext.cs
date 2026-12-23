using System.Diagnostics;
using System.Media;
using System.Runtime.InteropServices;
using System.Text;

namespace Switcher;

internal sealed class SwitcherApplicationContext : ApplicationContext
{
    private static readonly TimeSpan BackgroundUpdateDelay = TimeSpan.FromSeconds(8);
    private static readonly TimeSpan UpdateCheckInterval = TimeSpan.FromHours(12);
    private static readonly TimeSpan UpdateCheckTimerInterval = TimeSpan.FromMinutes(1);
    private readonly CancellationTokenSource _lifetime = new();
    private bool _installInProgress;
    private bool _inputInProgress;
    private bool _wordTooLong;
    private ForegroundFocusKey _typingFocus;
    private int _inputGeneration;
    private (KeyboardLayout Layout, bool Paused)? _trayState;
    private static readonly string OwnProcessName = Path.GetFileNameWithoutExtension(Environment.ProcessPath) ?? "Switcher";
    private static readonly TimeSpan HookStaleAfter = TimeSpan.FromMinutes(20);
    private static readonly TimeSpan HookRepairCooldown = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan PasswordPositiveCacheTtl = TimeSpan.FromMilliseconds(700);
    private static readonly TimeSpan PasswordNegativeCacheTtl = TimeSpan.FromMilliseconds(120);

    private readonly Control _uiThread = new();
    private readonly NotifyIcon _notifyIcon;
    private readonly KeyboardHook _keyboardHook;
    private readonly System.Windows.Forms.Timer _healthTimer = new();
    private readonly System.Windows.Forms.Timer _updateCheckTimer = new();
    private readonly StringBuilder _currentWord = new();
    private readonly DiagnosticState _diagnostics = new();
    private readonly Dictionary<IntPtr, KeyboardLayout> _windowLayouts = [];
    private SettingsForm? _settingsForm;
    private ForegroundFocusKey _passwordDetectionKey;
    private PasswordFieldDetection _passwordDetection = PasswordFieldDetection.NotChecked;
    private DateTime _passwordDetectionUtc = DateTime.MinValue;
    private LastTypedSegment? _lastTypedSegment;
    private LastCorrection? _lastCorrection;
    private UpdateInfo? _availableUpdate;
    private bool _updateCheckInProgress;
    private DateTime? _pauseUntilUtc;
    private string? _lastExternalProcessName;
    private IntPtr _lastForegroundWindow;
    private KeyboardLayout? _lastObservedLayout;
    private DateTime _lastTrayRefreshUtc;
    private AppSettings _settings;

    public SwitcherApplicationContext(bool showSettingsOnStart = false)
    {
        _settings = SettingsStore.Load();
        _settings.StartWithWindows = StartupManager.IsEnabledForPath(InstallManager.PreferredStartupPath);
        _uiThread.CreateControl();

        _notifyIcon = new NotifyIcon
        {
            Icon = TrayIconFactory.Create(),
            Text = "Switcher: RU/EN",
            Visible = true,
            ContextMenuStrip = BuildMenu(),
        };
        _notifyIcon.DoubleClick += (_, _) => ShowSettings();

        _keyboardHook = new KeyboardHook(HandleKeyDown);
        _healthTimer.Interval = 60000;
        _healthTimer.Tick += (_, _) =>
        {
            CheckHookHealth();
            if (!IsPaused(out _) && !_inputInProgress)
            {
                var focus = NativeMethods.GetForegroundFocusKey();
                var process = NativeMethods.GetForegroundProcessName();
                if (CanProcessInput(focus, process))
                {
                    ApplyForegroundContextPolicy(focus, process);
                }
            }
            RefreshTrayState(force: true);
        };
        _healthTimer.Start();
        _updateCheckTimer.Interval = (int)UpdateCheckTimerInterval.TotalMilliseconds;
        _updateCheckTimer.Tick += (_, _) => _ = CheckForUpdatesInBackgroundAsync();
        ConfigureUpdateChecks(BackgroundUpdateDelay);
        if (!_settings.FirstRunHintShown)
        {
            _ = ShowFirstRunHintLaterAsync();
        }

        if (showSettingsOnStart)
        {
            PostToUi(() => ShowSettings());
        }
    }

    public AppSettings Settings => _settings;

    public string CurrentStatus
    {
        get
        {
            if (IsPaused(out var pauseReason))
            {
                return pauseReason;
            }

            if (IsForegroundProcessExcluded(out var processName))
            {
                return $"пауза для {processName}";
            }

            var auto = _settings.AutoSwitch ? "авто включено" : "авто выключено";
            var sound = _settings.Sound ? "звук включен" : "звук выключен";
            return $"{auto}, {sound}";
        }
    }

    public IReadOnlyList<CorrectionHistoryItem> History => _settings.History;

    public IReadOnlyList<DecisionLogItem> DecisionLog => _settings.DecisionLog;

    public UpdateInfo? AvailableUpdate => _availableUpdate;

    public bool IsUpdateCheckInProgress => _updateCheckInProgress || _installInProgress;

    public DateTime? NextUpdateCheckUtc => GetNextUpdateCheckUtc();

    public string DiagnosticsText => BuildDiagnosticsText();

    public string InstallationStatus
    {
        get
        {
            if (InstallManager.IsCurrentInstanceInstalled)
            {
                return $"Установлено: {InstallManager.InstalledExePath}";
            }

            if (InstallManager.IsInstalled)
            {
                return $"Запущена portable-версия. Установленная копия: {InstallManager.InstalledExePath}";
            }

            return "Запущена portable-версия. В систему не установлено.";
        }
    }

    public void UpdateSettings(Action<AppSettings> update)
    {
        var wasPaused = _settings.Paused;
        var oldRules = _settings.CustomAutoReplacements;
        var oldExclusions = _settings.ExcludedProcesses;
        update(_settings);
        if (!ReferenceEquals(oldRules, _settings.CustomAutoReplacements))
        {
            _settings.CustomAutoReplacements = AutoReplacementRule.Normalize(_settings.CustomAutoReplacements);
        }
        if (!ReferenceEquals(oldExclusions, _settings.ExcludedProcesses))
        {
            _settings.ExcludedProcesses = _settings.ExcludedProcesses.Select(SettingsStore.NormalizeProcessName)
                .Where(name => name.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }
        _passwordDetectionKey = default;
        if (wasPaused != _settings.Paused)
        {
            _pauseUntilUtc = null;
            ResetTypingState();
        }
        if (!_settings.EnableWindowLayoutMemory)
        {
            _windowLayouts.Clear();
        }
        SaveSettings();
        RefreshMenu();
        RefreshTrayState(force: true);
        _settingsForm?.RefreshFromSettings();
    }

    private void SaveSettings()
    {
        try
        {
            SettingsStore.Save(_settings);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            SetDiagnosticFailure("Настройки не сохранены: " + ex.Message);
            _notifyIcon.ShowBalloonTip(5000, "Настройки не сохранены",
                "Изменения действуют только до выхода. Проверьте доступ к папке Switcher и место на диске.", ToolTipIcon.Warning);
        }
    }

    public void SetAutoCheckUpdates(bool enabled)
    {
        _settings.AutoCheckUpdates = enabled;
        if (!enabled)
        {
            _availableUpdate = null;
        }

        SaveSettings();
        RefreshMenu();
        _settingsForm?.RefreshFromSettings();
        ConfigureUpdateChecks(TimeSpan.FromSeconds(2));
    }

    private void ConfigureUpdateChecks(TimeSpan delay)
    {
        _updateCheckTimer.Enabled = _settings.AutoCheckUpdates;
        if (_settings.AutoCheckUpdates)
        {
            _ = CheckForUpdatesInBackgroundAsync(delay, force: delay != BackgroundUpdateDelay);
        }
    }

    public void ReplaceSettings(AppSettings settings)
    {
        settings.StartWithWindows = StartupManager.IsEnabledForPath(InstallManager.PreferredStartupPath);
        SettingsStore.Save(settings);
        _settings = settings;
        _passwordDetectionKey = default;
        _availableUpdate = null;
        _pauseUntilUtc = null;
        _windowLayouts.Clear();
        ResetTypingState();
        RefreshTrayState(force: true);
        RefreshMenu();
        _settingsForm?.RefreshFromSettings();
        ConfigureUpdateChecks(TimeSpan.FromSeconds(2));
    }

    public void ExportSettings(string filePath)
    {
        SettingsStore.SaveToFile(SettingsStore.ForTransfer(_settings), filePath);
    }

    public void ImportSettings(string filePath)
    {
        var imported = SettingsStore.ForTransfer(SettingsStore.LoadFromFile(filePath));
        // An imported file cannot silently turn off local password protection.
        imported.IgnorePasswordFields |= _settings.IgnorePasswordFields;
        ReplaceSettings(imported);
    }

    protected override void ExitThreadCore()
    {
        _lifetime.Cancel();
        _healthTimer.Stop();
        _healthTimer.Dispose();
        _updateCheckTimer.Stop();
        _updateCheckTimer.Dispose();
        _keyboardHook.Dispose();
        _notifyIcon.Visible = false;
        _notifyIcon.Icon?.Dispose();
        _notifyIcon.ContextMenuStrip?.Dispose();
        _notifyIcon.Dispose();
        _uiThread.Dispose();
        _lifetime.Dispose();
        base.ExitThreadCore();
    }

    private ContextMenuStrip BuildMenu()
    {
        var menu = new ContextMenuStrip();

        var openItem = new ToolStripMenuItem("Открыть Switcher", null, (_, _) => ShowSettings());
        var autoItem = new ToolStripMenuItem("Автопереключение", null, (_, _) =>
        {
            UpdateSettings(s => s.AutoSwitch = !s.AutoSwitch);
        })
        {
            Name = "AutoSwitch",
        };
        var soundItem = new ToolStripMenuItem("Звук при смене", null, (_, _) =>
        {
            UpdateSettings(s => s.Sound = !s.Sound);
        })
        {
            Name = "Sound",
        };
        var pauseItem = new ToolStripMenuItem("Пауза", null, (_, _) => TogglePause())
        {
            Name = "Paused",
        };
        var pauseTwoMinutesItem = new ToolStripMenuItem("Пауза на 2 минуты", null, (_, _) => PauseTemporarily(TimeSpan.FromMinutes(2)))
        {
            Name = "PauseTwoMinutes",
        };
        var startupItem = new ToolStripMenuItem("Запускать с Windows", null, (_, _) =>
        {
            var enabled = !StartupManager.IsEnabledForPath(InstallManager.PreferredStartupPath);
            StartupManager.SetEnabled(enabled, InstallManager.PreferredStartupPath);
            UpdateSettings(s => s.StartWithWindows = enabled);
        })
        {
            Name = "Startup",
        };
        var installItem = new ToolStripMenuItem("Установить в систему", null, (_, _) => InstallToSystem())
        {
            Name = "Install",
        };
        var checkUpdatesItem = new ToolStripMenuItem("Проверить обновления", null, async (_, _) =>
        {
            if (_availableUpdate?.IsNewer == true)
            {
                await InstallUpdateAsync(_availableUpdate);
                return;
            }

            var checkedUpdate = await CheckForUpdatesAsync(showResult: true);
            if (checkedUpdate?.IsNewer == true)
            {
                await InstallUpdateAsync(checkedUpdate);
            }
        })
        {
            Name = "CheckUpdates",
        };
        var convertItem = new ToolStripMenuItem
        {
            Name = "ConvertWordHotkey",
            Enabled = false,
        };
        var convertSelectionItem = new ToolStripMenuItem
        {
            Name = "ConvertSelectionHotkey",
            Enabled = false,
        };
        var convertLineItem = new ToolStripMenuItem
        {
            Name = "ConvertLineHotkey",
            Enabled = false,
        };
        var undoItem = new ToolStripMenuItem
        {
            Name = "UndoHotkey",
            Enabled = false,
        };
        var pauseHotkeyItem = new ToolStripMenuItem
        {
            Name = "PauseHotkey",
            Enabled = false,
        };
        var exitItem = new ToolStripMenuItem("Выход", null, (_, _) => ExitThread());

        menu.Items.AddRange([
            openItem,
            new ToolStripSeparator(),
            autoItem,
            soundItem,
            pauseItem,
            pauseTwoMinutesItem,
            startupItem,
            installItem,
            checkUpdatesItem,
            new ToolStripSeparator(),
            convertItem,
            convertSelectionItem,
            convertLineItem,
            undoItem,
            pauseHotkeyItem,
            new ToolStripSeparator(),
            exitItem,
        ]);

        menu.Opening += (_, _) => RefreshMenu(menu);
        RefreshMenu(menu);
        return menu;
    }

    private void RefreshMenu()
    {
        if (_notifyIcon.ContextMenuStrip is not null)
        {
            RefreshMenu(_notifyIcon.ContextMenuStrip);
        }
    }

    private void RefreshMenu(ContextMenuStrip menu)
    {
        ClearExpiredTemporaryPause();

        if (menu.Items["AutoSwitch"] is ToolStripMenuItem autoItem)
        {
            autoItem.Checked = _settings.AutoSwitch;
            autoItem.Text = _settings.AutoSwitch ? "Автопереключение: включено" : "Автопереключение: выключено";
        }

        if (menu.Items["Sound"] is ToolStripMenuItem soundItem)
        {
            soundItem.Checked = _settings.Sound;
            soundItem.Text = _settings.Sound ? "Звук при смене: включен" : "Звук при смене: выключен";
        }

        if (menu.Items["Paused"] is ToolStripMenuItem pausedItem)
        {
            pausedItem.Checked = _settings.Paused;
            pausedItem.Text = _settings.Paused ? "Пауза: включена" : "Пауза: выключена";
        }

        if (menu.Items["PauseTwoMinutes"] is ToolStripMenuItem pauseTwoMinutesItem)
        {
            pauseTwoMinutesItem.Enabled = !_settings.Paused;
            pauseTwoMinutesItem.Text = _pauseUntilUtc is { } until && until > DateTime.UtcNow
                ? $"Временная пауза до {until.ToLocalTime():HH:mm:ss}"
                : "Пауза на 2 минуты";
        }

        if (menu.Items["Startup"] is ToolStripMenuItem startupItem)
        {
            _settings.StartWithWindows = StartupManager.IsEnabledForPath(InstallManager.PreferredStartupPath);
            startupItem.Checked = _settings.StartWithWindows;
            startupItem.Text = _settings.StartWithWindows ? "Запускать с Windows: да" : "Запускать с Windows: нет";
        }

        if (menu.Items["Install"] is ToolStripMenuItem installItem)
        {
            installItem.Enabled = !InstallManager.IsCurrentInstanceInstalled;
            installItem.Text = InstallManager.IsCurrentInstanceInstalled ? "Уже установлено в систему" : "Установить в систему";
        }

        if (menu.Items["CheckUpdates"] is ToolStripMenuItem checkUpdatesItem)
        {
            checkUpdatesItem.Enabled = !IsUpdateCheckInProgress;
            checkUpdatesItem.Text = _installInProgress
                ? "Устанавливаю обновление..."
                : _updateCheckInProgress
                ? "Проверяю обновления..."
                : _availableUpdate?.IsNewer == true
                ? $"Установить обновление {_availableUpdate.TagName}"
                : "Проверить обновления";
        }

        if (menu.Items["ConvertWordHotkey"] is ToolStripMenuItem convertWordItem)
        {
            convertWordItem.Text = $"Конвертировать последнее слово: {_settings.ConvertWordHotkey}";
        }

        if (menu.Items["ConvertSelectionHotkey"] is ToolStripMenuItem convertSelectionItem)
        {
            convertSelectionItem.Text = $"Конвертировать выделенный текст: {_settings.ConvertSelectionHotkey}";
        }

        if (menu.Items["ConvertLineHotkey"] is ToolStripMenuItem convertLineItem)
        {
            convertLineItem.Text = $"Конвертировать последние {_settings.ConvertRecentWordCount} слов: {_settings.ConvertLineHotkey}";
        }

        if (menu.Items["UndoHotkey"] is ToolStripMenuItem undoItem)
        {
            undoItem.Text = $"Откатить автоисправление: {_settings.UndoHotkey}";
        }

        if (menu.Items["PauseHotkey"] is ToolStripMenuItem pauseHotkeyItem)
        {
            pauseHotkeyItem.Text = $"Пауза: {_settings.PauseHotkey}";
        }
    }

    private SettingsForm ShowSettings()
    {
        if (_settingsForm is { IsDisposed: false })
        {
            if (_settingsForm.WindowState == FormWindowState.Minimized)
            {
                _settingsForm.WindowState = FormWindowState.Normal;
            }

            _settingsForm.Show();
            _settingsForm.Activate();
            return _settingsForm;
        }

        _settingsForm = new SettingsForm(this);
        _settingsForm.FormClosed += (_, _) => _settingsForm = null;
        _settingsForm.Show();
        return _settingsForm;
    }

    private bool HandleKeyDown(Keys key, int scanCode)
    {
        _diagnostics.LastHookEventUtc = DateTime.UtcNow;
        if (_inputInProgress)
        {
            return false;
        }
        _inputGeneration++;
        RefreshTrayState();

        if (KeyboardState.Matches(_settings.PauseHotkey, key))
        {
            SetDiagnosticDecision($"Горячая клавиша паузы: {key}");
            PostToUi(TogglePause);
            return true;
        }

        if (IsPaused(out var pauseReason))
        {
            SetDiagnosticDecision($"Пропуск: {pauseReason}");
            ResetTypingState();
            return false;
        }

        var focus = NativeMethods.GetForegroundFocusKey();
        if (focus != _typingFocus)
        {
            ResetTypingState();
            _typingFocus = focus;
        }

        var process = NativeMethods.GetForegroundProcessName();
        if (!CanProcessInput(focus, process) || !focus.Matches(NativeMethods.GetForegroundFocusKey()))
        {
            ResetTypingState();
            return false;
        }

        _lastExternalProcessName = process;
        _diagnostics.LastKey = $"{key} / scan {scanCode}";
        ApplyForegroundContextPolicy(focus, process);

        if (_settings.EscapeUndo && key == Keys.Escape && _lastCorrection is not null)
        {
            SetDiagnosticDecision("Esc: откат последнего автоисправления и обучение исключению");
            PostInput(() => UndoLastCorrection(learnRejection: true));
            return true;
        }

        if (_settings.CapsLockSwitch && key == Keys.CapsLock)
        {
            PostInput(SwitchLayoutWithCapsLock);
            return true;
        }

        if (KeyboardState.Matches(_settings.UndoHotkey, key))
        {
            SetDiagnosticDecision($"Горячая клавиша отката: {key}");
            PostInput(() => UndoLastCorrection());
            return true;
        }

        if (KeyboardState.Matches(_settings.ConvertWordHotkey, key))
        {
            SetDiagnosticDecision($"Горячая клавиша конвертации слова: {key}");
            PostInput(ConvertRecentWordManually);
            return true;
        }

        if (KeyboardState.Matches(_settings.ConvertSelectionHotkey, key))
        {
            SetDiagnosticDecision($"Горячая клавиша выделенного текста: {key}");
            PostInput(ConvertSelectedTextManually);
            return true;
        }

        if (KeyboardState.Matches(_settings.ConvertLineHotkey, key))
        {
            SetDiagnosticDecision($"Горячая клавиша конвертации строки: {key}");
            PostInput(ConvertRecentWordsManually);
            return true;
        }

        if (KeyboardState.HasCommandModifierDown())
        {
            if (key is not (Keys.LControlKey or Keys.RControlKey or Keys.LMenu or Keys.RMenu
                or Keys.LShiftKey or Keys.RShiftKey or Keys.ControlKey or Keys.Menu or Keys.ShiftKey))
            {
                ResetTypingState();
            }
            SetDiagnosticDecision("Пропуск: нажата командная клавиша");
            return false;
        }

        if (key == Keys.Back)
        {
            InvalidateRecentActions();
            if (_currentWord.Length > 0)
            {
                _currentWord.Length--;
                _diagnostics.CurrentWord = _currentWord.ToString();
            }

            return false;
        }

        if (KeyboardState.IsNavigationOrEditingKey(key))
        {
            SetDiagnosticDecision($"Сброс слова: навигационная клавиша {key}");
            ResetTypingState();
            return false;
        }

        var text = NativeMethods.TryTranslateKey((int)key, scanCode);
        if (string.IsNullOrEmpty(text))
        {
            SetDiagnosticDecision($"Пропуск: клавиша {key} не дала символ");
            return false;
        }

        var ch = text[0];
        if (char.IsControl(ch))
        {
            SetDiagnosticDecision("Сброс слова: управляющий символ");
            ResetTypingState();
            return false;
        }

        if (TextHeuristics.IsWordChar(ch))
        {
            InvalidateRecentActions();
            if (_wordTooLong || _currentWord.Length >= 256)
            {
                _wordTooLong = true;
                _currentWord.Clear();
                _diagnostics.CurrentWord = "";
                SetDiagnosticDecision("Длинное слово пропущено");
                return false;
            }
            _currentWord.Append(ch);
            _diagnostics.CurrentWord = _currentWord.ToString();
            SetDiagnosticDecision("Набор слова");
            return false;
        }

        if (!TextHeuristics.IsDelimiter(ch))
        {
            SetDiagnosticDecision($"Сброс слова: символ-разделитель не поддержан ({ch})");
            ResetTypingState();
            return false;
        }

        if (_wordTooLong || _currentWord.Length == 0)
        {
            ResetTypingState();
            return false;
        }

        var word = _currentWord.ToString();
        _currentWord.Clear();
        var delimiter = ch.ToString();
        _diagnostics.LastWord = word;
        _diagnostics.CurrentWord = "";

        if (_settings.EnableSnippets && _settings.Snippets.Count > 0 &&
            _settings.Snippets.FirstOrDefault(rule => rule.Enabled &&
                string.Equals(rule.Trigger, word, StringComparison.OrdinalIgnoreCase)) is { } snippet)
        {
            SetDiagnosticDecision($"Сниппет: {snippet.Trigger}");
            PostInput(() => ExpandSnippet(word, delimiter, snippet));
            return false;
        }

        if (!_settings.AutoSwitch)
        {
            SetDiagnosticDecision($"Авто выключено, слово: {word}");
            PostToUi(() => AddDecisionLog("Авто", word, "", "авто выключено", applied: false));
        }
        else if (TextHeuristics.TryAutoCorrect(word, _settings, out var correction, out var reason))
        {
            SetDiagnosticDecision($"Автозамена: {word} -> {correction.Text}. {reason}");
            // Pass the delimiter through. If another key or a focus change cancels
            // the queued edit, the original word and its separator remain intact.
            PostInput(() => ApplyCorrection(word, delimiter, correction, reason));
            return false;
        }
        else
        {
            SetDiagnosticDecision($"Автозамены нет для '{word}': {reason}");
            var candidate = TextHeuristics.TryConvertAny(word, out var candidateCorrection)
                ? candidateCorrection.Text
                : "";
            PostToUi(() => AddDecisionLog("Авто", word, candidate, reason, applied: false));
        }

        if (TextHeuristics.CanConvert(word))
        {
            _lastTypedSegment = new LastTypedSegment(word, delimiter);
        }
        else
        {
            _lastTypedSegment = null;
        }

        _lastCorrection = null;
        return false;
    }

    private void ApplyCorrection(string originalWord, string delimiter, CorrectionResult correction, string reason)
    {
        var originalText = originalWord + delimiter;
        var correctedText = correction.Text + delimiter;

        if (!SwitchLayoutAndReplace(correction.TargetLayout, originalText.Length, correctedText, out var inputMethod))
        {
            AddDecisionLog("Авто", originalWord, correction.Text, "ошибка ввода: " + reason, applied: false);
            PlayErrorSound();
            UpdateBalloon("Ошибка ввода", "Windows заблокировала замену текста");
            return;
        }

        _lastCorrection = new LastCorrection(originalText, correctedText, correction.SourceLayout, correction.TargetLayout);
        _lastTypedSegment = null;

        AddHistory("Авто", originalText, correctedText);
        AddDecisionLog("Авто", originalWord, correction.Text, $"{reason}; ввод: {inputMethod}", applied: true);
        PlaySwitchSound(correction.Direction);
        UpdateBalloon("Автозамена", $"{originalText} -> {correctedText} ({inputMethod})");
    }

    private void ExpandSnippet(string trigger, string delimiter, SnippetRule snippet)
    {
        var replacement = snippet.Replacement + delimiter;
        if (!InputSender.ReplaceText(trigger.Length + delimiter.Length, replacement))
        {
            PlayErrorSound();
            UpdateBalloon("Сниппет", "Windows заблокировала подстановку текста");
            return;
        }

        ResetTypingState();
        AddHistory("Сниппет", trigger + delimiter, replacement);
        AddDecisionLog("Сниппет", trigger, TrimForStatus(snippet.Replacement), "многострочная подстановка", applied: true);
    }

    private void SwitchLayoutWithCapsLock()
    {
        var current = NativeMethods.GetForegroundLayout();
        var target = current == KeyboardLayout.Russian ? KeyboardLayout.English : KeyboardLayout.Russian;
        StoreLayoutSwitch(NativeMethods.SwitchForegroundLayout(target));
        ResetTypingState();
        RefreshTrayState(force: true);
    }

    private void ConvertRecentWordsManually()
    {
        using var clipboard = ClipboardBackup.Capture();
        var count = Math.Clamp(_settings.ConvertRecentWordCount, 1, 20);
        for (var i = 0; i < count; i++)
        {
            if (!_typingFocus.Matches(NativeMethods.GetForegroundFocusKey()) ||
                !InputSender.SendChord(Keys.ControlKey, Keys.ShiftKey, Keys.Left))
            {
                PlayErrorSound();
                return;
            }
        }

        var selectedText = CanSendInput() ? clipboard.CopySelection() : "";
        if (string.IsNullOrWhiteSpace(selectedText) || !TextHeuristics.TryConvertText(selectedText, out var correction))
        {
            if (CanSendInput())
            {
                InputSender.SendKey(Keys.Right);
            }
            PlayErrorSound();
            UpdateBalloon("Конвертация строки", "подходящий текст не найден");
            return;
        }

        if (!PasteCorrection(clipboard, correction))
        {
            return;
        }
        ResetTypingState();
        AddHistory("Строка", selectedText, correction.Text);
        AddDecisionLog("Строка", TrimForStatus(selectedText), TrimForStatus(correction.Text), $"конвертация последних слов: {count}", applied: true);
        PlaySwitchSound(correction.Direction);
    }

    private void ConvertRecentWordManually()
    {
        if (_currentWord.Length > 0)
        {
            var word = _currentWord.ToString();
            if (!TextHeuristics.TryConvertAny(word, out var correction))
            {
                PlayErrorSound();
                return;
            }

            if (!SwitchLayoutAndReplace(correction.TargetLayout, word.Length, correction.Text, out var inputMethod))
            {
                PlayErrorSound();
                UpdateBalloon("Ошибка ввода", "Windows заблокировала замену текста");
                return;
            }

            _currentWord.Clear();
            _currentWord.Append(correction.Text);
            _lastCorrection = null;
            _lastTypedSegment = null;
            AddHistory("Ручная", word, correction.Text);
            AddDecisionLog("Ручная", word, correction.Text, "ручная конвертация текущего слова", applied: true);
            MaybeLearnAutoReplacement(word, correction.Text);
            PlaySwitchSound(correction.Direction);
            UpdateBalloon("Ручная конвертация", $"{word} -> {correction.Text} ({inputMethod})");
            return;
        }

        if (_lastTypedSegment is null)
        {
            if (ConvertWordNearCaretManually())
            {
                return;
            }

            PlayErrorSound();
            UpdateBalloon("Ручная конвертация", "слово рядом с курсором не найдено");
            return;
        }

        var segment = _lastTypedSegment;
        if (!TextHeuristics.TryConvertAny(segment.Word, out var segmentCorrection))
        {
            PlayErrorSound();
            return;
        }

        if (!SwitchLayoutAndReplace(segmentCorrection.TargetLayout, segment.Word.Length + segment.Delimiter.Length, segmentCorrection.Text + segment.Delimiter, out var segmentInputMethod))
        {
            PlayErrorSound();
            UpdateBalloon("Ошибка ввода", "Windows заблокировала замену текста");
            return;
        }

        _lastCorrection = null;
        _lastTypedSegment = null;
        AddHistory("Ручная", segment.Word + segment.Delimiter, segmentCorrection.Text + segment.Delimiter);
        AddDecisionLog("Ручная", segment.Word, segmentCorrection.Text, "ручная конвертация последнего слова", applied: true);
        MaybeLearnAutoReplacement(segment.Word, segmentCorrection.Text);
        PlaySwitchSound(segmentCorrection.Direction);
        UpdateBalloon("Ручная конвертация", $"{segment.Word} -> {segmentCorrection.Text} ({segmentInputMethod})");
    }

    private bool ConvertWordNearCaretManually()
    {
        using var clipboard = ClipboardBackup.Capture();
        if (TryConvertSelectedCaretWord(CaretWordSelection.Previous, clipboard)
            || TryConvertSelectedCaretWord(CaretWordSelection.Next, clipboard))
        {
            return true;
        }

        return false;
    }

    private bool TryConvertSelectedCaretWord(CaretWordSelection selection, ClipboardBackup clipboard)
    {
        if (!CanSendInput() || !SelectCaretWord(selection))
        {
            return false;
        }

        var selectedText = CanSendInput() ? clipboard.CopySelection() : "";
        if (string.IsNullOrWhiteSpace(selectedText) || !TextHeuristics.TryConvertText(selectedText, out var correction))
        {
            CollapseCaretWordSelection(selection);
            return false;
        }

        if (!PasteCorrection(clipboard, correction))
        {
            return false;
        }

        ResetTypingState();
        AddHistory("Ручная", selectedText, correction.Text);
        AddDecisionLog("Ручная", TrimForStatus(selectedText), TrimForStatus(correction.Text), $"ручная конвертация слова у курсора ({DisplayCaretWordSelection(selection)})", applied: true);
        MaybeLearnAutoReplacement(selectedText.Trim(), correction.Text.Trim());
        PlaySwitchSound(correction.Direction);
        UpdateBalloon("Ручная конвертация", $"{TrimForStatus(selectedText)} -> {TrimForStatus(correction.Text)}");
        return true;
    }

    private static bool SelectCaretWord(CaretWordSelection selection)
    {
        var direction = selection == CaretWordSelection.Previous ? Keys.Left : Keys.Right;
        var ok = InputSender.SendChord(Keys.ControlKey, Keys.ShiftKey, direction);
        Thread.Sleep(60);
        return ok;
    }

    private void CollapseCaretWordSelection(CaretWordSelection selection)
    {
        if (!CanSendInput())
        {
            return;
        }
        var collapse = selection == CaretWordSelection.Previous ? Keys.Right : Keys.Left;
        InputSender.SendKey(collapse);
        Thread.Sleep(35);
    }

    private static string DisplayCaretWordSelection(CaretWordSelection selection)
    {
        return selection == CaretWordSelection.Previous ? "слева от курсора" : "справа от курсора";
    }

    private bool PasteCorrection(ClipboardBackup clipboard, CorrectionResult correction)
    {
        if (CanSendInput())
        {
            StoreLayoutSwitch(NativeMethods.SwitchForegroundLayout(correction.TargetLayout));
            if (CanSendInput() && clipboard.TrySetText(correction.Text) &&
                _typingFocus.Matches(NativeMethods.GetForegroundFocusKey()) && clipboard.IsCurrent &&
                InputSender.SendChord(Keys.ControlKey, Keys.V))
            {
                Thread.Sleep(120);
                return true;
            }
        }
        PlayErrorSound();
        SetDiagnosticFailure("Не удалось вставить текст. Проверьте фокус и доступ к буферу обмена.");
        return false;
    }

    private void ConvertSelectedTextManually()
    {
        using var clipboard = ClipboardBackup.Capture();
        var selectedText = CanSendInput() ? clipboard.CopySelection() : "";
        if (string.IsNullOrEmpty(selectedText))
        {
            PlayErrorSound();
            UpdateBalloon("Выделение", "текст не найден");
            return;
        }

        if (!TextHeuristics.TryConvertText(selectedText, out var correction))
        {
            PlayErrorSound();
            UpdateBalloon("Выделение", "нужен текст в одной раскладке");
            return;
        }

        if (!PasteCorrection(clipboard, correction))
        {
            return;
        }

        ResetTypingState();
        AddHistory("Выделение", selectedText, correction.Text);
        AddDecisionLog("Выделение", TrimForStatus(selectedText), TrimForStatus(correction.Text), "ручная конвертация выделенного текста", applied: true);
        PlaySwitchSound(correction.Direction);
        UpdateBalloon("Выделенный текст", $"{TrimForStatus(selectedText)} -> {TrimForStatus(correction.Text)}");
    }

    private void UndoLastCorrection(bool learnRejection = false)
    {
        if (_lastCorrection is null)
        {
            PlayErrorSound();
            return;
        }

        var correction = _lastCorrection;
        if (!SwitchLayoutAndReplace(correction.SourceLayout, correction.CorrectedText.Length, correction.OriginalText, out var inputMethod))
        {
            PlayErrorSound();
            UpdateBalloon("Ошибка ввода", "Windows заблокировала замену текста");
            return;
        }

        _lastCorrection = null;
        _lastTypedSegment = null;
        _currentWord.Clear();
        if (learnRejection)
        {
            var rejected = correction.OriginalText[..^1];
            if (AutoReplacementRule.IsValidText(rejected)
                && !_settings.CustomNeverCorrectWords.Contains(rejected, StringComparer.OrdinalIgnoreCase))
            {
                _settings.CustomNeverCorrectWords.Insert(0, rejected);
                _settingsForm?.AppendNeverCorrectWord(rejected);
                SaveSettings();
            }
        }
        AddHistory("Откат", correction.CorrectedText, correction.OriginalText);
        PlayErrorSound();
        UpdateBalloon("Откат", $"{correction.OriginalText.TrimEnd()} ({inputMethod})");
    }

    public void ClearHistory()
    {
        _settings.History.Clear();
        _settingsForm?.RefreshHistory();
    }

    public void ClearDecisionLog()
    {
        _settings.DecisionLog.Clear();
        _settingsForm?.RefreshDecisionLog();
    }

    public bool AddNeverCorrectWord(string word)
    {
        word = NormalizeRuleWord(word);
        if (!AutoReplacementRule.IsValidText(word))
        {
            return false;
        }

        UpdateSettings(s =>
        {
            if (!s.CustomNeverCorrectWords.Contains(word, StringComparer.OrdinalIgnoreCase))
            {
                s.CustomNeverCorrectWords.Insert(0, word);
            }
        });
        return true;
    }

    public bool AddAutoReplacement(string original, string corrected, bool learned)
    {
        original = NormalizeRuleWord(original);
        corrected = NormalizeRuleWord(corrected);
        if (!TextHeuristics.CanLearnAutoReplacement(original, corrected))
        {
            return false;
        }

        UpdateSettings(s => AutoReplacementRule.AddOrUpdate(s.CustomAutoReplacements, original, corrected, learned));
        return true;
    }

    public string? AddLastActiveProcessToExclusions()
    {
        var processName = _lastExternalProcessName;
        if (string.IsNullOrWhiteSpace(processName))
        {
            var foreground = NativeMethods.GetForegroundWindowInfo();
            if (!IsOwnProcess(foreground.ProcessName))
            {
                processName = foreground.ProcessName;
            }
        }

        if (string.IsNullOrWhiteSpace(processName) || IsOwnProcess(processName))
        {
            return null;
        }

        AddProcessesToExclusions([processName]);
        return processName;
    }

    public IReadOnlyList<ProcessOption> GetProcessOptions()
    {
        return Process.GetProcesses()
            .Select(ProcessOption.TryCreate)
            .Where(option => option is not null)
            .Cast<ProcessOption>()
            .Where(option => !IsOwnProcess(option.ProcessName))
            .GroupBy(option => option.ProcessName, StringComparer.OrdinalIgnoreCase)
            .Select(group => group
                .OrderByDescending(option => option.HasWindow)
                .ThenBy(option => option.DisplayText, StringComparer.OrdinalIgnoreCase)
                .First())
            .OrderByDescending(option => option.HasWindow)
            .ThenBy(option => option.ProcessName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public void AddProcessesToExclusions(IEnumerable<string> processNames)
    {
        UpdateSettings(s =>
        {
            foreach (var processName in processNames.Select(SettingsStore.NormalizeProcessName))
            {
                if (processName.Length > 0
                    && !IsOwnProcess(processName)
                    && !s.ExcludedProcesses.Contains(processName, StringComparer.OrdinalIgnoreCase))
                {
                    s.ExcludedProcesses.Insert(0, processName);
                }
            }
        });
    }

    public void PauseTemporarily(TimeSpan duration)
    {
        _settings.Paused = false;
        _pauseUntilUtc = DateTime.UtcNow.Add(duration);
        SaveSettings();
        ResetTypingState();
        RefreshMenu();
        _settingsForm?.RefreshFromSettings();
        UpdateBalloon("Пауза", $"до {_pauseUntilUtc.Value.ToLocalTime():HH:mm:ss}");
    }

    public void TestSound(LayoutDirection direction)
    {
        PlaySwitchSound(direction);
    }

    public void TogglePause()
    {
        var resume = IsPaused(out _);
        _pauseUntilUtc = null;
        ResetTypingState();
        UpdateSettings(s => s.Paused = !resume);
        UpdateBalloon("Пауза", _settings.Paused ? "включена" : "выключена");
    }

    public void ReinstallKeyboardHook()
    {
        try
        {
            _keyboardHook.Reinstall();
            _diagnostics.HookReinstallCount++;
            _diagnostics.LastHookReinstallUtc = DateTime.UtcNow;
            SetDiagnosticDecision("Keyboard hook переустановлен");
            MessageBox.Show("Keyboard hook переустановлен.", "Switcher", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            SetDiagnosticFailure($"Не удалось переустановить hook: {ex.Message}");
            MessageBox.Show($"Не удалось переустановить hook:\r\n{ex.Message}", "Switcher", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    public void ShowFirstRunHint(bool force)
    {
        if (!force && _settings.FirstRunHintShown)
        {
            return;
        }

        _settings.FirstRunHintShown = true;
        SaveSettings();

        var result = MessageBox.Show(
            $"Switcher работает в трее и исправляет слова после пробела или знака.\r\n\r\n" +
            $"{_settings.ConvertWordHotkey} - конвертировать текущее или последнее слово.\r\n" +
            $"{_settings.ConvertSelectionHotkey} - конвертировать выделенный текст.\r\n" +
            $"{_settings.UndoHotkey} - откатить последнюю автозамену.\r\n" +
            $"{_settings.PauseHotkey} - включить или выключить паузу.\r\n\r\n" +
            "Открыть настройки сейчас?",
            "Первый запуск Switcher",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Information);

        if (result == DialogResult.Yes)
        {
            ShowSettings();
        }
    }

    public void InstallToSystem()
    {
        try
        {
            var installedPath = InstallManager.InstallCurrentExecutable();
            _settings.StartWithWindows = StartupManager.IsEnabledForPath(installedPath);
            SaveSettings();
            RefreshMenu();
            _settingsForm?.RefreshFromSettings();

            if (!InstallManager.IsCurrentInstanceInstalled)
            {
                var result = MessageBox.Show(
                    $"Switcher установлен в:\r\n{installedPath}\r\n\r\nЗапустить установленную версию сейчас?",
                    "Switcher",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Information);

                if (result == DialogResult.Yes)
                {
                    InstallManager.ScheduleStartAfterExit(installedPath, Environment.ProcessId);
                    ExitThread();
                }
            }
            else
            {
                MessageBox.Show("Текущая копия уже установлена.", "Switcher", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Не удалось установить Switcher:\r\n{ex.Message}", "Switcher", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    public void UninstallFromSystem()
    {
        try
        {
            if (!InstallManager.IsInstalled)
            {
                MessageBox.Show("Установленная копия не найдена.", "Switcher", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (InstallManager.IsCurrentInstanceInstalled)
            {
                var result = MessageBox.Show(
                    "Установленная копия будет удалена после закрытия Switcher. Продолжить?",
                    "Switcher",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning);
                if (result != DialogResult.Yes)
                {
                    return;
                }

                InstallManager.RemoveInstalledCopy();
                ExitThread();
                return;
            }

            InstallManager.RemoveInstalledCopy();
            _settings.StartWithWindows = false;
            SaveSettings();
            RefreshMenu();
            _settingsForm?.RefreshFromSettings();
            MessageBox.Show("Установленная копия удалена.", "Switcher", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Не удалось удалить установленную копию:\r\n{ex.Message}", "Switcher", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    public async Task<UpdateInfo?> CheckForUpdatesAsync(bool showResult)
    {
        if (IsUpdateCheckInProgress)
        {
            return null;
        }
        _updateCheckInProgress = true;
        RefreshUpdateCheckUi();
        try
        {
            var update = await UpdateManager.CheckLatestAsync(_lifetime.Token);
            StoreUpdateCheckResult(update);
            if (showResult)
            {
                var message = update.IsNewer
                    ? $"Доступна новая версия {update.TagName}.\r\nТекущая версия: v{ApplicationInfo.CurrentVersionText}"
                    : $"Установлена актуальная версия v{ApplicationInfo.CurrentVersionText}.";
                MessageBox.Show(message, "Switcher", MessageBoxButtons.OK, update.IsNewer ? MessageBoxIcon.Information : MessageBoxIcon.None);
            }

            return update;
        }
        catch (Exception ex)
        {
            StoreUpdateCheckFailure(ex);
            if (showResult)
            {
                MessageBox.Show($"Не удалось проверить обновления:\r\n{ex.Message}", "Switcher", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }

            return null;
        }
        finally
        {
            _updateCheckInProgress = false;
            RefreshUpdateCheckUi();
        }
    }

    public async Task InstallUpdateAsync(UpdateInfo update)
    {
        if (IsUpdateCheckInProgress || !update.IsNewer)
        {
            return;
        }

        _installInProgress = true;
        RefreshUpdateCheckUi();
        var updateWindowShown = false;
        try
        {
            var result = MessageBox.Show(
                $"Скачать и установить {update.TagName}?\r\n\r\nSwitcher будет перезапущен.",
                "Switcher",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (result != DialogResult.Yes)
            {
                return;
            }

            var settingsForm = ShowSettings();
            settingsForm.ShowInstallTab();
            updateWindowShown = true;
            _settingsForm?.BeginUpdateInstall($"Скачиваю {update.TagName}...");

            var progress = new Progress<DownloadProgress>(value =>
            {
                _settingsForm?.ReportUpdateProgress(value);
            });

            var downloadedExe = await UpdateManager.DownloadUpdateAsync(update, progress, _lifetime.Token);
            _settingsForm?.CompleteUpdateInstall("Скачано. Готовлю замену и перезапуск...", keepBusy: true);
            InstallManager.ScheduleReplacement(downloadedExe, Application.ExecutablePath, Environment.ProcessId);
            ExitThread();
        }
        catch (Exception ex)
        {
            if (updateWindowShown)
            {
                _settingsForm?.CompleteUpdateInstall("Не удалось установить обновление.", keepBusy: false);
            }

            MessageBox.Show($"Не удалось установить обновление:\r\n{ex.Message}", "Switcher", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _installInProgress = false;
            RefreshUpdateCheckUi();
        }
    }

    private async Task CheckForUpdatesInBackgroundAsync(TimeSpan? delay = null, bool force = false)
    {
        if (delay is not null)
        {
            await Task.Delay(delay.Value);
        }

        if (_uiThread.IsDisposed || !_settings.AutoCheckUpdates || IsUpdateCheckInProgress)
        {
            return;
        }

        if (!force && !IsUpdateCheckDue())
        {
            return;
        }

        _updateCheckInProgress = true;
        RefreshUpdateCheckUi();
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
            timeout.CancelAfter(TimeSpan.FromSeconds(6));
            var update = await UpdateManager.CheckLatestAsync(timeout.Token);
            if (!_settings.AutoCheckUpdates || _uiThread.IsDisposed)
            {
                return;
            }
            StoreUpdateCheckResult(update);
            if (update.IsNewer)
            {
                PostToUi(() =>
                {
                    _notifyIcon.ShowBalloonTip(
                        10000,
                        "Доступно обновление Switcher",
                        $"{update.TagName} готова к установке. Открой меню трея.",
                        ToolTipIcon.Info);
                    RefreshMenu();
                    _settingsForm?.RefreshInstallState();
                });
            }
        }
        catch (Exception ex)
        {
            if (_settings.AutoCheckUpdates && !_uiThread.IsDisposed)
            {
                StoreUpdateCheckFailure(ex);
            }
        }
        finally
        {
            _updateCheckInProgress = false;
            RefreshUpdateCheckUi();
        }
    }

    private async Task ShowFirstRunHintLaterAsync()
    {
        try
        {
            await Task.Delay(TimeSpan.FromMilliseconds(900));
            PostToUi(() => ShowFirstRunHint(force: false));
        }
        catch
        {
            // First-run help is optional and must never block startup.
        }
    }

    private void CheckHookHealth()
    {
        if (!_settings.AutoHealKeyboardHook)
        {
            return;
        }

        var now = DateTime.UtcNow;
        var lastEvent = _keyboardHook.LastEventUtc ?? _diagnostics.LastHookEventUtc ?? _diagnostics.StartedAtUtc;
        var stale = now - lastEvent > HookStaleAfter;
        var cooldownPassed = _diagnostics.LastHookReinstallUtc is not { } lastRepair
            || now - lastRepair > HookRepairCooldown;
        if (!_keyboardHook.IsInstalled || (stale && cooldownPassed))
        {
            try
            {
                _keyboardHook.Reinstall();
                _diagnostics.HookReinstallCount++;
                _diagnostics.LastHookReinstallUtc = now;
                SetDiagnosticDecision(stale
                    ? "Keyboard hook переустановлен автоматически после долгой тишины"
                    : "Keyboard hook переустановлен автоматически");
            }
            catch (Exception ex)
            {
                SetDiagnosticFailure($"Автовосстановление hook не удалось: {ex.Message}");
            }
        }
    }

    private bool IsUpdateCheckDue()
    {
        if (_settings.LastUpdateCheckUtc is not { } lastCheck)
        {
            return true;
        }

        return DateTime.UtcNow >= lastCheck.ToUniversalTime().Add(UpdateCheckInterval);
    }

    private DateTime? GetNextUpdateCheckUtc()
    {
        if (!_settings.AutoCheckUpdates)
        {
            return null;
        }

        if (_settings.LastUpdateCheckUtc is not { } lastCheck)
        {
            return DateTime.UtcNow.Add(BackgroundUpdateDelay);
        }

        var nextCheck = lastCheck.ToUniversalTime().Add(UpdateCheckInterval);
        return nextCheck <= DateTime.UtcNow ? DateTime.UtcNow : nextCheck;
    }

    private void StoreUpdateCheckResult(UpdateInfo update)
    {
        _availableUpdate = update.IsNewer ? update : null;
        _settings.LastUpdateCheckUtc = DateTime.UtcNow;
        _settings.LastUpdateCheckFailed = false;
        _settings.LastUpdateCheckMessage = "";
        _settings.LastAvailableUpdateTagName = update.IsNewer ? update.TagName : "";
        _settings.LastAvailableUpdatePageUrl = update.IsNewer ? update.PageUrl : "";
        SaveSettings();
        RefreshUpdateCheckUi();
    }

    private void StoreUpdateCheckFailure(Exception ex)
    {
        _availableUpdate = null;
        _settings.LastUpdateCheckUtc = DateTime.UtcNow;
        _settings.LastUpdateCheckFailed = true;
        _settings.LastUpdateCheckMessage = TrimUpdateCheckMessage(ex.Message);
        _settings.LastAvailableUpdateTagName = "";
        _settings.LastAvailableUpdatePageUrl = "";
        SaveSettings();
        RefreshUpdateCheckUi();
    }

    private void RefreshUpdateCheckUi()
    {
        PostToUi(() =>
        {
            RefreshMenu();
            _settingsForm?.RefreshInstallState();
        });
    }

    private static string TrimUpdateCheckMessage(string message)
    {
        var normalized = message.ReplaceLineEndings(" ").Trim();
        return normalized.Length <= 80 ? normalized : normalized[..77] + "...";
    }

    private void PostToUi(Action action)
    {
        if (_uiThread.IsDisposed || !_uiThread.IsHandleCreated)
        {
            return;
        }

        _uiThread.BeginInvoke(action);
    }

    private void ResetTypingState()
    {
        _currentWord.Clear();
        _wordTooLong = false;
        _diagnostics.CurrentWord = "";
        InvalidateRecentActions();
    }

    private void InvalidateRecentActions()
    {
        _lastCorrection = null;
        _lastTypedSegment = null;
    }

    private bool IsPaused(out string reason)
    {
        ClearExpiredTemporaryPause();
        if (_settings.Paused)
        {
            reason = "пауза включена";
            return true;
        }

        if (_pauseUntilUtc is { } until && until > DateTime.UtcNow)
        {
            reason = $"пауза до {until.ToLocalTime():HH:mm:ss}";
            return true;
        }

        reason = "";
        return false;
    }

    private void ClearExpiredTemporaryPause()
    {
        if (_pauseUntilUtc is { } until && until <= DateTime.UtcNow)
        {
            _pauseUntilUtc = null;
        }
    }

    private bool CanProcessInput(ForegroundFocusKey focus, string process)
    {
        if (focus == default || process.Length == 0 || IsOwnProcess(process)
            || _settings.ExcludedProcesses.Contains(process, StringComparer.OrdinalIgnoreCase))
        {
            _diagnostics.LastKey = "";
            SetDiagnosticDecision("Пропуск: окно недоступно или в исключениях");
            return false;
        }

        if (_settings.IgnorePasswordFields || _settings.ForceLatinInWebFields)
        {
            var detection = DetectForegroundPasswordField(focus);
            _diagnostics.LastPasswordDetection = detection;
            if (_settings.IgnorePasswordFields && detection.IsPassword)
            {
                _diagnostics.LastKey = "";
                _diagnostics.LastWord = "";
                SetDiagnosticDecision("Пропуск: защищённое поле");
                return false;
            }
        }
        return true;
    }

    // A queued correction belongs to the control that received the keystrokes.
    // Never send the old deletion count to a newly focused editor.
    private void PostInput(Action action)
    {
        var focus = _typingFocus;
        var generation = _inputGeneration;
        PostToUi(() =>
        {
            if (generation != _inputGeneration || _inputInProgress || _uiThread.IsDisposed)
            {
                return;
            }
            if (focus != _typingFocus || !CanSendInput())
            {
                ResetTypingState();
                return;
            }

            _inputInProgress = true;
            try
            {
                action();
            }
            catch (Exception ex) when (ex is ExternalException or InvalidOperationException or ThreadStateException)
            {
                ResetTypingState();
                SetDiagnosticFailure("Ошибка ввода: " + ex.GetType().Name);
                PlayErrorSound();
            }
            finally
            {
                _inputInProgress = false;
            }
        });
    }

    private bool CanSendInput()
    {
        if (IsPaused(out _) || !_typingFocus.Matches(NativeMethods.GetForegroundFocusKey()))
        {
            return false;
        }
        if (_settings.IgnorePasswordFields && DetectForegroundPasswordField(_typingFocus, force: true).IsPassword)
        {
            return false;
        }
        return _typingFocus.Matches(NativeMethods.GetForegroundFocusKey());
    }

    private void ApplyForegroundContextPolicy(ForegroundFocusKey focus, string process)
    {
        if (!_settings.EnableWindowLayoutMemory && (!_settings.EnableApplicationLayoutRules || _settings.ApplicationLayoutRules.Count == 0)
            && !_settings.ForceLatinInWebFields)
        {
            return;
        }

        var current = NativeMethods.GetForegroundLayout();
        var changedWindow = focus.ForegroundWindow != _lastForegroundWindow;
        if (changedWindow && _settings.EnableWindowLayoutMemory &&
            _lastForegroundWindow != IntPtr.Zero && _lastObservedLayout is { } observed)
        {
            if (_windowLayouts.Count >= 256)
            {
                _windowLayouts.Remove(_windowLayouts.Keys.First());
            }
            _windowLayouts[_lastForegroundWindow] = observed;
        }

        _lastForegroundWindow = focus.ForegroundWindow;
        _lastObservedLayout = current;

        KeyboardLayout? target = null;
        var reason = "";
        if (_settings.ForceLatinInWebFields && _passwordDetection.LatinPreferred)
        {
            target = KeyboardLayout.English;
            reason = "контекст адресной строки или email-поля";
        }
        else if (_settings.EnableApplicationLayoutRules && _settings.ApplicationLayoutRules.Count != 0)
        {
            var rule = _settings.ApplicationLayoutRules.FirstOrDefault(candidate => string.Equals(candidate.ProcessName, process, StringComparison.OrdinalIgnoreCase));
            if (rule?.Layout == ContextLayout.Russian)
            {
                target = KeyboardLayout.Russian;
                reason = $"правило приложения {process}=RU";
            }
            else if (rule?.Layout == ContextLayout.English)
            {
                target = KeyboardLayout.English;
                reason = $"правило приложения {process}=EN";
            }
        }

        if (target is null && changedWindow && _settings.EnableWindowLayoutMemory && _windowLayouts.TryGetValue(focus.ForegroundWindow, out var remembered))
        {
            target = remembered;
            reason = "память раскладки окна";
        }

        if (target is not null && current != target && focus.Matches(NativeMethods.GetForegroundFocusKey()))
        {
            var result = NativeMethods.SwitchForegroundLayout(target.Value);
            StoreLayoutSwitch(result);
            _lastObservedLayout = result.Success ? target : current;
            SetDiagnosticDecision($"Контекст: {reason}");
        }
    }

    private void RefreshTrayState(bool force = false)
    {
        if (!force && DateTime.UtcNow - _lastTrayRefreshUtc < TimeSpan.FromMilliseconds(250))
        {
            return;
        }

        _lastTrayRefreshUtc = DateTime.UtcNow;
        var layout = NativeMethods.GetForegroundLayout();
        var paused = IsPaused(out _) || IsForegroundProcessExcluded(out _);
        if (_trayState != (layout, paused))
        {
            _trayState = (layout, paused);
            var old = _notifyIcon.Icon;
            _notifyIcon.Icon = TrayIconFactory.Create(layout, paused);
            old?.Dispose();
        }
        var tooltip = $"Switcher — {(layout == KeyboardLayout.Russian ? "RU" : "EN")} — {CurrentStatus}";
        var text = tooltip[..Math.Min(63, tooltip.Length)];
        if (_notifyIcon.Text != text)
        {
            _notifyIcon.Text = text;
        }
    }

    private static bool IsOwnProcess(string processName)
    {
        return string.Equals(processName, OwnProcessName, StringComparison.OrdinalIgnoreCase)
            || string.Equals(processName, "Switcher", StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeRuleWord(string value)
    {
        return value.Trim()
            .Trim('.', ',', ';', ':', '!', '?', ')', ']', '}', '"', '\'')
            .Trim();
    }

    private void PlaySwitchSound(LayoutDirection direction)
    {
        if (!_settings.Sound)
        {
            return;
        }

        SoundPlayerNames.Play(direction == LayoutDirection.LatinToCyrillic
            ? _settings.EnToRuSound
            : _settings.RuToEnSound);
    }

    private void PlayErrorSound()
    {
        if (_settings.Sound)
        {
            SystemSounds.Exclamation.Play();
        }
    }

    private bool SwitchLayoutAndReplace(KeyboardLayout targetLayout, int backspaceCount, string text, out string inputMethod)
    {
        var layoutSwitch = NativeMethods.SwitchForegroundLayout(targetLayout);
        StoreLayoutSwitch(layoutSwitch);

        var canRetry = false;
        if (CanSendInput() && InputSender.ReplaceText(backspaceCount, text, out canRetry))
        {
            inputMethod = "Unicode SendInput";
            _diagnostics.LastInputMethod = inputMethod;
            return true;
        }

        if (canRetry && _settings.ClipboardFallback && CanSendInput()
            && InputSender.ReplaceTextViaClipboard(backspaceCount, text, CanSendInput))
        {
            inputMethod = "Clipboard fallback";
            _diagnostics.LastInputMethod = inputMethod;
            SetDiagnosticDecision($"Замена выполнена запасным способом: {inputMethod}");
            return true;
        }

        inputMethod = "ошибка ввода";
        _diagnostics.LastInputMethod = inputMethod;
        SetDiagnosticFailure("SendInput не принял замену текста, clipboard fallback не помог или выключен");
        return false;
    }

    private void StoreLayoutSwitch(LayoutSwitchResult result)
    {
        if (result.Success)
        {
            _lastObservedLayout = result.Target;
        }
        _diagnostics.LastLayoutSwitch = result.ToString();
        if (!result.Success)
        {
            SetDiagnosticFailure("Раскладка не подтвердила переключение: " + result);
        }
    }

    private void UpdateBalloon(string title, string text)
    {
        RefreshTrayState(force: true);
        _settingsForm?.SetLastAction($"{title}: {text}");
        _settingsForm?.RefreshDiagnostics();
    }

    private void AddHistory(string kind, string original, string corrected)
    {
        _settings.History.Insert(0, new CorrectionHistoryItem
        {
            Timestamp = DateTime.Now,
            Kind = kind,
            Original = original,
            Corrected = corrected,
        });

        if (_settings.History.Count > 30)
        {
            _settings.History.RemoveRange(30, _settings.History.Count - 30);
        }

        _settingsForm?.RefreshHistory();
    }

    private void AddDecisionLog(string kind, string original, string corrected, string reason, bool applied)
    {
        _settings.DecisionLog.Insert(0, new DecisionLogItem
        {
            Timestamp = DateTime.Now,
            Kind = kind,
            Original = original,
            Corrected = corrected,
            Reason = reason,
            Applied = applied,
        });

        if (_settings.DecisionLog.Count > 80)
        {
            _settings.DecisionLog.RemoveRange(80, _settings.DecisionLog.Count - 80);
        }

        _settingsForm?.RefreshDecisionLog();
    }

    private void MaybeLearnAutoReplacement(string original, string corrected)
    {
        if (!_settings.LearnFromManualCorrections
            || !TextHeuristics.CanLearnAutoReplacement(original, corrected)
            || !AutoReplacementRule.AddOrUpdate(_settings.CustomAutoReplacements, original, corrected, learned: true))
        {
            return;
        }

        SaveSettings();
        _settingsForm?.RefreshReplacementRules();
    }

    private PasswordFieldDetection DetectForegroundPasswordField(ForegroundFocusKey key, bool force = false)
    {
        var now = DateTime.UtcNow;
        var ttl = _passwordDetection.IsPassword ? PasswordPositiveCacheTtl : PasswordNegativeCacheTtl;
        if (!force && key == _passwordDetectionKey && now - _passwordDetectionUtc <= ttl)
        {
            return _passwordDetection;
        }

        _passwordDetection = NativeMethods.DetectForegroundPasswordField(_settings.ForceLatinInWebFields);
        _passwordDetectionKey = key;
        _passwordDetectionUtc = now;
        return _passwordDetection;
    }

    private bool IsForegroundProcessExcluded(out string processName)
    {
        processName = NativeMethods.GetForegroundProcessName();
        return processName.Length > 0
            && _settings.ExcludedProcesses.Contains(processName, StringComparer.OrdinalIgnoreCase);
    }

    private void SetDiagnosticDecision(string decision)
    {
        _diagnostics.LastDecision = $"{DateTime.Now:HH:mm:ss} {decision}";
        _settingsForm?.RefreshDiagnostics();
    }

    private void SetDiagnosticFailure(string failure)
    {
        _diagnostics.LastFailure = $"{DateTime.Now:HH:mm:ss} {failure}";
        _settingsForm?.RefreshDiagnostics();
    }

    private string BuildDiagnosticsText()
    {
        var foreground = NativeMethods.GetForegroundWindowInfo();
        var now = DateTime.UtcNow;
        var lastHook = _keyboardHook.LastEventUtc ?? _diagnostics.LastHookEventUtc;
        var hookAge = lastHook is null ? "нет событий" : FormatAge(now - lastHook.Value);
        var excluded = foreground.ProcessName.Length > 0
            && _settings.ExcludedProcesses.Contains(foreground.ProcessName, StringComparer.OrdinalIgnoreCase);
        var builder = new StringBuilder();
        builder.AppendLine($"Версия: v{ApplicationInfo.CurrentVersionText}");
        builder.AppendLine($"Статус: {CurrentStatus}");
        builder.AppendLine($"Hook: {(_keyboardHook.IsInstalled ? "установлен" : "не установлен")}");
        builder.AppendLine($"Последнее событие hook: {hookAge}");
        builder.AppendLine($"Переустановок hook: {_diagnostics.HookReinstallCount}");
        builder.AppendLine($"Последний ремонт hook: {FormatLocal(_diagnostics.LastHookReinstallUtc)}");
        builder.AppendLine();
        builder.AppendLine($"Активный процесс: {foreground.ProcessName}{(excluded ? " (исключён)" : "")}");
        builder.AppendLine($"Заголовок окна: {foreground.Title}");
        builder.AppendLine($"Путь: {foreground.ProcessPath}");
        builder.AppendLine($"Раскладка окна: {foreground.LayoutName}");
        builder.AppendLine();
        builder.AppendLine($"Текущее слово: {_diagnostics.CurrentWord}");
        builder.AppendLine($"Последнее слово: {_diagnostics.LastWord}");
        builder.AppendLine($"Последняя клавиша: {_diagnostics.LastKey}");
        builder.AppendLine($"Последнее решение: {_diagnostics.LastDecision}");
        builder.AppendLine($"Последняя ошибка: {_diagnostics.LastFailure}");
        builder.AppendLine($"Последняя смена раскладки: {_diagnostics.LastLayoutSwitch}");
        builder.AppendLine($"Последний ввод: {_diagnostics.LastInputMethod}");
        builder.AppendLine();
        builder.AppendLine($"Автоисправление: {(_settings.AutoSwitch ? "включено" : "выключено")}");
        builder.AppendLine($"Профиль исправлений: {DisplayProfile(_settings.CorrectionProfile)}");
        builder.AppendLine($"Защита password-полей: {(_settings.IgnorePasswordFields ? "включена" : "выключена")}");
        builder.AppendLine($"Текущее password-поле: {(_settings.IgnorePasswordFields ? _diagnostics.LastPasswordDetection.ToDiagnosticText() : "не проверяется")}");
        builder.AppendLine($"Смелый режим коротких слов: {(_settings.AggressiveShortWords ? "включен" : "выключен")}");
        builder.AppendLine($"Clipboard fallback: {(_settings.ClipboardFallback ? "включен" : "выключен")}");
        builder.AppendLine($"Автовосстановление hook: {(_settings.AutoHealKeyboardHook ? "включено" : "выключено")}");
        builder.AppendLine($"Тёмная тема: {(_settings.DarkTheme ? "включена" : "выключена")}");
        builder.AppendLine($"Память раскладки окон: {(_settings.EnableWindowLayoutMemory ? "включена" : "выключена")}, окон: {_windowLayouts.Count}");
        builder.AppendLine($"Правила приложений: {(_settings.EnableApplicationLayoutRules ? _settings.ApplicationLayoutRules.Count : 0)}");
        builder.AppendLine($"Latin для адресных строк и email: {(_settings.ForceLatinInWebFields ? "включен" : "выключен")}");
        builder.AppendLine($"Esc-откат: {(_settings.EscapeUndo ? "включен" : "выключен")}");
        builder.AppendLine($"CapsLock-переключение: {(_settings.CapsLockSwitch ? "включено" : "выключено")}");
        builder.AppendLine($"Сниппеты: {(_settings.EnableSnippets ? _settings.Snippets.Count : 0)}");
        return builder.ToString();
    }

    private static string DisplayProfile(CorrectionProfile profile)
    {
        return profile switch
        {
            CorrectionProfile.Careful => "Осторожный",
            CorrectionProfile.Bold => "Смелый",
            _ => "Обычный",
        };
    }

    private static string FormatAge(TimeSpan age)
    {
        if (age.TotalSeconds < 1)
        {
            return "только что";
        }

        if (age.TotalMinutes < 1)
        {
            return $"{age.TotalSeconds:N0} сек. назад";
        }

        if (age.TotalHours < 1)
        {
            return $"{age.TotalMinutes:N0} мин. назад";
        }

        return $"{age.TotalHours:N1} ч. назад";
    }

    private static string FormatLocal(DateTime? utc)
    {
        return utc is null ? "нет" : utc.Value.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss");
    }

    private static string TrimForStatus(string text)
    {
        var normalized = text.ReplaceLineEndings(" ").Trim();
        return normalized.Length <= 32 ? normalized : normalized[..29] + "...";
    }
}
