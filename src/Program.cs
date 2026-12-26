using System;
using System.Collections.Generic;
using System.Diagnostics;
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
[assembly: AssemblyVersion("1.3.0.0")]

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

        private static void StartTray()
        {
            var start = new ProcessStartInfo
            {
                FileName = Application.ExecutablePath,
                Arguments = "--tray",
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            };
            Process.Start(start);
            for (int i = 0; i < 20; i++)
            {
                Thread.Sleep(100);
                try { Pipe.Send("status"); return; } catch { }
            }
        }

        private static DateTime ParseTime(string value, out bool ok)
        {
            ok = false;
            value = value.Trim();
            if (value.IndexOfAny(new[] { '.', '-', ':' }) >= 0)
            {
                string[] p = value.Split('.', '-', ':');
                int hour, minute;
                if (p.Length >= 2 && int.TryParse(p[0], out hour) && hour >= 0 && hour <= 23 &&
                    int.TryParse(p[1], out minute) && minute >= 0 && minute <= 59)
                {
                    DateTime clock = DateTime.Today.AddHours(hour).AddMinutes(minute);
                    if (clock <= DateTime.Now) clock = clock.AddDays(1);
                    ok = true;
                    return clock;
                }
                return DateTime.MinValue;
            }
            int minutes;
            if (int.TryParse(value, out minutes) && minutes > 0)
            {
                ok = true;
                return DateTime.Now.AddMinutes(minutes);
            }
            return DateTime.MinValue;
        }

        private static void Awake(string[] args)
        {
            if (args.Length >= 2 && args[1].Equals("reset", StringComparison.OrdinalIgnoreCase))
            {
                WakeTimer.Clear();
                Console.WriteLine(Pipe.Send("awake_reset"));
                return;
            }
            string value = Join(args, 1);
            if (value.StartsWith("at:", StringComparison.OrdinalIgnoreCase) ||
                value.StartsWith("after:", StringComparison.OrdinalIgnoreCase))
            {
                int sep = value.IndexOf(':');
                value = value.Substring(sep + 1);
            }
            bool ok;
            DateTime when = ParseTime(value, out ok);
            if (!ok) { Console.Error.WriteLine(Loc.T("errSchedule")); Environment.ExitCode = 1; return; }
            if (!WakeTimer.IsAdmin()) { Console.Error.WriteLine(Loc.T("errAdmin")); Environment.ExitCode = 1; return; }
            string error;
            if (!WakeTimer.Set(when, out error)) { Console.Error.WriteLine(error); Environment.ExitCode = 1; return; }
            Console.WriteLine(Pipe.Send("awake_set:" + when.Hour + ":" + when.Minute));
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
                Console.WriteLine("dry-run: " + target + " -> " + clean + ", " + packet.Length + " bytes");
                return;
            }
            using (var udp = new UdpClient())
            {
                udp.EnableBroadcast = true;
                foreach (string broadcast in LocalBroadcasts())
                {
                    try { udp.Send(packet, packet.Length, broadcast, 9); }
                    catch (SocketException) { }
                }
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

        [STAThread]
        private static void Main(string[] args)
        {
            Console.OutputEncoding = new UTF8Encoding(false);
            Loc.Init();

            bool cliFlag = args.Length > 0 && args[0] == "--cli";
            if (cliFlag)
            {
                string[] shifted = new string[args.Length - 1];
                Array.Copy(args, 1, shifted, 0, shifted.Length);
                args = shifted;
            }

            if (args.Length == 0 && !cliFlag)
            {
                try { Pipe.Send("status"); Console.WriteLine(Loc.T("trayAlready")); return; }
                catch (Exception) { }
                Application.EnableVisualStyles();
                Application.Run(new TrayContext(Pipe.Name()));
                return;
            }
            if (args.Length == 0 || args[0] == "-h" || args[0] == "--help" ||
                args[0].Equals("help", StringComparison.OrdinalIgnoreCase))
            {
                Console.WriteLine(Loc.T("help"));
                return;
            }
            if (args[0] == "--tray")
            {
                try { Pipe.Send("status"); Console.WriteLine(Loc.T("trayAlready")); return; }
                catch (Exception) { }
                Application.EnableVisualStyles();
                Application.Run(new TrayContext(Pipe.Name()));
                return;
            }

            string cmd = args[0].ToLowerInvariant();
            try
            {
                switch (cmd)
                {
                    case "install":
                        StartTray();
                        Console.WriteLine(Loc.T("trayStarted", "").TrimEnd(' ', '.', ':'));
                        return;
                    case "wake":
                        if (args.Length < 2) { Console.WriteLine(Loc.T("help")); return; }
                        bool dryRun = args.Length >= 3 && args[2] == "--dry-run";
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
                }

                string request = cmd;
                if (cmd == "st") request = "status";
                else if (cmd == "on") request = "hold";
                else if (cmd == "off") request = "release";
                else if (cmd == "hold" || cmd == "sleep")
                {
                    if (args.Length > 1) request = cmd + ":" + Join(args, 1);
                }
                else if (cmd == "lang" && args.Length > 1) request = "lang:" + args[1];
                else if (cmd == "theme" && args.Length > 1) request = "theme:" + args[1];
                else if (cmd == "display" && args.Length > 1) request = "display:" + args[1];

                string reply;
                try { reply = Pipe.Send(request); }
                catch (Exception ex)
                {
                    Console.Error.WriteLine(ex.GetType().Name + ": " + ex.Message);
                    Console.WriteLine(Loc.T("trayOff"));
                    return;
                }
                Console.WriteLine(reply);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(Loc.T("err", ex.Message));
                Environment.ExitCode = 1;
            }
        }
    }
}
