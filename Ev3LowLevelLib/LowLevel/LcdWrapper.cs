using System;
using System.Runtime.InteropServices;

namespace Ev3Emulator.LowLevel
{
	public static class LcdWrapper
	{
		public const int vmLCD_HEIGHT = 128;
		public const int vmLCD_WIDTH = 178;
		private const int PixelCount = vmLCD_HEIGHT * vmLCD_WIDTH;

		[DllImport(@"lms2012", CallingConvention = CallingConvention.Cdecl)]
		private extern static void reg_w_lcd_updateLcd(reg_w_lcd_updateLcdAction updateLcd);
		[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
		public delegate void reg_w_lcd_updateLcdAction(IntPtr buff, int size);

		[DllImport(@"lms2012", CallingConvention = CallingConvention.Cdecl)]
		private extern static void reg_w_lcd_updateLed(reg_w_lcd_updateLedAction updateLed);
		[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
		public delegate void reg_w_lcd_updateLedAction(int state);

		private static readonly byte[] GrayBuffer = new byte[PixelCount];
		private static readonly byte[] RgbaBuffer = new byte[PixelCount * 4];

		public static void Init(Action<byte[]> updateLcd, Action<int> updateLed, bool desertColors = false, bool reuseBuffers = false)
		{
			_updateLcd = updateLcd;
			_updateLed = updateLed;
			_desertColors = desertColors;
			_reuseBuffers = reuseBuffers;

			reg_w_lcd_updateLcd(UpdateLcd);
			reg_w_lcd_updateLed(UpdateLed);
		}

		private static void UpdateLcd(IntPtr buff, int size)
		{
			if (size != PixelCount)
				return;

			if (_reuseBuffers)
			{
				// The buffers are reused for every frame; consumers must copy the data synchronously.
				Marshal.Copy(buff, GrayBuffer, 0, PixelCount);
				FillRgba(GrayBuffer, RgbaBuffer, _desertColors, false);
				_updateLcd?.Invoke(RgbaBuffer);
				return;
			}

			var bmpData = LcdWrapper.GetBitmapData(buff, size);
			if (bmpData is null || PixelCount != bmpData.Length)
				return;

			_updateLcd?.Invoke(LcdWrapper.ConvertToRgba8888(bmpData));
		}

		private static void UpdateLed(int state)
		{
			_updateLed?.Invoke(state);
		}

		public static byte[] GetBitmapData(IntPtr buf, int size)
		{
			if (size != PixelCount)
				return null;

			byte[] data = new byte[PixelCount];
			Marshal.Copy(buf, data, 0, PixelCount);
			
			return data;
		}

		public static byte[] ConvertToRgba8888(byte[] data, bool isDisabled = false)
		{
			if (data is null)
				throw new ArgumentNullException(nameof(data));

			byte[] outData = new byte[data.Length * 4];
			FillRgba(data, outData, _desertColors, isDisabled);
			return outData;
		}

		private static void FillRgba(byte[] data, byte[] outData, bool desertColors, bool isDisabled)
		{
			var pixels = MemoryMarshal.Cast<byte, uint>(outData.AsSpan());

			if (isDisabled)
			{
				// The whole screen is filled with one colour when the display is disabled.
				pixels.Fill(desertColors ? 0x28000000u : 0xFF4E7924u);
				return;
			}

			uint background = desertColors ? 0x00000000u : 0xFFB2DD88u;
			const uint foreground = 0xFF000000u;

			for (int i = 0; i < data.Length; i++)
			{
				pixels[i] = data[i] != 0 ? foreground : background;
			}
		}

		private static Action<byte[]> _updateLcd;
		private static Action<int> _updateLed;

		private static bool _desertColors = false; // just for Ev3Emulator themes
		private static bool _reuseBuffers = false;
	}
}
