using System;
using System.Runtime.InteropServices;

namespace LaisseLeLisse
{
    /// <summary>The three patterns AppKit offers (NSHapticFeedbackPattern raw values); no strength control exists.</summary>
    public enum HapticPattern { Generic = 0, Alignment = 1, LevelChange = 2 }

    /// <summary>
    /// What the trackpad answers (plan 24). <see cref="Tap"/> asks the native bundle for one pattern and also tells <see cref="Sink"/>
    /// (tests, and the pad's rumble). A missing bundle (tests, an Intel Editor) is noticed once and the native side stays off; Tap never throws.
    /// </summary>
    public static class Haptics
    {
        /// <summary>Whoever wants to hear the taps too; null = native only.</summary>
        public static Action<HapticPattern> Sink;

        /// <summary>The pad's rumble listens here, beside the native tap (a separate hook: tests own <see cref="Sink"/>); true for a grain tap.</summary>
        internal static Action<HapticPattern, bool> Listener;

        static int count;
        static bool nativeOff;

        /// <summary>Taps asked since start, whether or not anything could play them.</summary>
        public static int Count => count;

#if UNITY_EDITOR_OSX || UNITY_STANDALONE_OSX
        [DllImport("LllHaptics")] static extern void lll_haptic_tap(int pattern);
#endif

        public static void Tap(HapticPattern p) => Play(p, false);

        /// <summary>One grain of polishing: the pattern goes from firm to light as the thing smooths (<see cref="PolishGrain.PatternFor"/>).</summary>
        public static void Grain(float smoothness01) => Play(PolishGrain.PatternFor(smoothness01), true);

        static void Play(HapticPattern p, bool grain)
        {
            count++;
            try { Sink?.Invoke(p); } catch (Exception) { }
            try { Listener?.Invoke(p, grain); } catch (Exception) { }
            if (nativeOff) return;
#if UNITY_EDITOR_OSX || UNITY_STANDALONE_OSX
            try { lll_haptic_tap((int)p); }
            catch (DllNotFoundException) { nativeOff = true; }
            catch (EntryPointNotFoundException) { nativeOff = true; }
            catch (Exception) { nativeOff = true; }
#endif
        }
    }
}
