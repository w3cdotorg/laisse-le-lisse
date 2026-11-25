using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class ControlsTests
    {
        GameObject go;
        BeachSession session;

        [SetUp]
        public void SetUp()
        {
            go = new GameObject("controls-session");
            session = go.AddComponent<BeachSession>();
        }

        [TearDown]
        public void TearDown()
        {
            Controls.Override = null;
            if (go != null) Object.DestroyImmediate(go);
        }

        [Test]
        public void KeepPressed_Keeps()
        {
            Assert.That(session.Logic.Pick(1, false), Is.True);
            session.Logic.Tick(session.Logic.LiftSeconds + 0.01f, false);
            Assert.That(session.Logic.Current, Is.EqualTo(SessionLogic.State.Holding));
            typeof(BeachSession).GetProperty("Held").GetSetMethod(true).Invoke(session, new object[] { new HeldObject() });
            Controls.Override = () => new ControlFrame { KeepPressed = true };
            session.KeyStep(Controls.Current);
            Assert.That(session.Logic.Current, Is.EqualTo(SessionLogic.State.Keeping));
        }

        [Test]
        public void Beach3_Switches()
        {
            session.Switch.OpeningDone = true;
            Controls.Override = () => new ControlFrame { Beach = 3 };
            session.BeachKey(Controls.Current.Beach);
            Assert.That(session.Switch.CurrentPhase, Is.Not.EqualTo(BeachSwitchLogic.Phase.Idle));
            Assert.That(session.Switch.Current, Is.EqualTo(Beach.GreveDuSoir), "the swap waits for the black");
        }

        [Test]
        public void BagHeld_ReachesTheSatchelInput()
        {
            var held = session.ReadSatchelInput(new ControlFrame { BagHeld = true });
            Assert.That(held.BHeld, Is.True);
            var pointer = session.ReadSatchelInput(new ControlFrame { HasPointer = true, BagHeld = true, PrimaryHeld = true, DragDelta = new Vector2(1f, 7f), Scroll = 9f });
            Assert.That(pointer.BHeld, Is.True);
            Assert.That(pointer.DragDeltaY, Is.EqualTo(7f));
            Assert.That(pointer.WheelY, Is.EqualTo(3f), "clamped as before");
        }

        [Test]
        public void FromMouseAndKeyboard_NullDevices_Empty()
        {
            var f = Controls.FromMouseAndKeyboard(null, null);
            Assert.That(f.AnyActivity, Is.False);
            Assert.That(f.HasPointer, Is.False);
            Assert.That(f.Beach, Is.EqualTo(0));
            Assert.That(f.DragDelta, Is.EqualTo(Vector2.zero));
            Assert.That(f.FromPad, Is.False);
        }

        [Test]
        public void L_IsLiePressed()
        {
            var kb = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>("lie-test-keyboard");
            try
            {
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.L));
                UnityEngine.InputSystem.InputSystem.Update();
                var f = Controls.FromMouseAndKeyboard(null, kb);
                // In EditMode the Input System never marks a key as pressed THIS frame (probed 2026-11-23): the frame must say exactly what the key says, and only L moves it.
                Assert.That(kb.lKey.isPressed, Is.True);
                Assert.That(f.LiePressed, Is.EqualTo(kb.lKey.wasPressedThisFrame));
                Assert.That(f.AnyActivity, Is.True);
                Assert.That(f.PostcardPressed || f.KeepPressed || f.PutBackPressed, Is.False);
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState());
                UnityEngine.InputSystem.InputSystem.Update();
                Assert.That(Controls.FromMouseAndKeyboard(null, kb).LiePressed, Is.False);
                Assert.That(kb.lKey.isPressed, Is.False);
            }
            finally { UnityEngine.InputSystem.InputSystem.RemoveDevice(kb); }
        }
    }
}
