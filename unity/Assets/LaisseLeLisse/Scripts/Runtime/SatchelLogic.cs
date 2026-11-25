using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// The satchel (spec §3.6): closed on the sand, opening (the view tilts, the flap lifts), open with
    /// the kept pebbles laid in the lining, newest in front and the older rows further in, scrolled by
    /// dragging when they overflow; a bag that overflows opens a few rows in and glides back to the
    /// newest, so the lining is seen to scroll. Pure; BeachSession drives it and SatchelView draws it.
    /// </summary>
    public sealed class SatchelLogic
    {
        public enum State { Closed, Opening, Open, Closing }

        public const int Columns = 3, VisibleRows = 3;
        public const float ColumnPitch = 0.075f, RowPitch = 0.075f;   // metres in the lining: pebbles are 3 to 9 cm, five columns overlapped (2026-11-05)
        public const float MaxGlideRows = 2f;   // the glide starts at most this far in, so a big collection does not bake every pebble on the way (2026-11-10)
        public const float GlideSeconds = 1.2f;   // by eye, 2026-11-10
        public float OpenSeconds = 0.8f;

        public State Current { get; private set; } = State.Closed;
        public float Open01 { get; private set; }
        public float Scroll { get; private set; }
        public int Count { get; private set; }
        public bool JustOpened { get; private set; }
        public bool JustClosed { get; private set; }
        public bool PickingAllowed => Current == State.Open;
        public bool Gliding { get; private set; }
        public bool HasRowsBeyond => Rows > VisibleRows;
        public int Rows => (Count + Columns - 1) / Columns;

        float t, glideT, glideFrom;
        bool openPending;   // JustOpened is raised on the first Tick after Toggle, like JustClosed on the tick that closes

        /// <summary>Closed → Opening (count fixes the layout), Open → Closing. False when refused or mid-move.</summary>
        public bool Toggle(bool allowed, int count)
        {
            if (!allowed) return false;
            if (Current == State.Closed) { Count = Mathf.Max(0, count); t = 0f; Current = State.Opening; openPending = true;
                glideFrom = HasRowsBeyond ? Mathf.Min(Rows - VisibleRows, MaxGlideRows) : 0f;
                Scroll = glideFrom; glideT = 0f; Gliding = glideFrom > 0f;
                return true; }
            if (Current == State.Open) { t = 0f; Current = State.Closing; Gliding = false; return true; }
            return false;
        }

        public void Tick(float dt)
        {
            JustOpened = openPending; openPending = false; JustClosed = false;
            switch (Current)
            {
                case State.Opening:
                    t += dt; Open01 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / OpenSeconds));
                    if (t >= OpenSeconds) { Open01 = 1f; Current = State.Open; }
                    break;
                case State.Open:   // the glide runs once the bag is open: while it opens, the further rows are what is seen
                    if (Gliding)
                    {
                        glideT += dt;
                        if (glideT >= GlideSeconds) { Scroll = 0f; Gliding = false; }
                        else Scroll = glideFrom * (1f - Mathf.SmoothStep(0f, 1f, glideT / GlideSeconds));
                    }
                    break;
                case State.Closing:
                    t += dt; Open01 = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / OpenSeconds));
                    if (t >= OpenSeconds) { Open01 = 0f; Current = State.Closed; JustClosed = true; }
                    break;
            }
        }

        /// <summary>Rows of scroll; clamped so the lining never shows past its last three rows. Ends the glide where it is (when open and the delta is not zero).</summary>
        public void ScrollBy(float rows)
        {
            if (rows != 0f && Current == State.Open) Gliding = false;   // a zero delta, or a call while the bag opens, leaves the glide alone
            Scroll = Mathf.Clamp(Scroll + rows, 0f, Mathf.Max(0, Rows - VisibleRows));
        }

        /// <summary>Index 0 = newest, in the front row; x across the columns, z further in with the rows.</summary>
        public Vector3 SlotLocal(int index)
        {
            int row = index / Columns, col = index % Columns;
            return new Vector3((col - (Columns - 1) * 0.5f) * ColumnPitch, 0f, (row - Scroll) * RowPitch);
        }

        public bool SlotVisible(int index)
        {
            float r = index / Columns - Scroll;
            return r >= -0.5f && r <= VisibleRows - 0.5f;
        }
    }
}
