using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Web.Script.Serialization;

namespace Pcoffee
{
    internal static class Loc
    {
        private static readonly Dictionary<string, Dictionary<string, string>> Cache =
            new Dictionary<string, Dictionary<string, string>>();
        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer();

        public static string Lang = "en";
        public static string Theme = "color";
        private static readonly Dictionary<string, string> Settings = new Dictionary<string, string>();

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
            Settings.Clear();
            try
            {
                if (!File.Exists(SettingsFile())) return;
                foreach (string line in File.ReadAllLines(SettingsFile(), Encoding.UTF8))
                {
                    string[] kv = line.Split('=');
                    if (kv.Length != 2) continue;
                    string key = kv[0].Trim().ToLowerInvariant();
                    string val = kv[1].Trim();
                    Settings[key] = val;
                    if (key == "lang" && HasLang(val.ToLowerInvariant())) Lang = val.ToLowerInvariant();
                    if (key == "theme" && (val == "color" || val == "mono")) Theme = val;
                }
            }
            catch (IOException) { }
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

        public static bool HasInt(string key)
        {
            int unused;
            string val;
            return Settings.TryGetValue(key, out val) &&
                   int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out unused);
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

        public static void Save()
        {
            Settings["lang"] = Lang;
            Settings["theme"] = Theme;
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
                    cached = Json.Deserialize<Dictionary<string, string>>(reader.ReadToEnd());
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
    }
}
