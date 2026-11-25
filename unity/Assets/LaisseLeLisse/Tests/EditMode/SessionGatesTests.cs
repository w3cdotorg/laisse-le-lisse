using NUnit.Framework;

namespace LaisseLeLisse.Tests
{
    public class SessionGatesTests
    {
        [Test]
        public void Picking_OnlyOnTheBeachWithNothingInTheWay()
        {
            Assert.That(SessionGates.PickingAllowed(true, SessionLogic.State.Beach, 0f, BeachSwitchLogic.Phase.Idle, SatchelLogic.State.Closed), Is.True);
            Assert.That(SessionGates.PickingAllowed(false, SessionLogic.State.Holding, 0f, BeachSwitchLogic.Phase.Idle, SatchelLogic.State.Closed), Is.False, "holding");
            Assert.That(SessionGates.PickingAllowed(true, SessionLogic.State.Beach, 0.2f, BeachSwitchLogic.Phase.Idle, SatchelLogic.State.Closed), Is.False, "overlay showing: a click on a button must not lift the pebble under it");
            Assert.That(SessionGates.PickingAllowed(true, SessionLogic.State.Beach, 0f, BeachSwitchLogic.Phase.FadingOut, SatchelLogic.State.Closed), Is.False, "switching");
        }

        [Test]
        public void Overlay_NotWhileSwitching()
        {
            Assert.That(SessionGates.OverlayAllowed(true, SessionLogic.State.Beach, true, BeachSwitchLogic.Phase.Idle, SatchelLogic.State.Closed), Is.True);
            Assert.That(SessionGates.OverlayAllowed(true, SessionLogic.State.Beach, true, BeachSwitchLogic.Phase.Dressing, SatchelLogic.State.Closed), Is.False);
            Assert.That(SessionGates.OverlayAllowed(true, SessionLogic.State.Beach, false, BeachSwitchLogic.Phase.Idle, SatchelLogic.State.Closed), Is.False, "opening");
            Assert.That(SessionGates.OverlayAllowed(false, SessionLogic.State.Holding, true, BeachSwitchLogic.Phase.Idle, SatchelLogic.State.Closed), Is.False);
        }

        [Test]
        public void Overlay_AndBeachKeys_NotWhileTheSatchelIsOpen()
        {
            Assert.That(SessionGates.OverlayAllowed(true, SessionLogic.State.Beach, true, BeachSwitchLogic.Phase.Idle, SatchelLogic.State.Open), Is.False);
            Assert.That(SessionGates.BeachSwitchAllowed(true, SessionLogic.State.Beach, BeachSwitchLogic.Phase.Idle, SatchelLogic.State.Closed), Is.True);
            Assert.That(SessionGates.BeachSwitchAllowed(true, SessionLogic.State.Beach, BeachSwitchLogic.Phase.Idle, SatchelLogic.State.Open), Is.False, "keys 1/2/3 wait for the bag to close");
        }

        [Test]
        public void Picking_NeverMidSatchelMove()
        {
            Assert.That(SessionGates.PickingAllowed(true, SessionLogic.State.Beach, 0f, BeachSwitchLogic.Phase.Idle, SatchelLogic.State.Open), Is.True);
            Assert.That(SessionGates.PickingAllowed(true, SessionLogic.State.Beach, 0f, BeachSwitchLogic.Phase.Idle, SatchelLogic.State.Opening), Is.False);
        }

        [Test]
        public void Escape_PriorityIsHeldThenSatchelThenOverlay()
        {
            Assert.That(SessionGates.EscapeFor(holdingKept: true, holdingAny: true, SatchelLogic.State.Open, overlayAllowed: false), Is.EqualTo(SessionGates.EscapeTarget.PutBackKept));
            Assert.That(SessionGates.EscapeFor(false, true, SatchelLogic.State.Closed, false), Is.EqualTo(SessionGates.EscapeTarget.None), "a beach pebble in hand: Escape does nothing");
            Assert.That(SessionGates.EscapeFor(false, false, SatchelLogic.State.Open, true), Is.EqualTo(SessionGates.EscapeTarget.CloseSatchel));
            Assert.That(SessionGates.EscapeFor(false, false, SatchelLogic.State.Opening, true), Is.EqualTo(SessionGates.EscapeTarget.None));
            Assert.That(SessionGates.EscapeFor(false, false, SatchelLogic.State.Closed, true), Is.EqualTo(SessionGates.EscapeTarget.Overlay));
            Assert.That(SessionGates.EscapeFor(false, false, SatchelLogic.State.Closed, false), Is.EqualTo(SessionGates.EscapeTarget.None));
        }

        [Test]
        public void SatchelToggle_OnlyWhenFreeAndQuiet()
        {
            Assert.That(SessionGates.SatchelToggleAllowed(true, SessionLogic.State.Beach, 0f, BeachSwitchLogic.Phase.Idle, true), Is.True);
            Assert.That(SessionGates.SatchelToggleAllowed(true, SessionLogic.State.Beach, 0.5f, BeachSwitchLogic.Phase.Idle, true), Is.False, "overlay showing");
            Assert.That(SessionGates.SatchelToggleAllowed(true, SessionLogic.State.Beach, 0f, BeachSwitchLogic.Phase.Idle, false), Is.False, "opening running");
            Assert.That(SessionGates.SatchelToggleAllowed(false, SessionLogic.State.Holding, 0f, BeachSwitchLogic.Phase.Idle, true), Is.False);
        }

        [Test]
        public void Tip_OnlyWhenTheBagIsOpenAndTheHandEmpty()
        {
            Assert.That(SessionGates.TipAllowed(true, SessionLogic.State.Beach, 0f, BeachSwitchLogic.Phase.Idle, SatchelLogic.State.Open), Is.True);
            Assert.That(SessionGates.TipAllowed(false, SessionLogic.State.Holding, 0f, BeachSwitchLogic.Phase.Idle, SatchelLogic.State.Open), Is.False, "holding");
            Assert.That(SessionGates.TipAllowed(false, SessionLogic.State.Returning, 0f, BeachSwitchLogic.Phase.Idle, SatchelLogic.State.Open), Is.False, "a pebble on its way");
            Assert.That(SessionGates.TipAllowed(true, SessionLogic.State.Beach, 0.3f, BeachSwitchLogic.Phase.Idle, SatchelLogic.State.Open), Is.False, "overlay showing");
            Assert.That(SessionGates.TipAllowed(true, SessionLogic.State.Beach, 0f, BeachSwitchLogic.Phase.FadingOut, SatchelLogic.State.Open), Is.False, "switching");
            Assert.That(SessionGates.TipAllowed(true, SessionLogic.State.Beach, 0f, BeachSwitchLogic.Phase.Idle, SatchelLogic.State.Closed), Is.False, "closed");
            Assert.That(SessionGates.TipAllowed(true, SessionLogic.State.Beach, 0f, BeachSwitchLogic.Phase.Idle, SatchelLogic.State.Opening), Is.False, "opening");
            Assert.That(SessionGates.TipAllowed(true, SessionLogic.State.Beach, 0f, BeachSwitchLogic.Phase.Idle, SatchelLogic.State.Closing), Is.False, "closing");
        }

        [Test]
        public void Cursor_LockedOnlyWhileAPebbleIsHeld()
        {
            Assert.That(SessionGates.CursorLocked(holdingAny: true), Is.True);
            Assert.That(SessionGates.CursorLocked(holdingAny: false), Is.False);
        }

        [Test]
        public void TitleCard_OnlyTheFirstTimeAndNeverForANewerFile()
        {
            Assert.That(SessionGates.TitleCardAllowed(false, false), Is.True, "first launch");
            Assert.That(SessionGates.TitleCardAllowed(true, false), Is.False, "shown once ever");
            Assert.That(SessionGates.TitleCardAllowed(false, true), Is.False, "a read-only file comes from a newer build: the app has been opened before");
            Assert.That(SessionGates.TitleCardAllowed(true, true), Is.False);
        }

        [Test]
        public void TideIn_WhenReady_OrWhenTheHoldHasLastedTooLong()
        {
            Assert.That(SessionGates.TideIn(true, 0f), Is.True, "ready");
            Assert.That(SessionGates.TideIn(true, 99f), Is.True, "ready, however long");
            Assert.That(SessionGates.TideIn(false, 0f), Is.False, "not ready, just begun");
            Assert.That(SessionGates.TideIn(false, SessionGates.MaxBlackHoldSeconds - 0.01f), Is.False, "not ready, just short of the guard");
            Assert.That(SessionGates.TideIn(false, SessionGates.MaxBlackHoldSeconds), Is.True, "the guard lets go");
            Assert.That(SessionGates.TideIn(false, SessionGates.MaxBlackHoldSeconds + 5f), Is.True);
        }

        const SessionLogic.State H = SessionLogic.State.Holding;
        const BeachSwitchLogic.Phase Idle = BeachSwitchLogic.Phase.Idle;

        [Test]
        public void Throw_AllowedOnlyWhenHoldingAndNothingIsInTheWay()
        {
            Assert.That(SessionGates.ThrowAllowed(H, true, Idle, 0f, false, true), Is.True);
        }

        [Test]
        public void Throw_RefusedInEveryOtherState()
        {
            foreach (var state in new[] { SessionLogic.State.Beach, SessionLogic.State.Lifting, SessionLogic.State.Licking, SessionLogic.State.Keeping, SessionLogic.State.Returning })
                Assert.That(SessionGates.ThrowAllowed(state, true, Idle, 0f, false, true), Is.False, state.ToString());
        }

        [Test]
        public void Throw_RefusedDuringTheOpening() => Assert.That(SessionGates.ThrowAllowed(H, false, Idle, 0f, false, true), Is.False);

        [Test]
        public void Throw_RefusedWhileABeachSwitchRuns()
        {
            foreach (BeachSwitchLogic.Phase phase in System.Enum.GetValues(typeof(BeachSwitchLogic.Phase)))
                if (phase != Idle) Assert.That(SessionGates.ThrowAllowed(H, true, phase, 0f, false, true), Is.False, phase.ToString());
        }

        [Test]
        public void Throw_RefusedWithTheOverlayUp() => Assert.That(SessionGates.ThrowAllowed(H, true, Idle, 0.05f, false, true), Is.False);

        [Test]
        public void Throw_RefusedWhileTheBagTips() => Assert.That(SessionGates.ThrowAllowed(H, true, Idle, 0f, true, true), Is.False);

        [Test]
        public void Throw_RefusedForAViewNotReady() => Assert.That(SessionGates.ThrowAllowed(H, true, Idle, 0f, false, false), Is.False);

        [Test]
        public void FlickToThrow_SideFollowsTheSignOfX()
        {
            Assert.That(SkimLaw.FlickToThrow(new UnityEngine.Vector2(-3000f, 100f), 1800f, 6000f).side, Is.EqualTo(-1f));
            Assert.That(SkimLaw.FlickToThrow(new UnityEngine.Vector2(3000f, 100f), 1800f, 6000f).side, Is.EqualTo(1f));
            Assert.That(SkimLaw.FlickToThrow(new UnityEngine.Vector2(0f, 3000f), 1800f, 6000f).side, Is.EqualTo(1f), "x exactly 0: to the right");
        }

        [Test]
        public void FlickToThrow_StrengthFromTheMagnitude()
        {
            Assert.That(SkimLaw.FlickToThrow(new UnityEngine.Vector2(1000f, 0f), 1800f, 6000f).strength01, Is.EqualTo(0f), "below the threshold");
            Assert.That(SkimLaw.FlickToThrow(new UnityEngine.Vector2(6000f, 0f), 1800f, 6000f).strength01, Is.EqualTo(1f).Within(1e-6f), "at full");
            Assert.That(SkimLaw.FlickToThrow(new UnityEngine.Vector2(9000f, 0f), 1800f, 6000f).strength01, Is.EqualTo(1f), "beyond full");
            Assert.That(SkimLaw.FlickToThrow(new UnityEngine.Vector2(3000f, 4000f), 1800f, 6000f).strength01, Is.EqualTo(FlickLogic.Strength01(5000f, 1800f, 6000f)).Within(1e-6f), "the magnitude, not x alone");
        }

        [Test]
        public void LieAllowed_OnlyWhenNothingElseIsGoingOn()
        {
            var beach = SessionLogic.State.Beach; var idle = BeachSwitchLogic.Phase.Idle; var closed = SatchelLogic.State.Closed;
            Assert.That(SessionGates.LieAllowed(true, beach, true, idle, 0f, closed), Is.True);
            Assert.That(SessionGates.LieAllowed(false, beach, true, idle, 0f, closed), Is.False, "holding");
            Assert.That(SessionGates.LieAllowed(false, SessionLogic.State.Lifting, true, idle, 0f, closed), Is.False, "lifting");
            Assert.That(SessionGates.LieAllowed(true, SessionLogic.State.Holding, true, idle, 0f, closed), Is.False, "not on the beach");
            Assert.That(SessionGates.LieAllowed(true, beach, false, idle, 0f, closed), Is.False, "the opening is not done");
            Assert.That(SessionGates.LieAllowed(true, beach, true, BeachSwitchLogic.Phase.FadingOut, 0f, closed), Is.False, "switching");
            Assert.That(SessionGates.LieAllowed(true, beach, true, idle, 0.2f, closed), Is.False, "overlay showing");
            Assert.That(SessionGates.LieAllowed(true, beach, true, idle, 0f, SatchelLogic.State.Open), Is.False, "bag open");
            Assert.That(SessionGates.LieAllowed(true, beach, true, idle, 0f, SatchelLogic.State.Opening), Is.False, "bag opening");
        }

        [Test]
        public void LieAllowed_BagClosing_False()
        {
            Assert.That(SessionGates.LieAllowed(true, SessionLogic.State.Beach, true, BeachSwitchLogic.Phase.Idle, 0f, SatchelLogic.State.Closing), Is.False, "bag closing");
        }
    }
}
