namespace LaisseLeLisse
{
    /// <summary>
    /// Pebble generator, version 4: exactly version 3's stone (same shape, same look, same bake), plus, for a few stones,
    /// something that polishing reveals (see <see cref="PebbleReveal"/>). The reveal is drawn from its own stream
    /// (<see cref="RevealDraw.Stream"/>) after version 3 has built the stone, so version 3's draws are not touched. A stone
    /// that hides nothing is a version 3 stone untouched, on the stone's recipe. A hole is the one reveal that touches the
    /// shape: the stone's own arrays stay version 3's and a tube is appended (see <see cref="PebblePierce"/>).
    /// FROZEN since plan 21: a changed value changes every kept stone or shard; a new look is a new generator version. (PebbleGoldenV4Tests pins it.)
    /// </summary>
    public sealed class PebbleGeneratorV4 : IFoundGenerator
    {
        public int Version => 4;
        public FoundKind Kind => FoundKind.Pebble;

        readonly PebbleGeneratorV3 stone;

        public PebbleGeneratorV4() : this(null) { }
        public PebbleGeneratorV4(PebbleShapeLibrary library) { stone = new PebbleGeneratorV3(library); }

        /// <summary>Main thread, idempotent: loads the shape library from Resources.</summary>
        public void Prepare() => stone.Prepare();

        public FoundModel Build(FoundKey key) => Make(key, null, null);

        /// <summary>What this key's own draw says it hides.</summary>
        public PebbleReveal RevealOf(FoundKey key) => Make(key, null, null).Look is RevealLook reveal ? reveal.Kind : PebbleReveal.None;

        /// <summary>Workbench, smoke and tests: the stone of this key with this reveal (and this family when given), whatever its own draw said.</summary>
        public FoundModel BuildWithReveal(FoundKey key, PebbleReveal reveal, PebbleFamily? family = null) => Make(key, reveal, family);

        FoundModel Make(FoundKey key, PebbleReveal? forced, PebbleFamily? family)
        {
            // Version 3 reads only the seed and the beach of the key.
            var model = family.HasValue ? stone.BuildForFamily(key, family.Value) : stone.Build(key);
            var stoneLook = (PebbleLook)model.Look;
            var rng = RevealDraw.Stream(key.Seed);
            double chance = rng.NextDouble(), which = rng.NextDouble();   // always drawn: a forced reveal draws its numbers where the natural one would
            var kind = forced ?? RevealDraw.Pick(stoneLook.Family, model.Shape.Size.y, chance, which);
            if (kind == PebbleReveal.None) return model;
            var look = RevealLook.Draw(kind, stoneLook, model.Shape, rng);
            if (kind == PebbleReveal.Hole && forced == null && !PebblePierce.MouthsAreSound(look.TopMouth, look.BottomMouth, RevealDraw.HoleMaxMouthDegrees))
            {
                // Mouths too wide, or a hole whose circle leaves the stone somewhere: the stone falls back as a too-thick one does. A forced hole is always pierced.
                kind = RevealDraw.InsteadOfAHole(stoneLook.Family);
                if (kind == PebbleReveal.None) return model;
                look = RevealLook.Draw(kind, stoneLook, model.Shape, rng);   // after the hole's own draw, from the same stream
            }
            model.Look = look;
            if (kind == PebbleReveal.Hole) model.Shape = PebblePierce.Pierce(model.Shape, look.HoleRadius);
            return model;
        }
    }
}
