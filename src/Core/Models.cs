using System;
using System.Collections.Generic;

namespace ListQuickFind.Core
{
    public enum FileAction
    {
        Copy,
        Move,
        Delete
    }

    public enum MatchMode
    {
        ExactName,
        ContainsName,
        ExactNameAndExtension
    }

    public enum ConflictPolicy
    {
        AutoRename,
        Overwrite,
        Skip
    }

    public enum ResultKind
    {
        Copied,
        Moved,
        Deleted,
        NotFound,
        Skipped,
        Failed
    }

    public enum StatusCategory
    {
        Success,
        NotFound,
        Skipped,
        Failed
    }

    /// <summary>A file captured when the source library was loaded.</summary>
    public sealed class FileEntry
    {
        public string FullPath;
        public string Name;
        public string BaseName;
        public string Extension;
        public long Length;
        public string LowerName;
        public string LowerBaseName;
    }

    public sealed class KeywordNormalization
    {
        public string[] Keywords = new string[0];
        public string CleanedText = "";
        public int InputLineCount;
        public int NonEmptyLineCount;
        public int DuplicateCount;
        public int EmptyLineCount;
        public int TrimmedLineCount;
    }

    public sealed class LibraryScanResult
    {
        public string Root = "";
        public bool Recursive;
        public List<FileEntry> Files = new List<FileEntry>();
        public List<string> Warnings = new List<string>();
        public int DirectoryCount;
    }

    public sealed class TaskOptions
    {
        public string LibraryRoot = "";
        public bool Recursive;
        public string SaveDirectory = "";
        public bool ClassifyByKeyword;
        public FileAction Action = FileAction.Copy;
        public MatchMode Match = MatchMode.ExactName;
        public ConflictPolicy Conflict = ConflictPolicy.AutoRename;
        public string[] Keywords = new string[0];
    }

    public sealed class ResultRow
    {
        public int Number;
        public int KeywordIndex;
        public string Keyword = "";
        public string FileName = "";
        public string TargetPath = "";
        public string Status = "";
        public string Message = "";
        public ResultKind Kind;

        public StatusCategory Category
        {
            get
            {
                switch (Kind)
                {
                    case ResultKind.Copied:
                    case ResultKind.Moved:
                    case ResultKind.Deleted:
                        return StatusCategory.Success;
                    case ResultKind.NotFound:
                        return StatusCategory.NotFound;
                    case ResultKind.Skipped:
                        return StatusCategory.Skipped;
                    default:
                        return StatusCategory.Failed;
                }
            }
        }

        public string CategoryKey
        {
            get { return Category.ToString(); }
        }
    }

    public sealed class TaskSummary
    {
        public TaskOptions Options;
        public List<ResultRow> Rows = new List<ResultRow>();
        public List<string> Warnings = new List<string>();
        public int TotalKeywords;
        public int ProcessedKeywords;
        public int SuccessCount;
        public int NotFoundCount;
        public int SkippedCount;
        public int FailedCount;
        public bool Cancelled;
        public DateTime StartedAt;
        public DateTime FinishedAt;

        public int MatchedRowCount
        {
            get { return Rows.Count - NotFoundCount; }
        }

        public double DurationSeconds
        {
            get { return (FinishedAt - StartedAt).TotalSeconds; }
        }
    }

    public static class UserText
    {
        public static string ActionName(FileAction action)
        {
            switch (action)
            {
                case FileAction.Copy: return "复制";
                case FileAction.Move: return "剪切";
                default: return "删除";
            }
        }

        public static string MatchName(MatchMode mode)
        {
            switch (mode)
            {
                case MatchMode.ExactName: return "文件名相同";
                case MatchMode.ContainsName: return "包含文件名";
                default: return "文件名且格式相同";
            }
        }

        public static string ConflictName(ConflictPolicy policy)
        {
            switch (policy)
            {
                case ConflictPolicy.AutoRename: return "自动重命名";
                case ConflictPolicy.Overwrite: return "覆盖";
                default: return "跳过";
            }
        }
    }
}
