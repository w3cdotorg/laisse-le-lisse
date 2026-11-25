using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>The beach's bed: single recorded waves fired once per cycle of the visible surge so that each peaks half a
    /// second before the water is at its top, a far sea with its own rhythm, a wind, and gulls on the cove, each layer with a
    /// slow wander of its own (plan 17, Task 5 and Amendment A). With no wave recorded, the brown-noise fallback plays on the
    /// first wave voice. Setup lives in <see cref="Ensure"/>: EditMode tests call it themselves (no Awake there); nothing is
    /// started outside play mode.</summary>
    public sealed class AmbientBed : MonoBehaviour
    {
        public const int GullVoices = 2, WaveVoices = 2;
        /// <summary>The first gull of a beach comes no sooner than this after SetBeach.</summary>
        const float FirstGullMinSeconds = 12f;
        const float FadeInSeconds = 0.3f, FadeInThreshold = 0.05f;
        const int FallbackRate = 44100;
        const int FallbackSamples = 10 * FallbackRate;

        public SoundBank Bank;
        /// <summary>Two voices, no loop: waves alternate on them (wave index and 1). Voice 0 loops the brown noise as fallback.</summary>
        public AudioSource[] Waves;
        public AudioSource Far, Wind;

        /// <summary>The master, 0..1. Starts at 0: nothing is heard before the dresser speaks.</summary>
        public float Volume { get; private set; }
        public Beach Beach { get; private set; }
        /// <summary>True when this beach has a wave clip. False: the brown-noise fallback plays, Far and Wind are silent.</summary>
        public bool Recorded { get; private set; }
        public float NextGullIn { get; private set; } = float.PositiveInfinity;
        public int GullsPlayed { get; private set; }
        public int WavesPlayed { get; private set; }
        /// <summary>Calls of <see cref="Restart"/>: an audio reset (the sound device changed) made visible.</summary>
        public int Restarts { get; private set; }
        /// <summary>How far into its clip the last wave was started (0 when on time).</summary>
        public float LastWaveOffset { get; private set; }
        public int LastWaveVoice { get; private set; } = -1;
        public AudioClip LastWaveClip { get; private set; }
        /// <summary>The brown-noise clip, made once per component and destroyed with it (null until a beach needs it).</summary>
        public AudioClip FallbackClip { get; private set; }

        readonly System.Collections.Generic.List<AudioClip> _candidates = new System.Collections.Generic.List<AudioClip>();
        AudioSource[] _gullVoices;
        AudioLowPassFilter[] _gullFilters;
        readonly float[] _gullGain = new float[GullVoices];
        readonly float[] _waveGain = new float[WaveVoices];
        readonly float[] _fade = { 1f, 1f };
        int _nextVoice;
        int _lastIndex = int.MinValue;
        SlowWander[] _wanders = new SlowWander[3];
        System.Random _rng = new System.Random();
        EventSchedule _schedule;
        EventSchedule.Shot _shot;
        AmbientRecipe _recipe = AmbientRecipes.For(Beach.GreveDuSoir);
        float _time;
        bool _hasBeach;

        AudioSource Layer(string name, bool loop)
        {
            var t = transform.Find(name);
            GameObject go;
            if (t != null) go = t.gameObject;
            else
            {
                go = new GameObject(name);
                go.transform.SetParent(transform, false);
            }
            var s = go.GetComponent<AudioSource>();
            if (s == null) s = go.AddComponent<AudioSource>();
            s.loop = loop; s.spatialBlend = 0f; s.playOnAwake = false;
            if (t == null) s.volume = 0f;   // born silent: a source that plays at its default 1.0 for a buffer is heard
            return s;
        }

        /// <summary>Idempotent: finds its children by name, makes what is missing.</summary>
        public void Ensure()
        {
            if (Waves == null || Waves.Length != WaveVoices || Waves[0] == null || Waves[1] == null)
                Waves = new[] { Layer("Wave0", false), Layer("Wave1", false) };
            if (Far == null) Far = Layer("Far", true);
            if (Wind == null) Wind = Layer("Wind", true);
            if (_gullVoices == null) { _gullVoices = new AudioSource[GullVoices]; _gullFilters = new AudioLowPassFilter[GullVoices]; }
            for (int i = 0; i < GullVoices; i++)
            {
                if (_gullVoices[i] != null && _gullFilters[i] != null) continue;
                var s = _gullVoices[i] != null ? _gullVoices[i] : Layer("Gull" + i, false);
                _gullVoices[i] = s;
                _gullFilters[i] = s.GetComponent<AudioLowPassFilter>();
                if (_gullFilters[i] == null) _gullFilters[i] = s.gameObject.AddComponent<AudioLowPassFilter>();
            }
        }

        void Awake()
        {
            Ensure();
            AudioSettings.OnAudioConfigurationChanged += OnAudioReset;
            if (!_hasBeach) SetBeach(Beach, System.Environment.TickCount);
        }

        void OnDestroy()
        {
            AudioSettings.OnAudioConfigurationChanged -= OnAudioReset;
            ReleaseFallback();
        }

        void OnAudioReset(bool deviceWasChanged) { Restart(); }

        internal void ReleaseFallback()
        {
            if (FallbackClip == null) return;
            if (Application.isPlaying) Destroy(FallbackClip); else DestroyImmediate(FallbackClip);
            FallbackClip = null;
        }

        AudioClip Fallback()
        {
            if (FallbackClip == null)
            {
                FallbackClip = AudioClip.Create("BrownNoise", FallbackSamples, 1, FallbackRate, false);
                FallbackClip.SetData(BrownNoise.Generate(FallbackSamples, 1), 0);
            }
            return FallbackClip;
        }

        /// <summary>The level of a wave voice: master x the wave's gain x its fade-in, never above 1.</summary>
        internal static float WaveVolume(float master, float gain, float fade)
        {
            return Mathf.Clamp01(master * gain * fade);
        }

        /// <summary>Fills <see cref="_candidates"/> with the beach's distinct non-null wave clips; returns how many.</summary>
        int Candidates()
        {
            _candidates.Clear();
            if (Bank == null) return 0;
            foreach (var c in Bank.For(Beach).Waves)
                if (c != null && !_candidates.Contains(c)) _candidates.Add(c);
            return _candidates.Count;
        }

        int WaveCount() { return Candidates(); }

        AudioClip FarClip() { return Recorded && Bank != null && !float.IsNegativeInfinity(_recipe.FarDb) ? Bank.For(Beach).Far : null; }
        AudioClip WindClip() { return Recorded && Bank != null && !float.IsNegativeInfinity(_recipe.WindDb) ? Bank.Wind : null; }

        float FarVolume(float time)
        {
            return Far.clip != null ? Mathf.Clamp01(Volume * AmbientMix.LayerGain(_recipe.FarDb, _recipe.WanderDb, _wanders[1].At(time))) : 0f;
        }

        float WindVolume(float time)
        {
            return Wind.clip != null ? Mathf.Clamp01(Volume * AmbientMix.LayerGain(_recipe.WindDb, _recipe.WanderDb, _wanders[2].At(time))) : 0f;
        }

        /// <summary>Loads a looping layer. Its level is written before Play(): a buffer at the old or default level is heard.</summary>
        void StartLoop(AudioSource source, AudioClip clip, float volume)
        {
            source.Stop();
            source.clip = clip;
            source.loop = true;
            source.volume = clip == null ? 0f : Mathf.Clamp01(volume);
            if (clip == null || !Application.isPlaying) return;
            source.time = (float)_rng.NextDouble() * Mathf.Max(0f, clip.length - 0.01f);
            source.Play();
        }

        void StopWaves()
        {
            for (int i = 0; i < Waves.Length; i++)
            {
                Waves[i].Stop(); Waves[i].clip = null; Waves[i].loop = false;
                _waveGain[i] = 0f; _fade[i] = 1f;
            }
        }

        void StopGulls()
        {
            for (int i = 0; i < _gullVoices.Length; i++) { _gullVoices[i].Stop(); _gullVoices[i].clip = null; }
        }

        public void SetBeach(Beach beach, int seed)
        {
            Ensure();
            _hasBeach = true;
            Beach = beach;
            _recipe = AmbientRecipes.For(beach);
            Recorded = WaveCount() > 0;
            _rng = new System.Random(seed);
            for (int i = 0; i < _wanders.Length; i++) _wanders[i] = new SlowWander(seed, i);

            StopWaves();
            _lastIndex = int.MinValue;
            LastWaveClip = null;
            if (!Recorded) StartLoop(Waves[0], Fallback(), Volume * AmbientRecipes.FallbackGain(Beach));
            Far.clip = FarClip(); Wind.clip = WindClip();
            StartLoop(Far, Far.clip, FarVolume(_time));
            StartLoop(Wind, Wind.clip, WindVolume(_time));

            StopGulls();
            _schedule = null;
            NextGullIn = float.PositiveInfinity;
            if (_recipe.HasGulls && Bank != null && Bank.Gulls != null && Bank.Gulls.Length > 0)
            {
                _schedule = new EventSchedule(seed * 7 + 3);
                DrawGull(FirstGullMinSeconds);
            }
            ApplyGains(_time);
        }

        void DrawGull(float atLeast)
        {
            _shot = _schedule.Next(_recipe.GullMinSeconds, _recipe.GullMaxSeconds, Bank.Gulls.Length);
            NextGullIn = Mathf.Max(atLeast, _shot.Delay);
        }

        public void SetVolume(float v)
        {
            Volume = Mathf.Clamp01(v);
            ApplyGains(_time);
        }

        void ApplyGains(float time)
        {
            if (Waves == null || _gullVoices == null) return;
            if (Recorded)
            {
                for (int i = 0; i < Waves.Length; i++)
                    Waves[i].volume = WaveVolume(Volume, _waveGain[i], _fade[i]);
                Far.volume = FarVolume(time);
                Wind.volume = WindVolume(time);
            }
            else
            {
                Waves[0].volume = Mathf.Clamp01(Volume * AmbientRecipes.FallbackGain(Beach));
                Waves[1].volume = 0f;
                Far.volume = 0f;
                Wind.volume = 0f;
            }
            for (int i = 0; i < _gullVoices.Length; i++) _gullVoices[i].volume = Mathf.Clamp01(Volume * _gullGain[i]);
        }

        public void Tick(float time, float dt)
        {
            _time = time;
            for (int i = 0; i < _fade.Length; i++)
                if (_fade[i] < 1f) _fade[i] = Mathf.Min(1f, _fade[i] + dt / FadeInSeconds);
            if (Recorded) FireWaveIfDue(time);
            ApplyGains(time);
            if (Application.isPlaying)
                for (int i = 0; i < _gullVoices.Length; i++)
                    if (_gullVoices[i].clip != null && !_gullVoices[i].isPlaying) _gullVoices[i].clip = null;
            if (_schedule == null) return;
            if (Bank == null || Bank.Gulls == null || Bank.Gulls.Length == 0)   // the bank went away: no gull, no exception
            {
                _schedule = null;
                NextGullIn = float.PositiveInfinity;
                return;
            }
            NextGullIn -= dt;
            if (NextGullIn > 0f) return;
            FireGull();
            DrawGull(0f);
        }

        void FireWaveIfDue(float time)
        {
            int index = AmbientMix.WaveIndexAt(time);
            if (index == _lastIndex) return;
            _lastIndex = index;
            int count = Candidates();
            if (count == 0) return;
            float offset = Mathf.Max(0f, time - AmbientMix.WaveStart(index));
            // never the previous wave's clip when there is a choice
            if (count > 1) _candidates.Remove(LastWaveClip);
            var clip = _candidates[_rng.Next(_candidates.Count)];
            int voice = index & 1;
            float jitter = ((float)_rng.NextDouble() * 2f - 1f) * _recipe.WaveJitterDb;
            var source = Waves[voice];
            source.Stop();
            source.clip = clip;
            source.loop = false;
            _waveGain[voice] = AmbientMix.Linear(_recipe.WaveDb + _recipe.WanderDb * _wanders[0].At(time) + jitter);
            _fade[voice] = offset > FadeInThreshold ? 0f : 1f;
            source.volume = WaveVolume(Volume, _waveGain[voice], _fade[voice]);   // before Play(), never the last wave's level
            if (Application.isPlaying)
            {
                source.time = Mathf.Min(offset, Mathf.Max(0f, clip.length - 0.01f));
                source.Play();
            }
            LastWaveClip = clip;
            LastWaveVoice = voice;
            LastWaveOffset = offset;
            WavesPlayed++;
        }

        void FireGull()
        {
            var clip = Bank != null && Bank.Gulls != null && Bank.Gulls.Length > 0
                ? Bank.Gulls[Mathf.Clamp(_shot.Variant, 0, Bank.Gulls.Length - 1)] : null;
            if (clip == null) return;
            int i = _nextVoice;
            _nextVoice = (_nextVoice + 1) % _gullVoices.Length;
            var voice = _gullVoices[i];
            voice.Stop();
            voice.clip = clip;
            voice.loop = false;
            voice.panStereo = _shot.Pan;
            voice.pitch = _shot.Pitch;
            _gullFilters[i].cutoffFrequency = _shot.CutoffHz;
            _gullGain[i] = AmbientMix.Linear(_recipe.GullDb + _shot.GainDb);
            voice.volume = Mathf.Clamp01(Volume * _gullGain[i]);
            GullsPlayed++;
            if (Application.isPlaying) voice.Play();
        }

        void Update() { Tick(Time.time, Time.deltaTime); }

        /// <summary>After an audio reset (headphones plugged in): Unity has stopped every source, and a generated clip may have
        /// lost its samples. Far, Wind and the fallback come back at new offsets; waves wait for the next cycle.</summary>
        public void Restart()
        {
            Ensure();
            Restarts++;
            if (_hasBeach)
            {
                if (!Recorded)
                {
                    ReleaseFallback();
                    StartLoop(Waves[0], Fallback(), Volume * AmbientRecipes.FallbackGain(Beach));
                }
                Far.clip = FarClip(); Wind.clip = WindClip();
                StartLoop(Far, Far.clip, FarVolume(_time));
                StartLoop(Wind, Wind.clip, WindVolume(_time));
            }
            for (int i = 0; i < Waves.Length; i++)
                if (Recorded) { Waves[i].Stop(); Waves[i].clip = null; _waveGain[i] = 0f; }
            _lastIndex = int.MinValue;
            StopGulls();
            ApplyGains(_time);
        }
    }
}
