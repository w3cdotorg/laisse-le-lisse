using System.Collections.Generic;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>The hand's sounds from recordings (plan 17, Task 7), in front of <see cref="StrokeSound"/>: one-shots on eight
    /// voices, a stroke loop, a rattle of clicks. Each category with no clip falls back to the synth. Setup lives in
    /// <see cref="Ensure"/>: EditMode tests call it themselves (no Awake there).</summary>
    public sealed class HandSounds : MonoBehaviour
    {
        public const int Voices = 8;
        /// <summary>By ear, 2026-11-16 (the sea was a little too loud against the hand): the hand up about 4 dB (0.5 to 0.8)
        /// except the creak, which was heard well as it was and keeps 0.5 under its own constant.</summary>
        public const float OneShotGain = 0.8f, StrokeGain = 0.8f, CreakGain = 0.5f;
        const float RattleDb = -3f, PlopDb = 3f;
        const float StrokeSpeedPerSecond = 4f;

        public SoundBank Bank;
        public StrokeSound Synth;
        public Beach Beach;

        /// <summary>One-shots started on a voice since Ensure(), whether or not the source can play.</summary>
        public int Played { get; private set; }
        /// <summary>Rattle clicks not fired yet.</summary>
        public int PendingClicks => _pending.Count;
        /// <summary>The clip of the voice that started last.</summary>
        public AudioClip LastClip { get; private set; }
        /// <summary>The index of the voice that started last.</summary>
        public int LastVoice { get; private set; }
        public AudioSource StrokeSource { get; private set; }
        public AudioSource[] VoiceSources => _voices;

        AudioSource[] _voices;
        AudioLowPassFilter[] _filters;
        AudioLowPassFilter _strokeFilter;
        int[] _startedAt;
        float[] _busyUntil;
        float _clock;
        int _startCounter;
        readonly List<float> _pending = new List<float>();
        readonly System.Random _rng = new System.Random();
        AudioClip _lastClick, _lastThud, _lastCreak, _lastSkip, _lastPlop;
        float _target, _speed, _smoothness;
        FoundKind _kind = FoundKind.Pebble;

        /// <summary>Finds the child by name (a saved scene already has it) and adds only what is missing.</summary>
        static AudioSource FindOrMake(Transform parent, string name, bool loop, out AudioLowPassFilter filter)
        {
            var child = parent.Find(name);
            GameObject go;
            if (child != null) go = child.gameObject;
            else { go = new GameObject(name); go.transform.SetParent(parent, false); }
            var s = go.GetComponent<AudioSource>();
            if (s == null) { s = go.AddComponent<AudioSource>(); s.volume = 0f; }   // born silent: a source that plays at Unity's default 1.0 for a buffer is heard
            s.loop = loop; s.spatialBlend = 0f; s.playOnAwake = false;
            filter = go.GetComponent<AudioLowPassFilter>();
            if (filter == null) { filter = go.AddComponent<AudioLowPassFilter>(); filter.cutoffFrequency = 22000f; }
            return s;
        }

        /// <summary>Idempotent: finds or makes the children once.</summary>
        public void Ensure()
        {
            if (_voices != null && StrokeSource != null) return;
            if (_voices == null)
            {
                _voices = new AudioSource[Voices];
                _filters = new AudioLowPassFilter[Voices];
                _startedAt = new int[Voices];
                _busyUntil = new float[Voices];
                for (int i = 0; i < Voices; i++) _voices[i] = FindOrMake(transform, "Voice" + i, false, out _filters[i]);
            }
            if (StrokeSource == null) StrokeSource = FindOrMake(transform, "Stroke", true, out _strokeFilter);
        }

        void Awake()
        {
            Ensure();
            AudioSettings.OnAudioConfigurationChanged += OnAudioReset;
        }

        void OnDestroy() { AudioSettings.OnAudioConfigurationChanged -= OnAudioReset; }

        void OnAudioReset(bool deviceWasChanged) { Restart(); }

        AudioClip Rub => Bank != null ? Bank.Rub : null;
        static bool Has(AudioClip[] clips)
        {
            if (clips == null) return false;
            foreach (var c in clips) if (c != null) return true;
            return false;
        }
        bool HasClicks => Bank != null && Has(Bank.Clicks);
        bool HasThuds => Bank != null && Has(Bank.Thuds);
        bool HasCreaks => Bank != null && Has(Bank.Creaks);
        bool HasSkips => Bank != null && Has(Bank.Skips);
        bool HasPlops => Bank != null && Has(Bank.Plops);

        readonly List<AudioClip> _scratch = new List<AudioClip>();

        /// <summary>A non-null clip of the set, never the previous one when two or more exist.</summary>
        AudioClip Pick(AudioClip[] clips, ref AudioClip last)
        {
            _scratch.Clear();
            foreach (var c in clips) if (c != null) _scratch.Add(c);
            int v = HandVoice.PickVariant(_scratch.Count, _scratch.IndexOf(last), _rng);
            last = v < 0 ? null : _scratch[v];
            return last;
        }

        void ApplyStrokeClip()
        {
            var rub = Rub;
            if (StrokeSource.clip == rub) return;
            StrokeSource.Stop();
            StrokeSource.clip = rub;
            StrokeSource.loop = true;
            ApplyStroke();   // the level first: the loop must not start at whatever the source held
            if (rub != null && Application.isPlaying) StrokeSource.Play();
        }

        public void SetStroke(float speed01, float smoothness01 = 0f, FoundKind kind = FoundKind.Pebble)
        {
            Ensure();
            _target = Mathf.Clamp01(speed01);
            _smoothness = Mathf.Clamp01(smoothness01);
            _kind = kind;
            ApplyStrokeClip();
            if (Synth != null) Synth.SetStroke(Rub == null ? _target : 0f);
        }

        void ApplyStroke()
        {
            if (Rub == null)
            {
                StrokeSource.volume = 0f;
                return;
            }
            var (gain, pitch, cutoff) = HandVoice.Stroke(_speed, _smoothness, _kind);
            StrokeSource.volume = StrokeGain * gain;
            StrokeSource.pitch = pitch;
            _strokeFilter.cutoffFrequency = cutoff;
        }

        public void Creak()
        {
            Ensure();
            if (!HasCreaks) { if (Synth != null) Synth.Creak(); return; }
            Fire(Pick(Bank.Creaks, ref _lastCreak), 0f, 1f, 22000f, CreakGain);
        }

        /// <summary>A kept thing put back into the open bag settles on the lining: a muffled thud (or click), no leather.
        /// With neither in the bank it is silent: the synth's click is a shingle click.</summary>
        public void Settle(FoundKind kind = FoundKind.Pebble)
        {
            Ensure();
            var t = HandVoice.SettleFor(kind, HasThuds);
            if (t.Set == TouchSet.Thud) Fire(Pick(Bank.Thuds, ref _lastThud), t.GainDb, t.Pitch, t.CutoffHz);
            else if (HasClicks) FireClick(t);
        }

        public void Click(FoundKind kind = FoundKind.Pebble)
        {
            Ensure();
            var t = HandVoice.TouchFor(kind, Beach, HasThuds);
            if (t.Set == TouchSet.Thud)
            {
                Fire(Pick(Bank.Thuds, ref _lastThud), t.GainDb, t.Pitch, t.CutoffHz);
            }
            else if (HasClicks) FireClick(t);
            else if (Synth != null) Synth.Click();
        }

        /// <summary>The knock of a falling stone (plan 22): true when a sound was fired.</summary>
        public bool Knock(FoundKind kind, float speed, bool onStone)
        {
            Ensure();
            if (!HandVoice.KnockFor(kind, Beach, HasThuds, speed, onStone, out var t)) return false;
            int before = Played;
            if (t.Set == TouchSet.Thud) Fire(Pick(Bank.Thuds, ref _lastThud), t.GainDb, t.Pitch, t.CutoffHz);
            else if (HasClicks) FireClick(t);
            else if (Synth != null) { Synth.Click(); return true; }
            return Played > before;
        }

        /// <summary>
        /// A thrown stone touched the sea (plan 18): a recorded tick at <see cref="HandVoice.SkipPitch"/> EXACTLY (no random pitch:
        /// the rise is the tune), quieter and duller by <paramref name="distance"/> from the camera. The level keeps the
        /// one-shots' small random spread (up to 2 dB: the same tick twice should not be the same). No tick recorded: the synth's click.
        /// </summary>
        public void Skip(int index, float distance)
        {
            Ensure();
            if (!HasSkips) { if (Synth != null) Synth.Click(); return; }
            var (db, cutoff) = HandVoice.AtDistance(distance);
            Fire(Pick(Bank.Skips, ref _lastSkip), db, HandVoice.SkipPitch(index), cutoff, exactPitch: true);
        }

        /// <summary>A thrown stone sank (plan 18): a plop, as far and as dull as a skip there, 3 dB under it. No plop recorded: nothing.</summary>
        public void Plop(float distance)
        {
            Ensure();
            if (!HasPlops) return;
            var (db, cutoff) = HandVoice.AtDistance(distance);
            Fire(Pick(Bank.Plops, ref _lastPlop), db - PlopDb, 1f, cutoff);
        }

        /// <summary>A hermit crab's quick withdrawal (plan 23): a click, quiet and high. Nothing when there is no click clip.</summary>
        public void Twitch()
        {
            Ensure();
            if (!HasClicks) return;
            Fire(Pick(Bank.Clicks, ref _lastClick), -16f, 1.6f, 6000f);
        }

        void FireClick(Touch t)
        {
            Fire(Pick(Bank.Clicks, ref _lastClick), t.GainDb, t.Pitch, t.CutoffHz);
        }

        public void Rattle(int count)
        {
            Ensure();
            if (count <= 0) return;
            if (!HasClicks) { if (Synth != null) Synth.Rattle(count); return; }
            int room = HandVoice.RattleMaxClicks - _pending.Count;
            if (room <= 0) return;
            foreach (float t in HandVoice.RattleTimes(Mathf.Min(count, room), _rng)) _pending.Add(t);
        }

        /// <summary>The first voice not busy by the component's own clock, else the one started longest ago.</summary>
        int PickVoice()
        {
            int oldest = 0;
            for (int i = 0; i < Voices; i++)
            {
                if (_busyUntil[i] <= _clock) return i;
                if (_startedAt[i] < _startedAt[oldest]) oldest = i;
            }
            return oldest;
        }

        void Fire(AudioClip clip, float gainDb, float pitch, float cutoffHz, float gain = OneShotGain, bool exactPitch = false)
        {
            if (clip == null) return;
            int i = PickVoice();
            var v = _voices[i];
            v.Stop();
            v.clip = clip;
            v.loop = false;
            v.pitch = exactPitch ? pitch : pitch * Mathf.Lerp(0.94f, 1.06f, (float)_rng.NextDouble());
            v.volume = gain * AmbientMix.Linear(gainDb - 2f * (float)_rng.NextDouble());
            _filters[i].cutoffFrequency = cutoffHz;
            _startedAt[i] = ++_startCounter;
            _busyUntil[i] = _clock + clip.length / Mathf.Max(0.01f, v.pitch);
            LastClip = clip;
            LastVoice = i;
            Played++;
            if (Application.isPlaying) v.Play();
        }

        public void Tick(float dt)
        {
            Ensure();
            _clock += dt;
            _speed = Mathf.MoveTowards(_speed, _target, StrokeSpeedPerSecond * dt);
            ApplyStrokeClip();
            ApplyStroke();
            if (Application.isPlaying && StrokeSource.clip != null && !StrokeSource.isPlaying) StrokeSource.Play();
            if (_pending.Count == 0) return;
            var rattle = HandVoice.TouchFor(FoundKind.Pebble, Beach.GreveDuSoir, false);
            rattle = new Touch(rattle.Set, rattle.GainDb + RattleDb, rattle.Pitch, rattle.CutoffHz);
            for (int i = _pending.Count - 1; i >= 0; i--) _pending[i] -= dt;
            for (int i = 0; i < _pending.Count;)
            {
                if (_pending[i] <= 0f && HasClicks) { _pending.RemoveAt(i); FireClick(rattle); }
                else if (_pending[i] <= 0f) _pending.RemoveAt(i);
                else i++;
            }
        }

        void Update() { Tick(Time.deltaTime); }

        /// <summary>After an audio reset (headphones plugged in): Unity has stopped every source; the stroke loop plays again.</summary>
        public void Restart()
        {
            Ensure();
            ApplyStrokeClip();
            ApplyStroke();
            if (StrokeSource.clip != null && Application.isPlaying) StrokeSource.Play();
            if (Synth != null) Synth.Restart();   // its looping source carries OnAudioFilterRead, and it too was stopped
        }
    }
}
