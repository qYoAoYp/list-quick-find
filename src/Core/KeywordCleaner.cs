using System;
using System.Collections.Generic;

namespace ListQuickFind.Core
{
    public static class KeywordCleaner
    {
        public static KeywordNormalization Normalize(string text)
        {
            KeywordNormalization result = new KeywordNormalization();
            if (text == null) text = "";
            string unified = text.Replace("\r\n", "\n").Replace('\r', '\n');
            string[] lines = unified.Split('\n');
            result.InputLineCount = lines.Length;

            List<string> keywords = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < lines.Length; i++)
            {
                string raw = lines[i];
                string cleaned = raw.Replace("\uFEFF", "").Trim();
                if (cleaned.Length == 0)
                {
                    result.EmptyLineCount++;
                    continue;
                }
                result.NonEmptyLineCount++;
                if (!string.Equals(raw.Replace("\uFEFF", ""), cleaned, StringComparison.Ordinal))
                {
                    result.TrimmedLineCount++;
                }
                if (seen.Add(cleaned)) keywords.Add(cleaned);
                else result.DuplicateCount++;
            }
            result.Keywords = keywords.ToArray();
            result.CleanedText = string.Join(Environment.NewLine, keywords.ToArray());
            return result;
        }

        public static string NormalizeKeyword(string keyword)
        {
            if (keyword == null) return "";
            return keyword.Replace("\uFEFF", "").Trim();
        }

        /// <summary>Uses the normal auto-clean path, or preserves every non-empty list line verbatim.</summary>
        public static KeywordNormalization ForSearch(string text, bool autoClean)
        {
            return autoClean ? Normalize(text) : SplitRaw(text);
        }

        /// <summary>Keeps spaces and duplicates; only skips empty lines and removes byte-order marks.</summary>
        public static KeywordNormalization SplitRaw(string text)
        {
            KeywordNormalization result = new KeywordNormalization();
            if (text == null) text = "";
            string unified = text.Replace("\r\n", "\n").Replace('\r', '\n');
            string[] lines = unified.Split('\n');
            result.InputLineCount = lines.Length;
            List<string> keywords = new List<string>();
            for (int i = 0; i < lines.Length; i++)
            {
                string raw = lines[i].Replace("\uFEFF", "");
                if (raw.Trim().Length == 0) { result.EmptyLineCount++; continue; }
                result.NonEmptyLineCount++;
                keywords.Add(raw);
            }
            result.Keywords = keywords.ToArray();
            result.CleanedText = text;
            return result;
        }
    }
}
