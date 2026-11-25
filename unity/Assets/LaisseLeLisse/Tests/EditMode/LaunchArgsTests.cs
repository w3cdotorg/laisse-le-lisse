using NUnit.Framework;

namespace LaisseLeLisse.Tests
{
    public class LaunchArgsTests
    {
        // Plan 26 (2026-11-25): the handheld's launcher cannot pass a command line freely; lll-args.txt beside the exe can.

        [TearDown]
        public void ClearOverride() => LaunchArgs.Override(null);

        [Test]
        public void Tokens_SplitOnAnyWhitespace()
        {
            Assert.That(LaunchArgs.Tokens("-diag  -lines\t540\n-smoke\r\nladder\r\n", ""), Is.EqualTo(new[] { "-diag", "-lines", "540", "-smoke", "ladder" }));
        }

        [Test]
        public void Tokens_QuotesKeepSpacesAndAreRemoved()
        {
            Assert.That(LaunchArgs.Tokens("-log \"C:\\Program Files\\x y\\out.txt\" -diag", ""), Is.EqualTo(new[] { "-log", "C:\\Program Files\\x y\\out.txt", "-diag" }));
        }

        [Test]
        public void Tokens_SkipsCommentLines()
        {
            Assert.That(LaunchArgs.Tokens("# a note\n-diag\n   # another, indented\n-lines 540 # not a comment here\n", ""),
                Is.EqualTo(new[] { "-diag", "-lines", "540", "#", "not", "a", "comment", "here" }));
            Assert.That(LaunchArgs.Tokens("#only a comment", ""), Is.Empty);
        }

        [Test]
        public void Tokens_ReplacesTheExeToken()
        {
            Assert.That(LaunchArgs.Tokens("-snapshot %EXE%\\snap.txt \"%EXE%/a b\"", "D:\\game"), Is.EqualTo(new[] { "-snapshot", "D:\\game\\snap.txt", "D:\\game/a b" }));
        }

        [Test]
        public void Tokens_NullEmptyOrBlankGiveNothing()
        {
            Assert.That(LaunchArgs.Tokens(null, "x"), Is.Empty);
            Assert.That(LaunchArgs.Tokens("", "x"), Is.Empty);
            Assert.That(LaunchArgs.Tokens(" \r\n\t\n", "x"), Is.Empty);
        }

        [Test]
        public void Merge_FileTokensSitBetweenTheProgramAndWhatWasTyped()
        {
            var merged = LaunchArgs.Merge(new[] { "game.exe", "-lines", "720" }, "-diag -lines 540", "");
            Assert.That(merged, Is.EqualTo(new[] { "game.exe", "-diag", "-lines", "540", "-lines", "720" }));
            Assert.That(RenderSize.ForcedLines(merged), Is.EqualTo(720), "what is typed wins");
        }

        [Test]
        public void Merge_WithoutFileOrCommandLine()
        {
            Assert.That(LaunchArgs.Merge(new[] { "game.exe", "-diag" }, null, ""), Is.EqualTo(new[] { "game.exe", "-diag" }));
            Assert.That(LaunchArgs.Merge(null, "-diag", ""), Is.EqualTo(new[] { "", "-diag" }));
        }

        [Test]
        public void Has_FindsAFlag()
        {
            Assert.That(LaunchArgs.Has(new[] { "a", "-diag" }, "-diag"), Is.True);
            Assert.That(LaunchArgs.Has(new[] { "a", "-diag" }, "-lines"), Is.False);
            Assert.That(LaunchArgs.Has(null, "-diag"), Is.False);
        }

        [Test]
        public void TryValue_TheLastOccurrenceWithAValueWins()
        {
            Assert.That(LaunchArgs.TryValue(new[] { "a", "-lines", "540", "-lines", "720" }, "-lines", out var v), Is.True);
            Assert.That(v, Is.EqualTo("720"));
            Assert.That(LaunchArgs.TryValue(new[] { "a", "-lines", "540", "-lines" }, "-lines", out v), Is.True, "a flag at the very end is skipped, the one before it counts");
            Assert.That(v, Is.EqualTo("540"));
            Assert.That(LaunchArgs.TryValue(new[] { "a", "-lines" }, "-lines", out v), Is.False, "a flag at the very end has no value");
            Assert.That(v, Is.Null);
            Assert.That(LaunchArgs.TryValue(null, "-lines", out v), Is.False);
        }

        [Test]
        public void Override_ReplacesAllAndNullClearsIt()
        {
            LaunchArgs.Override(new[] { "x", "-diag" });
            Assert.That(LaunchArgs.All, Is.EqualTo(new[] { "x", "-diag" }));
            LaunchArgs.Override(null);
            Assert.That(LaunchArgs.All, Is.Not.Null);
            Assert.That(LaunchArgs.ExeFolder, Is.EqualTo(""), "the Editor is not a Windows player");
        }
    }
}
