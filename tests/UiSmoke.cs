using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using ListQuickFind;
using ListQuickFind.Core;
using ListQuickFind.UI;

namespace ListQuickFind.Tests
{
    internal static class UiSmoke
    {
        private static string _workspace;
        private static string _temp;
        private static Exception _lastThreadException;

        [STAThread]
        private static int Main(string[] args)
        {
            try { return Run(args); }
            catch (Exception ex)
            {
                try { File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ui-exception.log"), ex.ToString()); } catch { }
                Console.WriteLine("UI TEST EXCEPTION: " + ex.GetType().FullName);
                Console.WriteLine(ex.Message);
                Console.WriteLine(ex.StackTrace);
                if (ex.InnerException != null)
                {
                    Console.WriteLine("INNER: " + ex.InnerException.GetType().FullName + ": " + ex.InnerException.Message);
                    Console.WriteLine(ex.InnerException.StackTrace);
                }
                return 2;
            }
        }

        private static int Run(string[] args)
        {
            Console.OutputEncoding = new UTF8Encoding(false);
            _workspace = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ".."));
            _temp = Path.Combine(Path.GetTempPath(), "ListQuickFindUiSmoke_" + Guid.NewGuid().ToString("N"));
            string root = Path.Combine(_temp, "文件库");
            string dest = Path.Combine(_temp, "查找后存放");
            Directory.CreateDirectory(root);
            Directory.CreateDirectory(dest);
            Put(root, "项目报告-华东.pdf", "east");
            Put(root, "项目报告-华南.pdf", "south");
            Put(root, "项目报告-华北.docx", "north");
            Put(root, "发票_001.pdf", "invoice");
            Put(root, "说明.txt", "readme");
            Put(root, "子目录/项目报告-存档.pdf", "archive");
            Put(root, "子目录/合同_2026.pdf", "contract");
            Put(root, "子目录/更深/项目报告-附件.txt", "attach");
            Put(root, "子目录/更深/logo.png", "logo");
            Put(dest, "发票_001.pdf", "OLD-TARGET");
            Put(dest, "发票/发票_001.pdf", "OLD-CLASSIFIED-TARGET");
            File.WriteAllText(Path.Combine(_temp, "清单.txt"), " 项目报告 \r\n合同\r\n发票\r\n不存在的文件\r\n项目报告\r\n\r\n", new UTF8Encoding(true));

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e)
            {
                _lastThreadException = e.Exception;
                try { File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ui-thread-exception.log"), e.Exception.ToString()); } catch { }
            };
            AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
            {
                try { File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ui-unhandled-exception.log"), Convert.ToString(e.ExceptionObject)); } catch { }
            };
            string shotDir = Path.Combine(_workspace, "screenshots");
            Directory.CreateDirectory(shotDir);
            string memoryPath = Path.Combine(_temp, "last-library.txt");
            LibraryMemoryStore memoryStore = new LibraryMemoryStore(memoryPath);
            string saveMemoryPath = Path.Combine(_temp, "last-save-directory.txt");
            SaveDirectoryMemoryStore saveMemoryStore = new SaveDirectoryMemoryStore(saveMemoryPath);
            string conflictMemoryPath = Path.Combine(_temp, "conflict-policy.txt");
            ConflictPolicyMemoryStore conflictMemoryStore = new ConflictPolicyMemoryStore(conflictMemoryPath);

            MainForm form = new MainForm(false, memoryPath, saveMemoryPath, conflictMemoryPath);
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(30, 30);
            form.Show();
            // Application.Run installs this context in the shipped app. The harness pumps DoEvents manually,
            // so install it explicitly to keep BackgroundWorker callbacks on the UI thread like the real app.
            SynchronizationContext.SetSynchronizationContext(new FormSyncContext(form));
            Pump(500);
            CheckLibraryBarLayout(form);
            Shot(form, Path.Combine(shotDir, "01-initial.png"));
            Console.WriteLine("initial screenshot saved; client=" + form.ClientSize);
            Console.WriteLine("sync context before search: " + (SynchronizationContext.Current == null ? "null" : SynchronizationContext.Current.GetType().FullName));

            Size oldSize = form.Size;
            form.Size = new Size(1120, 760);
            Pump(350);
            CheckLibraryBarLayout(form);
            Shot(form, Path.Combine(shotDir, "07-small-window.png"));
            form.Size = oldSize;
            Pump(350);

            using (FolderPickerDialog picker = new FolderPickerDialog(
                "选择文件库", "点击进入文件夹；在右上角选择加载范围，再点击下方按钮确认。", root, true, true))
            {
                picker.StartPosition = FormStartPosition.Manual;
                picker.Location = new Point(70, 70);
                picker.Show(form);
                Pump(450);
                string pickerStart = (string)GetField(picker, "_currentPath");
                ListBox pickerFolders = (ListBox)GetField(picker, "_folderList");
                OptionGroup scope = (OptionGroup)GetField(picker, "_scopeGroup");
                Console.WriteLine("picker start=" + pickerStart + " subfolders=" + pickerFolders.Items.Count + " scope=" + scope.SelectedIndex);
                if (!PathUtil.PathEquals(pickerStart, root)) throw new Exception("Picker did not open at the supplied folder");
                if (pickerFolders.Items.Count != 1) throw new Exception("Picker expected one subfolder in fixture root, got " + pickerFolders.Items.Count);
                if (scope.SelectedIndex != 1) throw new Exception("Picker recursive preset was not shown");
                Shot(picker, Path.Combine(shotDir, "09-picker-library.png"));

                pickerFolders.SelectedIndex = 0;
                Pump(150);
                string chosen = (string)GetField(picker, "_selectedFolderPath");
                if (!PathUtil.PathEquals(chosen, Path.Combine(root, "子目录"))) throw new Exception("Selecting a folder row did not update picker selection: " + chosen);
                Shot(picker, Path.Combine(shotDir, "10-picker-folder-selected.png"));

                bool navigated = (bool)InvokePrivate(picker, "NavigateTo", Path.Combine(root, "子目录"), true);
                Pump(200);
                if (!navigated || !PathUtil.PathEquals((string)GetField(picker, "_currentPath"), Path.Combine(root, "子目录"))) throw new Exception("Picker could not enter a subfolder");
                if (((ListBox)GetField(picker, "_folderList")).Items.Count != 1) throw new Exception("Picker nested folder listing is unexpected");
                int beforeBack = (int)GetField(picker, "_historyIndex");
                InvokePrivate(picker, "GoBack");
                Pump(200);
                if ((int)GetField(picker, "_historyIndex") != beforeBack - 1 || !PathUtil.PathEquals((string)GetField(picker, "_currentPath"), root)) throw new Exception("Picker Back did not return to the previous folder");

                pickerFolders = (ListBox)GetField(picker, "_folderList");
                pickerFolders.SelectedIndex = 0;
                scope.SelectedIndex = 0;
                Pump(100);
                InvokePrivate(picker, "AcceptSelection");
                Pump(200);
                if (picker.DialogResult != DialogResult.OK) throw new Exception("Picker did not return OK");
                if (!PathUtil.PathEquals(picker.SelectedPath, Path.Combine(root, "子目录"))) throw new Exception("Picker returned wrong selected path: " + picker.SelectedPath);
                if (picker.Recursive) throw new Exception("Picker top-level scope should have set Recursive=false");
                Console.WriteLine("picker accepted: " + picker.SelectedPath + " recursive=" + picker.Recursive);
            }

            SettingsCard preSettings = (SettingsCard)GetField(form, "_settings");
            KeywordCard preKeywords = (KeywordCard)GetField(form, "_keywordCard");
            ModernButton libraryButton = (ModernButton)GetField(form, "_openFolderButton");
            InvokePrivate(form, "LoadLibraryAsync", root, true);
            if (!(bool)GetField(form, "_loading")) throw new Exception("Library scan should be running immediately after start");
            if (!libraryButton.Enabled) throw new Exception("The library button must remain clickable while a scan is running");
            if (preKeywords.ListField.Inner.ReadOnly) throw new Exception("The keyword list must remain editable while a scan is running");
            if (!preSettings.ActionGroup.Enabled) throw new Exception("Settings must remain editable while a scan is running");
            if (preSettings.StartButton.Enabled) throw new Exception("Start should pause while the library is scanning");

            // Replace the in-flight scan before it finishes. Late progress/completion from the old
            // request must be ignored, so the final library is the top-level view of 子目录 (2 files).
            InvokePrivate(form, "LoadLibraryAsync", Path.Combine(root, "子目录"), false);
            WaitUntil(delegate { return !(bool)GetField(form, "_loading"); }, 15000);
            int subCount = ((System.Collections.ICollection)GetField(form, "_libraryFiles")).Count;
            if (subCount != 2 || !PathUtil.PathEquals((string)GetField(form, "_libraryRoot"), Path.Combine(root, "子目录"))) throw new Exception("Reselecting while loading did not replace the scan; files=" + subCount);
            Console.WriteLine("nonblocking reselect check passed; replaced library files=" + subCount);

            InvokePrivate(form, "LoadLibraryAsync", root, true);
            WaitUntil(delegate { return !(bool)GetField(form, "_loading"); }, 15000);
            Pump(250);
            Shot(form, Path.Combine(shotDir, "02-library-loaded.png"));
            Console.WriteLine("library loaded; files=" + ((System.Collections.ICollection)GetField(form, "_libraryFiles")).Count);
            LibraryMemory remembered = memoryStore.Load();
            if (remembered == null || !PathUtil.PathEquals(remembered.Path, root) || !remembered.Recursive) throw new Exception("The loaded library was not saved to memory correctly");
            if (!(bool)GetField(form, "_libraryRemembered")) throw new Exception("MainForm did not mark the library as remembered");
            Label loadedMetaLabel = (Label)GetField(form, "_libraryMetaLabel");
            if (!loadedMetaLabel.Text.Contains("已记住") || !loadedMetaLabel.Text.Contains("Ctrl+O")) throw new Exception("Remembered library cue is missing from the UI: " + loadedMetaLabel.Text);

            SettingsCard settings = (SettingsCard)GetField(form, "_settings");
            KeywordCard keywordCard = (KeywordCard)GetField(form, "_keywordCard");
            ResultsCard resultsCard = (ResultsCard)GetField(form, "_results");

            // Use the real Import text path with a UTF-8 BOM file, then adjust controls via the same events a click raises.
            InvokePrivate(form, "ImportKeywordsFromFile", Path.Combine(_temp, "清单.txt"), false);
            Pump(300);
            settings.SavePath = dest;
            settings.MatchGroup.SelectedIndex = 1;      // 包含文件名
            settings.ActionGroup.SelectedIndex = 0;      // 复制
            settings.ClassifySwitch.Checked = true;      // 关键字分类存储
            settings.ConflictCombo.SelectedIndex = 2;    // 先选「跳过」验证记忆
            Pump(350);
            if (!PathUtil.PathEquals(saveMemoryStore.Load(), dest)) throw new Exception("Choosing a save location did not update save-location memory");
            if (conflictMemoryStore.Load() != ConflictPolicy.Skip) throw new Exception("Choosing a conflict policy did not update conflict-policy memory");
            using (MainForm restoreProbe = new MainForm(false, memoryPath, saveMemoryPath, conflictMemoryPath))
            {
                SettingsCard probeSettings = (SettingsCard)GetField(restoreProbe, "_settings");
                if (!PathUtil.PathEquals(probeSettings.SavePath, dest)) throw new Exception("A new window did not prefill the remembered save location");
                if (probeSettings.ConflictCombo.SelectedIndex != 2) throw new Exception("A new window did not restore the remembered conflict policy");
            }
            settings.ConflictCombo.SelectedIndex = 0;    // 自动重命名，用于主流程的自动改名校验
            Pump(100);
            if (conflictMemoryStore.Load() != ConflictPolicy.AutoRename) throw new Exception("Changing the conflict policy did not update conflict-policy memory");
            Shot(form, Path.Combine(shotDir, "03-ready-to-run.png"));
            Console.WriteLine("ready screenshot saved; keywordCount=" + keywordCard.ListField.Inner.Text.Length + " chars; dest=" + settings.SavePath);

            InvokePrivate(form, "StartSearch");
            WaitUntil(delegate { return !(bool)GetField(form, "_busy"); }, 20000);
            Pump(400);
            TaskSummary summary = (TaskSummary)GetField(form, "_lastSummary");
            if (summary == null) throw new Exception("No summary after UI run");
            Console.WriteLine("run finished: rows=" + summary.Rows.Count + " success=" + summary.SuccessCount + " notfound=" + summary.NotFoundCount + " skipped=" + summary.SkippedCount + " failed=" + summary.FailedCount + " cancelled=" + summary.Cancelled);
            Shot(form, Path.Combine(shotDir, "04-results.png"));
            ResultsGrid debugGrid = (ResultsGrid)GetField(resultsCard, "_grid");
            Console.WriteLine("grid rows=" + debugGrid.RowCount + " displayed=" + debugGrid.DisplayedRowCount(false) + " first=" + debugGrid.FirstDisplayedScrollingRowIndex + " height=" + debugGrid.Height + " hscroll=" + debugGrid.HorizontalScrollingOffset);
            Console.WriteLine("grid row0height=" + debugGrid.Rows[0].Height + " row7height=" + debugGrid.Rows[debugGrid.RowCount - 1].Height + " current=" + (debugGrid.CurrentCell == null ? "null" : debugGrid.CurrentCell.RowIndex.ToString()));

            if (!File.Exists(Path.Combine(dest, "项目报告", "项目报告-华东.pdf"))) throw new Exception("Classification copy missing");
            if (!File.Exists(Path.Combine(dest, "项目报告", "项目报告-存档.pdf"))) throw new Exception("Nested classification copy missing");
            if (!File.Exists(Path.Combine(dest, "发票", "发票_001 (1).pdf"))) throw new Exception("Auto-renamed copy missing");
            if (!File.Exists(Path.Combine(dest, "发票_001.pdf"))) throw new Exception("Existing target was changed");
            if (File.ReadAllText(Path.Combine(dest, "发票_001.pdf")) != "OLD-TARGET") throw new Exception("Existing root target content was changed");
            if (File.ReadAllText(Path.Combine(dest, "发票", "发票_001 (1).pdf")) != "invoice") throw new Exception("Renamed copy content is wrong");
            Console.WriteLine("results table total=" + resultsCard.TotalCount + " visible=" + resultsCard.VisibleCount);
            if (resultsCard.TotalCount != summary.Rows.Count) throw new Exception("Result table row count " + resultsCard.TotalCount + " does not match summary " + summary.Rows.Count);
            if (summary.SuccessCount != 7 || summary.NotFoundCount != 1) throw new Exception("Unexpected summary counts");

            // Exercise the real table filter via the search field text change.
            FieldBox searchField = (FieldBox)GetField(resultsCard, "_searchField");
            searchField.Inner.Text = "合同";
            Pump(300);
            if (resultsCard.VisibleCount != 1) throw new Exception("Search filter expected 1 visible row, got " + resultsCard.VisibleCount);
            Shot(form, Path.Combine(shotDir, "05-filtered.png"));
            searchField.Inner.Text = "没有这样的一条记录";
            Pump(250);
            if (resultsCard.VisibleCount != 0) throw new Exception("Empty filter state expected");
            Shot(form, Path.Combine(shotDir, "06-filter-empty.png"));
            resultsCard.ResetFilter();
            Pump(200);
            if (resultsCard.VisibleCount != resultsCard.TotalCount) throw new Exception("ResetFilter did not restore rows");

            KeywordNormalization post = KeywordCleaner.Normalize(keywordCard.ListField.Inner.Text);
            if (post.Keywords.Length != 4 || !string.Equals(post.CleanedText, keywordCard.ListField.Inner.Text, StringComparison.Ordinal)) throw new Exception("Keyword list was not normalized after run");

            settings.ActionGroup.SelectedIndex = 2;
            Pump(100);
            if (settings.ClassifySwitch.Enabled || settings.ConflictCombo.Enabled) throw new Exception("Delete mode should disable classification and conflict controls");
            settings.ActionGroup.SelectedIndex = 0;
            Pump(100);
            if (!settings.ClassifySwitch.Enabled || !settings.ConflictCombo.Enabled) throw new Exception("Copy mode should re-enable classification and conflict controls");

            ComboBox filterCombo = (ComboBox)GetField(resultsCard, "_filterCombo");
            filterCombo.SelectedIndex = 2;
            Pump(150);
            if (resultsCard.VisibleCount != 1) throw new Exception("Not-found filter expected 1 row, got " + resultsCard.VisibleCount);
            filterCombo.SelectedIndex = 0;
            Pump(100);

            SwitchCheck autoClean = keywordCard.AutoCleanSwitch;
            if (!autoClean.Checked) throw new Exception("Auto-clean switch should default to on");
            autoClean.Checked = false;
            string rawKeywords = " 项目报告 \r\n项目报告\r\n\r\n合同 ";
            keywordCard.ListField.Inner.Text = rawKeywords;
            Pump(260);
            KeywordNormalization rawPrepared = (KeywordNormalization)InvokePrivate(form, "PrepareKeywords");
            if (rawPrepared.Keywords.Length != 3) throw new Exception("Auto-clean off should keep all three non-empty raw entries, got " + rawPrepared.Keywords.Length);
            if (rawPrepared.Keywords[0] != " 项目报告 ") throw new Exception("Auto-clean off did not preserve surrounding spaces");
            if (keywordCard.ListField.Inner.Text != rawKeywords) throw new Exception("Auto-clean off rewrote the list text");
            autoClean.Checked = true;
            Pump(160);
            KeywordNormalization cleanedKeywords = (KeywordNormalization)InvokePrivate(form, "PrepareKeywords");
            if (cleanedKeywords.Keywords.Length != 2) throw new Exception("Auto-clean on should produce two keywords, got " + cleanedKeywords.Keywords.Length);
            if (cleanedKeywords.Keywords[0] != "项目报告" || cleanedKeywords.Keywords[1] != "合同") throw new Exception("Auto-clean on produced wrong keywords");
            if (keywordCard.ListField.Inner.Text.IndexOf(" 项目报告 ") >= 0) throw new Exception("Auto-clean on did not rewrite the list text");
            autoClean.Checked = false;
            Pump(80);

            InvokePrivate(form, "ClearAllCore");
            Pump(250);
            if ((bool)GetField(form, "_libraryLoaded")) throw new Exception("Clear did not unload the library");
            if (keywordCard.ListField.Inner.Text.Length != 0 || resultsCard.TotalCount != 0 || settings.SavePath.Length != 0 || settings.ActionGroup.SelectedIndex != 0 || settings.ConflictCombo.SelectedIndex != 0) throw new Exception("Clear did not reset UI state");
            if (memoryStore.Load() != null) throw new Exception("Clear did not forget the remembered library");
            if (saveMemoryStore.Load().Length != 0) throw new Exception("Clear did not forget the remembered save location");
            if (conflictMemoryStore.Load() != null) throw new Exception("Clear did not forget the remembered conflict policy");
            if (!keywordCard.AutoCleanSwitch.Checked) throw new Exception("Clear did not reset the auto-clean switch to on");
            Shot(form, Path.Combine(shotDir, "08-after-clear.png"));

            // Export via the same exporter used by the UI button and verify the structured output.
            string logPath = Path.Combine(_temp, "ui-run-log.txt");
            LogExporter.WriteLog(logPath, summary);
            if (!File.ReadAllText(logPath, Encoding.UTF8).Contains("操作方式：复制")) throw new Exception("Log export missing options");

            form.Close();
            Pump(200);
            try { Directory.Delete(_temp, true); } catch { }
            Console.WriteLine("UI smoke test passed");
            return 0;
        }

        private static void Put(string root, string relative, string content)
        {
            string path = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, content, new UTF8Encoding(false));
        }

        private static void CheckLibraryBarLayout(MainForm form)
        {
            Label path = (Label)GetField(form, "_libraryPathLabel");
            Label meta = (Label)GetField(form, "_libraryMetaLabel");
            ModernButton[] buttons = new ModernButton[]
            {
                (ModernButton)GetField(form, "_openFolderButton"),
                (ModernButton)GetField(form, "_exportButton"),
                (ModernButton)GetField(form, "_clearButton"),
                (ModernButton)GetField(form, "_helpButton")
            };
            foreach (ModernButton b in buttons)
            {
                if (path.Bounds.IntersectsWith(b.Bounds) || meta.Bounds.IntersectsWith(b.Bounds))
                    throw new Exception("Library label overlaps button " + b.Text + " at window " + form.ClientSize + "; path=" + path.Bounds + " meta=" + meta.Bounds + " button=" + b.Bounds);
            }
        }

        private sealed class FormSyncContext : SynchronizationContext
        {
            private readonly Control _control;
            public FormSyncContext(Control control) { _control = control; }
            public override void Post(SendOrPostCallback d, object state)
            {
                try { _control.BeginInvoke(d, new object[] { state }); }
                catch { }
            }
            public override void Send(SendOrPostCallback d, object state)
            {
                if (_control.InvokeRequired) _control.Invoke(d, new object[] { state });
                else d(state);
            }
            public override SynchronizationContext CreateCopy() { return this; }
        }

        private static void Pump(int milliseconds)
        {
            DateTime end = DateTime.Now.AddMilliseconds(milliseconds);
            while (DateTime.Now < end)
            {
                Application.DoEvents();
                Thread.Sleep(10);
            }
        }

        private static void WaitUntil(Func<bool> ready, int timeoutMs)
        {
            DateTime end = DateTime.Now.AddMilliseconds(timeoutMs);
            while (DateTime.Now < end)
            {
                Application.DoEvents();
                if (_lastThreadException != null)
                {
                    Exception inner = _lastThreadException;
                    _lastThreadException = null;
                    throw new Exception("UI thread exception: " + inner.GetType().FullName + ": " + inner.Message, inner);
                }
                if (ready()) return;
                Thread.Sleep(15);
            }
            throw new TimeoutException("UI condition was not met within " + timeoutMs + " ms");
        }

        private static object GetField(object instance, string name)
        {
            Type t = instance.GetType();
            while (t != null)
            {
                FieldInfo f = t.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (f != null) return f.GetValue(instance);
                t = t.BaseType;
            }
            throw new MissingFieldException(instance.GetType().FullName, name);
        }

        private static object InvokePrivate(object instance, string name, params object[] args)
        {
            Type t = instance.GetType();
            while (t != null)
            {
                MethodInfo m = t.GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (m != null) return m.Invoke(instance, args);
                t = t.BaseType;
            }
            throw new MissingMethodException(instance.GetType().FullName, name);
        }

        private static void Shot(Form form, string path)
        {
            using (Bitmap bitmap = new Bitmap(form.Width, form.Height))
            {
                form.DrawToBitmap(bitmap, new Rectangle(0, 0, form.Width, form.Height));
                bitmap.Save(path, ImageFormat.Png);
            }
        }

    }
}
