using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>The game's recorded clips, held in one asset (plan 17). Any slot may be empty: the code falls back to the
    /// synthesised sound for what is missing.</summary>
    public sealed class SoundBank : ScriptableObject
    {
        [System.Serializable] public struct Sea { public AudioClip[] Waves; public AudioClip Far; }

        /// <summary>Indexed by (int)Beach.</summary>
        public Sea[] Seas = new Sea[4];
        public AudioClip Wind, Rub;
        public AudioClip[] Gulls = new AudioClip[0], Clicks = new AudioClip[0], Thuds = new AudioClip[0], Creaks = new AudioClip[0];
        /// <summary>Optional, like the thuds: the ticks of a thrown stone's bounces and the plops where it sinks (plan 18).</summary>
        public AudioClip[] Skips = new AudioClip[0], Plops = new AudioClip[0];
        /// <summary>Optional: the sanderlings' single calls and their flush when they take wing (plan 23b). Not in <see cref="Missing"/>.</summary>
        public AudioClip[] SanderlingCalls = new AudioClip[0], SanderlingFlush = new AudioClip[0];

        public const int WavesWanted = 6, GullsWanted = 4, ClicksWanted = 4, CreaksWanted = 3;
        const int Beaches = 4;

        /// <summary>What the bank lacks, in words ("Seas[0].Waves (2 of 6)", "Rub"): empty slots, null clips not counted; thuds, skips and plops are optional.
        /// Here, not in the Editor-only builder, so that the player (the smoke test) can say it too.</summary>
        public string[] Missing()
        {
            var list = new System.Collections.Generic.List<string>();
            for (int i = 0; i < Beaches; i++)
            {
                var sea = Seas != null && i < Seas.Length ? Seas[i] : default;
                int n = Count(sea.Waves);
                if (n < WavesWanted) list.Add("Seas[" + i + "].Waves (" + n + " of " + WavesWanted + ")");
                if (sea.Far == null) list.Add("Seas[" + i + "].Far");
            }
            if (Wind == null) list.Add("Wind");
            if (Rub == null) list.Add("Rub");
            Short(list, "Gulls", Gulls, GullsWanted);
            Short(list, "Clicks", Clicks, ClicksWanted);
            Short(list, "Creaks", Creaks, CreaksWanted);
            return list.ToArray();
        }

        static int Count(AudioClip[] a)
        {
            int n = 0;
            if (a != null) foreach (var c in a) if (c != null) n++;
            return n;
        }

        static void Short(System.Collections.Generic.List<string> list, string name, AudioClip[] a, int wanted)
        {
            int n = Count(a);
            if (n < wanted) list.Add(name + " (" + n + " of " + wanted + ")");
        }

        /// <summary>An empty sea when the array is short or the bank was just created; <c>Waves</c> is never null.</summary>
        public Sea For(Beach beach)
        {
            int i = (int)beach;
            var sea = Seas != null && i >= 0 && i < Seas.Length ? Seas[i] : default;
            if (sea.Waves == null) sea.Waves = System.Array.Empty<AudioClip>();
            return sea;
        }
    }
}
