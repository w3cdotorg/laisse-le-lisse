using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// A postcard (plan 24): every canvas is hidden for one frame, the back buffer is captured at the end of it at its full pixel size, the canvases come back
    /// exactly as they were, the PNG is encoded and written off the main thread, and a soft white veil and one haptic answer. The gate is the session's
    /// (<see cref="PostcardLogic.Allowed"/>); this only refuses a second capture while one is running.
    /// </summary>
    public sealed class Postcard : MonoBehaviour
    {
        /// <summary>The veil's group (its own canvas, above every other, alpha 0, raycasts off).</summary>
        public CanvasGroup Veil;
        /// <summary>When set, the files go there instead of ~/Pictures/Laisse-le lisse (the smoke's own folder).</summary>
        public string FolderOverride;

        /// <summary>True while the canvases are hidden for the captured frame (the IMGUI debug readout reads it).</summary>
        public static bool Capturing { get; private set; }

        public bool Busy { get; private set; }
        /// <summary>The file written by the last capture (null before the first one, and after a failed write).</summary>
        public string LastPath { get; private set; }

        Canvas[] canvases = new Canvas[0];
        bool[] wasEnabled = new bool[0];
        bool hidden;
        float veilStart = -1f;

        void Start()
        {
            var found = new List<Canvas>(FindObjectsByType<Canvas>(FindObjectsInactive.Include));   // once: the veil's own is among them
            canvases = found.ToArray();
            wasEnabled = new bool[canvases.Length];
            if (Veil != null) Veil.gameObject.SetActive(false);   // drawn only while it shows
        }

        /// <summary>Starts a capture; false when one is already running.</summary>
        public bool Take()
        {
            if (Busy) return false;
            Busy = true;
            LastPath = null;
            StartCoroutine(Capture());
            return true;
        }

        void Hide()
        {
            if (hidden) return;
            for (int i = 0; i < canvases.Length; i++)
            {
                if (canvases[i] == null) continue;
                wasEnabled[i] = canvases[i].enabled;
                canvases[i].enabled = false;
            }
            hidden = true; Capturing = true;
        }

        void Restore()
        {
            if (!hidden) return;
            for (int i = 0; i < canvases.Length; i++) if (canvases[i] != null) canvases[i].enabled = wasEnabled[i];
            hidden = false; Capturing = false;
        }

        void OnDisable() { Restore(); Busy = false; }   // disabled or destroyed mid-capture (the coroutine dies): the canvases must not stay off and a later P must work
        void OnDestroy() { Restore(); Busy = false; }

        IEnumerator Capture()
        {
            Hide();
            yield return new WaitForEndOfFrame();
            Texture2D tex = null;
            try { tex = ScreenCapture.CaptureScreenshotAsTexture(); }
            catch (Exception e) { Debug.LogWarning("[Postcard] capture failed: " + e.Message); }
            Restore();   // the same frame: back as it was
            if (tex == null) { Busy = false; yield break; }

            int w = tex.width, h = tex.height;
            var format = tex.graphicsFormat;
            byte[] raw = tex.GetRawTextureData<byte>().ToArray();   // the pixels, read once on the main thread
            Destroy(tex);
            int bytesPerPixel = raw.Length / Math.Max(1, w * h);
            StartVeil(Time.unscaledTime);
            Haptics.Tap(HapticPattern.Generic);

            string folder = !string.IsNullOrEmpty(FolderOverride) ? FolderOverride : PostcardLogic.Folder(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
            var task = Task.Run(() =>
            {
                if (bytesPerPixel == 4) for (int i = 3; i < raw.Length; i += 4) raw[i] = 255;   // the back buffer's alpha means nothing: a postcard is opaque
                var png = ImageConversion.EncodeArrayToPNG(raw, format, (uint)w, (uint)h, (uint)(w * bytesPerPixel));
                Directory.CreateDirectory(folder);
                string path = PostcardLogic.FileName(DateTime.Now, File.Exists, folder);
                File.WriteAllBytes(path, png);
                return path;
            });
            for (int guard = 0; !task.IsCompleted && guard < 36000; guard++) yield return null;   // bounded: ten minutes at 60 fps
            if (task.IsCompletedSuccessfully) LastPath = task.Result;
            else Debug.LogWarning("[Postcard] write failed: " + (task.IsFaulted ? task.Exception?.GetBaseException().Message : "timeout"));
            Busy = false;
        }

        internal void StartVeil(float at) { veilStart = at; }

        void Update() { Step(Time.unscaledTime); }

        internal void Step(float now)
        {
            if (Veil == null) return;
            if (veilStart < 0f) { if (Veil.gameObject.activeSelf) Veil.gameObject.SetActive(false); return; }
            float a = PostcardLogic.VeilAlpha(now - veilStart);
            Veil.alpha = a;
            if (a <= 0f && now - veilStart > PostcardLogic.VeilRise) veilStart = -1f;
            bool show = veilStart >= 0f && a > 0f;
            if (Veil.gameObject.activeSelf != show) Veil.gameObject.SetActive(show);   // a full-screen image costs fill while alpha is 0
        }
    }
}
