using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace PeglinBalatroScore
{
    [BepInPlugin(Guid, Name, Version)]
    public class Plugin : BaseUnityPlugin
    {
        // BepInEx names the config file after the GUID, so this gives BepInEx/config/PeglinBalatroScore.cfg.
        public const string Guid = "PeglinBalatroScore";
        public const string Name = "PeglinBalatroScore";
        public const string Version = "1.2.0";

        /// <summary>The Peglin version this mod was built and tested against (Unity's Application.version).</summary>
        public const string SupportedGameVersion = "2.0.20";

        /// <summary>The oldest Peglin version it is compatible with. Every version from this one to SupportedGameVersion logs no warning.</summary>
        public const string OldestGameVersion = "2.0.12";

        internal static ManualLogSource Log;

        internal static ConfigEntry<bool> ShowScore;
        internal static ConfigEntry<float> ResultSeconds;
        internal static ConfigEntry<bool> ShowFlames;
        internal static ConfigEntry<bool> ShakeNumbers;
        internal static ConfigEntry<bool> ShowOverkill;
        internal static ConfigEntry<bool> CountUp;
        internal static ConfigEntry<bool> ShowNewBest;
        internal static ConfigEntry<bool> ShowShotLabels;
        internal static ConfigEntry<float> Scale;
        internal static ConfigEntry<float> OffsetX;
        internal static ConfigEntry<float> OffsetY;
        internal static ConfigEntry<bool> EnableLogging;
        internal static ConfigEntry<bool> ShowBombChest;
        internal static ConfigEntry<float> ChestScale;

        private void Awake()
        {
            Log = Logger;

            ShowScore = Config.Bind("General", "ShowScore", true,
                "Show the pegs x damage score above the enemy scroll during battles.");
            ResultSeconds = Config.Bind("General", "ResultSeconds", 3f,
                new ConfigDescription("How long the final total stays on screen after a shot, in real seconds (game speed doesn't shorten it).",
                    new AcceptableValueRange<float>(0.5f, 10f)));
            ShowFlames = Config.Bind("Effects", "ShowFlames", true,
                "Flames grow behind the score as it closes in on the act boss's max HP, and burst when it passes it.");
            ShakeNumbers = Config.Bind("Effects", "ShakeNumbers", true,
                "The numbers shake harder the closer the score gets to the act boss's max HP.");
            ShowOverkill = Config.Bind("Effects", "ShowOverkill", true,
                "Stamp a flaming OVERKILL above the result when a shot's damage beats the act boss's max HP (a green OVERHEAL when healing past your max HP).");
            CountUp = Config.Bind("Effects", "CountUp", true,
                "The final total rolls up to its value in a fraction of a second instead of appearing at once.");
            ShowNewBest = Config.Bind("Effects", "ShowNewBest", true,
                "Flash NEW BEST! on a shot that beats the run's biggest shot so far. The run's best is kept in the hover tooltip either way.");
            ShowShotLabels = Config.Bind("Effects", "ShowShotLabels", true,
                "Name the shot under the score: CRIT when a crit peg is hit, MULTIBALL when more than one ball is in play, HEAL for a healing orb.");
            Scale = Config.Bind("Position", "Scale", 1f,
                new ConfigDescription("Size of the score, relative to the width of the enemy scroll.", new AcceptableValueRange<float>(0.5f, 2f)));
            OffsetX = Config.Bind("Position", "OffsetX", 0f,
                "Move the score left (negative) or right (positive), in pixels at 1920x1080.");
            OffsetY = Config.Bind("Position", "OffsetY", 0f,
                "Move the score down (negative) or up (positive), in pixels at 1920x1080.");
            EnableLogging = Config.Bind("General", "EnableLogging", true,
                "Write informational messages (the boss HP target for each act) to the BepInEx log.");
            ShowBombChest = Config.Bind("Bomb Chest", "ShowBombChest", true,
                "A see-through chest behind Peglin catches a bomb as each one is lit, blows apart with Peglin's last bomb, and shows the bombs' total damage.");
            ChestScale = Config.Bind("Bomb Chest", "ChestScale", 1f,
                new ConfigDescription("Size of the chest, relative to Peglin.", new AcceptableValueRange<float>(0.5f, 2f)));

            CheckGameVersion();
            new Harmony(Guid).PatchAll();
            ScoreHud.Ensure();
#if DEBUG
            Log.LogInfo($"{Name} {Version} loaded (DEBUG build).");
#else
            Log.LogInfo($"{Name} {Version} loaded.");
#endif
        }

        /// <summary>
        /// Warns when Peglin isn't the version this mod was built for: it reads the game's private battle fields, so a
        /// game update that renames them can make the score stop updating.
        /// </summary>
        private void CheckGameVersion()
        {
            string gameVersion = Application.version;
            if (Core.GameVersionRange.Contains(gameVersion, OldestGameVersion, SupportedGameVersion))
            {
                return;
            }
            Log.LogWarning($"{Name} {Version} was made for Peglin v{SupportedGameVersion} and is compatible down to v{OldestGameVersion}, but this is Peglin v{gameVersion}. " +
                "The score may not work correctly until the mod is updated for this game version.");
        }
    }
}
