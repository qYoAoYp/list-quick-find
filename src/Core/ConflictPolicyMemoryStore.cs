using System;
using System.IO;
using System.Text;

namespace ListQuickFind.Core
{
    /// <summary>Stores the last selected policy for files that already exist at the destination.</summary>
    public sealed class ConflictPolicyMemoryStore
    {
        public const string FileEnvironmentVariable = "LISTQUICKFIND_CONFLICT_MEMORY_FILE";
        private readonly string _filePath;

        public ConflictPolicyMemoryStore(string filePath)
        {
            if (string.IsNullOrEmpty(filePath)) throw new ArgumentException("A conflict-policy memory path is required.", "filePath");
            _filePath = filePath;
        }

        public string FilePath { get { return _filePath; } }

        public static string GetDefaultFilePath()
        {
            string overridePath = Environment.GetEnvironmentVariable(FileEnvironmentVariable);
            if (!string.IsNullOrEmpty(overridePath)) return overridePath;
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrEmpty(local)) local = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return Path.Combine(local, "ListQuickFind", "conflict-policy.txt");
        }

        public ConflictPolicy? Load()
        {
            try
            {
                if (!File.Exists(_filePath)) return null;
                string text = File.ReadAllText(_filePath, Encoding.UTF8).Trim();
                if (text == ConflictPolicy.AutoRename.ToString()) return ConflictPolicy.AutoRename;
                if (text == ConflictPolicy.Overwrite.ToString()) return ConflictPolicy.Overwrite;
                if (text == ConflictPolicy.Skip.ToString()) return ConflictPolicy.Skip;
                return null;
            }
            catch { return null; }
        }

        public bool Save(ConflictPolicy policy)
        {
            try
            {
                string directory = Path.GetDirectoryName(_filePath);
                if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                File.WriteAllText(_filePath, policy.ToString(), new UTF8Encoding(false));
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
