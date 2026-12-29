using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;

namespace Pcoffee
{
    internal static class Loc
    {
        private static readonly Dictionary<string, Dictionary<string, string>> Cache =
            new Dictionary<string, Dictionary<string, string>>();
        private static readonly Dictionary<string, string> Settings = new Dictionary<string, string>();

        public static string Lang = "en";
        public static string Theme = "color";
        public static string LeaseSleepMode = "restart";

        public static string ConfigDir()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "pcoffee");
        }

        private static string SettingsFile()
        {
            return Path.Combine(ConfigDir(), "settings.txt");
        }

        public static void Init()
        {
            Lang = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru" ? "ru" : "en";
            Theme = "color";
            LeaseSleepMode = "restart";
            Settings.Clear();
            try
            {
                if (!File.Exists(SettingsFile())) return;
                foreach (string line in File.ReadAllLines(SettingsFile(), Encoding.UTF8))
                {
                    int sep = line.IndexOf('=');
                    if (sep <= 0) continue;
                    string key = line.Substring(0, sep).Trim().ToLowerInvariant();
                    string val = line.Substring(sep + 1).Trim();
                    Settings[key] = val;
                    if (key == "lang" && HasLang(val.ToLowerInvariant())) Lang = val.ToLowerInvariant();
                    if (key == "theme" && (val == "color" || val == "mono")) Theme = val;
                    if (key == "leasesleepmode" && (val == "restart" || val == "grace")) LeaseSleepMode = val;
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        public static int GetInt(string key, int fallback)
        {
            string val;
            int parsed;
            if (Settings.TryGetValue(key, out val) &&
                int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
                return parsed;
            return fallback;
        }

        public static bool GetBool(string key, bool fallback)
        {
            string val;
            bool parsed;
            if (Settings.TryGetValue(key, out val) && bool.TryParse(val, out parsed))
                return parsed;
            return fallback;
        }

        public static void SetBool(string key, bool value)
        {
            Settings[key] = value ? "true" : "false";
        }

        public static void SetInt(string key, int? value)
        {
            if (value.HasValue) Settings[key] = value.Value.ToString(CultureInfo.InvariantCulture);
            else Settings.Remove(key);
        }

        public static List<string> GetWatchedPaths()
        {
            var indexed = new SortedDictionary<int, string>();
            foreach (KeyValuePair<string, string> kv in Settings)
            {
                if (!kv.Key.StartsWith("watched.", StringComparison.Ordinal)) continue;
                int index;
                if (!int.TryParse(kv.Key.Substring("watched.".Length), NumberStyles.Integer,
                        CultureInfo.InvariantCulture, out index)) continue;
                string path = WatchedPrograms.NormalizePath(kv.Value);
                if (path.Length > 0) indexed[index] = path;
            }
            return new List<string>(indexed.Values);
        }

        public static void SetWatchedPaths(IEnumerable<string> paths)
        {
            var oldKeys = new List<string>();
            foreach (string key in Settings.Keys)
                if (key.StartsWith("watched.", StringComparison.Ordinal)) oldKeys.Add(key);
            foreach (string key in oldKeys) Settings.Remove(key);
            int index = 0;
            if (paths == null) return;
            foreach (string raw in paths)
            {
                string path = WatchedPrograms.NormalizePath(raw);
                if (path.Length == 0) continue;
                Settings["watched." + index.ToString(CultureInfo.InvariantCulture)] = path;
                index++;
            }
        }

        public static void Save()
        {
            Settings["lang"] = Lang;
            Settings["theme"] = Theme;
            Settings["leasesleepmode"] = LeaseSleepMode;
            try
            {
                Directory.CreateDirectory(ConfigDir());
                var lines = new List<string>();
                foreach (KeyValuePair<string, string> kv in Settings)
                    lines.Add(kv.Key + "=" + kv.Value);
                File.WriteAllText(SettingsFile(), string.Join("\n", lines.ToArray()) + "\n",
                    new UTF8Encoding(false));
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        public static bool HasLang(string code)
        {
            if (string.IsNullOrEmpty(code)) return false;
            string name = "lang." + code.ToLowerInvariant() + ".json";
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
                return s != null;
        }

        private static Dictionary<string, string> Load(string code)
        {
            Dictionary<string, string> cached;
            if (Cache.TryGetValue(code, out cached)) return cached;
            string name = "lang." + code + ".json";
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            {
                if (s == null) return new Dictionary<string, string>();
                using (var reader = new StreamReader(s, Encoding.UTF8))
                {
                    try { cached = ParseFlatJson(reader.ReadToEnd()); }
                    catch (FormatException) { cached = new Dictionary<string, string>(); }
                }
            }
            Cache[code] = cached;
            return cached;
        }

        public static string T(string key, params object[] args)
        {
            Dictionary<string, string> dict = Load(Lang);
            if (!dict.ContainsKey(key)) dict = Load("en");
            string value;
            if (!dict.TryGetValue(key, out value)) value = key;
            return args.Length == 0 ? value : string.Format(CultureInfo.InvariantCulture, value, args);
        }

        // Language resources are flat JSON objects of string -> string; parse only that subset.
        private static Dictionary<string, string> ParseFlatJson(string text)
        {
            var result = new Dictionary<string, string>();
            int i = 0;
            SkipWhitespace(text, ref i);
            Expect(text, ref i, '{');
            SkipWhitespace(text, ref i);
            if (Peek(text, i) == '}') return result;
            while (true)
            {
                SkipWhitespace(text, ref i);
                string key = ReadString(text, ref i);
                SkipWhitespace(text, ref i);
                Expect(text, ref i, ':');
                SkipWhitespace(text, ref i);
                string value = ReadString(text, ref i);
                result[key] = value;
                SkipWhitespace(text, ref i);
                char end = Next(text, ref i);
                if (end == '}') return result;
                if (end != ',') throw new FormatException("Expected ',' or '}'");
            }
        }

        private static void SkipWhitespace(string text, ref int i)
        {
            while (i < text.Length && char.IsWhiteSpace(text[i])) i++;
        }

        private static char Peek(string text, int i)
        {
            if (i >= text.Length) throw new FormatException("Unexpected end of JSON");
            return text[i];
        }

        private static char Next(string text, ref int i)
        {
            char c = Peek(text, i);
            i++;
            return c;
        }

        private static void Expect(string text, ref int i, char expected)
        {
            if (Next(text, ref i) != expected) throw new FormatException("Expected '" + expected + "'");
        }

        private static string ReadString(string text, ref int i)
        {
            Expect(text, ref i, '"');
            var sb = new StringBuilder();
            while (true)
            {
                char c = Next(text, ref i);
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                char esc = Next(text, ref i);
                switch (esc)
                {
                    case '"': sb.Append('"'); break;
                    case '\\': sb.Append('\\'); break;
                    case '/': sb.Append('/'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'u':
                        if (i + 4 > text.Length) throw new FormatException("Truncated \\u escape");
                        int code;
                        if (!int.TryParse(text.Substring(i, 4), NumberStyles.HexNumber,
                                CultureInfo.InvariantCulture, out code))
                            throw new FormatException("Invalid \\u escape");
                        sb.Append((char)code);
                        i += 4;
                        break;
                    default: throw new FormatException("Invalid JSON escape");
                }
            }
        }
    }
}
