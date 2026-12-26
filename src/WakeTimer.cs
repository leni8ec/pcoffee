using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Security.Principal;
using System.Text;

namespace Pcoffee
{
    // Windows wake timer based on a one-shot Task Scheduler task with WakeToRun=true.
    // Requires administrator rights and BIOS/OS wake timers enabled; wakes from S3/S4 sleep,
    // not from a full shutdown (S5).
    internal static class WakeTimer
    {
        private const string TaskName = "pcoffee-awake";

        public static bool IsAdmin()
        {
            return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
        }

        public static bool Set(DateTime when, out string error)
        {
            error = null;
            if (!IsAdmin()) { error = Loc.T("errAdmin"); return false; }
            when = TimeSpec.TruncateToMinute(when);
            string dir = Loc.ConfigDir();
            Directory.CreateDirectory(dir);
            string xmlPath = Path.Combine(dir, "wake-task.xml");
            string xml =
                "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n" +
                "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\n" +
                "  <RegistrationInfo><Description>pcoffee wake timer</Description></RegistrationInfo>\n" +
                "  <Triggers><TimeTrigger><StartBoundary>" +
                when.ToString("yyyy-MM-ddTHH:mm:00", CultureInfo.InvariantCulture) +
                "</StartBoundary><Enabled>true</Enabled></TimeTrigger></Triggers>\n" +
                "  <Principals><Principal id=\"Author\"><LogonType>InteractiveToken</LogonType>" +
                "<RunLevel>LeastPrivilege</RunLevel></Principal></Principals>\n" +
                "  <Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>" +
                "<DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>" +
                "<StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>" +
                "<StartWhenAvailable>false</StartWhenAvailable>" +
                "<WakeToRun>true</WakeToRun><Enabled>true</Enabled>" +
                "<ExecutionTimeLimit>PT1M</ExecutionTimeLimit></Settings>\n" +
                "  <Actions Context=\"Author\"><Exec><Command>powershell.exe</Command>" +
                "<Arguments>-NoProfile -WindowStyle Hidden -Command \"exit\"</Arguments>" +
                "</Exec></Actions>\n" +
                "</Task>\n";
            File.WriteAllText(xmlPath, xml, new UTF8Encoding(false));
            try
            {
                int code = Run("schtasks.exe", "/Create /TN " + TaskName + " /XML \"" + xmlPath + "\" /F");
                if (code != 0) { error = Loc.T("errSchtasks", code); return false; }
                return true;
            }
            finally { try { File.Delete(xmlPath); } catch (IOException) { } }
        }

        // True when the task is known to be absent afterwards. Deleting needs admin rights;
        // a non-admin caller can only report whether the task is gone already.
        public static bool Clear()
        {
            if (IsAdmin() && Run("schtasks.exe", "/Delete /TN " + TaskName + " /F") == 0)
                return true;
            return Run("schtasks.exe", "/Query /TN " + TaskName) != 0;
        }

        private static int Run(string file, string arguments)
        {
            var p = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = file,
                    Arguments = arguments,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                }
            };
            p.Start();
            p.StandardOutput.ReadToEnd();
            p.StandardError.ReadToEnd();
            p.WaitForExit();
            return p.ExitCode;
        }
    }
}
