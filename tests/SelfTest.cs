using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using ListQuickFind.Core;

namespace ListQuickFind.Tests
{
    internal static class SelfTest
    {
        private static int _passed;
        private static int _failed;
        private static string _base;

        private static int Main(string[] args)
        {
            try { Console.OutputEncoding = new UTF8Encoding(false); } catch { }
            _base = Path.Combine(Path.GetTempPath(), "ListQuickFindTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_base);
            Console.WriteLine("Test workspace: " + _base);
            try
            {
                Run("KeywordCleaner trims, removes blanks and de-duplicates", TestKeywordCleaner);
                Run("PathUtil safe folder names and unique paths", TestPathUtil);
                Run("Library memory saves, restores and clears", TestLibraryMemory);
                Run("Save-location memory saves, restores and clears", TestSaveLocationMemory);
                Run("Conflict-policy memory saves, restores and clears", TestConflictPolicyMemory);
                Run("LibraryScanner top-level versus recursive", TestScanner);
                Run("Exact-name copy with keyword classification", TestExactCopyClassified);
                Run("Contains-name copy without duplicates in shared destination", TestContainsCopyDeduplicated);
                Run("Contains-name copy into multiple keyword folders", TestContainsCopyClassified);
                Run("Copy conflict policies: skip / rename / overwrite", TestConflictPolicies);
                Run("Exact-name-and-extension matching", TestExactWithExtension);
                Run("Move (cut) with overlapping keywords", TestMoveOverlap);
                Run("Delete with overlapping keywords", TestDeleteOverlap);
                Run("Aho-Corasick substring matcher matches naive search", TestContainsCorrectness);
                Run("Cancellation stops safely after current row", TestCancellation);
                Run("Source already at destination is skipped", TestSameSourceDestination);
                Run("Log and CSV export", TestLogExport);
            }
            finally
            {
                try { Directory.Delete(_base, true); } catch { }
            }
            Console.WriteLine();
            Console.WriteLine("Passed: " + _passed + ", Failed: " + _failed);
            return _failed == 0 ? 0 : 1;
        }

        private static void Run(string name, Action body)
        {
            try
            {
                body();
                _passed++;
                Console.WriteLine("[PASS] " + name);
            }
            catch (Exception ex)
            {
                _failed++;
                Console.WriteLine("[FAIL] " + name);
                Console.WriteLine(ex.ToString());
            }
        }

        private static void AssertTrue(bool condition, string message)
        {
            if (!condition) throw new Exception("Assertion failed: " + message);
        }

        private static void AssertEqual(object expected, object actual, string message)
        {
            if (!object.Equals(expected, actual)) throw new Exception("Assertion failed: " + message + " | expected=" + expected + " actual=" + actual);
        }

        private static string NewCase(string name)
        {
            string dir = Path.Combine(_base, name);
            Directory.CreateDirectory(dir);
            return dir;
        }

        private static string Put(string root, string relative, string content)
        {
            string path = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, content, new UTF8Encoding(false));
            return path;
        }

        private static TaskSummary Execute(string root, bool recursive, string keywords, FileAction action, MatchMode mode, ConflictPolicy conflict, string saveDir, bool classify)
        {
            LibraryScanResult scan = LibraryScanner.Scan(root, recursive, null, null, null);
            KeywordNormalization km = KeywordCleaner.Normalize(keywords);
            TaskOptions options = new TaskOptions();
            options.LibraryRoot = scan.Root;
            options.Recursive = recursive;
            options.SaveDirectory = saveDir == null ? "" : PathUtil.NormalizeDirectory(saveDir);
            options.Action = action;
            options.Match = mode;
            options.Conflict = conflict;
            options.ClassifyByKeyword = classify;
            options.Keywords = km.Keywords;

            List<ResultRow> streamed = new List<ResultRow>();
            SearchTask task = new SearchTask(options, scan.Files);
            TaskSummary summary = task.Run(null, delegate(ResultRow r) { streamed.Add(r); }, null);
            AssertEqual(summary.Rows.Count, streamed.Count, "streamed rows equal returned rows");
            return summary;
        }

        private static int CountKind(TaskSummary summary, ResultKind kind)
        {
            int n = 0;
            foreach (ResultRow r in summary.Rows) if (r.Kind == kind) n++;
            return n;
        }

        private static void TestKeywordCleaner()
        {
            string text = "  报告1  \r\n报告2\r\n\r\n报告1\r\n\t报告3\n";
            KeywordNormalization k = KeywordCleaner.Normalize(text);
            AssertEqual(3, k.Keywords.Length, "keyword count");
            AssertEqual("报告1", k.Keywords[0], "first keyword");
            AssertEqual("报告3", k.Keywords[2], "third keyword");
            AssertEqual(1, k.DuplicateCount, "duplicate count");
            AssertEqual(2, k.TrimmedLineCount, "trimmed line count");
            AssertEqual(2, k.EmptyLineCount, "empty line count");
            AssertEqual("报告1" + Environment.NewLine + "报告2" + Environment.NewLine + "报告3", k.CleanedText, "cleaned text");

            KeywordNormalization c = KeywordCleaner.Normalize("Alpha\nalpha\nALPHA\n\uFEFF beta ");
            AssertEqual(2, c.Keywords.Length, "case-insensitive keyword de-duplication");
            AssertEqual("beta", c.Keywords[1], "BOM and whitespace trimmed");
            AssertEqual(2, c.DuplicateCount, "case-insensitive duplicate count");

            string rawText = "  Alpha  \r\nalpha\r\nalpha\r\n  \r\nBeta ";
            KeywordNormalization raw = KeywordCleaner.ForSearch(rawText, false);
            AssertEqual(4, raw.Keywords.Length, "auto-clean off keeps duplicates and surrounding spaces");
            AssertEqual("  Alpha  ", raw.Keywords[0], "leading/trailing spaces preserved when auto-clean is off");
            AssertEqual("alpha", raw.Keywords[1], "duplicate entry preserved when auto-clean is off");
            AssertEqual("Beta ", raw.Keywords[3], "second duplicate preserved when auto-clean is off");
            AssertEqual(rawText, raw.CleanedText, "auto-clean off does not rewrite the list text");

            KeywordNormalization auto = KeywordCleaner.ForSearch(rawText, true);
            AssertEqual(2, auto.Keywords.Length, "auto-clean on removes duplicates and trims spaces");
            AssertEqual("Alpha", auto.Keywords[0], "auto-clean result first keyword");
            AssertEqual("Beta", auto.Keywords[1], "auto-clean result second keyword");
        }

        private static void TestPathUtil()
        {
            AssertEqual("团队_报告_", PathUtil.SafeFolderName("团队:报告?"), "invalid characters replaced");
            AssertEqual("_", PathUtil.SafeFolderName(".."), "parent traversal neutralised");
            AssertEqual("_CON", PathUtil.SafeFolderName("CON"), "reserved device name prefixed");
            AssertEqual("_con.txt", PathUtil.SafeFolderName("con.txt"), "reserved device name with extension prefixed");
            AssertTrue(PathUtil.SafeFolderName("a/b\\c").IndexOf('/') < 0 && PathUtil.SafeFolderName("a/b\\c").IndexOf('\\') < 0, "folder name has no separators");
            string dir = NewCase("unique");
            Put(dir, "foo.txt", "a");
            Put(dir, "foo (1).txt", "b");
            AssertEqual(Path.Combine(dir, "foo (2).txt"), PathUtil.GetUniquePath(Path.Combine(dir, "foo.txt")), "unique path");
            AssertTrue(PathUtil.IsStrictlyUnder(Path.Combine(dir, "sub", "x.txt"), dir), "strictly under");
            AssertTrue(!PathUtil.IsStrictlyUnder(dir, dir), "not strictly under itself");
        }

        private static void TestScanner()
        {
            string root = Path.Combine(NewCase("scan"), "root");
            Put(root, "报告1.pdf", "1");
            Put(root, "mixed.TXT", "2");
            Put(root, "noext", "3");
            Put(root, "sub/报告2.PDF", "4");
            Put(root, "sub/deep/report.PDF", "5");
            Put(root, "sub/deep/CONSOLE.LOG", "6");

            LibraryScanResult top = LibraryScanner.Scan(root, false, null, null, null);
            AssertEqual(3, top.Files.Count, "top-level file count");
            AssertEqual(1, top.DirectoryCount, "top-level directory count");
            LibraryScanResult all = LibraryScanner.Scan(root, true, null, null, null);
            AssertEqual(6, all.Files.Count, "recursive file count");
            AssertEqual(3, all.DirectoryCount, "recursive directory count");
            AssertEqual("mixed.TXT", all.Files[0].Name, "files are sorted by full path");
            AssertEqual(".TXT", all.Files[0].Extension, "extension parsed");

            bool threw = false;
            try { LibraryScanner.Scan(Path.Combine(root, "missing"), true, null, null, null); }
            catch (DirectoryNotFoundException) { threw = true; }
            AssertTrue(threw, "missing root throws DirectoryNotFoundException");
        }

        private static void TestSaveLocationMemory()
        {
            string dir = NewCase("save-location-memory");
            string memoryPath = Path.Combine(dir, "nested", "last-save-directory.txt");
            SaveDirectoryMemoryStore store = new SaveDirectoryMemoryStore(memoryPath);
            AssertEqual("", store.Load(), "empty save-location memory starts empty");

            string folder = Path.Combine(dir, "D 盘", "整理结果");
            Directory.CreateDirectory(folder);
            AssertTrue(store.Save(folder), "save-location save returns true");
            AssertEqual(folder, store.Load(), "saved destination folder round-trips");

            AssertTrue(store.Clear(), "save-location clear returns true");
            AssertEqual("", store.Load(), "cleared save-location memory is empty");
            AssertTrue(store.Clear(), "clearing empty save-location memory is harmless");
        }

        private static void TestLibraryMemory()
        {
            string dir = NewCase("library-memory");
            string memoryPath = Path.Combine(dir, "nested", "last-library.txt");
            LibraryMemoryStore store = new LibraryMemoryStore(memoryPath);
            AssertTrue(store.Load() == null, "empty memory starts as null");

            string folder = Path.Combine(dir, "我的资料");
            Directory.CreateDirectory(folder);
            AssertTrue(store.Save(folder, true), "save returns true");
            LibraryMemory first = store.Load();
            AssertTrue(first != null, "memory loads after save");
            AssertEqual(folder, first.Path, "stored folder path");
            AssertTrue(first.Recursive, "stored recursive flag");

            AssertTrue(store.Save(folder, false), "overwrite memory");
            LibraryMemory second = store.Load();
            AssertTrue(second != null && !second.Recursive, "recursive flag can be turned off");

            File.WriteAllText(memoryPath, "not a valid memory file", new UTF8Encoding(false));
            AssertTrue(store.Load() == null, "corrupt memory is ignored");
            AssertTrue(store.Clear(), "clear returns true");
            AssertTrue(store.Load() == null, "cleared memory is gone");
            AssertTrue(store.Clear(), "clearing an already empty memory is harmless");
        }

        private static void TestConflictPolicyMemory()
        {
            string dir = NewCase("conflict-policy-memory");
            string memoryPath = Path.Combine(dir, "nested", "conflict-policy.txt");
            ConflictPolicyMemoryStore store = new ConflictPolicyMemoryStore(memoryPath);
            AssertTrue(store.Load() == null, "empty conflict memory starts as null");

            AssertTrue(store.Save(ConflictPolicy.Skip), "save skip policy returns true");
            AssertEqual(ConflictPolicy.Skip, store.Load(), "skip policy round-trips");
            AssertTrue(store.Save(ConflictPolicy.Overwrite), "overwrite policy can be stored");
            AssertEqual(ConflictPolicy.Overwrite, store.Load(), "overwrite policy round-trips");
            AssertTrue(store.Save(ConflictPolicy.AutoRename), "auto-rename policy can be stored");
            AssertEqual(ConflictPolicy.AutoRename, store.Load(), "auto-rename policy round-trips");

            File.WriteAllText(memoryPath, "not-a-policy", new UTF8Encoding(false));
            AssertTrue(store.Load() == null, "unknown policy text is ignored");
            AssertTrue(store.Clear(), "clear returns true");
            AssertTrue(store.Load() == null, "cleared conflict memory is gone");
        }

        private static void TestExactCopyClassified()
        {
            string c = NewCase("exact-copy");
            string root = Path.Combine(c, "root");
            string dest = Path.Combine(c, "dest");
            Put(root, "alpha.pdf", "A1");
            Put(root, "alpha.txt", "A2");
            Put(root, "beta.txt", "B1");
            Put(root, "sub/alpha.pdf", "A3");
            Put(root, "sub/deep/beta.txt", "B2");
            TaskSummary s = Execute(root, true, "alpha\r\nbeta\r\nmissing", FileAction.Copy, MatchMode.ExactName, ConflictPolicy.AutoRename, dest, true);
            AssertEqual(6, s.Rows.Count, "row count");
            AssertEqual(5, s.SuccessCount, "success count");
            AssertEqual(1, s.NotFoundCount, "not found count");
            AssertEqual(0, s.FailedCount, "no failures");
            AssertTrue(File.Exists(Path.Combine(dest, "alpha", "alpha.pdf")), "alpha pdf copied to alpha folder");
            AssertTrue(File.Exists(Path.Combine(dest, "alpha", "alpha.txt")), "alpha txt copied to alpha folder");
            AssertTrue(File.Exists(Path.Combine(dest, "alpha", "alpha (1).pdf")), "second alpha pdf auto renamed");
            AssertTrue(File.Exists(Path.Combine(dest, "beta", "beta.txt")), "first beta copied");
            AssertTrue(File.Exists(Path.Combine(dest, "beta", "beta (1).txt")), "second beta auto renamed");
            AssertEqual("A1", File.ReadAllText(Path.Combine(dest, "alpha", "alpha.pdf")), "content preserved");
            AssertTrue(File.Exists(Path.Combine(root, "alpha.pdf")) && File.Exists(Path.Combine(root, "sub", "deep", "beta.txt")), "copy keeps sources");
            AssertTrue(s.Rows[5].Kind == ResultKind.NotFound && s.Rows[5].Keyword == "missing", "missing row at end");
        }

        private static void TestContainsCopyDeduplicated()
        {
            string c = NewCase("contains-copy-dedupe");
            string root = Path.Combine(c, "root");
            string dest = Path.Combine(c, "dest");
            Put(root, "alpha-one.txt", "1");
            Put(root, "alpha-two.txt", "2");
            Put(root, "sub/beta-alpha.txt", "3");
            Put(root, "sub/beta.txt", "4");
            Put(root, "gamma.txt", "5");
            TaskSummary s = Execute(root, true, "alpha\nbeta", FileAction.Copy, MatchMode.ContainsName, ConflictPolicy.AutoRename, dest, false);
            AssertEqual(4, s.SuccessCount, "success count");
            AssertEqual(1, s.SkippedCount, "shared file is skipped");
            AssertEqual(0, s.FailedCount, "no failures");
            AssertTrue(File.Exists(Path.Combine(dest, "alpha-one.txt")), "first target exists");
            AssertTrue(File.Exists(Path.Combine(dest, "beta-alpha.txt")), "shared file exists");
            AssertTrue(File.Exists(Path.Combine(dest, "beta.txt")), "second unique file exists");
            AssertTrue(!File.Exists(Path.Combine(dest, "beta-alpha (1).txt")), "shared file is not copied twice");
            AssertEqual(1, CountKind(s, ResultKind.Skipped), "one skipped row");
        }

        private static void TestContainsCopyClassified()
        {
            string c = NewCase("contains-copy-classified");
            string root = Path.Combine(c, "root");
            string dest = Path.Combine(c, "dest");
            Put(root, "alpha-one.txt", "1");
            Put(root, "alpha-two.txt", "2");
            Put(root, "sub/beta-alpha.txt", "3");
            Put(root, "sub/beta.txt", "4");
            TaskSummary s = Execute(root, true, "alpha\nbeta", FileAction.Copy, MatchMode.ContainsName, ConflictPolicy.AutoRename, dest, true);
            AssertEqual(5, s.SuccessCount, "each keyword folder gets its copies");
            AssertEqual(0, s.SkippedCount, "same file may be copied to different keyword folders");
            AssertTrue(File.Exists(Path.Combine(dest, "alpha", "beta-alpha.txt")), "alpha folder contains shared file");
            AssertTrue(File.Exists(Path.Combine(dest, "beta", "beta-alpha.txt")), "beta folder contains shared file");
            AssertEqual("3", File.ReadAllText(Path.Combine(dest, "beta", "beta-alpha.txt")), "content preserved");
        }

        private static void TestConflictPolicies()
        {
            string c = NewCase("conflicts");
            string root = Path.Combine(c, "root");
            Put(root, "alpha.txt", "NEW");

            string skipDest = Path.Combine(c, "skip");
            Put(skipDest, "alpha.txt", "OLD");
            TaskSummary skip = Execute(root, false, "alpha", FileAction.Copy, MatchMode.ExactName, ConflictPolicy.Skip, skipDest, false);
            AssertEqual(1, skip.SkippedCount, "skip policy skips");
            AssertEqual("OLD", File.ReadAllText(Path.Combine(skipDest, "alpha.txt")), "skip preserves existing file");

            string renameDest = Path.Combine(c, "rename");
            Put(renameDest, "alpha.txt", "OLD");
            Put(renameDest, "alpha (1).txt", "OLDER");
            TaskSummary rename = Execute(root, false, "alpha", FileAction.Copy, MatchMode.ExactName, ConflictPolicy.AutoRename, renameDest, false);
            AssertEqual(1, rename.SuccessCount, "rename policy copies");
            AssertEqual(Path.Combine(renameDest, "alpha (2).txt"), rename.Rows[0].TargetPath, "rename chooses next free name");
            AssertEqual("NEW", File.ReadAllText(Path.Combine(renameDest, "alpha (2).txt")), "renamed file content");
            AssertEqual("OLD", File.ReadAllText(Path.Combine(renameDest, "alpha.txt")), "existing file untouched by rename");

            string overwriteDest = Path.Combine(c, "overwrite");
            Put(overwriteDest, "alpha.txt", "OLD");
            TaskSummary overwrite = Execute(root, false, "alpha", FileAction.Copy, MatchMode.ExactName, ConflictPolicy.Overwrite, overwriteDest, false);
            AssertEqual(1, overwrite.SuccessCount, "overwrite policy copies");
            AssertEqual("NEW", File.ReadAllText(Path.Combine(overwriteDest, "alpha.txt")), "overwrite replaces existing file");
            AssertEqual("NEW", File.ReadAllText(Path.Combine(root, "alpha.txt")), "source unchanged after copy");
        }

        private static void TestExactWithExtension()
        {
            string c = NewCase("exact-ext");
            string root = Path.Combine(c, "root");
            string dest = Path.Combine(c, "dest");
            Put(root, "beta.txt", "root beta");
            Put(root, "sub/beta.txt", "sub beta");
            Put(root, "alpha.pdf", "alpha");
            Put(root, "alpha.txt", "alpha text");
            TaskSummary s = Execute(root, true, "beta.txt\nalpha.PDF\nalpha\nmissing.txt", FileAction.Copy, MatchMode.ExactNameAndExtension, ConflictPolicy.AutoRename, dest, false);
            AssertEqual(3, s.SuccessCount, "three success rows");
            AssertEqual(2, s.NotFoundCount, "keywords without a matching full name are not found");
            AssertTrue(File.Exists(Path.Combine(dest, "beta.txt")), "first beta.txt copied");
            AssertTrue(File.Exists(Path.Combine(dest, "beta (1).txt")), "second beta.txt auto renamed");
            AssertTrue(File.Exists(Path.Combine(dest, "alpha.pdf")), "case-insensitive full name matched");
            AssertTrue(!File.Exists(Path.Combine(dest, "alpha.txt")), "alpha.txt is not included in alpha.PDF match");
        }

        private static void TestMoveOverlap()
        {
            string c = NewCase("move-overlap");
            string root = Path.Combine(c, "root");
            string dest = Path.Combine(c, "dest");
            Put(root, "alpha.txt", "a");
            Put(root, "alpha-notes.txt", "b");
            Put(root, "sub/alpha.md", "c");
            TaskSummary s = Execute(root, true, "alpha\nnotes", FileAction.Move, MatchMode.ContainsName, ConflictPolicy.AutoRename, dest, false);
            AssertEqual(3, s.SuccessCount, "three moved");
            AssertEqual(1, s.SkippedCount, "overlapping notes keyword skipped");
            AssertTrue(!File.Exists(Path.Combine(root, "alpha.txt")), "alpha.txt source removed");
            AssertTrue(!File.Exists(Path.Combine(root, "alpha-notes.txt")), "alpha-notes source removed");
            AssertTrue(!File.Exists(Path.Combine(root, "sub", "alpha.md")), "nested alpha source removed");
            AssertTrue(File.Exists(Path.Combine(dest, "alpha.txt")) && File.Exists(Path.Combine(dest, "alpha-notes.txt")) && File.Exists(Path.Combine(dest, "alpha.md")), "moved files at destination");

            string c2 = NewCase("move-classified");
            string root2 = Path.Combine(c2, "root");
            string dest2 = Path.Combine(c2, "dest");
            Put(root2, "alpha-beta.txt", "x");
            TaskSummary s2 = Execute(root2, false, "alpha\nbeta", FileAction.Move, MatchMode.ContainsName, ConflictPolicy.AutoRename, dest2, true);
            AssertEqual(1, s2.SuccessCount, "file moves once for destructive action");
            AssertEqual(1, s2.SkippedCount, "second keyword skipped for destructive action");
            AssertTrue(File.Exists(Path.Combine(dest2, "alpha", "alpha-beta.txt")), "moved into first keyword folder");
            AssertTrue(!Directory.Exists(Path.Combine(dest2, "beta")), "second folder is not populated");
        }

        private static void TestDeleteOverlap()
        {
            string c = NewCase("delete-overlap");
            string root = Path.Combine(c, "root");
            Put(root, "alpha-beta.txt", "a");
            Put(root, "alpha.txt", "b");
            Put(root, "sub/beta.txt", "c");
            TaskSummary s = Execute(root, true, "alpha\nbeta", FileAction.Delete, MatchMode.ContainsName, ConflictPolicy.AutoRename, "", false);
            AssertEqual(3, s.SuccessCount, "three files deleted");
            AssertEqual(1, s.SkippedCount, "overlap skips second delete");
            AssertEqual(0, s.FailedCount, "no failure");
            AssertTrue(Directory.GetFiles(root, "*", SearchOption.AllDirectories).Length == 0, "all matched files are gone");
        }

        private static void TestContainsCorrectness()
        {
            string c = NewCase("contains-correctness");
            string root = Path.Combine(c, "root");
            Put(root, "ushers.txt", "");
            Put(root, "she.txt", "");
            Put(root, "hero.txt", "");
            Put(root, "his.txt", "");
            LibraryScanResult scan = LibraryScanner.Scan(root, false, null, null, null);
            string[] keywords = new string[] { "he", "she", "his", "hers" };
            FileMatcher matcher = new FileMatcher(scan.Files, keywords, MatchMode.ContainsName);
            AssertEqual(3, matcher.Find(0).Count, "he matches 3");
            AssertEqual(2, matcher.Find(1).Count, "she matches 2");
            AssertEqual(1, matcher.Find(2).Count, "his matches 1");
            AssertEqual(1, matcher.Find(3).Count, "hers matches 1");

            Random random = new Random(20261226);
            string[] pieces = new string[] { "报", "告", "alpha", "beta", "gamma", "_", "项目", "2026", "x", "xy", "xyz", "pdf", "." };
            List<FileEntry> files = new List<FileEntry>();
            for (int i = 0; i < 300; i++)
            {
                string stem = "";
                int n = random.Next(1, 5);
                for (int j = 0; j < n; j++) stem += pieces[random.Next(pieces.Length)];
                FileEntry f = new FileEntry();
                f.Name = stem + ".txt";
                f.BaseName = stem;
                f.FullPath = Path.Combine(root, i.ToString("000") + "_" + f.Name);
                f.Extension = ".txt";
                f.LowerName = f.Name.ToLowerInvariant();
                f.LowerBaseName = stem.ToLowerInvariant();
                files.Add(f);
            }
            string[] queryTexts = new string[] { "alpha", "报告", "BE", "xy", "x", "项目", "2026", "z", "gamma", "ta", "_", "pdf" };
            HashSet<string> unique = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<string> queryList = new List<string>();
            foreach (string q in queryTexts) if (unique.Add(q)) queryList.Add(q);
            FileMatcher fm = new FileMatcher(files, queryList.ToArray(), MatchMode.ContainsName);
            for (int qi = 0; qi < queryList.Count; qi++)
            {
                int naive = 0;
                foreach (FileEntry f in files) if (f.BaseName.IndexOf(queryList[qi], StringComparison.OrdinalIgnoreCase) >= 0) naive++;
                AssertEqual(naive, fm.Find(qi).Count, "Aho count equals naive for keyword " + queryList[qi]);
            }
        }

        private static void TestCancellation()
        {
            string c = NewCase("cancel");
            string root = Path.Combine(c, "root");
            string dest = Path.Combine(c, "dest");
            Put(root, "alpha.txt", "a");
            Put(root, "alpha2.txt", "extra");
            Put(root, "beta.txt", "b");
            KeywordNormalization km = KeywordCleaner.Normalize("alpha\nbeta");
            TaskOptions o = new TaskOptions();
            o.LibraryRoot = root;
            o.SaveDirectory = dest;
            o.Action = FileAction.Copy;
            o.Match = MatchMode.ContainsName;
            o.Conflict = ConflictPolicy.AutoRename;
            o.Keywords = km.Keywords;
            LibraryScanResult scan = LibraryScanner.Scan(root, false, null, null, null);
            bool stop = false;
            SearchTask task = new SearchTask(o, scan.Files);
            TaskSummary s = task.Run(delegate { return stop; }, delegate(ResultRow r) { stop = true; }, null);
            AssertTrue(s.Cancelled, "summary is marked cancelled");
            AssertEqual(1, s.Rows.Count, "only first row processed");
            AssertEqual(0, s.ProcessedKeywords, "cancelled keyword not counted as completed");
            AssertTrue(s.FinishedAt >= s.StartedAt, "finished timestamp exists");
            AssertTrue(File.Exists(Path.Combine(dest, "alpha.txt")), "first copy completed before cancellation");
            AssertTrue(!File.Exists(Path.Combine(dest, "alpha2.txt")), "second match in same keyword not copied after cancellation");
            AssertTrue(!File.Exists(Path.Combine(dest, "beta.txt")), "later keyword not processed after cancellation");
        }

        private static void TestSameSourceDestination()
        {
            string c = NewCase("same-source-dest");
            string root = Path.Combine(c, "root");
            Put(root, "alpha.txt", "a");
            TaskSummary s = Execute(root, false, "alpha", FileAction.Copy, MatchMode.ExactName, ConflictPolicy.AutoRename, root, false);
            AssertEqual(1, s.SkippedCount, "copy to same directory is skipped");
            AssertTrue(!File.Exists(Path.Combine(root, "alpha (1).txt")), "no accidental duplicate created");
            TaskSummary m = Execute(root, false, "alpha", FileAction.Move, MatchMode.ExactName, ConflictPolicy.AutoRename, root, false);
            AssertEqual(1, m.SkippedCount, "move already in place is skipped");
            AssertTrue(File.Exists(Path.Combine(root, "alpha.txt")), "source stays in place");
        }

        private static void TestLogExport()
        {
            string c = NewCase("exports");
            string root = Path.Combine(c, "root");
            string dest = Path.Combine(c, "dest");
            Put(root, "alpha.txt", "a");
            TaskSummary s = Execute(root, false, "alpha\nmissing", FileAction.Copy, MatchMode.ExactName, ConflictPolicy.AutoRename, dest, false);
            string txt = Path.Combine(c, "run.txt");
            string csv = Path.Combine(c, "rows.csv");
            LogExporter.WriteLog(txt, s);
            LogExporter.WriteCsv(csv, s);
            string txtBody = File.ReadAllText(txt, Encoding.UTF8);
            string csvBody = File.ReadAllText(csv, Encoding.UTF8);
            AssertTrue(txtBody.Contains("操作方式：复制") && txtBody.Contains("匹配方式：文件名相同") && txtBody.Contains("missing"), "log includes options and keywords");
            AssertTrue(csvBody.StartsWith("编号,匹配词,文件名,状态,保存位置,说明\r\n") || csvBody.StartsWith("编号,匹配词,文件名,状态,保存位置,说明\n"), "csv header starts correctly");
            AssertTrue(csvBody.Contains("未找到") && csvBody.Contains("已复制"), "csv includes both results");
            AssertEqual("\"a,b\"", LogExporter.Csv("a,b"), "csv comma escaping");
            AssertEqual("\"a\"\"b\"", LogExporter.Csv("a\"b"), "csv quote escaping");
            AssertEqual(3, File.ReadAllLines(csv, Encoding.UTF8).Length, "csv has header + 2 rows");
        }
    }
}
