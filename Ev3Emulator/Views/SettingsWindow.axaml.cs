using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Ev3Emulator.Settings;
using System;

namespace Ev3Emulator.Views;

public partial class SettingsWindow : Window
{
    private enum BindingAction
    {
        Up,
        Down,
        Left,
        Right,
        Back,
        Center
    }

    private BindingAction? _capturing;

    public SettingsWindow()
    {
        InitializeComponent();

        sliderZoom.Value = AppSettings.ZoomSizePercent;
        sliderVolume.Value = AppSettings.SoundVolumePercent;
        sliderZoom.ValueChanged += OnZoomValueChanged;
        sliderVolume.ValueChanged += OnVolumeValueChanged;

        AddHandler(KeyDownEvent, OnSettingsKeyDown, RoutingStrategies.Tunnel, handledEventsToo: true);
        Closed += (_, _) => AppSettings.Save();

        UpdateValueLabels();
        RefreshKeyButtons();
    }

    private void OnZoomValueChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (textZoomValue is null)
            return;

        AppSettings.ZoomSizePercent = Math.Clamp(
            (int)Math.Round(e.NewValue),
            AppSettings.MinZoomSizePercent,
            AppSettings.MaxZoomSizePercent);
        textZoomValue.Text = $"{AppSettings.ZoomSizePercent}%";
    }

    private void OnVolumeValueChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (textVolumeValue is null)
            return;

        AppSettings.SoundVolumePercent = Math.Clamp(
            (int)Math.Round(e.NewValue),
            AppSettings.MinSoundVolumePercent,
            AppSettings.MaxSoundVolumePercent);
        textVolumeValue.Text = $"{AppSettings.SoundVolumePercent}%";
    }

    private void UpdateValueLabels()
    {
        textZoomValue.Text = $"{AppSettings.ZoomSizePercent}%";
        textVolumeValue.Text = $"{AppSettings.SoundVolumePercent}%";
    }

    private void OnBindingButtonClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button button
            && button.Tag is string actionName
            && Enum.TryParse(actionName, out BindingAction action))
        {
            _capturing = action;
            textKeyStatus.Text = $"请按下“{ActionDisplayName(action)}”的新按键（Esc 取消）";
            RefreshKeyButtons();
        }
    }

    private void OnSettingsKeyDown(object sender, KeyEventArgs e)
    {
        if (_capturing is not BindingAction action)
            return;

        // System and modifier shortcuts (Alt+F4, Ctrl+..., etc.) keep working.
        if (e.KeyModifiers != KeyModifiers.None)
            return;

        if (e.Key == Key.Escape)
        {
            _capturing = null;
            textKeyStatus.Text = "已取消按键绑定";
            RefreshKeyButtons();
            e.Handled = true;
            return;
        }

        if (IsModifierKey(e.Key))
        {
            textKeyStatus.Text = "不能绑定修饰键，请按一个普通按键。";
            e.Handled = true;
            return;
        }

        e.Handled = true;
        if (TryAssignKey(action, e.Key))
        {
            _capturing = null;
            RefreshKeyButtons();
            sliderZoom.Focus();
        }
    }

    private bool TryAssignKey(BindingAction action, Key key)
    {
        KeyBindings keys = AppSettings.Keys;

        foreach (BindingAction other in Enum.GetValues(typeof(BindingAction)))
        {
            if (other == action)
                continue;

            if (GetKey(keys, other) == key)
            {
                textKeyStatus.Text = $"按键 {key} 已经分配给“{ActionDisplayName(other)}”。";
                return false;
            }
        }

        SetKey(keys, action, key);
        textKeyStatus.Text = $"“{ActionDisplayName(action)}”已绑定到 {key}。";
        return true;
    }

    private void RefreshKeyButtons()
    {
        KeyBindings keys = AppSettings.Keys;
        buttonKeyUp.Content = _capturing == BindingAction.Up ? "按新键..." : keys.Up.ToString();
        buttonKeyDown.Content = _capturing == BindingAction.Down ? "按新键..." : keys.Down.ToString();
        buttonKeyLeft.Content = _capturing == BindingAction.Left ? "按新键..." : keys.Left.ToString();
        buttonKeyRight.Content = _capturing == BindingAction.Right ? "按新键..." : keys.Right.ToString();
        buttonKeyBack.Content = _capturing == BindingAction.Back ? "按新键..." : keys.Back.ToString();
        buttonKeyCenter.Content = _capturing == BindingAction.Center ? "按新键..." : keys.Center.ToString();
    }

    private void OnResetDefaultsClick(object sender, RoutedEventArgs e)
    {
        AppSettings.ResetToDefaults();
        sliderZoom.Value = AppSettings.ZoomSizePercent;
        sliderVolume.Value = AppSettings.SoundVolumePercent;
        UpdateValueLabels();
        _capturing = null;
        RefreshKeyButtons();
        textKeyStatus.Text = "已恢复默认设置。";
    }

    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private static bool IsModifierKey(Key key)
    {
        return key is Key.LeftShift or Key.RightShift
            or Key.LeftCtrl or Key.RightCtrl
            or Key.LeftAlt or Key.RightAlt;
    }

    private static Key GetKey(KeyBindings keys, BindingAction action)
    {
        return action switch
        {
            BindingAction.Up => keys.Up,
            BindingAction.Down => keys.Down,
            BindingAction.Left => keys.Left,
            BindingAction.Right => keys.Right,
            BindingAction.Back => keys.Back,
            BindingAction.Center => keys.Center,
            _ => Key.None
        };
    }

    private static void SetKey(KeyBindings keys, BindingAction action, Key key)
    {
        switch (action)
        {
            case BindingAction.Up:
                keys.Up = key;
                break;
            case BindingAction.Down:
                keys.Down = key;
                break;
            case BindingAction.Left:
                keys.Left = key;
                break;
            case BindingAction.Right:
                keys.Right = key;
                break;
            case BindingAction.Back:
                keys.Back = key;
                break;
            case BindingAction.Center:
                keys.Center = key;
                break;
        }
    }

    private static string ActionDisplayName(BindingAction action)
    {
        return action switch
        {
            BindingAction.Up => "上",
            BindingAction.Down => "下",
            BindingAction.Left => "左",
            BindingAction.Right => "右",
            BindingAction.Back => "返回",
            BindingAction.Center => "中键",
            _ => action.ToString()
        };
    }
}
