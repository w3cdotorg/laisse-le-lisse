using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LaisseLeLisse.Tests
{
    /// <summary>The words that name a key or a button, the list of the controls, and the overlay that shows them (plan 26b).</summary>
    public class ControlWordsTests
    {
        static readonly PadLabels Sony = PadLabels.From("Cross", "Circle", "Triangle", "Square", "Options", "Share", "L1", "R1");

        [TearDown] public void TearDown() { Controls.Override = null; Controls.ResetStatics(); }

        // ---- PadLabels ----

        [Test]
        public void Xbox_NamesTheXboxLayout()
        {
            var x = PadLabels.Xbox;
            Assert.That(new[] { x.South, x.East, x.North, x.West, x.Start, x.Select, x.LeftShoulder, x.RightShoulder }, Is.EqualTo(new[] { "A", "B", "Y", "X", "Menu", "View", "LB", "RB" }));
        }

        [Test]
        public void From_KeepsTheDeviceNames_TrimmedAndBoundedFallingBackToXbox()
        {
            var l = PadLabels.From("  Cross ", "Circle", "Triangle", "Square", "Options", "Share", "L1", "R1");
            Assert.That(l.South, Is.EqualTo("Cross"), "trimmed");
            Assert.That(l.North, Is.EqualTo("Triangle"));
            var odd = PadLabels.From(null, "", "   ", "abcdefghijklm", "abcdefghijkl", "Share", "L1", "R1");
            Assert.That(odd.South, Is.EqualTo("A"), "null");
            Assert.That(odd.East, Is.EqualTo("B"), "empty");
            Assert.That(odd.North, Is.EqualTo("Y"), "blank");
            Assert.That(odd.West, Is.EqualTo("X"), "13 characters count as none");
            Assert.That(odd.Start, Is.EqualTo("abcdefghijkl"), "12 characters are kept");
        }

        // ---- the four words ----

        [Test]
        public void TheFourWords_ForBothDevices()
        {
            var x = PadLabels.Xbox;
            Assert.That(ControlWords.Keep(false, x), Is.EqualTo("K"));
            Assert.That(ControlWords.PutBack(false, x), Is.EqualTo("R"));
            Assert.That(ControlWords.Bag(false, x), Is.EqualTo("B"));
            Assert.That(ControlWords.Menu(false, x, "fr"), Is.EqualTo("Échap"));
            Assert.That(ControlWords.Menu(false, x, "en"), Is.EqualTo("Escape"));
            Assert.That(ControlWords.Keep(true, x), Is.EqualTo("X"));
            Assert.That(ControlWords.PutBack(true, x), Is.EqualTo("A"));
            Assert.That(ControlWords.Throw(x), Is.EqualTo("Y"));
            Assert.That(ControlWords.Bag(true, x), Is.EqualTo("B"));
            Assert.That(ControlWords.Menu(true, x, "fr"), Is.EqualTo("Menu"));
            Assert.That(ControlWords.Keep(true, Sony), Is.EqualTo("Square"));
            Assert.That(ControlWords.PutBack(true, Sony), Is.EqualTo("Cross"));
            Assert.That(ControlWords.Bag(true, Sony), Is.EqualTo("Circle"));
            Assert.That(ControlWords.Menu(true, Sony, "en"), Is.EqualTo("Options"));
            Assert.That(ControlWords.Keep(true, default), Is.EqualTo("X"), "an empty struct says the Xbox names, never nothing");
        }

        // ---- the list ----

        static readonly bool[] Devices = { false, true };
        static readonly string[] Langs = { "fr", "en" };

        [Test]
        public void Help_EveryRowHasBothColumns_InBothLanguages_ForBothDevices_AndFitsTwoColumns()
        {
            var sets = new[] { PadLabels.Xbox, Sony, PadLabels.From("abcdefghijkl", "abcdefghijkl", "abcdefghijkl", "abcdefghijkl", "abcdefghijkl", "abcdefghijkl", "abcdefghijkl", "abcdefghijkl") };
            foreach (var pad in Devices) foreach (var lang in Langs) foreach (var l in sets)
            {
                var rows = ControlWords.Help(pad, l, lang);
                Assert.That(rows.Length, Is.InRange(10, 15), "about a dozen");
                foreach (var row in rows)
                {
                    string id = (pad ? "pad " : "kb ") + lang + " " + row.what;
                    Assert.That(row.what, Is.Not.Empty, id); Assert.That(row.with, Is.Not.Empty, id);
                    Assert.That(row.what.Length, Is.LessThanOrEqualTo(28), id + " what");
                    Assert.That(row.with.Length, Is.LessThanOrEqualTo(44), id + " with: " + row.with);
                    string both = row.what + row.with;
                    Assert.That(both, Does.Not.Contain("{").And.Not.Contain("}"), id + " an unfilled format");
                    Assert.That(both, Does.Not.Contain("—"), id + " no em dash");
                }
            }
        }

        [Test]
        public void Help_ThePadsRowsCarryTheLabelsGiven_NotTheXboxOnes()
        {
            var rows = ControlWords.Help(true, Sony, "en");
            string all = string.Join("\n", rows.Select(r => r.with));
            foreach (var name in new[] { "Cross", "Circle", "Triangle", "Square", "Options", "Share", "L1", "R1" })
                Assert.That(all, Does.Contain(name), name);
            Assert.That(rows.First(r => r.what == "Keep it").with, Is.EqualTo("Square"));
            Assert.That(rows.First(r => r.what == "Put back").with, Is.EqualTo("Cross"));
            Assert.That(rows.First(r => r.what == "Throw it").with, Does.StartWith("Triangle"), "plan 26d: a button throws, the right stick no longer does");
            Assert.That(rows.First(r => r.what == "Postcard").with, Is.EqualTo("R1"));
            Assert.That(all, Does.Not.Contain("Menu").And.Not.Contain("LB").And.Not.Contain("RB"));
            var xbox = ControlWords.Help(true, PadLabels.Xbox, "fr");
            Assert.That(xbox.First(r => r.what == "Garder").with, Is.EqualTo("X"));
        }

        [Test]
        public void Help_TheKeyboardsRowsNameKeys_NotButtons()
        {
            var rows = ControlWords.Help(false, Sony, "en");
            Assert.That(rows.First(r => r.what == "Keep it").with, Is.EqualTo("K"));
            Assert.That(rows.First(r => r.what == "Put back").with, Is.EqualTo("R"));
            Assert.That(string.Join("\n", rows.Select(r => r.with)), Does.Not.Contain("Triangle").And.Not.Contain("Cross"));
            Assert.That(ControlWords.Help(false, default, "fr").Length, Is.EqualTo(rows.Length));
        }

        [Test]
        public void Strings_EveryNewKeyHasBothLanguages()
        {
            foreach (var k in new[] { "controls", "back", "key.escape" }.Concat(Strings.Keys.Where(k => k.StartsWith("help."))))
                foreach (var lang in Langs)
                {
                    var s = Strings.Get(k, lang);
                    Assert.That(s, Is.Not.Empty, k + " " + lang);
                    Assert.That(s, Is.Not.EqualTo(k), k + " " + lang + " is a missing key");
                    Assert.That(s, Does.Not.Contain("—"), k + " " + lang);
                }
            Assert.That(Strings.Get("overlay.hint", "fr"), Is.EqualTo("{0} pour fermer"));
            Assert.That(Strings.Get("overlay.hint", "en"), Is.EqualTo("{0} to close"));
            Assert.That(Strings.Get("controls", "fr"), Is.EqualTo("Contrôles"));
        }

        // ---- the device that decides the words ----

        [Test]
        public void PadHelpFor_PadLeads_OrAPadIsThereAndNoMouseOrKeyHasDoneAnything()
        {
            Assert.That(Controls.PadHelpFor(true, true, true), Is.True, "it leads");
            Assert.That(Controls.PadHelpFor(false, true, false), Is.True, "the handheld's first frame");
            Assert.That(Controls.PadHelpFor(false, true, true), Is.False, "a mouse or a key was used: the keys' names");
            Assert.That(Controls.PadHelpFor(false, false, false), Is.False, "no controller, no controller's words");
        }

        [Test]
        public void PadHelp_FollowsTheSession_AMouseMoveGivesTheKeysBack()
        {
            Controls.ResetStatics();
            Controls.PadConnectedForTests = false;
            Assert.That(Controls.PadHelp, Is.False, "without a controller");
            Controls.PadConnectedForTests = true;
            Assert.That(Controls.PadHelp, Is.True, "connected and nothing touched");
            var screen = new Vector2(1280f, 800f);
            var mk = new ControlFrame { HasPointer = true };
            var still = new Controls.MouseProbe { Present = true, Position = new Vector2(10f, 10f) };
            Controls.Merged(mk, still, false, default, 1f / 60f, screen, out _);
            Assert.That(Controls.PadHelp, Is.True, "a still mouse is not activity");
            var moved = still; moved.Delta = new Vector2(8f, 0f);
            Controls.Merged(mk, moved, false, default, 1f / 60f, screen, out _);
            Assert.That(Controls.PadHelp, Is.False, "the mouse moved");
            Controls.Merged(mk, moved, false, new PadSample { LeftStick = Vector2.right }, 1f / 60f, screen, out _);
            Assert.That(Controls.PadLeads, Is.False, "the mouse still has it");
            Controls.ResetStatics();
            Controls.PadConnectedForTests = true;
            Controls.Merged(mk, still, false, new PadSample { LeftStick = Vector2.right }, 1f / 60f, screen, out _);
            Assert.That(Controls.PadLeads, Is.True);
            Assert.That(Controls.PadHelp, Is.True);
            Controls.ResetStatics();
            Assert.That(Controls.PadConnectedForTests, Is.Null, "reset with the other statics");
        }

        [Test]
        public void PadHelp_AKeyboardFrameWithActivity_GivesTheKeysBack()
        {
            Controls.ResetStatics();
            Controls.PadConnectedForTests = true;
            var key = new ControlFrame { HasPointer = true, AnyActivity = true };
            Controls.Merged(key, new Controls.MouseProbe { Present = true }, false, default, 1f / 60f, new Vector2(1280f, 800f), out _);
            Assert.That(Controls.PadHelp, Is.False);
        }

        [Test]
        public void Labels_WithNoController_AreTheXboxOnes()
        {
            Assume.That(Gamepad.current, Is.Null, "a controller is plugged into this machine");
            Controls.ResetStatics();
            var l = Controls.Labels;
            Assert.That(l.Same(PadLabels.Xbox), Is.True);
            int v = Controls.LabelsVersion;
            Assert.That(Controls.LabelsVersion, Is.EqualTo(v), "read again only when the device changes");
        }

        // ---- the overlay ----

        sealed class Rig
        {
            public GameObject Root; public Overlay Overlay; public Button[] Beaches; public Button Controls, Back, Language, Hand, Quit, Picture;
            public Text Title, Hint, What, With; public CanvasGroup Group, Menu, List;
            public string BeachText(int i) => Beaches[i].GetComponentInChildren<Text>().text;
        }

        static Button MakeButton(Transform parent, string name)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            go.AddComponent<Image>();
            var b = go.AddComponent<Button>();
            var t = new GameObject("Text"); t.transform.SetParent(go.transform, false); t.AddComponent<Text>();
            return b;
        }

        static Text MakeText(Transform parent, string name) { var go = new GameObject(name); go.transform.SetParent(parent, false); return go.AddComponent<Text>(); }

        static CanvasGroup MakeGroup(Transform parent, string name) { var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false); return go.AddComponent<CanvasGroup>(); }

        /// <summary>A whole overlay of widgets, never rendered (edit mode): the same fields the builder wires.</summary>
        static Rig MakeRig()
        {
            var r = new Rig { Root = new GameObject("overlay-words") };
            r.Group = r.Root.AddComponent<CanvasGroup>();
            r.Overlay = r.Root.AddComponent<Overlay>();
            r.Menu = MakeGroup(r.Root.transform, "menu"); r.List = MakeGroup(r.Root.transform, "list");
            r.Beaches = new[] { MakeButton(r.Menu.transform, "b1"), MakeButton(r.Menu.transform, "b2"), MakeButton(r.Menu.transform, "b3"), MakeButton(r.Menu.transform, "b4") };
            r.Language = MakeButton(r.Menu.transform, "lang"); r.Hand = MakeButton(r.Menu.transform, "hand"); r.Picture = MakeButton(r.Menu.transform, "picture"); r.Controls = MakeButton(r.Menu.transform, "controls"); r.Quit = MakeButton(r.Menu.transform, "quit");
            r.Back = MakeButton(r.List.transform, "back");
            r.What = MakeText(r.List.transform, "what"); r.With = MakeText(r.List.transform, "with");
            r.Title = MakeText(r.Root.transform, "title"); r.Hint = MakeText(r.Root.transform, "hint");
            var o = r.Overlay;
            o.Group = r.Group; o.MenuGroup = r.Menu; o.ControlsGroup = r.List; o.BeachButtons = r.Beaches;
            o.LanguageButton = r.Language; o.HandButton = r.Hand; o.PictureButton = r.Picture; o.ControlsButton = r.Controls; o.BackButton = r.Back; o.QuitButton = r.Quit;
            o.ControlsWhat = r.What; o.ControlsWith = r.With; o.Title = r.Title; o.Hint = r.Hint;
            typeof(Overlay).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(o, null);   // edit mode does not call it
            return r;
        }

        [Test]
        public void SetLabels_WithAPad_ShowsNoNumbers_AndStartInTheHint()
        {
            var r = MakeRig();
            try
            {
                r.Overlay.SetLabels("en", Handedness.Right, true, Sony);
                for (int i = 0; i < 4; i++) Assert.That(r.BeachText(i), Does.Not.Match(@"\d"), "beach " + (i + 1));
                Assert.That(r.BeachText(3), Is.EqualTo("The milky sea"), "wholly English (plan 26c)");
                Assert.That(r.Hint.text, Is.EqualTo("Options to close"));
                r.Overlay.SetLabels("fr", Handedness.Right, true, PadLabels.Xbox);
                Assert.That(r.Hint.text, Is.EqualTo("Menu pour fermer"));
                r.Overlay.SetLabels("fr", Handedness.Right, false, PadLabels.Xbox);
                Assert.That(r.BeachText(3), Is.EqualTo("4   La mer de lait"), "keys: numbered");
                Assert.That(r.Hint.text, Is.EqualTo("Échap pour fermer"));
            }
            finally { Object.DestroyImmediate(r.Root); }
        }

        [Test]
        public void SetLabels_FillsTheButtonsAndTheTwoColumns_RowForRow()
        {
            var r = MakeRig();
            try
            {
                r.Overlay.SetLabels("en", Handedness.Left, true, Sony);
                Assert.That(r.Controls.GetComponentInChildren<Text>().text, Is.EqualTo("Controls"));
                Assert.That(r.Back.GetComponentInChildren<Text>().text, Is.EqualTo("Back"));
                Assert.That(r.Hand.GetComponentInChildren<Text>().text, Is.EqualTo("Left hand"));
                var rows = ControlWords.Help(true, Sony, "en");
                Assert.That(r.What.text.Split('\n'), Is.EqualTo(rows.Select(x => x.what)));
                Assert.That(r.With.text.Split('\n'), Is.EqualTo(rows.Select(x => x.with)));
                Assert.That(r.With.text, Does.Contain("Triangle"));
                r.Overlay.SetLabels("fr", Handedness.Left, false, Sony);
                Assert.That(r.With.text.Split('\n'), Is.EqualTo(ControlWords.Help(false, Sony, "fr").Select(x => x.with)), "the device changed: the list again");
            }
            finally { Object.DestroyImmediate(r.Root); }
        }

        static void Check(CanvasGroup g, bool on, string id)
        {
            Assert.That(g.alpha, Is.EqualTo(on ? 1f : 0f), id + " alpha");
            Assert.That(g.interactable, Is.EqualTo(on), id + " interactable");
            Assert.That(g.blocksRaycasts, Is.EqualTo(on), id + " raycasts");
        }

        [Test]
        public void ControlsAndBack_SwapTheMenuAndTheList()
        {
            var r = MakeRig();
            try
            {
                r.Overlay.SetLabels("en", Handedness.Right, false, PadLabels.Xbox);
                r.Overlay.SetAlpha(1f);
                var seen = new System.Collections.Generic.List<bool>();
                r.Overlay.ControlsToggled += seen.Add;
                Assert.That(r.Overlay.ShowingControls, Is.False);
                Check(r.Menu, true, "menu"); Check(r.List, false, "list");
                Assert.That(r.Title.text, Is.EqualTo("Laisse-le lisse"));
                r.Controls.onClick.Invoke();
                Assert.That(r.Overlay.ShowingControls, Is.True);
                Check(r.Menu, false, "menu"); Check(r.List, true, "list");
                Assert.That(r.Title.text, Is.EqualTo("Controls"), "the list has its title");
                r.Back.onClick.Invoke();
                Assert.That(r.Overlay.ShowingControls, Is.False);
                Check(r.Menu, true, "menu"); Check(r.List, false, "list");
                Assert.That(r.Title.text, Is.EqualTo("Laisse-le lisse"));
                r.Overlay.ShowControls(true); r.Overlay.ShowControls(true);
                Assert.That(seen, Is.EqualTo(new[] { true, false, true }), "an event per change");
            }
            finally { Object.DestroyImmediate(r.Root); }
        }

        [Test]
        public void TheListIsPutAway_WhenTheOverlayFadesOut()
        {
            var r = MakeRig();
            try
            {
                r.Overlay.SetAlpha(1f);
                r.Overlay.ShowControls(true);
                r.Overlay.SetAlpha(0.4f);
                Assert.That(r.Overlay.ShowingControls, Is.True, "still fading");
                r.Overlay.SetAlpha(0f);
                Assert.That(r.Overlay.ShowingControls, Is.False, "the menu opens on its buttons next time");
                Check(r.Menu, true, "menu"); Check(r.List, false, "list");
            }
            finally { Object.DestroyImmediate(r.Root); }
        }

        [Test]
        public void SetPicture_ShowsTheLineCount_InTheLanguageOfTheLabels_AndItsClickRaisesTheEvent()
        {
            var r = MakeRig();
            try
            {
                r.Overlay.SetLabels("fr", Handedness.Right, false, PadLabels.Xbox);
                r.Overlay.SetPicture(800);
                Assert.That(r.Picture.GetComponentInChildren<Text>().text, Is.EqualTo("Image : 800 lignes"));
                r.Overlay.SetLabels("en", Handedness.Right, false, PadLabels.Xbox);
                Assert.That(r.Picture.GetComponentInChildren<Text>().text, Is.EqualTo("Picture: 800 lines"), "the language changed: the number is kept");
                r.Overlay.SetPicture(540);
                Assert.That(r.Picture.GetComponentInChildren<Text>().text, Is.EqualTo("Picture: 540 lines"));
                int raised = 0; r.Overlay.PictureToggled += () => raised++;
                r.Picture.onClick.Invoke();
                Assert.That(raised, Is.EqualTo(1));
            }
            finally { Object.DestroyImmediate(r.Root); }
        }

        [Test]
        public void ThePad_ReachesThePictureButton_BetweenTheHandAndTheControls()
        {
            var r = MakeRig();
            try
            {
                r.Overlay.SetAlpha(1f);
                int raised = 0; r.Overlay.PictureToggled += () => raised++;
                r.Overlay.SetPadNavigation(true, 3);
                r.Overlay.Navigate(Vector2Int.down); r.Overlay.Navigate(Vector2Int.down);
                Assert.That(r.Overlay.Selected, Is.SameAs(r.Picture));
                Assert.That(r.Overlay.ActivateSelected(), Is.True);
                Assert.That(raised, Is.EqualTo(1));
            }
            finally { Object.DestroyImmediate(r.Root); }
        }

        // ---- the menu without the pointer (plan 26c) ----

        static Image AddSelector(Rig r)
        {
            var go = new GameObject("selector", typeof(RectTransform)); go.transform.SetParent(r.Root.transform, false);
            var image = go.AddComponent<Image>(); r.Overlay.Selector = image; go.SetActive(false);
            return image;
        }

        [Test]
        public void PadNavigation_StartsOnTheBeachGiven_AndOnlyWhenItWasOff()
        {
            var r = MakeRig();
            try
            {
                r.Overlay.SetAlpha(1f);
                Assert.That(r.Overlay.PadNavigation, Is.False);
                Assert.That(r.Overlay.Selected, Is.Null);
                r.Overlay.SetPadNavigation(true, 2);
                Assert.That(r.Overlay.PadNavigation, Is.True);
                Assert.That(r.Overlay.Selected, Is.SameAs(r.Beaches[2]));
                r.Overlay.SetPadNavigation(true, 0);
                Assert.That(r.Overlay.Selected, Is.SameAs(r.Beaches[2]), "already on: nothing moves");
                r.Overlay.SetPadNavigation(false, 0);
                Assert.That(r.Overlay.Selected, Is.Null);
                r.Overlay.SetPadNavigation(true, 1);
                Assert.That(r.Overlay.Selected, Is.SameAs(r.Beaches[1]), "off then on starts again");
            }
            finally { Object.DestroyImmediate(r.Root); }
        }

        [Test]
        public void Navigate_MovesTheSelectionThroughEveryButton()
        {
            var r = MakeRig();
            try
            {
                r.Overlay.SetAlpha(1f);
                r.Overlay.SetPadNavigation(true, 3);
                r.Overlay.Navigate(Vector2Int.down); Assert.That(r.Overlay.Selected, Is.SameAs(r.Language));
                r.Overlay.Navigate(Vector2Int.right); Assert.That(r.Overlay.Selected, Is.SameAs(r.Hand));
                r.Overlay.Navigate(Vector2Int.left); Assert.That(r.Overlay.Selected, Is.SameAs(r.Language));
                r.Overlay.Navigate(Vector2Int.right); r.Overlay.Navigate(Vector2Int.down); Assert.That(r.Overlay.Selected, Is.SameAs(r.Picture), "from the hand, down is the picture");
                r.Overlay.Navigate(Vector2Int.down); Assert.That(r.Overlay.Selected, Is.SameAs(r.Controls));
                r.Overlay.Navigate(Vector2Int.down); Assert.That(r.Overlay.Selected, Is.SameAs(r.Quit));
                r.Overlay.Navigate(Vector2Int.down); Assert.That(r.Overlay.Selected, Is.SameAs(r.Quit), "no wrap");
                r.Overlay.Navigate(Vector2Int.up); r.Overlay.Navigate(Vector2Int.up); r.Overlay.Navigate(Vector2Int.up); r.Overlay.Navigate(Vector2Int.up);
                Assert.That(r.Overlay.Selected, Is.SameAs(r.Beaches[3]));
            }
            finally { Object.DestroyImmediate(r.Root); }
        }

        [Test]
        public void Navigate_WithoutPadNavigation_DoesNothing()
        {
            var r = MakeRig();
            try
            {
                r.Overlay.Navigate(Vector2Int.down);
                r.Overlay.SetPadNavigation(true, 0);
                Assert.That(r.Overlay.Selected, Is.SameAs(r.Beaches[0]), "the step before it started was ignored");
            }
            finally { Object.DestroyImmediate(r.Root); }
        }

        [Test]
        public void ActivateSelected_RaisesTheButtonsEvent_OnlyWhenItCanBePressed()
        {
            var r = MakeRig();
            try
            {
                var chosen = new System.Collections.Generic.List<Beach>(); r.Overlay.BeachChosen += chosen.Add;
                int quits = 0; r.Overlay.QuitRequested += () => quits++;
                Assert.That(r.Overlay.ActivateSelected(), Is.False, "no selection");
                r.Overlay.SetAlpha(1f);
                r.Overlay.SetPadNavigation(true, 2);
                Assert.That(r.Overlay.ActivateSelected(), Is.True);
                Assert.That(chosen, Is.EqualTo(new[] { Beach.GrandePlage }));
                r.Beaches[2].interactable = false;
                Assert.That(r.Overlay.ActivateSelected(), Is.False, "a button that cannot be pressed");
                Assert.That(chosen.Count, Is.EqualTo(1));
                r.Overlay.Navigate(Vector2Int.up); r.Overlay.Navigate(Vector2Int.up); r.Overlay.Navigate(Vector2Int.up);
                for (int i = 0; i < 7; i++) r.Overlay.Navigate(Vector2Int.down);
                Assert.That(r.Overlay.ActivateSelected(), Is.True); Assert.That(quits, Is.EqualTo(1));
                r.Overlay.SetAlpha(0.3f);   // fading out: not interactive
                Assert.That(r.Overlay.ActivateSelected(), Is.False);
            }
            finally { Object.DestroyImmediate(r.Root); }
        }

        [Test]
        public void TheList_SelectsBack_IgnoresNavigate_AndCancelGoesBackToTheMenu()
        {
            var r = MakeRig();
            try
            {
                r.Overlay.SetAlpha(1f);
                r.Overlay.SetPadNavigation(true, 3);   // the last beach: one step down is the language's row
                Assert.That(r.Overlay.Cancel(), Is.False, "in the menu the caller closes it");
                r.Overlay.Navigate(Vector2Int.down);   // language
                Assert.That(r.Overlay.Selected, Is.SameAs(r.Language));
                r.Overlay.Navigate(Vector2Int.down);   // picture
                Assert.That(r.Overlay.Selected, Is.SameAs(r.Picture));
                r.Overlay.Navigate(Vector2Int.down);   // controls
                Assert.That(r.Overlay.Selected, Is.SameAs(r.Controls));
                Assert.That(r.Overlay.ActivateSelected(), Is.True);
                Assert.That(r.Overlay.ShowingControls, Is.True);
                Assert.That(r.Overlay.Selected, Is.SameAs(r.Back));
                r.Overlay.Navigate(Vector2Int.down); r.Overlay.Navigate(Vector2Int.right);
                Assert.That(r.Overlay.Selected, Is.SameAs(r.Back), "Back is the only button there");
                Assert.That(r.Overlay.Cancel(), Is.True);
                Assert.That(r.Overlay.ShowingControls, Is.False);
                Assert.That(r.Overlay.Selected, Is.SameAs(r.Controls), "the selection was kept in the menu");
                r.Overlay.ShowControls(true);
                Assert.That(r.Overlay.ActivateSelected(), Is.True, "Back pressed");
                Assert.That(r.Overlay.ShowingControls, Is.False);
            }
            finally { Object.DestroyImmediate(r.Root); }
        }

        [Test]
        public void ThePlate_FollowsTheSelectedButton_AndHidesWithoutPadNavigation()
        {
            var r = MakeRig();
            try
            {
                var plate = AddSelector(r);
                r.Overlay.SetAlpha(1f);
                Assert.That(plate.gameObject.activeSelf, Is.False);
                var rt = (RectTransform)r.Beaches[1].transform;
                rt.sizeDelta = new Vector2(380f, 48f); rt.anchoredPosition = new Vector2(10f, 20f);
                r.Overlay.SetPadNavigation(true, 1);
                Assert.That(plate.gameObject.activeSelf, Is.True);
                Assert.That(plate.rectTransform.sizeDelta, Is.EqualTo(new Vector2(404f, 72f)), "12 px larger each way");
                Assert.That((Vector2)plate.rectTransform.position, Is.EqualTo((Vector2)rt.position).Within(1e-3f));
                r.Overlay.ShowControls(true);
                Assert.That(plate.gameObject.activeSelf, Is.True, "on Back");
                r.Overlay.SetPadNavigation(false, 0);
                Assert.That(plate.gameObject.activeSelf, Is.False);
            }
            finally { Object.DestroyImmediate(r.Root); }
        }

        [Test]
        public void PadNavigation_LiftsTheRaycasts_AndFadingOutEndsIt()
        {
            var r = MakeRig();
            try
            {
                r.Overlay.SetAlpha(1f);
                Assert.That(r.Group.blocksRaycasts, Is.True);
                r.Overlay.SetPadNavigation(true, 0);
                Assert.That(r.Group.blocksRaycasts, Is.False, "no hover from a cursor left where it was");
                Assert.That(r.Group.interactable, Is.True);
                r.Overlay.SetAlpha(1f);
                Assert.That(r.Group.blocksRaycasts, Is.False, "still lifted while the menu is open");
                r.Overlay.SetPadNavigation(false, 0);
                Assert.That(r.Group.blocksRaycasts, Is.True, "the mouse is back");
                r.Overlay.SetPadNavigation(true, 0);
                r.Overlay.SetAlpha(0f);
                Assert.That(r.Overlay.PadNavigation, Is.False, "the next opening starts fresh");
                r.Overlay.SetAlpha(1f);
                Assert.That(r.Group.blocksRaycasts, Is.True);
            }
            finally { Object.DestroyImmediate(r.Root); }
        }

        [Test]
        public void ClickAt_PressesNothingWhilePadNavigates()
        {
            var r = MakeRig();
            try
            {
                int calls = 0;
                r.Overlay.RaycastAll = (e, hits) => { calls++; hits.Add(new UnityEngine.EventSystems.RaycastResult { gameObject = r.Beaches[0].gameObject }); };
                r.Overlay.SetAlpha(1f);
                Assert.That(r.Overlay.ClickAt(Vector2.zero), Is.True, "the mouse's path still works");
                r.Overlay.SetPadNavigation(true, 0);
                Assert.That(r.Overlay.ClickAt(Vector2.zero), Is.False);
                Assert.That(calls, Is.EqualTo(1));
            }
            finally { Object.DestroyImmediate(r.Root); }
        }

        [Test]
        public void TheHint_FollowsTheDeviceAndTheState()
        {
            var r = MakeRig();
            try
            {
                r.Overlay.SetLabels("en", Handedness.Right, true, Sony);
                Assert.That(r.Hint.text, Is.EqualTo("Options to close"));
                r.Overlay.SetPadNavigation(true, 0);
                Assert.That(r.Hint.text, Is.EqualTo("Cross: select · Circle: close"));
                r.Overlay.ShowControls(true);
                Assert.That(r.Hint.text, Is.EqualTo("Circle: back"));
                r.Overlay.ShowControls(false);
                Assert.That(r.Hint.text, Is.EqualTo("Cross: select · Circle: close"));
                r.Overlay.SetLabels("fr", Handedness.Right, true, PadLabels.Xbox);
                Assert.That(r.Hint.text, Is.EqualTo("A : valider · B : fermer"));
                r.Overlay.ShowControls(true);
                Assert.That(r.Hint.text, Is.EqualTo("B : retour"));
                r.Overlay.SetPadNavigation(false, 0);
                Assert.That(r.Hint.text, Is.EqualTo("Menu pour fermer"), "the pointer's own hint again");
                r.Overlay.SetLabels("fr", Handedness.Right, false, PadLabels.Xbox);
                Assert.That(r.Hint.text, Is.EqualTo("Échap pour fermer"));
            }
            finally { Object.DestroyImmediate(r.Root); }
        }

        [Test]
        public void ABeachHasAnEnglishName_ThatIsNotTheFrenchOne()
        {
            var expected = new[] { "The evening shore", "The breakwater cove", "The big beach", "The milky sea" };
            for (int i = 0; i < 4; i++)
            {
                Assert.That(Strings.Get(Overlay.BeachKeys[i], "en"), Is.EqualTo(expected[i]));
                Assert.That(Strings.Get(Overlay.BeachKeys[i], "en"), Is.Not.EqualTo(Strings.Get(Overlay.BeachKeys[i], "fr")));
            }
            Assert.That(Strings.Get("title", "en"), Is.EqualTo("Laisse-le lisse"), "the app's own name is a name");
        }

        [Test]
        public void APartialOverlay_ToleratesPadNavigationWithMissingButtonsAndSelector()
        {
            var go = new GameObject("partial-pad");
            try
            {
                var o = go.AddComponent<Overlay>();
                typeof(Overlay).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(o, null);
                Assert.DoesNotThrow(() =>
                {
                    o.SetPadNavigation(true, 2); o.Navigate(Vector2Int.down); o.ShowControls(true); o.ShowControls(false);
                });
                Assert.That(o.Selected, Is.Null);
                Assert.That(o.ActivateSelected(), Is.False);
                Assert.That(o.Cancel(), Is.False);
                o.SetAlpha(0f);
                Assert.That(o.PadNavigation, Is.False);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void APartialOverlay_ToleratesEveryNullField()
        {
            var go = new GameObject("partial");
            try
            {
                var o = go.AddComponent<Overlay>();
                typeof(Overlay).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(o, null);
                Assert.DoesNotThrow(() =>
                {
                    o.SetLabels("fr", Handedness.Right, true, Sony);
                    o.ShowControls(true); o.ShowControls(false); o.ShowControls(true);
                    o.SetAlpha(0f);
                });
                Assert.That(o.ShowingControls, Is.False);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
