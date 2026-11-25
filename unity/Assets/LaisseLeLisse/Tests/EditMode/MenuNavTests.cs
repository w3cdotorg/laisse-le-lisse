using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    /// <summary>The menu's grid of buttons as a controller walks it (plan 26c). Pure.</summary>
    public class MenuNavTests
    {
        static MenuSpot At(int row, int column = 0) => new MenuSpot { Row = row, Column = column };
        static void SpotIs(MenuSpot s, int row, int column, string why = null)
        {
            Assert.That(s.Row, Is.EqualTo(row), why); Assert.That(s.Column, Is.EqualTo(column), why);
        }

        [Test]
        public void Columns_TwoOnTheLanguageRow_OneElsewhere()
        {
            for (int r = 0; r < MenuNav.Rows; r++) Assert.That(MenuNav.Columns(r), Is.EqualTo(r == MenuNav.LanguageRow ? 2 : 1), "row " + r);
        }

        [Test]
        public void Down_WalksTheRows_AndStopsAtQuit()
        {
            var s = At(0);
            for (int r = 1; r < MenuNav.Rows; r++) { s = MenuNav.Move(s, Vector2Int.down); SpotIs(s, r, 0); }
            SpotIs(MenuNav.Move(s, Vector2Int.down), MenuNav.QuitRow, 0, "no wrap past the end");
        }

        [Test]
        public void TheRows_AreEight_WithThePictureBetweenTheLanguageRowAndTheControls()
        {
            Assert.That(MenuNav.Rows, Is.EqualTo(8));
            Assert.That(new[] { MenuNav.LanguageRow, MenuNav.PictureRow, MenuNav.ControlsRow, MenuNav.QuitRow }, Is.EqualTo(new[] { 4, 5, 6, 7 }));
            SpotIs(MenuNav.Move(At(MenuNav.PictureRow), Vector2Int.down), MenuNav.ControlsRow, 0);
            SpotIs(MenuNav.Move(At(MenuNav.ControlsRow), Vector2Int.up), MenuNav.PictureRow, 0);
        }

        [Test]
        public void Up_StopsAtTheFirstBeach()
        {
            SpotIs(MenuNav.Move(At(1), Vector2Int.up), 0, 0);
            SpotIs(MenuNav.Move(At(0), Vector2Int.up), 0, 0, "no wrap");
        }

        [Test]
        public void LanguageRow_RightGoesToHand_LeftBack_AndTheEndsHold()
        {
            var lang = At(MenuNav.LanguageRow);
            var hand = MenuNav.Move(lang, Vector2Int.right);
            SpotIs(hand, MenuNav.LanguageRow, 1);
            SpotIs(MenuNav.Move(hand, Vector2Int.right), MenuNav.LanguageRow, 1, "no wrap");
            SpotIs(MenuNav.Move(hand, Vector2Int.left), MenuNav.LanguageRow, 0);
            SpotIs(MenuNav.Move(lang, Vector2Int.left), MenuNav.LanguageRow, 0);
        }

        [Test]
        public void SingleColumnRows_IgnoreLeftAndRight()
        {
            foreach (int r in new[] { 0, 3, MenuNav.PictureRow, MenuNav.ControlsRow, MenuNav.QuitRow })
            {
                SpotIs(MenuNav.Move(At(r), Vector2Int.left), r, 0, "left on " + r);
                SpotIs(MenuNav.Move(At(r), Vector2Int.right), r, 0, "right on " + r);
            }
        }

        [Test]
        public void LeavingOrEnteringTheLanguageRow_AlwaysLandsOnItsFirstColumn()
        {
            SpotIs(MenuNav.Move(At(3), Vector2Int.down), MenuNav.LanguageRow, 0, "entering from above");
            SpotIs(MenuNav.Move(At(MenuNav.PictureRow), Vector2Int.up), MenuNav.LanguageRow, 0, "entering from below");
            SpotIs(MenuNav.Move(At(MenuNav.LanguageRow, 1), Vector2Int.down), MenuNav.PictureRow, 0, "leaving down from the hand");
            SpotIs(MenuNav.Move(At(MenuNav.LanguageRow, 1), Vector2Int.up), 3, 0, "leaving up from the hand");
        }

        [Test]
        public void ADiagonal_AppliesYOnly()
        {
            SpotIs(MenuNav.Move(At(0), new Vector2Int(1, -1)), 1, 0);
            SpotIs(MenuNav.Move(At(MenuNav.LanguageRow), new Vector2Int(1, 1)), 3, 0, "up, and no step to the right");
            SpotIs(MenuNav.Move(At(2), Vector2Int.zero), 2, 0, "no move, no change");
        }

        [Test]
        public void OfBeach_IsTheRowOfTheIndex_Clamped()
        {
            for (int i = 0; i < 4; i++) SpotIs(MenuNav.OfBeach(i), i, 0);
            SpotIs(MenuNav.OfBeach(-3), 0, 0);
            SpotIs(MenuNav.OfBeach(9), 3, 0);
        }
    }
}
