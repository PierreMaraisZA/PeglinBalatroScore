using System;
using System.Globalization;
using System.Text;

namespace PeglinBalatroScore.Core
{
    /// <summary>
    /// The biggest damaging shot of the current run, and whether a shot beats it (NEW BEST). A run is told apart by the
    /// game's run seed; starting a new game resets it even on the same seed. Pure, so it can be tested.
    /// </summary>
    public class BestShot
    {
        /// <summary>The run this best belongs to. Empty before any run.</summary>
        public string Seed { get; private set; } = string.Empty;

        /// <summary>The run's biggest shot so far; 0 when there hasn't been a damaging shot yet.</summary>
        public long Best { get; private set; }

        private int _shot = -1;
        private long _bestBeforeShot;

        /// <summary>The run's best, or null if it belongs to another run or there isn't one yet.</summary>
        public long? BestFor(string seed)
        {
            return Best > 0 && Seed == (seed ?? string.Empty) ? Best : (long?)null;
        }

        /// <summary>A new game started: forget the old best, even if the seed is the same.</summary>
        /// <returns>True if anything changed (worth saving).</returns>
        public bool NewRun(string seed)
        {
            seed = seed ?? string.Empty;
            bool changed = Seed != seed || Best != 0;
            Seed = seed;
            Best = 0;
            _shot = -1;
            _bestBeforeShot = 0;
            return changed;
        }

        /// <summary>
        /// A damaging shot's total, as it is now. The same shot can be offered again with a corrected total; it is
        /// always measured against the best from before that shot, so a correction never counts as beating itself.
        /// </summary>
        /// <param name="shot">Any number that changes from one shot to the next.</param>
        /// <param name="isNewBest">True when this shot beats the run's earlier best. The run's first shot never does.</param>
        /// <returns>True if the stored best changed (worth saving).</returns>
        public bool Offer(string seed, int shot, long total, out bool isNewBest)
        {
            isNewBest = false;
            seed = seed ?? string.Empty;
            bool changed = false;
            if (Seed != seed)
            {
                // A run we have no record of (an older run's file, or no file): start its best from here.
                changed = NewRun(seed);
            }
            if (shot != _shot)
            {
                _shot = shot;
                _bestBeforeShot = Best;
            }
            if (total <= 0)
            {
                return changed;
            }
            // Measured from the best before this shot, so a total corrected downwards lowers the best with it.
            long best = Math.Max(_bestBeforeShot, total);
            if (best != Best)
            {
                Best = best;
                changed = true;
            }
            isNewBest = _bestBeforeShot > 0 && total > _bestBeforeShot;
            return changed;
        }

        /// <summary>The text saved to the mod's own file.</summary>
        public string Serialize()
        {
            StringBuilder text = new StringBuilder();
            text.Append("Seed=").Append(Seed).Append('\n');
            text.Append("Best=").Append(Best.ToString(CultureInfo.InvariantCulture)).Append('\n');
            return text.ToString();
        }

        /// <summary>Reads a saved file. Anything missing or damaged gives an empty record rather than an error.</summary>
        public static BestShot Parse(string text)
        {
            BestShot best = new BestShot();
            if (string.IsNullOrEmpty(text))
            {
                return best;
            }
            string seed = null;
            long value = -1;
            foreach (string rawLine in text.Split('\n'))
            {
                string line = rawLine.Trim();
                int equals = line.IndexOf('=');
                if (equals <= 0)
                {
                    continue;
                }
                string key = line.Substring(0, equals);
                string data = line.Substring(equals + 1);
                if (key == "Seed")
                {
                    seed = data;
                }
                else if (key == "Best" && !long.TryParse(data, NumberStyles.None, CultureInfo.InvariantCulture, out value))
                {
                    value = -1;
                }
            }
            if (seed == null || value < 0)
            {
                return best;
            }
            best.Seed = seed;
            best.Best = value;
            return best;
        }
    }
}
