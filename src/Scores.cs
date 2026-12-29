using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace NBlox
{
    public sealed class ScoreStore
    {
        public struct Entry
        {
            public string Name;
            public int Score;
        }

        public const int Max = 100;
        public const int MaxNameLength = 16;
        readonly string file;
        public readonly List<Entry> Entries = new List<Entry>();
        public string PlayerName = "";

        public ScoreStore(string file)
        {
            this.file = file;
            Load();
        }

        public static ScoreStore Default() { return new ScoreStore(Settings.InFolder("scores.txt")); }

        bool Load()
        {
            string[] lines;
            try
            {
                lines = File.Exists(file) ? File.ReadAllLines(file) : new string[0];
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
            Entries.Clear();
            foreach (string line in lines)
            {
                int tab = line.IndexOf('\t');
                if (tab < 0) continue;
                string key = line.Substring(0, tab), name = line.Substring(tab + 1).ToLowerInvariant();
                int score;
                if (key == "player") PlayerName = name;
                else if (int.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out score)) Insert(name, score);
            }
            return true;
        }

        public static string CleanName(string s)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char raw in s)
            {
                char c = char.ToLowerInvariant(raw);
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || " .:!?/".IndexOf(c) >= 0) sb.Append(c);
                if (sb.Length == MaxNameLength) break;
            }
            return sb.ToString();
        }

        public bool Qualifies(int score)
        {
            return score > 0 && (Entries.Count < Max || score > Entries[Max - 1].Score);
        }

        int Insert(string name, int score)
        {
            int i = Entries.Count;
            while (i > 0 && Entries[i - 1].Score < score) i--;
            Entries.Insert(i, new Entry { Name = name, Score = score });
            if (Entries.Count > Max) Entries.RemoveAt(Max);
            return i;
        }

        public int Submit(string name, int score, out bool saved)
        {
            saved = Load();
            PlayerName = name;
            int place = Insert(name, score);
            if (saved) saved = Save();
            return place;
        }

        bool Save()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("player\t").Append(PlayerName).Append("\r\n");
            foreach (Entry e in Entries)
                sb.Append(e.Score.ToString(CultureInfo.InvariantCulture)).Append('\t').Append(e.Name).Append("\r\n");
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                string temp = file + ".tmp";
                File.WriteAllText(temp, sb.ToString());
                if (File.Exists(file)) File.Replace(temp, file, null);
                else File.Move(temp, file);
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }
    }
}
