using System;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.HighDefinition;

namespace LaisseLeLisse
{
    /// <summary>
    /// Frame-time window for the diagnostic overlay (plan 26). Pure, so a test can feed it. A fixed ring: nothing is
    /// allocated per frame, whatever the frame rate. The average looks at the last half second only, so the figure
    /// follows a change of switch within a moment; the worst frame is held for two seconds, long enough to be read.
    /// </summary>
    public sealed class FpsMeter
    {
        public const int Capacity = 512;
        public const float AverageWindowMs = 500f, WorstWindowMs = 2000f;

        readonly float[] ring = new float[Capacity];
        int head, count;   // head: where the next frame goes

        public void Add(float frameMs)
        {
            if (!(frameMs >= 0f) || float.IsInfinity(frameMs)) return;   // NaN, negative or infinite: not a frame
            ring[head] = frameMs;
            head = (head + 1) % Capacity;
            if (count < Capacity) count++;
        }

        public void Reset() { head = 0; count = 0; }

        /// <summary>Frames per second over the newest frames that add up to 500 ms (the frame that crosses the line is included).</summary>
        public float AverageFps
        {
            get
            {
                float sum = 0f; int n = 0;
                for (int i = 0; i < count; i++)
                {
                    sum += ring[(head - 1 - i + Capacity * 2) % Capacity];
                    n++;
                    if (sum >= AverageWindowMs) break;
                }
                return sum > 0f ? n * 1000f / sum : 0f;
            }
        }

        /// <summary>The longest frame among the newest ones that add up to 2000 ms.</summary>
        public float WorstMs
        {
            get
            {
                float sum = 0f, worst = 0f;
                for (int i = 0; i < count; i++)
                {
                    float ms = ring[(head - 1 - i + Capacity * 2) % Capacity];
                    if (ms > worst) worst = ms;
                    sum += ms;
                    if (sum >= WorstWindowMs) break;
                }
                return worst;
            }
        }
    }

    /// <summary>The text of the diagnostic overlay and of its snapshot file, and where the files go. Pure but for <see cref="Device"/>.</summary>
    public static class DiagText
    {
        public const string DiagOutFlag = "-diagOut";

        /// <summary>One line saying what the player runs on: under Wine and DXVK the device name is the first thing to check.</summary>
        public static string Device()
        {
            var c = CultureInfo.InvariantCulture;
            return string.Join(" | ", new[]
            {
                "gpu=" + SystemInfo.graphicsDeviceName,
                "api=" + SystemInfo.graphicsDeviceType,
                "apiVersion=" + SystemInfo.graphicsDeviceVersion,
                "vramMB=" + SystemInfo.graphicsMemorySize.ToString(c),
                "compute=" + SystemInfo.supportsComputeShaders.ToString(),
                "cpu=" + SystemInfo.processorType,
                "cores=" + SystemInfo.processorCount.ToString(c),
                "ramMB=" + SystemInfo.systemMemorySize.ToString(c),
                "os=" + SystemInfo.operatingSystem,
            });
        }

        /// <summary>The overlay's text from values handed in. Numbers are invariant culture, one decimal, a dot.</summary>
        public static string Lines(string device, int screenWidth, int screenHeight, int displayWidth, int displayHeight,
            float averageFps, float worstMs, string selectedSwitch, bool selectedOff, string offList)
        {
            var c = CultureInfo.InvariantCulture;
            return device + "\n"
                 + "screen " + screenWidth.ToString(c) + "x" + screenHeight.ToString(c)
                 + " display " + displayWidth.ToString(c) + "x" + displayHeight.ToString(c) + "\n"
                 + "fps " + averageFps.ToString("F1", c) + "  worst " + worstMs.ToString("F1", c) + " ms\n"
                 + "switch: " + selectedSwitch + (selectedOff ? " (off)" : " (on)") + "  [F2/L3 next, F3/R3 flip, F4 all on, F1 hide]\n"
                 + "off: " + offList;
        }

        /// <summary>
        /// Plan 26b: the controller as the player sees it, for the snapshot (under Wine nobody else can say whether one is seen, under what name,
        /// and what it calls its buttons). Pure: "pad=none gamepads=0 joysticks=1", or the name, the layout, the labels and who leads.
        /// </summary>
        public static string Pad(string name, string layout, in PadLabels labels, int gamepads, int joysticks, bool leads, bool help)
        {
            var c = CultureInfo.InvariantCulture;
            string counts = " gamepads=" + gamepads.ToString(c) + " joysticks=" + joysticks.ToString(c);
            if (string.IsNullOrEmpty(name)) return "pad=none" + counts;
            return "pad=" + name + " layout=" + layout + counts + " south=" + labels.South + " east=" + labels.East + " north=" + labels.North + " west=" + labels.West
                 + " start=" + labels.Start + " select=" + labels.Select + " leads=" + leads + " help=" + help;
        }

        /// <summary>Where lll-diag.txt and lll-log.txt go: -diagOut, else the exe's folder (empty off Windows), else nowhere ("").</summary>
        public static string DiagFolder(string[] args, string exeFolder)
        {
            if (LaunchArgs.TryValue(args, DiagOutFlag, out var value) && !string.IsNullOrEmpty(value)) return value;
            return exeFolder ?? "";
        }
    }

    /// <summary>
    /// The on-screen diagnostic of the Windows trial (plan 26), created only with -diag. It shows the device, the sizes
    /// and the frame rate, lets the switches of <see cref="TrialSwitches"/> be flipped by keys or by the pad's stick
    /// clicks (every other pad button is the game's, so this reads Gamepad.current directly), and writes a snapshot
    /// beside the exe every five seconds: under GameNative the screen may be the only other witness.
    /// </summary>
    public sealed class DiagOverlay : MonoBehaviour
    {
        public const string SnapshotFile = "lll-diag.txt";
        public const float SnapshotSeconds = 5f, TextSeconds = 0.25f;

        public static DiagOverlay Instance { get; private set; }

        /// <summary>Null until the main camera and its HDRP data exist; the ladder and the keys use this same object.</summary>
        [NonSerialized] public TrialSwitches Switches;

        /// <summary>Set by the ladder for the length of its run: the keys and the stick clicks leave the switches alone, so a step is counted under its own name (review of plan 26).</summary>
        [NonSerialized] public bool Locked;

        readonly FpsMeter meter = new FpsMeter();
        bool shown = true, warned;
        int selected;
        float nextSnapshot, nextText;
        string device, text = "", folder;
        GUIStyle style;
        GUIContent content;
        Texture2D dark;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (!LaunchArgs.Has(LaunchArgs.All, "-diag")) return;
            if (Instance != null) return;
            var go = new GameObject("Diag");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<DiagOverlay>();
        }

        void Awake()
        {
            device = DiagText.Device();
            folder = DiagText.DiagFolder(LaunchArgs.All, LaunchArgs.ExeFolder);
            nextSnapshot = Time.unscaledTime + SnapshotSeconds;
        }

        void Update()
        {
            meter.Add(Time.unscaledDeltaTime * 1000f);

            if (Switches == null) TryMakeSwitches();

            var kb = Keyboard.current;
            var pad = Gamepad.current;
            bool next = (kb != null && kb.f2Key.wasPressedThisFrame) || (pad != null && pad.leftStickButton.wasPressedThisFrame);
            bool flip = (kb != null && kb.f3Key.wasPressedThisFrame) || (pad != null && pad.rightStickButton.wasPressedThisFrame);
            if (kb != null && kb.f1Key.wasPressedThisFrame) shown = !shown;
            if (next) selected = (selected + 1) % Enum.GetValues(typeof(TrialSwitch)).Length;
            if (Switches != null && !Locked)
            {
                var sw = (TrialSwitch)selected;
                if (flip) Switches.Set(sw, !Switches.IsOff(sw));
                if (kb != null && kb.f4Key.wasPressedThisFrame) Switches.Clear();
            }

            if (Time.unscaledTime >= nextSnapshot)
            {
                nextSnapshot = Time.unscaledTime + SnapshotSeconds;
                WriteSnapshot();
            }
        }

        void TryMakeSwitches()
        {
            var cam = Camera.main;
            if (cam == null) return;
            var data = cam.GetComponent<HDAdditionalCameraData>();
            if (data != null) Switches = new TrialSwitches(data);
        }

        string BuildText()
        {
            var sw = (TrialSwitch)selected;
            return DiagText.Lines(device, Screen.width, Screen.height, Screen.currentResolution.width, Screen.currentResolution.height,
                meter.AverageFps, meter.WorstMs, sw.ToString(), Switches != null && Switches.IsOff(sw), Switches != null ? Switches.OffList : "none");
        }

        void WriteSnapshot()
        {
            if (string.IsNullOrEmpty(folder) || warned) return;
            try
            {
                var g = Gamepad.current;
                string pad = DiagText.Pad(g != null ? g.displayName : null, g != null ? g.layout : null, Controls.Labels, Gamepad.all.Count, Joystick.all.Count, Controls.PadLeads, Controls.PadHelp);
                var body = BuildText() + "\n" + pad + "\ntime=" + Time.realtimeSinceStartup.ToString("F1", CultureInfo.InvariantCulture) + "\n";
                AtomicFile.Write(Path.Combine(folder, SnapshotFile), body);
            }
            catch (Exception e)
            {
                warned = true;   // once: a read-only folder would otherwise fill the log every five seconds
                Debug.LogWarning("DiagOverlay: cannot write " + SnapshotFile + " in " + folder + ": " + e.Message);
            }
        }

        void OnGUI()
        {
            if (!shown) return;
            if (Time.unscaledTime >= nextText) { nextText = Time.unscaledTime + TextSeconds; text = BuildText(); }
            if (style == null)
            {
                dark = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
                dark.SetPixel(0, 0, new Color(0f, 0f, 0f, 0.75f));
                dark.Apply();
                style = new GUIStyle(GUI.skin.label) { wordWrap = true, alignment = TextAnchor.UpperLeft };
                style.normal.textColor = Color.white;
                style.normal.background = dark;
                style.padding = new RectOffset(8, 8, 6, 6);
            }
            style.fontSize = Mathf.Max(12, Screen.height / 30);
            var width = Screen.width;
            if (content == null) content = new GUIContent();
            content.text = text;   // one GUIContent for the overlay's life: OnGUI runs at least twice a frame (review of plan 26)
            GUI.Label(new Rect(0f, 0f, width, style.CalcHeight(content, width)), content, style);
        }

        void OnDestroy()
        {
            Switches?.Clear();
            if (dark != null) Destroy(dark);
            if (Instance == this) Instance = null;
        }
    }
}
