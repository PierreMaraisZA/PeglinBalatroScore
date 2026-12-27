namespace PeglinBalatroScore.Core
{
    /// <summary>Whether the score widget should be on screen. Pure, so it can be tested.</summary>
    public static class HudVisibility
    {
        /// <summary>
        /// Whether the score should show this frame.
        /// An end-of-run screen (the win cutscene, credits, the Core question) always puts it away. After the battle
        /// has ended, a shot's total still on show finishes its hold and fades as normal, but only while the battle
        /// scene is still up, and the empty 0 x 0 box doesn't come back. During a battle, a shot in play or its total
        /// on show keeps it up, and between shots it shows while the enemy scroll is visible. Pausing doesn't hide it.
        /// </summary>
        /// <param name="showScore">The ShowScore setting.</param>
        /// <param name="suppressed">Another mod asked for the score to be hidden.</param>
        /// <param name="endOfRun">An end-of-run screen is showing.</param>
        /// <param name="battleEnded">The game has ended this battle (BattleController.OnBattleEnded has fired).</param>
        /// <param name="phase">Where the score is in its shot cycle.</param>
        /// <param name="inBattle">The battle scene is up and the game isn't in map navigation.</param>
        /// <param name="scrollVisible">The enemy info scroll is showing (or can't be found).</param>
        public static bool ShouldShow(bool showScore, bool suppressed, bool endOfRun, bool battleEnded, ScorePhase phase,
            bool inBattle, bool scrollVisible)
        {
            if (!showScore || suppressed || endOfRun)
            {
                return false;
            }
            if (battleEnded)
            {
                return phase != ScorePhase.Ready && inBattle;
            }
            return phase != ScorePhase.Ready || (inBattle && scrollVisible);
        }
    }
}
