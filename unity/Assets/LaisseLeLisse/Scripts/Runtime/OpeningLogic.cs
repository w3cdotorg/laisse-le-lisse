using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// The opening (spec §3.1): a slow fade from black with the ambient rising, and, on first launch
    /// only, the title card fading in once the black is half gone, holding, fading out: three seconds.
    /// Pure; BeachSession drives it and saves the "shown" flag on TitleStarted.
    /// </summary>
    public sealed class OpeningLogic
    {
        public float FadeSeconds = 2.5f, AmbientRampSeconds = 4f, TitleFadeSeconds = 1f, TitleHoldSeconds = 1f;
        public bool ShowTitle;

        public float BlackAlpha { get; private set; } = 1f;
        public float Ambient01 { get; private set; }
        public float TitleAlpha { get; private set; }
        public bool TitleStarted { get; private set; }
        public bool Done { get; private set; }

        float t, titleT = -1f;
        bool started;

        /// <summary>
        /// Advances the opening. The clock starts on the first tick with <paramref name="ready"/> (the first beach is laid):
        /// until then it stays black and silent, however long the bakes take (plan 14).
        /// </summary>
        public void Tick(float dt, bool ready = true)
        {
            TitleStarted = false;
            if (!started && !ready) return;
            started = true;
            t += dt;
            BlackAlpha = 1f - Mathf.Clamp01(t / FadeSeconds);
            Ambient01 = Mathf.Clamp01(t / AmbientRampSeconds);
            bool titleDone = true;
            if (ShowTitle)
            {
                if (titleT < 0f) { if (BlackAlpha < 0.5f) { titleT = 0f; TitleStarted = true; } }
                else titleT += dt;
                if (titleT >= 0f)
                {
                    float total = TitleFadeSeconds * 2f + TitleHoldSeconds;
                    if (titleT < TitleFadeSeconds) TitleAlpha = titleT / TitleFadeSeconds;
                    else if (titleT < TitleFadeSeconds + TitleHoldSeconds) TitleAlpha = 1f;
                    else TitleAlpha = Mathf.Clamp01(1f - (titleT - TitleFadeSeconds - TitleHoldSeconds) / TitleFadeSeconds);
                    titleDone = titleT >= total;
                }
                else titleDone = false;
            }
            Done = t >= FadeSeconds && titleDone;
        }
    }
}
