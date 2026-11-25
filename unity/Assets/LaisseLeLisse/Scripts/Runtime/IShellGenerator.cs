using System.Collections.Generic;

namespace LaisseLeLisse
{
    /// <summary>
    /// What the workbench, the smoke test and the tests need from a shell generator, whichever version it is:
    /// the species it knows, which one a key gives, and a build with the species forced.
    /// </summary>
    public interface IShellGenerator : IFoundGenerator
    {
        /// <summary>The species this generator can build, in line-up order.</summary>
        IReadOnlyList<ShellSpecies> Species { get; }
        /// <summary>Which species this key gives (the first draw).</summary>
        ShellSpecies SpeciesOf(FoundKey key);
        /// <summary>Workbench only: the species forced, every other draw the key's own.</summary>
        FoundModel BuildSpecies(FoundKey key, ShellSpecies species);
    }
}
