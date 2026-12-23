using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Interop.UIAutomationClient;

namespace Switcher;

internal static class NativeMethods
{
    private const uint KlfActivate = 0x00000001;
    private const int WmInputLangChangeRequest = 0x0050;
    private const int RussianLocaleId = 0x0419;
    private const int EnglishLocaleId = 0x0409;
    private const int EmGetPasswordChar = 0x00D2;
    private const string EnglishLayoutId = "00000409";
    private const string RussianLayoutId = "00000419";

    public delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    public struct Kbdllhookstruct
    {
        public int VkCode;
        public int ScanCode;
        public int Flags;
        public int Time;
        public IntPtr DwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Input
    {
        public uint Type;
        public InputUnion U;
    }

    [StructLayout(LayoutKind.Explicit)]
    public struct InputUnion
    {
        [FieldOffset(0)]
        public Keybdinput Ki;

        [FieldOffset(0)]
        public Mouseinput Mi;

        [FieldOffset(0)]
        public Hardwareinput Hi;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Keybdinput
    {
        public ushort WVk;
        public ushort WScan;
        public uint DwFlags;
        public uint Time;
        public UIntPtr DwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Mouseinput
    {
        public int Dx;
        public int Dy;
        public uint MouseData;
        public uint DwFlags;
        public uint Time;
        public UIntPtr DwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Hardwareinput
    {
        public uint UMsg;
        public ushort WParamL;
        public ushort WParamH;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct GuiThreadInfo
    {
        public int CbSize;
        public uint Flags;
        public IntPtr HwndActive;
        public IntPtr HwndFocus;
        public IntPtr HwndCapture;
        public IntPtr HwndMenuOwner;
        public IntPtr HwndMoveSize;
        public IntPtr HwndCaret;
        public Rect RcCaret;

        public static GuiThreadInfo Create()
        {
            return new GuiThreadInfo
            {
                CbSize = Marshal.SizeOf<GuiThreadInfo>(),
            };
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    public static bool SendKeyboardInput(Input[] inputs) =>
        SendKeyboardInput(inputs, out _);

    public static bool SendKeyboardInput(Input[] inputs, out bool noneSent)
    {
        var sent = inputs.Length == 0 ? 0 : SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<Input>());
        noneSent = sent == 0;
        return sent == inputs.Length;
    }

    public static string TryTranslateKey(int vkCode, int scanCode)
    {
        var keyboardState = new byte[256];
        if (!GetKeyboardState(keyboardState))
        {
            return string.Empty;
        }

        if (vkCode is >= 0 and < 256)
        {
            keyboardState[vkCode] = 0x80;
        }

        var layout = GetForegroundKeyboardLayout();
        var buffer = new StringBuilder(8);
        var result = ToUnicodeEx((uint)vkCode, (uint)scanCode, keyboardState, buffer, buffer.Capacity, 0, layout);
        return result > 0 ? buffer.ToString(0, result) : string.Empty;
    }

    public static LayoutSwitchResult SwitchForegroundLayout(KeyboardLayout layout)
    {
        var targetWindow = GetForegroundWindow();
        var currentLayout = GetForegroundKeyboardLayout();
        var before = DescribeKeyboardLayout(currentLayout);
        if (MatchesKeyboardLayout(currentLayout, layout))
        {
            return new LayoutSwitchResult(layout, before, before, true, 0);
        }
        var layoutId = layout == KeyboardLayout.Russian ? RussianLayoutId : EnglishLayoutId;
        var hkl = FindInstalledLayout(layout);
        if (hkl == IntPtr.Zero)
        {
            hkl = LoadKeyboardLayout(layoutId, KlfActivate);
        }
        if (hkl == IntPtr.Zero)
        {
            return new LayoutSwitchResult(layout, before, before, false, 0);
        }

        var attempts = 0;
        for (var attempt = 1; attempt <= 3; attempt++)
        {
            attempts = attempt;
            var foreground = GetForegroundWindow();
            if (foreground == IntPtr.Zero || foreground != targetWindow)
            {
                break;
            }
            PostMessage(foreground, WmInputLangChangeRequest, IntPtr.Zero, hkl);

            ActivateKeyboardLayout(hkl, KlfActivate);
            Thread.Sleep(35 * attempt);

            var current = GetForegroundKeyboardLayout();
            if (MatchesKeyboardLayout(current, layout))
            {
                return new LayoutSwitchResult(layout, before, DescribeKeyboardLayout(current), true, attempts);
            }
        }

        return new LayoutSwitchResult(layout, before, DescribeKeyboardLayout(GetForegroundKeyboardLayout()), false, attempts);
    }

    public static KeyboardLayout GetForegroundLayout()
    {
        return MatchesKeyboardLayout(GetForegroundKeyboardLayout(), KeyboardLayout.Russian)
            ? KeyboardLayout.Russian
            : KeyboardLayout.English;
    }

    private static readonly string[] LatinFieldMarkers =
    [
        "address and search", "address bar", "addressbar", "omnibox", "url", "email", "e-mail",
        "адресная строка", "адресной строки", "адрес и поиск", "электронной почты", "электронная почта",
    ];

    internal static bool IsLatinPreferredMetadata(string? metadata) =>
        !string.IsNullOrWhiteSpace(metadata) &&
        LatinFieldMarkers.Any(marker => metadata.Contains(marker, StringComparison.OrdinalIgnoreCase));

    private static uint _lastProcessId;
    private static string _lastProcessName = "";
    private static long _processNameReadAt;

    public static string GetForegroundProcessName()
    {
        try
        {
            var foreground = GetForegroundWindow();
            if (foreground == IntPtr.Zero)
            {
                return string.Empty;
            }

            GetWindowThreadProcessId(foreground, out var processId);
            if (processId == 0)
            {
                return string.Empty;
            }

            var now = Environment.TickCount64;
            if (_lastProcessId == processId && now - _processNameReadAt < 500)
            {
                return _lastProcessName;
            }
            using var process = Process.GetProcessById((int)processId);
            _lastProcessName = process.ProcessName;
            _lastProcessId = processId;
            _processNameReadAt = now;
            return _lastProcessName;
        }
        catch
        {
            return string.Empty;
        }
    }

    public static ForegroundFocusKey GetForegroundFocusKey()
    {
        try
        {
            var foreground = GetForegroundWindow();
            if (foreground == IntPtr.Zero)
            {
                return default;
            }

            var threadId = GetWindowThreadProcessId(foreground, out _);
            var info = GuiThreadInfo.Create();
            if (threadId == 0 || !GetGUIThreadInfo(threadId, ref info) || info.HwndFocus == IntPtr.Zero)
            {
                return default;
            }
            return new ForegroundFocusKey(foreground, info.HwndFocus);
        }
        catch
        {
            return default;
        }
    }

    public static PasswordFieldDetection DetectForegroundPasswordField(bool includeLatin)
    {
        var win32 = DetectWin32PasswordField();
        if (win32.IsPassword)
        {
            return win32;
        }

        var automation = DetectAutomationPasswordField(includeLatin);
        return automation.IsPassword ? automation : win32 with
        {
            Detail = $"{win32.Detail}; {automation.Source}: {automation.Detail}",
            LatinPreferred = automation.LatinPreferred,
        };
    }

    private static PasswordFieldDetection DetectWin32PasswordField()
    {
        var checkedAt = DateTime.Now;
        try
        {
            var foreground = GetForegroundWindow();
            if (foreground == IntPtr.Zero)
            {
                return new PasswordFieldDetection(false, "Win32", "нет активного окна", checkedAt);
            }

            var threadId = GetWindowThreadProcessId(foreground, out _);
            var info = GuiThreadInfo.Create();
            var focused = GetGUIThreadInfo(threadId, ref info) && info.HwndFocus != IntPtr.Zero
                ? info.HwndFocus
                : foreground;

            var className = new StringBuilder(256);
            GetClassName(focused, className, className.Capacity);
            var classText = className.ToString();
            var passwordChar = IntPtr.Zero;
            if (classText.Contains("edit", StringComparison.OrdinalIgnoreCase) &&
                SendMessageTimeout(focused, EmGetPasswordChar, IntPtr.Zero, IntPtr.Zero, 2, 40, out passwordChar) == IntPtr.Zero)
            {
                return new PasswordFieldDetection(true, "Win32", "нет ответа редактора", checkedAt);
            }
            var isPassword = passwordChar != IntPtr.Zero;
            var detail = $"class={TrimForDiagnostic(classText)}, passwordChar={(passwordChar == IntPtr.Zero ? "нет" : "да")}";
            return new PasswordFieldDetection(isPassword, "Win32", detail, checkedAt);
        }
        catch (Exception ex)
        {
            return new PasswordFieldDetection(false, "Win32", ex.GetType().Name, checkedAt);
        }
    }

    private static PasswordFieldDetection DetectAutomationPasswordField(bool includeLatin)
    {
        var checkedAt = DateTime.Now;
        try
        {
            var automation = new CUIAutomationClass();
            var element = automation.GetFocusedElement();
            if (element is null)
            {
                return new PasswordFieldDetection(false, "UI Automation", "фокус не найден", checkedAt);
            }

            var password = element.CurrentIsPassword != 0;
            var detection = new PasswordFieldDetection(password, "UI Automation IsPassword", "", checkedAt);
            if (!includeLatin || password)
            {
                return detection;
            }

            var metadata = string.Join(" ", element.CurrentName, element.CurrentAutomationId, element.CurrentClassName);
            return detection with { LatinPreferred = IsLatinPreferredMetadata(metadata) };
        }
        catch (Exception ex)
        {
            return new PasswordFieldDetection(false, "UI Automation", ex.GetType().Name, checkedAt);
        }
    }

    private static string TrimForDiagnostic(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "-";
        }

        var normalized = value.ReplaceLineEndings(" ").Trim();
        return normalized.Length <= 48 ? normalized : normalized[..45] + "...";
    }

    public static ForegroundWindowInfo GetForegroundWindowInfo()
    {
        try
        {
            var foreground = GetForegroundWindow();
            if (foreground == IntPtr.Zero)
            {
                return new ForegroundWindowInfo("", "", "", "Unknown");
            }

            GetWindowThreadProcessId(foreground, out var processId);
            var title = new StringBuilder(512);
            GetWindowText(foreground, title, title.Capacity);
            var processName = "";
            var processPath = "";
            if (processId != 0)
            {
                try
                {
                    using var process = Process.GetProcessById((int)processId);
                    processName = process.ProcessName;
                    processPath = process.MainModule?.FileName ?? "";
                }
                catch
                {
                    processName = processId.ToString();
                }
            }

            return new ForegroundWindowInfo(
                processName,
                processPath,
                title.ToString(),
                DescribeKeyboardLayout(GetForegroundKeyboardLayout()));
        }
        catch
        {
            return new ForegroundWindowInfo("", "", "", "Unknown");
        }
    }

    private static IntPtr GetForegroundKeyboardLayout()
    {
        var foreground = GetForegroundWindow();
        var threadId = GetWindowThreadProcessId(foreground, out _);
        return GetKeyboardLayout(threadId);
    }

    private static IntPtr FindInstalledLayout(KeyboardLayout layout)
    {
        var count = GetKeyboardLayoutList(0, null);
        if (count <= 0)
        {
            return IntPtr.Zero;
        }

        var layouts = new IntPtr[count];
        GetKeyboardLayoutList(layouts.Length, layouts);
        var current = GetForegroundKeyboardLayout();
        if (MatchesKeyboardLayout(current, layout))
        {
            return current;
        }

        return layouts.FirstOrDefault(candidate => MatchesKeyboardLayout(candidate, layout));
    }

    private static bool MatchesKeyboardLayout(IntPtr hkl, KeyboardLayout layout)
    {
        var localeId = GetLocaleId(hkl);
        return layout switch
        {
            KeyboardLayout.Russian => localeId == RussianLocaleId,
            KeyboardLayout.English => localeId == EnglishLocaleId,
            _ => false,
        };
    }

    private static string DescribeKeyboardLayout(IntPtr hkl)
    {
        if (hkl == IntPtr.Zero)
        {
            return "Unknown";
        }

        var localeId = GetLocaleId(hkl);
        return localeId switch
        {
            EnglishLocaleId => $"EN ({localeId:X4})",
            RussianLocaleId => $"RU ({localeId:X4})",
            _ => $"Other ({localeId:X4})",
        };
    }

    private static int GetLocaleId(IntPtr hkl)
    {
        return unchecked((int)((long)hkl & 0xFFFF));
    }

    [DllImport("user32.dll", SetLastError = true)]
    public static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll")]
    public static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    public static extern IntPtr GetModuleHandle(string? lpModuleName);

    [DllImport("user32.dll")]
    public static extern short GetKeyState(int nVirtKey);

    [DllImport("user32.dll")]
    public static extern short GetAsyncKeyState(int vKey);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetKeyboardState(byte[] lpKeyState);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int ToUnicodeEx(
        uint wVirtKey,
        uint wScanCode,
        byte[] lpKeyState,
        [Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pwszBuff,
        int cchBuff,
        uint wFlags,
        IntPtr dwhkl);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int count);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, StringBuilder className, int maxCount);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetGUIThreadInfo(uint idThread, ref GuiThreadInfo guiThreadInfo);

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessageTimeout(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam,
        uint flags, uint timeout, out IntPtr result);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll")]
    private static extern IntPtr GetKeyboardLayout(uint idThread);

    [DllImport("user32.dll")]
    private static extern int GetKeyboardLayoutList(int nBuff, [Out] IntPtr[]? lpList);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr LoadKeyboardLayout(string pwszKLID, uint Flags);

    [DllImport("user32.dll")]
    private static extern IntPtr ActivateKeyboardLayout(IntPtr hkl, uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern uint SendInput(uint nInputs, Input[] pInputs, int cbSize);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool DestroyIcon(IntPtr hIcon);
}
