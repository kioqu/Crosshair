using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Crosshair.Controls;
using Crosshair.Models;
using Crosshair.Services;

namespace Crosshair;

public partial class MainWindow : Window
{
    private static readonly Brush MutedStatusBrush = ColorHelper.CreateBrush(Color.FromRgb(0x77, 0x87, 0x9D));
    private static readonly Brush WarningStatusBrush = ColorHelper.CreateBrush(Color.FromRgb(0xF2, 0xB3, 0x5C));
    private static readonly Brush PresetTitleBrush = ColorHelper.CreateBrush(Color.FromRgb(0xEA, 0xF0, 0xF7));
    private static readonly Brush PresetPreviewBackground = ColorHelper.CreateBrush(Color.FromRgb(0x0B, 0x10, 0x18));

    private static readonly (string Hex, string Name)[] ColorPalette =
    [
        ("#FFFFFF", "Белый"),
        ("#FF4D4F", "Красный"),
        ("#3DFF6E", "Зелёный"),
        ("#35F2FF", "Голубой"),
        ("#FFE14A", "Жёлтый"),
        ("#FF4DFF", "Розовый"),
        ("#FF9A3D", "Оранжевый"),
        ("#B47CFF", "Фиолетовый")
    ];

    private readonly AppSettings _settings;
    private readonly CrosshairStyle _style;
    private readonly OverlayWindow _overlay;
    private readonly HotkeyService _hotkeys = new();
    private readonly TrayService _tray;
    private readonly DispatcherTimer _saveTimer;

    private readonly List<RadioButton> _presetCards = [];
    private readonly List<RadioButton> _swatchButtons = [];
    private readonly List<RadioButton> _hotkeyChips = [];

    private bool _ready;
    private bool _syncingUi;
    private bool _syncingHotkeyUi;
    private bool _closing;

    public MainWindow()
    {
        InitializeComponent();

        _settings = SettingsService.Load();
        _style = _settings.Crosshair;
        _style.Normalize();

        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
        _saveTimer.Tick += (_, _) =>
        {
            _saveTimer.Stop();
            SettingsService.Save(_settings);
        };

        _overlay = new OverlayWindow();
        _tray = new TrayService(_settings.Visible);
        _tray.ShowSettingsRequested += () => Dispatcher.BeginInvoke(new Action(ShowFromTray));
        _tray.ToggleRequested += () => Dispatcher.BeginInvoke(new Action(ToggleCrosshair));
        _tray.ExitRequested += () => Dispatcher.BeginInvoke(new Action(Close));

        _hotkeys.Pressed += ToggleCrosshair;

        BuildPresetCards();
        BuildColorSwatches();
        BuildHotkeyChips();

        SyncControlsFromStyle();
        SyncVisibilityToggle();

        _ready = true;

        Loaded += MainWindow_Loaded;
        Activated += (_, _) => UpdateOverlayVisibility();
        Deactivated += (_, _) => UpdateOverlayVisibility();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        ApplyWindowAppearance(hwnd);
        _hotkeys.Attach(this);
        RegisterInitialHotkey();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_closing)
        {
            _closing = true;
            _saveTimer.Stop();
            _hotkeys.Dispose();
            SettingsService.Save(_settings);

            _tray.Dispose();
            if (_overlay.IsLoaded)
            {
                _overlay.Close();
            }
        }

        base.OnClosing(e);
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        _overlay.Show();
        UpdateOverlayVisibility();
    }

    private void UpdateOverlayVisibility()
    {
        if (!_overlay.IsLoaded)
        {
            return;
        }

        IntPtr mainHandle = new WindowInteropHelper(this).Handle;
        bool isSettingsInForeground = IsVisible && mainHandle != IntPtr.Zero && GetForegroundWindow() == mainHandle;
        bool shouldShow = _settings.Visible && !isSettingsInForeground;
        _overlay.Visibility = shouldShow ? Visibility.Visible : Visibility.Hidden;

        if (shouldShow)
        {
            _overlay.EnsureTopmost();
        }
    }

    private void BuildPresetCards()
    {
        foreach (CrosshairPreset preset in CrosshairCatalog.Presets)
        {
            var previewStyle = new CrosshairStyle
            {
                Shape = preset.Shape,
                Size = preset.Size,
                Thickness = preset.Thickness,
                Gap = preset.Gap,
                Color = "#FFFFFF",
                Outline = true,
                Opacity = 1.0
            };

            var preview = new CrosshairCanvas
            {
                Width = 42,
                Height = 42,
                Crosshair = previewStyle,
                PixelScale = 1.15
            };

            var previewBorder = new Border
            {
                Width = 42,
                Height = 42,
                CornerRadius = new CornerRadius(9),
                Background = PresetPreviewBackground,
                Child = preview,
                VerticalAlignment = VerticalAlignment.Center
            };

            var title = new TextBlock
            {
                Text = preset.Name,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = PresetTitleBrush,
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(7, 0, 0, 0),
                LineHeight = 14.5,
                LineStackingStrategy = LineStackingStrategy.BlockLineHeight
            };

            var content = new Grid();
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            content.Children.Add(previewBorder);
            Grid.SetColumn(title, 1);
            content.Children.Add(title);

            var card = new RadioButton
            {
                Style = (Style)FindResource("PresetCard"),
                GroupName = "PresetCards",
                Tag = preset,
                Content = content,
                Margin = new Thickness(4),
                ToolTip = preset.Hint,
                IsChecked = preset.Id == _settings.PresetId
            };
            card.Checked += PresetCard_Checked;

            _presetCards.Add(card);
            PresetsGrid.Children.Add(card);
        }
    }

    private void BuildColorSwatches()
    {
        foreach ((string hex, string name) in ColorPalette)
        {
            var swatch = new RadioButton
            {
                Style = (Style)FindResource("SwatchRadio"),
                GroupName = "ColorSwatches",
                Tag = hex,
                ToolTip = name,
                Background = ColorHelper.CreateBrush(ColorHelper.ParseColor(hex))
            };
            swatch.Checked += ColorSwatch_Checked;

            _swatchButtons.Add(swatch);
            ColorSwatchesPanel.Children.Add(swatch);
        }
    }

    private void BuildHotkeyChips()
    {
        foreach (HotkeyOption option in HotkeyService.AvailableKeys)
        {
            var chip = new RadioButton
            {
                Style = (Style)FindResource("KeyChip"),
                GroupName = "HotkeyChips",
                Tag = option,
                Content = option.Name,
                IsChecked = option.Name == _settings.ToggleKey
            };
            chip.Checked += HotkeyChip_Checked;

            _hotkeyChips.Add(chip);
            HotkeyPanel.Children.Add(chip);
        }
    }

    private void SyncControlsFromStyle()
    {
        _syncingUi = true;
        try
        {
            bool thicknessEnabled = _style.SupportsThickness;
            bool gapEnabled = _style.SupportsGap;

            SizeSlider.Value = _style.Size;
            ThicknessSlider.Value = _style.Thickness;
            GapSlider.Value = _style.Gap;

            ThicknessSlider.IsEnabled = thicknessEnabled;
            ThicknessRow.Opacity = thicknessEnabled ? 1.0 : 0.42;
            GapSlider.IsEnabled = gapEnabled;
            GapRow.Opacity = gapEnabled ? 1.0 : 0.42;

            SizeValueText.Text = $"{_style.Size:0} px";
            ThicknessValueText.Text = thicknessEnabled ? $"{_style.Thickness:0} px" : "—";
            GapValueText.Text = gapEnabled ? $"{_style.Gap:0} px" : "—";

            OpacitySlider.Value = Math.Round(_style.Opacity * 100);
            OpacityValueText.Text = $"{Math.Round(_style.Opacity * 100):0}%";
            OutlineCheckBox.IsChecked = _style.Outline;

            if (!string.Equals(HexColorBox.Text, _style.Color, StringComparison.Ordinal))
            {
                HexColorBox.Text = _style.Color;
            }

            foreach (RadioButton swatch in _swatchButtons)
            {
                swatch.IsChecked = string.Equals((string)swatch.Tag, _style.Color, StringComparison.OrdinalIgnoreCase);
            }

            PreviewCanvas.Crosshair = _style;
            _overlay.CrosshairView.Crosshair = _style;
        }
        finally
        {
            _syncingUi = false;
        }
    }

    private void SyncVisibilityToggle()
    {
        _syncingUi = true;
        try
        {
            VisibilityToggle.IsChecked = _settings.Visible;
        }
        finally
        {
            _syncingUi = false;
        }

        _tray.UpdateVisible(_settings.Visible);
    }

    private void OnStyleChanged()
    {
        _style.Normalize();
        SyncControlsFromStyle();
        ScheduleSave();
    }

    private void ScheduleSave()
    {
        if (!_ready)
        {
            return;
        }

        _saveTimer.Stop();
        _saveTimer.Start();
    }

    private void ApplyPreset(CrosshairPreset preset)
    {
        preset.ApplyTo(_style);
        _settings.PresetId = preset.Id;
        OnStyleChanged();
    }

    private void PresetCard_Checked(object sender, RoutedEventArgs e)
    {
        if (!_ready || _syncingUi || sender is not RadioButton { Tag: CrosshairPreset preset })
        {
            return;
        }

        ApplyPreset(preset);
    }

    private void ResetButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_ready)
        {
            return;
        }

        _syncingUi = true;
        try
        {
            foreach (RadioButton card in _presetCards)
            {
                card.IsChecked = card.Tag is CrosshairPreset preset &&
                                preset.Id == CrosshairCatalog.DefaultPreset.Id;
            }
        }
        finally
        {
            _syncingUi = false;
        }

        CrosshairStyle defaults = CrosshairCatalog.CreateDefaultStyle();
        _style.Shape = defaults.Shape;
        _style.Size = defaults.Size;
        _style.Thickness = defaults.Thickness;
        _style.Gap = defaults.Gap;
        _style.Color = defaults.Color;
        _style.Outline = defaults.Outline;
        _style.Opacity = defaults.Opacity;
        _settings.PresetId = CrosshairCatalog.DefaultPreset.Id;

        OnStyleChanged();
    }

    private void SizeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_ready || _syncingUi)
        {
            return;
        }

        _style.Size = Math.Round(e.NewValue);
        OnStyleChanged();
    }

    private void ThicknessSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_ready || _syncingUi)
        {
            return;
        }

        _style.Thickness = Math.Round(e.NewValue);
        OnStyleChanged();
    }

    private void GapSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_ready || _syncingUi)
        {
            return;
        }

        _style.Gap = Math.Round(e.NewValue);
        OnStyleChanged();
    }

    private void OpacitySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_ready || _syncingUi)
        {
            return;
        }

        _style.Opacity = Math.Round(e.NewValue) / 100.0;
        OnStyleChanged();
    }

    private void OutlineCheckBox_Click(object sender, RoutedEventArgs e)
    {
        if (!_ready || _syncingUi)
        {
            return;
        }

        _style.Outline = OutlineCheckBox.IsChecked == true;
        OnStyleChanged();
    }

    private void ColorSwatch_Checked(object sender, RoutedEventArgs e)
    {
        if (!_ready || _syncingUi || sender is not RadioButton { Tag: string hex })
        {
            return;
        }

        _style.Color = hex;
        OnStyleChanged();
    }

    private void HexColorBox_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        HexColorBox.SelectAll();
    }

    private void HexColorBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            CommitHexColor();
            HexColorBox.SelectAll();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            HexColorBox.Text = _style.Color;
            HexColorBox.SelectAll();
            e.Handled = true;
        }
    }

    private void HexColorBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (_ready)
        {
            CommitHexColor();
        }
    }

    private void CommitHexColor()
    {
        if (ColorHelper.TryParseHex(HexColorBox.Text, out string normalized))
        {
            if (!string.Equals(_style.Color, normalized, StringComparison.OrdinalIgnoreCase))
            {
                _style.Color = normalized;
                OnStyleChanged();
            }
            else
            {
                HexColorBox.Text = normalized;
            }
        }
        else
        {
            HexColorBox.Text = _style.Color;
        }
    }

    private void VisibilityToggle_Click(object sender, RoutedEventArgs e)
    {
        if (!_ready || _syncingUi)
        {
            return;
        }

        SetVisible(VisibilityToggle.IsChecked == true, save: true);
    }

    private void ToggleCrosshair()
    {
        if (!_ready)
        {
            return;
        }

        SetVisible(!_settings.Visible, save: true);
    }

    private void SetVisible(bool visible, bool save)
    {
        _settings.Visible = visible;

        _syncingUi = true;
        try
        {
            VisibilityToggle.IsChecked = visible;
        }
        finally
        {
            _syncingUi = false;
        }

        _tray.UpdateVisible(visible);
        UpdateOverlayVisibility();

        if (save)
        {
            ScheduleSave();
        }
    }

    private void HideToTray_Click(object sender, RoutedEventArgs e)
    {
        _saveTimer.Stop();
        SettingsService.Save(_settings);
        Hide();
        UpdateOverlayVisibility();
    }

    private void ShowFromTray()
    {
        if (!IsVisible)
        {
            Show();
        }

        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Activate();
        Topmost = true;
        Topmost = false;
        Focus();
        UpdateOverlayVisibility();
    }

    private void RegisterInitialHotkey()
    {
        HotkeyOption desired = HotkeyService.Find(_settings.ToggleKey) ?? HotkeyService.AvailableKeys[0];

        if (_hotkeys.TryRegister(desired))
        {
            _settings.ToggleKey = desired.Name;
            UpdateHotkeyUi(desired);
            SetHotkeyStatus($"Активна клавиша {desired.Name}. Она работает, даже когда панель свёрнута в трей.");
            return;
        }

        foreach (HotkeyOption fallback in HotkeyService.AvailableKeys)
        {
            if (fallback.Name == desired.Name)
            {
                continue;
            }

            if (_hotkeys.TryRegister(fallback))
            {
                _settings.ToggleKey = fallback.Name;
                UpdateHotkeyUi(fallback);
                SetHotkeyStatus(
                    $"Клавиша {desired.Name} занята другой программой — выбрана {fallback.Name}.",
                    isWarning: true);
                ScheduleSave();
                return;
            }
        }

        UpdateHotkeyUi(null);
        SetHotkeyStatus(
            "Не удалось назначить глобальную клавишу. Переключайте прицел кнопкой или через трей.",
            isWarning: true);
    }

    private void HotkeyChip_Checked(object sender, RoutedEventArgs e)
    {
        if (!_ready || _syncingHotkeyUi || sender is not RadioButton { Tag: HotkeyOption option })
        {
            return;
        }

        if (_hotkeys.TryRegister(option))
        {
            _settings.ToggleKey = option.Name;
            UpdateHotkeyUi(option);
            SetHotkeyStatus($"Активна клавиша {option.Name}. Она работает, даже когда панель свёрнута в трей.");
            ScheduleSave();
        }
        else
        {
            HotkeyOption? current = _hotkeys.Current;
            UpdateHotkeyUi(current);
            if (current is null)
            {
                _syncingHotkeyUi = true;
                foreach (RadioButton chip in _hotkeyChips)
                {
                    chip.IsChecked = false;
                }

                _syncingHotkeyUi = false;
            }

            SetHotkeyStatus($"Клавиша {option.Name} уже занята другой программой. Выберите другую.", isWarning: true);
        }
    }

    private void UpdateHotkeyUi(HotkeyOption? selected)
    {
        _syncingHotkeyUi = true;
        try
        {
            foreach (RadioButton chip in _hotkeyChips)
            {
                chip.IsChecked = selected is not null &&
                                 chip.Tag is HotkeyOption option &&
                                 option.Name == selected.Name;
            }
        }
        finally
        {
            _syncingHotkeyUi = false;
        }

        ToggleHintText.Text = _hotkeys.Current is null
            ? "Глобальная клавиша недоступна"
            : $"Клавиша: {_hotkeys.Current.Name}";
    }

    private void SetHotkeyStatus(string text, bool isWarning = false)
    {
        HotkeyStatusText.Text = text;
        HotkeyStatusText.Foreground = isWarning ? WarningStatusBrush : MutedStatusBrush;
    }

    private static void ApplyWindowAppearance(IntPtr hwnd)
    {
        int enabled = 1;
        if (DwmSetWindowAttribute(hwnd, 20, ref enabled, sizeof(int)) != 0)
        {
            DwmSetWindowAttribute(hwnd, 19, ref enabled, sizeof(int));
        }

        int roundedCorners = 2;
        DwmSetWindowAttribute(hwnd, 33, ref roundedCorners, sizeof(int));
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
