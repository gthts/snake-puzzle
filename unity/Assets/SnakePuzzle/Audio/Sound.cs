using System.Collections.Generic;
using UnityEngine;

namespace SnakePuzzle.Audio
{
    /// <summary>
    /// Klänge aus Resources/Klang (Dateiname = Klangname), geliefert von voice-magic. Sobald ein
    /// Brillenlautsprecher offen ist, spielen nur die Brillen, sonst der PC: Beides zugleich hallt doppelt.
    /// Fehlende Dateien bleiben still.
    /// </summary>
    public sealed class Sound : MonoBehaviour
    {
        private static readonly string[] Tracks = { "musik", "musik2", "musik3" };
        private const string MusicKey = "musik";

        private readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        private readonly Dictionary<AudioClip, float[]> _data = new Dictionary<AudioClip, float[]>();
        private readonly AudioSource[] _voices = new AudioSource[12];
        private readonly List<(float at, string name, float volume)> _later = new List<(float, string, float)>();
        private AudioSource _loop;
        private GlassesMixer _mixer;
        private int _next, _track;
        private float _scan, _played, _fade, _music = 0.6f;

        public bool Muted { get; private set; }
        /// <summary>Für den Selbsttest: was gespielt worden wäre.</summary>
        public readonly HashSet<string> Missing = new HashSet<string>(), Played = new HashSet<string>();

        /// <summary>Lautstärke des Soundtracks, 0..1 in Zehnteln.</summary>
        public float MusicVolume
        {
            get => _music;
            set { _music = Mathf.Clamp01(Mathf.Round(value * 10f) / 10f); if (!Muted) PlayerPrefs.SetFloat(MusicKey, _music); }
        }

        public void Init(bool muted, bool glasses)
        {
            Muted = muted;
            _music = muted ? 0.6f : PlayerPrefs.GetFloat(MusicKey, 0.6f);
            foreach (var clip in Resources.LoadAll<AudioClip>("Klang")) _clips[clip.name] = clip;
            for (int i = 0; i < _voices.Length; i++) _voices[i] = gameObject.AddComponent<AudioSource>();
            _loop = gameObject.AddComponent<AudioSource>();
            _loop.loop = true;
            if (glasses && !muted) { _mixer = new GlassesMixer(); _mixer.Scan(); }
            _track = Random.Range(0, Tracks.Length);
            StartTrack();
            Route();
        }

        public bool Has(string name) => _clips.ContainsKey(name);

        private bool UsesGlasses => _mixer != null && _mixer.Count > 0;

        private void Route() => AudioListener.volume = Muted || UsesGlasses ? 0f : 1f;

        private float[] Data(AudioClip clip)
        {
            if (_data.TryGetValue(clip, out var d)) return d;
            var raw = new float[clip.samples * clip.channels];
            clip.GetData(raw, 0);
            // Der Brillenmischer erwartet Mono mit 44,1 kHz.
            int frames = (int)((long)clip.samples * GlassesMixer.Rate / clip.frequency);
            d = new float[frames];
            for (int i = 0; i < frames; i++)
            {
                int s = (int)((long)i * clip.frequency / GlassesMixer.Rate) * clip.channels;
                d[i] = clip.channels == 2 ? (raw[s] + raw[s + 1]) * 0.5f : raw[s];
            }
            return _data[clip] = d;
        }

        public void Play(string name, float volume = 1f, float pitch = 1f)
        {
            if (!_clips.TryGetValue(name, out var clip)) { Missing.Add(name); return; }
            Played.Add(name);
            if (Muted) return;
            if (UsesGlasses) { _mixer.Play(Data(clip), volume); return; }
            var source = _voices[_next = (_next + 1) % _voices.Length];
            source.clip = clip;
            source.volume = Mathf.Clamp01(volume);
            source.pitch = pitch;
            source.Play();
        }

        public void After(float seconds, string name, float volume = 1f) => _later.Add((Time.unscaledTime + seconds, name, volume));

        private void StartTrack()
        {
            _played = 0;
            _fade = 0;
            if (Muted || !_clips.TryGetValue(Tracks[_track], out var clip)) return;
            _loop.clip = clip;
            _loop.volume = 0;
            _loop.Play();
        }

        private void Update()
        {
            for (int i = _later.Count - 1; i >= 0; i--)
                if (Time.unscaledTime >= _later[i].at)
                {
                    var (_, name, volume) = _later[i];
                    _later.RemoveAt(i);
                    Play(name, volume);
                }
            // Die Stücke wechseln sich ab.
            if (_clips.TryGetValue(Tracks[_track], out var track))
            {
                _played += Time.unscaledDeltaTime;
                if (_played >= track.length)
                {
                    _track = (_track + 1) % Tracks.Length;
                    StartTrack();
                }
                else
                {
                    _fade = Mathf.MoveTowards(_fade, 1f, Time.unscaledDeltaTime * 0.7f);
                    _loop.volume = _fade * _music;
                    if (_mixer != null && !Muted) _mixer.Loop(0, Data(track), _fade * _music);
                }
            }
            if (_mixer != null && (_scan -= Time.unscaledDeltaTime) <= 0f) { _scan = 3f; _mixer.Scan(); }
            Route();
        }

        private void OnDestroy() => _mixer?.Dispose();
    }
}
