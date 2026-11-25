using UnityEngine;
using UnityEngine.UI;

namespace LaisseLeLisse
{
    /// <summary>One centred line of text whose alpha the session sets (spec §3.1).</summary>
    public sealed class TitleCard : MonoBehaviour
    {
        public Text Label;
        public CanvasGroup Group;

        public void Set(string text, float alpha)
        {
            if (Label != null && Label.text != text) Label.text = text;
            if (Group != null) Group.alpha = Mathf.Clamp01(alpha);
        }
    }
}
