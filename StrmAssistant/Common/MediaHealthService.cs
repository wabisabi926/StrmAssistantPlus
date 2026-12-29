using StrmAssistant.Properties;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace StrmAssistant.Common
{
    /// <summary>
    /// 体检报告的落盘与读取。报告只写插件配置目录，不进媒体库、不进 mediainfo 备份链路——
    /// 它是「一次体检的快照」，不是条目元数据的一部分。
    /// </summary>
    public static class MediaHealthService
    {
        private const string ReportFileName = "media-health-report.json";
        private const string MarkdownFileName = "media-health-report.md";

        /// <summary>Markdown 导出默认只列前 N 条（严重 + 警告），避免整库报告过大。</summary>
        public const int DefaultMarkdownMaxIssues = 300;

        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        public static string ReportPath => ResolvePath(ReportFileName);

        public static string MarkdownPath => ResolvePath(MarkdownFileName);

        private static string ResolvePath(string fileName)
        {
            var folder = Plugin.Instance?.ApplicationPaths?.PluginConfigurationsPath;
            return string.IsNullOrEmpty(folder) ? fileName : Path.Combine(folder, fileName);
        }

        public static bool Save(MediaHealthReport report)
        {
            if (report == null) return false;

            try
            {
                ApplyComparison(report, Load());
                var json = JsonSerializer.Serialize(report, JsonOptions);
                File.WriteAllText(ReportPath, json, new UTF8Encoding(false));
                return true;
            }
            catch (Exception e)
            {
                Plugin.Instance?.Logger?.Warn("MediaHealth - 报告写入失败: " + e.Message);
                return false;
            }
        }

        /// <summary>
        /// 按需导出 Markdown 报告（默认只列严重 + 警告前 N 条）。任务完成只写 JSON，
        /// 完整明细始终在 JSON 里；Markdown 在首页点「导出」时生成。
        /// </summary>
        public static string ExportMarkdown(int maxIssues = DefaultMarkdownMaxIssues)
        {
            var report = Load();
            if (report == null) return null;

            try
            {
                File.WriteAllText(MarkdownPath, BuildMarkdown(report, maxIssues), new UTF8Encoding(false));
                return MarkdownPath;
            }
            catch (Exception e)
            {
                Plugin.Instance?.Logger?.Warn("MediaHealth - 报告导出失败: " + e.Message);
                return null;
            }
        }

        /// <summary>
        /// 与上一份报告按「规则 + 条目 + 文件」做差集，得到新增/已修复。
        /// 明细文本会随探测结果变化（如长边数值），不参与身份判定。
        /// </summary>
        public static void ApplyComparison(MediaHealthReport report, MediaHealthReport previous)
        {
            if (report == null) return;

            report.NewIssues = 0;
            report.ResolvedIssues = 0;
            report.PreviousGeneratedAt = null;

            if (previous == null) return;

            report.PreviousGeneratedAt = previous.GeneratedAt;

            // 旧版报告曾把提示级明细也写进 Issues，对比时跳过，避免首轮误报「已修复」
            var current = new HashSet<(string Code, string Item, string File)>(
                report.Issues.Where(i => i.Severity != MediaHealthSeverity.Info).Select(IssueKey));
            var before = new HashSet<(string Code, string Item, string File)>(
                previous.Issues.Where(i => i.Severity != MediaHealthSeverity.Info).Select(IssueKey));

            report.NewIssues = report.Issues
                .Count(i => i.Severity != MediaHealthSeverity.Info && !before.Contains(IssueKey(i)));
            report.ResolvedIssues = previous.Issues
                .Count(i => i.Severity != MediaHealthSeverity.Info && !current.Contains(IssueKey(i)));
        }

        private static (string Code, string Item, string File) IssueKey(MediaHealthIssue issue) =>
            (issue.Code ?? string.Empty, issue.ItemName ?? string.Empty, issue.FileName ?? string.Empty);

        public static MediaHealthReport Load()
        {
            try
            {
                var path = ReportPath;
                if (!File.Exists(path)) return null;

                return JsonSerializer.Deserialize<MediaHealthReport>(File.ReadAllText(path, Encoding.UTF8),
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            }
            catch
            {
                return null;
            }
        }

        public static string BuildSummary(MediaHealthReport report)
        {
            if (report == null) return Resources.Health_Status_Empty;

            return string.Format(Resources.Health_Status_Summary,
                report.GeneratedAt.ToLocalTime().ToString("MM-dd HH:mm"),
                report.Critical, report.Warning, report.Info);
        }

        public static string BuildMarkdown(MediaHealthReport report, int maxIssues = DefaultMarkdownMaxIssues)
        {
            if (report == null) return string.Empty;

            if (maxIssues < 0) maxIssues = 0;

            var sb = new StringBuilder();
            sb.AppendLine("# " + Resources.Health_Status_Caption);
            sb.AppendLine();
            sb.AppendLine(string.Format(Resources.Health_Markdown_Meta,
                report.GeneratedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm"),
                report.ItemsChecked, report.SkippedItems, report.ItemsWithIssues));
            sb.AppendLine();
            sb.AppendLine(string.Format(Resources.Health_Status_Summary,
                report.GeneratedAt.ToLocalTime().ToString("MM-dd HH:mm"),
                report.Critical, report.Warning, report.Info));

            if (report.PreviousGeneratedAt.HasValue)
            {
                sb.AppendLine();
                sb.AppendLine(string.Format(Resources.Health_Markdown_Diff,
                    report.PreviousGeneratedAt.Value.ToLocalTime().ToString("MM-dd HH:mm"),
                    report.NewIssues, report.ResolvedIssues));
            }

            sb.AppendLine();
            sb.AppendLine("| " + Resources.Health_Markdown_Header + " |");
            sb.AppendLine("|---|---|---|---|");

            var ordered = report.Issues
                .OrderBy(i => i.Severity)
                .ThenBy(i => i.ItemName, StringComparer.OrdinalIgnoreCase)
                .ToList();

            foreach (var issue in ordered.Take(maxIssues))
            {
                sb.AppendLine($"| {SeverityLabel(issue.Severity)} | {Escape(issue.ItemName)} | {Escape(issue.FileName)} | {Escape(issue.Detail)} |");
            }

            if (ordered.Count == 0)
            {
                sb.AppendLine("| - | - | - | " + Resources.Health_Status_Normal + " |");
            }

            if (ordered.Count > maxIssues)
            {
                sb.AppendLine();
                sb.AppendLine(string.Format(Resources.Health_Markdown_Truncated, maxIssues, ordered.Count));
            }

            if (report.Info > 0)
            {
                sb.AppendLine();
                sb.AppendLine(Resources.Health_Markdown_InfoNote);
            }

            return sb.ToString();
        }

        public static string SeverityLabel(MediaHealthSeverity severity)
        {
            switch (severity)
            {
                case MediaHealthSeverity.Critical:
                    return Resources.Health_Severity_Critical;
                case MediaHealthSeverity.Warning:
                    return Resources.Health_Severity_Warning;
                default:
                    return Resources.Health_Severity_Info;
            }
        }

        private static string Escape(string value) =>
            string.IsNullOrEmpty(value) ? string.Empty : value.Replace("|", "\\|");
    }
}
