using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.UI;

namespace LaisseLeLisse.Editor
{
    /// <summary>Builds Beach.unity: the beach, the right hand under the camera, pickable pebbles, gestures, tongue, sounds, hints and the session.</summary>
    public static class BeachSceneBuilder
    {
        public const string ScenePath = "Assets/LaisseLeLisse/Scenes/Beach.unity";
        const string GeneratedDir = "Assets/LaisseLeLisse/Generated";
        const string HandsFbx = "Assets/FPCivilianArms/FPHands/FPArms_Bare-Male/meshes/FPArms_Bare-Male_LPR.fbx";
        const string IdleFbx = "Assets/FPCivilianArms/FPArms_Animations/CHANM_FPArms_Unarmed_Idle.fbx";
        const string GrabFbx = "Assets/FPCivilianArms/FPArms_Animations/CHANM_FPArms_Unarmed_Grab_SmallObject.fbx";

        [MenuItem("Laisse-le lisse/Build Beach Scene")]
        public static void Build()
        {
            EnvironmentBuilder.EnsureFolders();
            EnvironmentBuilder.EnableWaterSupport();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cameraGo = EnvironmentBuilder.AddCamera();
            var camera = cameraGo.GetComponent<Camera>();
            cameraGo.transform.LookAt(new Vector3(0f, 0.35f, 1.6f));   // sitting, looking a little more down at the sand within reach than the spike did
            var preset = BeachPresets.For(Beach.GreveDuSoir);
            EnvironmentBuilder.AddSun(preset);
            EnvironmentBuilder.AddSky();
            var island = EnvironmentBuilder.AddIsland();   // the island, the far shore and the lighthouse of the evening (plan 19)
            var sea = EnvironmentBuilder.AddWater(preset);
            var sand = EnvironmentBuilder.AddSand();
            var shore = EnvironmentBuilder.AddShoreWaves(preset, sea);
            var wetness = sand.gameObject.AddComponent<ShoreWetnessUpdater>();   // the swash leaves wet sand that dries (plan 6)
            wetness.Water = sea; wetness.Sand = sand;
            wetness.Film = AddShoreFilm();   // the swash sheet with its foam lace (plan 8)
            var surge = sea.gameObject.AddComponent<SeaSurge>();   // the sea comes and goes as one mass (plan 8c)
            surge.Water = sea;
            EnvironmentBuilder.AddAudio(cameraGo);
            PebbleWorkbenchBuilder.AddSkyFill();
            var sessionGo = new GameObject("Session");
            var materials = sessionGo.AddComponent<FoundMaterials>();   // the template of each look's recipe (plan 14)
            materials.Stone = PebbleWorkbenchBuilder.CreateTemplateMaterial();
            materials.Shell = PebbleWorkbenchBuilder.CreateShellTemplateMaterial();
            materials.Reveal = PebbleWorkbenchBuilder.CreateRevealTemplateMaterial();   // what polishing reveals (plan 21)
            materials.Glass = PebbleWorkbenchBuilder.CreateGlassTemplateMaterial();   // translucent sea glass (plan 21)
            materials.Spark = EnvironmentBuilder.SparkMaterial();   // the licked pebble's plankton sparks (plan 20)

            // The hand, under the camera, right hand only.
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HandRig.PrefabPath);
            var hand = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            hand.name = "Hand";
            var rig = hand.AddComponent<HandRig>();
            hand.AddComponent<WritesMotionVectors>();   // TAA trail behind the moving hand (2026-11-06)
            rig.IdleClip = Clip(IdleFbx);
            rig.GrabClip = Clip(GrabFbx);
            rig.SocketInset = 0f;   // scene values win over code defaults: keep both in step
            rig.ThumbSweepDegrees = 18f; rig.ThumbSweepPlusDegrees = 8f; rig.ThumbRestDegrees = 35f; rig.ThumbSweepAxis = Vector3.up;
            rig.Attach(cameraGo.transform);
            var skinProfile = EnvironmentBuilder.EnsureSkinProfile();
            foreach (var r in hand.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials)
                    if (m != null && m.HasProperty("_DiffusionProfileHash") && Mathf.RoundToInt(m.GetFloat("_MaterialID")) == (int)MaterialId.LitSSS)
                        EnvironmentBuilder.ApplySkinProfile(m, skinProfile);   // the hand's skin materials follow the profile asset

            // Pebbles within reach.
            var layoutGo = new GameObject("Pebbles");
            var layout = layoutGo.AddComponent<BeachLayout>();
            layout.Materials = materials;
            layout.Beach = Beach.GreveDuSoir;
            layout.MinZ = 0.5f; layout.MaxZ = 1.3f; layout.HalfWidth = 1.0f;   // the frame decides the near edge and the sides (by eye, 2026-11-10)

            var picker = cameraGo.AddComponent<FoundPicker>();
            picker.Camera = camera;
            var gestures = cameraGo.AddComponent<HoldGestures>();
            var readout = cameraGo.AddComponent<PullReadout>(); readout.Gestures = gestures;   // D: the lick pull diagnostic (plan 6c)
            cameraGo.AddComponent<StpRenderScaleApply>();   // inert unless the STP comparison app is given -renderLines (plan 19)
            cameraGo.AddComponent<FullScreenRenderSize>();   // full screen renders 800 lines up to 60 Hz, 720 above, scaled up (plan 7)

            // Tongue (plan 27): a skinned renderer; the mesh and its bones are made at runtime by Tongue.Awake (procedural), pink subsurface material.
            var tongueGo = new GameObject("Tongue");
            var tongueMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/LaisseLeLisse/Materials/Tongue.mat");
            if (tongueMat == null)
            {
                tongueMat = new Material(Shader.Find("HDRP/Lit")) { name = "Tongue" };
                tongueMat.SetFloat("_MaterialID", 0f);
                AssetDatabase.CreateAsset(tongueMat, "Assets/LaisseLeLisse/Materials/Tongue.mat");   // asset first: SetDiffusionProfile needs a persistent material
                HDMaterial.ValidateMaterial(tongueMat);
                EditorUtility.SetDirty(tongueMat);
            }
            EnvironmentBuilder.ApplySkinProfile(tongueMat, skinProfile);   // created or loaded: a regenerated profile has a new guid
            DressTongue(tongueMat);
            tongueGo.AddComponent<SkinnedMeshRenderer>().sharedMaterial = tongueMat;
            var tongue = tongueGo.AddComponent<Tongue>();
            tongueGo.AddComponent<WritesMotionVectors>();
            tongue.ContactRadiusRadians = 0.6f;   // scene value wins over the code default

            var soundGo = new GameObject("Sounds");
            soundGo.transform.SetParent(cameraGo.transform, false);
            soundGo.AddComponent<AudioSource>();
            var synth = soundGo.AddComponent<StrokeSound>();   // the synthesised fallback, behind HandSounds
            var sound = soundGo.AddComponent<HandSounds>();
            sound.Bank = SoundBankBuilder.Ensure(); sound.Synth = synth;
            sound.Ensure();   // the voices and the stroke loop are children of the saved scene (no Awake runs while building)

            var satchel = BuildSatchel(materials);

            var hints = BuildHints();
            var skipReadout = BuildSkipReadout();
            var fade = BuildFade();
            var title = BuildTitleCard();
            var overlay = BuildOverlay();

            // The dresser: one preset per beach, applied to the scene's sun, sky, sea and sand.
            var dresserGo = new GameObject("Dresser");
            var dresser = dresserGo.AddComponent<BeachDresser>();
            dresser.Sun = GameObject.Find("Sun")?.GetComponent<Light>();
            dresser.Volume = GameObject.Find("Post")?.GetComponent<Volume>();
            var fills = new System.Collections.Generic.List<Light>();   // the two fills the dresser scales at dusk (plan 19)
            foreach (var fillName in new[] { "SkyFill", "SandFill" })
            { var fill = GameObject.Find(fillName)?.GetComponent<Light>(); if (fill != null) fills.Add(fill); }
            dresser.Fills = fills.ToArray();
            dresser.Water = GameObject.Find("Sea")?.GetComponent<WaterSurface>();
            dresser.Sand = GameObject.Find("Sand")?.GetComponent<Renderer>();
            dresser.Island = island; dresser.Lamp = island.GetComponentInChildren<Lighthouse>(true);
            dresser.Ambient = cameraGo.GetComponent<AmbientBed>();
            dresser.Shore = shore; dresser.Wetness = wetness; dresser.Surge = surge;
            readout.Dresser = dresser;   // the evening's clock by hand (plan 19)
            EnsureProfileOverrides(dresser.Volume);

            var session = sessionGo.AddComponent<BeachSession>();
            session.Camera = camera; session.Hand = rig; session.Picker = picker; session.Gestures = gestures;
            session.Tongue = tongue; session.Sound = sound; session.Hints = hints; session.Skips = skipReadout; session.Layout = layout;
            session.Wrack = AddWrack();
            session.Dresser = dresser; session.Fade = fade; session.Title = title; session.Overlay = overlay;
            var satchelController = satchel.gameObject.AddComponent<SatchelController>();   // the bag's behaviour, carved out of the session (plan 13)
            satchelController.View = satchel; satchelController.Camera = camera; satchelController.Layout = layout;   // tipped out onto these pebbles
            session.Satchel = satchelController;
            session.Thrown = sessionGo.AddComponent<ThrownThings>();   // what the hand lets go of follows its path (plan 18)
            session.Stack = sessionGo.AddComponent<StackPhysics>();    // what falls off a pile is stepped here, only while it falls (plan 22)
            session.Rings = AddWaterRings(sessionGo.transform, session.Thrown, cameraGo.transform, dresser.Water != null ? dresser.Water.transform : null);   // a ring where it touches the water (plan 18)
            session.Shadow = AddLandingShadow(sessionGo.transform);   // where a thing on its way down will land (plan 22b)
            session.Postcard = AddPostcard(sessionGo);                 // P: the screen as a PNG, without any canvas (plan 24)
            session.Lives = AddSmallLives(sessionGo, session);        // sandhoppers, sanderlings, a sail and a hermit crab (plan 23)
            if (!sessionGo.TryGetComponent<SeaGaze>(out var gaze)) gaze = sessionGo.AddComponent<SeaGaze>();   // the eye goes out to sea while a stone skips (plan 18, amendment A)
            gaze.Volume = dresser.Volume; gaze.Thrown = session.Thrown; gaze.Rings = session.Rings;
            var lie = sessionGo.AddComponent<LieDown>();   // L lies the eye down to look at the sky (plan 25)
            lie.Camera = camera; lie.Volume = dresser.Volume; lie.Gaze = gaze; lie.Dresser = dresser; lie.Sun = dresser.Sun;
            lie.Muffle = cameraGo.GetComponent<AudioLowPassFilter>();
            session.Lie = lie;
            var passers = sessionGo.AddComponent<SkyPassers>();   // a gull by day, a shooting star by night, for the eye that lies down (plan 25)
            passers.Camera = camera; passers.GullMaterial = GullMaterial(); passers.StreakMaterial = StreakMaterial();
            session.Passers = passers;
            dresser.Gaze = gaze;   // each beach's far focus goes through the gaze (plan 20)
            AddStars(dresser);     // the star dome, its pass and the Milky Way's map (plan 25b)
            if (!sessionGo.TryGetComponent<SmokeTest>(out var smoke)) smoke = sessionGo.AddComponent<SmokeTest>();
            smoke.Session = session;

            EditorSceneManager.SaveScene(scene, ScenePath);
            Builder.ApplyBuildScenes();
            AssetDatabase.SaveAssets();
        }

        static AnimationClip Clip(string fbxPath)
        {
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(fbxPath))
                if (o is AnimationClip c && !c.name.StartsWith("__")) return c;
            return null;
        }

        /// <summary>An existing profile asset predates the GradientSky and Fog overrides: add them if missing.</summary>
        static void EnsureProfileOverrides(Volume volume)
        {
            if (volume == null || volume.sharedProfile == null) return;
            var profile = volume.sharedProfile;
            if (!profile.Has<GradientSky>()) { var g = EnvironmentBuilder.AddComponent<GradientSky>(profile); g.exposure.value = 0f; }   // AddComponent persists the sub-asset; a bare profile.Add is lost on save
            if (!profile.Has<Fog>()) { var f = EnvironmentBuilder.AddComponent<Fog>(profile); f.enabled.value = false; }
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
        }

        static Overlay BuildOverlay()
        {
            var canvasGo = new GameObject("Overlay");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 80;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            canvasGo.AddComponent<GraphicRaycaster>();
            var group = canvasGo.AddComponent<CanvasGroup>();
            group.alpha = 0f; group.interactable = false; group.blocksRaycasts = false;

            var panelGo = new GameObject("Panel");
            panelGo.transform.SetParent(canvasGo.transform, false);
            var prt = panelGo.AddComponent<RectTransform>();
            prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one; prt.offsetMin = prt.offsetMax = Vector2.zero;
            var panel = panelGo.AddComponent<Image>();
            panel.color = new Color(0f, 0f, 0f, 0.55f);

            var overlay = canvasGo.AddComponent<Overlay>();
            overlay.Group = group;
            overlay.Title = Label(canvasGo.transform, "Title", new Vector2(0.5f, 0.5f), new Vector2(0f, 230f), TextAnchor.MiddleCenter, 40);
            overlay.Title.rectTransform.sizeDelta = new Vector2(1000f, 70f);

            // The selection's plate (plan 26c): a sibling of the two groups, made before them so that it draws over the dark panel and under every button. Inactive until a controller leads the menu;
            // the overlay places and sizes it behind the selected button each frame.
            var selectorGo = new GameObject("Selector", typeof(RectTransform));
            selectorGo.transform.SetParent(canvasGo.transform, false);
            var selector = selectorGo.AddComponent<Image>();
            selector.color = new Color(1f, 1f, 1f, 0.22f); selector.raycastTarget = false;
            var srt = selector.rectTransform;
            srt.anchorMin = srt.anchorMax = srt.pivot = new Vector2(0.5f, 0.5f); srt.sizeDelta = new Vector2(404f, 60f);
            selectorGo.SetActive(false);
            overlay.Selector = selector;

            // Two states of one overlay (plan 26b): the menu's buttons, and the list of the controls. Each is a full-size group, so the children keep the canvas's centre as their origin.
            var menu = FullSizeGroup(canvasGo.transform, "Menu");
            overlay.MenuGroup = menu;
            overlay.BeachButtons = new[]
            {
                MakeButton(menu.transform, "Beach1", new Vector2(0f, 150f), 32),
                MakeButton(menu.transform, "Beach2", new Vector2(0f, 90f), 32),
                MakeButton(menu.transform, "Beach3", new Vector2(0f, 30f), 32),
                MakeButton(menu.transform, "Beach4", new Vector2(0f, -30f), 32),
            };
            overlay.LanguageButton = MakeButton(menu.transform, "Language", new Vector2(-200f, -110f), 26);
            overlay.HandButton = MakeButton(menu.transform, "Hand", new Vector2(200f, -110f), 26);
            overlay.PictureButton = MakeButton(menu.transform, "Picture", new Vector2(0f, -180f), 26);   // the fineness (plan 28): rows 70 px apart from here down
            overlay.ControlsButton = MakeButton(menu.transform, "Controls", new Vector2(0f, -250f), 26);
            overlay.QuitButton = MakeButton(menu.transform, "Quit", new Vector2(0f, -320f), 26);   // ends at -344; the credits' top is about -430 from the centre: clear

            var list = FullSizeGroup(canvasGo.transform, "ControlsList");
            overlay.ControlsGroup = list;
            // Two columns around the middle: what one does, right-aligned, ends 20 px left of it; with what, left-aligned, starts 20 px right of it. Same number of lines, so rows line up.
            // Hung from the top, under the title (by eye, 2026-11-25): centred on the middle, a fifteenth row climbed onto the title.
            overlay.ControlsWhat = Label(list.transform, "What", new Vector2(0.5f, 0.5f), Vector2.zero, TextAnchor.UpperRight, 22);
            overlay.ControlsWith = Label(list.transform, "With", new Vector2(0.5f, 0.5f), Vector2.zero, TextAnchor.UpperLeft, 22);
            foreach (var (t, pivotX, x) in new[] { (overlay.ControlsWhat, 1f, -20f), (overlay.ControlsWith, 0f, 20f) })
            {
                t.rectTransform.pivot = new Vector2(pivotX, 1f);
                t.rectTransform.sizeDelta = new Vector2(860f, 460f);   // the longest row is about 500 wide at 22 px; fifteen lines are about 430 high
                t.rectTransform.anchoredPosition = new Vector2(x, 185f);   // its top under the title (at +230); its foot at about -245, over the Back button (at -310)
                t.lineSpacing = 1.3f;
                t.verticalOverflow = VerticalWrapMode.Overflow;
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
            }
            overlay.BackButton = MakeButton(list.transform, "Back", new Vector2(0f, -310f), 26);

            overlay.Hint = Label(canvasGo.transform, "Hint", new Vector2(0.5f, 0f), new Vector2(0f, 40f), TextAnchor.LowerCenter, 20);
            overlay.Hint.color = new Color(1f, 1f, 1f, 0.6f);
            overlay.Credits = Label(canvasGo.transform, "Credits", new Vector2(0.5f, 0f), new Vector2(0f, 92f), TextAnchor.MiddleCenter, 15);   // three lines above the hint (plans 17 and 18c)
            overlay.Credits.lineSpacing = 1.25f;   // Josefin Sans sets its lines one em apart: too tight for three lines of small print
            overlay.Credits.color = new Color(1f, 1f, 1f, 0.45f); overlay.Credits.rectTransform.sizeDelta = new Vector2(1860f, 50f);   // the sounds line is 1613 wide in Josefin Sans (1600 wrapped its last name)
            overlay.Credits.verticalOverflow = VerticalWrapMode.Overflow;   // a third line, if the sounds line wraps on a narrow window, is never cut
            if (Object.FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<UnityEngine.EventSystems.EventSystem>();
                var module = es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
                AssignOverlayActions(module);
            }
            return overlay;
        }

        /// <summary>An empty full-size rectangle with a CanvasGroup: a state of the overlay (it hides, and stops answering, as one).</summary>
        static CanvasGroup FullSizeGroup(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            return go.AddComponent<CanvasGroup>();
        }

        public const string OverlayActionsPath = "Assets/LaisseLeLisse/Input/OverlayUI.inputactions";

        /// <summary>
        /// The UI module's actions (plan 24): the Input System's default UI map with the Gamepad and Joystick bindings taken out (a saved asset), so mouse and keyboard UI stay as they were
        /// and the pad's A never fires a selected button; the pad presses through <see cref="Overlay.ClickAt"/>. Submit and Cancel keep only the keyboard's usages.
        /// </summary>
        static void AssignOverlayActions(UnityEngine.InputSystem.UI.InputSystemUIInputModule module)
        {
            AssetDatabase.ImportAsset(OverlayActionsPath);
            var asset = AssetDatabase.LoadAssetAtPath<UnityEngine.InputSystem.InputActionAsset>(OverlayActionsPath);
            if (asset == null) throw new System.InvalidOperationException("missing " + OverlayActionsPath);
            UnityEngine.InputSystem.InputActionReference Ref(string action)
            {
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(OverlayActionsPath))
                    if (o is UnityEngine.InputSystem.InputActionReference r && r.action != null && r.action.name == action) return r;
                throw new System.InvalidOperationException("no reference for " + action);
            }
            module.actionsAsset = asset;
            module.point = Ref("Point"); module.move = Ref("Navigate"); module.submit = Ref("Submit"); module.cancel = Ref("Cancel");
            module.leftClick = Ref("Click"); module.rightClick = Ref("RightClick"); module.middleClick = Ref("MiddleClick"); module.scrollWheel = Ref("ScrollWheel");
            module.trackedDevicePosition = Ref("TrackedDevicePosition"); module.trackedDeviceOrientation = Ref("TrackedDeviceOrientation");
        }

        /// <summary>A framed word. Its label carries a <see cref="CapCentre"/>, so the capitals sit in the middle of the frame (plan 18c).</summary>
        public static Button MakeButton(Transform parent, string name, Vector2 offset, int fontSize)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = offset; rt.sizeDelta = new Vector2(380f, 48f);
            var image = go.AddComponent<Image>();
            image.color = Color.white;   // the tint carries the alpha: ColorTint multiplies the graphic colour
            var button = go.AddComponent<Button>();
            var colors = button.colors;
            colors.normalColor = new Color(1f, 1f, 1f, 0.06f); colors.highlightedColor = new Color(1f, 1f, 1f, 0.5f);
            colors.pressedColor = new Color(1f, 1f, 1f, 0.8f); colors.selectedColor = new Color(1f, 1f, 1f, 0.06f);
            button.colors = colors;
            var text = Label(go.transform, "Text", new Vector2(0.5f, 0.5f), Vector2.zero, TextAnchor.MiddleCenter, fontSize);
            text.rectTransform.sizeDelta = new Vector2(380f, 48f);
            // Not applied here: the shift depends on the canvas's scale, which in the Editor is the Game view's; the component measures when the app starts.
            text.gameObject.AddComponent<CapCentre>().CapHeightEm = UiFont.CapHeightEm(text.font);   // the capitals in the middle of the frame, at the canvas's real scale (measured again at run time)
            return button;
        }

        /// <summary>A leather bag on the sand to our right (by eye, 2026-11-05): body, lining, hinged flap, a collider to click.</summary>
        const string SatchelModel = "Assets/LaisseLeLisse/Models/Satchel.fbx";   // tools/blender/satchel.py
        const string SatchelPointsPath = "Assets/LaisseLeLisse/Models/Satchel.json";   // written by the same run
        const string SatchelTextures = "Assets/LaisseLeLisse/Textures/Satchel/";   // ambientCG, CC0 (CREDITS.md)

        /// <summary>
        /// The satchel (spec §3.6, §5): the Blender model of tools/blender/satchel.py (a soft leather bag with a canvas-lined
        /// cavity, a domed flap folding over the front with a strap tab and a brass buckle, side rings, a shoulder strap lying
        /// on the sand behind it), leather and canvas from ambientCG (CC0). 34 x 29 cm so the cavity holds three rows of three (plan 13); the hinge and the cavity floor come from
        /// Satchel.json, not from literals here.
        /// </summary>
        public static SatchelView BuildSatchel(FoundMaterials materials)
        {
            var leather = TexturedLit("SatchelLeather", "Leather033A", 3f, Color.white, 1f);
            var lining = TexturedLit("SatchelLining", "Fabric036", 6f, new Color(0.86f, 0.75f, 0.62f), 0.6f);   // warm canvas: the grey linen tinted
            var brass = Brass();

            var root = new GameObject("Satchel");
            const float x = 0.45f, z = 1.04f;   // a little further and toward the centre than 0.50 / 0.95: the grown bag sat cut by the frame's bottom edge (by eye, 2026-11-10)
            root.transform.position = new Vector3(x, SandRelief.Height(x, z) + 0.05f, z);
            root.transform.rotation = Quaternion.Euler(0f, -20f, 0f);

            // What tips when the bag is emptied (plan 13): body, lining and flap. The strap stays under the root, on the sand.
            var pivot = new GameObject("Tilt").transform;
            pivot.gameObject.AddComponent<WritesMotionVectors>();   // the bag tips and the flap swings: no TAA trail behind either
            pivot.SetParent(root.transform, false);

            var body = ModelPart("Body", pivot, new[] { leather, lining, brass });
            var bodyMesh = body.GetComponent<MeshFilter>().sharedMesh;
            // The bag's own shape, cavity included: a box around it took the clicks meant for the kept pebbles inside (review of plan 11).
            var bodyCollider = body.AddComponent<MeshCollider>();
            bodyCollider.sharedMesh = bodyMesh; bodyCollider.convex = false;
            ModelPart("Strap", root.transform, new[] { leather });

            var slots = new GameObject("Lining").transform;
            slots.SetParent(pivot, false);
            var points = ModelPoints();
            // On the cavity floor (+1 mm) and one row pitch toward the front: with the cavity centred on the root, the three rows lie at -0.075, 0, +0.075.
            slots.localPosition = new Vector3(0f, points.floor + 0.001f, -SatchelLogic.RowPitch);

            var hinge = new GameObject("Hinge").transform;
            hinge.SetParent(pivot, false);
            hinge.localPosition = new Vector3(points.hinge[0], points.hinge[1], points.hinge[2]);   // the back-top edge: the Flap mesh's origin (satchel.py HINGE)
            ModelPart("Flap", hinge, new[] { leather, brass });

            var view = root.AddComponent<SatchelView>();
            view.Hinge = hinge; view.Lining = slots; view.BodyCollider = bodyCollider; view.TiltPivot = pivot; view.Materials = materials;
            view.TextureSize = 256; view.FlapOpenDegrees = 110f;
            return view;
        }

        /// <summary>What satchel.py writes next to the FBX: the hinge and the cavity floor, Unity axes, metres, relative to the satchel root.</summary>
        [System.Serializable] sealed class SatchelModelPoints { public float[] hinge; public float floor; }

        static SatchelModelPoints ModelPoints()
        {
            var text = AssetDatabase.LoadAssetAtPath<TextAsset>(SatchelPointsPath);
            if (text == null) throw new System.InvalidOperationException("No " + SatchelPointsPath + ": run tools/blender/satchel.py");
            var points = JsonUtility.FromJson<SatchelModelPoints>(text.text);
            if (points == null || points.hinge == null || points.hinge.Length != 3) throw new System.InvalidOperationException(SatchelPointsPath + " has no hinge");
            return points;
        }

        static GameObject ModelPart(string name, Transform parent, Material[] materials)
        {
            Mesh mesh = null;
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(SatchelModel)) if (o is Mesh m && m.name == name) mesh = m;
            if (mesh == null) throw new System.InvalidOperationException("No mesh " + name + " in " + SatchelModel + ": run tools/blender/satchel.py");
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = materials;
            return go;
        }

        /// <summary>HDRP/Lit with an ambientCG set (Color, NormalGL, the Mask packed by tools/pack_mask.py), tiled per metre of UV.</summary>
        static Material TexturedLit(string name, string set, float tiling, Color tint, float normalScale)
        {
            var baseMap = Texture(SatchelTextures + set + "_Color.jpg", false, true);
            var normal = Texture(SatchelTextures + set + "_NormalGL.jpg", true, false);
            var mask = Texture(SatchelTextures + set + "_Mask.png", false, false);
            string path = EnvironmentBuilder.MaterialsDir + "/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool created = mat == null;
            if (created) mat = new Material(Shader.Find("HDRP/Lit")) { name = name };
            mat.SetColor("_BaseColor", tint);
            mat.SetTexture("_BaseColorMap", baseMap);
            mat.SetTexture("_NormalMap", normal);
            mat.SetFloat("_NormalScale", normalScale);
            mat.SetTexture("_MaskMap", mask);
            mat.SetFloat("_SmoothnessRemapMin", 0f); mat.SetFloat("_SmoothnessRemapMax", 0.8f);
            mat.SetTextureScale("_BaseColorMap", new Vector2(tiling, tiling));   // HDRP Lit tiles every map with the base map's ST
            HDMaterial.ValidateMaterial(mat);
            if (created) AssetDatabase.CreateAsset(mat, path); else EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material Brass()
        {
            string path = EnvironmentBuilder.MaterialsDir + "/SatchelBrass.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool created = mat == null;
            if (created) mat = new Material(Shader.Find("HDRP/Lit")) { name = "SatchelBrass" };
            mat.SetColor("_BaseColor", new Color(0.72f, 0.55f, 0.28f));
            mat.SetFloat("_Metallic", 1f);
            mat.SetFloat("_Smoothness", 0.55f);   // worn, not polished
            HDMaterial.ValidateMaterial(mat);
            if (created) AssetDatabase.CreateAsset(mat, path); else EditorUtility.SetDirty(mat);
            return mat;
        }

        static Texture2D Texture(string path, bool normalMap, bool sRGB)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null) throw new System.InvalidOperationException("Missing texture " + path);
            var type = normalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (importer.textureType != type || importer.sRGBTexture != sRGB)
            {
                importer.textureType = type; importer.sRGBTexture = sRGB;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>The tongue's skin (plan 27): the generated maps and the look's numbers on its material, every build (an asset keeps the values of the day it was made).</summary>
        public static void DressTongue(Material mat)
        {
            if (mat == null) return;
            TongueSkinBuilder.Ensure(out var color, out var normal, out var mask);
            mat.SetTexture("_BaseColorMap", color);
            mat.SetTexture("_NormalMap", normal);
            mat.SetTexture("_MaskMap", mask);
            mat.SetFloat("_MaterialID", 0f);                       // subsurface scattering, as the hand
            mat.SetFloat("_TransmissionEnable", 1f);
            TongueLook.Write(mat);
            HDMaterial.ValidateMaterial(mat);                      // the keywords of the maps and of the coat
            EditorUtility.SetDirty(mat);
        }

        /// <summary>
        /// The real sky's stars (plan 25b): a "Stars" object with the dome (the catalogue, the stars' material) and a global custom pass volume
        /// at AfterOpaqueAndSky (HDRP runs it after its sky and before its cloud layer) holding the pass that draws the dome; the dresser
        /// is given the dome and the Milky Way's cube. Returns the dome.
        /// </summary>
        public static StarDome AddStars(BeachDresser dresser)
        {
            var go = new GameObject("Stars");
            var dome = go.AddComponent<StarDome>();
            dome.Catalog = SkyAssets.Catalog();
            dome.Material = SkyAssets.EnsureStarsMaterial();
            var volume = go.AddComponent<CustomPassVolume>();
            volume.isGlobal = true;
            volume.injectionPoint = CustomPassInjectionPoint.AfterOpaqueAndSky;
            var pass = (StarsPass)volume.AddPassOfType(typeof(StarsPass));
            pass.Dome = dome;
            pass.name = "Stars";
            pass.clearFlags = ClearFlag.None;   // the camera's colour and depth are the pass's targets (the default)
            if (dresser != null) { dresser.Stars = dome; dresser.MilkyWay = SkyAssets.EnsureMilkyWay(); }
            return dome;
        }

        /// <summary>
        /// The swash sheet (plan 8): transparent HDRP/Lit, a faint sheen and a foam lace, its base map written at runtime
        /// by <see cref="ShoreFilmView"/>. Values by eye, 2026-11-06 (sitting captures).
        /// </summary>
        public static ShoreFilmView AddShoreFilm()
        {
            string path = EnvironmentBuilder.MaterialsDir + "/ShoreFilm.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool created = mat == null;
            if (created) mat = new Material(Shader.Find("HDRP/Lit")) { name = "ShoreFilm" };
            HDMaterial.SetSurfaceType(mat, true);
            mat.SetFloat("_BlendMode", 0f);   // alpha blending (HDRP BlendMode.Alpha; the enum is internal)
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0.9f);
            mat.SetFloat("_EnableBlendModePreserveSpecularLighting", 0f);   // the specular fades with the sheet's opacity (see ShoreFilm.SheetAlpha)
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_EnableFogOnTransparent", 1f);
            HDMaterial.ValidateMaterial(mat);
            if (created) AssetDatabase.CreateAsset(mat, path); else EditorUtility.SetDirty(mat);

            var go = new GameObject("ShoreFilm");
            go.AddComponent<MeshFilter>();   // built at runtime by ShoreFilmView.Awake, like the sand's own relief
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var view = go.AddComponent<ShoreFilmView>();

            // The plankton's light (plan 20): a child two millimetres over the film, additive and unlit, sharing the film's mesh
            // (the view assigns it at run time) and off until the night turns it on.
            var glow = new GameObject("ShoreGlow");
            glow.transform.SetParent(go.transform, false);
            glow.transform.localPosition = new Vector3(0f, 0.002f, 0f);
            glow.AddComponent<MeshFilter>();
            var gr = glow.AddComponent<MeshRenderer>();
            gr.sharedMaterial = GlowMaterial();
            gr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            gr.enabled = false;
            view.GlowRenderer = gr;
            return view;
        }

        /// <summary>HDRP/Unlit, transparent, additive, black: only its emissive map shows, written by <see cref="ShoreFilmView"/>. Made the way the lamp's is.</summary>
        public static Material GlowMaterial()
        {
            string path = EnvironmentBuilder.MaterialsDir + "/ShoreGlow.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool created = mat == null;
            if (created) mat = new Material(Shader.Find("HDRP/Unlit")) { name = "ShoreGlow" };
            HDMaterial.SetSurfaceType(mat, true);
            mat.SetFloat("_BlendMode", 1f);   // additive (HDRP BlendMode.Additive; the enum is internal)
            mat.SetColor("_UnlitColor", Color.black);
            mat.SetTexture("_EmissiveColorMap", PebbleWorkbenchBuilder.Placeholder("PlaceholderWhite", new Color32(255, 255, 255, 255), false));   // keeps the keyword in builds; the view binds the glow
            HDMaterial.SetEmissiveColor(mat, Color.white);
            mat.SetFloat("_EmissiveExposureWeight", 1f);
            mat.SetFloat("_DoubleSidedEnable", 0f);
            mat.SetFloat("_EnableFogOnTransparent", 0f);
            HDMaterial.ValidateMaterial(mat);
            if (created) AssetDatabase.CreateAsset(mat, path); else EditorUtility.SetDirty(mat);
            return mat;
        }

        const string RingMaterialPath = GeneratedDir + "/WaterRing.mat", RingTexturePath = GeneratedDir + "/WaterRing.png";

        /// <summary>
        /// The rings' pool (plan 18): a child of the session's object, not of the sea, which moves. Its material and base map are
        /// assets in Generated/, made here; Ensure runs so the pool's quads are saved in the scene, then the shared quad is let go:
        /// a mesh made in memory would be embedded in the scene, and Awake makes it again.
        /// </summary>
        static WaterRings AddWaterRings(Transform parent, ThrownThings source, Transform eye, Transform sea)
        {
            var go = new GameObject("WaterRings");
            go.transform.SetParent(parent, false);
            var rings = go.AddComponent<WaterRings>();
            rings.Material = EnsureRingMaterial();
            rings.Tint = new Color(1f, 0.96f, 0.88f, 1f);   // warm white: the cold white read blue against the sunset
            rings.Source = source;
            rings.Eye = eye;
            rings.Sea = sea;
            rings.Ensure();
            rings.ReleaseMesh();
            return rings;
        }

        /// <summary>HDRP/Unlit, transparent, alpha blended, double-sided, white, the ring as its base map; created or refreshed in place.</summary>
        static Material EnsureRingMaterial()
        {
            System.IO.Directory.CreateDirectory(GeneratedDir);
            var map = WriteRingTexture();
            var mat = AssetDatabase.LoadAssetAtPath<Material>(RingMaterialPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("HDRP/Unlit")) { name = "WaterRing" };
                ConfigureRingMaterial(mat, map);
                AssetDatabase.CreateAsset(mat, RingMaterialPath);
                AssetDatabase.SaveAssetIfDirty(mat);
                return mat;
            }
            // Configured on a scratch copy first: the asset is touched and saved only when the result differs (a rebuild leaves git clean).
            var probe = new Material(mat);
            try
            {
                ConfigureRingMaterial(probe, map);
                if (RingSignature(probe) == RingSignature(mat)) return mat;
            }
            finally { Object.DestroyImmediate(probe); }
            ConfigureRingMaterial(mat, map);
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssetIfDirty(mat);
            return mat;
        }

        /// <summary>What a configured ring material is, as text: shader, queue, keywords, the floats and colours the setup writes, the map.</summary>
        static string RingSignature(Material m)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(m.shader != null ? m.shader.name : "-").Append('|').Append(m.renderQueue).Append('|');
            var keywords = new System.Collections.Generic.List<string>(m.shaderKeywords); keywords.Sort();
            sb.Append(string.Join(",", keywords));
            foreach (var f in new[] { "_SurfaceType", "_BlendMode", "_DoubleSidedEnable", "_CullMode", "_CullModeForward", "_ZWrite", "_SrcBlend", "_DstBlend", "_EnableFogOnTransparent" })
                sb.Append('|').Append(m.HasProperty(f) ? m.GetFloat(f).ToString("R") : "-");
            foreach (var c in new[] { "_UnlitColor", "_BaseColor" }) sb.Append('|').Append(m.HasProperty(c) ? m.GetColor(c).ToString("F4") : "-");
            foreach (var t in new[] { "_UnlitColorMap", "_BaseColorMap" }) sb.Append('|').Append(m.HasProperty(t) && m.GetTexture(t) != null ? AssetDatabase.GetAssetPath(m.GetTexture(t)) : "-");
            return sb.ToString();
        }

        /// <summary>Public so a check can run it on a material that is not saved.</summary>
        public static void ConfigureRingMaterial(Material mat, Texture map)
        {
            HDMaterial.SetSurfaceType(mat, true);
            mat.SetFloat("_BlendMode", 0f);   // alpha blending (HDRP BlendMode.Alpha; the enum is internal)
            mat.SetColor("_UnlitColor", Color.white);
            mat.SetColor("_BaseColor", Color.white);   // the alpha comes per ring, from a property block
            mat.SetTexture("_UnlitColorMap", map);
            mat.SetTexture("_BaseColorMap", map);
            mat.SetFloat("_DoubleSidedEnable", 1f);
            mat.SetFloat("_CullMode", (float)UnityEngine.Rendering.CullMode.Off);
            HDMaterial.ValidateMaterial(mat);
        }

        /// <summary>RingTexture() as a PNG with alpha, written only when its bytes differ (git stays clean), imported with mips, clamped, uncompressed.</summary>
        static Texture2D WriteRingTexture()
        {
            var tex = WaterRings.RingTexture();
            byte[] bytes = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);
            if (!System.IO.File.Exists(RingTexturePath) || !System.Linq.Enumerable.SequenceEqual(System.IO.File.ReadAllBytes(RingTexturePath), bytes))
            {
                System.IO.File.WriteAllBytes(RingTexturePath, bytes);
                AssetDatabase.ImportAsset(RingTexturePath, ImportAssetOptions.ForceUpdate);
            }
            var importer = (TextureImporter)AssetImporter.GetAtPath(RingTexturePath);
            if (importer == null) { AssetDatabase.ImportAsset(RingTexturePath, ImportAssetOptions.ForceUpdate); importer = (TextureImporter)AssetImporter.GetAtPath(RingTexturePath); }
            if (!importer.sRGBTexture || !importer.alphaIsTransparency || !importer.mipmapEnabled || importer.wrapMode != TextureWrapMode.Clamp
                || importer.textureCompression != TextureImporterCompression.Uncompressed || importer.alphaSource != TextureImporterAlphaSource.FromInput)
            {
                importer.sRGBTexture = true;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(RingTexturePath);
        }

        // ---- the small lives (plan 23) ----

        const string LivesDir = GeneratedDir + "/Lives";

        /// <summary>The creatures' materials, made by <see cref="EnsureLifeMaterials"/>.</summary>
        struct LifeMaterials
        {
            public Material Sandhopper, BirdBody, BirdDark, CrabClaw, CrabLeg, CrabEye, SailCloth, SailHull;
        }

        /// <summary>
        /// The four creatures and their orchestrator, on the Session object. Materials are assigned first and each pool's <c>Ensure()</c> runs after, so the
        /// children saved in the scene carry them (and Ensure puts them on the renderers every time it runs); then the meshes made in memory are let go, as the
        /// rings' are, since a mesh made here would be embedded in the scene and Awake makes it again.
        /// The Session object sits at the origin, unrotated and unscaled: the sail's child is posed in WORLD space (its coordinates take the eye as the origin), so this
        /// object must stay there.
        /// </summary>
        static SmallLives AddSmallLives(GameObject host, BeachSession session)
        {
            var m = EnsureLifeMaterials();
            var lives = host.AddComponent<SmallLives>();
            lives.Session = session;
            lives.Hoppers = host.AddComponent<Sandhoppers>();
            lives.Hoppers.Material = m.Sandhopper;
            lives.Hoppers.Ensure(); lives.Hoppers.ReleaseMesh();
            lives.Birds = host.AddComponent<Sanderlings>();
            lives.Birds.Body = m.BirdBody; lives.Birds.Dark = m.BirdDark;
            var bank = SoundBankBuilder.Ensure();
            lives.Birds.Calls = bank.SanderlingCalls; lives.Birds.Flush = bank.SanderlingFlush;   // the calls (plan 23b); empty arrays are silence
            lives.Birds.Ensure(); lives.Birds.ReleaseMeshes();
            lives.Sail = host.AddComponent<Sail>();   // its child "Sail" lives here, at the origin: see above
            lives.Sail.Hull = m.SailHull; lives.Sail.Cloth = m.SailCloth;
            lives.Sail.Ensure(); lives.Sail.ReleaseMesh();
            lives.Hermit = host.AddComponent<Hermit>();
            lives.Hermit.Session = session;
            lives.Hermit.Body = host.AddComponent<HermitBody>();   // binds to a shell at a tide's start: its materials are read then
            lives.Hermit.Body.Shell = m.CrabClaw; lives.Hermit.Body.Leg = m.CrabLeg; lives.Hermit.Body.Eye = m.CrabEye;
            // The peaks and the evening's clock are wired by SmallLives.Wire at runtime (the dresser may be null in tests).
            return lives;
        }

        /// <summary>The eight materials under Generated/Lives, HDRP/Lit, each with its motion vectors on (small fast things under TAA); made or refreshed in place.</summary>
        static LifeMaterials EnsureLifeMaterials()
        {
            System.IO.Directory.CreateDirectory(LivesDir);
            var bird = WriteLifeTexture("BirdBody", BirdBodyPixels());
            var leg = WriteLifeTexture("CrabLeg", CrabLegPixels());
            return new LifeMaterials
            {
                Sandhopper = LifeMaterial("Sandhopper", new Color(0.40f, 0.38f, 0.34f), 0.72f),   // by eye (2026-11-20): grey and glossy, a little darker than any sand, or it vanished into it
                BirdBody = LifeMaterial("BirdBody", Color.white, 0.25f, bird),
                BirdDark = LifeMaterial("BirdDark", new Color(0.04f, 0.04f, 0.04f), 0.5f),
                CrabClaw = LifeMaterial("CrabClaw", new Color(0.42f, 0.13f, 0.07f), 0.35f),
                CrabLeg = LifeMaterial("CrabLeg", Color.white, 0.35f, leg),
                CrabEye = LifeMaterial("CrabEye", new Color(0.02f, 0.02f, 0.02f), 0.9f),
                SailCloth = LifeMaterial("SailCloth", Color.white, 0.2f, null, doubleSided: true),
                SailHull = LifeMaterial("SailHull", new Color(0.06f, 0.07f, 0.09f), 0.4f),
            };
        }

        /// <summary>The gull (plan 25): matte white-grey, HDRP/Lit, motion vectors on; lit by the scene like anything else (no exposure compensation of its own). Generated/Lives/GullBody.mat.</summary>
        static Material GullMaterial()
        {
            System.IO.Directory.CreateDirectory(LivesDir);
            return LifeMaterial("GullBody", new Color(0.82f, 0.84f, 0.86f), 0.1f, null, doubleSided: true);
        }

        /// <summary>The shooting star's streak (plan 25), after LickSparks' recipe: HDRP/Unlit, additive, black base, the soft glow as its emissive map, exposure weight 1. The emissive value is written per frame by SkyPassers. Generated/Lives/ShootingStar.mat.</summary>
        static Material StreakMaterial()
        {
            System.IO.Directory.CreateDirectory(LivesDir);
            string path = LivesDir + "/ShootingStar.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool created = mat == null;
            if (created) mat = new Material(Shader.Find("HDRP/Unlit")) { name = "ShootingStar" };
            HDMaterial.SetSurfaceType(mat, true);
            mat.SetFloat("_BlendMode", 1f);   // additive
            mat.SetColor("_UnlitColor", Color.black);
            mat.SetTexture("_EmissiveColorMap", EnvironmentBuilder.LampGlow());
            HDMaterial.SetEmissiveColor(mat, Color.white);
            mat.SetFloat("_EmissiveExposureWeight", 1f);
            mat.SetFloat("_DoubleSidedEnable", 1f);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_EnableFogOnTransparent", 0f);
            HDMaterial.ValidateMaterial(mat);
            if (created) AssetDatabase.CreateAsset(mat, path); else EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssetIfDirty(mat);
            return mat;
        }

        static Material LifeMaterial(string name, Color colour, float smoothness, Texture2D map = null, bool doubleSided = false)
        {
            string path = LivesDir + "/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool created = mat == null;
            if (created) mat = new Material(Shader.Find("HDRP/Lit")) { name = name };
            mat.SetColor("_BaseColor", colour);
            mat.SetTexture("_BaseColorMap", map);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_DoubleSidedEnable", doubleSided ? 1f : 0f);
            HDMaterial.ValidateMaterial(mat);
            WritesMotionVectors.Enable(mat);   // after validation, which turns the pass off
            if (created) AssetDatabase.CreateAsset(mat, path); else EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssetIfDirty(mat);
            return mat;
        }

        /// <summary>
        /// 1 x 64, from the belly (uv.y 0) to the back (uv.y 1): a sanderling in winter, by eye (2026-11-20): white below, a soft edge at the
        /// flank, pale grey above, with a darker line where the folded wing's shoulder shows.
        /// </summary>
        static Color32[] BirdBodyPixels()
        {
            var px = new Color32[64];
            var belly = new Color(0.93f, 0.93f, 0.91f); var back = new Color(0.66f, 0.66f, 0.64f); var shoulder = new Color(0.33f, 0.33f, 0.33f);
            for (int i = 0; i < 64; i++)
            {
                float y = i / 63f;
                var c = Color.Lerp(belly, back, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.52f, 0.66f, y)));
                float band = 1f - Mathf.Clamp01(Mathf.Abs(y - 0.71f) / 0.035f);
                px[i] = Color.Lerp(c, shoulder, 0.8f * band);
            }
            return px;
        }

        /// <summary>1 x 64 along uv.y: four bands, orange and dark red-brown.</summary>
        static Color32[] CrabLegPixels()
        {
            var px = new Color32[64];
            var orange = new Color(0.78f, 0.36f, 0.14f); var dark = new Color(0.45f, 0.14f, 0.08f);
            for (int i = 0; i < 64; i++) px[i] = (i / 16) % 2 == 0 ? orange : dark;
            return px;
        }

        /// <summary>A 1 x 64 PNG in Generated/Lives, written only when its bytes differ, imported uncompressed, clamped, sRGB, with mips.</summary>
        static Texture2D WriteLifeTexture(string name, Color32[] pixels)
        {
            string path = LivesDir + "/" + name + ".png";
            var tex = new Texture2D(1, pixels.Length, TextureFormat.RGBA32, false);
            tex.SetPixels32(pixels);
            byte[] bytes = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);
            if (!System.IO.File.Exists(path) || !System.Linq.Enumerable.SequenceEqual(System.IO.File.ReadAllBytes(path), bytes))
            {
                System.IO.File.WriteAllBytes(path, bytes);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null) { AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate); importer = (TextureImporter)AssetImporter.GetAtPath(path); }
            if (!importer.sRGBTexture || !importer.mipmapEnabled || importer.wrapMode != TextureWrapMode.Clamp || importer.textureCompression != TextureImporterCompression.Uncompressed || importer.npotScale != TextureImporterNPOTScale.None)
            {
                importer.sRGBTexture = true;
                importer.mipmapEnabled = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        const string ShadowMaterialPath = GeneratedDir + "/LandingShadow.mat", ShadowTexturePath = GeneratedDir + "/LandingShadowMap.png", ShadowMeshPath = GeneratedDir + "/LandingShadowQuad.asset";

        /// <summary>The landing shadow (plan 22b): a child of the session's object, a flat 1 x 1 quad with no collider, drawn unlit and black, off until shown.</summary>
        static LandingShadow AddLandingShadow(Transform parent)
        {
            var go = new GameObject("LandingShadow");
            go.transform.SetParent(parent, false);
            var shadow = go.AddComponent<LandingShadow>();
            var quad = new GameObject("Quad");
            quad.transform.SetParent(go.transform, false);
            quad.AddComponent<MeshFilter>().sharedMesh = EnsureShadowMesh();
            var renderer = quad.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = EnsureShadowMaterial();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            renderer.enabled = false;   // nothing is drawn until the session shows it
            shadow.Quad = renderer;
            return shadow;
        }

        static Mesh EnsureShadowMesh()
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(ShadowMeshPath);
            if (mesh != null) return mesh;
            System.IO.Directory.CreateDirectory(GeneratedDir);
            mesh = LandingShadow.FlatQuad();
            AssetDatabase.CreateAsset(mesh, ShadowMeshPath);
            return mesh;
        }

        /// <summary>HDRP/Unlit, transparent, alpha blended, black, ZWrite off, the falloff as its base map; created or refreshed in place (as the rings').</summary>
        static Material EnsureShadowMaterial()
        {
            System.IO.Directory.CreateDirectory(GeneratedDir);
            var map = WriteShadowTexture();
            var mat = AssetDatabase.LoadAssetAtPath<Material>(ShadowMaterialPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("HDRP/Unlit")) { name = "LandingShadow" };
                ConfigureShadowMaterial(mat, map);
                AssetDatabase.CreateAsset(mat, ShadowMaterialPath);
                AssetDatabase.SaveAssetIfDirty(mat);
                return mat;
            }
            var probe = new Material(mat);
            try
            {
                ConfigureShadowMaterial(probe, map);
                if (RingSignature(probe) == RingSignature(mat)) return mat;
            }
            finally { Object.DestroyImmediate(probe); }
            ConfigureShadowMaterial(mat, map);
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssetIfDirty(mat);
            return mat;
        }

        /// <summary>Public so a check can run it on a material that is not saved.</summary>
        public static void ConfigureShadowMaterial(Material mat, Texture map)
        {
            HDMaterial.SetSurfaceType(mat, true);
            mat.SetFloat("_BlendMode", 0f);   // alpha blending
            var black = new Color(0f, 0f, 0f, LandingShadowLogic.MaxAlpha);   // the alpha is per frame, from a property block
            mat.SetColor("_UnlitColor", black);
            mat.SetColor("_BaseColor", black);
            mat.SetTexture("_UnlitColorMap", map);
            mat.SetTexture("_BaseColorMap", map);
            mat.SetFloat("_DoubleSidedEnable", 1f);
            mat.SetFloat("_CullMode", (float)UnityEngine.Rendering.CullMode.Off);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_EnableFogOnTransparent", 0f);
            HDMaterial.ValidateMaterial(mat);
        }

        /// <summary>LandingShadow.FalloffTexture() as a PNG with alpha, written only when its bytes differ, imported uncompressed and clamped.</summary>
        static Texture2D WriteShadowTexture()
        {
            var tex = LandingShadow.FalloffTexture();
            byte[] bytes = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);
            if (!System.IO.File.Exists(ShadowTexturePath) || !System.Linq.Enumerable.SequenceEqual(System.IO.File.ReadAllBytes(ShadowTexturePath), bytes))
            {
                System.IO.File.WriteAllBytes(ShadowTexturePath, bytes);
                AssetDatabase.ImportAsset(ShadowTexturePath, ImportAssetOptions.ForceUpdate);
            }
            var importer = (TextureImporter)AssetImporter.GetAtPath(ShadowTexturePath);
            if (importer == null) { AssetDatabase.ImportAsset(ShadowTexturePath, ImportAssetOptions.ForceUpdate); importer = (TextureImporter)AssetImporter.GetAtPath(ShadowTexturePath); }
            if (!importer.sRGBTexture || !importer.alphaIsTransparency || !importer.mipmapEnabled || importer.wrapMode != TextureWrapMode.Clamp
                || importer.textureCompression != TextureImporterCompression.Uncompressed || importer.alphaSource != TextureImporterAlphaSource.FromInput)
            {
                importer.sRGBTexture = true;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(ShadowTexturePath);
        }

        /// <summary>The strand of weed and debris (plan 16): its mesh is laid at runtime by <see cref="WrackLine"/> with each tide.</summary>
        static WrackLine AddWrack()
        {
            var go = new GameObject("Wrack");
            go.AddComponent<MeshFilter>();
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = WrackAssets.EnsureMaterial();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            r.receiveShadows = true;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
            return go.AddComponent<WrackLine>();
        }

        static TitleCard BuildTitleCard()
        {
            var canvasGo = new GameObject("TitleCard");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 90;   // under the fade
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            var group = canvasGo.AddComponent<CanvasGroup>();
            group.alpha = 0f; group.interactable = false; group.blocksRaycasts = false;
            var text = Label(canvasGo.transform, "Title", new Vector2(0.5f, 0.5f), Vector2.zero, TextAnchor.MiddleCenter, 56);
            text.color = new Color(1f, 1f, 1f, 0.9f);
            text.rectTransform.sizeDelta = new Vector2(1200f, 100f);
            var card = canvasGo.AddComponent<TitleCard>();
            card.Label = text; card.Group = group;
            return card;
        }

        /// <summary>The postcard (plan 24) and its veil: a full-screen white image on its own canvas above every other, alpha 0, raycasts off.</summary>
        static Postcard AddPostcard(GameObject sessionGo)
        {
            if (!sessionGo.TryGetComponent<Postcard>(out var postcard)) postcard = sessionGo.AddComponent<Postcard>();
            var canvasGo = new GameObject("PostcardVeil");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 200;   // above the fade (100) and everything else
            var group = canvasGo.AddComponent<CanvasGroup>();
            group.alpha = 0f; group.blocksRaycasts = false; group.interactable = false;
            canvasGo.SetActive(false);   // drawn only while the veil shows (Postcard turns it on)
            var imageGo = new GameObject("White");
            imageGo.transform.SetParent(canvasGo.transform, false);
            var rt = imageGo.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            var image = imageGo.AddComponent<Image>();
            image.color = Color.white; image.raycastTarget = false;
            postcard.Veil = group;
            return postcard;
        }

        static ScreenFade BuildFade()
        {
            var canvasGo = new GameObject("Fade");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var imageGo = new GameObject("Black");
            imageGo.transform.SetParent(canvasGo.transform, false);
            var rt = imageGo.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            var image = imageGo.AddComponent<Image>();
            image.color = new Color(0f, 0f, 0f, 0f);
            image.raycastTarget = false;
            image.enabled = false;
            var fade = canvasGo.AddComponent<ScreenFade>();
            fade.Black = image;
            return fade;
        }

        static Hints BuildHints()
        {
            var canvasGo = new GameObject("Hints");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            var group = canvasGo.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false; group.blocksRaycasts = false;
            var hints = canvasGo.AddComponent<Hints>();
            hints.Group = group;
            hints.Left = OnTheSand(Label(canvasGo.transform, "Left", new Vector2(0f, 0f), new Vector2(60f, 50f), TextAnchor.LowerLeft));
            hints.Right = OnTheSand(Label(canvasGo.transform, "Right", new Vector2(1f, 0f), new Vector2(-60f, 50f), TextAnchor.LowerRight));
            return hints;
        }

        /// <summary>The skip line (plan 18b): its own canvas, because the hints' group is faded by <see cref="Hints"/>; one soft line, bottom centre.</summary>
        public static SkipReadout BuildSkipReadout()
        {
            var canvasGo = new GameObject("SkipLine");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            var group = canvasGo.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false; group.blocksRaycasts = false;
            var readout = canvasGo.AddComponent<SkipReadout>();
            readout.Group = group;
            readout.Label = OnTheSand(Label(canvasGo.transform, "Line", new Vector2(0.5f, 0f), new Vector2(0f, 50f), TextAnchor.LowerCenter));
            ((RectTransform)readout.Label.transform).sizeDelta = new Vector2(900f, 60f);
            return readout;
        }

        /// <summary>
        /// A word that lies straight on the picture, with nothing dark behind it (the hints, the skip line): a soft dark edge all
        /// round, or thin white letters are lost on the pale sand of the two day beaches (plan 18c, seen in play on la grande plage).
        /// </summary>
        public static Text OnTheSand(Text text)
        {
            var edge = text.gameObject.AddComponent<Outline>();
            edge.effectColor = new Color(0f, 0f, 0f, SandEdgeAlpha);
            edge.effectDistance = new Vector2(SandEdgeUnits, -SandEdgeUnits);
            edge.useGraphicAlpha = true;   // it fades with the word
            return text;
        }
        public const float SandEdgeAlpha = 0.5f, SandEdgeUnits = 1.5f;

        /// <summary>Every word on screen is made here: the typeface is <see cref="UiFont.For"/> the size.</summary>
        static Text Label(Transform parent, string name, Vector2 anchor, Vector2 offset, TextAnchor align, int fontSize = 28)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = anchor; rt.pivot = anchor;
            rt.anchoredPosition = offset; rt.sizeDelta = new Vector2(500f, 60f);
            var text = go.AddComponent<Text>();
            text.font = UiFont.For(fontSize);
            text.fontSize = fontSize;
            text.alignment = align;
            text.color = new Color(1f, 1f, 1f, 0.8f);
            text.text = "";
            return text;
        }
    }
}
