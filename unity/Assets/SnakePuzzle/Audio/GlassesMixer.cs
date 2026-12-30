using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace SnakePuzzle.Audio
{
    /// <summary>
    /// Eigene Tonausgabe je Brille: Jede Tilt-Five-Brille ist für Windows ein eigenes Gerät, Unity bedient
    /// nur das Standardgerät. Daher mischt dieses Modul selbst (winmm), Verfahren aus Forest-Koop/Errlings.
    /// </summary>
    public sealed class GlassesMixer : IDisposable
    {
        public const int Rate = 44100;
        /// <summary>Dauerschleifen: Musik und Publikum.</summary>
        public const int LoopCount = 2;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct Caps
        {
            public ushort manufacturer, product;
            public uint version;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string name;
            public uint formats;
            public ushort channels, reserved;
            public uint support;
        }
        [StructLayout(LayoutKind.Sequential)]
        private struct Format { public ushort tag, channels; public uint rate, bytesPerSecond; public ushort align, bits, extra; }
        [StructLayout(LayoutKind.Sequential)]
        private struct Header { public IntPtr data; public uint length, recorded; public IntPtr user; public uint flags, loops; public IntPtr next, reserved; }

        [DllImport("winmm.dll")] private static extern uint waveOutGetNumDevs();
        [DllImport("winmm.dll", CharSet = CharSet.Unicode, EntryPoint = "waveOutGetDevCapsW")] private static extern int waveOutGetDevCaps(IntPtr id, out Caps caps, int size);
        [DllImport("winmm.dll")] private static extern int waveOutOpen(out IntPtr device, uint id, ref Format format, IntPtr callback, IntPtr instance, uint flags);
        [DllImport("winmm.dll")] private static extern int waveOutPrepareHeader(IntPtr device, IntPtr header, int size);
        [DllImport("winmm.dll")] private static extern int waveOutUnprepareHeader(IntPtr device, IntPtr header, int size);
        [DllImport("winmm.dll")] private static extern int waveOutWrite(IntPtr device, IntPtr header, int size);
        [DllImport("winmm.dll")] private static extern int waveOutReset(IntPtr device);
        [DllImport("winmm.dll")] private static extern int waveOutClose(IntPtr device);

        private const int Frames = 1024, Buffers = 4;

        private sealed class Voice { public float[] Data; public int Position; public float Volume; public bool Loop; }

        private sealed class Device
        {
            public IntPtr Handle;
            public readonly IntPtr[] Headers = new IntPtr[Buffers], Data = new IntPtr[Buffers];
            public readonly bool[] Pending = new bool[Buffers];
            public readonly List<Voice> Voices = new List<Voice>();
            public readonly Voice[] Loops = new Voice[LoopCount];
        }

        private readonly List<Device> _devices = new List<Device>();
        private readonly object _lock = new object();
        private Thread _thread;
        private volatile bool _running;
        private string _found = "";

        /// <summary>Geöffnete Brillenlautsprecher.</summary>
        public int Count { get { lock (_lock) return _devices.Count; } }

        /// <summary>Für alle Brillen abspielen.</summary>
        public void Play(float[] data, float volume)
        {
            lock (_lock)
                foreach (var d in _devices)
                    if (d.Voices.Count < 24) d.Voices.Add(new Voice { Data = data, Volume = volume });
        }

        /// <summary>Je Brille (in Gerätereihenfolge) eigene Lautstärke; 0 = gar nicht.</summary>
        public void Play(float[] data, float first, float second)
        {
            lock (_lock)
                for (int i = 0; i < _devices.Count; i++)
                {
                    float volume = i == 0 ? first : second;
                    if (volume > 0f && _devices[i].Voices.Count < 24) _devices[i].Voices.Add(new Voice { Data = data, Volume = volume });
                }
        }

        /// <summary>Alle laufenden Stimmen mit diesen Daten beenden.</summary>
        public void Stop(float[] data)
        {
            lock (_lock)
                foreach (var d in _devices) d.Voices.RemoveAll(v => !v.Loop && v.Data == data);
        }

        public void Loop(int channel, float[] data, float volume)
        {
            lock (_lock)
                foreach (var d in _devices)
                {
                    var v = d.Loops[channel];
                    if (v == null) d.Voices.Add(v = d.Loops[channel] = new Voice { Data = data, Loop = true });
                    if (v.Data != data) { v.Data = data; v.Position = 0; }
                    v.Volume = volume;
                }
        }

        /// <summary>Sucht Brillen-Lautsprecher; bei Änderungen werden die Ausgaben neu geöffnet.</summary>
        public void Scan()
        {
            var list = new List<(uint id, string name)>();
            for (uint i = 0, n = waveOutGetNumDevs(); i < n; i++)
                if (waveOutGetDevCaps((IntPtr)(int)i, out var caps, Marshal.SizeOf(typeof(Caps))) == 0 && caps.name.Contains("Tilt F"))
                    list.Add((i, caps.name));
            list = list.OrderBy(e => e.name.Contains("- Tilt")).ThenBy(e => e.name, StringComparer.Ordinal).ToList();
            var key = string.Join("|", list.Select(e => e.id + ":" + e.name));
            if (key == _found) return;
            _found = key;
            Close();
            var format = new Format { tag = 1, channels = 2, rate = Rate, bits = 16, align = 4, bytesPerSecond = Rate * 4 };
            foreach (var (id, _) in list)
            {
                var d = new Device();
                if (waveOutOpen(out d.Handle, id, ref format, IntPtr.Zero, IntPtr.Zero, 0) != 0) continue;
                for (int b = 0; b < Buffers; b++)
                {
                    d.Data[b] = Marshal.AllocHGlobal(Frames * 4);
                    d.Headers[b] = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(Header)));
                    Marshal.StructureToPtr(new Header { data = d.Data[b], length = Frames * 4 }, d.Headers[b], false);
                    waveOutPrepareHeader(d.Handle, d.Headers[b], Marshal.SizeOf(typeof(Header)));
                }
                lock (_lock) _devices.Add(d);
            }
            if (_devices.Count == 0) return;
            _running = true;
            _thread = new Thread(Mix) { IsBackground = true };
            _thread.Start();
        }

        private void Mix()
        {
            var sum = new float[Frames];
            var output = new short[Frames * 2];
            int flags = (int)Marshal.OffsetOf(typeof(Header), "flags");
            while (_running)
            {
                foreach (var d in _devices)
                    for (int b = 0; b < Buffers; b++)
                    {
                        if (d.Pending[b] && (Marshal.ReadInt32(d.Headers[b], flags) & 1) == 0) continue;
                        Array.Clear(sum, 0, sum.Length);
                        lock (_lock)
                            for (int v = d.Voices.Count - 1; v >= 0; v--)
                                if (!Add(sum, d.Voices[v])) d.Voices.RemoveAt(v);
                        for (int i = 0; i < Frames; i++)
                        {
                            short s = (short)(Math.Max(-1f, Math.Min(1f, sum[i])) * 32000);
                            output[2 * i] = output[2 * i + 1] = s;
                        }
                        Marshal.Copy(output, 0, d.Data[b], output.Length);
                        d.Pending[b] = waveOutWrite(d.Handle, d.Headers[b], Marshal.SizeOf(typeof(Header))) == 0;
                    }
                Thread.Sleep(5);
            }
        }

        private static bool Add(float[] sum, Voice v)
        {
            if (v.Data.Length == 0) return false;
            for (int i = 0; i < sum.Length; i++)
            {
                if (v.Position >= v.Data.Length)
                {
                    if (!v.Loop) return false;
                    v.Position = 0;
                }
                sum[i] += v.Data[v.Position++] * v.Volume;
            }
            return true;
        }

        private void Close()
        {
            _running = false;
            _thread?.Join(500);
            _thread = null;
            foreach (var d in _devices)
            {
                waveOutReset(d.Handle);
                for (int b = 0; b < Buffers; b++)
                {
                    waveOutUnprepareHeader(d.Handle, d.Headers[b], Marshal.SizeOf(typeof(Header)));
                    Marshal.FreeHGlobal(d.Headers[b]);
                    Marshal.FreeHGlobal(d.Data[b]);
                }
                waveOutClose(d.Handle);
            }
            lock (_lock) _devices.Clear();
        }

        public void Dispose() => Close();
    }
}
