using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Crosshair;

/// <summary>
/// Прозрачное окно поверх всех окон: не принимает фокус, не ловит мышь и не появляется в Alt+Tab.
/// </summary>
public partial class OverlayWindow : Window
{
    private const int GwlExStyle = -20;
    private const int WsExTransparent = 0x00000020;
    private const int WsExToolWindow = 0x00000080;
    private const int WsExAppWindow = 0x00040000;
    private const int WsExNoActivate = 0x08000000;
    private const int WsExLayered = 0x00080000;

    private const int WmDisplayChange = 0x007E;
    private const int SmCxScreen = 0;
    private const int SmCyScreen = 1;

    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoActivate = 0x0010;
    private const uint SwpNoOwnerZOrder = 0x0200;

    private const double CanvasSizeDip = 160.0;

    private static readonly IntPtr HwndTopmost = new(-1);

    private readonly DispatcherTimer _topmostTimer;
    private HwndSource? _source;
    private IntPtr _hwnd;
    private bool _clickThroughApplied;

    public OverlayWindow()
    {
        InitializeComponent();

        _topmostTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromSeconds(2)
        };
        _topmostTimer.Tick += (_, _) => EnsureTopmost();
        DpiChanged += (_, _) => Dispatcher.BeginInvoke(new Action(RefreshPlacement), DispatcherPriority.ApplicationIdle);
    }

    /// <summary>Пересчитать позицию по центру основного экрана и обновить масштаб отрисовки.</summary>
    public void RefreshPlacement()
    {
        if (_hwnd == IntPtr.Zero)
        {
            return;
        }

        DpiScale dpi = VisualTreeHelper.GetDpi(this);
        double scaleX = dpi.DpiScaleX > 0 ? dpi.DpiScaleX : 1.0;
        double scaleY = dpi.DpiScaleY > 0 ? dpi.DpiScaleY : 1.0;

        int screenWidth = GetSystemMetrics(SmCxScreen);
        int screenHeight = GetSystemMetrics(SmCyScreen);

        if (screenWidth <= 0 || screenHeight <= 0)
        {
            return;
        }

        Width = CanvasSizeDip;
        Height = CanvasSizeDip;
        Left = screenWidth / 2.0 / scaleX - CanvasSizeDip / 2.0;
        Top = screenHeight / 2.0 / scaleY - CanvasSizeDip / 2.0;

        // Один физический пиксель равен 1 / DPI DIP. Тогда размеры прицела в настройках
        // совпадают с реальными пикселями экрана при любом масштабе Windows.
        CrosshairView.PixelScale = 1.0 / scaleX;
        EnsureTopmost();
    }

    public void EnsureTopmost()
    {
        if (_hwnd == IntPtr.Zero || !IsVisible)
        {
            return;
        }

        SetWindowPos(_hwnd, HwndTopmost, 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpNoActivate | SwpNoOwnerZOrder);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        _hwnd = new WindowInteropHelper(this).Handle;
        _source = HwndSource.FromHwnd(_hwnd);
        _source?.AddHook(WndProc);

        ApplyClickThroughStyle();
        RefreshPlacement();
        _topmostTimer.Start();
    }

    protected override void OnClosed(EventArgs e)
    {
        _topmostTimer.Stop();
        _source?.RemoveHook(WndProc);
        _source = null;
        _hwnd = IntPtr.Zero;
        base.OnClosed(e);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmDisplayChange)
        {
            Dispatcher.BeginInvoke(new Action(RefreshPlacement), DispatcherPriority.ApplicationIdle);
        }

        return IntPtr.Zero;
    }

    private void ApplyClickThroughStyle()
    {
        if (_clickThroughApplied || _hwnd == IntPtr.Zero)
        {
            return;
        }

        long style = GetWindowLongPtr(_hwnd, GwlExStyle).ToInt64();
        style |= WsExTransparent | WsExToolWindow | WsExNoActivate | WsExLayered;
        style &= ~WsExAppWindow;
        SetWindowLongPtr(_hwnd, GwlExStyle, new IntPtr(style));

        // Применяем новые расширенные стили без изменения позиции и размера.
        SetWindowPos(_hwnd, HwndTopmost, 0, 0, 0, 0,
            SwpNoMove | SwpNoSize | SwpNoActivate | SwpNoOwnerZOrder);
        _clickThroughApplied = true;
    }

    private static IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex)
    {
        return IntPtr.Size == 8
            ? GetWindowLongPtr64(hWnd, nIndex)
            : new IntPtr(GetWindowLong32(hWnd, nIndex));
    }

    private static IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr value)
    {
        return IntPtr.Size == 8
            ? SetWindowLongPtr64(hWnd, nIndex, value)
            : new IntPtr(SetWindowLong32(hWnd, nIndex, value.ToInt32()));
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLong")]
    private static extern int GetWindowLong32(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr")]
    private static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLong")]
    private static extern int SetWindowLong32(IntPtr hWnd, int nIndex, int dwNewLong);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr")]
    private static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int nIndex);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(
        IntPtr hWnd,
        IntPtr hWndInsertAfter,
        int x,
        int y,
        int cx,
        int cy,
        uint uFlags);
}
