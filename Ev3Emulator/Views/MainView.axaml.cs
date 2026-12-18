using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Ev3Emulator.Interfaces;
using System;

namespace Ev3Emulator.Views;

public partial class MainView : UserControl, IMainView
{
    public event Action CenterButtonPressed;
    public event Action CenterButtonReleased;

    public MainView()
    {
        InitializeComponent();

        buttonCenter.AddHandler(Button.PointerPressedEvent, OnCenterButtonPressed, handledEventsToo: true);
        buttonCenter.AddHandler(Button.PointerReleasedEvent, OnCenterButtonReleased, handledEventsToo: true);

        AttachedToVisualTree += (_, _) => AttachKeyboardHandlers();
        DetachedFromVisualTree += (_, _) => DetachKeyboardHandlers();
    }

    public byte[] GetButtons()
    {
        return new byte[]
        {
			(byte)((buttonUp.IsPressed || _keyUpDown) ? 1 : 0),
			(byte)(_centerDown ? 1 : 0),
			(byte)((buttonDown.IsPressed || _keyDownDown) ? 1 : 0),
			(byte)((buttonRight.IsPressed || _keyRightDown) ? 1 : 0),
			(byte)((buttonLeft.IsPressed || _keyLeftDown) ? 1 : 0),
			(byte)((buttonBack.IsPressed || _keyBackDown) ? 1 : 0),
        };
    }

    private void OnCenterButtonPressed(object sender, PointerPressedEventArgs e)
    {
        _mouseCenterDown = true;
        UpdateCenterState();
    }

    private void OnCenterButtonReleased(object sender, PointerReleasedEventArgs e)
    {
        _mouseCenterDown = false;
        UpdateCenterState();
    }

    private void UpdateCenterState()
    {
        bool isDown = _mouseCenterDown || _keyCenterDown;
        if (isDown == _centerDown)
            return;

        _centerDown = isDown;
        if (isDown)
            CenterButtonPressed?.Invoke();
        else
            CenterButtonReleased?.Invoke();
    }

    private void OnZoomButtonClick(object sender, RoutedEventArgs e)
    {
        // Keep the original UI visible under the dim filter, but block pointer
        // interaction with it while the enlarged LCD is shown.
        mainContent.IsHitTestVisible = false;
        zoomOverlay.IsVisible = true;
    }

    private void OnZoomCloseButtonClick(object sender, RoutedEventArgs e)
    {
        zoomOverlay.IsVisible = false;
        mainContent.IsHitTestVisible = true;
    }

    private void AttachKeyboardHandlers()
    {
        DetachKeyboardHandlers();

        _keyWindow = TopLevel.GetTopLevel(this) as Window;
        if (_keyWindow is null)
            return;

        _keyWindow.AddHandler(KeyDownEvent, OnWindowKeyDown, RoutingStrategies.Tunnel, handledEventsToo: true);
        _keyWindow.AddHandler(KeyUpEvent, OnWindowKeyUp, RoutingStrategies.Tunnel, handledEventsToo: true);
        _keyWindow.Deactivated += OnKeyWindowDeactivated;
    }

    private void DetachKeyboardHandlers()
    {
        if (_keyWindow is null)
            return;

        _keyWindow.RemoveHandler(KeyDownEvent, OnWindowKeyDown);
        _keyWindow.RemoveHandler(KeyUpEvent, OnWindowKeyUp);
        _keyWindow.Deactivated -= OnKeyWindowDeactivated;
        _keyWindow = null;

        ClearKeyboardState();
    }

    private void OnWindowKeyDown(object sender, KeyEventArgs e)
    {
        if (e.KeyModifiers != KeyModifiers.None)
            return;

        // Do not steal keys while the user is typing into a text field.
        if (e.Source is TextBox)
            return;

        if (SetKeyboardButton(e.Key, true))
            e.Handled = true;
    }

    private void OnWindowKeyUp(object sender, KeyEventArgs e)
    {
        // Always clear mapped keys, even if focus or modifiers changed while the key was held.
        if (SetKeyboardButton(e.Key, false))
            e.Handled = true;
    }

    private bool SetKeyboardButton(Key key, bool isDown)
    {
        switch (key)
        {
            case Key.W:
                _keyUpDown = isDown;
                return true;
            case Key.S:
                _keyDownDown = isDown;
                return true;
            case Key.A:
                _keyLeftDown = isDown;
                return true;
            case Key.D:
                _keyRightDown = isDown;
                return true;
            case Key.Q:
                _keyBackDown = isDown;
                return true;
            case Key.Space:
                _keyCenterDown = isDown;
                UpdateCenterState();
                return true;
            default:
                return false;
        }
    }

    private void OnKeyWindowDeactivated(object sender, EventArgs e)
    {
        ClearKeyboardState();
    }

    private void ClearKeyboardState()
    {
        _keyUpDown = false;
        _keyDownDown = false;
        _keyLeftDown = false;
        _keyRightDown = false;
        _keyBackDown = false;
        _keyCenterDown = false;
        UpdateCenterState();
    }

    private Window _keyWindow;
    private bool _keyUpDown;
    private bool _keyDownDown;
    private bool _keyLeftDown;
    private bool _keyRightDown;
    private bool _keyBackDown;
    private bool _keyCenterDown;
    private bool _mouseCenterDown;
    private bool _centerDown;
}
