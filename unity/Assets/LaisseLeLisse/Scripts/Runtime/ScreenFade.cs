using UnityEngine;
using UnityEngine.UI;

namespace LaisseLeLisse
{
    /// <summary>A full-screen black image whose alpha the session sets (opening fade, beach switch).</summary>
    public sealed class ScreenFade : MonoBehaviour
    {
        public Image Black;

        public void Set(float alpha)
        {
            if (Black == null) return;
            alpha = Mathf.Clamp01(alpha);
            var c = Black.color; c.a = alpha; Black.color = c;
            Black.enabled = alpha > 0f;
        }
    }
}
