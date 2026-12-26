using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace ListQuickFind.Core
{
    /// <summary>Exports a human-readable run log or a structured CSV of the result rows.</summary>
    public static class LogExporter
    {
        public static void WriteLog(string path, TaskSummary summary)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("清单快找 · 批量文件查找与移动存储 - 运行日志");
            sb.AppendLine("==============================================");
            sb.AppendLine("开始时间：" + summary.StartedAt.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("结束时间：" + summary.FinishedAt.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("耗时：" + summary.DurationSeconds.ToString("0.00") + " 秒");
            sb.AppendLine("运行状态：" + (summary.Cancelled ? "已手动停止" : "已完成"));
            sb.AppendLine("文件库：" + summary.Options.LibraryRoot);
            sb.AppendLine("多级文件夹：" + (summary.Options.Recursive ? "是" : "否"));
            sb.AppendLine("查找后存放：" + (string.IsNullOrEmpty(summary.Options.SaveDirectory) ? "（未设置）" : summary.Options.SaveDirectory));
            sb.AppendLine("操作方式：" + UserText.ActionName(summary.Options.Action));
            sb.AppendLine("匹配方式：" + UserText.MatchName(summary.Options.Match));
            sb.AppendLine("关键字分类存储：" + (summary.Options.ClassifyByKeyword ? "是" : "否"));
            sb.AppendLine("重名文件处理：" + UserText.ConflictName(summary.Options.Conflict));
            sb.AppendLine("清单条数：" + summary.TotalKeywords + "（已处理 " + summary.ProcessedKeywords + "）");
            sb.AppendLine("处理结果：成功 " + summary.SuccessCount + " / 未找到 " + summary.NotFoundCount + " / 跳过 " + summary.SkippedCount + " / 失败 " + summary.FailedCount);
            sb.AppendLine("结果记录：" + summary.Rows.Count + " 行");
            sb.AppendLine();
            sb.AppendLine("编号\t匹配词\t文件名\t状态\t保存位置\t说明");
            for (int i = 0; i < summary.Rows.Count; i++)
            {
                ResultRow r = summary.Rows[i];
                sb.Append(r.Number.ToString()).Append('\t');
                sb.Append(Txt(r.Keyword)).Append('\t');
                sb.Append(Txt(r.FileName)).Append('\t');
                sb.Append(Txt(r.Status)).Append('\t');
                sb.Append(Txt(r.TargetPath)).Append('\t');
                sb.AppendLine(Txt(r.Message));
            }

            if (summary.Warnings != null && summary.Warnings.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("加载或处理时的提示：");
                for (int i = 0; i < summary.Warnings.Count; i++) sb.AppendLine("- " + summary.Warnings[i]);
            }
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
        }

        public static void WriteCsv(string path, TaskSummary summary)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("编号,匹配词,文件名,状态,保存位置,说明");
            for (int i = 0; i < summary.Rows.Count; i++)
            {
                ResultRow r = summary.Rows[i];
                sb.Append(Csv(r.Number.ToString())).Append(',');
                sb.Append(Csv(r.Keyword)).Append(',');
                sb.Append(Csv(r.FileName)).Append(',');
                sb.Append(Csv(r.Status)).Append(',');
                sb.Append(Csv(r.TargetPath)).Append(',');
                sb.AppendLine(Csv(r.Message));
            }
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
        }

        public static string Csv(string value)
        {
            if (value == null) value = "";
            if (value.IndexOfAny(new char[] { ',', '"', '\r', '\n' }) < 0) return value;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        private static string Txt(string value)
        {
            if (value == null) return "";
            return value.Replace("\t", " ").Replace("\r", " ").Replace("\n", " ");
        }
    }
}
