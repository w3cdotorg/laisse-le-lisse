using UnityEngine;
using UnityEngine.UI;

namespace LaisseLeLisse
{
    /// <summary>One soft line, bottom centre, that shows for SkipLine.Seconds and goes (plan 18b). The session says when and what.</summary>
    [DefaultExecutionOrder(11)]   // after the session (order 10), which writes Dim in its Update: the line is dimmed by this frame's overlay and black
    public sealed class SkipReadout : MonoBehaviour
    {
        public Text Label;
        public CanvasGroup Group;
        /// <summary>1 normally; the session writes 1 - the overlay's alpha and the black's each frame.</summary>
        public float Dim = 1f;
        public float Alpha { get; private set; }
        /// <summary>How many times Show was called (the smoke reads it).</summary>
        public int Shown { get; private set; }
        /// <summary>The clock is running and under SkipLine.Seconds.</summary>
        public bool Showing => running && clock < SkipLine.Seconds;

        float clock;
        bool running;

        public void Show(string text)
        {
            if (Label != null) Label.text = text;
            clock = 0f; running = true; Shown++;
        }

        public void Clear()
        {
            running = false; clock = 0f; Alpha = 0f;
            if (Group != null) Group.alpha = 0f;
        }

        public void Tick(float dt)
        {
            if (running)
            {
                clock += Mathf.Max(dt, 0f);
                if (clock >= SkipLine.Seconds) running = false;   // gone: the clock stops, a new Show starts it again
            }
            Alpha = running ? SkipLine.AlphaAt(clock) * Mathf.Clamp01(Dim) : 0f;
            if (Group != null) Group.alpha = Alpha;
        }

        void Update() => Tick(Time.deltaTime);
    }
}
