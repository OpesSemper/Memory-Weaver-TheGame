using System;
using System.Collections.Generic;
using UnityEngine;

namespace MemoryWeaver.Game
{
    public enum Bus { Music, Sfx, Ambience, Voice, Ui }

    /// <summary>
    /// Plays the trial sounds by event name. Files live in Assets/Local/Resources/DemoAudio, outside
    /// the repository; without them the game still runs with the synthesised sounds.
    /// </summary>
    public sealed class AudioDirector : MonoBehaviour
    {
        const int VoiceCount = 20;

        sealed class DuckState
        {
            public float Level = 1, Floor = 1, Hold;
        }

        readonly Dictionary<string, List<AudioClip>> _clips = new();
        readonly Dictionary<string, int> _last = new();
        readonly Dictionary<Bus, float> _volume = new();
        readonly Dictionary<Bus, DuckState> _ducks = new();
        readonly AudioSource[] _pool = new AudioSource[VoiceCount];
        readonly Bus[] _poolBus = new Bus[VoiceCount];
        readonly float[] _poolLevel = new float[VoiceCount];

        AudioSource _explore, _combat, _ambience;
        AudioLowPassFilter _forgetFilter, _ambienceFilter;
        float _combatMix, _combatTarget, _musicOn, _musicTarget, _forget, _forgetTarget, _ambienceLevel = 1;
        int _next;

        public int LoadedClips { get; private set; }

        public void SetVolume(Bus bus, float value) => _volume[bus] = Mathf.Clamp01(value);

        public float Volume(Bus bus) => _volume[bus];

        /// <summary>Lowers a bus quickly, holds, then lets it return.</summary>
        public void Duck(Bus bus, float decibels, float seconds)
        {
            var duck = _ducks[bus];
            duck.Floor = Mathf.Min(duck.Hold > 0 ? duck.Floor : 1, Mathf.Pow(10, decibels / 20));
            duck.Hold = Mathf.Max(duck.Hold, seconds);
        }

        public void SetMusic(bool playing, bool combat)
        {
            _musicTarget = playing ? 1 : 0;
            _combatTarget = combat ? 1 : 0;
        }

        public void SetNight(bool night)
        {
            // The trial loop is daytime birdsong, so at night only its wind is left through.
            _ambienceFilter.cutoffFrequency = night ? 700 : 22000;
            _ambienceLevel = night ? 0.8f : 1f;
        }

        /// <summary>0 is normal hearing, 1 is almost gone. Follows how forgotten the player is.</summary>
        public void SetForgetting(float amount) => _forgetTarget = amount;

        public void Play(string name, Bus bus, float level = 1, float pitchRange = 0) => Play(name, bus, null, level, pitchRange);

        public void Play(string name, Bus bus, Vector3? at, float level = 1, float pitchRange = 0)
        {
            var clip = Pick(name);
            if (!clip) return;
            int slot = FreeSlot();
            var source = _pool[slot];
            source.clip = clip;
            source.pitch = 1 + UnityEngine.Random.Range(-pitchRange, pitchRange);
            source.spatialBlend = at.HasValue ? 1 : 0;
            source.transform.position = at ?? Vector3.zero;
            _poolBus[slot] = bus;
            _poolLevel[slot] = level;
            source.volume = level * Gain(bus);
            source.Play();
        }

        /// <summary>A run without a window is a check, and it stays silent.</summary>
        public static float Loudness => Application.isBatchMode ? 0 : 1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hush() => AudioListener.volume = Loudness;

        public void Initialise(AudioListener listener)
        {
            _forgetFilter = listener.gameObject.AddComponent<AudioLowPassFilter>();
            _forgetFilter.cutoffFrequency = 22000;
        }

        void Awake()
        {
            foreach (Bus bus in Enum.GetValues(typeof(Bus)))
            {
                _volume[bus] = 1;
                _ducks[bus] = new DuckState();
            }
            foreach (var clip in Resources.LoadAll<AudioClip>("DemoAudio"))
            {
                Add(clip.name.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9').TrimEnd('_'), clip);
                LoadedClips++;
            }
            Add("syn_bell", SynthClips.Bell());
            Add("syn_line_cut", SynthClips.LineCut());
            Add("syn_shatter", SynthClips.Shatter());
            Add("syn_fading", SynthClips.Fading());
            Add("syn_heartbeat", SynthClips.Heartbeat());
            Add("syn_rope", SynthClips.Rope());
            Add("syn_evade", SynthClips.Evade());
            Add("syn_parry", SynthClips.Parry());
            Add("syn_glint", SynthClips.Glint());
            for (int i = 0; i < 4; i++) Add("syn_foot_wood", SynthClips.WoodStep(i));
            for (int tier = 1; tier <= 3; tier++) Add("syn_combo_" + tier, SynthClips.ComboUp(tier));

            for (int i = 0; i < VoiceCount; i++)
            {
                _pool[i] = NewSource($"Voice {i}");
                _pool[i].minDistance = 3;
                _pool[i].maxDistance = 40;
                _pool[i].dopplerLevel = 0;
            }
            _explore = Loop("mus_rainhollow_explore_loop");
            _combat = Loop("mus_rainhollow_combat_loop");
            _ambience = Loop("amb_rainhollow_forest_loop");
            _ambienceFilter = _ambience.gameObject.AddComponent<AudioLowPassFilter>();
            _ambienceFilter.cutoffFrequency = 22000;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            foreach (var duck in _ducks.Values)
            {
                duck.Hold -= dt;
                float target = duck.Hold > 0 ? duck.Floor : 1;
                duck.Level = Mathf.MoveTowards(duck.Level, target, dt * (target < duck.Level ? 9f : 1.6f));
            }
            _combatMix = Mathf.MoveTowards(_combatMix, _combatTarget, dt);
            _musicOn = Mathf.MoveTowards(_musicOn, _musicTarget, dt * 0.7f);
            _forget = Mathf.MoveTowards(_forget, _forgetTarget, dt * 0.9f);
            if (_forgetFilter) _forgetFilter.cutoffFrequency = Mathf.Lerp(22000, 420, Mathf.Pow(_forget, 0.35f));
            AudioListener.volume = Loudness * Mathf.Lerp(1, 0.45f, _forget);

            // Equal-power crossfade, so the change has no dip.
            _explore.volume = Mathf.Cos(_combatMix * Mathf.PI / 2) * _musicOn * Gain(Bus.Music);
            _combat.volume = Mathf.Sin(_combatMix * Mathf.PI / 2) * _musicOn * Gain(Bus.Music);
            _ambience.volume = _ambienceLevel * Gain(Bus.Ambience);
            for (int i = 0; i < VoiceCount; i++)
                if (_pool[i].isPlaying) _pool[i].volume = _poolLevel[i] * Gain(_poolBus[i]);
        }

        float Gain(Bus bus) => _volume[bus] * _volume[bus] * _ducks[bus].Level;

        void Add(string key, AudioClip clip)
        {
            if (!_clips.TryGetValue(key, out var list)) _clips[key] = list = new List<AudioClip>();
            list.Add(clip);
        }

        AudioClip Pick(string key)
        {
            if (!_clips.TryGetValue(key, out var list)) return null;
            int index = UnityEngine.Random.Range(0, list.Count);
            if (list.Count > 1 && _last.TryGetValue(key, out int last) && index == last) index = (index + 1) % list.Count;
            _last[key] = index;
            return list[index];
        }

        int FreeSlot()
        {
            for (int i = 0; i < VoiceCount; i++)
            {
                _next = (_next + 1) % VoiceCount;
                if (!_pool[_next].isPlaying) return _next;
            }
            return _next = (_next + 1) % VoiceCount;
        }

        AudioSource Loop(string key)
        {
            var source = NewSource(key);
            source.loop = true;
            source.volume = 0;
            source.clip = Pick(key);
            if (source.clip) source.Play();
            return source;
        }

        AudioSource NewSource(string label)
        {
            var child = new GameObject(label);
            child.transform.SetParent(transform, false);
            var source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;
            return source;
        }
    }
}
