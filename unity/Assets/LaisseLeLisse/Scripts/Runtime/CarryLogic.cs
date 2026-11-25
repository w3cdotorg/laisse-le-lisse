using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// The pure side of a carry (plan 22): R pressed, held long enough, becomes a carry in which a virtual pointer, in screen pixels,
    /// follows the locked mouse as far as the field allows (plan 22b: over the bag and the wrack too, where nothing is set down). The session owns the thing and the state; this owns the pointer.
    /// </summary>
    public sealed class CarryLogic
    {
        /// <summary>A key let go before this is a tap: the put back of before.</summary>
        public const float HoldSeconds = 0.25f;
        /// <summary>Metres between a carried thing's lowest point and what is under it.</summary>
        public const float HoverGap = 0.03f;
        /// <summary>Metres of bare ground left between a carried thing and the shadow of the place it will go to: it is held beside that place (to the hand's own side), so that neither the hand
        /// nor the arm nor the thing itself covers that place and its shadow (plan 22b, 2026-11-20: under the thing, the shadow was hidden by the thumb; carried
        /// higher, the arm's cut end came into the frame).</summary>
        public const float SideGap = 0.04f;

        /// <summary>How far beside its landing place a thing of that width (the greater of its two flat sizes) is held: half the thing, half its
        /// shadow, and <see cref="SideGap"/> of bare ground between them.</summary>
        public static float Side(float width) => SideGap + 0.5f * Mathf.Max(0f, width) * (1f + LandingShadowLogic.Grow);

        /// <summary>
        /// Of <see cref="Side"/>, how far across (to the hand's side) and how far beyond (away from the eye) of its landing place a thing is
        /// held: the place and its shadow then lie in front of the thing, down and a little to the left of it on the screen for the right hand.
        /// From a capture of 2026-11-20 (the stone was too far left of the hand: lower and less to the left was wanted): a place was circled 88 px
        /// to the left and 147 px under the stone (0.057 and 0.095 of the frame's height), where the shadow lay 160 px to the left and 60 px
        /// under. Computed with the session's own functions for a stone of 7.3 cm at the same place: 0.061 and 0.111 at 0.57 and 1.1; the
        /// stone there was smaller (about 5.6 cm by its size on the screen), hence 0.62 across. Not seen in a carry by me: the synthesised R did not
        /// reach the Editor in the background that morning.
        /// </summary>
        public const float Across = 0.62f, Beyond = 1.1f;

        /// <summary>Metres: x across (negative for the left hand), y beyond, from the landing place to where a thing of that width is held.</summary>
        public static Vector2 Offset(float width, bool leftHand)
        {
            float side = Side(width);
            return new Vector2((leftHand ? -Across : Across) * side, Beyond * side);
        }
        /// <summary>The ease of the carried thing toward where the pointer is, per second.</summary>
        public const float FollowPerSecond = 12f;

        float held;

        public bool Pressed { get; private set; }
        public bool Carrying { get; private set; }
        public Vector2 Pointer { get; private set; }

        /// <summary>R went down: the virtual pointer starts on the thing's place, in screen pixels.</summary>
        public void Press(Vector2 pointer)
        {
            Pressed = true; Carrying = false; held = 0f; Pointer = pointer;
        }

        /// <summary>True on the one frame the hold becomes a carry. A key let go before the hold ends ends the press.</summary>
        public bool Tick(float dt, bool keyHeld)
        {
            if (!Pressed || Carrying) return false;
            if (!keyHeld) { End(); return false; }
            held += dt;
            if (held < HoldSeconds) return false;
            Carrying = true;
            return true;
        }

        /// <summary>The whole delta if allowed there, else its x alone, else its y alone, else nothing. Only while carrying.</summary>
        public void Move(Vector2 delta, System.Func<Vector2, bool> allowed)
        {
            if (!Carrying) return;
            var whole = Pointer + delta;
            if (allowed == null || allowed(whole)) { Pointer = whole; return; }
            var x = Pointer + new Vector2(delta.x, 0f);
            if (delta.x != 0f && allowed(x)) { Pointer = x; return; }
            var y = Pointer + new Vector2(0f, delta.y);
            if (delta.y != 0f && allowed(y)) Pointer = y;
        }

        public void End()
        {
            Pressed = false; Carrying = false; held = 0f; Pointer = Vector2.zero;
        }

        /// <summary>The share of the way to the target a frame of <paramref name="dt"/> covers: the same over two half frames as over one.</summary>
        public static float Follow(float dt) => 1f - Mathf.Exp(-FollowPerSecond * dt);
    }
}
