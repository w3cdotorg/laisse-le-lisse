using UnityEngine;
using UnityEngine.UI;

namespace LaisseLeLisse
{
    /// <summary>Two soft labels, bottom left and bottom right, that fade in after stillness and out on movement (spec §3.5).</summary>
    public sealed class Hints : MonoBehaviour
    {
        public Text Left, Right;
        public CanvasGroup Group;
        public float FadeSeconds = 0.5f;
        float target;

        public void Show(string left, string right)
        {
            if (Left != null) Left.text = left;
            if (Right != null) Right.text = right;
            target = 1f;
        }

        public void Hide() => target = 0f;

        void Update()
        {
            if (Group == null) return;
            Group.alpha = Mathf.MoveTowards(Group.alpha, target, Time.deltaTime / FadeSeconds);
        }
    }

    /// <summary>
    /// A hint that shows after a stillness while it applies (the open bag can be emptied, plan 13), the same rule as the
    /// holding hints of SessionLogic: any activity hides it and starts the stillness again; it hides as soon as it no longer applies. It shows at most once for the life of the instance (one per
    /// app session, held by the session): once it has been visible it does not come back. Pure.
    /// </summary>
    public sealed class StillHint
    {
        float still;
        bool shown;   // became visible once: never again
        public bool Visible { get; private set; }

        public void Tick(float dt, bool applies, bool activity, float stillSeconds)
        {
            if (!applies || activity) { still = 0f; Visible = false; return; }
            if (shown && !Visible) return;
            still += dt;
            if (still >= stillSeconds) { Visible = true; shown = true; }
        }
    }
}
