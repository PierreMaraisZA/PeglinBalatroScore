using System;

namespace PeglinBalatroScore.Core
{
    /// <summary>Whether a game version is one the mod works on. Pure, so it can be tested.</summary>
    public static class GameVersionRange
    {
        /// <summary>True when <paramref name="version"/> lies from <paramref name="oldest"/> to <paramref name="newest"/>, both included.
        /// A version that can't be read is not in range.</summary>
        public static bool Contains(string version, string oldest, string newest)
        {
            if (!TryRead(version, out Version v) || !TryRead(oldest, out Version low) || !TryRead(newest, out Version high))
            {
                return false;
            }
            return v >= low && v <= high;
        }

        private static bool TryRead(string text, out Version version)
        {
            version = null;
            return !string.IsNullOrWhiteSpace(text) && Version.TryParse(text.Trim(), out version);
        }
    }
}
