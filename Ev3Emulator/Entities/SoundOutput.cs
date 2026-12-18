using Ev3Emulator.Settings;
using System;
using System.Buffers.Binary;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Ev3Emulator.Entities
{
    internal static class SoundOutput
    {
        private const uint SND_ASYNC = 0x0001;
        private const uint SND_NODEFAULT = 0x0002;
        private const uint SND_MEMORY = 0x0004;
        private const uint SND_PURGE = 0x0040;
        private const uint SND_FILENAME = 0x00020000;

        [DllImport("winmm.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool PlaySound(string pszSound, IntPtr hmod, uint fdwSound);

        [DllImport("winmm.dll", SetLastError = true)]
        private static extern bool PlaySound(IntPtr pszSound, IntPtr hmod, uint fdwSound);

        private static readonly object Gate = new object();
        private static GCHandle _bufferHandle;
        private static long _playingUntilTicks;

        public static void Play(string name, int size, int rate, int volume)
        {
            lock (Gate)
            {
                StopLocked();
                if (string.IsNullOrEmpty(name) || !File.Exists(name))
                {
                    Console.WriteLine("[snd] missing: " + name);
                    return;
                }

                byte[] data = File.ReadAllBytes(name);
                double duration;
                bool ok;
                double gain = GetGain(volume);

                if (IsWav(data))
                {
                    if (TryApplyGainToWav(data, gain, out duration))
                    {
                        _bufferHandle = GCHandle.Alloc(data, GCHandleType.Pinned);
                        ok = PlaySound(_bufferHandle.AddrOfPinnedObject(), IntPtr.Zero, SND_MEMORY | SND_ASYNC | SND_NODEFAULT);
                        if (!ok)
                        {
                            _bufferHandle.Free();
                            _bufferHandle = default;
                        }
                    }
                    else
                    {
                        duration = GetWavDuration(data);
                        if (duration <= 0.0)
                        {
                            duration = rate > 0 && size > 0 ? (double)size / rate : 0.5;
                        }
                        ok = PlaySound(name, IntPtr.Zero, SND_FILENAME | SND_ASYNC | SND_NODEFAULT);
                    }
                }
                else
                {
                    // EV3 .rsf: 8-byte big-endian header followed by 8-bit unsigned PCM.
                    if (data.Length <= 8)
                    {
                        Console.WriteLine("[snd] unsupported sound file: " + name);
                        return;
                    }

                    int dataLength = (data[2] << 8) | data[3];
                    int sampleRate = (data[4] << 8) | data[5];
                    if (dataLength <= 0 || dataLength > data.Length - 8)
                    {
                        dataLength = data.Length - 8;
                    }
                    if (sampleRate <= 0) sampleRate = rate;
                    if (sampleRate <= 0) sampleRate = 8000;

                    int paddedLength = (dataLength + 1) & ~1;
                    byte[] wav = BuildPcm8Wav(data, 8, dataLength, paddedLength, sampleRate, gain);
                    _bufferHandle = GCHandle.Alloc(wav, GCHandleType.Pinned);
                    ok = PlaySound(_bufferHandle.AddrOfPinnedObject(), IntPtr.Zero, SND_MEMORY | SND_ASYNC | SND_NODEFAULT);
                    duration = (double)paddedLength / sampleRate;
                    if (!ok)
                    {
                        _bufferHandle.Free();
                        _bufferHandle = default;
                    }
                }

                if (!ok)
                {
                    Console.WriteLine($"[snd] PlaySound failed: {name} err={Marshal.GetLastWin32Error()}");
                    return;
                }

                _playingUntilTicks = DateTime.UtcNow.AddSeconds(duration + 0.05).Ticks;
                Console.WriteLine($"[snd] play {Path.GetFileName(name)} duration={duration:0.00}s rate={rate} gain={gain:0.00}");
            }
        }

        public static void PlayTone(short frequency, ushort durationMs)
        {
            lock (Gate)
            {
                StopLocked();
                if (frequency <= 0 || durationMs == 0)
                {
                    return;
                }

                int sampleRate = 22050;
                int samples = (int)Math.Max(1, (long)durationMs * sampleRate / 1000);
                double gain = Math.Clamp(
                    AppSettings.SoundVolumePercent,
                    AppSettings.MinSoundVolumePercent,
                    AppSettings.MaxSoundVolumePercent) / 100.0;
                byte[] wav = BuildToneWav(frequency, samples, sampleRate, gain);
                _bufferHandle = GCHandle.Alloc(wav, GCHandleType.Pinned);
                bool ok = PlaySound(_bufferHandle.AddrOfPinnedObject(), IntPtr.Zero, SND_MEMORY | SND_ASYNC | SND_NODEFAULT);
                if (!ok)
                {
                    _bufferHandle.Free();
                    _bufferHandle = default;
                    return;
                }

                _playingUntilTicks = DateTime.UtcNow.AddMilliseconds(durationMs + 50).Ticks;
            }
        }

        public static int IsPlaying()
        {
            lock (Gate)
            {
                return DateTime.UtcNow.Ticks < _playingUntilTicks ? 1 : 0;
            }
        }

        private static double GetGain(int volume)
        {
            double master = Math.Clamp(
                AppSettings.SoundVolumePercent,
                AppSettings.MinSoundVolumePercent,
                AppSettings.MaxSoundVolumePercent) / 100.0;
            double requested = Math.Clamp(volume, 0, 100) / 100.0;
            return master * requested;
        }

        private static void StopLocked()
        {
            PlaySound(IntPtr.Zero, IntPtr.Zero, SND_PURGE);
            if (_bufferHandle.IsAllocated)
            {
                _bufferHandle.Free();
            }
            _bufferHandle = default;
            _playingUntilTicks = 0;
        }

        private static bool IsWav(byte[] data)
        {
            return data.Length >= 12
                && data[0] == (byte)'R' && data[1] == (byte)'I'
                && data[2] == (byte)'F' && data[3] == (byte)'F'
                && data[8] == (byte)'W' && data[9] == (byte)'A'
                && data[10] == (byte)'V' && data[11] == (byte)'E';
        }

        private static double GetWavDuration(byte[] data)
        {
            int pos = 12;
            int byteRate = 0;
            int dataSize = 0;

            while (pos + 8 <= data.Length)
            {
                string id = Encoding.ASCII.GetString(data, pos, 4);
                int chunkSize = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(pos + 4, 4));
                if (chunkSize < 0)
                {
                    break;
                }

                int payload = pos + 8;
                if (id == "fmt " && payload + 16 <= data.Length)
                {
                    byteRate = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(payload + 8, 4));
                }
                else if (id == "data")
                {
                    dataSize = Math.Min(chunkSize, data.Length - payload);
                    break;
                }

                long next = (long)payload + chunkSize + (chunkSize & 1);
                if (next > data.Length)
                {
                    break;
                }
                pos = (int)next;
            }

            return byteRate > 0 && dataSize > 0 ? (double)dataSize / byteRate : 0.0;
        }

        private static bool TryApplyGainToWav(byte[] data, double gain, out double duration)
        {
            duration = 0.0;
            if (!IsWav(data))
                return false;

            int format = 0;
            int bitsPerSample = 0;
            int byteRate = 0;
            int dataOffset = -1;
            int dataSize = 0;
            int pos = 12;

            while (pos + 8 <= data.Length)
            {
                string id = Encoding.ASCII.GetString(data, pos, 4);
                int chunkSize = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(pos + 4, 4));
                if (chunkSize < 0)
                    break;

                int payload = pos + 8;
                if (id == "fmt " && payload + 16 <= data.Length)
                {
                    format = BinaryPrimitives.ReadInt16LittleEndian(data.AsSpan(payload, 2));
                    byteRate = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(payload + 8, 4));
                    bitsPerSample = BinaryPrimitives.ReadInt16LittleEndian(data.AsSpan(payload + 14, 2));
                }
                else if (id == "data")
                {
                    dataOffset = payload;
                    dataSize = Math.Min(chunkSize, data.Length - payload);
                    break;
                }

                long next = (long)payload + chunkSize + (chunkSize & 1);
                if (next > data.Length)
                    break;
                pos = (int)next;
            }

            if (format != 1
                || (bitsPerSample != 8 && bitsPerSample != 16)
                || byteRate <= 0
                || dataOffset < 0
                || dataSize <= 0)
            {
                return false;
            }

            duration = (double)dataSize / byteRate;
            if (gain >= 0.9999)
                return true;

            gain = Math.Clamp(gain, 0.0, 1.0);
            if (bitsPerSample == 8)
            {
                for (int i = 0; i < dataSize; i++)
                {
                    int sample = data[dataOffset + i] - 128;
                    int scaled = (int)Math.Round(sample * gain);
                    data[dataOffset + i] = (byte)Math.Clamp(scaled + 128, 0, 255);
                }
            }
            else
            {
                int sampleCount = dataSize / 2;
                for (int i = 0; i < sampleCount; i++)
                {
                    int offset = dataOffset + i * 2;
                    short sample = BinaryPrimitives.ReadInt16LittleEndian(data.AsSpan(offset, 2));
                    int scaled = (int)Math.Round(sample * gain);
                    BinaryPrimitives.WriteInt16LittleEndian(
                        data.AsSpan(offset, 2),
                        (short)Math.Clamp(scaled, short.MinValue, short.MaxValue));
                }
            }

            return true;
        }

        private static byte[] BuildPcm8Wav(byte[] source, int dataOffset, int dataLength, int paddedLength, int sampleRate, double gain)
        {
            byte[] wav = new byte[44 + paddedLength];
            WriteWavHeader(wav, paddedLength, sampleRate, 1, 8);
            Buffer.BlockCopy(source, dataOffset, wav, 44, dataLength);

            if (gain < 0.9999)
            {
                gain = Math.Clamp(gain, 0.0, 1.0);
                for (int i = 0; i < dataLength; i++)
                {
                    int sample = wav[44 + i] - 128;
                    int scaled = (int)Math.Round(sample * gain);
                    wav[44 + i] = (byte)Math.Clamp(scaled + 128, 0, 255);
                }
            }

            return wav;
        }

        private static byte[] BuildToneWav(short frequency, int samples, int sampleRate, double gain)
        {
            byte[] wav = new byte[44 + samples * 2];
            WriteWavHeader(wav, samples * 2, sampleRate, 2, 16);

            double amplitude = 0.2 * short.MaxValue * Math.Clamp(gain, 0.0, 1.0);
            double step = 2.0 * Math.PI * frequency / sampleRate;
            for (int i = 0; i < samples; i++)
            {
                short value = (short)(Math.Sin(step * i) * amplitude);
                BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(44 + i * 2, 2), value);
            }
            return wav;
        }

        private static void WriteWavHeader(byte[] wav, int dataSize, int sampleRate, int channels, int bitsPerSample)
        {
            Encoding.ASCII.GetBytes("RIFF", 0, 4, wav, 0);
            BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(4, 4), 36 + dataSize);
            Encoding.ASCII.GetBytes("WAVEfmt ", 0, 8, wav, 8);
            BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(16, 4), 16);
            BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(20, 2), 1);
            BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(22, 2), (short)channels);
            BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(24, 4), sampleRate);
            BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(28, 4), sampleRate * channels * bitsPerSample / 8);
            BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(32, 2), (short)(channels * bitsPerSample / 8));
            BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(34, 2), (short)bitsPerSample);
            Encoding.ASCII.GetBytes("data", 0, 4, wav, 36);
            BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(40, 4), dataSize);
        }
    }
}
