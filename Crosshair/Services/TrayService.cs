using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Crosshair.Services;

/// <summary>Значок в системном трее и контекстное меню приложения.</summary>
public sealed class TrayService : IDisposable
{
    private readonly NotifyIcon _notifyIcon;
    private readonly ContextMenuStrip _menu;
    private readonly ToolStripMenuItem _toggleItem;
    private bool _disposed;

    public event Action? ShowSettingsRequested;

    public event Action? ToggleRequested;

    public event Action? ExitRequested;

    public TrayService(bool isVisible)
    {
        _menu = new ContextMenuStrip
        {
            ShowImageMargin = false,
            Font = new Font("Segoe UI", 9.5f)
        };

        var openItem = new ToolStripMenuItem("Открыть настройки");
        openItem.Click += (_, _) => ShowSettingsRequested?.Invoke();

        _toggleItem = new ToolStripMenuItem();
        _toggleItem.Click += (_, _) => ToggleRequested?.Invoke();

        var exitItem = new ToolStripMenuItem("Выход");
        exitItem.Click += (_, _) => ExitRequested?.Invoke();

        _menu.Items.Add(openItem);
        _menu.Items.Add(_toggleItem);
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add(exitItem);

        _notifyIcon = new NotifyIcon
        {
            Icon = CreateTrayIcon(),
            Text = "Crosshair — прицел для игр",
            ContextMenuStrip = _menu,
            Visible = true
        };

        _notifyIcon.DoubleClick += (_, _) => ShowSettingsRequested?.Invoke();
        UpdateVisible(isVisible);
    }

    public void UpdateVisible(bool visible)
    {
        if (_disposed)
        {
            return;
        }

        _toggleItem.Text = visible ? "Скрыть прицел" : "Показать прицел";
    }

    private static Icon CreateTrayIcon()
    {
        using var bitmap = new Bitmap(32, 32);
        using (Graphics graphics = Graphics.FromImage(bitmap))
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.Clear(Color.Transparent);

            using var background = new LinearGradientBrush(
                new Rectangle(0, 0, 32, 32),
                Color.FromArgb(90, 162, 255),
                Color.FromArgb(47, 111, 224),
                45f);
            graphics.FillEllipse(background, 1, 1, 30, 30);

            using var white = new SolidBrush(Color.White);
            graphics.FillRectangle(white, 13, 6, 6, 20);
            graphics.FillRectangle(white, 6, 13, 20, 6);
        }

        IntPtr handle = bitmap.GetHicon();
        try
        {
            using Icon temporary = Icon.FromHandle(handle);
            return (Icon)temporary.Clone();
        }
        finally
        {
            DestroyIcon(handle);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _menu.Dispose();
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr hIcon);
}
