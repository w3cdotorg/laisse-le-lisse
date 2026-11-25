using UnityEngine;
using UnityEngine.InputSystem;

namespace LaisseLeLisse
{
    /// <summary>
    /// Diagnostic for the lick pull (plan 6c, 2026-11-06): D shows or hides how far the current press has pulled down,
    /// the largest pull of the press, the lick threshold, the window size in pixels and whether mouse deltas share the
    /// position's unit (measured while the cursor is free). Up and down arrows move the threshold by 20 while shown,
    /// so that the distance that feels right. Hidden by default; the probe runs all the time (two reads and a few adds per frame).
    /// </summary>
    public sealed class PullReadout : MonoBehaviour
    {
        public HoldGestures Gestures;
        public BeachDresser Dresser;   // null is fine: no evening or night line, no evening or night keys
        public BeachSession Session;   // null is fine: C looks for the session in the scene when it is pressed
        public bool Visible;

        public const float Step = 20f, MinThreshold = 40f, MaxThreshold = 600f;

        readonly DeltaScaleProbe probe = new DeltaScaleProbe();
        Vector2 lastPosition;
        bool hasLast;
        GUIStyle style;

        public static float Adjust(float threshold, bool up, bool down)
        {
            if (up) threshold += Step;
            if (down) threshold -= Step;
            return Mathf.Clamp(threshold, MinThreshold, MaxThreshold);
        }

        /// <summary>What an arrow moves the night's clock by (plan 25b): the sky turns 2.5 degrees.</summary>
        public const float NightStepMinutes = 10f;

        public static string Format(float pull, float maxPull, float threshold, GestureLogic.Gesture gesture, bool locked, int width, int height, DeltaScaleProbe probe, float lastReleaseSpeedPx, float flickMinPx, float eveningMinutes = float.NaN, float nightMinutes = float.NaN)
        {
            string evening = float.IsNaN(eveningMinutes) ? "" : "Soir : " + SignedMinutes(eveningMinutes) + " min   (flèches gauche / droite : ±1 min ; G : rayon vert)\n";
            string night = float.IsNaN(nightMinutes) ? "" : "Nuit : " + SignedMinutes(nightMinutes) + " min   (flèches gauche / droite : ±" + (int)NightStepMinutes + " min)\n";
            string ratio = probe.HasData ? probe.Ratio.ToString("F2") : "bouge la souris sans cliquer";
            return "Traction : " + Mathf.RoundToInt(pull) + " px   max de l'appui : " + Mathf.RoundToInt(maxPull) + " px\n"
                 + "Seuil du léchage : " + Mathf.RoundToInt(threshold) + " px   (flèches haut / bas : ±" + (int)Step + ")\n"
                 + "Geste : " + Name(gesture) + "   curseur : " + (locked ? "verrouillé" : "libre") + "\n"
                 + "Fenêtre : " + width + " x " + height + " px   delta / position (curseur libre) : " + ratio + "\n"
                 + "Dernier lâcher : " + Mathf.RoundToInt(lastReleaseSpeedPx) + " px/s   (lancer à partir de " + Mathf.RoundToInt(flickMinPx) + ")\n"
                 + evening + night
                 + "D : masquer";
        }

        // Signed, one decimal, a comma: the same on every machine.
        static string SignedMinutes(float m)
        {
            var text = Mathf.Abs(m).ToString("F1", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');
            return (m < 0f ? "-" : "+") + text;
        }

        static string Name(GestureLogic.Gesture g) => g switch
        {
            GestureLogic.Gesture.Rub => "frottement",
            GestureLogic.Gesture.Polish => "polissage",
            GestureLogic.Gesture.Lick => "léchage",
            _ => "aucun",
        };

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.dKey.wasPressedThisFrame) Visible = !Visible;
            var mouse = Mouse.current;   // the probe runs hidden too, so a figure is ready when D is pressed
            if (mouse != null)
            {
                var pos = mouse.position.ReadValue();
                if (hasLast && Cursor.lockState != CursorLockMode.Locked) probe.Feed(mouse.delta.ReadValue(), pos - lastPosition);
                lastPosition = pos; hasLast = true;
            }
            if (Visible && kb != null && Gestures != null)
                Gestures.LickPullThresholdPx = Adjust(Gestures.LickPullThresholdPx, kb.upArrowKey.wasPressedThisFrame, kb.downArrowKey.wasPressedThisFrame);
            if (Visible && kb != null && kb.cKey.wasPressedThisFrame)   // a cairn on this tide, for a look at one
            {
                if (Session == null) Session = FindFirstObjectByType<BeachSession>();
                Session?.RaiseACairn();
            }
            if (Visible && kb != null && Dresser != null && Dresser.OnEvening)
            {
                if (kb.leftArrowKey.wasPressedThisFrame) Dresser.Evening.Nudge(-1f);
                if (kb.rightArrowKey.wasPressedThisFrame) Dresser.Evening.Nudge(1f);
                if (kb.gKey.wasPressedThisFrame) Dresser.GreenFlashTonight = true;
            }
            if (Visible && kb != null && Dresser != null && Dresser.OnNight)
            {
                if (kb.leftArrowKey.wasPressedThisFrame) Dresser.Night.Nudge(-NightStepMinutes);
                if (kb.rightArrowKey.wasPressedThisFrame) Dresser.Night.Nudge(NightStepMinutes);
            }
        }

        void OnGUI()
        {
            if (!Visible || Gestures == null || Postcard.Capturing) return;   // never in a postcard
            style ??= new GUIStyle(GUI.skin.label) { richText = false, wordWrap = false };
            style.fontSize = Mathf.Max(14, Screen.height / 45);
            style.normal.textColor = Color.white;
            var l = Gestures.Logic;
            string text = Format(l.Pull, l.MaxPull, l.LickPullThresholdPx, l.Current, Cursor.lockState == CursorLockMode.Locked, Screen.width, Screen.height, probe, Gestures.Flick.LastReleaseSpeedPx, Gestures.Flick.MinSpeedPx,
                Dresser != null && Dresser.OnEvening ? Dresser.Evening.Minutes : float.NaN,
                Dresser != null && Dresser.OnNight ? Dresser.Night.Minutes : float.NaN);
            var size = style.CalcSize(new GUIContent(text));
            var rect = new Rect(16f, 16f, size.x + 24f, size.y + 16f);
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(rect.x + 12f, rect.y + 8f, size.x, size.y), text, style);
        }
    }
}
