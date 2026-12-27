namespace PeglinBalatroScore.Core
{
    /// <summary>The short tag shown under the score naming what kind of shot it is. Pure, so it can be tested.</summary>
    public static class ShotLabels
    {
        public const string Crit = "CRIT";
        public const string Multiball = "MULTIBALL";
        public const string Heal = "HEAL";
        public const string Separator = " + ";

        /// <param name="crit">A crit peg has been hit this shot.</param>
        /// <param name="balls">How many balls this shot has fired (extra balls from multiball, summoning circles...).</param>
        /// <param name="heal">The orb heals instead of attacking.</param>
        /// <returns>The labels that apply, joined in a fixed order; empty when none do.</returns>
        public static string Build(bool crit, int balls, bool heal)
        {
            string text = string.Empty;
            if (crit)
            {
                text = Join(text, Crit);
            }
            if (balls > 1)
            {
                text = Join(text, Multiball);
            }
            if (heal)
            {
                text = Join(text, Heal);
            }
            return text;
        }

        private static string Join(string text, string label)
        {
            return text.Length == 0 ? label : text + Separator + label;
        }
    }
}
