using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace ScreenTimeTray
{
    public static class Rules
    {
        public const double IdleLimitSeconds = 300;
        public const int KeepDays = 60;

        public static DateTime WeekStart(DateTime day)
        {
            return day.Date.AddDays(-(int)day.DayOfWeek); // Sunday is 0
        }

        public static bool ShouldCount(double idleSeconds, bool sound, bool locked)
        {
            if (locked) return false;
            return sound || idleSeconds <= IdleLimitSeconds;
        }

        // The words that mark a private window are English. The address bar's own name tells
        // whether the browser is in English; if it is not, assume every window is private.
        public static bool IsPrivateWindow(string addressBarName, string profileLabel)
        {
            return addressBarName != "Address and search bar" || IsPrivateProfile(profileLabel);
        }

        // Judged from the label of the browser's profile button. No button: assume private.
        public static bool IsPrivateProfile(string label)
        {
            if (label == null) return true;
            foreach (string word in new string[] { "Incognito", "InPrivate", "Guest" })
                if (label.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        // A long gap between samples means the PC slept or stalled; never count it.
        public static double CapSample(double seconds)
        {
            return Math.Max(0, Math.Min(seconds, 5.0));
        }

        public static string Duration(double seconds)
        {
            int minutes = (int)(seconds / 60);
            if (minutes < 1) return "<1m";
            if (minutes < 60) return minutes + "m";
            return (minutes / 60) + "h " + (minutes % 60) + "m";
        }

        // Host name of a web address as shown in a browser's address bar, or "" if it is not one.
        public static string SiteFromAddress(string text)
        {
            if (text == null) return "";
            string s = text.Trim().ToLowerInvariant();
            if (s.Length == 0) return "";
            foreach (char c in s) if (char.IsWhiteSpace(c)) return "";

            int scheme = s.IndexOf("://", StringComparison.Ordinal);
            if (scheme >= 0)
            {
                string name = s.Substring(0, scheme);
                if (name != "http" && name != "https") return "";
                s = s.Substring(scheme + 3);
            }

            int end = s.IndexOfAny(new char[] { '/', '?', '#' });
            if (end >= 0) s = s.Substring(0, end);
            if (s.IndexOf('@') >= 0) return "";

            int colon = s.IndexOf(':');
            if (colon >= 0)
            {
                int port;
                if (!int.TryParse(s.Substring(colon + 1), NumberStyles.None, CultureInfo.InvariantCulture, out port)) return "";
                s = s.Substring(0, colon);
            }

            s = s.TrimEnd('.');
            if (s == "localhost") return s;
            if (s.StartsWith("www.", StringComparison.Ordinal)) s = s.Substring(4);

            string[] labels = s.Split('.');
            if (labels.Length < 2) return "";
            bool allNumbers = true;
            foreach (string label in labels)
            {
                if (label.Length == 0) return "";
                foreach (char c in label)
                {
                    if (!char.IsLetterOrDigit(c) && c != '-' && c != '_') return "";
                    if (!char.IsDigit(c)) allNumbers = false;
                }
            }
            if (allNumbers) return labels.Length == 4 ? s : "";
            string last = labels[labels.Length - 1];
            foreach (char c in last) if (!char.IsDigit(c)) return s;
            return "";
        }
    }

    public class Usage
    {
        public string Name;
        public double Seconds;
    }

    // Seconds per day, app and site. Not thread safe: callers share a lock.
    public class Store
    {
        private readonly string path;
        private readonly Dictionary<string, double> rows = new Dictionary<string, double>();
        private const string DayFormat = "yyyy-MM-dd";

        public Store(string path)
        {
            this.path = path;
            Load();
        }

        private static string Clean(string value)
        {
            return (value ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
        }

        private static string Day(DateTime day)
        {
            return day.ToString(DayFormat, CultureInfo.InvariantCulture);
        }

        public void Add(DateTime day, string app, string site, double seconds)
        {
            string key = Day(day) + "\t" + Clean(app) + "\t" + Clean(site);
            double current;
            rows.TryGetValue(key, out current);
            rows[key] = current + seconds;
        }

        private void Load()
        {
            string source = File.Exists(path) ? path : path + ".bak";
            if (!File.Exists(source)) return;
            foreach (string line in File.ReadAllLines(source, Encoding.UTF8))
            {
                string[] f = line.Split('\t');
                DateTime day;
                double seconds;
                if (f.Length != 4 || f[1].Length == 0) continue;
                if (!DateTime.TryParseExact(f[0], DayFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out day)) continue;
                if (!double.TryParse(f[3], NumberStyles.Float, CultureInfo.InvariantCulture, out seconds)) continue;
                if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < 0) continue;
                Add(day, f[1], f[2], seconds);
            }
        }

        public void Save()
        {
            StringBuilder text = new StringBuilder();
            foreach (KeyValuePair<string, double> row in rows)
                text.Append(row.Key).Append('\t').Append(row.Value.ToString("0.###", CultureInfo.InvariantCulture)).Append("\r\n");

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            string temp = path + ".tmp";
            File.WriteAllText(temp, text.ToString(), Encoding.UTF8);
            if (File.Exists(path)) File.Replace(temp, path, path + ".bak");
            else File.Move(temp, path);
        }

        public void Prune(DateTime today)
        {
            string oldest = Day(today.AddDays(-(Rules.KeepDays - 1)));
            List<string> drop = new List<string>();
            foreach (string key in rows.Keys)
                if (string.CompareOrdinal(key.Substring(0, 10), oldest) < 0) drop.Add(key);
            foreach (string key in drop) rows.Remove(key);
        }

        // app == null groups by app; otherwise groups that app's time by site.
        private Dictionary<string, double> Group(string app, DateTime from, DateTime to)
        {
            string first = Day(from), last = Day(to);
            Dictionary<string, double> sums = new Dictionary<string, double>();
            foreach (KeyValuePair<string, double> row in rows)
            {
                string[] f = row.Key.Split('\t');
                if (string.CompareOrdinal(f[0], first) < 0 || string.CompareOrdinal(f[0], last) > 0) continue;
                if (app != null && (f[1] != app || f[2].Length == 0)) continue;
                string name = app == null ? f[1] : f[2];
                double current;
                sums.TryGetValue(name, out current);
                sums[name] = current + row.Value;
            }
            return sums;
        }

        private static List<Usage> Largest(Dictionary<string, double> sums, int n)
        {
            List<Usage> list = new List<Usage>();
            foreach (KeyValuePair<string, double> pair in sums)
                list.Add(new Usage { Name = pair.Key, Seconds = pair.Value });
            list.Sort(delegate(Usage a, Usage b)
            {
                int bySeconds = b.Seconds.CompareTo(a.Seconds);
                return bySeconds != 0 ? bySeconds : string.CompareOrdinal(a.Name, b.Name);
            });
            if (list.Count > n) list.RemoveRange(n, list.Count - n);
            return list;
        }

        public List<Usage> Top(DateTime from, DateTime to, int n)
        {
            return Largest(Group(null, from, to), n);
        }

        public List<Usage> TopSites(string app, DateTime from, DateTime to, int n)
        {
            return Largest(Group(app, from, to), n);
        }

        // Total of each of the seven days starting at weekStart.
        public double[] DayTotals(DateTime weekStart)
        {
            double[] totals = new double[7];
            for (int i = 0; i < 7; i++) totals[i] = Total(weekStart.AddDays(i), weekStart.AddDays(i));
            return totals;
        }

        public double Total(DateTime from, DateTime to)
        {
            double total = 0;
            foreach (double seconds in Group(null, from, to).Values) total += seconds;
            return total;
        }
    }
}
