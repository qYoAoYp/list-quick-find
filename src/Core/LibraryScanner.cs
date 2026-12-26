using System;
using System.Collections.Generic;
using System.IO;

namespace ListQuickFind.Core
{
    /// <summary>Enumerates files safely, including readable subdirectories when requested.</summary>
    public static class LibraryScanner
    {
        public static LibraryScanResult Scan(string root, bool recursive, Func<bool> isCancelled, Action<string> onWarning, Action<int> onProgress)
        {
            if (string.IsNullOrEmpty(root)) throw new ArgumentException("请选择文件库文件夹。");
            string fullRoot = PathUtil.NormalizeDirectory(root);
            if (!Directory.Exists(fullRoot)) throw new DirectoryNotFoundException("文件库文件夹不存在：" + fullRoot);

            LibraryScanResult result = new LibraryScanResult();
            result.Root = fullRoot;
            result.Recursive = recursive;

            Stack<string> pending = new Stack<string>();
            pending.Push(fullRoot);
            int dirsDone = 0;

            while (pending.Count > 0)
            {
                if (isCancelled != null && isCancelled()) break;
                string dir = pending.Pop();
                DirectoryInfo info = null;
                try { info = new DirectoryInfo(dir); }
                catch (Exception ex) { Warn(onWarning, "无法访问目录 " + dir + "：" + ex.Message); continue; }

                if (!info.Exists) continue;

                try
                {
                    FileInfo[] files = info.GetFiles("*", SearchOption.TopDirectoryOnly);
                    for (int i = 0; i < files.Length; i++)
                    {
                        FileInfo f = files[i];
                        try
                        {
                            FileEntry entry = new FileEntry();
                            entry.FullPath = f.FullName;
                            entry.Name = f.Name;
                            entry.BaseName = Path.GetFileNameWithoutExtension(f.Name);
                            entry.Extension = f.Extension;
                            entry.Length = f.Length;
                            entry.LowerName = entry.Name.ToLowerInvariant();
                            entry.LowerBaseName = entry.BaseName.ToLowerInvariant();
                            result.Files.Add(entry);
                        }
                        catch (Exception ex)
                        {
                            Warn(onWarning, "无法读取文件信息 " + f.FullName + "：" + ex.Message);
                        }
                    }
                }
                catch (Exception ex)
                {
                    Warn(onWarning, "无法读取目录 " + dir + "：" + ex.Message);
                }

                if (recursive)
                {
                    try
                    {
                        DirectoryInfo[] subs = info.GetDirectories("*", SearchOption.TopDirectoryOnly);
                        for (int i = 0; i < subs.Length; i++)
                        {
                            DirectoryInfo sub = subs[i];
                            try
                            {
                                if ((sub.Attributes & FileAttributes.ReparsePoint) != 0)
                                {
                                    Warn(onWarning, "已跳过链接目录（避免循环）：" + sub.FullName);
                                    continue;
                                }
                                pending.Push(sub.FullName);
                            }
                            catch (Exception ex)
                            {
                                Warn(onWarning, "无法访问子目录 " + sub.FullName + "：" + ex.Message);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        Warn(onWarning, "无法列出子目录 " + dir + "：" + ex.Message);
                    }
                }

                dirsDone++;
                result.DirectoryCount = dirsDone;
                if (onProgress != null && ((dirsDone & 7) == 0 || pending.Count == 0)) onProgress(result.Files.Count);
            }

            result.Files.Sort(delegate(FileEntry a, FileEntry b)
            {
                return StringComparer.OrdinalIgnoreCase.Compare(a.FullPath, b.FullPath);
            });
            return result;
        }

        private static void Warn(Action<string> onWarning, string message)
        {
            if (onWarning != null) onWarning(message);
        }
    }
}
