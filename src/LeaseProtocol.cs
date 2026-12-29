using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Pcoffee
{
    internal struct LeaseReply
    {
        public bool Changed;
        public string Reply;
    }

    // Versioned JSON-lines contract layered over the existing named-pipe transport.
    internal static class LeaseProtocol
    {
        public const int Version = 1;
        public const int MaxIdLength = 128;
        public const int MaxTtlSeconds = 365 * 24 * 60 * 60;
        public const int MaxReasonLength = 256;

        public static bool LooksLikeJson(string line)
        {
            return !string.IsNullOrEmpty(line) && line.TrimStart().StartsWith("{", StringComparison.Ordinal);
        }

        public static LeaseReply Process(LeaseRegistry leases, string request, DateTime now, bool manual)
        {
            Dictionary<string, object> parsed;
            try
            {
                parsed = Json.ParseFlatObject(request);
            }
            catch (FormatException)
            {
                return Error("errLeaseJson");
            }

            object versionValue;
            int version;
            if (!parsed.TryGetValue("v", out versionValue) || !TryInt(versionValue, out version) ||
                version != Version)
                return Error("errLeaseVersion");

            object cmdValue;
            string cmd = parsed.TryGetValue("cmd", out cmdValue) ? cmdValue as string : null;
            if (string.IsNullOrEmpty(cmd)) return Error("errLeaseJson");
            cmd = cmd.ToLowerInvariant();

            if (cmd == "status")
            {
                return new LeaseReply
                {
                    Changed = false,
                    Reply = StatusReply(leases, now, manual)
                };
            }

            string id = ReadId(parsed);
            if (id == null) return Error("errLeaseId");

            if (cmd == "hold")
            {
                int ttl;
                if (!ReadTtl(parsed, out ttl)) return Error("errLeaseTtl");
                string reason = null;
                object reasonValue;
                if (parsed.TryGetValue("reason", out reasonValue) && reasonValue != null)
                {
                    reason = reasonValue as string;
                    if (reason == null) return Error("errLeaseJson");
                    if (reason.Length > MaxReasonLength) reason = reason.Substring(0, MaxReasonLength);
                }
                Lease lease = leases.Hold(id, ttl, reason, now, LeaseKind.Explicit);
                var sb = new StringBuilder();
                sb.Append("{\"v\":1,\"ok\":true,\"cmd\":\"hold\",\"id\":").Append(Json.Quote(lease.Id));
                sb.Append(",\"ttl\":").Append(ttl.ToString(CultureInfo.InvariantCulture));
                sb.Append(",\"expiresIn\":").Append(lease.RemainingSeconds(now).ToString(CultureInfo.InvariantCulture));
                sb.Append('}');
                return new LeaseReply { Changed = true, Reply = sb.ToString() };
            }

            if (cmd == "release")
            {
                bool released = leases.Release(id);
                var sb = new StringBuilder();
                sb.Append("{\"v\":1,\"ok\":true,\"cmd\":\"release\",\"id\":").Append(Json.Quote(id));
                sb.Append(",\"released\":").Append(released ? "true" : "false").Append('}');
                return new LeaseReply { Changed = released, Reply = sb.ToString() };
            }

            return Error("errLeaseCmd", cmd);
        }

        private static LeaseReply Error(string key, params object[] args)
        {
            return new LeaseReply
            {
                Changed = false,
                Reply = "{\"v\":1,\"ok\":false,\"error\":" + Json.Quote(Loc.T(key, args)) + "}"
            };
        }

        private static string ReadId(Dictionary<string, object> parsed)
        {
            object value;
            if (!parsed.TryGetValue("id", out value)) return null;
            string id = value as string;
            if (string.IsNullOrEmpty(id)) return null;
            id = id.Trim();
            if (id.Length == 0 || id.Length > MaxIdLength) return null;
            foreach (char c in id)
                if (char.IsControl(c)) return null;
            return id;
        }

        private static bool ReadTtl(Dictionary<string, object> parsed, out int ttl)
        {
            ttl = 0;
            object value;
            if (!parsed.TryGetValue("ttl", out value) || value == null) return true;
            if (!TryInt(value, out ttl)) return false;
            return ttl >= 0 && ttl <= MaxTtlSeconds;
        }

        private static bool TryInt(object value, out int result)
        {
            result = 0;
            if (!(value is double)) return false;
            double number = (double)value;
            if (double.IsNaN(number) || double.IsInfinity(number)) return false;
            if (number < int.MinValue || number > int.MaxValue) return false;
            if (Math.Floor(number) != number) return false;
            result = (int)number;
            return true;
        }

        private static string StatusReply(LeaseRegistry leases, DateTime now, bool manual)
        {
            List<Lease> active = leases.Active(now);
            var sb = new StringBuilder();
            sb.Append("{\"v\":1,\"ok\":true,\"cmd\":\"status\",\"manual\":")
                .Append(manual ? "true" : "false")
                .Append(",\"combined\":")
                .Append(manual || active.Count > 0 ? "true" : "false")
                .Append(",\"leases\":[");
            for (int i = 0; i < active.Count; i++)
            {
                if (i > 0) sb.Append(',');
                Lease lease = active[i];
                sb.Append("{\"id\":").Append(Json.Quote(lease.Id));
                sb.Append(",\"ttl\":").Append(lease.TtlSeconds.ToString(CultureInfo.InvariantCulture));
                sb.Append(",\"expiresIn\":").Append(lease.RemainingSeconds(now).ToString(CultureInfo.InvariantCulture));
                sb.Append(",\"reason\":").Append(Json.Quote(lease.Reason ?? ""));
                sb.Append(",\"source\":").Append(Json.Quote(SourceName(lease.Kind)));
                sb.Append('}');
            }
            sb.Append("]}");
            return sb.ToString();
        }

        private static string SourceName(LeaseKind kind)
        {
            return kind == LeaseKind.Watched ? "watched" : "explicit";
        }
    }
}
