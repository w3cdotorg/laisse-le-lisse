using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class HapticsTests
    {
        [TearDown] public void TearDown() { Haptics.Sink = null; }

        [Test]
        public void Tap_ReachesTheSink()
        {
            HapticPattern got = HapticPattern.Generic; int n = 0;
            Haptics.Sink = p => { got = p; n++; };
            Haptics.Tap(HapticPattern.LevelChange);
            Assert.That(n, Is.EqualTo(1));
            Assert.That(got, Is.EqualTo(HapticPattern.LevelChange));
        }

        [Test]
        public void Grain_TapsThePatternOfItsSmoothness()
        {
            var got = new System.Collections.Generic.List<HapticPattern>();
            Haptics.Sink = p => got.Add(p);
            Haptics.Grain(0f); Haptics.Grain(0.5f); Haptics.Grain(0.8f);
            Assert.That(got, Is.EqualTo(new[] { HapticPattern.LevelChange, HapticPattern.Generic, HapticPattern.Alignment }));
        }

        [Test]
        public void Tap_WithoutBundle_NeverThrows()
        {
            Haptics.Sink = null;
            int before = Haptics.Count;
            Assert.DoesNotThrow(() => { Haptics.Tap(HapticPattern.Generic); Haptics.Tap(HapticPattern.Alignment); Haptics.Tap(HapticPattern.LevelChange); });
            Assert.That(Haptics.Count, Is.EqualTo(before + 3));
        }

        [Test]
        public void Patterns_MatchAppKitValues()
        {
            Assert.That((int)HapticPattern.Generic, Is.EqualTo(0));
            Assert.That((int)HapticPattern.Alignment, Is.EqualTo(1));
            Assert.That((int)HapticPattern.LevelChange, Is.EqualTo(2));
        }

        static BeachSession Rig(out GameObject go, out FoundView view, bool fromBag)
        {
            go = new GameObject("haptics-session");
            var s = go.AddComponent<BeachSession>();
            view = new GameObject("held").AddComponent<FoundView>();
            var held = new HeldObject { View = view, Record = fromBag ? new FoundRecord() : null };
            typeof(BeachSession).GetProperty("Held").GetSetMethod(true).Invoke(s, new object[] { held });
            return s;
        }

        [Test]
        public void Kept_TapsLevelChange()
        {
            var s = Rig(out var go, out var view, false);
            try
            {
                var log = new System.Collections.Generic.List<HapticPattern>();
                Haptics.Sink = log.Add;
                typeof(BeachSession).GetMethod("FinishKeep", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(s, null);
                Assert.That(log, Is.EqualTo(new[] { HapticPattern.LevelChange }));
            }
            finally { if (view != null) Object.DestroyImmediate(view.gameObject); Object.DestroyImmediate(go); }
        }

        [Test]
        public void SettleBack_TapsLevelChange()
        {
            var s = Rig(out var go, out var view, true);
            try
            {
                s.Logic.Pick(1, false); s.Logic.Tick(s.Logic.LiftSeconds + 0.01f, false);
                var log = new System.Collections.Generic.List<HapticPattern>();
                Haptics.Sink = log.Add;
                s.PutBack();
                Assert.That(log, Is.EqualTo(new[] { HapticPattern.LevelChange }));
            }
            finally { Object.DestroyImmediate(view.gameObject); Object.DestroyImmediate(go); }
        }

        [Test]
        public void PutBackOnTheSand_TapsNothing()
        {
            var s = Rig(out var go, out var view, false);
            try
            {
                s.Logic.Pick(1, false); s.Logic.Tick(s.Logic.LiftSeconds + 0.01f, false);
                int n = 0; Haptics.Sink = _ => n++;
                s.PutBack();
                Assert.That(n, Is.EqualTo(0), "a beach thing clicks when it lands, nothing under the pad at R");
            }
            finally { Object.DestroyImmediate(view.gameObject); Object.DestroyImmediate(go); }
        }
    }
}
