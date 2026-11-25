using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LaisseLeLisse
{
    /// <summary>
    /// What the pad's pointer looks like (plan 26b), and when it shows. Pure, so a test can feed it. 2026-11-25:
    /// with a controller alone the system's arrow is small on a television and may be absent under Wine, so the game draws
    /// its own: a soft ring sized by the screen's height that tightens, its centre filling, over what can be picked.
    /// </summary>
    public static class PadPointerLook
    {
        /// <summary>Diameters as a fraction of the screen's height; by eye, 2026-11-25.</summary>
        public const float RestDiameter = 0.055f, OverDiameter = 0.036f;   // of the screen's height; by eye, 2026-11-25 (0.043 and 0.028 first: thin on a 540-line picture stretched over six inches)
        public const float FadeSeconds = 0.15f, TightenSeconds = 0.12f;

        /// <summary>Never smaller than this, so a small screen still shows a ring one can see.</summary>
        public const float MinDiameterPx = 14f;

        const float RingMiddle = 0.40f, RingThickness = 0.085f, Halo = 0.06f, HaloAlpha = 0.45f, DotRadius = 0.16f, SoftPx = 1.5f;

        /// <summary>The ring shows only while the controller leads, a pointer means something (the cursor is not locked: a thing in the hand, lying down) and the window has the focus.</summary>
        /// <summary>
        /// The ring shows while the controller leads and a pointer means something. Not a matter of the window's focus (my call, 2026-11-25): under Wine nobody
        /// vouches for what <c>Application.isFocused</c> says, and a ring in a window that is behind another harms nothing. The focus only decides the arrow.
        /// </summary>
        public static bool Wanted(bool padLeads, bool cursorLocked) { return padLeads && !cursorLocked; }

        /// <summary>Plan 26c: no ring in the menu, where a controller moves a selection instead (the arrow stays hidden there: <see cref="Wanted"/> still decides it).</summary>
        public static bool RingShown(bool wanted, bool menuOpen) { return wanted && !menuOpen; }

        /// <summary>The system's arrow is hidden while the ring shows in a focused window; an app that is not in front never hides the arrow of another.</summary>
        public static bool ArrowHidden(bool wanted, bool focused) { return wanted && focused; }

        /// <summary>The ring's diameter in pixels: linear from rest (0) to over (1), never under <see cref="MinDiameterPx"/>.</summary>
        public static float DiameterPx(float over01, float screenHeight)
        {
            float k = Mathf.Lerp(RestDiameter, OverDiameter, Mathf.Clamp01(over01));
            return Mathf.Max(MinDiameterPx, k * screenHeight);
        }

        /// <summary>Moves linearly toward the target at 1/seconds per second and stops on it; no time to take means the target at once.</summary>
        public static float Step(float value, float target, float dt, float seconds)
        {
            if (seconds <= 0f) return target;
            float d = dt / seconds;
            if (value < target) return Mathf.Min(value + d, target);
            if (value > target) return Mathf.Max(value - d, target);
            return value;
        }

        /// <summary>
        /// A square picture of a white ring (middle radius 0.40 of the size, thickness 0.085, edges softened over about 1.5 px)
        /// on a dark halo that reaches 0.06 of the size past both edges, so it reads on pale sand and on a night sky alike.
        /// Straight (not premultiplied) alpha: white where the ring wins, black elsewhere, alpha = ring + halo * (1 - ring).
        /// </summary>
        public static Color32[] RingPixels(int size)
        {
            return Paint(size, r => Mathf.Abs(r - RingMiddle) - RingThickness * 0.5f);
        }

        /// <summary>A soft white disc of radius 0.16 of the size with the same kind of halo: the ring's filled centre when over a thing.</summary>
        public static Color32[] DotPixels(int size)
        {
            return Paint(size, r => r - DotRadius);
        }

        /// <summary>signedDistance: in fractions of the size, from the shape's edge (negative inside), as a function of the radius.</summary>
        static Color32[] Paint(int size, System.Func<float, float> signedDistance)
        {
            var px = new Color32[size * size];
            float c = (size - 1) * 0.5f, soft = SoftPx / size;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - c, dy = y - c;
                    float d = signedDistance(Mathf.Sqrt(dx * dx + dy * dy) / size);
                    float cover = 1f - Smooth(-soft * 0.5f, soft * 0.5f, d);
                    float halo = HaloAlpha * (1f - Smooth(0f, Halo, Mathf.Max(0f, d)));
                    float a = cover + halo * (1f - cover);
                    float grey = a > 0f ? cover / a : 0f;   // white where the shape wins, black in the halo
                    byte g = (byte)Mathf.RoundToInt(Mathf.Clamp01(grey) * 255f);
                    px[y * size + x] = new Color32(g, g, g, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
                }
            }
            return px;
        }

        static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }
    }

    /// <summary>
    /// The pad's pointer, drawn by the game (plan 26b): a ring at <see cref="Controls"/>' pointer while the controller leads,
    /// tightening with its centre filled over a thing or a button of the menu; the system's arrow is hidden meanwhile.
    /// Makes itself at run time, like <see cref="DiagOverlay"/>; one instance. Its canvas sits above the menu (80) and the title (90),
    /// under the black of the fade (100). No raycaster and no scaler: sizes are pixels from <c>Screen.height</c>.
    /// </summary>
    public sealed class PadPointer : MonoBehaviour
    {
        public const int SortingOrder = 95, TextureSize = 128;

        public static PadPointer Instance { get; private set; }

        /// <summary>Read-only for tests and diagnostics.</summary>
        public float Alpha { get; private set; }
        public float Over01 { get; private set; }
        public float Diameter { get; private set; }
        /// <summary>The last anchored position, in canvas units (pixels at scale 1).</summary>
        public Vector2 Place { get; private set; }

        Canvas canvas;
        CanvasGroup group;
        RectTransform ringRect, dotRect;
        RawImage ringImage, dotImage;
        Texture2D ringTexture, dotTexture;
        bool hidArrow;   // this component hid the system's arrow and has not given it back
        PointerEventData pointerData;
        EventSystem pointerSystem;
        readonly List<RaycastResult> hits = new List<RaycastResult>(8);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (Instance != null) return;
            var go = new GameObject("PadPointer");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<PadPointer>();
        }

        void Awake()
        {
            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;
            canvas.pixelPerfect = false;
            group = gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f; group.interactable = false; group.blocksRaycasts = false;
            ringTexture = MakeTexture(PadPointerLook.RingPixels(TextureSize), "PadPointerRing");
            dotTexture = MakeTexture(PadPointerLook.DotPixels(TextureSize), "PadPointerDot");
            ringImage = MakeImage("Ring", ringTexture, out ringRect);
            dotImage = MakeImage("Dot", dotTexture, out dotRect);
            dotImage.color = new Color(1f, 1f, 1f, 0f);
        }

        /// <summary>Mipmaps and trilinear: the ring is drawn smaller than 128 px on small screens.</summary>
        static Texture2D MakeTexture(Color32[] pixels, string name)
        {
            var t = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, true, false)
            {
                name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, hideFlags = HideFlags.HideAndDontSave
            };
            t.SetPixels32(pixels);
            t.Apply(true, true);
            return t;
        }

        RawImage MakeImage(string name, Texture2D texture, out RectTransform rt)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            rt = go.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
            var image = go.AddComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
            return image;
        }

        void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            bool locked = Cursor.lockState == CursorLockMode.Locked;
            bool wanted = PadPointerLook.Wanted(Controls.PadLeads, locked);
            bool shown = PadPointerLook.RingShown(wanted, Controls.MenuOpen);
            Alpha = PadPointerLook.Step(Alpha, shown ? 1f : 0f, dt, PadPointerLook.FadeSeconds);
            group.alpha = Alpha;
            UpdateArrow(PadPointerLook.ArrowHidden(wanted, Application.isFocused), locked);
            if (Alpha <= 0f && !shown) return;

            Over01 = PadPointerLook.Step(Over01, shown && IsOver() ? 1f : 0f, dt, PadPointerLook.TightenSeconds);
            Diameter = PadPointerLook.DiameterPx(Over01, Screen.height);
            float scale = canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
            Place = Controls.Current.Pointer / scale;
            var size = new Vector2(Diameter, Diameter) / scale;
            ringRect.anchoredPosition = dotRect.anchoredPosition = Place;
            ringRect.sizeDelta = dotRect.sizeDelta = size;
            dotImage.color = new Color(1f, 1f, 1f, Over01);
        }

        /// <summary>Writes Cursor.visible only to hide it while wanted, or to give back what this component hid; the session writes it at lock and unlock.</summary>
        void UpdateArrow(bool hide, bool locked)
        {
            if (hide)
            {
                if (Cursor.visible) { Cursor.visible = false; hidArrow = true; }
            }
            else if (hidArrow)
            {
                if (!locked) Cursor.visible = true;
                hidArrow = false;   // locked: the session owns the arrow now (it wrote it at the lock)
            }
        }

        /// <summary>A thing the picker hovers, or an interactable Button of the UI under the pointer (no allocation per frame).</summary>
        bool IsOver()
        {
            if (Controls.Hovering) return true;
            var es = EventSystem.current;
            if (es == null) return false;
            if (pointerData == null || pointerSystem != es) { pointerData = new PointerEventData(es); pointerSystem = es; }
            pointerData.position = Controls.Current.Pointer;
            hits.Clear();
            es.RaycastAll(pointerData, hits);
            if (hits.Count == 0) return false;
            var button = hits[0].gameObject.GetComponentInParent<Button>();
            return button != null && button.IsInteractable();
        }

        void GiveArrowBack()
        {
            if (hidArrow && Cursor.lockState != CursorLockMode.Locked) Cursor.visible = true;
            hidArrow = false;
        }

        void OnDisable() { GiveArrowBack(); }

        void OnDestroy()
        {
            GiveArrowBack();
            if (ringTexture != null) Destroy(ringTexture);
            if (dotTexture != null) Destroy(dotTexture);
            if (Instance == this) Instance = null;
        }
    }
}
