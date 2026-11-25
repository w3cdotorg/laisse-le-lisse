using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LaisseLeLisse
{
    /// <summary>
    /// Development scene for judging pebbles by eye. One pebble at reading distance, or a lineup
    /// of the beaches by six seeds. Keys: 1/2/3/4 beach, N next seed, hold P to polish, L to lick
    /// the side facing you, Space beach lineup, F families lineup, S shells lineup, R reveals lineup (what stones hide), G sea glass lineup; drag with the mouse to turn the pebble.
    /// </summary>
    public sealed class PebbleWorkbench : MonoBehaviour
    {
        public FoundView View;
        public FoundMaterials Materials;

        const float HeldDistance = 0.35f, HeldRight = 0.06f, HeldDown = 0.03f;
        const float LineupDistance = 0.45f, LineupSpacing = 0.08f;
        const int LineupSeeds = 6;
        const float DegreesPerPixel = 0.4f;

        int seed = 7;
        Beach beach = Beach.GreveDuSoir;
        readonly List<FoundView> lineup = new List<FoundView>();
        Camera cam;
        Camera Cam => cam != null ? cam : (cam = Camera.main);

        void Start() => ShowOne(seed, beach);

        public void ShowOne(int seed, Beach beach)
        {
            ClearLineup();
            this.seed = seed;
            this.beach = beach;
            var t = Cam.transform;
            View.transform.position = t.position + t.forward * HeldDistance + t.right * HeldRight - t.up * HeldDown;
            View.transform.rotation = Quaternion.identity;
            View.gameObject.SetActive(true);
            View.Show(new FoundKey(seed, FoundGenerators.CurrentPebble, beach), 0f);
        }

        /// <summary>The vertical offset, in rows, of one row of a line-up of <paramref name="rows"/> rows, centred on the camera: 1, 0, -1 for three.</summary>
        internal static float LineupOffset(int row, int rows) => (rows - 1) * 0.5f - row;

        public void ShowLineup()
        {
            ClearLineup();
            View.Clear();
            View.gameObject.SetActive(false);
            var t = Cam.transform;
            var beaches = (Beach[])System.Enum.GetValues(typeof(Beach));
            for (int row = 0; row < beaches.Length; row++)
            {
                for (int i = 0; i < LineupSeeds; i++)
                {
                    var go = new GameObject("Lineup_" + beaches[row] + "_" + (i + 1));
                    go.transform.SetParent(transform, false);
                    go.transform.position = t.position + t.forward * LineupDistance
                        + t.right * ((i - (LineupSeeds - 1) * 0.5f) * LineupSpacing)
                        + t.up * (LineupOffset(row, beaches.Length) * LineupSpacing);
                    go.transform.rotation = Quaternion.Euler(-20f, 30f * i, 0f);
                    var view = go.AddComponent<FoundView>();
                    view.Materials = Materials;
                    view.TextureSize = 256;
                    view.Show(new FoundKey(i + 1, FoundGenerators.CurrentPebble, beaches[row]), 0f);
                    lineup.Add(view);
                }
            }
        }

        /// <summary>One row per stone family, six seeds each, all forced on the current beach's shapes.</summary>
        public void ShowFamilies()
        {
            ClearLineup();
            View.Clear();
            View.gameObject.SetActive(false);
            var t = Cam.transform;
            var families = (PebbleFamily[])System.Enum.GetValues(typeof(PebbleFamily));
            var v3 = (PebbleGeneratorV3)FoundGenerators.Get(3);
            const float distance = 0.7f, spacing = 0.07f;
            for (int row = 0; row < families.Length; row++)
            {
                for (int i = 0; i < LineupSeeds; i++)
                {
                    var go = new GameObject("Family_" + families[row] + "_" + (i + 1));
                    go.transform.SetParent(transform, false);
                    go.transform.position = t.position + t.forward * distance
                        + t.right * ((i - (LineupSeeds - 1) * 0.5f) * spacing)
                        + t.up * (((families.Length - 1) * 0.5f - row) * spacing);
                    go.transform.rotation = Quaternion.Euler(-20f, 30f * i, 0f);
                    var view = go.AddComponent<FoundView>();
                    view.Materials = Materials;
                    view.TextureSize = 256;
                    var key = new FoundKey(i + 1, 3, beach);
                    view.ShowModel(key, v3.BuildForFamily(key, families[row]), 0f);
                    lineup.Add(view);
                }
            }
        }

        /// <summary>The held pebble, family forced (workbench only).</summary>
        public void ShowOneFamily(int seed, Beach beach, PebbleFamily family)
        {
            ClearLineup();
            this.seed = seed;
            this.beach = beach;
            var t = Cam.transform;
            View.transform.position = t.position + t.forward * HeldDistance + t.right * HeldRight - t.up * HeldDown;
            View.transform.rotation = Quaternion.identity;
            View.gameObject.SetActive(true);
            var key = new FoundKey(seed, 3, beach);
            View.ShowModel(key, ((PebbleGeneratorV3)FoundGenerators.Get(3)).BuildForFamily(key, family), 0f);
        }

        /// <summary>One row per shell species, eight seeds each, all on the current beach (shells are small: closer than the stones).</summary>
        public void ShowShells()
        {
            ClearLineup();
            View.Clear();
            View.gameObject.SetActive(false);
            var t = Cam.transform;
            var generator = (IShellGenerator)FoundGenerators.Get(FoundGenerators.CurrentShell);
            var species = generator.Species;
            const int seeds = 8;
            const float spacing = 0.065f;
            float distance = 0.5f * Mathf.Max(1f, species.Count / 6.5f);   // nine rows do not fit at half a metre
            for (int row = 0; row < species.Count; row++)
            {
                for (int i = 0; i < seeds; i++)
                {
                    var go = new GameObject("Shell_" + species[row] + "_" + (i + 1));
                    go.transform.SetParent(transform, false);
                    go.transform.position = t.position + t.forward * distance
                        + t.right * ((i - (seeds - 1) * 0.5f) * spacing)
                        + t.up * (((species.Count - 1) * 0.5f - row) * spacing);
                    go.transform.rotation = Quaternion.Euler(-20f, 30f * i, 0f);
                    var view = go.AddComponent<FoundView>();
                    view.Materials = Materials;
                    view.TextureSize = 256;
                    var key = new FoundKey(i + 1, FoundGenerators.CurrentShell, beach);
                    view.ShowModel(key, generator.BuildSpecies(key, species[row]), 0f);
                    lineup.Add(view);
                }
            }
        }

        /// <summary>The held view shows one shell, species forced (workbench only).</summary>
        public void ShowShell(ShellSpecies species, int seed)
        {
            ClearLineup();
            this.seed = seed;
            var t = Cam.transform;
            View.transform.position = t.position + t.forward * HeldDistance + t.right * HeldRight - t.up * HeldDown;
            View.transform.rotation = Quaternion.identity;
            View.gameObject.SetActive(true);
            var key = new FoundKey(seed, FoundGenerators.CurrentShell, beach);
            View.ShowModel(key, ((IShellGenerator)FoundGenerators.Get(FoundGenerators.CurrentShell)).BuildSpecies(key, species), 0f);
        }

        /// <summary>One row per drift species, eight seeds each, all on the current beach (the things are small: as close as the shells).</summary>
        public void ShowDrift()
        {
            ClearLineup();
            View.Clear();
            View.gameObject.SetActive(false);
            var t = Cam.transform;
            var generator = (DriftGeneratorV300)FoundGenerators.Get(FoundGenerators.CurrentDrift);
            var species = new[] { DriftSpecies.Driftwood, DriftSpecies.Cuttlebone, DriftSpecies.Feather, DriftSpecies.CrabMoult, DriftSpecies.MermaidsPurse };
            const int seeds = 8;
            const float spacing = 0.085f;
            const float distance = 0.5f;   // five rows at this spacing fit at half a metre (the shells' nine do not)
            for (int row = 0; row < species.Length; row++)
            {
                for (int i = 0; i < seeds; i++)
                {
                    var go = new GameObject("Drift_" + species[row] + "_" + (i + 1));
                    go.transform.SetParent(transform, false);
                    go.transform.position = t.position + t.forward * distance
                        + t.right * ((i - (seeds - 1) * 0.5f) * spacing)
                        + t.up * (((species.Length - 1) * 0.5f - row) * spacing);
                    go.transform.rotation = Quaternion.Euler(-20f, 30f * i, 0f);
                    var view = go.AddComponent<FoundView>();
                    view.Materials = Materials;
                    view.TextureSize = 256;
                    var key = new FoundKey(i + 1, FoundGenerators.CurrentDrift, beach);
                    view.ShowModel(key, generator.BuildSpecies(key, species[row]), 0f);
                    lineup.Add(view);
                }
            }
        }

        /// <summary>The held view shows one drift thing, species forced (workbench only).</summary>
        public void ShowDriftThing(DriftSpecies species, int seed)
        {
            ClearLineup();
            this.seed = seed;
            var t = Cam.transform;
            View.transform.position = t.position + t.forward * HeldDistance + t.right * HeldRight - t.up * HeldDown;
            View.transform.rotation = Quaternion.identity;
            View.gameObject.SetActive(true);
            var key = new FoundKey(seed, FoundGenerators.CurrentDrift, beach);
            View.ShowModel(key, ((DriftGeneratorV300)FoundGenerators.Get(FoundGenerators.CurrentDrift)).BuildSpecies(key, species), 0f);
        }

        /// <summary>The views of the current line-up (empty when one stone is held).</summary>
        internal IReadOnlyList<FoundView> Lineup => lineup;

        /// <summary>
        /// One row per kind of reveal (the ring on Dolerite, garnets on Schiste, the fossil on Gres, the hole on Silex),
        /// three stones per row at smoothness 0, 0.6 and 1, each built with its reveal forced (workbench only).
        /// </summary>
        public void ShowReveals()
        {
            ClearLineup();
            View.Clear();
            View.gameObject.SetActive(false);
            var t = Cam.transform;
            var kinds = new[] { PebbleReveal.QuartzRing, PebbleReveal.Garnets, PebbleReveal.Fossil, PebbleReveal.Hole };
            var families = new[] { PebbleFamily.Dolerite, PebbleFamily.Schiste, PebbleFamily.Gres, PebbleFamily.Silex };
            var smoothnesses = new[] { 0f, 0.6f, 1f };
            var v4 = (PebbleGeneratorV4)FoundGenerators.Get(4);
            const float distance = 0.5f, spacing = 0.09f;
            for (int row = 0; row < kinds.Length; row++)
            {
                for (int i = 0; i < smoothnesses.Length; i++)
                {
                    var go = new GameObject("Reveal_" + kinds[row] + "_" + (i + 1));
                    go.transform.SetParent(transform, false);
                    go.transform.position = t.position + t.forward * distance
                        + t.right * ((i - (smoothnesses.Length - 1) * 0.5f) * spacing)
                        + t.up * (LineupOffset(row, kinds.Length) * spacing);
                    go.transform.rotation = Quaternion.Euler(-20f, 30f * i, 0f);
                    var view = go.AddComponent<FoundView>();
                    view.Materials = Materials;
                    view.TextureSize = 256;
                    var key = new FoundKey(row + 1, 4, beach);
                    view.ShowModel(key, v4.BuildWithReveal(key, kinds[row], families[row]), smoothnesses[i]);
                    lineup.Add(view);
                }
            }
        }

        /// <summary>The held view shows one stone with its reveal forced (workbench only), family left to the seed.</summary>
        public void ShowReveal(PebbleReveal kind, int seed, float smoothness)
        {
            ClearLineup();
            this.seed = seed;
            var t = Cam.transform;
            View.transform.position = t.position + t.forward * HeldDistance + t.right * HeldRight - t.up * HeldDown;
            View.transform.rotation = Quaternion.identity;
            View.gameObject.SetActive(true);
            var key = new FoundKey(seed, 4, beach);
            View.ShowModel(key, ((PebbleGeneratorV4)FoundGenerators.Get(4)).BuildWithReveal(key, kind), smoothness);
        }

        /// <summary>One row per glass colour, three shards each (the same three seeds in every row, so the colours compare), at smoothness 0 (workbench only).</summary>
        public void ShowGlass()
        {
            ClearLineup();
            View.Clear();
            View.gameObject.SetActive(false);
            var t = Cam.transform;
            var colours = new[] { GlassColour.BottleGreen, GlassColour.SeaFoam, GlassColour.Amber, GlassColour.Cobalt };
            var generator = (GlassGeneratorV200)FoundGenerators.Get(FoundGenerators.CurrentGlass);
            const int seeds = 3;
            const float distance = 0.4f, spacing = 0.06f;   // a shard is under 5 cm: closer than the stones
            for (int row = 0; row < colours.Length; row++)
            {
                for (int i = 0; i < seeds; i++)
                {
                    var go = new GameObject("Glass_" + colours[row] + "_" + (i + 1));
                    go.transform.SetParent(transform, false);
                    go.transform.position = t.position + t.forward * distance
                        + t.right * ((i - (seeds - 1) * 0.5f) * spacing)
                        + t.up * (LineupOffset(row, colours.Length) * spacing);
                    go.transform.rotation = Quaternion.Euler(-20f, 30f * i, 0f);
                    var view = go.AddComponent<FoundView>();
                    view.Materials = Materials;
                    view.TextureSize = 256;
                    var key = new FoundKey(i + 1, FoundGenerators.CurrentGlass, beach);
                    view.ShowModel(key, generator.BuildColour(key, colours[row]), 0f);
                    lineup.Add(view);
                }
            }
        }

        /// <summary>The held view shows one shard, colour forced (workbench only).</summary>
        public void ShowGlassShard(GlassColour colour, int seed)
        {
            ClearLineup();
            this.seed = seed;
            var t = Cam.transform;
            View.transform.position = t.position + t.forward * HeldDistance + t.right * HeldRight - t.up * HeldDown;
            View.transform.rotation = Quaternion.identity;
            View.gameObject.SetActive(true);
            var key = new FoundKey(seed, FoundGenerators.CurrentGlass, beach);
            View.ShowModel(key, ((GlassGeneratorV200)FoundGenerators.Get(FoundGenerators.CurrentGlass)).BuildColour(key, colour), 0f);
        }

        void ClearLineup()
        {
            foreach (var v in lineup)
                if (v != null) { if (Application.isPlaying) Destroy(v.gameObject); else DestroyImmediate(v.gameObject); }
            lineup.Clear();
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.digit1Key.wasPressedThisFrame) ShowOne(seed, Beach.GreveDuSoir);
                if (kb.digit2Key.wasPressedThisFrame) ShowOne(seed, Beach.CriqueAuMole);
                if (kb.digit3Key.wasPressedThisFrame) ShowOne(seed, Beach.GrandePlage);
                if (kb.digit4Key.wasPressedThisFrame) ShowOne(seed, Beach.MerDeLait);
                if (kb.nKey.wasPressedThisFrame) ShowOne(seed + 1, beach);
                if (kb.spaceKey.wasPressedThisFrame) ShowLineup();
                if (kb.fKey.wasPressedThisFrame) ShowFamilies();
                if (kb.sKey.wasPressedThisFrame) ShowShells();
                if (kb.rKey.wasPressedThisFrame) ShowReveals();
                if (kb.gKey.wasPressedThisFrame) ShowGlass();
                if (kb.pKey.isPressed && View.gameObject.activeSelf) View.State.Polish(Time.deltaTime);
                if (kb.lKey.wasPressedThisFrame && View.gameObject.activeSelf) Lick();
            }

            var mouse = Mouse.current;
            if (mouse != null && (mouse.leftButton.isPressed || mouse.rightButton.isPressed) && View.gameObject.activeSelf)
            {
                var d = mouse.delta.ReadValue();
                View.transform.Rotate(Cam.transform.up, -d.x * DegreesPerPixel, Space.World);
                View.transform.Rotate(Cam.transform.right, d.y * DegreesPerPixel, Space.World);
            }
        }

        /// <summary>Wet a vertical band on the side of the pebble that faces the camera.</summary>
        public void Lick()
        {
            Vector3 toCamera = Quaternion.Inverse(View.transform.rotation) * (-Cam.transform.forward);
            Vector3 up = Quaternion.Inverse(View.transform.rotation) * Cam.transform.up;
            for (int i = -6; i <= 5; i++)
            {
                Vector3 dir = (toCamera + up * (i + 0.5f) * 0.15f).normalized;
                View.PaintWetDirection(dir, 0.25f);
            }
        }
    }
}
