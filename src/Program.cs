using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("pcoffee ☕Keeps device awake while your AI agents work. Drink coffee! ☕")]
[assembly: AssemblyDescription("pcoffee ☕Keeps device awake while your AI agents work. Drink coffee! ☕")]
[assembly: AssemblyProduct("pcoffee")]
[assembly: AssemblyCopyright("Copyright (c) 2026 Aleksandr Ladenko (leni8ec)")]
[assembly: AssemblyVersion("0.2.0.0")]

namespace Pcoffee
{
    internal static class Program
    {
        private static string Join(string[] args, int from)
        {
            if (args.Length <= from) return "";
            string[] tail = new string[args.Length - from];
            Array.Copy(args, from, tail, 0, tail.Length);
            return string.Join(":", tail);
        }

        private static bool TrayRunning()
        {
            try { Pipe.Send("status", 250); return true; }
            catch (Exception) { return false; }
        }

        private static void RunTrayOrNotify()
        {
            if (TrayRunning()) { Console.WriteLine(Loc.T("trayAlready")); return; }
            Application.EnableVisualStyles();
            Application.Run(new TrayContext(Pipe.Name()));
        }

        private static string TrayProgram()
        {
            return Autostart.TrayExecutable();
        }

        private static bool StartTray()
        {
            var start = new ProcessStartInfo
            {
                FileName = TrayProgram(),
                Arguments = "--tray",
                UseShellExecute = true,
                WindowStyle = ProcessWindowStyle.Hidden
            };
            Process.Start(start);
            for (int i = 0; i < 30; i++)
            {
                try { Pipe.Send("status", 100); return true; }
                catch (Exception) { }
                Thread.Sleep(100);
            }
            return false;
        }

        private static bool TryParseWakeTime(string text, out DateTime when)
        {
            DateTime now = DateTime.Now;
            bool absolute;
            int minutes;
            DateTime clock;
            when = DateTime.MinValue;
            if (!TimeSpec.TryParsePrefixed(text, now, out absolute, out minutes, out clock)) return false;
            when = TimeSpec.TruncateToMinute(absolute ? clock : now.AddMinutes(minutes));
            return true;
        }

        private static void Awake(string[] args)
        {
            if (args.Length >= 2 && args[1].Equals("reset", StringComparison.OrdinalIgnoreCase))
            {
                if (!WakeTimer.IsAdmin() || !WakeTimer.Clear())
                {
                    Console.Error.WriteLine(Loc.T("errAdmin"));
                    Environment.ExitCode = 1;
                    return;
                }
                try { PrintReply(Pipe.Send("awake_reset")); }
                catch (Exception ex)
                {
                    Console.Error.WriteLine(ex.GetType().Name + ": " + ex.Message);
                    Console.Error.WriteLine(Loc.T("trayOff"));
                    Environment.ExitCode = 1;
                }
                return;
            }
            DateTime when;
            if (!TryParseWakeTime(Join(args, 1), out when))
            {
                Console.Error.WriteLine(Loc.T("errSchedule"));
                Environment.ExitCode = 1;
                return;
            }
            if (!WakeTimer.IsAdmin())
            {
                Console.Error.WriteLine(Loc.T("errAdmin"));
                Environment.ExitCode = 1;
                return;
            }
            string error;
            if (!WakeTimer.Set(when, out error))
            {
                Console.Error.WriteLine(error);
                Environment.ExitCode = 1;
                return;
            }
            string reply;
            try
            {
                reply = Pipe.Send("awake_set:" + when.ToString("yyyyMMddHHmm", CultureInfo.InvariantCulture));
            }
            catch (Exception ex)
            {
                // Tray did not accept the timer: do not leave an invisible scheduled task behind.
                WakeTimer.Clear();
                Console.Error.WriteLine(ex.GetType().Name + ": " + ex.Message);
                Console.Error.WriteLine(Loc.T("trayOff"));
                Environment.ExitCode = 1;
                return;
            }
            PrintReply(reply);
        }

        internal const string Homepage = "https://github.com/leni8ec/pcoffee";

        internal static string VersionNumber()
        {
            return Assembly.GetExecutingAssembly().GetName().Version.ToString(3);
        }

        internal static string VersionText()
        {
            return " ☕pcoffee " + VersionNumber();
        }

        private static void PrintReply(string reply)
        {
            if (reply.StartsWith(Pipe.ErrorPrefix, StringComparison.Ordinal))
            {
                Console.Error.WriteLine(reply.Substring(Pipe.ErrorPrefix.Length));
                Environment.ExitCode = 1;
                return;
            }
            Console.WriteLine(reply);
        }

        private static string ResolveMac(string input)
        {
            string hex = "";
            foreach (char c in input.ToUpperInvariant())
                if (Uri.IsHexDigit(c)) hex += c;
            if (hex.Length == 12) return hex;

            IPAddress ip;
            if (IPAddress.TryParse(input, out ip) && ip.AddressFamily == AddressFamily.InterNetwork)
            {
                try
                {
                    var proc = new Process
                    {
                        StartInfo = new ProcessStartInfo
                        {
                            FileName = "arp",
                            Arguments = (Environment.OSVersion.Platform == PlatformID.Win32NT ? "-a " : "-n ") + ip,
                            UseShellExecute = false,
                            RedirectStandardOutput = true,
                            CreateNoWindow = true
                        }
                    };
                    proc.Start();
                    string output = proc.StandardOutput.ReadToEnd();
                    proc.WaitForExit();
                    string pattern = @"\(?\b" + Regex.Escape(ip.ToString()) + @"\)?\s+(?:at\s+)?((?:[0-9A-Fa-f]{2}[:-]){5}[0-9A-Fa-f]{2})";
                    foreach (string line in output.Split('\n'))
                    {
                        if (line.IndexOf("Interface:", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                        Match m = Regex.Match(line, pattern);
                        if (!m.Success) continue;
                        string found = "";
                        foreach (char c in m.Groups[1].Value.ToUpperInvariant())
                            if (Uri.IsHexDigit(c)) found += c;
                        if (found.Length == 12) return found;
                    }
                }
                catch (Exception) { }
            }
            throw new ArgumentException(Loc.T("badMac", input));
        }

        private static void SendWake(string target, bool dryRun)
        {
            string clean = ResolveMac(target);
            byte[] packet = new byte[102];
            for (int i = 0; i < 6; i++) packet[i] = 0xFF;
            for (int i = 0; i < 16; i++)
                for (int j = 0; j < 6; j++)
                    packet[6 + i * 6 + j] = Convert.ToByte(clean.Substring(j * 2, 2), 16);

            if (dryRun)
            {
                Console.WriteLine(Loc.T("wakeDryRun", target, clean, packet.Length));
                return;
            }
            int sent = 0;
            using (var udp = new UdpClient())
            {
                udp.EnableBroadcast = true;
                foreach (string broadcast in LocalBroadcasts())
                {
                    try { udp.Send(packet, packet.Length, broadcast, 9); sent++; }
                    catch (SocketException) { }
                }
            }
            if (sent == 0)
            {
                Console.Error.WriteLine(Loc.T("magicFailed", target));
                Environment.ExitCode = 1;
                return;
            }
            Console.WriteLine(Loc.T("magicSent", target + " (" + clean + ")"));
        }

        private static IEnumerable<string> LocalBroadcasts()
        {
            var result = new List<string>();
            foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up ||
                    ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                foreach (UnicastIPAddressInformation ua in ni.GetIPProperties().UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != AddressFamily.InterNetwork ||
                        ua.IPv4Mask == null) continue;
                    byte[] ip = ua.Address.GetAddressBytes();
                    byte[] mask = ua.IPv4Mask.GetAddressBytes();
                    if (mask[0] == 255 && mask[1] == 255 && mask[2] == 255 && mask[3] == 255) continue;
                    byte[] bc = new byte[4];
                    for (int i = 0; i < 4; i++) bc[i] = (byte)(ip[i] | (~mask[i] & 0xFF));
                    result.Add(new IPAddress(bc).ToString());
                }
            }
            result.Add("255.255.255.255");
            return result.Distinct();
        }

        private static void Purge()
        {
            if (!WakeTimer.Clear())
            {
                Console.Error.WriteLine(Loc.T("errPurgeAdmin"));
                Environment.ExitCode = 1;
                return;
            }
            Autostart.Disable();
            try { Pipe.Send("tray:exit", 300); }
            catch (Exception) { }
            for (int i = 0; i < 20; i++)
            {
                try
                {
                    Pipe.Send("status", 100);
                    Thread.Sleep(100);
                }
                catch (Exception) { break; }
            }
            try
            {
                string dir = Loc.ConfigDir();
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
            catch (IOException ex)
            {
                Console.Error.WriteLine(Loc.T("err", ex.Message));
                Environment.ExitCode = 1;
                return;
            }
            catch (UnauthorizedAccessException ex)
            {
                Console.Error.WriteLine(Loc.T("err", ex.Message));
                Environment.ExitCode = 1;
                return;
            }
            Console.WriteLine(Loc.T("purged"));
        }

        private const uint AttachParentProcess = 0xFFFFFFFF;

        private static void AttachParentConsole()
        {
            Native.AttachConsole(AttachParentProcess);
            try
            {
                Console.OutputEncoding = new UTF8Encoding(false);
                Stream stdout = Console.OpenStandardOutput();
                if (stdout != null)
                    Console.SetOut(new StreamWriter(stdout, new UTF8Encoding(false)) { AutoFlush = true });
                Stream stderr = Console.OpenStandardError();
                if (stderr != null)
                    Console.SetError(new StreamWriter(stderr, new UTF8Encoding(false)) { AutoFlush = true });
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (ArgumentException) { }
        }

        internal static string HelpText(string[] args)
        {
            string topic = args.Length > 1 ? args[1].Trim().ToLowerInvariant() : "";
            if (args.Length <= 1 || topic.Length == 0 || topic == "help") return Loc.T("help");
            if (topic == "all") return HelpPage(HelpAllBody());
            if (topic == "tray" || topic == "timers" || topic == "leases" ||
                topic == "power" || topic == "net" || topic == "settings")
            {
                string key = "help" + char.ToUpperInvariant(topic[0]) + topic.Substring(1);
                return HelpPage(Loc.T(key));
            }
            string filtered = FilterHelpLines(topic);
            if (filtered.Length > 0)
                return HelpPage(Loc.T("helpFor", topic) + "\n\n" + filtered);
            return null;
        }

        private static string HelpPage(string body)
        {
            return "\n" + Loc.T("helpCaption", Loc.T("description")) + "\n\n" +
                body.Trim('\n') + "\n\n" + Loc.T("helpMore");
        }

        private static string HelpAllBody()
        {
            return string.Join("\n\n", new[]
            {
                Loc.T("helpTray"),
                Loc.T("helpTimers"),
                Loc.T("helpLeases"),
                Loc.T("helpPower"),
                Loc.T("helpNet"),
                Loc.T("helpSettings")
            });
        }

        private static string FilterHelpLines(string topic)
        {
            var matched = new List<string>();
            foreach (string raw in HelpAllBody().Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                if (!line.StartsWith("  pc ", StringComparison.Ordinal)) continue;
                string rest = line.Substring(5);
                if (rest == topic ||
                    rest.StartsWith(topic + " ", StringComparison.Ordinal) ||
                    rest.StartsWith(topic + " |", StringComparison.Ordinal) ||
                    rest.StartsWith(topic + ":", StringComparison.Ordinal))
                    matched.Add(line);
            }
            return string.Join("\n", matched.ToArray());
        }

        [STAThread]
        private static void Main(string[] args)
        {
#if PC_CLI
            Console.OutputEncoding = new UTF8Encoding(false);
            bool cliFlag = true;
#else
            bool trayMode = args.Length == 0 || args[0] == "--tray";
            if (!trayMode) AttachParentConsole();
            bool cliFlag = args.Length > 0 && args[0] == "--cli";
#endif
            Loc.Init();

            if (args.Length > 0 && args[0] == "--cli")
            {
                string[] shifted = new string[args.Length - 1];
                Array.Copy(args, 1, shifted, 0, shifted.Length);
                args = shifted;
            }

            if ((args.Length == 0 && !cliFlag) || (args.Length > 0 && args[0] == "--tray"))
            {
                RunTrayOrNotify();
                return;
            }
            if (args.Length == 0 || args[0] == "-h" || args[0] == "--help" ||
                args[0].Equals("help", StringComparison.OrdinalIgnoreCase))
            {
                string help = HelpText(args);
                if (help == null)
                {
                    Console.Error.WriteLine(Loc.T("errHelpTopic", args.Length > 1 ? args[1] : ""));
                    Environment.ExitCode = 1;
                    return;
                }
                Console.WriteLine(help);
                return;
            }
            if (args[0] == "-v" || args[0] == "--version" ||
                args[0].Equals("version", StringComparison.OrdinalIgnoreCase))
            {
                Console.WriteLine(VersionText());
                return;
            }

            string cmd = args[0].ToLowerInvariant();
            try
            {
                switch (cmd)
                {
                    case "tray":
                        if (args.Length >= 2)
                        {
                            string sub = args[1].ToLowerInvariant();
                            if (sub == "start")
                            {
                                if (TrayRunning())
                                {
                                    Console.WriteLine(Loc.T("trayAlready"));
                                    return;
                                }
                                if (!StartTray())
                                {
                                    Console.Error.WriteLine(Loc.T("trayStartFailed"));
                                    Environment.ExitCode = 1;
                                    return;
                                }
                                Console.WriteLine(Loc.T("trayStarted"));
                                return;
                            }
                            if (sub == "exit")
                            {
                                try { PrintReply(Pipe.Send("tray:exit")); }
                                catch (Exception ex)
                                {
                                    Console.Error.WriteLine(ex.GetType().Name + ": " + ex.Message);
                                    Console.Error.WriteLine(Loc.T("trayOff"));
                                    Environment.ExitCode = 1;
                                }
                                return;
                            }
                            if (sub == "autostart")
                            {
                                string action = args.Length >= 3 ? args[2].ToLowerInvariant() : "";
                                if (action == "add")
                                {
                                    Autostart.Enable();
                                    Console.WriteLine(Loc.T("autostartOn"));
                                    return;
                                }
                                if (action == "remove")
                                {
                                    Autostart.Disable();
                                    Console.WriteLine(Loc.T("autostartOff"));
                                    return;
                                }
                                Console.Error.WriteLine(Loc.T("errAutostart"));
                                Environment.ExitCode = 1;
                                return;
                            }
                        }
                        Console.Error.WriteLine(Loc.T("errTray"));
                        Environment.ExitCode = 1;
                        return;
                    case "purge":
                        Purge();
                        return;
                    case "wake":
                        if (args.Length < 2) { Console.WriteLine(Loc.T("help")); return; }
                        bool dryRun = args.Skip(2).Any(a => a == "--dry-run");
                        SendWake(args[1], dryRun);
                        return;
                    case "hibernate":
                        Console.WriteLine(Loc.T("hiberMsg"));
                        Native.SetSuspendState(true, true, false);
                        return;
                    case "shutdown":
                        Console.WriteLine(Loc.T("shutdownMsg"));
                        Process.Start("shutdown.exe", "/s /t 0");
                        return;
                    case "restart":
                        Console.WriteLine(Loc.T("restartMsg"));
                        Process.Start("shutdown.exe", "/r /t 0");
                        return;
                    case "awake":
                        Awake(args);
                        return;
                    case "lease":
                        LeaseCli.Run(args);
                        return;
                }

                string request = cmd;
                if (cmd == "st") request = "status";
                else if (cmd == "hold" || cmd == "sleep")
                {
                    if (args.Length > 1) request = cmd + ":" + Join(args, 1);
                }
                else if (cmd == "lang" && args.Length > 1) request = "lang:" + args[1];
                else if (cmd == "theme" && args.Length > 1) request = "theme:" + args[1];
                else if (cmd == "display" && args.Length > 1) request = "display:" + args[1];

                // An elevated CLI can remove an armed wake task even when the tray runs unelevated.
                if (cmd == "release" && WakeTimer.IsAdmin())
                    WakeTimer.Clear();

                string reply;
                try { reply = Pipe.Send(request); }
                catch (Exception ex)
                {
                    Console.Error.WriteLine(ex.GetType().Name + ": " + ex.Message);
                    Console.Error.WriteLine(Loc.T("trayOff"));
                    Environment.ExitCode = 1;
                    return;
                }
                PrintReply(reply);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(Loc.T("err", ex.Message));
                Environment.ExitCode = 1;
            }
        }
    }
}
