using System;
using UnityEngine;
using System.Collections.Generic;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LaisseLeLisse
{
    /// <summary>
    /// The overlay's widgets (spec §3.2): a button per beach (four since plan 20), language, handedness, the picture's fineness (plan 28), controls, quit. Raises events; the session decides.
    /// The menu's buttons and the list of the controls are two states of this one overlay (plan 26b): <see cref="ShowControls"/> swaps them, and the list is put away when the overlay fades out.
    /// </summary>
    public sealed class Overlay : MonoBehaviour
    {
        public CanvasGroup Group;
        public Button[] BeachButtons = new Button[0];
        public Button LanguageButton, HandButton, QuitButton;
        /// <summary>Cycles the picture's fineness (plan 28); may be null.</summary>
        public Button PictureButton;
        /// <summary>Shows the list of the controls; may be null.</summary>
        public Button ControlsButton;
        /// <summary>Goes back from the list to the menu; may be null.</summary>
        public Button BackButton;
        /// <summary>Holds the menu's own buttons (beaches, language, hand, controls, quit): hidden and not interactive while the list shows; may be null.</summary>
        public CanvasGroup MenuGroup;
        /// <summary>Holds the list (its two columns and <see cref="BackButton"/>): shown instead of the menu's buttons; may be null.</summary>
        public CanvasGroup ControlsGroup;
        /// <summary>The list's two columns, one row per line in both: what one does (right-aligned) and with what (left-aligned); may be null.</summary>
        public Text ControlsWhat, ControlsWith;
        public Text Title, Hint;
        /// <summary>The soft plate behind the selected button while a controller leads (plan 26c; made by the builder, inactive); may be null.</summary>
        public Image Selector;
        /// <summary>The credit lines (the scans, the recordings, the typeface); may be null.</summary>
        public Text Credits;

        public event Action<Beach> BeachChosen;
        public event Action LanguageToggled, HandToggled, QuitRequested;
        /// <summary>The picture button was pressed: the session moves to the next fineness and gives the number back through <see cref="SetPicture"/>.</summary>
        public event Action PictureToggled;
        /// <summary>The list came or went (true: it shows), whatever the cause: a click, <see cref="ShowControls"/>, the overlay fading out.</summary>
        public event Action<bool> ControlsToggled;

        /// <summary>The list of the controls shows instead of the menu's buttons.</summary>
        public bool ShowingControls { get; private set; }

        string lang = "fr";   // the last language given to SetLabels: the title says "Controls" while the list shows
        bool hintPad;         // the last pad flag and labels given to SetLabels: the hint is written again when the list shows or hides and when pad navigation starts or stops
        PadLabels hintLabels;
        MenuSpot spot;
        int pictureLines;     // the last line count given to SetPicture: the button says it again when the language changes

        /// <summary>A controller leads the menu: a selection shows, the mouse's hover and raycasts are off (the pad presses through <see cref="ActivateSelected"/>).</summary>
        public bool PadNavigation { get; private set; }

        /// <summary>The button the selection is on; null without pad navigation, or when that button is missing (a partial overlay).</summary>
        public Button Selected => !PadNavigation ? null : ShowingControls ? BackButton : ButtonAt(spot);

        internal static readonly Beach[] Order = { Beach.GreveDuSoir, Beach.CriqueAuMole, Beach.GrandePlage, Beach.MerDeLait };
        internal static readonly string[] BeachKeys = { "beach.greve", "beach.crique", "beach.grande", "beach.nuit" };

        readonly List<RaycastResult> hits = new List<RaycastResult>(8);
        PointerEventData click;
        EventSystem clickOwner;

        /// <summary>
        /// The pad's A (plan 24): a pointer click on the first UI hit under <paramref name="screenPos"/> while the overlay shows. The UI input module has no pad bindings,
        /// so nothing else presses a button. False when the overlay is not interactive or nothing handled the click. No allocation after the first call.
        /// </summary>
        /// <summary>A seam for edit-mode tests (a canvas is never rendered there, so a real raycast finds nothing); null = the EventSystem's.</summary>
        internal Action<PointerEventData, List<RaycastResult>> RaycastAll;

        public bool ClickAt(Vector2 screenPos)
        {
            if (PadNavigation) return false;   // the pad presses the selection; a pointer left where it was must press nothing
            if (Group == null || !Group.interactable) return false;
            var es = EventSystem.current;
            if (es == null && RaycastAll == null) return false;
            if (click == null || clickOwner != es) { click = new PointerEventData(es); clickOwner = es; }
            click.Reset(); click.position = screenPos; click.button = PointerEventData.InputButton.Left;
            hits.Clear();
            if (RaycastAll != null) RaycastAll(click, hits); else es.RaycastAll(click, hits);
            if (hits.Count == 0) return false;
            click.pointerCurrentRaycast = click.pointerPressRaycast = hits[0];
            return ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, click, ExecuteEvents.pointerClickHandler) != null;
        }

        void Awake()
        {
            // Words are not targets (review of plan 26b): on a wide window the credits, anchored to the bottom, lie over the lowest buttons and swallowed their clicks.
            foreach (var words in new[] { Credits, Hint, ControlsWhat, ControlsWith, Title }) if (words != null) words.raycastTarget = false;
            for (int i = 0; i < BeachButtons.Length && i < Order.Length; i++)
            {
                var beach = Order[i];
                if (BeachButtons[i] != null) BeachButtons[i].onClick.AddListener(() => BeachChosen?.Invoke(beach));
            }
            if (LanguageButton != null) LanguageButton.onClick.AddListener(() => LanguageToggled?.Invoke());
            if (HandButton != null) HandButton.onClick.AddListener(() => HandToggled?.Invoke());
            if (PictureButton != null) PictureButton.onClick.AddListener(() => PictureToggled?.Invoke());
            if (QuitButton != null) QuitButton.onClick.AddListener(() => QuitRequested?.Invoke());
            if (ControlsButton != null) ControlsButton.onClick.AddListener(() => ShowControls(true));
            if (BackButton != null) BackButton.onClick.AddListener(() => ShowControls(false));
            if (Selector != null) Selector.gameObject.SetActive(false);
            ApplyControls();
            SetAlpha(0f);
        }

        void LateUpdate() { PlaceSelector(); }

        Button ButtonAt(MenuSpot s)
        {
            if (s.Row >= 0 && s.Row < BeachButtons.Length && s.Row < MenuNav.LanguageRow) return BeachButtons[s.Row];
            switch (s.Row)
            {
                case MenuNav.LanguageRow: return s.Column == 0 ? LanguageButton : HandButton;
                case MenuNav.PictureRow: return PictureButton;
                case MenuNav.ControlsRow: return ControlsButton;
                case MenuNav.QuitRow: return QuitButton;
                default: return null;
            }
        }

        /// <summary>
        /// Starts or stops pad navigation. Starting (when it was off) puts the selection on that beach's button; when it was already on nothing moves.
        /// Stopping drops the selection and gives the mouse its raycasts back.
        /// </summary>
        public void SetPadNavigation(bool on, int beachIndex)
        {
            if (on == PadNavigation) return;
            PadNavigation = on;
            if (on) spot = MenuNav.OfBeach(beachIndex);
            ApplyRaycasts();
            RefreshHint();
            PlaceSelector();
        }

        /// <summary>One step of the selection; nothing while the list shows (Back is its only button) or without pad navigation.</summary>
        public void Navigate(Vector2Int move)
        {
            if (!PadNavigation || ShowingControls) return;
            spot = MenuNav.Move(spot, move);
            PlaceSelector();
        }

        /// <summary>Presses the selected button (its onClick) when it can be pressed and the overlay is interactive; true when it did.</summary>
        public bool ActivateSelected()
        {
            var b = Selected;
            if (b == null || !b.IsInteractable()) return false;
            if (Group != null && !Group.interactable) return false;
            b.onClick.Invoke();
            return true;
        }

        /// <summary>B: from the list back to the menu (true). In the menu false: the caller closes it.</summary>
        public bool Cancel()
        {
            if (!ShowingControls) return false;
            ShowControls(false);
            return true;
        }

        void ApplyRaycasts()
        {
            if (Group != null) Group.blocksRaycasts = Group.alpha > 0.5f && !PadNavigation;
        }

        /// <summary>The plate goes behind the selected button, a little larger (12 px each way). Run when the selection changes and every frame (a window resize moves the buttons).</summary>
        void PlaceSelector()
        {
            if (Selector == null) return;
            var b = Selected;
            bool show = PadNavigation && b != null;
            if (Selector.gameObject.activeSelf != show) Selector.gameObject.SetActive(show);
            if (!show) return;
            var target = (RectTransform)b.transform;
            var rt = Selector.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.position = target.TransformPoint(target.rect.center);
            rt.sizeDelta = target.rect.size + new Vector2(24f, 24f);
        }

        void RefreshHint()
        {
            if (Hint == null) return;
            if (PadNavigation)
            {
                string south = string.IsNullOrEmpty(hintLabels.South) ? "A" : hintLabels.South;
                string east = string.IsNullOrEmpty(hintLabels.East) ? "B" : hintLabels.East;
                Hint.text = ShowingControls
                    ? string.Format(Strings.Get("overlay.hint.pad.list", lang), east)
                    : string.Format(Strings.Get("overlay.hint.pad", lang), south, east);
            }
            else Hint.text = string.Format(Strings.Get("overlay.hint", lang), ControlWords.Menu(hintPad, hintLabels, lang));
        }

        /// <summary>Shows the list of the controls instead of the menu's buttons, or the buttons again.</summary>
        public void ShowControls(bool show)
        {
            bool changed = show != ShowingControls;
            ShowingControls = show;
            ApplyControls();
            RefreshHint();
            PlaceSelector();
            if (changed) ControlsToggled?.Invoke(show);
        }

        void ApplyControls()
        {
            Enable(MenuGroup, !ShowingControls);
            Enable(ControlsGroup, ShowingControls);
            if (Title != null) Title.text = Strings.Get(ShowingControls ? "controls" : "title", lang);
        }

        static void Enable(CanvasGroup g, bool on)
        {
            if (g == null) return;
            g.alpha = on ? 1f : 0f;
            g.interactable = g.blocksRaycasts = on;
        }

        /// <summary>
        /// Every word of the overlay, in the language, for the device in use: with <paramref name="pad"/> the beaches lose their numbers (the d-pad is in the list),
        /// the hint names the controller's menu button and the list's rows carry its own button names from <paramref name="labels"/>.
        /// </summary>
        public void SetLabels(string lang, Handedness hand, bool pad, in PadLabels labels)
        {
            this.lang = lang; hintPad = pad; hintLabels = labels;
            for (int i = 0; i < BeachButtons.Length && i < BeachKeys.Length; i++)
            {
                string name = Strings.Get(BeachKeys[i], lang);
                SetText(BeachButtons[i], pad ? name : (i + 1) + "   " + name);
            }
            SetText(LanguageButton, Strings.Get("language", lang));
            SetText(HandButton, Strings.Get(hand == Handedness.Left ? "hand.left" : "hand.right", lang));
            SetPictureText();
            SetText(ControlsButton, Strings.Get("controls", lang));
            SetText(BackButton, Strings.Get("back", lang));
            SetText(QuitButton, Strings.Get("quit", lang));
            RefreshHint();
            if (Credits != null) Credits.text = Strings.Get("credits.shapes", lang) + "\n" + Strings.Get("credits.sounds", lang) + "\n" + Strings.Get("credits.font", lang);
            if (ControlsWhat != null || ControlsWith != null)
            {
                var rows = ControlWords.Help(pad, labels, lang);
                var whatText = new System.Text.StringBuilder(); var withText = new System.Text.StringBuilder();
                for (int i = 0; i < rows.Length; i++)
                {
                    if (i > 0) { whatText.Append('\n'); withText.Append('\n'); }
                    whatText.Append(rows[i].what); withText.Append(rows[i].with);
                }
                if (ControlsWhat != null) ControlsWhat.text = whatText.ToString();
                if (ControlsWith != null) ControlsWith.text = withText.ToString();
            }
            ApplyControls();   // the title follows the language
        }

        /// <summary>Keeps the line count the picture now has and shows it on its button, in the language of the last <see cref="SetLabels"/>.</summary>
        public void SetPicture(int lines)
        {
            pictureLines = lines;
            SetPictureText();
        }

        void SetPictureText() { SetText(PictureButton, string.Format(Strings.Get("picture", lang), pictureLines)); }

        public void SetAlpha(float a)
        {
            if (a <= 0f && ShowingControls) ShowControls(false);   // the menu opens on its buttons next time (before the group's check: a partial overlay has none)
            if (a <= 0f && PadNavigation) SetPadNavigation(false, 0);   // the next opening starts fresh, on the beach the session gives
            if (Group == null) return;
            Group.alpha = a;
            Group.interactable = a > 0.5f;
            ApplyRaycasts();
        }

        static void SetText(Button b, string text)
        {
            if (b == null) return;
            var t = b.GetComponentInChildren<Text>();
            if (t != null) t.text = text;
        }
    }
}
