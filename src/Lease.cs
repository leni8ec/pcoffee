using System;
using System.Collections.Generic;

namespace Pcoffee
{
    internal enum LeaseKind
    {
        Explicit,
        Watched
    }

    internal sealed class Lease
    {
        public string Id { get; internal set; }
        public int TtlSeconds { get; internal set; }
        public DateTime ExpiresAt { get; internal set; }
        public string Reason { get; internal set; }
        public LeaseKind Kind { get; internal set; }
        public DateTime AcquiredAt { get; internal set; }

        public bool HasExpiry
        {
            get { return TtlSeconds > 0 && ExpiresAt != DateTime.MinValue; }
        }

        public bool IsExpired(DateTime now)
        {
            return HasExpiry && now >= ExpiresAt;
        }

        public int RemainingSeconds(DateTime now)
        {
            if (!HasExpiry) return 0;
            double seconds = (ExpiresAt - now).TotalSeconds;
            if (seconds <= 0) return 0;
            return (int)Math.Ceiling(seconds);
        }
    }

    internal sealed class LeaseRegistry
    {
        private readonly object _sync = new object();
        private readonly Dictionary<string, Lease> _leases =
            new Dictionary<string, Lease>(StringComparer.OrdinalIgnoreCase);

        public Lease Hold(string id, int ttlSeconds, string reason, DateTime now, LeaseKind kind)
        {
            lock (_sync)
            {
                Lease lease;
                if (!_leases.TryGetValue(id, out lease))
                {
                    lease = new Lease { Id = id, Reason = "", AcquiredAt = now };
                    _leases[id] = lease;
                }
                if (ttlSeconds > 0)
                {
                    lease.TtlSeconds = ttlSeconds;
                    lease.ExpiresAt = now.AddSeconds(ttlSeconds);
                }
                else
                {
                    lease.TtlSeconds = 0;
                    lease.ExpiresAt = DateTime.MinValue;
                }
                if (reason != null) lease.Reason = reason;
                lease.Kind = kind;
                return lease;
            }
        }

        public bool Release(string id)
        {
            lock (_sync)
            {
                return _leases.Remove(id);
            }
        }

        public int ReleaseAll()
        {
            lock (_sync)
            {
                int count = _leases.Count;
                _leases.Clear();
                return count;
            }
        }

        public bool Contains(string id)
        {
            lock (_sync)
            {
                return _leases.ContainsKey(id);
            }
        }

        public int RemoveExpired(DateTime now)
        {
            lock (_sync)
            {
                var expired = new List<string>();
                foreach (KeyValuePair<string, Lease> pair in _leases)
                    if (pair.Value.IsExpired(now)) expired.Add(pair.Key);
                foreach (string id in expired) _leases.Remove(id);
                return expired.Count;
            }
        }

        public bool AnyActive(DateTime now)
        {
            lock (_sync)
            {
                foreach (Lease lease in _leases.Values)
                    if (!lease.IsExpired(now)) return true;
                return false;
            }
        }

        public List<Lease> Active(DateTime now)
        {
            lock (_sync)
            {
                var result = new List<Lease>();
                foreach (Lease lease in _leases.Values)
                    if (!lease.IsExpired(now)) result.Add(lease);
                result.Sort(delegate(Lease a, Lease b)
                {
                    return StringComparer.OrdinalIgnoreCase.Compare(a.Id, b.Id);
                });
                return result;
            }
        }
    }

    internal enum LeaseSleepMode
    {
        Prolong,
        Soon
    }

    internal static class LeaseSleepRules
    {
        public const int SoonSeconds = 5;

        public static bool IsDeferred(DateTime sleepAt, bool anyActiveLease, DateTime now)
        {
            return TimerRules.IsActive(sleepAt) && anyActiveLease && now >= sleepAt;
        }

        public static bool TryParseMode(string value, out LeaseSleepMode mode)
        {
            string normalized = (value ?? "").Trim().ToLowerInvariant();
            if (normalized == "soon" || normalized == "grace")
            {
                mode = LeaseSleepMode.Soon;
                return true;
            }
            if (normalized == "prolong" || normalized == "countdown" ||
                normalized == "restart" || normalized == "fresh")
            {
                mode = LeaseSleepMode.Prolong;
                return true;
            }
            mode = LeaseSleepMode.Prolong;
            return false;
        }

        public static LeaseSleepMode ParseMode(string value)
        {
            LeaseSleepMode mode;
            TryParseMode(value, out mode);
            return mode;
        }

        public static string ModeToken(LeaseSleepMode mode)
        {
            return mode == LeaseSleepMode.Soon ? "soon" : "prolong";
        }

        public static string NormalizeMode(string value)
        {
            return ModeToken(ParseMode(value));
        }

        public static LeaseSleepMode ToggleMode(LeaseSleepMode mode)
        {
            return mode == LeaseSleepMode.Soon ? LeaseSleepMode.Prolong : LeaseSleepMode.Soon;
        }

        public static DateTime AdjustAfterLeasesEnd(DateTime sleepAt, TimeSpan prolongDuration,
            LeaseSleepMode mode, DateTime now)
        {
            if (!TimerRules.IsActive(sleepAt) || sleepAt > now) return sleepAt;
            if (mode == LeaseSleepMode.Soon) return now.AddSeconds(SoonSeconds);
            if (prolongDuration <= TimeSpan.Zero) prolongDuration = TimeSpan.FromMinutes(1);
            return now.Add(prolongDuration);
        }
    }
}
