using System;
using System.Collections.Generic;
using System.IO;

namespace ListQuickFind.Core
{
    /// <summary>Runs one search batch. All file actions are performed here, off the UI thread.</summary>
    public sealed class SearchTask
    {
        private readonly TaskOptions _options;
        private readonly List<FileEntry> _files;

        public SearchTask(TaskOptions options, List<FileEntry> files)
        {
            _options = options;
            _files = files;
        }

        public TaskSummary Run(Func<bool> isCancelled, Action<ResultRow> onRow, Action<int, int> onProgress)
        {
            TaskSummary summary = new TaskSummary();
            summary.Options = _options;
            summary.TotalKeywords = _options.Keywords.Length;
            summary.StartedAt = DateTime.Now;

            FileMatcher matcher = new FileMatcher(_files, _options.Keywords, _options.Match);
            HashSet<string> touchedSources = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            // A source+destination pair is claimed only after a successful copy. This prevents the
            // same source from being copied twice for overlapping keywords, while still letting two
            // different source files with the same name follow the chosen conflict policy.
            HashSet<string> claimedPairs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int rowNo = 0;
            bool cancelled = false;
            int total = _options.Keywords.Length;

            for (int i = 0; i < total; i++)
            {
                if (isCancelled != null && isCancelled()) { cancelled = true; break; }
                string keyword = _options.Keywords[i];
                List<FileEntry> hits = matcher.Find(i);
                if (hits.Count == 0)
                {
                    rowNo++;
                    ResultRow nf = new ResultRow();
                    nf.Number = rowNo;
                    nf.KeywordIndex = i;
                    nf.Keyword = keyword;
                    nf.FileName = "";
                    nf.Status = "未找到";
                    nf.Message = "文件库中没有符合此匹配方式的文件。";
                    nf.Kind = ResultKind.NotFound;
                    summary.Rows.Add(nf);
                    summary.NotFoundCount++;
                    if (onRow != null) onRow(nf);
                }
                else
                {
                    for (int hi = 0; hi < hits.Count; hi++)
                    {
                        if (isCancelled != null && isCancelled()) { cancelled = true; break; }
                        rowNo++;
                        ResultRow row = ProcessOne(i, keyword, hits[hi], rowNo, touchedSources, claimedPairs);
                        summary.Rows.Add(row);
                        switch (row.Kind)
                        {
                            case ResultKind.Copied:
                            case ResultKind.Moved:
                            case ResultKind.Deleted: summary.SuccessCount++; break;
                            case ResultKind.NotFound: summary.NotFoundCount++; break;
                            case ResultKind.Skipped: summary.SkippedCount++; break;
                            default: summary.FailedCount++; break;
                        }
                        if (onRow != null) onRow(row);
                    }
                    if (cancelled) break;
                }

                summary.ProcessedKeywords = i + 1;
                if (onProgress != null) onProgress(i + 1, total);
            }

            summary.Cancelled = cancelled;
            summary.FinishedAt = DateTime.Now;
            if (!cancelled && total > 0 && onProgress != null) onProgress(total, total);
            return summary;
        }

        private ResultRow ProcessOne(int keywordIndex, string keyword, FileEntry file, int rowNo, HashSet<string> touchedSources, HashSet<string> claimedPairs)
        {
            ResultRow row = new ResultRow();
            row.Number = rowNo;
            row.KeywordIndex = keywordIndex;
            row.Keyword = keyword;
            row.FileName = file.FullPath;
            row.Kind = ResultKind.Failed;
            row.Status = "失败";

            try
            {
                if (_options.Action == FileAction.Delete)
                {
                    if (touchedSources.Contains(file.FullPath))
                    {
                        return Skip(row, "同一文件已由清单中靠前的匹配词处理，无需再次删除。");
                    }
                    if (!File.Exists(file.FullPath)) return Fail(row, "源文件已不存在（可能已被移动或删除）。");
                    File.Delete(file.FullPath);
                    touchedSources.Add(file.FullPath);
                    row.Kind = ResultKind.Deleted;
                    row.Status = "已删除";
                    row.Message = "已永久删除源文件。";
                    return row;
                }

                if (string.IsNullOrEmpty(_options.SaveDirectory)) return Fail(row, "尚未设置查找后的存放位置。");

                string destinationDir = _options.ClassifyByKeyword
                    ? Path.Combine(_options.SaveDirectory, PathUtil.SafeFolderName(keyword))
                    : _options.SaveDirectory;
                string intended = Path.Combine(destinationDir, file.Name);

                if (PathUtil.PathEquals(file.FullPath, intended))
                {
                    return Skip(row, _options.Action == FileAction.Copy ? "源文件与目标位置相同，无需复制。" : "源文件已经在目标位置，无需移动。");
                }

                if (_options.Action == FileAction.Move)
                {
                    if (touchedSources.Contains(file.FullPath))
                    {
                        return Skip(row, "同一文件已由清单中靠前的匹配词移动，无法再次移动。");
                    }
                    if (!File.Exists(file.FullPath)) return Fail(row, "源文件已不存在（可能已被移动或删除）。");

                    Directory.CreateDirectory(destinationDir);
                    string target = intended;
                    bool exists = File.Exists(intended) || Directory.Exists(intended);
                    if (exists)
                    {
                        if (_options.Conflict == ConflictPolicy.Skip) return Skip(row, "目标位置已有同名文件，已按设置跳过。");
                        if (_options.Conflict == ConflictPolicy.AutoRename)
                        {
                            target = PathUtil.GetUniquePath(intended);
                        }
                        else
                        {
                            if (Directory.Exists(intended)) return Fail(row, "目标位置存在同名文件夹，无法覆盖为文件。");
                            File.Delete(intended);
                        }
                    }

                    File.Move(file.FullPath, target);
                    touchedSources.Add(file.FullPath);
                    row.Kind = ResultKind.Moved;
                    row.Status = "已剪切";
                    row.TargetPath = target;
                    row.Message = target == intended ? "已移动到：" + target : "原位置重名，已重命名并移动到：" + target;
                    return row;
                }

                // Copy is non-destructive and may legitimately place the same file into several keyword folders.
                string pairKey = file.FullPath + "\0" + intended;
                if (claimedPairs.Contains(pairKey))
                {
                    return Skip(row, "同一文件已经复制到该目标位置，避免重复复制。");
                }
                if (!File.Exists(file.FullPath)) return Fail(row, "源文件已不存在（可能已被移动或删除）。");

                Directory.CreateDirectory(destinationDir);
                string copyTarget = intended;
                bool copyExists = File.Exists(intended) || Directory.Exists(intended);
                if (copyExists)
                {
                    if (_options.Conflict == ConflictPolicy.Skip) return Skip(row, "目标位置已有同名文件，已按设置跳过。");
                    if (_options.Conflict == ConflictPolicy.AutoRename)
                    {
                        copyTarget = PathUtil.GetUniquePath(intended);
                    }
                    else if (Directory.Exists(intended))
                    {
                        return Fail(row, "目标位置存在同名文件夹，无法覆盖为文件。");
                    }
                }

                File.Copy(file.FullPath, copyTarget, _options.Conflict == ConflictPolicy.Overwrite);
                claimedPairs.Add(pairKey);
                row.Kind = ResultKind.Copied;
                row.Status = "已复制";
                row.TargetPath = copyTarget;
                row.Message = copyTarget == intended ? "已复制到：" + copyTarget : "目标位置重名，已重命名并复制到：" + copyTarget;
                return row;
            }
            catch (Exception ex)
            {
                return Fail(row, FriendlyError(ex));
            }
        }

        private static ResultRow Skip(ResultRow row, string message)
        {
            row.Kind = ResultKind.Skipped;
            row.Status = "已跳过";
            row.Message = message;
            return row;
        }

        private static ResultRow Fail(ResultRow row, string message)
        {
            row.Kind = ResultKind.Failed;
            row.Status = "失败";
            row.Message = message;
            return row;
        }

        public static string FriendlyError(Exception ex)
        {
            if (ex is UnauthorizedAccessException) return "访问被拒绝：" + ex.Message;
            if (ex is PathTooLongException) return "路径过长：" + ex.Message;
            if (ex is FileNotFoundException || ex is DirectoryNotFoundException) return "找不到文件或文件夹：" + ex.Message;
            if (ex is IOException) return ex.Message;
            if (ex is ArgumentException) return "路径或文件名无效：" + ex.Message;
            return ex.Message;
        }
    }
}
