using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace PeglinBalatroScore.Core
{
    /// <summary>
    /// One <see cref="BestShot"/> per run slot, so a run another mod keeps apart from the normal one (its own mode, its
    /// own save) never replaces the normal run's best, or the other way round. The empty slot is the normal game's.
    /// Pure, so it can be tested.
    /// </summary>
    public class BestShotBook
    {
        private const string SlotKey = "Slot=";

        private readonly Dictionary<string, BestShot> _slots = new Dictionary<string, BestShot>();

        /// <summary>The slots with a record, the normal game's ("") first.</summary>
        public IEnumerable<string> Slots => _slots.Keys.OrderBy(s => s.Length == 0 ? 0 : 1).ThenBy(s => s, System.StringComparer.Ordinal);

        /// <summary>The slot's best, made empty the first time it is asked for. Null or blank means the normal game's slot.</summary>
        public BestShot For(string slot)
        {
            slot = Clean(slot);
            if (!_slots.TryGetValue(slot, out BestShot best))
            {
                best = new BestShot();
                _slots[slot] = best;
            }
            return best;
        }

        /// <summary>A slot name as it is kept: trimmed, one line, null and blank meaning the normal game's slot.</summary>
        public static string Clean(string slot)
        {
            if (string.IsNullOrWhiteSpace(slot))
            {
                return string.Empty;
            }
            return slot.Replace('\r', ' ').Replace('\n', ' ').Trim();
        }

        /// <summary>
        /// The text saved to the mod's own file: the normal game's record as plain <c>Seed=</c>/<c>Best=</c> lines (the
        /// format used before slots existed), then each other slot after a <c>Slot=</c> line.
        /// </summary>
        public string Serialize()
        {
            StringBuilder text = new StringBuilder();
            foreach (string slot in Slots)
            {
                BestShot best = _slots[slot];
                if (slot.Length > 0)
                {
                    text.Append(SlotKey).Append(slot).Append('\n');
                }
                text.Append(best.Serialize());
            }
            return text.ToString();
        }

        /// <summary>Reads a saved file (with or without slots). Anything missing or damaged gives empty records rather than an error.</summary>
        public static BestShotBook Parse(string text)
        {
            BestShotBook book = new BestShotBook();
            if (string.IsNullOrEmpty(text))
            {
                return book;
            }
            string slot = string.Empty;
            StringBuilder section = new StringBuilder();
            foreach (string rawLine in text.Split('\n'))
            {
                string line = rawLine.Trim();
                if (line.StartsWith(SlotKey, System.StringComparison.Ordinal))
                {
                    book.Add(slot, section.ToString());
                    slot = Clean(line.Substring(SlotKey.Length));
                    section.Clear();
                    continue;
                }
                section.Append(line).Append('\n');
            }
            book.Add(slot, section.ToString());
            return book;
        }

        private void Add(string slot, string section)
        {
            BestShot best = BestShot.Parse(section);
            // An empty section (a damaged one, or the file's start before its first slot) keeps no record. A repeated
            // slot keeps its first record.
            if (best.Seed.Length == 0 && best.Best == 0 || _slots.ContainsKey(slot))
            {
                return;
            }
            _slots[slot] = best;
        }
    }
}
