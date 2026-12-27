using System;
using PeglinBalatroScore.Core;

namespace PeglinBalatroScore
{
    /// <summary>
    /// For other mods (found by this simple type name in the plugin's assembly, GUID "PeglinBalatroScore").
    /// Members are only ever added; nothing here changes meaning. Call it and answer its callbacks on Unity's main thread.
    /// </summary>
    public static class BalatroScoreApi
    {
        internal static readonly TargetProviderRegistry Providers =
            new TargetProviderRegistry(message => Plugin.Log?.LogWarning(message));

        private static readonly GuidRegistry<Func<string, bool>> Suppressors =
            new GuidRegistry<Func<string, bool>>("score HUD suppressor", message => Plugin.Log?.LogWarning(message));

        private static readonly GuidRegistry<Action<string, long, long>> Listeners =
            new GuidRegistry<Action<string, long, long>>("score listener", message => Plugin.Log?.LogWarning(message));

        /// <summary>Version of this API: 2 (1.2.0 added the run slot and resume providers); 1 in 1.1.0.</summary>
        public static int ApiVersion => 2;

        /// <summary>
        /// The target the HUD is using: what it picked for the latest shot (0 before the first one). It is kept
        /// until the next shot, so the last winning shot's OVERKILL still compares against it; it is the player's
        /// max HP after a healing shot.
        /// </summary>
        public static long CurrentTarget => ScoreHud.Instance != null ? ScoreHud.Instance.CurrentTarget : 0;

        /// <summary>
        /// Sets the target HP for the flames and OVERKILL, asked at the start of each damaging shot. A value
        /// 0 or less means no opinion; a positive value is used exactly as given, even if it is lower than the boss's HP.
        /// Registering again with the same GUID replaces the old provider; a null provider removes it, and a null or
        /// empty GUID is ignored. Healing shots ignore it.
        /// </summary>
        public static void SetTargetProvider(string guid, Func<long> provider)
        {
            Providers.Set(guid, provider);
        }

        /// <summary>
        /// Hides parts of the HUD. Asked often (up to every frame; don't rely on when) for each part by name:
        /// <c>"score"</c> (the whole score: its OVERKILL stamp, NEW BEST sticker, labels and hover tooltip with it),
        /// <c>"overkill"</c> (only the OVERKILL/OVERHEAL stamp), <c>"new_best"</c> (only the NEW BEST sticker),
        /// <c>"labels"</c> (only the CRIT/MULTIBALL/HEAL row), <c>"bomb_chest"</c> (the bomb chest; one in progress is dropped without its burst, and stays gone until
        /// that turn's bombs are all thrown). New parts may be added, so return false for names you don't know unless you
        /// mean to hide everything. True from any suppressor hides that part. Scoring and listeners carry on while
        /// hidden. Keep it cheap. Same GUID rules as <see cref="SetTargetProvider"/>.
        /// </summary>
        public static void SetHudSuppressor(string guid, Func<string, bool> suppress)
        {
            Suppressors.Set(guid, suppress);
        }

        /// <summary>
        /// Told once for each scored result, after its final total is known: the kind, the total, and the target it was
        /// measured against. Kinds: <c>"shot"</c> (a damaging shot; the total is the damage the attack goes out with, told
        /// when the attack goes out, or when the next shot is fired or the battle ends if there is no attack),
        /// <c>"heal"</c> (a healing shot; the target is the player's max HP) and <c>"bombs"</c> (Peglin's thrown bombs
        /// for a turn: each bomb's damage after relics, counted once however many enemies it hits, told when the next
        /// shot is fired or the battle ends; the target is the latest damaging shot's). New kinds may be added, so ignore
        /// ones you don't know. Told whether or not the HUD is showing. A shot is not told if the battle disappears while
        /// it is in play (quitting to the menu). Every listener is told; one that throws is logged once and skipped.
        /// Same GUID rules as <see cref="SetTargetProvider"/>.
        /// </summary>
        public static void SetScoreListener(string guid, Action<string, long, long> listener)
        {
            Listeners.Set(guid, listener);
        }

        /// <summary>
        /// Names the slot the run being played belongs to, for a mode that keeps its runs apart from the normal game's
        /// (its own mode or save). Each slot keeps its own best shot, so the modes never replace each other's. Asked
        /// whenever the best is read or changed (keep it cheap); null or blank means no opinion. The first registrant
        /// (in registration order) with a name decides; with none, the run is the normal game's. Answer with the slot from the
        /// moment a run of yours starts (before the game's GameInit.Start) until it ends, or its shots land in the normal
        /// game's slot. Same GUID rules as <see cref="SetTargetProvider"/>.
        /// </summary>
        public static void SetRunSlotProvider(string guid, Func<string> slot)
        {
            SlotProviders.Set(guid, slot);
        }

        /// <summary>
        /// For a mode that continues a saved run of its own through the game's new-game start: asked as each new game
        /// starts (before the game's GameInit.Start), true means that start continues an existing run, so the run keeps
        /// its best shot instead of starting it again. Keep answering true until GameInit.Start has finished. True from any
        /// registrant counts. Same GUID rules as <see cref="SetTargetProvider"/>.
        /// </summary>
        public static void SetRunResumeProvider(string guid, Func<bool> resuming)
        {
            ResumeProviders.Set(guid, resuming);
        }

        /// <summary>Removes everything the GUID registered.</summary>
        public static void RemoveAll(string guid)
        {
            Providers.RemoveAll(guid);
            Suppressors.RemoveAll(guid);
            Listeners.RemoveAll(guid);
            SlotProviders.RemoveAll(guid);
            ResumeProviders.RemoveAll(guid);
        }

        private static readonly GuidRegistry<Func<string>> SlotProviders =
            new GuidRegistry<Func<string>>("run slot provider", message => Plugin.Log?.LogWarning(message));

        private static readonly GuidRegistry<Func<bool>> ResumeProviders =
            new GuidRegistry<Func<bool>>("run resume provider", message => Plugin.Log?.LogWarning(message));

        /// <summary>The slot the run being played belongs to: the first name a provider gives, or "" for the normal game.</summary>
        internal static string RunSlot()
        {
            string slot = string.Empty;
            SlotProviders.Any(provider =>
            {
                slot = BestShotBook.Clean(provider());
                return slot.Length > 0;
            });
            return slot;
        }

        /// <summary>True when a provider says the new game now starting continues one of its runs.</summary>
        internal static bool IsResumingRun()
        {
            return ResumeProviders.Any(resuming => resuming());
        }

        internal const string PartScore = "score";
        internal const string PartOverkill = "overkill";
        internal const string PartBombChest = "bomb_chest";
        internal const string PartNewBest = "new_best";
        internal const string PartLabels = "labels";

        /// <summary>True while any suppressor asks for this part to be hidden.</summary>
        internal static bool IsSuppressed(string part)
        {
            return Suppressors.Any(suppress => suppress(part));
        }

        internal static void ReportShot(bool heal, long total, long target)
        {
            string kind = heal ? "heal" : "shot";
            Report(kind, total, target);
        }

        internal static void ReportBombs(long total, long target)
        {
            Report("bombs", total, target);
        }

        private static void Report(string kind, long total, long target)
        {
            Listeners.Each(listener => listener(kind, total, target));
        }
    }
}
