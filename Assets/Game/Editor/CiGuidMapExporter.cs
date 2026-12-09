using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace ColdHer.Editor
{
    /// <summary>
    /// 导出「团结引擎 .meta 扩展 GUID -> 标准 Unity 32 位十六进制 GUID」映射表至 Tools/ci/guid_map.json。
    /// 供 GitHub Actions 在官方国际版 Unity 构建前还原标准 .meta GUID，不改动本地团结工程中的任何 .meta 文件。
    /// </summary>
    public static class CiGuidMapExporter
    {
        private const string OutputRelativePath = "Tools/ci/guid_map.json";
        private static readonly Regex MetaGuidRegex = new Regex(@"^guid:\s*(\S+)", RegexOptions.Multiline | RegexOptions.Compiled);
        private static readonly Regex Hex32Regex = new Regex(@"^[0-9a-fA-F]{32}$", RegexOptions.Compiled);

        [MenuItem("冰冷的她/9. 导出国际版 CI GUID 映射表", false, 90)]
        public static void ExportCiGuidMapMenu()
        {
            string summary = ExportCiGuidMap();
            EditorUtility.DisplayDialog("CI GUID 映射表已更新", summary, "好的");
        }

        public static void ExportCiGuidMapFromCli()
        {
            try
            {
                string summary = ExportCiGuidMap();
                Debug.Log("CI_GUID_MAP_EXPORT_OK " + summary);
            }
            catch (Exception ex)
            {
                Debug.LogError("CI_GUID_MAP_EXPORT_FAIL " + ex);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                throw;
            }
        }

        public static string ExportCiGuidMap()
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string assetsDir = Path.Combine(projectRoot, "Assets");
            var metaFiles = Directory.GetFiles(assetsDir, "*.meta", SearchOption.AllDirectories)
                .OrderBy(p => p, StringComparer.Ordinal)
                .ToArray();

            var tuanjieToUnity = new SortedDictionary<string, string>(StringComparer.Ordinal);
            var pathToUnity = new SortedDictionary<string, string>(StringComparer.Ordinal);
            int hex32Count = 0;
            int missingGuidCount = 0;

            foreach (string metaAbsPath in metaFiles)
            {
                string metaRel = MakeUnityRelativePath(projectRoot, metaAbsPath);
                if (!metaRel.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) continue;
                string assetRel = metaRel.Substring(0, metaRel.Length - 5);

                string realGuid = AssetDatabase.AssetPathToGUID(assetRel);
                if (string.IsNullOrEmpty(realGuid) || !Hex32Regex.IsMatch(realGuid))
                {
                    missingGuidCount++;
                    Debug.LogWarning($"[CiGuidMapExporter] 未获取到标准 32 位 GUID: {assetRel} -> '{realGuid}'");
                    continue;
                }

                string normalizedReal = realGuid.ToLowerInvariant();
                string metaText = File.ReadAllText(metaAbsPath, Encoding.UTF8);
                var match = MetaGuidRegex.Match(metaText);
                if (!match.Success) continue;

                string rawMetaGuid = match.Groups[1].Value.Trim();
                if (Hex32Regex.IsMatch(rawMetaGuid))
                {
                    hex32Count++;
                    continue;
                }

                tuanjieToUnity[rawMetaGuid] = normalizedReal;
                pathToUnity[assetRel] = normalizedReal;
            }

            string outAbs = Path.Combine(projectRoot, OutputRelativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(outAbs) ?? projectRoot);
            File.WriteAllText(outAbs, BuildJson(tuanjieToUnity, pathToUnity), new UTF8Encoding(false));

            string summary = $"mapped={tuanjieToUnity.Count}, alreadyHex32={hex32Count}, unresolved={missingGuidCount}, out={OutputRelativePath}";
            Debug.Log("[CiGuidMapExporter] " + summary);
            return summary;
        }

        private static string MakeUnityRelativePath(string root, string fullPath)
        {
            string rel = Path.GetRelativePath(root, fullPath);
            return rel.Replace('\\', '/');
        }

        private static string BuildJson(
            SortedDictionary<string, string> tuanjieToUnity,
            SortedDictionary<string, string> pathToUnity)
        {
            var sb = new StringBuilder(1024 * 128);
            sb.Append("{\n");
            sb.Append("  \"tuanjie_to_unity_guid\": {\n");
            AppendDict(sb, tuanjieToUnity);
            sb.Append("  },\n");
            sb.Append("  \"path_to_unity_guid\": {\n");
            AppendDict(sb, pathToUnity);
            sb.Append("  }\n");
            sb.Append("}\n");
            return sb.ToString();
        }

        private static void AppendDict(StringBuilder sb, SortedDictionary<string, string> dict)
        {
            int idx = 0;
            int total = dict.Count;
            foreach (var kv in dict)
            {
                idx++;
                sb.Append("    \"");
                sb.Append(EscapeJson(kv.Key));
                sb.Append("\": \"");
                sb.Append(EscapeJson(kv.Value));
                sb.Append(idx < total ? "\",\n" : "\"\n");
            }
        }

        private static string EscapeJson(string s)
        {
            return s.Replace("\\", "\\\\").Replace("\"", "\\\"");
        }
    }
}
