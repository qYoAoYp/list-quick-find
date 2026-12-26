using System;
using System.IO;
using System.Text;

namespace ListQuickFind.Core
{
    public sealed class LibraryMemory
    {
        public string Path = "";
        public bool Recursive;
    }

    /// <summary>Stores the last successfully loaded file library (path + top-level/recursive flag).</summary>
    public sealed class LibraryMemoryStore
    {
        public const string FileEnvironmentVariable = "LISTQUICKFIND_MEMORY_FILE";
        private readonly string _filePath;

        public LibraryMemoryStore(string filePath)
        {
            if (string.IsNullOrEmpty(filePath)) throw new ArgumentException("A memory file path is required.", "filePath");
            _filePath = filePath;
        }

        public string FilePath { get { return _filePath; } }

        public static string GetDefaultFilePath()
        {
            string overridePath = Environment.GetEnvironmentVariable(FileEnvironmentVariable);
            if (!string.IsNullOrEmpty(overridePath)) return overridePath;
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrEmpty(local)) local = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return Path.Combine(local, "ListQuickFind", "last-library.txt");
        }

        /// <summary>Returns the stored memory, or null when there is none or the file is unreadable/corrupt.</summary>
        public LibraryMemory Load()
        {
            try
            {
                if (!File.Exists(_filePath)) return null;
                string[] lines = File.ReadAllLines(_filePath, Encoding.UTF8);
                string root = null;
                bool recursive = false;
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i];
                    if (line.StartsWith("root=", StringComparison.Ordinal)) root = line.Substring(5);
                    else if (line.StartsWith("recursive=", StringComparison.Ordinal)) recursive = line.Substring(10).Trim() == "1" || string.Equals(line.Substring(10).Trim(), "true", StringComparison.OrdinalIgnoreCase);
                }
                if (string.IsNullOrEmpty(root)) return null;
                LibraryMemory memory = new LibraryMemory();
                memory.Path = root.Trim();
                memory.Recursive = recursive;
                return memory.Path.Length == 0 ? null : memory;
            }
            catch
            {
                return null;
            }
        }

        public bool Save(string path, bool recursive)
        {
            try
            {
                if (string.IsNullOrEmpty(path)) return false;
                string directory = Path.GetDirectoryName(_filePath);
                if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("version=1");
                sb.AppendLine("recursive=" + (recursive ? "1" : "0"));
                sb.Append("root=").AppendLine(path);
                File.WriteAllText(_filePath, sb.ToString(), new UTF8Encoding(false));
                return true;
            }
            catch
            {
                return false;
            }
        }

        public bool Clear()
        {
            try
            {
                if (File.Exists(_filePath)) File.Delete(_filePath);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
