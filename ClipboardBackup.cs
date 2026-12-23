using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Switcher;

internal sealed class ClipboardBackup : IDisposable
{
    [DllImport("user32.dll")]
    private static extern uint GetClipboardSequenceNumber();

    private readonly IDataObject? _original;
    private uint _sequence;
    private bool _changed;

    private ClipboardBackup(IDataObject? original, uint sequence)
    {
        _original = original;
        _sequence = sequence;
    }

    public static ClipboardBackup Capture()
    {
        var before = GetClipboardSequenceNumber();
        var data = Clipboard.GetDataObject();
        if (before != GetClipboardSequenceNumber())
        {
            throw new InvalidOperationException("Содержимое буфера обмена изменилось.");
        }
        return new ClipboardBackup(data, before);
    }

    public bool IsCurrent => _sequence == GetClipboardSequenceNumber();

    public string CopySelection()
    {
        // A failed Ctrl+C must never read or paste the user's previous clipboard.
        if (!IsCurrent || !InputSender.SendChord(Keys.ControlKey, Keys.C))
        {
            return "";
        }
        var timer = Stopwatch.StartNew();
        while (timer.ElapsedMilliseconds < 350)
        {
            var current = GetClipboardSequenceNumber();
            if (current != _sequence)
            {
                _sequence = current;
                _changed = true;
                return Clipboard.GetText(TextDataFormat.UnicodeText);
            }
            Thread.Sleep(10);
        }
        return "";
    }

    public bool TrySetText(string text)
    {
        if (!IsCurrent || text.Length == 0)
        {
            return false;
        }

        Clipboard.SetText(text, TextDataFormat.UnicodeText);
        _sequence = GetClipboardSequenceNumber();
        _changed = true;
        return true;
    }

    public void Dispose()
    {
        if (!_changed || !IsCurrent)
        {
            return;
        }
        _changed = false;
        try
        {
            if (_original is null)
            {
                Clipboard.Clear();
            }
            else
            {
                Clipboard.SetDataObject(_original, true);
            }
        }
        catch (ExternalException)
        {
            // The next application may already have taken ownership.
        }
    }
}
