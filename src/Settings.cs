using System;
using System.IO;

namespace NBlox
{
    public sealed class Settings
    {
        readonly string file;
        public bool FastKeys, Music;

        public Settings(string file)
        {
            this.file = file;
            try
            {
                if (!File.Exists(file)) return;
                foreach (string line in File.ReadAllLines(file))
                {
                    if (line == "fastKeys=true") FastKeys = true;
                    if (line == "music=true") Music = true;
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        public static string InFolder(string name)
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            return Path.Combine(home, "N-Blox", name);
        }

        public static Settings Default() { return new Settings(InFolder("settings.txt")); }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllText(file, "fastKeys=" + (FastKeys ? "true" : "false") + "\nmusic=" + (Music ? "true" : "false") + "\n");
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}