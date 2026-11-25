using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>A place in the menu's grid: a row and a column in it.</summary>
    public struct MenuSpot { public int Row, Column; }

    /// <summary>
    /// The menu seen as rows of buttons, so that a controller can move a selection without a pointer (plan 26c). Pure: the overlay maps a spot to its button.
    /// Rows: beach 1 to 4 (0 to 3), language and hand side by side (4), the picture's fineness (5, plan 28), controls (6), quit (7). The list of the controls has one button, Back, and needs no grid.
    /// </summary>
    public static class MenuNav
    {
        public const int LanguageRow = 4, PictureRow = 5, ControlsRow = 6, QuitRow = 7, Rows = 8;

        /// <summary>Two buttons side by side on the language row, one everywhere else.</summary>
        public static int Columns(int row) => row == LanguageRow ? 2 : 1;

        /// <summary>
        /// One step, never a wrap (up on the first button stays there). Up is <c>move.y &gt; 0</c>. A diagonal moves along y only, so a stick that wobbles never skips a row.
        /// Leaving or entering the two-button row lands on its first column: the buttons below and above are centred, there is no column to keep.
        /// </summary>
        public static MenuSpot Move(MenuSpot from, Vector2Int move)
        {
            var to = from;
            if (move.y != 0)
            {
                to.Row = Mathf.Clamp(from.Row + (move.y > 0 ? -1 : 1), 0, Rows - 1);
                if (to.Row != from.Row)
                    to.Column = (from.Row == LanguageRow || to.Row == LanguageRow) ? 0 : Mathf.Min(from.Column, Columns(to.Row) - 1);
            }
            else if (move.x != 0)
            {
                to.Column = Mathf.Clamp(from.Column + (move.x > 0 ? 1 : -1), 0, Columns(from.Row) - 1);
            }
            return to;
        }

        /// <summary>The first column of the row of a beach's button; the index is clamped to the four beaches.</summary>
        public static MenuSpot OfBeach(int beachIndex) => new MenuSpot { Row = Mathf.Clamp(beachIndex, 0, 3), Column = 0 };
    }
}
