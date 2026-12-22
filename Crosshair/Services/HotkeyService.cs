using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Crosshair.Services;

public sealed record HotkeyOption(string Name, uint VirtualKey);

/// <summary>
/// Глобальная горячая клавиша, срабатывающая даже когда окно настроек свёрнуто в трей,
/// а активна игра.
/// </summary>
public sealed class HotkeyService : IDisposable
{
    private const int WmHotkey = 0x0312;
    private const uint ModNoRepeat = 0x4000;
    private const int HotkeyId = 0x4348;

    public static IReadOnlyList<HotkeyOption> AvailableKeys { get; } =
    [
        new("Insert", 0x2D),
        new("Home", 0x24),
        new("End", 0x23),
        new("F8", 0x77),
        new("F9", 0x78)
    ];

    private HwndSource? _source;
    private IntPtr _hwnd;
    private bool _disposed;

    public HotkeyOption? Current { get; private set; }

    public event Action? Pressed;

    public static HotkeyOption? Find(string? name)
    {
        return AvailableKeys.FirstOrDefault(k => string.Equals(k.Name, name, StringComparison.OrdinalIgnoreCase));
    }

    public void Attach(Window window)
    {
        _hwnd = new WindowInteropHelper(window).Handle;
        _source = HwndSource.FromHwnd(_hwnd);
        _source?.AddHook(WndProc);
    }

    public bool TryRegister(HotkeyOption option)
    {
        if (_hwnd == IntPtr.Zero || _disposed)
        {
            return false;
        }

        if (Current is not null && Current.VirtualKey == option.VirtualKey)
        {
            return true;
        }

        HotkeyOption? previous = Current;

        if (previous is not null)
        {
            UnregisterHotKey(_hwnd, HotkeyId);
            Current = null;
        }

        if (RegisterHotKey(_hwnd, HotkeyId, ModNoRepeat, option.VirtualKey))
        {
            Current = option;
            return true;
        }

        if (previous is not null && RegisterHotKey(_hwnd, HotkeyId, ModNoRepeat, previous.VirtualKey))
        {
            Current = previous;
        }

        return false;
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmHotkey && wParam.ToInt32() == HotkeyId)
        {
            Pressed?.Invoke();
            handled = true;
        }

        return IntPtr.Zero;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        if (_hwnd != IntPtr.Zero && Current is not null)
        {
            UnregisterHotKey(_hwnd, HotkeyId);
        }

        _source?.RemoveHook(WndProc);
        _source = null;
        _hwnd = IntPtr.Zero;
        Current = null;
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
}
