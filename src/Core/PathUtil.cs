using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace ListQuickFind.Core
{
    public static class PathUtil
    {
        public static string NormalizeDirectory(string path)
        {
            if (string.IsNullOrEmpty(path)) return "";
            string full = Path.GetFullPath(path.Trim());
            if (full.Length > 3)
            {
                full = full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            }
            return full;
        }

        public static bool PathEquals(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
            try
            {
                return string.Equals(NormalizeDirectory(a), NormalizeDirectory(b), StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        public static bool IsStrictlyUnder(string child, string parent)
        {
            if (string.IsNullOrEmpty(child) || string.IsNullOrEmpty(parent)) return false;
            try
            {
                string c = NormalizeDirectory(child);
                string p = NormalizeDirectory(parent);
                if (string.Equals(c, p, StringComparison.OrdinalIgnoreCase)) return false;
                string prefix = p.EndsWith("\\") ? p : p + "\\";
                return c.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        public static string GetUniquePath(string desiredPath)
        {
            if (!File.Exists(desiredPath) && !Directory.Exists(desiredPath)) return desiredPath;

            string directory = Path.GetDirectoryName(desiredPath);
            string stem = Path.GetFileNameWithoutExtension(desiredPath);
            string extension = Path.GetExtension(desiredPath);
            for (int i = 1; i < 100000; i++)
            {
                string candidate = Path.Combine(directory, stem + " (" + i.ToString() + ")" + extension);
                if (!File.Exists(candidate) && !Directory.Exists(candidate)) return candidate;
            }
            throw new IOException("无法为同名文件生成可用的新文件名。");
        }

        /// <summary>Makes a keyword safe to use as a single folder name.</summary>
        public static string SafeFolderName(string keyword)
        {
            if (keyword == null) return "_";
            char[] invalid = Path.GetInvalidFileNameChars();
            HashSet<char> bad = new HashSet<char>(invalid);
            bad.Add('/');
            bad.Add('\\');
            bad.Add(':');
            bad.Add('*');
            bad.Add('?');
            bad.Add('"');
            bad.Add('<');
            bad.Add('>');
            bad.Add('|');

            StringBuilder sb = new StringBuilder(keyword.Length);
            foreach (char ch in keyword)
            {
                if (ch < 32 || bad.Contains(ch)) sb.Append('_');
                else sb.Append(ch);
            }
            string name = sb.ToString().Trim();
            name = name.TrimEnd('.', ' ');
            if (name.Length == 0 || name == "." || name == "..") name = "_";
            if (name.Length > 80) name = name.Substring(0, 80).TrimEnd('.', ' ');
            if (name.Length == 0) name = "_";

            string stem = name;
            int dot = stem.IndexOf('.');
            if (dot >= 0) stem = stem.Substring(0, dot);
            if (IsReservedDeviceName(stem)) name = "_" + name;
            return name;
        }

        private static bool IsReservedDeviceName(string stem)
        {
            string s = stem.TrimEnd(' ', '.').ToUpperInvariant();
            if (s == "CON" || s == "PRN" || s == "AUX" || s == "NUL") return true;
            if (s.Length == 4 && (s.StartsWith("COM") || s.StartsWith("LPT")) && s[3] >= '1' && s[3] <= '9') return true;
            return false;
        }

        public static string FormatByteSize(long bytes)
        {
            if (bytes < 1024) return bytes.ToString() + " B";
            double value = bytes;
            string[] units = new string[] { "KB", "MB", "GB", "TB" };
            int unit = -1;
            do
            {
                value /= 1024.0;
                unit++;
            }
            while (value >= 1024.0 && unit < units.Length - 1);
            return value.ToString(value >= 100 ? "0" : "0.0") + " " + units[unit];
        }
    }
}
