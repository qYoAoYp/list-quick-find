using System;
using System.IO;
using System.Text;

namespace ListQuickFind.Core
{
    /// <summary>Stores the last valid destination folder used for copy/move results.</summary>
    public sealed class SaveDirectoryMemoryStore
    {
        public const string FileEnvironmentVariable = "LISTQUICKFIND_SAVE_MEMORY_FILE";
        private readonly string _filePath;

        public SaveDirectoryMemoryStore(string filePath)
        {
            if (string.IsNullOrEmpty(filePath)) throw new ArgumentException("A save-location memory path is required.", "filePath");
            _filePath = filePath;
        }

        public string FilePath { get { return _filePath; } }

        public static string GetDefaultFilePath()
        {
            string overridePath = Environment.GetEnvironmentVariable(FileEnvironmentVariable);
            if (!string.IsNullOrEmpty(overridePath)) return overridePath;
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrEmpty(local)) local = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return Path.Combine(local, "ListQuickFind", "last-save-directory.txt");
        }

        public string Load()
        {
            try
            {
                if (!File.Exists(_filePath)) return "";
                string text = File.ReadAllText(_filePath, Encoding.UTF8).Trim();
                return text.Length == 0 ? "" : text;
            }
            catch { return ""; }
        }

        public bool Save(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path)) return false;
                string directory = Path.GetDirectoryName(_filePath);
                if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                File.WriteAllText(_filePath, path, new UTF8Encoding(false));
                return true;
            }
            catch { return false; }
        }

        public bool Clear()
        {
            try
            {
                if (File.Exists(_filePath)) File.Delete(_filePath);
                return true;
            }
            catch { return false; }
        }
    }
}
