using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace Pcoffee
{
    internal static class LeaseCli
    {
        private const int DefaultRunTtlSeconds = 300;

        public static void Run(string[] args)
        {
            string sub = args.Length > 1 ? args[1].ToLowerInvariant() : "";
            switch (sub)
            {
                case "hold": Hold(args); return;
                case "release": Release(args); return;
                case "status": Status(args); return;
                case "mode": Mode(args); return;
                case "run": RunWrapper(args); return;
                default:
                    Console.Error.WriteLine(Loc.T("errLeaseUsage"));
                    Environment.ExitCode = 1;
                    return;
            }
        }

        private static void Hold(string[] args)
        {
            if (args.Length < 3 || args.Length > 4)
            {
                Console.Error.WriteLine(Loc.T("errLeaseUsage"));
                Environment.ExitCode = 1;
                return;
            }
            string id = args[2];
            int ttl = 0;
            bool hasTtl = args.Length == 4;
            if (hasTtl && (!int.TryParse(args[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out ttl) ||
                ttl < 0 || ttl > LeaseProtocol.MaxTtlSeconds))
            {
                Console.Error.WriteLine(Loc.T("errLeaseTtl"));
                Environment.ExitCode = 1;
                return;
            }
            var sb = new StringBuilder();
            sb.Append("{\"v\":1,\"cmd\":\"hold\",\"id\":").Append(Json.Quote(id));
            if (hasTtl) sb.Append(",\"ttl\":").Append(ttl.ToString(CultureInfo.InvariantCulture));
            sb.Append('}');
            string reply;
            try { reply = Pipe.Send(sb.ToString()); }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex.GetType().Name + ": " + ex.Message);
                Console.Error.WriteLine(Loc.T("trayOff"));
                Environment.ExitCode = 1;
                return;
            }
            bool ok;
            string error;
            if (!ParseReply(reply, out ok, out error))
            {
                Console.Error.WriteLine(Loc.T("err", error));
                Environment.ExitCode = 1;
                return;
            }
            if (!ok)
            {
                Console.Error.WriteLine(error);
                Environment.ExitCode = 1;
                return;
            }
            Console.WriteLine(Loc.T("leaseHeld", id));
        }

        private static void Release(string[] args)
        {
            if (args.Length != 3)
            {
                Console.Error.WriteLine(Loc.T("errLeaseUsage"));
                Environment.ExitCode = 1;
                return;
            }
            string id = args[2];
            string request = "{\"v\":1,\"cmd\":\"release\",\"id\":" + Json.Quote(id) + "}";
            string reply;
            try { reply = Pipe.Send(request); }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex.GetType().Name + ": " + ex.Message);
                Console.Error.WriteLine(Loc.T("trayOff"));
                Environment.ExitCode = 1;
                return;
            }
            bool ok;
            string error;
            if (!ParseReply(reply, out ok, out error))
            {
                Console.Error.WriteLine(Loc.T("err", error));
                Environment.ExitCode = 1;
                return;
            }
            if (!ok)
            {
                Console.Error.WriteLine(error);
                Environment.ExitCode = 1;
                return;
            }
            Console.WriteLine(Loc.T(GetBool(reply, "released") ? "leaseReleased" : "leaseNotActive", id));
        }

        private static void Status(string[] args)
        {
            if (args.Length != 2)
            {
                Console.Error.WriteLine(Loc.T("errLeaseUsage"));
                Environment.ExitCode = 1;
                return;
            }
            SendPlain("lease_status");
        }

        private static void Mode(string[] args)
        {
            if (args.Length > 3)
            {
                Console.Error.WriteLine(Loc.T("errLeaseMode"));
                Environment.ExitCode = 1;
                return;
            }
            if (args.Length == 3)
            {
                LeaseSleepMode mode;
                if (!LeaseSleepRules.TryParseMode(args[2], out mode))
                {
                    Console.Error.WriteLine(Loc.T("errLeaseMode"));
                    Environment.ExitCode = 1;
                    return;
                }
                SendPlain("lease_mode:" + LeaseSleepRules.ModeToken(mode));
            }
            else
            {
                SendPlain("lease_mode");
            }
        }

        private static void SendPlain(string command)
        {
            string reply;
            try { reply = Pipe.Send(command); }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex.GetType().Name + ": " + ex.Message);
                Console.Error.WriteLine(Loc.T("trayOff"));
                Environment.ExitCode = 1;
                return;
            }
            if (reply.StartsWith(Pipe.ErrorPrefix, StringComparison.Ordinal))
            {
                Console.Error.WriteLine(reply.Substring(Pipe.ErrorPrefix.Length));
                Environment.ExitCode = 1;
                return;
            }
            Console.WriteLine(reply);
        }

        private static void RunWrapper(string[] args)
        {
            string id = "";
            int ttl = DefaultRunTtlSeconds;
            int i = 2;
            while (i < args.Length)
            {
                if (args[i] == "--")
                {
                    i++;
                    break;
                }
                if (args[i] == "--id" && i + 1 < args.Length)
                {
                    id = args[i + 1];
                    i += 2;
                    continue;
                }
                if (args[i] == "--ttl" && i + 1 < args.Length)
                {
                    if (!int.TryParse(args[i + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out ttl) ||
                        ttl < 1 || ttl > LeaseProtocol.MaxTtlSeconds)
                    {
                        Console.Error.WriteLine(Loc.T("errLeaseTtl"));
                        Environment.ExitCode = 1;
                        return;
                    }
                    i += 2;
                    continue;
                }
                Console.Error.WriteLine(Loc.T("errLeaseRun"));
                Environment.ExitCode = 1;
                return;
            }
            if (i >= args.Length)
            {
                Console.Error.WriteLine(Loc.T("errLeaseRun"));
                Environment.ExitCode = 1;
                return;
            }
            string[] command = new string[args.Length - i];
            Array.Copy(args, i, command, 0, command.Length);

            try { Pipe.Send("status", 250); }
            catch (Exception)
            {
                Console.Error.WriteLine(Loc.T("trayOff"));
                Environment.ExitCode = 1;
                return;
            }

            var start = new ProcessStartInfo
            {
                FileName = command[0],
                Arguments = BuildArguments(command, 1),
                UseShellExecute = false
            };
            Process process;
            try { process = Process.Start(start); }
            catch (Exception ex)
            {
                Console.Error.WriteLine(Loc.T("err", ex.Message));
                Environment.ExitCode = 1;
                return;
            }
            if (process == null)
            {
                Console.Error.WriteLine(Loc.T("err", Loc.T("errLeaseJson")));
                Environment.ExitCode = 1;
                return;
            }

            string leaseId = string.IsNullOrEmpty(id) ? "run:" + process.Id : id;
            string holdRequest = BuildHoldRequest(leaseId, ttl, Loc.T("leaseRunReason"));
            string releaseRequest = "{\"v\":1,\"cmd\":\"release\",\"id\":" + Json.Quote(leaseId) + "}";
            string holdError;
            bool held = TryHold(holdRequest, out holdError);
            if (!held) Console.Error.WriteLine(holdError);

            int exitCode;
            try
            {
                long waitMsLong = (long)ttl * 500L;
                int waitMs = waitMsLong > 3600000L ? 3600000 : (int)Math.Max(500L, waitMsLong);
                while (held && !process.WaitForExit(waitMs))
                {
                    if (!TryHold(holdRequest, out holdError)) held = false;
                }
                if (!process.HasExited) process.WaitForExit();
                exitCode = process.ExitCode;
            }
            finally
            {
                if (held)
                {
                    try { Pipe.Send(releaseRequest, 400); }
                    catch (Exception) { }
                }
                process.Dispose();
            }
            Environment.ExitCode = exitCode;
        }

        private static string BuildHoldRequest(string id, int ttl, string reason)
        {
            var sb = new StringBuilder();
            sb.Append("{\"v\":1,\"cmd\":\"hold\",\"id\":").Append(Json.Quote(id));
            sb.Append(",\"ttl\":").Append(ttl.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"reason\":").Append(Json.Quote(reason));
            sb.Append('}');
            return sb.ToString();
        }

        private static bool TryHold(string request, out string error)
        {
            error = "";
            string reply;
            try { reply = Pipe.Send(request, 500); }
            catch (Exception ex)
            {
                error = Loc.T("err", ex.Message);
                return false;
            }
            bool ok;
            if (!ParseReply(reply, out ok, out error)) return false;
            return ok;
        }

        private static string BuildArguments(string[] command, int from)
        {
            var parts = new List<string>();
            for (int i = from; i < command.Length; i++) parts.Add(QuoteArgument(command[i]));
            return string.Join(" ", parts.ToArray());
        }

        private static string QuoteArgument(string arg)
        {
            if (arg == null) arg = "";
            if (arg.Length > 0 && arg.IndexOfAny(new[] { ' ', '\t', '"' }) < 0) return arg;
            var sb = new StringBuilder("\"");
            int backslashes = 0;
            foreach (char c in arg)
            {
                if (c == '\\') backslashes++;
                else if (c == '"')
                {
                    sb.Append('\\', backslashes * 2 + 1);
                    sb.Append('"');
                    backslashes = 0;
                }
                else
                {
                    if (backslashes > 0)
                    {
                        sb.Append('\\', backslashes);
                        backslashes = 0;
                    }
                    sb.Append(c);
                }
            }
            sb.Append('\\', backslashes * 2);
            sb.Append('"');
            return sb.ToString();
        }

        private static bool ParseReply(string reply, out bool ok, out string error)
        {
            ok = false;
            error = reply;
            try
            {
                Dictionary<string, object> parsed = Json.ParseFlatObject(reply);
                object okValue;
                if (!parsed.TryGetValue("ok", out okValue) || !(okValue is bool)) return false;
                ok = (bool)okValue;
                object errorValue;
                if (!ok && parsed.TryGetValue("error", out errorValue) && errorValue is string)
                    error = (string)errorValue;
                return true;
            }
            catch (FormatException)
            {
                return false;
            }
        }

        private static bool GetBool(string reply, string key)
        {
            try
            {
                object value;
                if (Json.ParseFlatObject(reply).TryGetValue(key, out value) && value is bool)
                    return (bool)value;
            }
            catch (FormatException) { }
            return false;
        }
    }
}
