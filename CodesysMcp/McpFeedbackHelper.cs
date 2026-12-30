using System;
using System.Collections.Generic;
using System.Linq;

namespace CodesysMcp
{
    /// <summary>
    /// Pure, CODESYS-free helper that generates concise, actionable end-of-response hints
    /// for MCP callers (unknown tool names, wrong parameter names, invalid PLC expressions,
    /// and logged-in Visu creation failures).
    /// </summary>
    public static class McpFeedbackHelper
    {
        public const int MaxHints = 3;

        private static readonly Dictionary<string, string> ToolAliases =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "plc_start", "plc_control(action=\"start\")" },
                { "plc_stop", "plc_control(action=\"stop\")" },
                { "plc_reset", "plc_control(action=\"reset_warm\")" },
                { "plc_reset_warm", "plc_control(action=\"reset_warm\")" },
                { "plc_reset_cold", "plc_control(action=\"reset_cold\")" },
                { "get_pou", "read_pou(name=\"...\")" },
                { "get_pou_code", "read_pou(name=\"...\")" },
                { "set_pou", "edit_pou(name=\"...\", edits=[...])" },
                { "update_pou", "edit_pou(name=\"...\", edits=[...])" },
                { "inspect_visualization", "inspect_visu_bindings(visu_name=\"...\")" },
                { "get_visualization_elements", "edit_visualization(visu_name=\"...\", operations=[])" },
                { "read_variable", "read_variables(expressions=[\"...\"] )" },
                { "list_pous", "get_project_tree(full=true)" },
                { "get_status", "get_project_info()" },
                { "status", "get_project_info()" },
                { "set_webvisu_start_page", "configure_webvisu(start_visualization=\"...\")" },
                { "get_webvisu_config", "configure_webvisu()" },
                { "set_start_visualization", "configure_webvisu(start_visualization=\"...\")" },
                { "get_webvisu_start_page", "configure_webvisu()" },
                { "create_boot_project", "create_boot_application()" },
                { "save_boot_application", "create_boot_application()" },
                { "boot_application", "create_boot_application()" },
                { "webvisu_screenshot", "capture_webvisu_screenshot()" },
                { "screenshot_webvisu", "capture_webvisu_screenshot()" },
                { "capture_webvisu", "capture_webvisu_screenshot()" },
                { "get_tasks", "get_task_configuration()" },
                { "list_tasks", "get_task_configuration()" },
                { "get_task_config", "get_task_configuration()" },
                { "update_task", "configure_task(task_name=\"...\", ...)" },
                { "edit_task", "configure_task(task_name=\"...\", ...)" },
                { "add_pou_to_task", "configure_task(task_name=\"...\", add_pou=\"...\")" },
                { "set_task_interval", "configure_task(task_name=\"...\", interval=\"...\")" },
                { "get_libraries", "list_libraries()" },
                { "list_library_manager", "list_libraries()" },
                { "get_library_manager", "list_libraries()" },
                { "create_library", "create_library_project(path=\"...\")" },
                { "update_project_info", "set_project_info(...)" },
                { "compile_library", "save_compiled_library()" },
                { "export_compiled_library", "save_compiled_library()" },
                { "build_and_install_library", "install_library()" },
                { "add_library_reference", "add_library(name=\"...\")" },
                { "remove_library_reference", "remove_library(name=\"...\")" },
                { "delete_library", "uninstall_library(name=\"...\")" },
                { "enable_softmotion", "configure_softmotion(action=\"enable\")" },
                { "disable_softmotion", "configure_softmotion(action=\"disable\")" },
                { "softmotion_status", "configure_softmotion(action=\"status\")" },
                { "add_axis", "add_device(parent=\"SoftMotion General Axis Pool\", name=\"...\", type=1024, id=\"FFFF 0001\")" },
                { "add_virtual_axis", "add_device(parent=\"SoftMotion General Axis Pool\", name=\"...\", type=1024, id=\"FFFF 0001\")" },
                { "delete_device", "remove_device(name=\"...\")" },
                { "remove_axis", "remove_device(name=\"...\")" },
                { "list_device_parameters", "get_device_parameters(device_name=\"...\")" },
                { "read_device_parameters", "get_device_parameters(device_name=\"...\")" },
                { "write_device_parameters", "set_device_parameters(device_name=\"...\", parameters={...})" },
                { "list_gateways", "get_device_gateway()" },
                { "get_gateway", "get_device_gateway()" },
                { "scan_network", "get_device_gateway(scan_network=true)" },
                { "configure_device_gateway", "set_device_gateway(ip_address=\"127.0.0.1\")" },
                { "set_gateway", "set_device_gateway(ip_address=\"127.0.0.1\")" },
                { "set_active_path", "set_device_gateway(ip_address=\"127.0.0.1\")" },
                { "export_project_archive", "save_project_archive(output_path=\"...\")" },
                { "create_project_archive", "save_project_archive(output_path=\"...\")" },
                { "archive_project", "save_project_archive(output_path=\"...\")" },
                { "open_project_archive", "extract_project_archive(archive_path=\"...\", target_dir=\"...\")" },
                { "unpack_project_archive", "extract_project_archive(archive_path=\"...\", target_dir=\"...\")" },
                { "discover_mcp_pipes", "list_codesys_instances()" },
                { "list_mcp_pipes", "list_codesys_instances()" },
                { "list_library_download_servers", "manage_library_download_servers(action=\"list\")" },
                { "add_library_download_server", "manage_library_download_servers(action=\"add\", url=\"...\")" },
                { "remove_library_download_server", "manage_library_download_servers(action=\"remove\", url=\"...\")" },
                { "library_download_servers", "manage_library_download_servers(action=\"list\")" },
                { "install_missing_libraries", "download_missing_libraries()" },
                { "resolve_missing_libraries", "download_missing_libraries()" }
            };

        public static string SuggestClosestTool(string unknownTool, IEnumerable<string> registeredTools)
        {
            if (string.IsNullOrWhiteSpace(unknownTool))
                return "Pass a valid tool name from tools/list.";

            string clean = unknownTool.Trim();
            if (ToolAliases.TryGetValue(clean, out string aliasHint))
            {
                return $"Unknown tool '{clean}'. Did you mean: {aliasHint}?";
            }

            if (registeredTools == null)
                return $"Call tools/list to see available tool names.";

            string bestMatch = FindClosestName(clean, registeredTools);
            if (!string.IsNullOrEmpty(bestMatch))
            {
                return $"Unknown tool '{clean}'. Did you mean '{bestMatch}'?";
            }

            return $"Unknown tool '{clean}'. Call tools/list to see available tool names.";
        }

        public static string SuggestClosestParameter(
            string toolName,
            Dictionary<string, object> providedArgs,
            IEnumerable<string> expectedParams)
        {
            if (providedArgs == null || providedArgs.Count == 0 || expectedParams == null)
                return null;

            var expectedList = expectedParams
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .Distinct(StringComparer.Ordinal)
                .ToList();
            if (expectedList.Count == 0)
                return null;

            var expectedSet = new HashSet<string>(expectedList, StringComparer.OrdinalIgnoreCase);
            foreach (var key in providedArgs.Keys)
            {
                if (string.IsNullOrWhiteSpace(key) || expectedSet.Contains(key))
                    continue;

                string best = FindClosestName(key, expectedList);
                if (!string.IsNullOrEmpty(best))
                {
                    string safeTool = string.IsNullOrWhiteSpace(toolName) ? "tool" : toolName;
                    return $"Parameter '{key}' is not recognized by '{safeTool}'. Did you mean '{best}'? Example: {safeTool}({best}=\"...\")";
                }
            }

            return null;
        }

        public static List<string> BuildReadVariablesHints(Dictionary<string, string> values, out int invalidCount)
        {
            var hints = new List<string>();
            invalidCount = 0;

            if (values == null || values.Count == 0)
                return hints;

            var invalidKeys = new List<string>();
            var appPrefixKeys = new List<string>();

            foreach (var kv in values)
            {
                string val = kv.Value ?? string.Empty;
                if (val.StartsWith("<Error:", StringComparison.OrdinalIgnoreCase))
                {
                    invalidCount++;
                    invalidKeys.Add(kv.Key);
                    if (kv.Key != null && kv.Key.StartsWith("Application.", StringComparison.OrdinalIgnoreCase))
                    {
                        appPrefixKeys.Add(kv.Key);
                    }
                }
            }

            if (invalidCount == 0)
                return hints;

            if (appPrefixKeys.Count > 0)
            {
                string sample = appPrefixKeys[0];
                string stripped = sample.Substring("Application.".Length);
                hints.Add($"{appPrefixKeys.Count}/{values.Count} invalid expression(s) use an 'Application.' prefix. Remove it and retry: read_variables(expressions=[\"{stripped}\"])");
            }

            int otherInvalid = invalidCount - appPrefixKeys.Count;
            if (otherInvalid > 0 && hints.Count < MaxHints)
            {
                string sample = invalidKeys.FirstOrDefault(k => k != null && !k.StartsWith("Application.", StringComparison.OrdinalIgnoreCase));
                hints.Add($"{otherInvalid}/{values.Count} expression(s) returned errors (e.g. '{sample}'). Verify the symbol name with read_pou() and ensure the app is downloaded via get_online_status().");
            }

            return TrimHints(hints);
        }

        public static List<string> BuildVisuCreateHints(string visuName, string fallbackReason, string importResult)
        {
            var hints = new List<string>();
            string reason = fallbackReason ?? string.Empty;
            string imp = importResult ?? string.Empty;
            bool loggedInRefused = reason.IndexOf("logged into", StringComparison.OrdinalIgnoreCase) >= 0;
            bool noChanges = string.Equals(imp, "no_changes", StringComparison.OrdinalIgnoreCase);

            if (loggedInRefused || noChanges)
            {
                string target = string.IsNullOrWhiteSpace(visuName) ? "<VisuName>" : visuName;
                if (loggedInRefused)
                {
                    hints.Add($"Native API rejected creating '{target}' because the IDE is currently logged into the PLC (importResult={imp}). Call plc_logout() first, then retry create_visualization(visu_name=\"{target}\").");
                }
                else
                {
                    hints.Add($"XML fallback for '{target}' reported no_changes; the visualization was NOT modified. Check plc_logout() and verify the target container exists before retrying create_visualization(visu_name=\"{target}\").");
                }
            }

            return TrimHints(hints);
        }

        public static List<string> TrimHints(List<string> hints)
        {
            if (hints == null || hints.Count <= MaxHints)
                return hints ?? new List<string>();
            return hints.Take(MaxHints).ToList();
        }

        private static string FindClosestName(string input, IEnumerable<string> candidates)
        {
            if (string.IsNullOrWhiteSpace(input) || candidates == null)
                return null;

            string needle = input.Trim().ToLowerInvariant();
            string[] needleTokens = needle.Split(new[] { '_', '-' }, StringSplitOptions.RemoveEmptyEntries);

            string best = null;
            double bestScore = double.MaxValue;

            foreach (var cand in candidates)
            {
                if (string.IsNullOrWhiteSpace(cand)) continue;
                string cLower = cand.Trim().ToLowerInvariant();
                if (cLower == needle) return cand;

                int dist = LevenshteinDistance(needle, cLower);
                double maxLen = Math.Max(needle.Length, cLower.Length);
                double score = dist / Math.Max(1.0, maxLen);

                // Reward substring match (e.g. "name" -> "visu_name")
                if (cLower.Contains(needle) || needle.Contains(cLower))
                {
                    score -= 0.35;
                }

                // Reward shared underscore tokens
                string[] candTokens = cLower.Split(new[] { '_', '-' }, StringSplitOptions.RemoveEmptyEntries);
                int shared = needleTokens.Count(t => candTokens.Contains(t));
                if (shared > 0)
                {
                    score -= 0.20 * shared;
                }

                if (score < bestScore)
                {
                    bestScore = score;
                    best = cand;
                }
            }

            // Require a reasonable similarity so totally unrelated names don't confuse callers
            return bestScore <= 0.65 ? best : null;
        }

        private static int LevenshteinDistance(string a, string b)
        {
            int n = a.Length;
            int m = b.Length;
            var d = new int[n + 1, m + 1];

            for (int i = 0; i <= n; i++) d[i, 0] = i;
            for (int j = 0; j <= m; j++) d[0, j] = j;

            for (int i = 1; i <= n; i++)
            {
                for (int j = 1; j <= m; j++)
                {
                    int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                    d[i, j] = Math.Min(
                        Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1),
                        d[i - 1, j - 1] + cost);
                }
            }
            return d[n, m];
        }
    }
}
