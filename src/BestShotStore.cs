using System;
using System.IO;
using BepInEx;
using HarmonyLib;
using PeglinBalatroScore.Core;

namespace PeglinBalatroScore
{
    /// <summary>
    /// Keeps the run's best shot in the mod's own file, BepInEx/config/PeglinBalatroScore.best.txt, so quitting and
    /// continuing a run keeps it. The game's save is never touched. Other mods can keep their runs in a slot of their own
    /// (<see cref="BalatroScoreApi.SetRunSlotProvider"/>), so their runs and the normal run each keep their own best.
    /// </summary>
    internal static class BestShotStore
    {
        private static BestShotBook _book;

        private static string FilePath => Path.Combine(Paths.ConfigPath, "PeglinBalatroScore.best.txt");

        /// <summary>The run being played, as the game identifies it (set for random runs too).</summary>
        internal static string CurrentSeed => StaticGameData.currentSeed ?? string.Empty;

        private static BestShotBook Book
        {
            get
            {
                if (_book == null)
                {
                    _book = Load();
                }
                return _book;
            }
        }

        /// <summary>The best of the run being played, in the slot another mod names for it (the normal game's by default).</summary>
        private static BestShot Best => Book.For(BalatroScoreApi.RunSlot());

        /// <summary>The current run's best, or null if there isn't one yet.</summary>
        internal static long? RunBest => Best.BestFor(CurrentSeed);

        /// <summary>A damaging shot's total (offered again if it is corrected). True when it beats the run's earlier best.</summary>
        internal static bool Offer(int shot, long total)
        {
            if (Best.Offer(CurrentSeed, shot, total, out bool isNewBest))
            {
                Save();
            }
            return isNewBest;
        }

        internal static void NewRun()
        {
            if (Best.NewRun(CurrentSeed))
            {
                Save();
            }
        }

        /// <summary>True when the file exists but couldn't be read: nothing is saved then, so its other slots aren't lost.</summary>
        private static bool _loadFailed;

        private static string TempPath => FilePath + ".tmp";

        private static BestShotBook Load()
        {
            try
            {
                // A save interrupted between writing the copy and moving it into place leaves only the copy.
                string path = File.Exists(FilePath) ? FilePath : File.Exists(TempPath) ? TempPath : null;
                return path != null ? BestShotBook.Parse(File.ReadAllText(path)) : new BestShotBook();
            }
            catch (Exception e)
            {
                _loadFailed = true;
                Plugin.Log.LogWarning($"Couldn't read the best shot file, so bests aren't saved until the game restarts. {e.Message}");
                return new BestShotBook();
            }
        }

        private static void Save()
        {
            if (_loadFailed)
            {
                return;
            }
            try
            {
                // Write a copy first, so a crash mid-write can't leave a half-written file behind.
                File.WriteAllText(TempPath, Book.Serialize());
                if (File.Exists(FilePath))
                {
                    File.Replace(TempPath, FilePath, null);
                }
                else
                {
                    File.Move(TempPath, FilePath);
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"Couldn't save the best shot file. {e.Message}");
            }
        }
    }

    /// <summary>
    /// A new game starts its best from scratch, even on the same seed. A continued run keeps it, including one another
    /// mod continues through the game's new-game start (<see cref="BalatroScoreApi.SetRunResumeProvider"/>).
    /// </summary>
    [HarmonyPatch(typeof(GameInit), "Start")]
    internal static class NewRunPatch
    {
        private static readonly AccessTools.FieldRef<GameInit, LoadMapData> LoadDataRef =
            AccessTools.FieldRefAccess<GameInit, LoadMapData>("LoadData");

        // Asked before Start, while the mod starting the run still knows it is continuing one.
        private static void Prefix(GameInit __instance, out bool __state)
        {
            __state = false;
            try
            {
                LoadMapData data = LoadDataRef(__instance);
                __state = data != null && data.NewGame && !BalatroScoreApi.IsResumingRun();
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"Couldn't tell whether a new run started; the best shot carries on. {e.Message}");
            }
        }

        // After Start, which gives a random run its seed.
        private static void Postfix(bool __state)
        {
            if (__state)
            {
                BestShotStore.NewRun();
            }
        }
    }
}
