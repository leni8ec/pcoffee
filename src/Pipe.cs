using System.IO;
using System.IO.Pipes;
using System.Security.Principal;
using System.Text;

namespace Pcoffee
{
    internal static class Pipe
    {
        public const string ErrorPrefix = "\u0001";

        public static string Name()
        {
            string sid = WindowsIdentity.GetCurrent().User.Value;
            return "Local\\Pcoffee_" + sid.Replace('-', '_');
        }

        public static string Send(string command)
        {
            return Send(command, 800);
        }

        public static string Send(string command, int timeoutMs)
        {
            using (var client = new NamedPipeClientStream(".", Name(), PipeDirection.InOut))
            {
                client.Connect(timeoutMs);
                var writer = new StreamWriter(client, new UTF8Encoding(false), 256, true);
                var reader = new StreamReader(client, Encoding.UTF8, false, 256, true);
                writer.WriteLine(command);
                writer.Flush();
                string reply = reader.ReadToEnd().TrimEnd('\r', '\n');
                // The server closes the pipe right after replying; disposing StreamWriter would throw.
                return reply;
            }
        }
    }
}
