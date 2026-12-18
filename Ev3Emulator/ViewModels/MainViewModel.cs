using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Ev3Emulator.Entities;
using Ev3Emulator.Extensions;
using Ev3Emulator.Interfaces;
using Ev3Emulator.LowLevel;
using Ev3LowLevelLib;
using Hypocrite.Core.Container;
using Hypocrite.Core.Mvvm.Attributes;
using Hypocrite.Mvvm;
using Prism.Commands;
using System;
using System.Linq;
using System.Runtime.InteropServices;

namespace Ev3Emulator.ViewModels;

public class MainViewModel : ViewModelBase
{
	private const int LcdFrameBytes = LcdWrapper.vmLCD_WIDTH * LcdWrapper.vmLCD_HEIGHT * 4;
	private const int LcdBitmapCount = 3;

	public MainViewModel()
	{
	}

	public override void OnViewReady()
	{
		base.OnViewReady();

		if (Design.IsDesignMode)
			return;

		if (RegionManager.Regions["RightSideRegion"].Views.Count() == 0)
			RegionManager.ReqNav(typeof(IRightMainView), "RightSideRegion");

		// inits
		Ev3Entity.Init();
		// The LCD wrapper's reusable buffer is safe here because UpdateLcd copies it synchronously.
		Ev3Entity.InitLcd(UpdateLcd, UpdateLed, true, reuseBuffers: true);
        Ev3Entity.InitButtons(UpdateButtons);
        Ev3Entity.LmsExited += OnLmsVmExited;

		GetView<IMainView>().CenterButtonPressed += OnCenterButtonPressed;
		GetView<IMainView>().CenterButtonReleased += OnCenterButtonReleased;

		// Poll the Avalonia controls on the UI thread instead of making the native thread wait for Dispatcher.Invoke.
		_buttonsTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(10) };
		_buttonsTimer.Tick += (_, _) =>
		{
			var buttons = GetView<IMainView>()?.GetButtons();
			if (buttons is null)
				return;

			lock (_buttonsLock)
				_lastButtons = buttons;
		};
		_buttonsTimer.Start();

		// resets
		OnLmsVmExited();
    }

	private void UpdateLcd(byte[] bmpData)
	{
		if (bmpData is null || bmpData.Length != LcdFrameBytes)
			return;

		bool queueUpdate = false;

		lock (_lcdLock)
		{
			// Copy immediately: the native wrapper reuses its buffer for the next frame.
			Buffer.BlockCopy(bmpData, 0, _pendingLcd, 0, LcdFrameBytes);
			_lcdDirty = true;

			if (!_lcdUpdatePosted)
			{
				_lcdUpdatePosted = true;
				queueUpdate = true;
			}
		}

		if (!queueUpdate)
			return;

		try
		{
			Dispatcher.UIThread.Post(ApplyLcdFrame, DispatcherPriority.Render);
		}
		catch (Exception)
		{
			// The UI is shutting down; allow a later callback to try again if it still exists.
			lock (_lcdLock)
				_lcdUpdatePosted = false;
		}
	}

	private void ApplyLcdFrame()
	{
		lock (_lcdLock)
		{
			_lcdUpdatePosted = false;
			if (!_lcdDirty)
				return;

			Buffer.BlockCopy(_pendingLcd, 0, _uiLcd, 0, LcdFrameBytes);
			_lcdDirty = false;
		}

		_lcdBitmaps ??= CreateLcdBitmaps();
		_lcdBitmapIndex = (_lcdBitmapIndex + 1) % _lcdBitmaps.Length;

		var bmp = _lcdBitmaps[_lcdBitmapIndex];
		using (var frameBuffer = bmp.Lock())
		{
			Marshal.Copy(_uiLcd, 0, frameBuffer.Address, LcdFrameBytes);
		}

		LcdBitmap = bmp;
	}

	private static WriteableBitmap[] CreateLcdBitmaps()
	{
		var bitmaps = new WriteableBitmap[LcdBitmapCount];
		for (int i = 0; i < bitmaps.Length; i++)
		{
			bitmaps[i] = new WriteableBitmap(
				new PixelSize(LcdWrapper.vmLCD_WIDTH, LcdWrapper.vmLCD_HEIGHT),
				new Vector(96, 96),
				Avalonia.Platform.PixelFormat.Rgba8888);
		}
		return bitmaps;
	}

	private void UpdateLed(int state)
	{
		// TODO: 
	}

	private byte[] UpdateButtons()
	{
		try
		{
			lock (_buttonsLock)
				return _lastButtons ?? _defaultButtons;
		}
		catch (Exception)
		{
			return _defaultButtons;
		}
	}

	private void OnCenterButtonPressed()
	{
        if (Design.IsDesignMode)
            return;

        Ev3Entity.OnCenterButtonPressed();
    }

	private void OnCenterButtonReleased()
	{
        if (Design.IsDesignMode)
            return;

        Ev3Entity.OnCenterButtonReleased();
    }

	private void OnLmsVmExited()
	{
		UpdateLcd(LcdWrapper.ConvertToRgba8888(new byte[LcdWrapper.vmLCD_WIDTH * LcdWrapper.vmLCD_HEIGHT], true));
	}

	[Injection]
	public Ev3Entity Ev3Entity { get; set; }

	[Notify]
    public Bitmap LcdBitmap { get; set; }

	private readonly object _buttonsLock = new object();
	private byte[] _lastButtons = _defaultButtons;
	private static readonly byte[] _defaultButtons = { 0, 0, 0, 0, 0, 0 };
	private DispatcherTimer _buttonsTimer;

	private readonly object _lcdLock = new object();
	private readonly byte[] _pendingLcd = new byte[LcdFrameBytes];
	private readonly byte[] _uiLcd = new byte[LcdFrameBytes];
	private bool _lcdDirty;
	private bool _lcdUpdatePosted;
	private WriteableBitmap[] _lcdBitmaps;
	private int _lcdBitmapIndex = -1;
}
