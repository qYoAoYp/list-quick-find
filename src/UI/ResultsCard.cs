using System;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using ListQuickFind.Core;

namespace ListQuickFind.UI
{
    internal sealed class ResultsCard : RoundedPanel
    {
        private readonly Label _title;
        private readonly Label _subtitle;
        private readonly FieldBox _searchField;
        private readonly ComboBox _filterCombo;
        private readonly SlimProgressBar _progress;
        private readonly ResultsGrid _grid;
        private readonly DataTable _table;
        private readonly DataGridViewTextBoxColumn _statusColumn;
        private readonly ContextMenuStrip _menu;
        private readonly ToolStripMenuItem _miOpenLocation;
        private readonly ToolStripMenuItem _miOpenTarget;
        private readonly ToolStripMenuItem _miOpenFile;
        private readonly ToolStripMenuItem _miCopyPath;
        private readonly ToolStripMenuItem _miCopyKeyword;
        private bool _suppressFilter;

        public event EventHandler FilterChanged;

        public ResultsCard()
        {
            FillColor = Theme.Card;
            BorderColor = Theme.Border;
            CornerRadius = 16;
            BackColor = Theme.Background;

            _title = new Label();
            _title.Text = "处理结果";
            _title.Font = Theme.Font(12.5f, FontStyle.Bold);
            _title.ForeColor = Theme.Ink;
            _title.BackColor = Theme.Card;
            _title.AutoSize = false;
            _title.AutoEllipsis = true;
            _title.TextAlign = ContentAlignment.MiddleLeft;
            _title.UseMnemonic = false;

            _subtitle = new Label();
            _subtitle.Text = "共 0 条记录";
            _subtitle.Font = Theme.Font(8.5f, FontStyle.Regular);
            _subtitle.ForeColor = Theme.Muted;
            _subtitle.BackColor = Theme.Card;
            _subtitle.AutoSize = false;
            _subtitle.AutoEllipsis = true;
            _subtitle.TextAlign = ContentAlignment.MiddleLeft;
            _subtitle.UseMnemonic = false;

            _searchField = new FieldBox(false);
            _searchField.BackColor = Theme.Card;
            _searchField.FieldColor = Color.White;
            _searchField.Inner.Font = Theme.Font(9.2f, FontStyle.Regular);
            _searchField.SetPlaceholder("搜索匹配词或文件名...");
            _searchField.Inner.TextChanged += delegate { if (!_suppressFilter) ApplyFilter(); };

            _filterCombo = new ComboBox();
            _filterCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            _filterCombo.FlatStyle = FlatStyle.Flat;
            _filterCombo.Font = Theme.Font(9.0f, FontStyle.Regular);
            _filterCombo.BackColor = Color.White;
            _filterCombo.ForeColor = Theme.Text;
            _filterCombo.Items.AddRange(new object[] { "全部状态", "成功", "未找到", "已跳过", "失败" });
            _filterCombo.SelectedIndex = 0;
            _filterCombo.SelectedIndexChanged += delegate { if (!_suppressFilter) ApplyFilter(); };

            _progress = new SlimProgressBar();
            _progress.Value = 0;

            _table = new DataTable();
            _table.Columns.Add("Number", typeof(int));
            _table.Columns.Add("Keyword", typeof(string));
            _table.Columns.Add("FileName", typeof(string));
            _table.Columns.Add("Status", typeof(string));
            _table.Columns.Add("Category", typeof(string));
            _table.Columns.Add("Message", typeof(string));
            _table.Columns.Add("TargetPath", typeof(string));
            _table.Columns.Add("KeywordIndex", typeof(int));

            _grid = new ResultsGrid();
            _grid.AutoGenerateColumns = false;
            _grid.AllowUserToAddRows = false;
            _grid.AllowUserToDeleteRows = false;
            _grid.AllowUserToResizeRows = false;
            _grid.AllowUserToResizeColumns = false;
            _grid.AllowUserToOrderColumns = false;
            _grid.ReadOnly = true;
            _grid.MultiSelect = false;
            _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _grid.RowHeadersVisible = false;
            _grid.BorderStyle = BorderStyle.None;
            _grid.BackgroundColor = Color.White;
            _grid.GridColor = Theme.GridLine;
            _grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            _grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            _grid.EnableHeadersVisualStyles = false;
            _grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            _grid.ColumnHeadersHeight = 38;
            _grid.RowTemplate.Height = 35;
            _grid.RowTemplate.DividerHeight = 0;
            _grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
            _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
            _grid.ScrollBars = ScrollBars.Vertical;
            _grid.ShowCellErrors = false;
            _grid.ShowRowErrors = false;
            _grid.ShowCellToolTips = true;
            _grid.StandardTab = true;

            _grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
            _grid.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Muted;
            _grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Color.FromArgb(248, 250, 252);
            _grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = Theme.Muted;
            _grid.ColumnHeadersDefaultCellStyle.Font = Theme.Font(8.8f, FontStyle.Bold);
            _grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(8, 0, 8, 0);
            _grid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            _grid.DefaultCellStyle.BackColor = Color.White;
            _grid.DefaultCellStyle.ForeColor = Theme.Text;
            _grid.DefaultCellStyle.SelectionBackColor = Theme.PrimaryLight;
            _grid.DefaultCellStyle.SelectionForeColor = Theme.Ink;
            _grid.DefaultCellStyle.Font = Theme.Font(9.1f, FontStyle.Regular);
            _grid.DefaultCellStyle.Padding = new Padding(8, 0, 8, 0);
            _grid.DefaultCellStyle.WrapMode = DataGridViewTriState.False;
            _grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(251, 252, 254);
            _grid.AlternatingRowsDefaultCellStyle.SelectionBackColor = Theme.PrimaryLight;
            _grid.AlternatingRowsDefaultCellStyle.SelectionForeColor = Theme.Ink;

            DataGridViewTextBoxColumn numberCol = new DataGridViewTextBoxColumn();
            numberCol.Name = "colNumber"; numberCol.HeaderText = "编号"; numberCol.DataPropertyName = "Number";
            numberCol.Width = 62; numberCol.MinimumWidth = 50; numberCol.SortMode = DataGridViewColumnSortMode.NotSortable;
            numberCol.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            numberCol.DefaultCellStyle.ForeColor = Theme.Muted;
            numberCol.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;

            DataGridViewTextBoxColumn keywordCol = new DataGridViewTextBoxColumn();
            keywordCol.Name = "colKeyword"; keywordCol.HeaderText = "匹配词"; keywordCol.DataPropertyName = "Keyword";
            keywordCol.Width = 185; keywordCol.MinimumWidth = 110; keywordCol.SortMode = DataGridViewColumnSortMode.NotSortable;

            DataGridViewTextBoxColumn fileCol = new DataGridViewTextBoxColumn();
            fileCol.Name = "colFile"; fileCol.HeaderText = "文件名"; fileCol.DataPropertyName = "FileName";
            fileCol.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            fileCol.MinimumWidth = 230; fileCol.SortMode = DataGridViewColumnSortMode.NotSortable;

            _statusColumn = new DataGridViewTextBoxColumn();
            _statusColumn.Name = "colStatus"; _statusColumn.HeaderText = "状态"; _statusColumn.DataPropertyName = "Status";
            _statusColumn.Width = 100; _statusColumn.MinimumWidth = 82; _statusColumn.SortMode = DataGridViewColumnSortMode.NotSortable;
            _statusColumn.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;

            DataGridViewTextBoxColumn hiddenCategory = new DataGridViewTextBoxColumn();
            hiddenCategory.Name = "colCategory"; hiddenCategory.DataPropertyName = "Category"; hiddenCategory.Visible = false;
            DataGridViewTextBoxColumn hiddenMessage = new DataGridViewTextBoxColumn();
            hiddenMessage.Name = "colMessage"; hiddenMessage.DataPropertyName = "Message"; hiddenMessage.Visible = false;
            DataGridViewTextBoxColumn hiddenTarget = new DataGridViewTextBoxColumn();
            hiddenTarget.Name = "colTarget"; hiddenTarget.DataPropertyName = "TargetPath"; hiddenTarget.Visible = false;
            DataGridViewTextBoxColumn hiddenKeyIndex = new DataGridViewTextBoxColumn();
            hiddenKeyIndex.Name = "colKeyIndex"; hiddenKeyIndex.DataPropertyName = "KeywordIndex"; hiddenKeyIndex.Visible = false;
            _grid.Columns.AddRange(new DataGridViewColumn[] { numberCol, keywordCol, fileCol, _statusColumn, hiddenCategory, hiddenMessage, hiddenTarget, hiddenKeyIndex });
            _grid.DataSource = _table;
            _grid.SetEmptyState("还没有处理结果", "① 选择文件库  ② 输入清单  ③ 选择保存位置  ④ 点击开始查找");

            _grid.CellFormatting += GridOnCellFormatting;
            _grid.CellToolTipTextNeeded += GridOnCellToolTipTextNeeded;
            _grid.CellDoubleClick += GridOnCellDoubleClick;
            _grid.CellMouseDown += GridOnCellMouseDown;

            _miOpenLocation = new ToolStripMenuItem("打开源文件所在位置");
            _miOpenTarget = new ToolStripMenuItem("打开保存位置");
            _miOpenFile = new ToolStripMenuItem("打开源文件");
            _miCopyPath = new ToolStripMenuItem("复制源文件路径");
            _miCopyKeyword = new ToolStripMenuItem("复制匹配词");
            _miOpenLocation.Click += delegate { OpenSelectedLocation(false); };
            _miOpenTarget.Click += delegate { OpenSelectedLocation(true); };
            _miOpenFile.Click += delegate { OpenSelectedFile(); };
            _miCopyPath.Click += delegate { CopySelectedField("FileName"); };
            _miCopyKeyword.Click += delegate { CopySelectedField("Keyword"); };

            _menu = new ContextMenuStrip();
            _menu.Font = Theme.Font(9.2f, FontStyle.Regular);
            _menu.ShowImageMargin = false;
            _menu.Items.AddRange(new ToolStripItem[] { _miOpenLocation, _miOpenTarget, _miOpenFile, new ToolStripSeparator(), _miCopyPath, _miCopyKeyword });
            _menu.Opening += delegate { UpdateMenuState(); };
            _grid.ContextMenuStrip = _menu;

            Controls.AddRange(new Control[] { _title, _subtitle, _searchField, _filterCombo, _progress, _grid });
            UpdateSubtitle();
        }

        public int TotalCount { get { return _table.Rows.Count; } }
        public int VisibleCount { get { return _table.DefaultView.Count; } }

        public void AddResult(ResultRow r)
        {
            _table.Rows.Add(r.Number, r.Keyword, r.FileName, r.Status, r.CategoryKey, r.Message, r.TargetPath, r.KeywordIndex);
            UpdateSubtitle();
            if (_table.DefaultView.Count > 0) _grid.SetEmptyState("", "");
            _grid.Invalidate();
        }

        public void ScrollToTop()
        {
            try
            {
                if (_grid.Rows.Count > 0)
                {
                    _grid.FirstDisplayedScrollingRowIndex = 0;
                }
            }
            catch { }
        }

        public void ResetResults()
        {
            _suppressFilter = true;
            _table.DefaultView.RowFilter = "";
            _table.Rows.Clear();
            _searchField.Inner.Text = "";
            _filterCombo.SelectedIndex = 0;
            _suppressFilter = false;
            _progress.Value = 0;
            _grid.SetEmptyState("还没有处理结果", "① 选择文件库  ② 输入清单  ③ 选择保存位置  ④ 点击开始查找");
            UpdateSubtitle();
            _grid.Invalidate();
            if (FilterChanged != null) FilterChanged(this, EventArgs.Empty);
        }

        public void SetProgress(double value)
        {
            _progress.Value = value;
        }

        public void ResetFilter()
        {
            _suppressFilter = true;
            _searchField.Inner.Text = "";
            _filterCombo.SelectedIndex = 0;
            _suppressFilter = false;
            ApplyFilter();
        }

        private void ApplyFilter()
        {
            try
            {
                System.Collections.Generic.List<string> conds = new System.Collections.Generic.List<string>();
                string text = _searchField.Inner.Text.Trim();
                if (text.Length > 0)
                {
                    string q = text.Replace("'", "''").Replace("[", "[[]").Replace("%", "[%]").Replace("*", "[*]").Replace("_", "[_]");
                    conds.Add("(Keyword LIKE '%" + q + "%' OR FileName LIKE '%" + q + "%' OR Status LIKE '%" + q + "%' OR Message LIKE '%" + q + "%')");
                }
                string cat = "";
                if (_filterCombo.SelectedIndex == 1) cat = "Success";
                else if (_filterCombo.SelectedIndex == 2) cat = "NotFound";
                else if (_filterCombo.SelectedIndex == 3) cat = "Skipped";
                else if (_filterCombo.SelectedIndex == 4) cat = "Failed";
                if (cat.Length > 0) conds.Add("Category = '" + cat + "'");
                _table.DefaultView.RowFilter = string.Join(" AND ", conds.ToArray());
            }
            catch
            {
                // A click or paste can briefly produce unusual filter syntax. Keep the table usable.
                try { _table.DefaultView.RowFilter = ""; } catch { }
            }
            UpdateEmptyState();
            UpdateSubtitle();
            try
            {
                if (_grid.Rows.Count > 0)
                {
                    _grid.CurrentCell = null;
                    _grid.ClearSelection();
                    _grid.FirstDisplayedScrollingRowIndex = 0;
                }
            }
            catch { }
            if (FilterChanged != null) FilterChanged(this, EventArgs.Empty);
        }

        private void UpdateEmptyState()
        {
            if (_table.Rows.Count == 0)
            {
                _grid.SetEmptyState("还没有处理结果", "① 选择文件库  ② 输入清单  ③ 选择保存位置  ④ 点击开始查找");
            }
            else if (_table.DefaultView.Count == 0)
            {
                _grid.SetEmptyState("没有符合筛选条件的记录", "请更换搜索文字，或把状态筛选恢复为「全部状态」");
            }
            else
            {
                _grid.SetEmptyState("", "");
            }
        }

        private void UpdateSubtitle()
        {
            int total = _table.Rows.Count;
            int visible = _table.DefaultView.Count;
            if (total == 0) _subtitle.Text = "共 0 条记录";
            else if (visible != total) _subtitle.Text = "共 " + total.ToString("N0") + " 条 · 当前显示 " + visible.ToString("N0") + " 条";
            else _subtitle.Text = "共 " + total.ToString("N0") + " 条记录 · 可按状态筛选或搜索";
        }

        private DataRowView GetRowView(int rowIndex)
        {
            if (rowIndex < 0 || rowIndex >= _grid.Rows.Count) return null;
            return _grid.Rows[rowIndex].DataBoundItem as DataRowView;
        }

        private void GridOnCellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            DataRowView dv = GetRowView(e.RowIndex);
            if (dv == null) return;
            string category = Convert.ToString(dv["Category"]);
            if (e.ColumnIndex == 2)
            {
                if (string.IsNullOrEmpty(Convert.ToString(e.Value)))
                {
                    e.Value = "—";
                    e.CellStyle.ForeColor = Theme.Subtle;
                    e.FormattingApplied = true;
                }
            }
            else if (e.ColumnIndex == _statusColumn.Index)
            {
                if (category == "Success") e.CellStyle.ForeColor = Theme.Success;
                else if (category == "NotFound") e.CellStyle.ForeColor = Theme.Warning;
                else if (category == "Skipped") e.CellStyle.ForeColor = Theme.Muted;
                else if (category == "Failed") e.CellStyle.ForeColor = Theme.Danger;
            }
        }

        private void GridOnCellToolTipTextNeeded(object sender, DataGridViewCellToolTipTextNeededEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            DataRowView dv = GetRowView(e.RowIndex);
            if (dv == null) return;
            string file = Convert.ToString(dv["FileName"]);
            string target = Convert.ToString(dv["TargetPath"]);
            string message = Convert.ToString(dv["Message"]);
            if (file.Length == 0) e.ToolTipText = "未找到匹配文件\n" + message;
            else e.ToolTipText = "来源：" + file + (target.Length > 0 ? "\n保存到：" + target : "") + "\n说明：" + message;
        }

        private void GridOnCellDoubleClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            OpenSourceLocationByRow(e.RowIndex, false);
        }

        private void GridOnCellMouseDown(object sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.Button != MouseButtons.Right || e.RowIndex < 0 || e.RowIndex >= _grid.Rows.Count) return;
            _grid.ClearSelection();
            _grid.Rows[e.RowIndex].Selected = true;
            int col = e.ColumnIndex;
            if (col < 0 || col >= _grid.Columns.Count) col = 0;
            _grid.CurrentCell = _grid.Rows[e.RowIndex].Cells[col];
        }

        private DataRowView SelectedView()
        {
            if (_grid.CurrentRow == null) return null;
            return _grid.CurrentRow.DataBoundItem as DataRowView;
        }

        private void UpdateMenuState()
        {
            DataRowView dv = SelectedView();
            string file = dv == null ? "" : Convert.ToString(dv["FileName"]);
            string target = dv == null ? "" : Convert.ToString(dv["TargetPath"]);
            bool hasFile = file.Length > 0 && File.Exists(file);
            bool hasTarget = target.Length > 0 && File.Exists(target);
            bool hasAny = file.Length > 0;
            _miOpenFile.Enabled = hasFile;
            _miOpenLocation.Enabled = hasFile || hasTarget;
            _miOpenTarget.Enabled = hasTarget;
            _miCopyPath.Enabled = hasAny;
            _miCopyKeyword.Enabled = dv != null;
        }

        private void OpenSelectedLocation(bool preferTarget)
        {
            DataRowView dv = SelectedView();
            if (dv == null) return;
            string file = Convert.ToString(dv["FileName"]);
            string target = Convert.ToString(dv["TargetPath"]);
            OpenInExplorer(preferTarget ? target : file, preferTarget ? target : file);
        }

        private void OpenSourceLocationByRow(int rowIndex, bool preferTarget)
        {
            DataRowView dv = GetRowView(rowIndex);
            if (dv == null) return;
            string file = Convert.ToString(dv["FileName"]);
            string target = Convert.ToString(dv["TargetPath"]);
            string preferred = preferTarget ? target : file;
            string fallback = preferTarget ? file : target;
            OpenInExplorer(preferred, fallback);
        }

        private void OpenInExplorer(string preferred, string fallback)
        {
            try
            {
                if (!string.IsNullOrEmpty(preferred) && File.Exists(preferred))
                {
                    Process.Start("explorer.exe", "/select,\"" + preferred + "\"");
                    return;
                }
                if (!string.IsNullOrEmpty(fallback) && File.Exists(fallback))
                {
                    Process.Start("explorer.exe", "/select,\"" + fallback + "\"");
                    return;
                }
                MessageBox.Show(this, "该文件已不在原位置（可能已剪切或删除），也没有可打开的保存文件。", "打开位置", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "无法打开文件所在位置：" + ex.Message, "打开位置", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void OpenSelectedFile()
        {
            DataRowView dv = SelectedView();
            if (dv == null) return;
            string file = Convert.ToString(dv["FileName"]);
            try
            {
                if (file.Length > 0 && File.Exists(file)) Process.Start(file);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "无法打开文件：" + ex.Message, "打开文件", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void CopySelectedField(string columnName)
        {
            DataRowView dv = SelectedView();
            if (dv == null) return;
            string value = Convert.ToString(dv[columnName]);
            if (value.Length == 0) return;
            try { Clipboard.SetText(value); }
            catch (Exception ex) { MessageBox.Show(this, "无法写入剪贴板：" + ex.Message, "复制", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            if (_title == null) return;
            int w = ClientSize.Width;
            int h = ClientSize.Height;
            if (w < 100 || h < 100) return;

            int filterW = 112, searchW = 224, gap = 8;
            int filterX = w - 22 - filterW;
            int searchX = filterX - gap - searchW;
            _searchField.SetBounds(searchX, 15, searchW, 34);
            _filterCombo.SetBounds(filterX, 18, filterW, 30);
            _title.SetBounds(22, 13, Math.Max(70, searchX - 32), 28);
            _subtitle.SetBounds(22, 38, Math.Max(70, searchX - 32), 20);

            int progressY = 62;
            _progress.SetBounds(22, progressY, Math.Max(50, w - 44), 6);
            int gridY = progressY + 13;
            _grid.SetBounds(1, gridY, Math.Max(100, w - 2), Math.Max(80, h - gridY - 2));
        }

        public void FocusSearch()
        {
            _searchField.Inner.Focus();
        }
    }
}
