namespace LaisseLeLisse
{
    /// <summary>What the session allows this frame, in one place (review of plan 4: scattered gates let an overlay click lift a pebble).</summary>
    public static class SessionGates
    {
        public enum EscapeTarget { None, PutBackKept, CloseSatchel, Overlay }

        /// <summary>The cursor is locked (unbounded deltas, hidden) only while a pebble is in hand: turning it must not stop at the screen edge.</summary>
        public static bool CursorLocked(bool holdingAny) => holdingAny;

        /// <summary>Nothing held, on the beach, no overlay showing at all, no switch running, the satchel at rest (closed or open, never mid-move).</summary>
        public static bool PickingAllowed(bool holdingNothing, SessionLogic.State state, float overlayAlpha, BeachSwitchLogic.Phase switchPhase, SatchelLogic.State satchel)
            => holdingNothing && state == SessionLogic.State.Beach && overlayAlpha <= 0f && switchPhase == BeachSwitchLogic.Phase.Idle
               && (satchel == SatchelLogic.State.Closed || satchel == SatchelLogic.State.Open);

        /// <summary>What Escape does: a kept pebble in hand goes back; a beach pebble in hand: nothing; an open satchel closes; otherwise the overlay.</summary>
        public static EscapeTarget EscapeFor(bool holdingKept, bool holdingAny, SatchelLogic.State satchel, bool overlayAllowed)
        {
            if (holdingKept) return EscapeTarget.PutBackKept;
            if (holdingAny) return EscapeTarget.None;
            if (satchel == SatchelLogic.State.Open) return EscapeTarget.CloseSatchel;
            if (satchel != SatchelLogic.State.Closed) return EscapeTarget.None;
            return overlayAllowed ? EscapeTarget.Overlay : EscapeTarget.None;
        }

        /// <summary>B or a click on the bag: nothing held, on the beach, no overlay, no switch, the opening done.</summary>
        public static bool SatchelToggleAllowed(bool holdingNothing, SessionLogic.State state, float overlayAlpha, BeachSwitchLogic.Phase switchPhase, bool openingDone)
            => holdingNothing && state == SessionLogic.State.Beach && overlayAlpha <= 0f && switchPhase == BeachSwitchLogic.Phase.Idle && openingDone;

        /// <summary>A long press on B tips the bag out (plan 13): nothing held, on the beach, no overlay, no switch, the satchel open.</summary>
        public static bool TipAllowed(bool handEmpty, SessionLogic.State state, float overlayAlpha, BeachSwitchLogic.Phase switchPhase, SatchelLogic.State satchel)
            => handEmpty && state == SessionLogic.State.Beach && overlayAlpha <= 0f && switchPhase == BeachSwitchLogic.Phase.Idle && satchel == SatchelLogic.State.Open;

        /// <summary>Nothing held, on the beach, the opening done, no switch running, the satchel closed.</summary>
        public static bool OverlayAllowed(bool holdingNothing, SessionLogic.State state, bool openingDone, BeachSwitchLogic.Phase switchPhase, SatchelLogic.State satchel)
            => holdingNothing && state == SessionLogic.State.Beach && openingDone && switchPhase == BeachSwitchLogic.Phase.Idle && satchel == SatchelLogic.State.Closed;

        /// <summary>L lies the eye down (plan 25): nothing held, on the beach, the opening done, no switch running, no overlay showing, the satchel closed.</summary>
        public static bool LieAllowed(bool holdingNothing, SessionLogic.State state, bool openingDone, BeachSwitchLogic.Phase switchPhase, float overlayAlpha, SatchelLogic.State satchel)
            => holdingNothing && state == SessionLogic.State.Beach && openingDone && switchPhase == BeachSwitchLogic.Phase.Idle && overlayAlpha <= 0f && satchel == SatchelLogic.State.Closed;

        /// <summary>Keys 1/2/3 and the overlay's beach buttons: nothing held, on the beach, no switch running, the satchel closed.</summary>
        public static bool BeachSwitchAllowed(bool holdingNothing, SessionLogic.State state, BeachSwitchLogic.Phase switchPhase, SatchelLogic.State satchel)
            => holdingNothing && state == SessionLogic.State.Beach && switchPhase == BeachSwitchLogic.Phase.Idle && satchel == SatchelLogic.State.Closed;

        /// <summary>A flick lets go of what is held (plan 18): holding (not lifting, licking, keeping, returning), the opening done, no switch running, no overlay showing, the bag not tipping, the view ready.</summary>
        public static bool ThrowAllowed(SessionLogic.State state, bool openingDone, BeachSwitchLogic.Phase switchPhase, float overlayAlpha, bool tipping, bool viewReady)
            => state == SessionLogic.State.Holding && openingDone && switchPhase == BeachSwitchLogic.Phase.Idle && overlayAlpha <= 0f && !tipping && viewReady;

        /// <summary>A guard, not a taste value: a tide lands in under a second (2026-11-10). Past it the black screen lifts anyway.</summary>
        public const float MaxBlackHoldSeconds = 10f;

        /// <summary>The tide is in when its layout is ready, or when the black has been held for <see cref="MaxBlackHoldSeconds"/>: never for ever.</summary>
        public static bool TideIn(bool layoutReady, float heldSeconds) => layoutReady || heldSeconds >= MaxBlackHoldSeconds;

        /// <summary>The title card shows once ever, and never when the file is read-only: that is a newer build's file, the app has been opened before.</summary>
        public static bool TitleCardAllowed(bool shown, bool readOnly) => !shown && !readOnly;
    }
}
