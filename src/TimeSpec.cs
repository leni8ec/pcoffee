using System;

namespace Pcoffee
{
    internal static class TimeSpec
    {
        private static readonly char[] ClockSeparators = { '.', '-', ':', ',' };
        private static readonly string[] TimePrefixes = { "at:", "after:", "until:", "for:" };

        // Relative duration ("90") or absolute clock time ("22:50", "22.50", "22-50", "22,50"),
        // optionally prefixed by at/after/until/for.
        public static bool TryParsePrefixed(string text, DateTime now, out bool absolute, out int minutes, out DateTime clock)
        {
            absolute = false;
            minutes = 0;
            clock = DateTime.MinValue;
            string value = (text ?? "").Trim();
            foreach (string prefix in TimePrefixes)
            {
                if (value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    value = value.Substring(prefix.Length);
                    break;
                }
            }
            return TryParse(value, now, out absolute, out minutes, out clock);
        }

        // Relative duration ("90") or absolute clock time ("22:50", "22.50", "22-50").
        public static bool TryParse(string text, DateTime now, out bool absolute, out int minutes, out DateTime clock)
        {
            absolute = false;
            minutes = 0;
            clock = DateTime.MinValue;
            text = (text ?? "").Trim();
            if (text.Length == 0) return false;

            if (text.IndexOfAny(ClockSeparators) >= 0)
            {
                string[] p = text.Split(ClockSeparators);
                int hour, minute;
                if (p.Length != 2 || !int.TryParse(p[0], out hour) || !int.TryParse(p[1], out minute) ||
                    hour < 0 || hour > 23 || minute < 0 || minute > 59)
                    return false;
                clock = NextClock(hour, minute, now);
                absolute = true;
                return true;
            }
            return int.TryParse(text, out minutes) && minutes > 0;
        }

        public static DateTime NextClock(int hour, int minute, DateTime now)
        {
            DateTime target = now.Date.AddHours(hour).AddMinutes(minute);
            return target <= now ? target.AddDays(1) : target;
        }

        public static DateTime TruncateToMinute(DateTime value)
        {
            return new DateTime(value.Year, value.Month, value.Day, value.Hour, value.Minute, 0, value.Kind);
        }
    }
}
