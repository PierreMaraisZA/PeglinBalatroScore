using System;

namespace PeglinBalatroScore.Core
{
    /// <summary>The total rolling up to its final value when it lands, Balatro style. Pure, so it can be tested.</summary>
    public static class CountUp
    {
        /// <summary>How long the roll takes, in real seconds.</summary>
        public const float Seconds = 0.4f;

        /// <summary>
        /// The number to show this long after the total landed: eases out (fast, then slowing near the end) and is
        /// exactly the total from <paramref name="duration"/> on.
        /// </summary>
        public static long Value(long total, float elapsed, float duration = Seconds)
        {
            if (total <= 0 || duration <= 0f || elapsed >= duration)
            {
                return total;
            }
            if (elapsed <= 0f)
            {
                return 0;
            }
            double t = elapsed / (double)duration;
            double eased = 1.0 - Math.Pow(1.0 - t, 3.0);
            long value = (long)Math.Floor(total * eased);
            // Never reach the total early: the arrival is what the stamp and NEW BEST wait for.
            return Math.Min(Math.Max(0L, value), total - 1);
        }

        /// <summary>Whether the roll has reached the total.</summary>
        public static bool Done(long total, float elapsed, float duration = Seconds)
        {
            return Value(total, elapsed, duration) >= total;
        }
    }
}
