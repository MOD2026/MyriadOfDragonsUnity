using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace MyriadOfDragons.Editor
{
    /// <summary>
    /// MT-92: dumps the packed assets of the latest build report so the AAB size can be traced to folders.
    /// Invoked from batchmode after a build: -executeMethod MyriadOfDragons.Editor.BuildReportDump.Run
    /// Writes artifacts/packed_assets.csv (path, type, packedSize) and artifacts/packed_assets_by_folder.md
    /// (MB per folder two levels under Assets/Resources, per type, plus the 40 biggest assets).
    /// </summary>
    public static class BuildReportDump
    {
        private const string CsvRelativePath = "artifacts/packed_assets.csv";
        private const string MarkdownRelativePath = "artifacts/packed_assets_by_folder.md";
        private const string LastBuildReportRelativePath = "Library/LastBuild.buildreport";
        private const string CopyRelativePath = "Assets/BuildReportDumpTemp/LastBuild.buildreport";

        private struct Row
        {
            public string Path;
            public string Type;
            public ulong Size;
        }

        public static void Run()
        {
            int exitCode = 1;
            try
            {
                string projectRoot = Path.GetDirectoryName(Application.dataPath);
                BuildReport report = LoadReport(projectRoot);
                if (report == null)
                {
                    Debug.LogError("[BuildReportDump] No build report found (GetLatestReport returned null and Library/LastBuild.buildreport could not be loaded).");
                }
                else
                {
                    List<Row> rows = CollectRows(report);
                    WriteCsv(Path.Combine(projectRoot, CsvRelativePath), rows);
                    WriteMarkdown(Path.Combine(projectRoot, MarkdownRelativePath), report, rows);
                    Debug.Log($"[BuildReportDump] DUMP SUCCESS rows={rows.Count} totalPacked={rows.Sum(r => (double)r.Size) / 1048576.0:F1} MB -> {CsvRelativePath}, {MarkdownRelativePath}");
                    exitCode = 0;
                }
            }
            catch (Exception exception)
            {
                Debug.LogError("[BuildReportDump] FAILED: " + exception);
            }

            EditorApplication.Exit(exitCode);
        }

        private static BuildReport LoadReport(string projectRoot)
        {
            BuildReport report = BuildReport.GetLatestReport();
            if (report != null) return report;

            string source = Path.Combine(projectRoot, LastBuildReportRelativePath.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(source)) return null;
            string copy = Path.Combine(projectRoot, CopyRelativePath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(copy));
            File.Copy(source, copy, true);
            AssetDatabase.ImportAsset(CopyRelativePath, ImportAssetOptions.ForceSynchronousImport);
            return AssetDatabase.LoadAssetAtPath<BuildReport>(CopyRelativePath);
        }

        private static List<Row> CollectRows(BuildReport report)
        {
            var rows = new List<Row>();
            foreach (PackedAssets packed in report.packedAssets)
            {
                foreach (PackedAssetInfo info in packed.contents)
                {
                    string path = string.IsNullOrEmpty(info.sourceAssetPath) ? "(" + packed.shortPath + ")" : info.sourceAssetPath;
                    rows.Add(new Row { Path = path, Type = info.type != null ? info.type.Name : "(unknown)", Size = info.packedSize });
                }
            }
            return rows;
        }

        private static string Csv(string value)
        {
            if (value.IndexOfAny(new[] { ',', '"', '\n', '\r' }) < 0) return value;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        private static void WriteCsv(string path, List<Row> rows)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var text = new StringBuilder();
            text.AppendLine("path,type,packedSize");
            foreach (Row row in rows.OrderByDescending(r => r.Size))
                text.AppendLine(Csv(row.Path) + "," + Csv(row.Type) + "," + row.Size.ToString(CultureInfo.InvariantCulture));
            File.WriteAllText(path, text.ToString());
        }

        /// <summary>Two levels under Assets/Resources (Assets/Resources/UI/Backdrops); any other asset is grouped by its first two path levels.</summary>
        private static string FolderOf(string path)
        {
            string[] parts = path.Replace('\\', '/').Split('/');
            if (parts.Length >= 4 && parts[0] == "Assets" && parts[1] == "Resources")
                return string.Join("/", parts, 0, 4 > parts.Length - 1 ? parts.Length - 1 : 4);
            if (parts.Length >= 3) return parts[0] + "/" + parts[1];
            return parts[0];
        }

        private static string Mb(double bytes)
        {
            return (bytes / 1048576.0).ToString("F2", CultureInfo.InvariantCulture);
        }

        private static void WriteMarkdown(string path, BuildReport report, List<Row> rows)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            double total = rows.Sum(r => (double)r.Size);
            var text = new StringBuilder();
            text.AppendLine("# Packed assets by folder");
            text.AppendLine();
            text.AppendLine($"Build result: {report.summary.result}, output size {Mb(report.summary.totalSize)} MB, packed assets total {Mb(total)} MB, {rows.Count} entries.");
            text.AppendLine();

            var byFolder = rows.GroupBy(r => FolderOf(r.Path))
                .Select(g => new { Folder = g.Key, Bytes = g.Sum(r => (double)r.Size), Count = g.Count(), Types = g.GroupBy(r => r.Type).Select(t => new { Type = t.Key, Bytes = t.Sum(r => (double)r.Size) }).OrderByDescending(t => t.Bytes).ToList() })
                .OrderByDescending(f => f.Bytes)
                .ToList();

            text.AppendLine("## Folders (two levels under Assets/Resources), biggest first");
            text.AppendLine();
            text.AppendLine("| Folder | MB | Entries | Per type (MB) |");
            text.AppendLine("|---|---:|---:|---|");
            foreach (var folder in byFolder)
            {
                string types = string.Join(", ", folder.Types.Take(6).Select(t => t.Type + " " + Mb(t.Bytes)));
                text.AppendLine($"| {folder.Folder} | {Mb(folder.Bytes)} | {folder.Count} | {types} |");
            }

            text.AppendLine();
            text.AppendLine("## 10 biggest folders");
            text.AppendLine();
            foreach (var folder in byFolder.Take(10)) text.AppendLine($"- {folder.Folder}: {Mb(folder.Bytes)} MB");

            text.AppendLine();
            text.AppendLine("## 40 biggest assets");
            text.AppendLine();
            text.AppendLine("| Asset | Type | MB |");
            text.AppendLine("|---|---|---:|");
            foreach (Row row in rows.OrderByDescending(r => r.Size).Take(40))
                text.AppendLine($"| {row.Path} | {row.Type} | {Mb(row.Size)} |");

            File.WriteAllText(path, text.ToString());
        }
    }
}
