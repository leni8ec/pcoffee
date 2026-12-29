using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace Pcoffee
{
    internal sealed class WatchedStatus
    {
        public string Path;
        public string Name;
        public bool Running;
        public int[] Pids;
    }

    internal sealed class RunningProcessInfo
    {
        public string Name;
        public string Path;
    }

    internal static class WatchedPrograms
    {
        public const string LeasePrefix = "watch:";

        public static string NormalizePath(string path)
        {
            if (string.IsNullOrEmpty(path)) return "";
            string trimmed = path.Trim().Trim('"');
            if (trimmed.Length == 0) return "";
            try
            {
                return Path.GetFullPath(trimmed);
            }
            catch (ArgumentException) { return ""; }
            catch (NotSupportedException) { return ""; }
            catch (PathTooLongException) { return ""; }
        }

        public static string LeaseId(string path)
        {
            return LeasePrefix + NormalizePath(path);
        }

        public static List<string> AddPath(IEnumerable<string> paths, string path)
        {
            var result = new List<string>(paths ?? new string[0]);
            string normalized = NormalizePath(path);
            if (normalized.Length == 0) return result;
            foreach (string existing in result)
                if (string.Equals(existing, normalized, StringComparison.OrdinalIgnoreCase)) return result;
            result.Add(normalized);
            return result;
        }

        public static List<string> RemovePath(IEnumerable<string> paths, string path)
        {
            var result = new List<string>();
            string normalized = NormalizePath(path);
            if (paths != null)
            {
                foreach (string existing in paths)
                    if (!string.Equals(existing, normalized, StringComparison.OrdinalIgnoreCase))
                        result.Add(existing);
            }
            return result;
        }

        public static List<WatchedStatus> Check(IEnumerable<string> paths)
        {
            var result = new List<WatchedStatus>();
            if (paths == null) return result;
            foreach (string path in paths)
            {
                string normalized = NormalizePath(path);
                if (normalized.Length == 0) continue;
                var pids = new List<int>();
                string processName = Path.GetFileNameWithoutExtension(normalized);
                if (!string.IsNullOrEmpty(processName))
                {
                    Process[] processes;
                    try { processes = Process.GetProcessesByName(processName); }
                    catch (InvalidOperationException) { processes = new Process[0]; }
                    foreach (Process process in processes)
                    {
                        try
                        {
                            string executable = NormalizePath(process.MainModule.FileName);
                            if (string.Equals(executable, normalized, StringComparison.OrdinalIgnoreCase))
                                pids.Add(process.Id);
                        }
                        catch (System.ComponentModel.Win32Exception) { }
                        catch (InvalidOperationException) { }
                        finally { process.Dispose(); }
                    }
                }
                pids.Sort();
                result.Add(new WatchedStatus
                {
                    Path = normalized,
                    Name = Path.GetFileName(normalized),
                    Running = pids.Count > 0,
                    Pids = pids.ToArray()
                });
            }
            return result;
        }

        public static List<RunningProcessInfo> RunningProcesses()
        {
            var byPath = new Dictionary<string, RunningProcessInfo>(StringComparer.OrdinalIgnoreCase);
            Process[] processes;
            try { processes = Process.GetProcesses(); }
            catch (InvalidOperationException) { return new List<RunningProcessInfo>(); }
            foreach (Process process in processes)
            {
                try
                {
                    string path = NormalizePath(process.MainModule.FileName);
                    if (path.Length == 0 || byPath.ContainsKey(path)) continue;
                    byPath[path] = new RunningProcessInfo
                    {
                        Name = Path.GetFileName(path),
                        Path = path
                    };
                }
                catch (System.ComponentModel.Win32Exception) { }
                catch (InvalidOperationException) { }
                finally { process.Dispose(); }
            }
            var result = new List<RunningProcessInfo>(byPath.Values);
            result.Sort(delegate(RunningProcessInfo a, RunningProcessInfo b)
            {
                int byName = StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name);
                return byName != 0 ? byName : StringComparer.OrdinalIgnoreCase.Compare(a.Path, b.Path);
            });
            return result;
        }
    }
}
