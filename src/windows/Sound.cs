using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace NBlox
{
    public sealed class SoundBank : IAudio, IDisposable
    {
        [StructLayout(LayoutKind.Sequential, Pack = 2)]
        struct WaveFormat
        {
            public ushort Tag, Channels;
            public uint Rate, BytesPerSecond;
            public ushort BlockAlign, Bits, Extra;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct WaveHeader
        {
            public IntPtr Data;
            public uint Length, Recorded;
            public IntPtr User;
            public uint Flags, Loops;
            public IntPtr Next, Reserved;
        }

        [DllImport("winmm.dll")]
        static extern int waveOutOpen(out IntPtr handle, uint device, ref WaveFormat format, IntPtr callback, IntPtr instance, uint flags);
        [DllImport("winmm.dll")]
        static extern int waveOutPrepareHeader(IntPtr handle, IntPtr header, int size);
        [DllImport("winmm.dll")]
        static extern int waveOutUnprepareHeader(IntPtr handle, IntPtr header, int size);
        [DllImport("winmm.dll")]
        static extern int waveOutWrite(IntPtr handle, IntPtr header, int size);
        [DllImport("winmm.dll")]
        static extern int waveOutReset(IntPtr handle);
        [DllImport("winmm.dll")]
        static extern int waveOutPause(IntPtr handle);
        [DllImport("winmm.dll")]
        static extern int waveOutRestart(IntPtr handle);
        [DllImport("winmm.dll")]
        static extern int waveOutClose(IntPtr handle);

        const uint DefaultDevice = 0xFFFFFFFF, BeginLoop = 4, EndLoop = 8, Forever = 0xFFFFFFFF;
        static readonly int HeaderSize = Marshal.SizeOf(typeof(WaveHeader));

        sealed class Voice
        {
            public WaveFormat Format;
            public IntPtr Data, Header, Device;
            public int Length;
            public bool Loop;

            public bool Open()
            {
                if (waveOutOpen(out Device, DefaultDevice, ref Format, IntPtr.Zero, IntPtr.Zero, 0) != 0)
                {
                    Device = IntPtr.Zero;
                    return false;
                }
                Marshal.StructureToPtr(new WaveHeader { Data = Data, Length = (uint)Length }, Header, false);
                if (waveOutPrepareHeader(Device, Header, HeaderSize) != 0) return false;
                if (Loop)
                {
                    WaveHeader h = (WaveHeader)Marshal.PtrToStructure(Header, typeof(WaveHeader));
                    h.Flags |= BeginLoop | EndLoop;
                    h.Loops = Forever;
                    Marshal.StructureToPtr(h, Header, false);
                }
                return true;
            }

            public void Close()
            {
                if (Device == IntPtr.Zero) return;
                waveOutReset(Device);
                waveOutUnprepareHeader(Device, Header, HeaderSize);
                waveOutClose(Device);
                Device = IntPtr.Zero;
            }

            public bool Play(bool silent)
            {
                if (Start(silent)) return true;
                Close();
                return Start(silent);
            }

            bool Start(bool silent)
            {
                if (Device == IntPtr.Zero && !Open()) return false;
                waveOutReset(Device);
                if (silent) waveOutPause(Device);
                return waveOutWrite(Device, Header, HeaderSize) == 0;
            }
        }

        readonly Dictionary<Sfx, Voice> voices = new Dictionary<Sfx, Voice>();
        readonly Voice theme;

        public SoundBank()
        {
            foreach (Sfx id in Enum.GetValues(typeof(Sfx))) voices[id] = Load("sound_" + (int)id + ".wav");
            theme = Load("theme.wav");
            theme.Loop = true;
        }

        static Voice Load(string resource)
        {
            byte[] b;
            using (Stream wav = App.Resource(resource))
            using (MemoryStream ms = new MemoryStream())
            {
                wav.CopyTo(ms);
                b = ms.ToArray();
            }
            uint rate = BitConverter.ToUInt32(b, 24);
            Voice v = new Voice { Length = b.Length - 44 };
            v.Format = new WaveFormat { Tag = 1, Channels = 1, Rate = rate, BytesPerSecond = rate * 2, BlockAlign = 2, Bits = 16 };
            v.Data = Marshal.AllocHGlobal(v.Length);
            v.Header = Marshal.AllocHGlobal(HeaderSize);
            Marshal.Copy(b, 44, v.Data, v.Length);
            return v;
        }

        public bool TryPlay(Sfx id) { return voices[id].Play(false); }
        public bool TryTheme() { return theme.Play(true); }

        public void Play(Sfx id) { voices[id].Play(false); }
        public void StartTheme(bool silent) { theme.Play(silent); }
        public void StopTheme() { theme.Close(); }

        public void SilenceTheme(bool silent)
        {
            if (theme.Device == IntPtr.Zero) return;
            if (silent) waveOutPause(theme.Device);
            else waveOutRestart(theme.Device);
        }
        public void Dispose()
        {
            foreach (Voice v in new List<Voice>(voices.Values) { theme })
            {
                v.Close();
                Marshal.FreeHGlobal(v.Data);
                Marshal.FreeHGlobal(v.Header);
                v.Data = v.Header = IntPtr.Zero;
            }
            voices.Clear();
        }
    }
}
