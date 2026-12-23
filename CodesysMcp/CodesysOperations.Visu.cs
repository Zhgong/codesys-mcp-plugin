using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using _3S.CoDeSys.ScriptEngine;
using _3S.CoDeSys.ScriptEngine.BasicFunctionality;

namespace CodesysMcp
{
    public class VisuObjectInfo
    {
        public string name { get; set; }
        public string kind { get; set; }
        public string typeGuid { get; set; }
        public string path { get; set; }
    }

    public class VisuListResult
    {
        public bool success { get; set; }
        public int count { get; set; }
        public List<VisuObjectInfo> visualizations { get; set; } = new List<VisuObjectInfo>();
        public string message { get; set; }
    }

    public class VisuExportResult
    {
        public bool success { get; set; }
        public string visuName { get; set; }
        public string path { get; set; }
        public long fileSizeBytes { get; set; }
        public bool recursive { get; set; }
        public int childCount { get; set; }
        public string warning { get; set; }
        public string message { get; set; }
    }

    public class VisuBindingItem
    {
        public string propertyName { get; set; }
        public string expression { get; set; }
        public string elementHint { get; set; }
    }

    public class VisuInspectResult
    {
        public bool success { get; set; }
        public string visuName { get; set; }
        public string xmlPath { get; set; }
        public int elementCount { get; set; }
        public int bindingCount { get; set; }
        public List<string> uniqueVariables { get; set; } = new List<string>();
        public List<VisuBindingItem> bindings { get; set; } = new List<VisuBindingItem>();
        public List<string> staticTexts { get; set; } = new List<string>();
        public string message { get; set; }
    }

    public class VisuXyCurveSpec
    {
        public string name { get; set; } = string.Empty;
        public string xVariable { get; set; } = string.Empty;
        public string yVariable { get; set; } = string.Empty;
        public string axis { get; set; } = string.Empty;
        public string baseType { get; set; } = "REAL";
        public int? lowerBound { get; set; }
        public int? upperBound { get; set; }
    }

    public class VisuControlSpec
    {
        public string type { get; set; } = "label"; // "button" | "toggle_button" | "label" | "textfield" | "display" | "lamp" | "push_switch" | "push_switch_led" | "rocker_switch" | "power_switch" | "rotary_switch" | "dip_switch" | "rectangle" | "rounded_rectangle" | "ellipse" | "bar_display" | "progress_bar" | "checkbox" | "slider" | "table" | "combo_box_array" | "xy_chart" | "histogram"
        public string text { get; set; } = string.Empty;
        public string variable { get; set; } = string.Empty;
        public string dataArray { get; set; } = string.Empty;
        public string xVariable { get; set; } = string.Empty;
        public string yVariable { get; set; } = string.Empty;
        public List<VisuXyCurveSpec> curves { get; set; } = null;
        public string taskName { get; set; } = string.Empty;
        public List<string> traceVariables { get; set; } = null;
        public string alarmExpression { get; set; } = string.Empty;
        public string alarmMessage { get; set; } = string.Empty;
        public string action { get; set; } = string.Empty; // "toggle" | "tap" | "st_code" | "write_variable" | "change_visu" | "open_dialog" | "close_dialog" | "none"
        public string stCode { get; set; } = string.Empty;
        public string targetVisu { get; set; } = string.Empty;
        public string dialogResult { get; set; } = string.Empty;
        public bool? dialogModal { get; set; } = null;
        public bool? dialogCentered { get; set; } = null;
        public List<string> frameReferences { get; set; } = null;
        public string toggleColorVariable { get; set; } = string.Empty;
        public string fillColor { get; set; } = string.Empty;
        public string frameColor { get; set; } = string.Empty;
        public string alarmFillColor { get; set; } = string.Empty;
        public string alarmFrameColor { get; set; } = string.Empty;
        public Dictionary<string, object> properties { get; set; } = null;
        public int x { get; set; } = 20;
        public int y { get; set; } = 20;
        public int width { get; set; } = 180;
        public int height { get; set; } = 40;
        public List<int[]> points { get; set; } = null;
        public int fontSize { get; set; } = 12;
    }

    public class NativeVisuControlMapping
    {
        public string NormalizedType { get; set; }
        public string EnumName { get; set; }
        public string RepositoryTypeName { get; set; }
        public string FallbackEnumName { get; set; }
        public string DefaultAction { get; set; }
        public bool UsesValueVariable { get; set; }
    }

    public class VisuCreateResult
    {
        public bool success { get; set; }
        public string visuName { get; set; }
        public int elementCount { get; set; }
        public string creationMode { get; set; }
        public string importResult { get; set; }
        public int conflictsResolved { get; set; }
        public string xmlPath { get; set; }
        public List<string> warnings { get; set; } = new List<string>();
        public List<string> hints { get; set; } = new List<string>();
        public string message { get; set; }
    }

    public class VisuElementInfo
    {
        public int index { get; set; }
        public int id { get; set; }
        public string name { get; set; } = string.Empty;
        public string type { get; set; } = string.Empty;
        public int? x { get; set; }
        public int? y { get; set; }
        public int? width { get; set; }
        public int? height { get; set; }
        public List<int[]> points { get; set; }
        public string text { get; set; } = string.Empty;
    }

    public class VisuElementPatch
    {
        public string op { get; set; } = string.Empty; // "add" | "update" | "delete"
        public int? id { get; set; }
        public string name { get; set; }
        public int? index { get; set; }

        public string type { get; set; }
        public string text { get; set; }
        public string variable { get; set; }
        public string dataArray { get; set; }
        public string xVariable { get; set; }
        public string yVariable { get; set; }
        public List<VisuXyCurveSpec> curves { get; set; }
        public string taskName { get; set; }
        public List<string> traceVariables { get; set; }
        public string alarmExpression { get; set; }
        public string alarmMessage { get; set; }
        public string action { get; set; }
        public string stCode { get; set; }
        public string targetVisu { get; set; }
        public string dialogResult { get; set; }
        public bool? dialogModal { get; set; }
        public bool? dialogCentered { get; set; }
        public List<string> frameReferences { get; set; }
        public string toggleColorVariable { get; set; }
        public string fillColor { get; set; }
        public string frameColor { get; set; }
        public string alarmFillColor { get; set; }
        public string alarmFrameColor { get; set; }
        public Dictionary<string, object> properties { get; set; }
        public int? x { get; set; }
        public int? y { get; set; }
        public int? width { get; set; }
        public int? height { get; set; }
        public List<int[]> points { get; set; }
        public int? fontSize { get; set; }
    }

    public class VisuEditResult
    {
        public bool success { get; set; }
        public string visuName { get; set; }
        public int elementsBefore { get; set; }
        public int elementsAfter { get; set; }
        public int added { get; set; }
        public int updated { get; set; }
        public int deleted { get; set; }
        public List<VisuElementInfo> elements { get; set; } = new List<VisuElementInfo>();
        public List<string> warnings { get; set; } = new List<string>();
        public List<string> hints { get; set; } = new List<string>();
        public string message { get; set; }
    }

    public class VisuImportResult
    {
        public bool success { get; set; }
        public string importResult { get; set; }
        public int conflictsResolved { get; set; }
        public int skippedCount { get; set; }
        public string xmlPath { get; set; }
        public string targetParent { get; set; }
        public string message { get; set; }
    }

    public static partial class CodesysOperations
    {
        private static readonly Dictionary<string, string> _visuTypeGuids = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "f18bec89-9fef-401d-9953-2f11739a6808", "Visualization" },
            { "f18bec89-d4a5-40a1-9e58-9f56009d58f4", "Visualization" },
            { "4d3fdb8f-ab50-4c35-9d3a-d4bb9bb9a628", "VisualizationManager" },
            { "0fdbf158-1ae0-47d9-9269-cd84be308e9d", "WebVisu" },
            { "bc63f5fa-d286-4786-994e-7b27e4f97bd5", "TargetVisu" },
            { "63784cbb-9ba0-45e6-9d69-babf3f040511", "GlobalTextList" },
            { "bb0b9044-714e-4614-ad3e-33cbdf34d16b", "GlobalImagePool" }
        };

        private static readonly Regex _qualifiedIecVarRegex = new Regex(
            @"^[A-Za-z_][A-Za-z0-9_]*(\.[A-Za-z_][A-Za-z0-9_]*)+(\[[^\]]+\])?$",
            RegexOptions.Compiled);

        private const string VisuElementTypeGuid = "{f86c2928-8614-4cca-824b-e819ac4d58c4}";
        private const string VisuMemberTypeGuid = "{c694e3a2-5c0b-4177-ab35-cb06bd5a6a02}";

        private static readonly HashSet<string> _visuBindingPropNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Variable",
            "TextVariable",
            "ToggleVariable",
            "TapVariable",
            "Invisible",
            "Deactivate",
            "ColorVariable",
            "DynamicText",
            "Expr",
            "InputVariable",
            "StVariable",
            "VariableName",
            "OutputVariable",
            "MinValue",
            "MaxValue"
        };

        private static readonly HashSet<string> _visuStaticTextPropNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Text",
            "DynamicText",
            "Tooltip"
        };

        public static string ClassifyVisuTypeGuid(string typeGuid)
        {
            if (string.IsNullOrWhiteSpace(typeGuid)) return null;
            string normalized = typeGuid.Trim().Trim('{', '}');
            return _visuTypeGuids.TryGetValue(normalized, out string kind) ? kind : null;
        }

        private static bool LooksLikeIecVariableExpression(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return false;
            string s = value.Trim();
            if (s.Length == 0 || s.Length > 200) return false;
            if (string.Equals(s, "TRUE", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(s, "FALSE", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(s, "NULL", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
            if (Guid.TryParse(s, out _)) return false;
            if (double.TryParse(s, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out _))
            {
                return false;
            }
            return Regex.IsMatch(s, @"[A-Za-z_]");
        }

        public static VisuInspectResult ParseVisuExportXml(string xmlContent, string visuName = null, string xmlPath = null)
        {
            var result = new VisuInspectResult
            {
                visuName = visuName ?? string.Empty,
                xmlPath = xmlPath ?? string.Empty
            };

            if (string.IsNullOrWhiteSpace(xmlContent))
            {
                result.success = false;
                result.message = "XML content is empty.";
                return result;
            }

            XDocument doc;
            try
            {
                doc = XDocument.Parse(xmlContent);
            }
            catch (Exception ex)
            {
                result.success = false;
                result.message = "Invalid Visu XML: " + ex.Message;
                return result;
            }

            var uniqueVars = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var uniqueTexts = new HashSet<string>(StringComparer.Ordinal);
            var bindingKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var elem in doc.Descendants())
            {
                var nAttr = elem.Attribute("n") ?? elem.Attribute("Name");
                if (nAttr == null || string.IsNullOrWhiteSpace(nAttr.Value)) continue;
                string propName = nAttr.Value.Trim();

                string valText = elem.HasElements ? null : (elem.Value ?? string.Empty).Trim();
                if (string.IsNullOrEmpty(valText)) continue;

                string elemHint = string.Empty;
                if (elem.Parent != null)
                {
                    var parentName = elem.Parent.Elements()
                        .FirstOrDefault(x =>
                        {
                            var xa = x.Attribute("n") ?? x.Attribute("Name");
                            if (xa == null) return false;
                            return string.Equals(xa.Value, "Name", StringComparison.OrdinalIgnoreCase) ||
                                   string.Equals(xa.Value, "ElementName", StringComparison.OrdinalIgnoreCase);
                        });
                    if (parentName != null && !parentName.HasElements)
                    {
                        elemHint = (parentName.Value ?? string.Empty).Trim();
                    }
                    else
                    {
                        var pa = elem.Parent.Attribute("n") ?? elem.Parent.Attribute("Name");
                        if (pa != null) elemHint = pa.Value;
                    }
                }

                if (_visuBindingPropNames.Contains(propName) && LooksLikeIecVariableExpression(valText))
                {
                    string dedupKey = propName + "|" + valText + "|" + elemHint;
                    if (bindingKeys.Add(dedupKey))
                    {
                        result.bindings.Add(new VisuBindingItem
                        {
                            propertyName = propName,
                            expression = valText,
                            elementHint = elemHint
                        });
                    }
                    uniqueVars.Add(valText);
                }

                if (_visuStaticTextPropNames.Contains(propName) &&
                    valText.Length > 0 &&
                    valText.Length <= 200 &&
                    !Regex.IsMatch(valText, @"^%[-+0 #]*\d*(\.\d+)?[a-zA-Z]$") &&
                    result.staticTexts.Count < 200 &&
                    uniqueTexts.Add(valText))
                {
                    result.staticTexts.Add(valText);
                }
            }

            // Parse native CODESYS VisualElementList entries (<Single Type="{f86c2928-8614-4cca-824b-e819ac4d58c4}">)
            var visualElements = doc.Descendants()
                .Where(e => string.Equals((string)e.Attribute("Type"), VisuElementTypeGuid, StringComparison.OrdinalIgnoreCase))
                .ToList();
            result.elementCount = visualElements.Count;

            foreach (var ve in visualElements)
            {
                string elemId = ve.Elements()
                    .FirstOrDefault(x => string.Equals((string)x.Attribute("Name"), "VisualElementIdentifier", StringComparison.OrdinalIgnoreCase))?.Value?.Trim() ?? string.Empty;
                string elemName = ve.Elements()
                    .FirstOrDefault(x => string.Equals((string)x.Attribute("Name"), "VisualElementName", StringComparison.OrdinalIgnoreCase))?.Value?.Trim() ?? string.Empty;
                string elemHint = !string.IsNullOrEmpty(elemId) && !string.IsNullOrEmpty(elemName)
                    ? $"{elemId} ({elemName})"
                    : (!string.IsNullOrEmpty(elemId) ? elemId : elemName);

                foreach (var member in ve.Descendants()
                    .Where(m => string.Equals((string)m.Attribute("Type"), VisuMemberTypeGuid, StringComparison.OrdinalIgnoreCase)))
                {
                    string idStr = member.Elements()
                        .FirstOrDefault(x => string.Equals((string)x.Attribute("Name"), "Id", StringComparison.OrdinalIgnoreCase))?.Value?.Trim();
                    var valElem = member.Elements()
                        .FirstOrDefault(x => string.Equals((string)x.Attribute("Name"), "Value", StringComparison.OrdinalIgnoreCase));
                    if (valElem == null || valElem.HasElements) continue;
                    if (!string.Equals((string)valElem.Attribute("Type"), "string", StringComparison.OrdinalIgnoreCase)) continue;

                    string valText = (valElem.Value ?? string.Empty).Trim();
                    if (string.IsNullOrEmpty(valText)) continue;
                    if (valText.StartsWith("<", StringComparison.Ordinal) && valText.EndsWith(">", StringComparison.Ordinal)) continue;

                    if (idStr == "390574330")
                    {
                        if (valText.Length <= 200 &&
                            !Regex.IsMatch(valText, @"^%[-+0 #]*\d*(\.\d+)?[a-zA-Z]$") &&
                            result.staticTexts.Count < 200 &&
                            uniqueTexts.Add(valText))
                        {
                            result.staticTexts.Add(valText);
                        }
                        continue;
                    }

                    string mappedProp = null;
                    if (idStr == "2477733581") mappedProp = "TextVariable";
                    else if (idStr == "1186196937") mappedProp = "ToggleVariable";
                    else if (idStr == "1999528970") mappedProp = "ToggleTapVariable";
                    else if (_qualifiedIecVarRegex.IsMatch(valText)) mappedProp = "Member_" + (idStr ?? "unknown");

                    if (mappedProp != null && LooksLikeIecVariableExpression(valText))
                    {
                        string dedupKey = mappedProp + "|" + valText + "|" + elemHint;
                        if (bindingKeys.Add(dedupKey))
                        {
                            result.bindings.Add(new VisuBindingItem
                            {
                                propertyName = mappedProp,
                                expression = valText,
                                elementHint = elemHint
                            });
                        }
                        uniqueVars.Add(valText);
                    }
                }

                // Also extract IEC variable references from native STSnippet input actions (e.g. Buttons)
                foreach (var stElem in ve.Descendants()
                    .Where(x => string.Equals((string)x.Attribute("Name"), "STSnippet", StringComparison.OrdinalIgnoreCase)))
                {
                    string stText = (stElem.Value ?? string.Empty).Trim();
                    if (string.IsNullOrEmpty(stText)) continue;
                    foreach (Match m in Regex.Matches(stText, @"\b([A-Za-z_][A-Za-z0-9_]*(?:\.[A-Za-z_][A-Za-z0-9_]*)+)\b"))
                    {
                        string varExpr = m.Groups[1].Value;
                        if (!LooksLikeIecVariableExpression(varExpr)) continue;
                        string dedupKey = "STSnippet|" + varExpr + "|" + elemHint;
                        if (bindingKeys.Add(dedupKey))
                        {
                            result.bindings.Add(new VisuBindingItem
                            {
                                propertyName = "STSnippet",
                                expression = varExpr,
                                elementHint = elemHint
                            });
                        }
                        uniqueVars.Add(varExpr);
                    }
                }
            }

            result.uniqueVariables = uniqueVars.OrderBy(v => v, StringComparer.OrdinalIgnoreCase).ToList();
            result.bindingCount = result.bindings.Count;
            result.success = true;
            result.message = $"Parsed {result.elementCount} element(s), {result.bindingCount} binding(s) ({result.uniqueVariables.Count} unique variable expression(s)) and {result.staticTexts.Count} text(s).";
            return result;
        }

        public static string NormalizeVisuColorExpression(string colorSpec)
        {
            if (string.IsNullOrWhiteSpace(colorSpec)) return null;
            string s = colorSpec.Trim();

            var rgbMatch = Regex.Match(s, @"^rgb\s*\(\s*(\d{1,3})\s*,\s*(\d{1,3})\s*,\s*(\d{1,3})\s*\)$", RegexOptions.IgnoreCase);
            if (rgbMatch.Success)
            {
                int r = Math.Max(0, Math.Min(255, int.Parse(rgbMatch.Groups[1].Value)));
                int g = Math.Max(0, Math.Min(255, int.Parse(rgbMatch.Groups[2].Value)));
                int b = Math.Max(0, Math.Min(255, int.Parse(rgbMatch.Groups[3].Value)));
                return $"16#FF{r:X2}{g:X2}{b:X2}";
            }

            var rgbaMatch = Regex.Match(s, @"^rgba\s*\(\s*(\d{1,3})\s*,\s*(\d{1,3})\s*,\s*(\d{1,3})\s*,\s*(\d{1,3})\s*\)$", RegexOptions.IgnoreCase);
            if (rgbaMatch.Success)
            {
                int r = Math.Max(0, Math.Min(255, int.Parse(rgbaMatch.Groups[1].Value)));
                int g = Math.Max(0, Math.Min(255, int.Parse(rgbaMatch.Groups[2].Value)));
                int b = Math.Max(0, Math.Min(255, int.Parse(rgbaMatch.Groups[3].Value)));
                int a = Math.Max(0, Math.Min(255, int.Parse(rgbaMatch.Groups[4].Value)));
                return $"16#{a:X2}{r:X2}{g:X2}{b:X2}";
            }

            var hex6 = Regex.Match(s, @"^#([0-9a-fA-F]{6})$");
            if (hex6.Success)
            {
                return "16#FF" + hex6.Groups[1].Value.ToUpperInvariant();
            }

            var hex8 = Regex.Match(s, @"^#([0-9a-fA-F]{8})$");
            if (hex8.Success)
            {
                return "16#" + hex8.Groups[1].Value.ToUpperInvariant();
            }

            return s;
        }

        public static bool TryParseStaticVisuColor(string colorSpec, out System.Drawing.Color color)
        {
            color = System.Drawing.Color.Empty;
            if (string.IsNullOrWhiteSpace(colorSpec)) return false;
            string s = colorSpec.Trim();

            var rgbMatch = Regex.Match(s, @"^rgb\s*\(\s*(\d{1,3})\s*,\s*(\d{1,3})\s*,\s*(\d{1,3})\s*\)$", RegexOptions.IgnoreCase);
            if (rgbMatch.Success)
            {
                int r = Math.Max(0, Math.Min(255, int.Parse(rgbMatch.Groups[1].Value)));
                int g = Math.Max(0, Math.Min(255, int.Parse(rgbMatch.Groups[2].Value)));
                int b = Math.Max(0, Math.Min(255, int.Parse(rgbMatch.Groups[3].Value)));
                color = System.Drawing.Color.FromArgb(255, r, g, b);
                return true;
            }

            var rgbaMatch = Regex.Match(s, @"^rgba\s*\(\s*(\d{1,3})\s*,\s*(\d{1,3})\s*,\s*(\d{1,3})\s*,\s*(\d{1,3})\s*\)$", RegexOptions.IgnoreCase);
            if (rgbaMatch.Success)
            {
                int r = Math.Max(0, Math.Min(255, int.Parse(rgbaMatch.Groups[1].Value)));
                int g = Math.Max(0, Math.Min(255, int.Parse(rgbaMatch.Groups[2].Value)));
                int b = Math.Max(0, Math.Min(255, int.Parse(rgbaMatch.Groups[3].Value)));
                int a = Math.Max(0, Math.Min(255, int.Parse(rgbaMatch.Groups[4].Value)));
                color = System.Drawing.Color.FromArgb(a, r, g, b);
                return true;
            }

            var hexMatch = Regex.Match(s, @"^(?:#|16#)([0-9a-fA-F]{6}|[0-9a-fA-F]{8})$", RegexOptions.IgnoreCase);
            if (hexMatch.Success)
            {
                string hex = hexMatch.Groups[1].Value;
                if (hex.Length == 6) hex = "FF" + hex;
                int a = Convert.ToInt32(hex.Substring(0, 2), 16);
                int r = Convert.ToInt32(hex.Substring(2, 2), 16);
                int g = Convert.ToInt32(hex.Substring(4, 2), 16);
                int b = Convert.ToInt32(hex.Substring(6, 2), 16);
                color = System.Drawing.Color.FromArgb(a, r, g, b);
                return true;
            }

            return false;
        }

        private static void ApplyVisuColorProperty(object elem, string stateAndKind, string colorSpec, List<string> warnings, string label)
        {
            if (string.IsNullOrWhiteSpace(colorSpec)) return;
            System.Drawing.Color staticColor;
            if (TryParseStaticVisuColor(colorSpec, out staticColor))
            {
                // Prefer static Colors.* for offline WYSIWYG rendering
                if (TrySetVisuProperty(elem, new[] { "Colors." + stateAndKind }, staticColor, null, null))
                {
                    return;
                }
                // Fallback to Color variables.* DWORD literal if static Colors.* is unsupported/rejected
                string expr = NormalizeVisuColorExpression(colorSpec);
                TrySetVisuProperty(elem, new[] { "Color variables." + stateAndKind }, expr, warnings, label);
            }
            else
            {
                // Dynamic PLC variable expression -> Color variables.*
                TrySetVisuProperty(elem, new[] { "Color variables." + stateAndKind }, colorSpec.Trim(), warnings, label);
            }
        }

        public static NativeVisuControlMapping ResolveNativeVisuControl(string type)
        {
            string norm = (type ?? "label").Trim().ToLowerInvariant();
            switch (norm)
            {
                case "button":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "button",
                        EnumName = "Button",
                        RepositoryTypeName = "VisuFbElemButton",
                        FallbackEnumName = "Button",
                        DefaultAction = string.Empty
                    };
                case "toggle_button":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "toggle_button",
                        EnumName = "Button",
                        RepositoryTypeName = "VisuFbElemButton",
                        FallbackEnumName = "Button",
                        DefaultAction = "toggle"
                    };
                case "label":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "label",
                        EnumName = null,
                        RepositoryTypeName = "VisuFbLabel",
                        FallbackEnumName = "Rectangle"
                    };
                case "textfield":
                case "text_field":
                case "display":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = norm,
                        EnumName = null,
                        RepositoryTypeName = "VisuFbElemTextfield",
                        FallbackEnumName = "Rectangle"
                    };
                case "lamp":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "lamp",
                        EnumName = "Lamp",
                        RepositoryTypeName = "VisuFbElemLamp",
                        FallbackEnumName = "Ellipse",
                        UsesValueVariable = true
                    };
                case "push_switch":
                case "switch":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = norm,
                        EnumName = "PushSwitch",
                        RepositoryTypeName = "VisuFbElemPushSwitch",
                        FallbackEnumName = "Button",
                        UsesValueVariable = true
                    };
                case "push_switch_led":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "push_switch_led",
                        EnumName = "PushSwitchLed",
                        RepositoryTypeName = "VisuFbElemPushSwitchLed",
                        FallbackEnumName = "Button",
                        UsesValueVariable = true
                    };
                case "rocker_switch":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "rocker_switch",
                        EnumName = "RockerSwitch",
                        RepositoryTypeName = "VisuFbElemRockerSwitch",
                        FallbackEnumName = "Button",
                        UsesValueVariable = true
                    };
                case "power_switch":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "power_switch",
                        EnumName = "PowerSwitch",
                        RepositoryTypeName = "VisuFbElemPowerSwitch",
                        FallbackEnumName = "Button",
                        UsesValueVariable = true
                    };
                case "rotary_switch":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "rotary_switch",
                        EnumName = "RotarySwitch",
                        RepositoryTypeName = "VisuFbElemRotarySwitch",
                        FallbackEnumName = "Button",
                        UsesValueVariable = true
                    };
                case "dip_switch":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "dip_switch",
                        EnumName = "DipSwitch",
                        RepositoryTypeName = "VisuFbElemDipSwitch",
                        FallbackEnumName = "Button",
                        UsesValueVariable = true
                    };
                case "rectangle":
                case "rect":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "rectangle",
                        EnumName = "Rectangle",
                        RepositoryTypeName = "VisuFbElemSimple",
                        FallbackEnumName = "Rectangle"
                    };
                case "rounded_rectangle":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "rounded_rectangle",
                        EnumName = "RoundedRectangle",
                        RepositoryTypeName = "VisuFbElemSimple",
                        FallbackEnumName = "RoundedRectangle"
                    };
                case "ellipse":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "ellipse",
                        EnumName = "Ellipse",
                        RepositoryTypeName = "VisuFbElemSimple",
                        FallbackEnumName = "Ellipse"
                    };
                case "line":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "line",
                        EnumName = "Line",
                        RepositoryTypeName = "VisuFbElemLine",
                        FallbackEnumName = "Line"
                    };
                case "polygon":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "polygon",
                        EnumName = "Polygon",
                        RepositoryTypeName = "VisuFbElemPolygon",
                        FallbackEnumName = "Polygon"
                    };
                case "polyline":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "polyline",
                        EnumName = "Polyline",
                        RepositoryTypeName = "VisuFbElemPolygon",
                        FallbackEnumName = "Polyline"
                    };
                case "bezier_curve":
                case "bezier":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "bezier_curve",
                        EnumName = "BezierCurve",
                        RepositoryTypeName = "VisuFbElemPolygon",
                        FallbackEnumName = "BezierCurve"
                    };
                case "bar_display":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "bar_display",
                        EnumName = null,
                        RepositoryTypeName = "VisuFbElemBarDisplay",
                        FallbackEnumName = "Rectangle",
                        UsesValueVariable = true
                    };
                case "progress_bar":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "progress_bar",
                        EnumName = null,
                        RepositoryTypeName = "VisuFbProgressBar",
                        FallbackEnumName = "Rectangle",
                        UsesValueVariable = true
                    };
                case "checkbox":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "checkbox",
                        EnumName = null,
                        RepositoryTypeName = "VisuFbCheckbox",
                        FallbackEnumName = "Button",
                        UsesValueVariable = true
                    };
                case "slider":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "slider",
                        EnumName = null,
                        RepositoryTypeName = "VisuFbElemSlider",
                        FallbackEnumName = "Rectangle",
                        UsesValueVariable = true
                    };
                case "meter":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "meter",
                        EnumName = null,
                        RepositoryTypeName = "VisuFbElemMeter",
                        FallbackEnumName = "Rectangle",
                        UsesValueVariable = true
                    };
                case "meter_90":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "meter_90",
                        EnumName = null,
                        RepositoryTypeName = "VisuFbElemMeter90",
                        FallbackEnumName = "Rectangle",
                        UsesValueVariable = true
                    };
                case "meter_180":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "meter_180",
                        EnumName = null,
                        RepositoryTypeName = "VisuFbElemMeter180",
                        FallbackEnumName = "Rectangle",
                        UsesValueVariable = true
                    };
                case "meter_360":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "meter_360",
                        EnumName = null,
                        RepositoryTypeName = "VisuFbElemMeter360",
                        FallbackEnumName = "Rectangle",
                        UsesValueVariable = true
                    };
                case "potentiometer":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "potentiometer",
                        EnumName = null,
                        RepositoryTypeName = "VisuFbElemPotentiometer",
                        FallbackEnumName = "Rectangle",
                        UsesValueVariable = true
                    };
                case "potentiometer_360":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "potentiometer_360",
                        EnumName = null,
                        RepositoryTypeName = "VisuFbElemPotentiometer360",
                        FallbackEnumName = "Rectangle",
                        UsesValueVariable = true
                    };
                case "spin_control":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "spin_control",
                        EnumName = null,
                        RepositoryTypeName = "VisuFbElemSpinControl",
                        FallbackEnumName = "Rectangle",
                        UsesValueVariable = true
                    };
                case "combo_box":
                case "combo_box_integer":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = norm,
                        EnumName = null,
                        RepositoryTypeName = "VisuFbComboBoxInteger",
                        FallbackEnumName = "Rectangle",
                        UsesValueVariable = true
                    };
                case "combo_box_array":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "combo_box_array",
                        EnumName = null,
                        RepositoryTypeName = "VisuFbComboBoxArray",
                        FallbackEnumName = "Rectangle",
                        UsesValueVariable = true
                    };
                case "radio_button":
                case "radio_buttons":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = norm,
                        EnumName = null,
                        RepositoryTypeName = "VisuFbRadioButton",
                        FallbackEnumName = "Rectangle",
                        UsesValueVariable = true
                    };
                case "frame":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "frame",
                        EnumName = "Frame",
                        RepositoryTypeName = "VisuFbFrame",
                        FallbackEnumName = "Frame"
                    };
                case "table":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "table",
                        EnumName = null,
                        RepositoryTypeName = "VisuFbElemTable",
                        FallbackEnumName = "Rectangle"
                    };
                case "xy_chart":
                case "xychart":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "xy_chart",
                        EnumName = null,
                        RepositoryTypeName = "VisuFbElemXYChart",
                        FallbackEnumName = "Rectangle"
                    };
                case "histogram":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "histogram",
                        EnumName = null,
                        RepositoryTypeName = "VisuFbHistogram",
                        FallbackEnumName = "Rectangle"
                    };
                case "trend":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "trend",
                        EnumName = null,
                        RepositoryTypeName = "VisuFbElemTrend",
                        FallbackEnumName = "Rectangle"
                    };
                case "runtime_trace":
                case "runtimetrace":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "runtime_trace",
                        EnumName = null,
                        RepositoryTypeName = "VisuFbElemRuntimeTrace",
                        FallbackEnumName = "Rectangle"
                    };
                case "alarm_banner":
                case "alarmbanner":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "alarm_banner",
                        EnumName = null,
                        RepositoryTypeName = "VisuFbElemAlarmBanner",
                        FallbackEnumName = "Rectangle"
                    };
                case "alarm_table":
                case "alarmtable":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "alarm_table",
                        EnumName = null,
                        RepositoryTypeName = "VisuFbElemAlarmTable",
                        FallbackEnumName = "Rectangle"
                    };
                default:
                    {
                        string rawType = (type ?? "label").Trim();
                        if (rawType.StartsWith("VisuFb", StringComparison.OrdinalIgnoreCase))
                        {
                            return new NativeVisuControlMapping
                            {
                                NormalizedType = rawType,
                                EnumName = null,
                                RepositoryTypeName = rawType,
                                FallbackEnumName = "Rectangle"
                            };
                        }
                        return new NativeVisuControlMapping
                        {
                            NormalizedType = norm,
                            EnumName = "Rectangle",
                            RepositoryTypeName = "VisuFbElemSimple",
                            FallbackEnumName = "Rectangle"
                        };
                    }
            }
        }

        private static void CollectVisuNodes(IScriptTreeObject treeObj, string parentPath, List<VisuObjectInfo> list)
        {
            if (treeObj == null) return;
            var children = treeObj.get_children(false);
            if (children == null) return;

            foreach (var child in children)
            {
                if (child == null) continue;
                var obj = child.BaseObject;
                if (obj == null) continue;
                string name = obj.get_name();
                if (string.IsNullOrWhiteSpace(name)) continue;

                string relPath = string.IsNullOrEmpty(parentPath) ? name : (parentPath + "/" + name);
                string typeGuid = obj.type.ToString();
                string kind = ClassifyVisuTypeGuid(typeGuid);
                if (kind != null)
                {
                    list.Add(new VisuObjectInfo
                    {
                        name = name,
                        kind = kind,
                        typeGuid = typeGuid,
                        path = relPath
                    });
                }

                var childTree = child as IScriptTreeObject ?? GetExtension<IScriptTreeObject>(child);
                if (childTree != null)
                {
                    CollectVisuNodes(childTree, relPath, list);
                }
            }
        }

        public static VisuListResult ListVisualizations()
        {
            return CodesysContext.RunOnPrimaryThread(() =>
            {
                var proj = CodesysContext.PrimaryProject;
                if (proj == null) throw new InvalidOperationException("No active project open.");

                var treeObj = proj as IScriptTreeObject ?? GetExtension<IScriptTreeObject>(CodesysContext.PrimaryProjectExtended);
                var items = new List<VisuObjectInfo>();
                if (treeObj != null)
                {
                    CollectVisuNodes(treeObj, string.Empty, items);
                }

                return new VisuListResult
                {
                    success = true,
                    count = items.Count,
                    visualizations = items,
                    message = $"Found {items.Count} visualization object(s)."
                };
            });
        }

        public static bool ResolveVisuExportRecursive(string typeGuid, bool hasChildren, bool? requestedRecursive)
        {
            if (requestedRecursive.HasValue) return requestedRecursive.Value;
            if (hasChildren) return true;
            return string.Equals(ClassifyVisuTypeGuid(typeGuid), "VisualizationManager", StringComparison.OrdinalIgnoreCase);
        }

        public static VisuExportResult ExportVisuXml(string visuName, string outputPath = null, bool? recursive = null)
        {
            if (string.IsNullOrWhiteSpace(visuName))
                throw new ArgumentException("Parameter 'visu_name' is required.");

            return CodesysContext.RunOnPrimaryThread(() =>
            {
                var proj = CodesysContext.PrimaryProject;
                if (proj == null) throw new InvalidOperationException("No active project open.");

                var obj = FindObjectByName(visuName.Trim());
                if (obj == null) throw new InvalidOperationException($"Visualization object '{visuName}' not found.");

                var obj2 = obj as IScriptObject2 ?? GetExtension<IScriptObject2>(obj);
                if (obj2 == null) throw new InvalidOperationException($"Object '{visuName}' does not implement IScriptObject2.export_native.");

                var treeObj = obj as IScriptTreeObject ?? GetExtension<IScriptTreeObject>(obj);
                int childCount = 0;
                if (treeObj != null)
                {
                    var children = treeObj.get_children(false);
                    if (children != null) childCount = children.Count();
                }

                var scriptObj = obj as IScriptObject ?? (obj as IExtendedObject<IScriptObject>)?.BaseObject;
                string typeGuid = scriptObj != null ? scriptObj.type.ToString() : string.Empty;
                bool effectiveRecursive = ResolveVisuExportRecursive(typeGuid, childCount > 0, recursive);
                string warning = (!effectiveRecursive && childCount > 0)
                    ? $"Object '{visuName.Trim()}' has {childCount} child object(s); exporting with recursive=false excludes children and re-importing with overwrite=true will drop them."
                    : null;

                string destPath = string.IsNullOrWhiteSpace(outputPath)
                    ? Path.Combine(Path.GetTempPath(), "codesys_visu_exports", $"{visuName.Trim()}_{DateTime.UtcNow:yyyyMMdd_HHmmss_fff}.export")
                    : outputPath.Trim();

                string dir = Path.GetDirectoryName(destPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                obj2.export_native(destPath, effectiveRecursive, null, null);
                if (!File.Exists(destPath))
                    throw new IOException($"Native export did not produce output file: {destPath}");

                var fi = new FileInfo(destPath);
                return new VisuExportResult
                {
                    success = true,
                    visuName = visuName.Trim(),
                    path = destPath,
                    fileSizeBytes = fi.Length,
                    recursive = effectiveRecursive,
                    childCount = childCount,
                    warning = warning,
                    message = $"Exported '{visuName.Trim()}' to '{destPath}' ({fi.Length} bytes, recursive={effectiveRecursive}, childCount={childCount})."
                };
            });
        }

        public static VisuInspectResult InspectVisuBindings(string visuName = null, string xmlPath = null)
        {
            if (!string.IsNullOrWhiteSpace(xmlPath))
            {
                string path = xmlPath.Trim();
                if (!File.Exists(path))
                    throw new FileNotFoundException("Visu XML file not found: " + path);
                string xml = File.ReadAllText(path, Encoding.UTF8);
                return ParseVisuExportXml(xml, visuName ?? Path.GetFileNameWithoutExtension(path), path);
            }

            if (string.IsNullOrWhiteSpace(visuName))
                throw new ArgumentException("Either 'visu_name' or 'xml_path' is required.");

            var exportRes = ExportVisuXml(visuName.Trim(), null, false);
            try
            {
                string xml = File.ReadAllText(exportRes.path, Encoding.UTF8);
                return ParseVisuExportXml(xml, visuName.Trim(), exportRes.path);
            }
            finally
            {
                try
                {
                    if (File.Exists(exportRes.path)) File.Delete(exportRes.path);
                }
                catch { }
            }
        }

        private sealed class McpNativeImportHandler : INativeImportHandler
        {
            private readonly bool _overwrite;
            public int ConflictCount { get; private set; }
            public int SkippedCount { get; private set; }
            public Exception LastException { get; private set; }

            public McpNativeImportHandler(bool overwrite)
            {
                _overwrite = overwrite;
            }

            public NativeImportResolve conflict(string name, IExtendedObject<IScriptObject> existingObject, Guid newguid)
            {
                ConflictCount++;
                return _overwrite ? NativeImportResolve.replace : NativeImportResolve.skip;
            }

            public void progress(string name, IExtendedObject<IScriptObject> pastedObject, Exception exception)
            {
                if (exception != null)
                {
                    LastException = exception;
                }
            }

            public void skipped(IList<object> name)
            {
                SkippedCount += (name != null ? name.Count : 1);
            }
        }

        public static VisuImportResult ImportVisuXml(string xmlPath, string parentPath = null, bool overwrite = true)
        {
            if (string.IsNullOrWhiteSpace(xmlPath))
                throw new ArgumentException("Parameter 'xml_path' is required.");

            string path = xmlPath.Trim();
            if (!File.Exists(path))
                throw new FileNotFoundException("Visu XML file not found: " + path);

            // Validate XML well-formedness before invoking native import
            XDocument.Load(path);

            return CodesysContext.RunOnPrimaryThread(() =>
            {
                var proj = CodesysContext.PrimaryProject;
                if (proj == null) throw new InvalidOperationException("No active project open.");

                object targetObj = string.IsNullOrWhiteSpace(parentPath)
                    ? (GetActiveApplicationObject(proj) ?? proj)
                    : (FindObjectByName(parentPath.Trim()) ?? EnsureFolderPath(parentPath.Trim()));

                var targetObj2 = targetObj as IScriptObject2 ?? GetExtension<IScriptObject2>(targetObj);
                if (targetObj2 == null)
                    throw new InvalidOperationException($"Target container '{parentPath ?? "Application"}' does not implement IScriptObject2.import_native.");

                var handler = new McpNativeImportHandler(overwrite);
                NativeImportResult importRes = targetObj2.import_native(path, null, handler);
                bool ok = importRes == NativeImportResult.ok ||
                          importRes == NativeImportResult.no_changes ||
                          (!overwrite && importRes == NativeImportResult.skipped);

                string errSuffix = handler.LastException != null ? $" Error: {handler.LastException.Message}" : string.Empty;
                return new VisuImportResult
                {
                    success = ok,
                    importResult = importRes.ToString(),
                    conflictsResolved = handler.ConflictCount,
                    skippedCount = handler.SkippedCount,
                    xmlPath = path,
                    targetParent = parentPath ?? "Application",
                    message = $"import_native returned '{importRes}' for '{path}' (conflictsResolved={handler.ConflictCount}, skipped={handler.SkippedCount}).{errSuffix}"
                };
            });
        }

        private static string XmlEsc(string s)
        {
            return System.Security.SecurityElement.Escape(s ?? string.Empty) ?? string.Empty;
        }

        public static string BuildNativeVisuXml(string visuName, int width, int height, IList<VisuControlSpec> controls)
        {
            if (string.IsNullOrWhiteSpace(visuName))
                throw new ArgumentException("Parameter 'visu_name' is required.");

            string safeName = XmlEsc(visuName.Trim());
            int canvasW = width > 0 ? width : 800;
            int canvasH = height > 0 ? height : 600;
            var list = controls ?? new List<VisuControlSpec>();

            string visuGuid = Guid.NewGuid().ToString();
            string parentAppGuid = Guid.NewGuid().ToString();
            string ts = DateTime.UtcNow.Ticks.ToString();

            var sb = new StringBuilder();
            sb.AppendLine("<ExportFile>");
            sb.AppendLine("  <StructuredView Guid=\"{d9b2b2cc-ea99-4c3b-aa42-1e5c49e65b84}\">");
            sb.AppendLine("<Single xml:space=\"preserve\" Type=\"{3daac5e4-660e-42e4-9cea-3711b98bfb63}\" Method=\"IArchivable\">");
            sb.AppendLine("  <Null Name=\"Profile\" />");
            sb.AppendLine("  <List2 Name=\"EntryList\">");
            sb.AppendLine("    <Single Type=\"{6198ad31-4b98-445c-927f-3258a0e82fe3}\" Method=\"IArchivable\">");
            sb.AppendLine("      <Single Name=\"IsRoot\" Type=\"bool\">True</Single>");
            sb.AppendLine("      <Single Name=\"MetaObject\" Type=\"{81297157-7ec9-45ce-845e-84cab2b88ade}\" Method=\"IArchivable\">");
            sb.AppendLine($"        <Single Name=\"Guid\" Type=\"System.Guid\">{visuGuid}</Single>");
            sb.AppendLine($"        <Single Name=\"ParentGuid\" Type=\"System.Guid\">{parentAppGuid}</Single>");
            sb.AppendLine($"        <Single Name=\"Name\" Type=\"string\">{safeName}</Single>");
            sb.AppendLine("        <Dictionary Type=\"{2c41fa04-1834-41c1-816e-303c7aa2c05b}\" Name=\"Properties\">");
            sb.AppendLine("          <Entry>");
            sb.AppendLine("            <Key><Single Type=\"System.Guid\">477d844b-9b2a-407e-90a4-d36fd6dde2fc</Single></Key>");
            sb.AppendLine("            <Value>");
            sb.AppendLine("              <Single Type=\"{477d844b-9b2a-407e-90a4-d36fd6dde2fc}\" Method=\"IArchivable\">");
            sb.AppendLine("                <Single Name=\"VisuUsageType\" Type=\"int\">0</Single>");
            sb.AppendLine($"                <Single Name=\"SizeX\" Type=\"int\">{canvasW}</Single>");
            sb.AppendLine($"                <Single Name=\"SizeY\" Type=\"int\">{canvasH}</Single>");
            sb.AppendLine("                <Single Name=\"IsStartVisu\" Type=\"bool\">False</Single>");
            sb.AppendLine("                <Single Name=\"VisuSizeMode\" Type=\"{34718b76-91f6-43de-8c65-b77e0b1ee621}\">AutoDetect</Single>");
            sb.AppendLine("                <Single Name=\"Internal\" Type=\"bool\">False</Single>");
            sb.AppendLine("                <Single Name=\"DialogIsOpaque\" Type=\"bool\">False</Single>");
            sb.AppendLine("                <Single Name=\"DialogIsOpaqueIsSet\" Type=\"bool\">False</Single>");
            sb.AppendLine("                <Single Name=\"UseParentSizeProperties\" Type=\"bool\">True</Single>");
            sb.AppendLine("                <Null Name=\"ToolboxCategory\" />");
            sb.AppendLine("                <Null Name=\"ToolboxImageId\" />");
            sb.AppendLine("                <Single Name=\"IsCustomCategory\" Type=\"bool\">False</Single>");
            sb.AppendLine("              </Single>");
            sb.AppendLine("            </Value>");
            sb.AppendLine("          </Entry>");
            sb.AppendLine("        </Dictionary>");
            sb.AppendLine("        <Single Name=\"TypeGuid\" Type=\"System.Guid\">f18bec89-9fef-401d-9953-2f11739a6808</Single>");
            sb.AppendLine("        <Null Name=\"EmbeddedTypeGuids\" />");
            sb.AppendLine($"        <Single Name=\"Timestamp\" Type=\"long\">{ts}</Single>");
            sb.AppendLine("      </Single>");
            sb.AppendLine("      <Single Name=\"Object\" Type=\"{f18bec89-9fef-401d-9953-2f11739a6808}\" Method=\"IArchivable\">");
            sb.AppendLine("        <Null Name=\"LastVisuLanguageModelEntry\" />");
            sb.AppendLine($"        <Single Name=\"UniqueIdGenerator\" Type=\"string\">{list.Count + 10}</Single>");
            sb.AppendLine("        <Single Name=\"VisualElemList\" Type=\"{f285c9a3-7019-446b-b98c-ccec3a0af8fa}\" Method=\"IArchivable\">");
            sb.AppendLine("          <List Name=\"VisualElementList\" Type=\"{ef9d0b20-c96e-48db-b361-2ded4063150e}\">");

            for (int i = 0; i < list.Count; i++)
            {
                var ctrl = list[i] ?? new VisuControlSpec();
                string ctype = (ctrl.type ?? "label").Trim().ToLowerInvariant();
                int elemId = i + 1;
                string ident = $"GenElemInst_{elemId}";
                int w = ctrl.width > 0 ? ctrl.width : 180;
                int h = ctrl.height > 0 ? ctrl.height : 40;
                int cx = ctrl.x + w / 2;
                int cy = ctrl.y + h / 2;
                int fontSz = ctrl.fontSize > 0 ? ctrl.fontSize : 12;
                string textVal = XmlEsc(ctrl.text ?? string.Empty);
                string varVal = XmlEsc(ctrl.variable ?? string.Empty);
                bool isToggle = (ctype == "toggle_button" || ctype == "button") && !string.IsNullOrWhiteSpace(ctrl.variable);
                bool isDisplay = (ctype == "display" || ctype == "textfield" || ctype == "text_field") && !string.IsNullOrWhiteSpace(ctrl.variable);
                int fillColor = isToggle ? -2565928 : (isDisplay ? -986896 : -1); // light gray button, off-white display, white label

                sb.AppendLine("            <Single Type=\"{f86c2928-8614-4cca-824b-e819ac4d58c4}\" Method=\"IArchivable\">");
                if (isToggle)
                {
                    sb.AppendLine("              <Array Name=\"ConfiguredComplexInputs\" Type=\"{1de566f6-72a7-494c-9353-9a418172c96e}\">");
                    sb.AppendLine("                <Single Type=\"{1de566f6-72a7-494c-9353-9a418172c96e}\" Method=\"IArchivable\">");
                    sb.AppendLine("                  <Null Name=\"DescriptionTree\" />");
                    sb.AppendLine("                  <Single Name=\"VisualElemMemberList\" Type=\"{17e26cd1-bb9b-47fe-a3d5-18fcd63b9c96}\" Method=\"IArchivable\">");
                    sb.AppendLine("                    <List Name=\"VisualElemMemberList\" Type=\"{a4b83bea-3742-489c-9fe8-d96d68dba7ab}\">");
                    sb.AppendLine("                      <Single Type=\"{c694e3a2-5c0b-4177-ab35-cb06bd5a6a02}\" Method=\"IArchivable\">");
                    sb.AppendLine("                        <Single Name=\"Id\" Type=\"long\">1186196937</Single>");
                    sb.AppendLine($"                        <Single Name=\"Value\" Type=\"string\">{varVal}</Single>");
                    sb.AppendLine("                      </Single>");
                    sb.AppendLine("                    </List>");
                    sb.AppendLine("                  </Single>");
                    sb.AppendLine("                  <Single Name=\"SignatureName\" Type=\"string\">Visu_ToggleInput</Single>");
                    sb.AppendLine("                  <Single Name=\"Name\" Type=\"string\">Toggle</Single>");
                    sb.AppendLine("                  <Single Name=\"Description\" Type=\"string\">Configure the toggling of a Boolean variable</Single>");
                    sb.AppendLine("                </Single>");
                    sb.AppendLine("              </Array>");
                }
                else
                {
                    sb.AppendLine("              <Array Name=\"ConfiguredComplexInputs\" Type=\"{1de566f6-72a7-494c-9353-9a418172c96e}\" />");
                }

                sb.AppendLine("              <List Name=\"Elements\" Type=\"System.Collections.ArrayList\" />");
                sb.AppendLine("              <Null Name=\"VisualElementDescription\" />");
                sb.AppendLine("              <Single Name=\"VisualElemMemberList\" Type=\"{17e26cd1-bb9b-47fe-a3d5-18fcd63b9c96}\" Method=\"IArchivable\">");
                sb.AppendLine("                <List Name=\"VisualElemMemberList\" Type=\"{a4b83bea-3742-489c-9fe8-d96d68dba7ab}\">");

                Action<long, string, string> addMember = (id, typeName, val) =>
                {
                    sb.AppendLine("                  <Single Type=\"{c694e3a2-5c0b-4177-ab35-cb06bd5a6a02}\" Method=\"IArchivable\">");
                    sb.AppendLine($"                    <Single Name=\"Id\" Type=\"long\">{id}</Single>");
                    sb.AppendLine($"                    <Single Name=\"Value\" Type=\"{typeName}\">{val}</Single>");
                    sb.AppendLine("                  </Single>");
                };

                addMember(571893170, "string", string.Empty);
                addMember(1225741287, "string", "VISU_ST_STYLE");
                addMember(1869484343, "short", "5");

                sb.AppendLine("                  <Single Type=\"{c694e3a2-5c0b-4177-ab35-cb06bd5a6a02}\" Method=\"IArchivable\">");
                sb.AppendLine("                    <Single Name=\"Id\" Type=\"long\">494569607</Single>");
                sb.AppendLine("                    <List Name=\"Value\" Type=\"System.Collections.ArrayList\">");
                sb.AppendLine("                      <Single Type=\"{fa491db2-51ff-4bc1-9cd0-ce8c94ff6216}\" Method=\"IArchivable\">");
                sb.AppendLine("                        <Single Name=\"Color\" Type=\"int\">-16777216</Single>");
                sb.AppendLine("                        <Single Name=\"CanonicalName\" Type=\"string\">BasicElement-Frame-Color</Single>");
                sb.AppendLine("                      </Single>");
                sb.AppendLine("                    </List>");
                sb.AppendLine("                  </Single>");

                sb.AppendLine("                  <Single Type=\"{c694e3a2-5c0b-4177-ab35-cb06bd5a6a02}\" Method=\"IArchivable\">");
                sb.AppendLine("                    <Single Name=\"Id\" Type=\"long\">2812299069</Single>");
                sb.AppendLine("                    <List Name=\"Value\" Type=\"System.Collections.ArrayList\">");
                sb.AppendLine("                      <Single Type=\"{fa491db2-51ff-4bc1-9cd0-ce8c94ff6216}\" Method=\"IArchivable\">");
                sb.AppendLine($"                        <Single Name=\"Color\" Type=\"int\">{fillColor}</Single>");
                sb.AppendLine("                        <Single Name=\"CanonicalName\" Type=\"string\">BasicElement-Fill-Color</Single>");
                sb.AppendLine("                      </Single>");
                sb.AppendLine("                    </List>");
                sb.AppendLine("                  </Single>");

                sb.AppendLine("                  <Single Type=\"{c694e3a2-5c0b-4177-ab35-cb06bd5a6a02}\" Method=\"IArchivable\">");
                sb.AppendLine("                    <Single Name=\"Id\" Type=\"long\">135947015</Single>");
                sb.AppendLine("                    <List Name=\"Value\" Type=\"System.Collections.ArrayList\">");
                sb.AppendLine("                      <Single Type=\"{fa491db2-51ff-4bc1-9cd0-ce8c94ff6216}\" Method=\"IArchivable\">");
                sb.AppendLine("                        <Single Name=\"Color\" Type=\"int\">-65536</Single>");
                sb.AppendLine("                        <Single Name=\"CanonicalName\" Type=\"string\">BasicElement-Alarm-Frame-Color</Single>");
                sb.AppendLine("                      </Single>");
                sb.AppendLine("                    </List>");
                sb.AppendLine("                  </Single>");

                sb.AppendLine("                  <Single Type=\"{c694e3a2-5c0b-4177-ab35-cb06bd5a6a02}\" Method=\"IArchivable\">");
                sb.AppendLine("                    <Single Name=\"Id\" Type=\"long\">493260384</Single>");
                sb.AppendLine("                    <List Name=\"Value\" Type=\"System.Collections.ArrayList\">");
                sb.AppendLine("                      <Single Type=\"{fa491db2-51ff-4bc1-9cd0-ce8c94ff6216}\" Method=\"IArchivable\">");
                sb.AppendLine("                        <Single Name=\"Color\" Type=\"int\">-12337</Single>");
                sb.AppendLine("                        <Single Name=\"CanonicalName\" Type=\"string\">BasicElement-Alarm-Fill-Color</Single>");
                sb.AppendLine("                      </Single>");
                sb.AppendLine("                    </List>");
                sb.AppendLine("                  </Single>");

                addMember(2340015797, "string", "HCENTER");
                addMember(2565699834, "string", "VCENTER");
                addMember(4134387352, "string", "NONE");
                addMember(1603690730, "string", "Arial");
                addMember(4253639993, "short", fontSz.ToString());
                addMember(2729990903, "uint", "0");
                addMember(1213979116, "uint", "0");
                addMember(3488306084, "uint", "4278190080");

                sb.AppendLine("                  <Single Type=\"{c694e3a2-5c0b-4177-ab35-cb06bd5a6a02}\" Method=\"IArchivable\">");
                sb.AppendLine("                    <Single Name=\"Id\" Type=\"long\">663104332</Single>");
                sb.AppendLine("                    <List Name=\"Value\" Type=\"System.Collections.ArrayList\">");
                sb.AppendLine("                      <Single Type=\"{fa491db2-51ff-4bc1-9cd0-ce8c94ff6216}\" Method=\"IArchivable\">");
                sb.AppendLine("                        <Single Name=\"Color\" Type=\"int\">-11711155</Single>");
                sb.AppendLine("                        <Single Name=\"CanonicalName\" Type=\"string\">Font-Default-Color</Single>");
                sb.AppendLine("                      </Single>");
                sb.AppendLine("                    </List>");
                sb.AppendLine("                  </Single>");

                addMember(1999528970, "string", "&lt;toggle/tap variable&gt;");
                addMember(3719097617, "int", "0");
                addMember(1649127785, "int", ctrl.x.ToString());
                addMember(357335551, "int", ctrl.y.ToString());
                addMember(2422045748, "int", w.ToString());
                addMember(2134141914, "int", h.ToString());

                sb.AppendLine("                  <Single Type=\"{c694e3a2-5c0b-4177-ab35-cb06bd5a6a02}\" Method=\"IArchivable\">");
                sb.AppendLine("                    <Single Name=\"Id\" Type=\"long\">3729828405</Single>");
                sb.AppendLine("                    <List Name=\"Value\" Type=\"System.Collections.ArrayList\">");
                sb.AppendLine("                      <Single Type=\"{9e842eb2-1463-4af2-b605-4fbb17044f94}\" Method=\"IArchivable\">");
                sb.AppendLine("                        <Single Name=\"FontStyle\" Type=\"int\">0</Single>");
                sb.AppendLine("                        <Single Name=\"AdditionalFontStyle\" Type=\"ushort\">0</Single>");
                sb.AppendLine("                        <Single Name=\"ExplicitColor\" Type=\"int\">-16777216</Single>");
                sb.AppendLine("                        <Single Name=\"CanonicalName\" Type=\"string\">Font-Standard</Single>");
                sb.AppendLine("                        <Single Name=\"FontName\" Type=\"string\">Arial</Single>");
                sb.AppendLine("                        <Single Name=\"DisplayName\" Type=\"string\"></Single>");
                sb.AppendLine($"                        <Single Name=\"FontSize\" Type=\"int\">{fontSz}</Single>");
                sb.AppendLine("                        <Single Name=\"ScriptIdentification\" Type=\"int\">0</Single>");
                sb.AppendLine("                        <Single Name=\"DoubleFontSize\" Type=\"double\">0</Single>");
                sb.AppendLine("                        <Single Name=\"NamedColor\" Type=\"{fa491db2-51ff-4bc1-9cd0-ce8c94ff6216}\" Method=\"IArchivable\">");
                sb.AppendLine("                          <Single Name=\"Color\" Type=\"int\">-16777216</Single>");
                sb.AppendLine("                          <Single Name=\"CanonicalName\" Type=\"string\">Font-Default-Color</Single>");
                sb.AppendLine("                        </Single>");
                sb.AppendLine("                      </Single>");
                sb.AppendLine("                    </List>");
                sb.AppendLine("                  </Single>");

                addMember(550940142, "int", cx.ToString());
                addMember(1473355128, "int", cy.ToString());
                addMember(2678395525, "uint", "1");
                addMember(564465120, "string", "VISU_ST_RECTANGLE");
                addMember(390574330, "string", textVal);
                addMember(2477733581, "string", isDisplay ? varVal : string.Empty);
                addMember(2597686782, "bool", "False");
                addMember(823443203, "string", "292");

                sb.AppendLine("                </List>");
                sb.AppendLine("              </Single>");
                sb.AppendLine("              <Single Name=\"VisualElementName\" Type=\"string\">Rectangle</Single>");
                sb.AppendLine("              <Single Name=\"VisualElementTypeName\" Type=\"string\">VisuFbElemSimple</Single>");
                sb.AppendLine("              <Single Name=\"VisualElementIsRectangle\" Type=\"bool\">True</Single>");
                sb.AppendLine($"              <Single Name=\"VisualElementIdentifier\" Type=\"string\">{ident}</Single>");
                sb.AppendLine("              <Null Name=\"VisualElementOfflinePaintCommands\" />");
                sb.AppendLine("              <Null Name=\"VisualElementFrameInformation\" />");
                sb.AppendLine("              <Dictionary Type=\"System.Collections.Hashtable\" Name=\"VisualElementInputActions\" />");
                sb.AppendLine($"              <Single Name=\"VisualElementIdentification\" Type=\"System.Guid\">{Guid.NewGuid()}</Single>");
                sb.AppendLine($"              <Single Name=\"VisualElementOwningObjectGuid\" Type=\"System.Guid\">{visuGuid}</Single>");
                sb.AppendLine("              <Array Name=\"LMGuids\" Type=\"System.Guid\" />");
                sb.AppendLine("              <Dictionary Type=\"System.Collections.Hashtable\" Name=\"SubElements\" />");
                sb.AppendLine($"              <Single Name=\"VisualElementId\" Type=\"int\">{elemId}</Single>");
                sb.AppendLine("              <List Name=\"UserManagementAccessRights\" Type=\"System.Collections.ArrayList\" />");
                sb.AppendLine("              <Single Name=\"AnimationDuration\" Type=\"string\">0</Single>");
                sb.AppendLine("              <Single Name=\"BringToForeground\" Type=\"string\"></Single>");
                sb.AppendLine("              <Single Name=\"ElementVersion\" Type=\"byte\">1</Single>");
                sb.AppendLine("              <Null Name=\"TabOrder\" />");
                sb.AppendLine("            </Single>");
            }

            sb.AppendLine("          </List>");
            sb.AppendLine("          <Single Name=\"BackgroundBitmapId\" Type=\"string\"></Single>");
            sb.AppendLine("          <Single Name=\"BackgroundColor\" Type=\"int\">16777215</Single>");
            sb.AppendLine("          <Single Name=\"Background\" Type=\"{1038f12c-dd4b-4f96-87a3-a350fe8f3552}\" Method=\"IArchivable\">");
            sb.AppendLine("            <Null Name=\"BgGradient\" />");
            sb.AppendLine("            <Null Name=\"BgNamedColor\" />");
            sb.AppendLine("            <Single Name=\"BgBmpId\" Type=\"string\"></Single>");
            sb.AppendLine("            <Single Name=\"BgUseBmp\" Type=\"bool\">False</Single>");
            sb.AppendLine("            <Single Name=\"BgColor\" Type=\"bool\">False</Single>");
            sb.AppendLine("            <Single Name=\"BgUseColor\" Type=\"int\">16777215</Single>");
            sb.AppendLine("            <Single Name=\"BgUseGradient\" Type=\"bool\">False</Single>");
            sb.AppendLine("          </Single>");
            sb.AppendLine("          <Single Name=\"AllElementsHaveDynamicVisibility\" Type=\"bool\">False</Single>");
            sb.AppendLine("        </Single>");
            sb.AppendLine("        <Single Name=\"GeneratedLMMDescriptions\" Type=\"{703465dc-4679-4ff2-bcc3-c57d0a204da3}\" Method=\"IArchivable\">");
            sb.AppendLine("          <Single Name=\"GeneratedVisuFbDescription\" Type=\"{40d6dd8d-dfd0-493a-8e29-c9a35e1e6539}\" Method=\"IArchivable\">");
            sb.AppendLine("            <Dictionary Type=\"{7df88604-7ac5-4e36-91c4-55e4fdad3e68}\" Name=\"FbMethods\" />");
            sb.AppendLine("            <Dictionary Type=\"{7df88604-7ac5-4e36-91c4-55e4fdad3e68}\" Name=\"FbProperties\" />");
            sb.AppendLine("            <Single Name=\"FbName\" Type=\"string\">NotImportant</Single>");
            sb.AppendLine($"            <Single Name=\"FbGuid\" Type=\"System.Guid\">{visuGuid}</Single>");
            sb.AppendLine("          </Single>");
            sb.AppendLine($"          <Single Name=\"GeneratedGlobalVisuVarsGuid\" Type=\"System.Guid\">{Guid.NewGuid()}</Single>");
            sb.AppendLine($"          <Single Name=\"GeneratedGlobalTheVisuVarlistGuid\" Type=\"System.Guid\">{Guid.NewGuid()}</Single>");
            sb.AppendLine($"          <Single Name=\"GeneratedGlobalVisuConstants\" Type=\"System.Guid\">{Guid.NewGuid()}</Single>");
            sb.AppendLine("          <Dictionary Type=\"System.Collections.Hashtable\" Name=\"GeneratedAllElementsEntries\" />");
            sb.AppendLine("          <Single Name=\"VisuRegDesc\" Type=\"{40d6dd8d-dfd0-493a-8e29-c9a35e1e6539}\" Method=\"IArchivable\">");
            sb.AppendLine("            <Dictionary Type=\"{7df88604-7ac5-4e36-91c4-55e4fdad3e68}\" Name=\"FbMethods\" />");
            sb.AppendLine("            <Dictionary Type=\"{7df88604-7ac5-4e36-91c4-55e4fdad3e68}\" Name=\"FbProperties\" />");
            sb.AppendLine("            <Single Name=\"FbName\" Type=\"string\">NotImportant</Single>");
            sb.AppendLine($"            <Single Name=\"FbGuid\" Type=\"System.Guid\">{Guid.NewGuid()}</Single>");
            sb.AppendLine("          </Single>");
            sb.AppendLine($"          <Single Name=\"VisuRegisterGvl\" Type=\"System.Guid\">{Guid.NewGuid()}</Single>");
            sb.AppendLine("          <Null Name=\"SettingsPou\" />");
            sb.AppendLine("          <Null Name=\"MemManPou\" />");
            sb.AppendLine("          <Single Name=\"InputsPou\" Type=\"{40d6dd8d-dfd0-493a-8e29-c9a35e1e6539}\" Method=\"IArchivable\">");
            sb.AppendLine("            <Dictionary Type=\"{7df88604-7ac5-4e36-91c4-55e4fdad3e68}\" Name=\"FbMethods\" />");
            sb.AppendLine("            <Dictionary Type=\"{7df88604-7ac5-4e36-91c4-55e4fdad3e68}\" Name=\"FbProperties\" />");
            sb.AppendLine("            <Single Name=\"FbName\" Type=\"string\">NotImportant</Single>");
            sb.AppendLine($"            <Single Name=\"FbGuid\" Type=\"System.Guid\">{Guid.NewGuid()}</Single>");
            sb.AppendLine("          </Single>");
            sb.AppendLine($"          <Single Name=\"DialogDut\" Type=\"System.Guid\">{Guid.NewGuid()}</Single>");
            sb.AppendLine("        </Single>");
            sb.AppendLine($"        <Single Name=\"LastUsedIdForIdentifier\" Type=\"int\">{list.Count + 1}</Single>");
            sb.AppendLine("        <Single Name=\"TextDocument\" Type=\"{f3878285-8e4f-490b-bb1b-9acbb7eb04db}\" Method=\"IArchivable\">");
            sb.AppendLine("          <Single Name=\"TextBlobForSerialisation\" Type=\"string\">VAR_IN_OUT\r\n\t\r\nEND_VAR</Single>");
            sb.AppendLine("          <Null Name=\"LineInfoPersistence\" />");
            sb.AppendLine("        </Single>");
            sb.AppendLine("        <Single Name=\"GvlCreated\" Type=\"bool\">False</Single>");
            sb.AppendLine("        <Null Name=\"LMEntry\" />");
            sb.AppendLine("        <Single Name=\"ProfileCompatibilityId\" Type=\"long\">4140216668</Single>");
            sb.AppendLine("        <Single Name=\"LMVerMinor\" Type=\"int\">0</Single>");
            sb.AppendLine("        <Single Name=\"LMVerMajor\" Type=\"int\">1</Single>");
            sb.AppendLine("        <Single Name=\"Hotkeys\" Type=\"{6b108d46-58af-4e41-a3f4-174d8f160cc4}\" Method=\"IArchivable\">");
            sb.AppendLine("          <Single Name=\"IdMin\" Type=\"long\">481037385728</Single>");
            sb.AppendLine("          <Single Name=\"IdMax\" Type=\"long\">549755813887</Single>");
            sb.AppendLine("          <Single Name=\"Id\" Type=\"long\">481037385728</Single>");
            sb.AppendLine("          <Single Name=\"IdMask\" Type=\"long\">549754765312</Single>");
            sb.AppendLine("          <Single Name=\"IdStep\" Type=\"long\">1048576</Single>");
            sb.AppendLine("          <List2 Name=\"Inputs\" />");
            sb.AppendLine("        </Single>");
            sb.AppendLine("        <Single Name=\"VisuSizeManager\" Type=\"{5f612b0e-b404-455f-8177-27864e9f5332}\" Method=\"IArchivable\">");
            sb.AppendLine("          <Dictionary2 Name=\"Size\">");
            sb.AppendLine("            <Entry><Key><Single Type=\"int\">0</Single></Key><Value><Single Type=\"{6ad3e88f-aee2-4766-a7ea-a8790037ef51}\" Method=\"IArchivable\"><Single Name=\"Width\" Type=\"int\">" + canvasW + "</Single><Single Name=\"Height\" Type=\"int\">" + canvasH + "</Single></Single></Value></Entry>");
            sb.AppendLine("            <Entry><Key><Single Type=\"int\">1</Single></Key><Value><Single Type=\"{6ad3e88f-aee2-4766-a7ea-a8790037ef51}\" Method=\"IArchivable\"><Single Name=\"Width\" Type=\"int\">" + canvasW + "</Single><Single Name=\"Height\" Type=\"int\">" + canvasH + "</Single></Single></Value></Entry>");
            sb.AppendLine("            <Entry><Key><Single Type=\"int\">2</Single></Key><Value><Single Type=\"{6ad3e88f-aee2-4766-a7ea-a8790037ef51}\" Method=\"IArchivable\"><Single Name=\"Width\" Type=\"int\">" + canvasW + "</Single><Single Name=\"Height\" Type=\"int\">" + canvasH + "</Single></Single></Value></Entry>");
            sb.AppendLine("          </Dictionary2>");
            sb.AppendLine("          <Single Name=\"Version\" Type=\"int\">2</Single>");
            sb.AppendLine("        </Single>");
            sb.AppendLine("        <Null Name=\"FrameInterfaceDataModel\" />");
            sb.AppendLine("      </Single>");
            sb.AppendLine($"      <Single Name=\"ParentSVNodeGuid\" Type=\"System.Guid\">{parentAppGuid}</Single>");
            sb.AppendLine("      <Array Name=\"Path\" Type=\"string\">");
            sb.AppendLine("        <Single Type=\"string\">Device</Single>");
            sb.AppendLine("        <Single Type=\"string\">PLC Logic</Single>");
            sb.AppendLine("        <Single Type=\"string\">Application</Single>");
            sb.AppendLine("      </Array>");
            sb.AppendLine("      <Single Name=\"Index\" Type=\"int\">-1</Single>");
            sb.AppendLine("    </Single>");
            sb.AppendLine("  </List2>");
            sb.AppendLine("  <Null Name=\"ProfileName\" />");
            sb.AppendLine("</Single>  </StructuredView>");
            sb.AppendLine("</ExportFile>");
            return sb.ToString();
        }

        private static Type FindLoadedType(string fullTypeName)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    var t = asm.GetType(fullTypeName, false);
                    if (t != null) return t;
                }
                catch { }
            }
            return null;
        }

        private static object GetExtensionByType(object obj, Type extType)
        {
            if (obj == null || extType == null) return null;
            if (extType.IsInstanceOfType(obj)) return obj;

            var extProp = obj.GetType().GetProperty("Extensions");
            if (extProp != null)
            {
                var exts = extProp.GetValue(obj, null) as System.Collections.IEnumerable;
                if (exts != null)
                {
                    foreach (var ext in exts)
                    {
                        if (ext != null && extType.IsInstanceOfType(ext)) return ext;
                    }
                }
            }

            var baseProp = obj.GetType().GetProperty("BaseObject");
            if (baseProp != null)
            {
                var baseObj = baseProp.GetValue(obj, null);
                if (baseObj != null && extType.IsInstanceOfType(baseObj)) return baseObj;
            }
            return null;
        }

        private static bool TrySetVisuProperty(object elem, string[] candidatePaths, object value, List<string> warnings, string label)
        {
            if (elem == null || candidatePaths == null || candidatePaths.Length == 0) return false;
            var setProp = elem.GetType().GetMethod("set_property", new[] { typeof(string), typeof(object) });
            if (setProp == null) return false;

            string lastErr = null;
            foreach (var path in candidatePaths)
            {
                try
                {
                    setProp.Invoke(elem, new[] { path, value });
                    return true;
                }
                catch (Exception ex)
                {
                    lastErr = (ex.InnerException ?? ex).Message;
                }
            }

            if (warnings != null && !string.IsNullOrEmpty(label))
            {
                warnings.Add($"{label}: failed to set [{string.Join(", ", candidatePaths)}] ({lastErr})");
            }
            return false;
        }

        private static bool TryAddInputAction(object elem, object actionObj, Type eventEnumType, string eventName, List<string> warnings, string label)
        {
            if (elem == null || actionObj == null || eventEnumType == null) return false;
            try
            {
                var methods = elem.GetType().GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                var addMethod = methods.FirstOrDefault(m => m.Name == "add_input_action" && m.GetParameters().Length == 2);
                if (addMethod == null) return false;
                var evVal = Enum.Parse(eventEnumType, eventName);
                addMethod.Invoke(elem, new[] { actionObj, evVal });
                return true;
            }
            catch (Exception ex)
            {
                warnings?.Add($"{label}: add_input_action({eventName}) failed: {(ex.InnerException ?? ex).Message}");
                return false;
            }
        }

        public static int NextMcpElemIndex(IEnumerable<string> existingNames)
        {
            int max = 0;
            if (existingNames != null)
            {
                foreach (var name in existingNames)
                {
                    if (string.IsNullOrWhiteSpace(name)) continue;
                    string s = name.Trim();
                    if (s.StartsWith("McpElem_", StringComparison.OrdinalIgnoreCase))
                    {
                        int n;
                        if (int.TryParse(s.Substring("McpElem_".Length), out n) && n > max)
                        {
                            max = n;
                        }
                    }
                }
            }
            return max + 1;
        }

        public static VisuElementInfo ResolveVisuElementSelector(IList<VisuElementInfo> elements, VisuElementPatch patch, out string error)
        {
            error = null;
            if (patch == null)
            {
                error = "Patch entry is null.";
                return null;
            }
            if (elements == null)
            {
                error = "Element list is null.";
                return null;
            }

            if (patch.id.HasValue)
            {
                var matches = elements.Where(e => e.id == patch.id.Value).ToList();
                if (matches.Count == 1) return matches[0];
                error = matches.Count == 0
                    ? $"No element found with id={patch.id.Value}."
                    : $"Ambiguous selector: {matches.Count} elements matched id={patch.id.Value}.";
                return null;
            }

            if (!string.IsNullOrWhiteSpace(patch.name))
            {
                string target = patch.name.Trim();
                var matches = elements.Where(e => string.Equals(e.name, target, StringComparison.OrdinalIgnoreCase)).ToList();
                if (matches.Count == 1) return matches[0];
                error = matches.Count == 0
                    ? $"No element found with name='{target}'."
                    : $"Ambiguous selector: {matches.Count} elements matched name='{target}'.";
                return null;
            }

            if (patch.index.HasValue)
            {
                int idx = patch.index.Value;
                if (idx >= 0 && idx < elements.Count) return elements[idx];
                error = $"Element index={idx} is out of range (0..{Math.Max(0, elements.Count - 1)}).";
                return null;
            }

            error = "Operation requires at least one selector: 'id', 'name', or 'index'.";
            return null;
        }

        private static object TryGetVisuPropertyValue(object elem, string[] candidatePaths)
        {
            if (elem == null || candidatePaths == null) return null;
            var getProp = elem.GetType().GetMethod("get_property", new[] { typeof(string) });
            if (getProp == null) return null;
            foreach (var path in candidatePaths)
            {
                try
                {
                    var val = getProp.Invoke(elem, new object[] { path });
                    if (val != null) return val;
                }
                catch { }
            }
            return null;
        }

        private static int? TryGetIntProp(object elem, string path)
        {
            var val = TryGetVisuPropertyValue(elem, new[] { path });
            if (val == null) return null;
            try { return Convert.ToInt32(val); }
            catch { return null; }
        }

        public static System.Drawing.Point[] ParseVisuPoints(IList<int[]> rawPoints)
        {
            if (rawPoints == null || rawPoints.Count == 0) return null;
            var pts = new List<System.Drawing.Point>();
            foreach (var p in rawPoints)
            {
                if (p == null || p.Length < 2) continue;
                pts.Add(new System.Drawing.Point(p[0], p[1]));
            }
            return pts.Count > 0 ? pts.ToArray() : null;
        }

        private static object GetReadOnlyRawElement(object elem)
        {
            if (elem == null) return null;
            try
            {
                var roProp = elem.GetType().GetProperty("ReadOnlyElement",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (roProp != null)
                {
                    var val = roProp.GetValue(elem, null);
                    if (val != null) return val;
                }
                var roField = elem.GetType().GetField("_readOnlyElem",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (roField != null) return roField.GetValue(elem);
            }
            catch { }
            return null;
        }

        private static bool IsNonRectangularElement(object elem)
        {
            var raw = GetReadOnlyRawElement(elem);
            if (raw == null) return false;
            try
            {
                var rectTypeProp = raw.GetType().GetProperty("RectangleType");
                if (rectTypeProp != null)
                {
                    return !Convert.ToBoolean(rectTypeProp.GetValue(raw, null));
                }
            }
            catch { }
            return false;
        }

        private static object FindModifyableRawElement(object visuExt, int elemId)
        {
            if (visuExt == null) return null;
            var getMod = visuExt.GetType().GetMethod("GetModifyable",
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var modWrapper = getMod?.Invoke(visuExt, null);
            var modObj = modWrapper?.GetType().GetProperty("Object")?.GetValue(modWrapper, null);
            var rawElemList = modObj?.GetType().GetProperty("VisualElemList")?.GetValue(modObj, null) as System.Collections.IEnumerable;
            if (rawElemList == null) return null;

            foreach (var raw in rawElemList)
            {
                if (raw == null) continue;
                var idProp = raw.GetType().GetProperty("Id") ?? raw.GetType().GetProperty("ElementId");
                if (idProp != null && Convert.ToInt32(idProp.GetValue(raw, null)) == elemId)
                {
                    return raw;
                }
            }
            return null;
        }

        private static bool TryGetSurroundingRect(object rawElem, out System.Drawing.Rectangle rect)
        {
            rect = System.Drawing.Rectangle.Empty;
            if (rawElem == null) return false;
            try
            {
                var m = rawElem.GetType().GetMethod("GetSurroundingRect",
                    new[] { typeof(System.Drawing.Rectangle).MakeByRefType() });
                if (m == null) return false;
                object[] invokeArgs = new object[] { rect };
                m.Invoke(rawElem, invokeArgs);
                if (invokeArgs[0] is System.Drawing.Rectangle r)
                {
                    rect = r;
                    return true;
                }
            }
            catch { }
            return false;
        }

        private static bool TryApplyVertexGeometry(
            object visuExt,
            object elem,
            IList<int[]> points,
            int? x,
            int? y,
            int? width,
            int? height,
            bool isUpdate,
            List<string> warnings,
            string label)
        {
            if (visuExt == null || elem == null) return false;
            try
            {
                var getId = elem.GetType().GetMethod("get_id", Type.EmptyTypes);
                int elemId = getId != null ? Convert.ToInt32(getId.Invoke(elem, null)) : -1;
                var rawElem = FindModifyableRawElement(visuExt, elemId);
                if (rawElem == null)
                {
                    warnings?.Add($"{label}: modifyable raw element id={elemId} not found for vertex geometry.");
                    return false;
                }

                var parsedPts = ParseVisuPoints(points);
                if (parsedPts != null && parsedPts.Length >= 2)
                {
                    var anyInstance = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                    var innerField = rawElem.GetType().GetField("_veVisualElem", anyInstance);
                    var inner = innerField != null ? innerField.GetValue(rawElem) : null;
                    if (inner != null)
                    {
                        var it = inner.GetType();
                        var modifyPt = it.GetMethod("ModifyPoint", anyInstance, null, new[] { typeof(int), typeof(System.Drawing.Point) }, null);
                        var countProp = it.GetProperty("PointCount", anyInstance);
                        if (modifyPt != null && countProp != null)
                        {
                            int curCount = Convert.ToInt32(countProp.GetValue(inner, null));
                            int common = Math.Min(curCount, parsedPts.Length);
                            for (int i = 0; i < common; i++)
                                modifyPt.Invoke(inner, new object[] { i, parsedPts[i] });

                            if (parsedPts.Length > curCount)
                            {
                                var addPt = it.GetMethod("AddPoint", anyInstance, null, new[] { typeof(System.Drawing.Point) }, null);
                                if (addPt != null)
                                {
                                    for (int i = curCount; i < parsedPts.Length; i++)
                                        addPt.Invoke(inner, new object[] { parsedPts[i] });
                                }
                            }
                            else if (parsedPts.Length < curCount)
                            {
                                var removePt = it.GetMethod("RemovePoint", anyInstance, null, new[] { typeof(int) }, null);
                                if (removePt != null)
                                {
                                    for (int i = curCount - 1; i >= parsedPts.Length; i--)
                                        removePt.Invoke(inner, new object[] { i });
                                }
                            }

                            var updateCenter = it.GetMethod("UpdateRectCenter", anyInstance, null, Type.EmptyTypes, null);
                            if (updateCenter != null) updateCenter.Invoke(inner, null);
                            return true;
                        }
                    }

                    var setRectFallback = rawElem.GetType().GetMethod("SetRect", new[] { typeof(int), typeof(int), typeof(int), typeof(int) });
                    if (setRectFallback != null)
                    {
                        int minX = parsedPts.Min(p => p.X);
                        int minY = parsedPts.Min(p => p.Y);
                        int maxX = parsedPts.Max(p => p.X);
                        int maxY = parsedPts.Max(p => p.Y);
                        setRectFallback.Invoke(rawElem, new object[] { minX, minY, Math.Max(1, maxX - minX), Math.Max(1, maxY - minY) });
                        return true;
                    }

                    warnings?.Add($"{label}: Points property not writable on {rawElem.GetType().Name}.");
                    return false;
                }

                if (x.HasValue || y.HasValue || width.HasValue || height.HasValue)
                {
                    System.Drawing.Rectangle curRect;
                    TryGetSurroundingRect(rawElem, out curRect);

                    if (isUpdate && !width.HasValue && !height.HasValue)
                    {
                        int dx = (x ?? curRect.X) - curRect.X;
                        int dy = (y ?? curRect.Y) - curRect.Y;
                        var offsetMethod = rawElem.GetType().GetMethod("Offset", new[] { typeof(int), typeof(int) });
                        if (offsetMethod != null)
                        {
                            offsetMethod.Invoke(rawElem, new object[] { dx, dy });
                            return true;
                        }
                    }

                    int left = x ?? curRect.X;
                    int top = y ?? curRect.Y;
                    int w = width.HasValue && width.Value > 0 ? width.Value : Math.Max(1, curRect.Width);
                    int h = height.HasValue && height.Value > 0 ? height.Value : Math.Max(1, curRect.Height);
                    var setRectMethod = rawElem.GetType().GetMethod("SetRect", new[] { typeof(int), typeof(int), typeof(int), typeof(int) });
                    if (setRectMethod != null)
                    {
                        setRectMethod.Invoke(rawElem, new object[] { left, top, w, h });
                        return true;
                    }
                }
            }
            catch (Exception ex)
            {
                warnings?.Add($"{label}: vertex geometry update failed: {(ex.InnerException ?? ex).Message}");
            }
            return false;
        }

        private static VisuElementInfo ReadVisuElementInfo(object elem, int index)
        {
            var info = new VisuElementInfo { index = index };
            if (elem == null) return info;

            try
            {
                var getId = elem.GetType().GetMethod("get_id", Type.EmptyTypes);
                if (getId != null) info.id = Convert.ToInt32(getId.Invoke(elem, null));
            }
            catch { }

            object raw = GetReadOnlyRawElement(elem);
            bool nonRect = false;
            try
            {
                if (raw != null)
                {
                    var rt = raw.GetType();
                    var instName = rt.GetProperty("InstanceName")?.GetValue(raw, null)?.ToString();
                    var elemName = rt.GetProperty("ElementName")?.GetValue(raw, null)?.ToString();
                    var typeName = rt.GetProperty("TypeName")?.GetValue(raw, null)?.ToString();
                    info.name = instName ?? string.Empty;
                    info.type = !string.IsNullOrEmpty(typeName) ? typeName : (elemName ?? string.Empty);

                    var rectTypeProp = rt.GetProperty("RectangleType");
                    if (rectTypeProp != null) nonRect = !Convert.ToBoolean(rectTypeProp.GetValue(raw, null));
                }
            }
            catch { }

            info.x = TryGetIntProp(elem, "Position.X");
            info.y = TryGetIntProp(elem, "Position.Y");
            info.width = TryGetIntProp(elem, "Position.Width");
            info.height = TryGetIntProp(elem, "Position.Height");

            if (raw != null && (nonRect || !info.x.HasValue || !info.y.HasValue))
            {
                System.Drawing.Rectangle r;
                if (TryGetSurroundingRect(raw, out r))
                {
                    info.x = r.X;
                    info.y = r.Y;
                    info.width = r.Width;
                    info.height = r.Height;
                }
                if (nonRect)
                {
                    try
                    {
                        var ptsVal = raw.GetType().GetProperty("Points")?.GetValue(raw, null) as System.Drawing.Point[];
                        if (ptsVal != null && ptsVal.Length > 0)
                        {
                            info.points = ptsVal.Select(pt => new[] { pt.X, pt.Y }).ToList();
                        }
                    }
                    catch { }
                }
            }

            var txtObj = TryGetVisuPropertyValue(elem, new[] { "Texts.Text", "Text properties.Text", "Text" });
            info.text = txtObj != null ? txtObj.ToString() : string.Empty;
            return info;
        }

        private static List<object> GetScriptVisualElementObjects(object elemListObj)
        {
            var result = new List<object>();
            if (elemListObj == null) return result;

            var lenMethod = elemListObj.GetType().GetMethod("__len__",
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var getItemMethod = elemListObj.GetType().GetMethod("get_Item", new[] { typeof(int) });
            if (lenMethod != null && getItemMethod != null)
            {
                int count = Convert.ToInt32(lenMethod.Invoke(elemListObj, null));
                for (int i = 0; i < count; i++)
                {
                    result.Add(getItemMethod.Invoke(elemListObj, new object[] { i }));
                }
                return result;
            }

            var enumerable = elemListObj as System.Collections.IEnumerable;
            if (enumerable != null)
            {
                foreach (var item in enumerable)
                {
                    result.Add(item);
                }
            }
            return result;
        }

        private static List<VisuElementInfo> ReadAllVisuElements(object elemListObj)
        {
            var list = new List<VisuElementInfo>();
            var objs = GetScriptVisualElementObjects(elemListObj);
            for (int i = 0; i < objs.Count; i++)
            {
                list.Add(ReadVisuElementInfo(objs[i], i));
            }
            return list;
        }

        private static object FindScriptVisualElementById(object elemListObj, int elemId)
        {
            foreach (var elem in GetScriptVisualElementObjects(elemListObj))
            {
                if (elem == null) continue;
                try
                {
                    var getId = elem.GetType().GetMethod("get_id", Type.EmptyTypes);
                    if (getId != null && Convert.ToInt32(getId.Invoke(elem, null)) == elemId)
                        return elem;
                }
                catch { }
            }
            return null;
        }

        private static bool TryClearInputActions(object visuExt, int elemId, List<string> warnings, string label)
        {
            if (visuExt == null) return false;
            try
            {
                var targetRawElem = FindModifyableRawElement(visuExt, elemId);
                if (targetRawElem == null)
                {
                    warnings?.Add($"{label}: raw element id={elemId} not found in VisualElemList.");
                    return false;
                }

                var inputConfig = targetRawElem.GetType().GetProperty("InputConfiguration")?.GetValue(targetRawElem, null);
                if (inputConfig == null) return true;

                var inputEvents = inputConfig.GetType().GetProperty("InputEvents")?.GetValue(inputConfig, null) as System.Collections.IEnumerable;
                if (inputEvents == null) return true;

                var setMethod = inputConfig.GetType().GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)
                    .FirstOrDefault(m => m.Name == "SetInputActions" && m.GetParameters().Length == 2);
                if (setMethod == null)
                {
                    warnings?.Add($"{label}: InputConfigurationImpl.SetInputActions not found.");
                    return false;
                }

                var iInputActionType = FindLoadedType("_3S.CoDeSys.VisualElem.IInputAction");
                if (iInputActionType == null)
                {
                    var paramType = setMethod.GetParameters()[1].ParameterType;
                    if (paramType.IsGenericType) iInputActionType = paramType.GetGenericArguments()[0];
                }
                if (iInputActionType == null)
                {
                    warnings?.Add($"{label}: IInputAction type not found.");
                    return false;
                }

                var emptyActions = Array.CreateInstance(iInputActionType, 0);
                var eventsSnapshot = new List<object>();
                foreach (var ev in inputEvents)
                {
                    if (ev != null) eventsSnapshot.Add(ev);
                }
                foreach (var ev in eventsSnapshot)
                {
                    setMethod.Invoke(inputConfig, new object[] { ev, emptyActions });
                }
                return true;
            }
            catch (Exception ex)
            {
                warnings?.Add($"{label}: failed to clear existing input actions: {(ex.InnerException ?? ex).Message}");
                return false;
            }
        }

        private static bool TrySetFrameReferences(object visuExt, object elem, IList<string> frameRefs, List<string> warnings, string label)
        {
            if (visuExt == null || elem == null || frameRefs == null || frameRefs.Count == 0) return false;
            try
            {
                var createRef = visuExt.GetType().GetMethod("create_frame_reference", new[] { typeof(string) });
                var setRefs = elem.GetType().GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)
                    .FirstOrDefault(m => m.Name == "set_frame_references" && m.GetParameters().Length == 1);
                if (createRef == null || setRefs == null)
                {
                    warnings?.Add($"{label}: frame reference API not available.");
                    return false;
                }

                var refIfaceType = createRef.ReturnType;
                var listType = typeof(List<>).MakeGenericType(refIfaceType);
                var typedList = Activator.CreateInstance(listType);
                var addMethod = listType.GetMethod("Add");

                int added = 0;
                foreach (var r in frameRefs)
                {
                    if (string.IsNullOrWhiteSpace(r)) continue;
                    var frObj = createRef.Invoke(visuExt, new object[] { r.Trim() });
                    if (frObj != null)
                    {
                        addMethod.Invoke(typedList, new[] { frObj });
                        added++;
                    }
                }
                if (added == 0) return false;

                setRefs.Invoke(elem, new[] { typedList });
                return true;
            }
            catch (Exception ex)
            {
                warnings?.Add($"{label}: set_frame_references failed: {(ex.InnerException ?? ex).Message}");
                return false;
            }
        }

        private static void ApplyVisuInputAction(
            object elem,
            string effectiveAction,
            string variable,
            string stCode,
            string targetVisu,
            string dialogResult,
            bool? dialogModal,
            bool? dialogCentered,
            object actionFactory,
            Type eventEnumType,
            List<string> warnings,
            string label)
        {
            if (elem == null || actionFactory == null || eventEnumType == null || string.IsNullOrEmpty(effectiveAction) || effectiveAction == "none")
                return;

            if (effectiveAction == "toggle" && !string.IsNullOrWhiteSpace(variable))
            {
                string st = $"{variable} := NOT {variable};";
                var stMethod = actionFactory.GetType().GetMethod("create_execute_st_code", new[] { typeof(string) });
                var actObj = stMethod?.Invoke(actionFactory, new object[] { st });
                TryAddInputAction(elem, actObj, eventEnumType, "OnMouseClick", warnings, label);
            }
            else if (effectiveAction == "tap" && !string.IsNullOrWhiteSpace(variable))
            {
                var stMethod = actionFactory.GetType().GetMethod("create_execute_st_code", new[] { typeof(string) });
                var downAct = stMethod?.Invoke(actionFactory, new object[] { $"{variable} := TRUE;" });
                var upAct = stMethod?.Invoke(actionFactory, new object[] { $"{variable} := FALSE;" });
                TryAddInputAction(elem, downAct, eventEnumType, "OnMouseDown", warnings, label);
                TryAddInputAction(elem, upAct, eventEnumType, "OnMouseUp", warnings, label);
            }
            else if (effectiveAction == "st_code" && !string.IsNullOrWhiteSpace(stCode))
            {
                var stMethod = actionFactory.GetType().GetMethod("create_execute_st_code", new[] { typeof(string) });
                var actObj = stMethod?.Invoke(actionFactory, new object[] { stCode });
                TryAddInputAction(elem, actObj, eventEnumType, "OnMouseClick", warnings, label);
            }
            else if (effectiveAction == "write_variable")
            {
                var wvMethod = actionFactory.GetType().GetMethod("create_write_variable_default", Type.EmptyTypes);
                var actObj = wvMethod?.Invoke(actionFactory, null);
                TryAddInputAction(elem, actObj, eventEnumType, "OnMouseClick", warnings, label);
            }
            else if (effectiveAction == "change_visu" || effectiveAction == "change_shown_visualization")
            {
                string tgt = (targetVisu ?? string.Empty).Trim();
                if (string.IsNullOrEmpty(tgt))
                {
                    warnings?.Add($"{label}: action '{effectiveAction}' requires target_visu.");
                    return;
                }
                var csvType = actionFactory.GetType().Assembly.GetType(
                    "_3S.CoDeSys.ScriptDriverVisualization.VisualObject.ChangeShownVisualizationType", false);
                var changeMethod = actionFactory.GetType().GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)
                    .FirstOrDefault(m => m.Name == "create_change_shown_visualization" && m.GetParameters().Length == 2);
                if (csvType == null || changeMethod == null)
                {
                    warnings?.Add($"{label}: create_change_shown_visualization API not available.");
                    return;
                }
                object modeVal;
                string assign;
                if (string.Equals(tgt, "previous", StringComparison.OrdinalIgnoreCase))
                {
                    modeVal = Enum.Parse(csvType, "PreviousShownVisualization");
                    assign = string.Empty;
                }
                else if (string.Equals(tgt, "next", StringComparison.OrdinalIgnoreCase))
                {
                    modeVal = Enum.Parse(csvType, "NextShownVisualization");
                    assign = string.Empty;
                }
                else
                {
                    modeVal = Enum.Parse(csvType, "Assignment");
                    assign = tgt;
                }
                try
                {
                    var actObj = changeMethod.Invoke(actionFactory, new object[] { modeVal, assign });
                    TryAddInputAction(elem, actObj, eventEnumType, "OnMouseClick", warnings, label);
                }
                catch (Exception ex)
                {
                    warnings?.Add($"{label}: create_change_shown_visualization('{tgt}') failed: {(ex.InnerException ?? ex).Message}");
                }
            }
            else if (effectiveAction == "open_dialog")
            {
                string dlg = (targetVisu ?? string.Empty).Trim();
                if (string.IsNullOrEmpty(dlg))
                {
                    warnings?.Add($"{label}: action 'open_dialog' requires target_visu (dialog name).");
                    return;
                }
                var openMethod = actionFactory.GetType().GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)
                    .FirstOrDefault(m => m.Name == "create_open_dialog" && m.GetParameters().Length == 7);
                if (openMethod == null)
                {
                    warnings?.Add($"{label}: create_open_dialog API not available.");
                    return;
                }
                try
                {
                    var actObj = openMethod.Invoke(actionFactory, new object[]
                    {
                        dlg,
                        new Dictionary<object, object>(),
                        new List<object>(),
                        dialogModal ?? true,
                        dialogCentered ?? true,
                        string.Empty,
                        string.Empty
                    });
                    TryAddInputAction(elem, actObj, eventEnumType, "OnMouseClick", warnings, label);
                }
                catch (Exception ex)
                {
                    warnings?.Add($"{label}: create_open_dialog('{dlg}') failed: {(ex.InnerException ?? ex).Message}");
                }
            }
            else if (effectiveAction == "close_dialog")
            {
                string dlg = (targetVisu ?? string.Empty).Trim();
                string res = string.IsNullOrWhiteSpace(dialogResult) ? "OK" : dialogResult.Trim();
                var closeMethod = actionFactory.GetType().GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)
                    .FirstOrDefault(m => m.Name == "create_close_dialog" && m.GetParameters().Length == 2);
                if (closeMethod == null)
                {
                    warnings?.Add($"{label}: create_close_dialog API not available.");
                    return;
                }
                try
                {
                    var actObj = closeMethod.Invoke(actionFactory, new object[] { dlg, res });
                    TryAddInputAction(elem, actObj, eventEnumType, "OnMouseClick", warnings, label);
                }
                catch (Exception ex)
                {
                    warnings?.Add($"{label}: create_close_dialog('{dlg}', '{res}') failed: {(ex.InnerException ?? ex).Message}");
                }
            }
        }

        private static object AddVisuControlElement(
            object visuExt,
            object elemListObj,
            System.Reflection.MethodInfo addByEnum,
            Type visualElemEnumType,
            Guid owningVisuGuid,
            VisuControlSpec ctrl,
            string instanceName,
            object actionFactory,
            Type eventEnumType,
            List<string> warnings,
            string label)
        {
            var map = ResolveNativeVisuControl(ctrl.type);
            object elem = null;

            if (!string.IsNullOrEmpty(map.EnumName) && addByEnum != null)
            {
                var enumVal = Enum.Parse(visualElemEnumType, map.EnumName);
                elem = addByEnum.Invoke(elemListObj, new[] { enumVal });
            }
            else
            {
                elem = CreateRepositoryElement(elemListObj, map.RepositoryTypeName, instanceName, owningVisuGuid, warnings);
                if (elem == null && addByEnum != null && !string.IsNullOrEmpty(map.FallbackEnumName))
                {
                    warnings?.Add($"{label}: falling back from '{map.RepositoryTypeName}' to '{map.FallbackEnumName}'.");
                    var fbVal = Enum.Parse(visualElemEnumType, map.FallbackEnumName);
                    elem = addByEnum.Invoke(elemListObj, new[] { fbVal });
                }
            }

            if (elem == null)
            {
                warnings?.Add($"{label}: could not instantiate element.");
                return null;
            }

            int w = ctrl.width > 0 ? ctrl.width : 180;
            int h = ctrl.height > 0 ? ctrl.height : 40;

            if (IsNonRectangularElement(elem) || (ctrl.points != null && ctrl.points.Count >= 2))
            {
                TryApplyVertexGeometry(visuExt, elem, ctrl.points, ctrl.x, ctrl.y, w, h, false, warnings, label);
            }
            else
            {
                TrySetVisuProperty(elem, new[] { "Position.X" }, ctrl.x, warnings, label);
                TrySetVisuProperty(elem, new[] { "Position.Y" }, ctrl.y, warnings, label);
                TrySetVisuProperty(elem, new[] { "Position.Width" }, w, warnings, label);
                TrySetVisuProperty(elem, new[] { "Position.Height" }, h, warnings, label);
            }

            if (!string.IsNullOrEmpty(ctrl.text))
            {
                TrySetVisuProperty(elem, new[] { "Texts.Text", "Text properties.Text", "Text" }, ctrl.text, warnings, label);
            }

            if (ctrl.fontSize > 0)
            {
                TrySetVisuProperty(elem, new[] { "Font variables.Font size", "Text properties.Font size" }, ctrl.fontSize, null, null);
            }

            if (ctrl.frameReferences != null && ctrl.frameReferences.Count > 0)
            {
                TrySetFrameReferences(visuExt, elem, ctrl.frameReferences, warnings, label);
            }

            string effectiveAction = (ctrl.action ?? string.Empty).Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(effectiveAction))
            {
                if (!string.IsNullOrEmpty(ctrl.stCode)) effectiveAction = "st_code";
                else if (!string.IsNullOrEmpty(map.DefaultAction) && !string.IsNullOrWhiteSpace(ctrl.variable)) effectiveAction = map.DefaultAction;
                else if (map.NormalizedType == "button" && !string.IsNullOrWhiteSpace(ctrl.variable)) effectiveAction = "toggle";
            }

            if (!string.IsNullOrWhiteSpace(ctrl.variable))
            {
                if (map.UsesValueVariable)
                {
                    TrySetVisuProperty(elem, new[] { "Variable", "Value" }, ctrl.variable, warnings, label);
                }
                else if (effectiveAction == "none" || string.IsNullOrEmpty(effectiveAction))
                {
                    TrySetVisuProperty(elem, new[] { "Text variables.Text variable", "TextVariable" }, ctrl.variable, warnings, label);
                }
            }

            ApplyVisuInputAction(
                elem, effectiveAction, ctrl.variable, ctrl.stCode,
                ctrl.targetVisu, ctrl.dialogResult, ctrl.dialogModal, ctrl.dialogCentered,
                actionFactory, eventEnumType, warnings, label);

            if (!string.IsNullOrWhiteSpace(ctrl.toggleColorVariable))
            {
                TrySetVisuProperty(elem, new[] { "Color variables.Toggle color" }, ctrl.toggleColorVariable.Trim(), warnings, $"{label}.toggle_color_variable");
            }
            if (!string.IsNullOrWhiteSpace(ctrl.fillColor))
            {
                ApplyVisuColorProperty(elem, "Normal state.Fill color", ctrl.fillColor, warnings, $"{label}.fill_color");
            }
            if (!string.IsNullOrWhiteSpace(ctrl.frameColor))
            {
                ApplyVisuColorProperty(elem, "Normal state.Frame color", ctrl.frameColor, warnings, $"{label}.frame_color");
            }
            if (!string.IsNullOrWhiteSpace(ctrl.alarmFillColor))
            {
                ApplyVisuColorProperty(elem, "Alarm state.Fill color", ctrl.alarmFillColor, warnings, $"{label}.alarm_fill_color");
            }
            if (!string.IsNullOrWhiteSpace(ctrl.alarmFrameColor))
            {
                ApplyVisuColorProperty(elem, "Alarm state.Frame color", ctrl.alarmFrameColor, warnings, $"{label}.alarm_frame_color");
            }

            if (!string.IsNullOrWhiteSpace(ctrl.dataArray))
            {
                TryApplyDataArrayConfig(visuExt, elem, owningVisuGuid, ctrl.dataArray, warnings, $"{label}.data_array");
            }

            if ((ctrl.curves != null && ctrl.curves.Count > 0) ||
                (!string.IsNullOrWhiteSpace(ctrl.xVariable) && !string.IsNullOrWhiteSpace(ctrl.yVariable)))
            {
                TryApplyXyChartConfig(visuExt, elem, ctrl.xVariable, ctrl.yVariable, ctrl.curves, warnings, $"{label}.xy_chart");
            }

            string repoTypeName = map.RepositoryTypeName ?? string.Empty;
            if (string.Equals(repoTypeName, "VisuFbElemRuntimeTrace", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(repoTypeName, "VisuFbElemTrend", StringComparison.OrdinalIgnoreCase))
            {
                var traceVars = NormalizeTraceVariableList(ctrl.traceVariables, ctrl.variable);
                string cfgLabel = string.Equals(repoTypeName, "VisuFbElemTrend", StringComparison.OrdinalIgnoreCase)
                    ? $"{label}.trend"
                    : $"{label}.runtime_trace";
                TryApplyRuntimeTraceConfig(visuExt, elem, ctrl.taskName, traceVars, warnings, cfgLabel, out _);
            }

            if (ctrl.properties != null)
            {
                foreach (var kv in ctrl.properties)
                {
                    TrySetVisuProperty(elem, new[] { kv.Key }, kv.Value, warnings, $"{label}.{kv.Key}");
                }
            }

            return elem;
        }

        private static bool TryApplyDataArrayConfig(
            object visuExt,
            object elem,
            Guid owningVisuGuid,
            string dataArrayExpr,
            List<string> warnings,
            string label)
        {
            if (elem == null || string.IsNullOrWhiteSpace(dataArrayExpr)) return false;
            string expr = dataArrayExpr.Trim();
            bool ok = TrySetVisuProperty(elem, new[] { "Data array", "DataArray" }, expr, warnings, label);

            try
            {
                var getId = elem.GetType().GetMethod("get_id", Type.EmptyTypes);
                int elemId = getId != null ? Convert.ToInt32(getId.Invoke(elem, null)) : -1;
                var rawElem = visuExt != null && elemId >= 0 ? FindModifyableRawElement(visuExt, elemId) : null;
                if (rawElem != null)
                {
                    var listenerType = FindLoadedType("_3S.CoDeSys.VisualElem.Table.ComplexPropertyChangeListener.DataArrayComplexPropertyChangeListener");
                    if (listenerType != null)
                    {
                        var updateMethod = listenerType.GetMethods(
                            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance)
                            .FirstOrDefault(m => m.Name == "UpdateDataArray" && m.GetParameters().Length == 2);
                        if (updateMethod != null)
                        {
                            object target = updateMethod.IsStatic ? null : Activator.CreateInstance(listenerType, true);
                            updateMethod.Invoke(target, new object[] { rawElem, owningVisuGuid });
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                warnings?.Add($"{label}: DataArrayComplexPropertyChangeListener.UpdateDataArray warning: {(ex.InnerException ?? ex).Message}");
            }

            return ok;
        }

        public static string ResolveDefaultXyYAxisName(System.Collections.IEnumerable axes)
        {
            const string fallback = "AxisY1";
            if (axes == null) return fallback;

            var anyInstance = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            foreach (var ax in axes)
            {
                if (ax == null) continue;
                var axType = ax.GetType();
                string pos = axType.GetProperty("AxisPosition", anyInstance)?.GetValue(ax, null)?.ToString();
                if (string.Equals(pos?.Trim(), "Axis_X", StringComparison.OrdinalIgnoreCase))
                    continue;

                string name = axType.GetProperty("AxisName", anyInstance)?.GetValue(ax, null)?.ToString();
                if (string.IsNullOrWhiteSpace(name)) continue;
                if (string.Equals(name.Trim(), "AxisX", StringComparison.OrdinalIgnoreCase))
                    continue;

                return name.Trim();
            }
            return fallback;
        }

        private static bool TryApplyXyChartConfig(
            object visuExt,
            object elem,
            string xVarShorthand,
            string yVarShorthand,
            List<VisuXyCurveSpec> curves,
            List<string> warnings,
            string label)
        {
            if (elem == null) return false;
            var effCurves = new List<VisuXyCurveSpec>();
            if (curves != null && curves.Count > 0)
            {
                effCurves.AddRange(curves.Where(c => c != null));
            }
            else if (!string.IsNullOrWhiteSpace(xVarShorthand) && !string.IsNullOrWhiteSpace(yVarShorthand))
            {
                effCurves.Add(new VisuXyCurveSpec
                {
                    name = "Curve1",
                    xVariable = xVarShorthand.Trim(),
                    yVariable = yVarShorthand.Trim()
                });
            }
            if (effCurves.Count == 0) return false;

            try
            {
                var anyInstance = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                object packet = null;
                object container = null;
                object memberObj = null;

                // Primary path: GenericVisualElem member Id=1147327394 ("XYChart") -> Value.XYPacket
                var getId = elem.GetType().GetMethod("get_id", Type.EmptyTypes);
                int elemId = getId != null ? Convert.ToInt32(getId.Invoke(elem, null)) : -1;
                var rawElem = visuExt != null && elemId >= 0 ? FindModifyableRawElement(visuExt, elemId) : null;
                if (rawElem != null)
                {
                    var getMemberById = rawElem.GetType().GetMethod("GetVisualElemMember", new[] { typeof(long) });
                    if (getMemberById != null)
                    {
                        try { memberObj = getMemberById.Invoke(rawElem, new object[] { 1147327394L }); } catch { }
                    }
                    if (memberObj == null)
                    {
                        var getMemberByName = rawElem.GetType().GetMethod("GetVisualElemMember", new[] { typeof(string) });
                        if (getMemberByName != null)
                        {
                            try { memberObj = getMemberByName.Invoke(rawElem, new object[] { "XYChart" }); } catch { }
                        }
                    }

                    if (memberObj != null)
                    {
                        var valProp = memberObj.GetType().GetProperty("Value", anyInstance);
                        container = valProp?.GetValue(memberObj);
                        if (container != null)
                        {
                            var pktProp = container.GetType().GetProperty("Packet", anyInstance)
                                          ?? container.GetType().GetProperty("XYPacket", anyInstance);
                            if (pktProp != null)
                            {
                                packet = pktProp.GetValue(container);
                            }
                            else
                            {
                                var pktField = container.GetType().GetField("_packet", anyInstance)
                                               ?? container.GetType().GetField("XYPacket", anyInstance)
                                               ?? container.GetType().GetField("_xyPacket", anyInstance);
                                packet = pktField?.GetValue(container);
                            }
                        }
                    }
                }

                // Fallback path: direct get_property("XYChart")
                if (packet == null)
                {
                    var getProp = elem.GetType().GetMethod("get_property", new[] { typeof(string) });
                    if (getProp != null)
                    {
                        try { packet = getProp.Invoke(elem, new object[] { "XYChart" }); } catch { }
                    }
                }

                if (packet == null)
                {
                    warnings?.Add($"{label}: could not read 'XYChart' property packet (member={memberObj?.GetType().Name}, container={container?.GetType().Name}).");
                    return false;
                }

                var packetType = packet.GetType();
                var curveType = FindLoadedType("_3S.CoDeSys.VisualElem.XYChart.Packet.XYChartPropertiesCurve");
                var curvesProp = packetType.GetProperty("Curves");
                var axesProp = packetType.GetProperty("Axes");
                var addCurveMethod = packetType.GetMethod("AddCurve");

                string defaultAxisName = ResolveDefaultXyYAxisName(axesProp?.GetValue(packet) as System.Collections.IEnumerable);

                var existingCurves = (curvesProp?.GetValue(packet) as System.Collections.IEnumerable)?.Cast<object>().ToList() ?? new List<object>();

                for (int i = 0; i < effCurves.Count; i++)
                {
                    var spec = effCurves[i];
                    if (string.IsNullOrWhiteSpace(spec.xVariable) || string.IsNullOrWhiteSpace(spec.yVariable))
                    {
                        warnings?.Add($"{label}[{i}]: both x_variable and y_variable are required.");
                        continue;
                    }

                    object curveObj = i < existingCurves.Count ? existingCurves[i] : null;
                    if (curveObj == null && curveType != null && addCurveMethod != null)
                    {
                        curveObj = Activator.CreateInstance(curveType, true);
                        addCurveMethod.Invoke(packet, new[] { curveObj });
                    }
                    if (curveObj == null)
                    {
                        warnings?.Add($"{label}[{i}]: failed to create or retrieve XYChartPropertiesCurve instance.");
                        continue;
                    }

                    string cName = !string.IsNullOrWhiteSpace(spec.name) ? spec.name.Trim() : $"Curve{i + 1}";
                    string baseType = !string.IsNullOrWhiteSpace(spec.baseType) ? spec.baseType.Trim() : "REAL";
                    string existingAxis = curveObj.GetType().GetProperty("AxisToUse", anyInstance)?.GetValue(curveObj, null)?.ToString();
                    string axisName = !string.IsNullOrWhiteSpace(spec.axis)
                        ? spec.axis.Trim()
                        : (!string.IsNullOrWhiteSpace(existingAxis) && !string.Equals(existingAxis.Trim(), "AxisX", StringComparison.OrdinalIgnoreCase)
                            ? existingAxis.Trim()
                            : defaultAxisName);
                    int lo = spec.lowerBound ?? 0;
                    int hi = spec.upperBound ?? 9;

                    SetObjPropIfExists(curveObj, "CurveName", cName);
                    SetObjPropIfExists(curveObj, "AxisToUse", axisName);

                    string xExpr = spec.xVariable.Trim();
                    SetObjPropIfExists(curveObj, "DataXVariable", xExpr);
                    SetObjPropIfExists(curveObj, "DataXVariablePath", xExpr);
                    SetObjPropIfExists(curveObj, "DataXVariableBaseType", baseType);
                    SetObjPropIfExists(curveObj, "ArrayDimX", 1);
                    SetObjPropIfExists(curveObj, "LowerBorderX1", lo);
                    SetObjPropIfExists(curveObj, "UpperBorderX1", hi);

                    string yExpr = spec.yVariable.Trim();
                    SetObjPropIfExists(curveObj, "DataYVariable", yExpr);
                    SetObjPropIfExists(curveObj, "DataYVariablePath", yExpr);
                    SetObjPropIfExists(curveObj, "DataYVariableBaseType", baseType);
                    SetObjPropIfExists(curveObj, "ArrayDimY", 1);
                    SetObjPropIfExists(curveObj, "LowerBorderY1", lo);
                    SetObjPropIfExists(curveObj, "UpperBorderY1", hi);
                }

                // If packet came from GenericVisualElem's XYPacket container, it was mutated in place
                // (also invoke SetModified/Value setter if present so CODESYS marks the element dirty).
                if (container != null)
                {
                    var pktProp = container.GetType().GetProperty("Packet", anyInstance)
                                  ?? container.GetType().GetProperty("XYPacket", anyInstance);
                    if (pktProp != null && pktProp.CanWrite)
                    {
                        try { pktProp.SetValue(container, packet, null); } catch { }
                    }
                    if (memberObj != null)
                    {
                        var valProp = memberObj.GetType().GetProperty("Value", anyInstance);
                        if (valProp != null && valProp.CanWrite)
                        {
                            try { valProp.SetValue(memberObj, container, null); } catch { }
                        }
                    }
                    return true;
                }

                return TrySetVisuProperty(elem, new[] { "XYChart" }, packet, warnings, label);
            }
            catch (Exception ex)
            {
                warnings?.Add($"{label}: XYChart configuration failed: {(ex.InnerException ?? ex).Message}");
                return false;
            }
        }

        private static readonly Guid AlarmConfigurationTypeGuid = new Guid("C0A56CE5-14A3-4757-AC56-3EAB44C974B3");
        private static readonly Guid AlarmGroupTypeGuid = new Guid("21F4ED1D-EC95-4666-820E-4ABF64D93D6B");
        private static readonly Guid AlarmClassTypeGuid = new Guid("B8B46F61-C7C1-4259-87E4-26FE674798F9");
        private static readonly Guid TextListTypeGuid = new Guid("2bef0454-1bd3-412a-ac2c-af0f31dbc40f");
        private static readonly Guid TrendRecordingManagerTypeGuid = new Guid("49395B8D-29D2-40DB-A655-EAE6A5627611");
        private static readonly Guid TrendRecordingTypeGuid = new Guid("ABF325DA-EDEF-4010-9B49-0DE4EC1BB653");

        private class PendingTrendConfig
        {
            public int ElementId { get; set; }
            public string PacketName { get; set; }
            public string TaskName { get; set; }
            public List<string> TraceVariables { get; set; }
            public string Label { get; set; }
        }

        private static object FindElementById(object elemListObj, int elemId)
        {
            if (elemListObj == null || elemId < 0) return null;
            var anyInstance = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var lenMethod = elemListObj.GetType().GetMethod("__len__", anyInstance);
            var getItemMethod = elemListObj.GetType().GetMethod("get_Item", new[] { typeof(int) });
            if (lenMethod == null || getItemMethod == null) return null;
            int len = Convert.ToInt32(lenMethod.Invoke(elemListObj, null));
            for (int i = 0; i < len; i++)
            {
                var e = getItemMethod.Invoke(elemListObj, new object[] { i });
                if (e == null) continue;
                var gid = e.GetType().GetMethod("get_id", Type.EmptyTypes);
                if (gid != null && Convert.ToInt32(gid.Invoke(e, null)) == elemId) return e;
            }
            return null;
        }

        private static readonly int[] DefaultTraceColors = new[]
        {
            unchecked((int)0xFF0066CC),
            unchecked((int)0xFF00994C),
            unchecked((int)0xFFCC3300),
            unchecked((int)0xFF9933CC),
            unchecked((int)0xFFCC9900),
            unchecked((int)0xFF009999)
        };

        public static string ResolveDefaultTaskName(IEnumerable<string> taskNames)
        {
            if (taskNames == null) return "MainTask";
            var list = taskNames
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Select(n => n.Trim())
                .ToList();
            if (list.Count == 0) return "MainTask";

            var main = list.FirstOrDefault(n => string.Equals(n, "MainTask", StringComparison.OrdinalIgnoreCase));
            if (main != null) return main;

            var nonVisu = list.FirstOrDefault(n => !string.Equals(n, "VISU_TASK", StringComparison.OrdinalIgnoreCase));
            if (nonVisu != null) return nonVisu;

            return list[0];
        }

        public static List<string> NormalizeTraceVariableList(IEnumerable<string> traceVariables, string variableShorthand)
        {
            var result = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (traceVariables != null)
            {
                foreach (var v in traceVariables)
                {
                    if (string.IsNullOrWhiteSpace(v)) continue;
                    string trimmed = v.Trim();
                    if (seen.Add(trimmed)) result.Add(trimmed);
                }
            }

            if (!string.IsNullOrWhiteSpace(variableShorthand))
            {
                string trimmed = variableShorthand.Trim();
                if (seen.Add(trimmed)) result.Add(trimmed);
            }

            return result;
        }

        private static object GetObjectMgr(out int projectHandle, out Guid appGuid)
        {
            projectHandle = -1;
            appGuid = Guid.Empty;

            var siType = typeof(_3S.CoDeSys.Core.SystemInstances);
            object objMgr = null;
            try
            {
                objMgr = siType.GetProperty("ObjectMgrOrNull", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)?.GetValue(null, null);
            }
            catch { }
            if (objMgr == null) return null;

            try
            {
                var primProj = CodesysContext.PrimaryProject;
                if (primProj != null)
                {
                    var app = primProj.active_application as IScriptObject;
                    if (app == null)
                    {
                        var appExt = primProj.active_application as IExtendedObject<IScriptObject>;
                        app = appExt?.BaseObject;
                    }
                    if (app != null) appGuid = app.guid;
                }
            }
            catch { }

            try
            {
                var eng = siType.GetProperty("EngineOrNull", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)?.GetValue(null, null);
                var projs = eng?.GetType().GetProperty("Projects")?.GetValue(eng, null);
                var coreProj = projs?.GetType().GetProperty("PrimaryProject")?.GetValue(projs, null);
                if (coreProj != null)
                {
                    var hVal = coreProj.GetType().GetProperty("Handle")?.GetValue(coreProj, null);
                    if (hVal != null) projectHandle = Convert.ToInt32(hVal);
                    if (appGuid == Guid.Empty)
                    {
                        var aVal = coreProj.GetType().GetProperty("ActiveApplication")?.GetValue(coreProj, null);
                        if (aVal is Guid ag) appGuid = ag;
                    }
                }
            }
            catch { }

            return projectHandle >= 0 ? objMgr : null;
        }

        private static List<Guid> FindProjectObjectsByTypeGuid(object objMgr, int projectHandle, Guid targetTypeGuid)
        {
            var matches = new List<Guid>();
            if (objMgr == null || projectHandle < 0) return matches;

            try
            {
                var getAll = objMgr.GetType().GetMethod("GetAllObjects", new[] { typeof(int) });
                var getStub = objMgr.GetType().GetMethod("GetMetaObjectStub", new[] { typeof(int), typeof(Guid) });
                if (getAll == null || getStub == null) return matches;

                var allGuids = getAll.Invoke(objMgr, new object[] { projectHandle }) as Guid[];
                if (allGuids == null) return matches;

                foreach (var g in allGuids)
                {
                    try
                    {
                        var stub = getStub.Invoke(objMgr, new object[] { projectHandle, g });
                        if (stub == null) continue;
                        var typeGuidProp = stub.GetType().GetProperty("ObjectTypeGuid") ?? stub.GetType().GetProperty("TypeGuid");
                        var objType = typeGuidProp?.GetValue(stub, null);
                        if (objType is Guid tg && tg == targetTypeGuid)
                        {
                            matches.Add(g);
                            continue;
                        }
                        var typeProp = stub.GetType().GetProperty("Type");
                        var clrType = typeProp?.GetValue(stub, null) as Type;
                        if (clrType != null)
                        {
                            foreach (var attr in clrType.GetCustomAttributesData())
                            {
                                if (attr.AttributeType.Name == "TypeGuidAttribute" && attr.ConstructorArguments.Count > 0)
                                {
                                    if (Guid.TryParse(attr.ConstructorArguments[0].Value?.ToString(), out Guid parsed) && parsed == targetTypeGuid)
                                    {
                                        matches.Add(g);
                                        break;
                                    }
                                }
                            }
                        }
                    }
                    catch { }
                }
            }
            catch { }

            return matches;
        }

        private static List<string> DiscoverProjectTaskNames()
        {
            var tasks = new List<string>();
            try
            {
                var primProj = CodesysContext.PrimaryProject;
                if (primProj == null) return tasks;

                var rootApp = primProj.active_application as IScriptTreeObject;
                if (rootApp == null) return tasks;

                var children = rootApp.get_children(false);
                if (children == null) return tasks;

                foreach (var child in children)
                {
                    var so = child as IScriptObject ?? (child as IExtendedObject<IScriptObject>)?.BaseObject;
                    if (so == null) continue;
                    string name = so.get_name(false) ?? string.Empty;
                    if (name.IndexOf("Task Configuration", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        var tcTree = child as IScriptTreeObject;
                        if (tcTree == null) continue;
                        var tcChildren = tcTree.get_children(false);
                        if (tcChildren == null) continue;
                        foreach (var tc in tcChildren)
                        {
                            var tso = tc as IScriptObject ?? (tc as IExtendedObject<IScriptObject>)?.BaseObject;
                            string tn = tso?.get_name(false);
                            if (!string.IsNullOrWhiteSpace(tn)) tasks.Add(tn.Trim());
                        }
                    }
                }
            }
            catch { }

            return tasks;
        }

        private static string ResolveProjectTaskName(string explicitTaskName)
        {
            if (!string.IsNullOrWhiteSpace(explicitTaskName)) return explicitTaskName.Trim();
            return ResolveDefaultTaskName(DiscoverProjectTaskNames());
        }

        private static Guid CreateProjectObjectWithFactory(
            object objMgr,
            int projectHandle,
            Guid parentGuid,
            string factoryTypeName,
            string defaultName,
            out object createdObj,
            List<string> warnings,
            string label)
        {
            createdObj = null;
            var factoryType = FindLoadedType(factoryTypeName);
            if (factoryType == null)
            {
                warnings?.Add($"{label}: factory type '{factoryTypeName}' is not loaded.");
                return Guid.Empty;
            }

            object factory = Activator.CreateInstance(factoryType, true);
            var createMethod = factoryType.GetMethod("Create", Type.EmptyTypes);
            if (createMethod == null)
            {
                warnings?.Add($"{label}: '{factoryTypeName}.Create()' not found.");
                return Guid.Empty;
            }

            createdObj = createMethod.Invoke(factory, null);
            if (createdObj == null)
            {
                warnings?.Add($"{label}: '{factoryTypeName}.Create()' returned null.");
                return Guid.Empty;
            }

            var addMethod = objMgr.GetType().GetMethods()
                .FirstOrDefault(m => m.Name == "AddObject" && m.GetParameters().Length == 6);
            if (addMethod == null)
            {
                warnings?.Add($"{label}: IObjectManager.AddObject(6 args) not found.");
                return Guid.Empty;
            }

            Guid targetObjectGuid = Guid.NewGuid();
            Guid newGuid = (Guid)addMethod.Invoke(objMgr, new object[] { projectHandle, parentGuid, targetObjectGuid, createdObj, defaultName, -1 });

            var createdCb = factoryType.GetMethod("ObjectCreated", new[] { typeof(int), typeof(Guid) });
            if (createdCb != null && newGuid != Guid.Empty)
            {
                bool alreadyInitialized = false;
                try
                {
                    var getRead = objMgr.GetType().GetMethod("GetObjectToRead", new[] { typeof(int), typeof(Guid) });
                    var meta = getRead?.Invoke(objMgr, new object[] { projectHandle, newGuid });
                    var subGuids = meta?.GetType().GetProperty("SubObjectGuids")?.GetValue(meta, null) as Guid[];
                    if (subGuids != null && subGuids.Length > 0) alreadyInitialized = true;
                }
                catch { }

                if (!alreadyInitialized)
                {
                    try { createdCb.Invoke(factory, new object[] { projectHandle, newGuid }); }
                    catch (Exception ex)
                    {
                        warnings?.Add($"{label}: ObjectCreated warning: {(ex.InnerException ?? ex).Message}");
                    }
                }
            }

            return newGuid;
        }

        private static object GetMetaObject(object objMgr, int projectHandle, Guid objectGuid, bool forModify)
        {
            if (objMgr == null || projectHandle < 0 || objectGuid == Guid.Empty) return null;
            string methodName = forModify ? "GetObjectToModify" : "GetObjectToRead";
            var m = objMgr.GetType().GetMethod(methodName, new[] { typeof(int), typeof(Guid) });
            if (m == null) return null;
            return m.Invoke(objMgr, new object[] { projectHandle, objectGuid });
        }

        private static void CommitMetaObject(object objMgr, object metaObject, bool commit)
        {
            if (objMgr == null || metaObject == null) return;
            try
            {
                var setObj = objMgr.GetType().GetMethods()
                    .FirstOrDefault(m => m.Name == "SetObject" && m.GetParameters().Length == 3);
                setObj?.Invoke(objMgr, new object[] { metaObject, commit, null });
            }
            catch { }
        }

        private static object GetObjectFromMeta(object objMgr, int projectHandle, Guid objectGuid, bool forModify)
        {
            var meta = GetMetaObject(objMgr, projectHandle, objectGuid, forModify);
            return meta?.GetType().GetProperty("Object")?.GetValue(meta, null);
        }

        private static bool EnsureAlarmConfiguration(string alarmExpr, string alarmMessage, List<string> warnings, string label)
        {
            try
            {
                var objMgr = GetObjectMgr(out int projectHandle, out Guid appGuid);
                if (objMgr == null || appGuid == Guid.Empty)
                {
                    warnings?.Add($"{label}: ObjectMgr or active Application Guid unavailable.");
                    return false;
                }

                // 1. Ensure AlarmConfigurationObject exists under Application
                var existingCfgs = FindProjectObjectsByTypeGuid(objMgr, projectHandle, AlarmConfigurationTypeGuid);
                Guid alarmCfgGuid = existingCfgs.Count > 0 ? existingCfgs[0] : Guid.Empty;
                if (alarmCfgGuid == Guid.Empty)
                {
                    alarmCfgGuid = CreateProjectObjectWithFactory(
                        objMgr,
                        projectHandle,
                        appGuid,
                        "_3S.CoDeSys.AlarmConfigurationObjects.AlarmConfigurationObjectFactory",
                        "Alarm Configuration",
                        out _,
                        warnings,
                        label);
                    if (alarmCfgGuid == Guid.Empty) return false;
                }

                // 2. Ensure at least one AlarmGroupObject exists under AlarmConfiguration
                var existingGroups = FindProjectObjectsByTypeGuid(objMgr, projectHandle, AlarmGroupTypeGuid);
                Guid alarmGroupGuid = existingGroups.Count > 0 ? existingGroups[0] : Guid.Empty;
                if (alarmGroupGuid == Guid.Empty)
                {
                    try
                    {
                        var cfgReadObj = GetObjectFromMeta(objMgr, projectHandle, alarmCfgGuid, false);
                        var getGrpGuids = cfgReadObj?.GetType().GetMethod("GetAlarmGroupObjectGuids", Type.EmptyTypes);
                        var grpGuids = getGrpGuids?.Invoke(cfgReadObj, null) as Guid[];
                        if (grpGuids != null)
                        {
                            foreach (var gg in grpGuids)
                            {
                                if (gg != Guid.Empty) { alarmGroupGuid = gg; break; }
                            }
                        }
                    }
                    catch { }
                }
                if (alarmGroupGuid == Guid.Empty)
                {
                    var cfgMeta = GetMetaObject(objMgr, projectHandle, alarmCfgGuid, true);
                    bool cfgCommitted = false;
                    try
                    {
                        var cfgObj = cfgMeta?.GetType().GetProperty("Object")?.GetValue(cfgMeta, null);
                        var addPredef = cfgObj?.GetType().GetMethod("AddPredefinedAlarmGroup", new[] { typeof(string) });
                        if (addPredef != null)
                        {
                            try
                            {
                                alarmGroupGuid = (Guid)addPredef.Invoke(cfgObj, new object[] { "AlarmGroup" });
                                cfgCommitted = true;
                            }
                            catch (Exception ex)
                            {
                                warnings?.Add($"{label}: AddPredefinedAlarmGroup warning: {(ex.InnerException ?? ex).Message}");
                            }
                        }
                    }
                    finally
                    {
                        CommitMetaObject(objMgr, cfgMeta, cfgCommitted);
                    }

                    if (alarmGroupGuid == Guid.Empty)
                    {
                        alarmGroupGuid = CreateProjectObjectWithFactory(
                            objMgr,
                            projectHandle,
                            alarmCfgGuid,
                            "_3S.CoDeSys.AlarmConfigurationObjects.AlarmGroupObjectFactory",
                            "AlarmGroup",
                            out _,
                            warnings,
                            label);
                    }
                }

                if (alarmGroupGuid == Guid.Empty)
                {
                    warnings?.Add($"{label}: failed to find or create AlarmGroupObject.");
                    return false;
                }

                // 3. Read-first check: avoid GetObjectToModify if matching alarm (or default alarm) already exists
                var grpReadObj = GetObjectFromMeta(objMgr, projectHandle, alarmGroupGuid, false);
                if (grpReadObj != null)
                {
                    var readAlarms = grpReadObj.GetType().GetProperty("Alarms")?.GetValue(grpReadObj, null) as Array;
                    int readCount = readAlarms?.Length ?? 0;
                    if (string.IsNullOrWhiteSpace(alarmExpr) && readCount > 0) return true;
                    string targetExpr = !string.IsNullOrWhiteSpace(alarmExpr) ? alarmExpr.Trim() : "TRUE";
                    if (readAlarms != null)
                    {
                        foreach (var existing in readAlarms)
                        {
                            var obs = existing?.GetType().GetProperty("ObservationType")?.GetValue(existing, null);
                            var obsExpr = obs?.GetType().GetProperty("Expression")?.GetValue(obs, null)?.ToString();
                            if (string.Equals(obsExpr?.Trim(), targetExpr, StringComparison.OrdinalIgnoreCase))
                            {
                                return true;
                            }
                        }
                    }
                }

                // 4. Open AlarmGroupObject for modification to add missing alarm entry (ALWAYS commit/release!)
                var grpMeta = GetMetaObject(objMgr, projectHandle, alarmGroupGuid, true);
                var grpObj = grpMeta?.GetType().GetProperty("Object")?.GetValue(grpMeta, null);
                if (grpMeta == null || grpObj == null)
                {
                    CommitMetaObject(objMgr, grpMeta, false);
                    warnings?.Add($"{label}: failed to open AlarmGroupObject for modification.");
                    return false;
                }

                bool grpCommitted = false;
                string pendingMsgId = null;
                string grpNameForTl = null;
                try
                {
                    grpNameForTl = grpMeta.GetType().GetProperty("Name")?.GetValue(grpMeta, null)?.ToString();
                    var alarmsProp = grpObj.GetType().GetProperty("Alarms");
                    var existingAlarms = alarmsProp?.GetValue(grpObj, null) as Array;
                    int alarmCount = existingAlarms?.Length ?? 0;

                    bool shouldAdd = !string.IsNullOrWhiteSpace(alarmExpr) || alarmCount == 0;
                    if (!shouldAdd) return true;

                    string expr = !string.IsNullOrWhiteSpace(alarmExpr) ? alarmExpr.Trim() : "TRUE";
                    if (existingAlarms != null)
                    {
                        foreach (var existing in existingAlarms)
                        {
                            var obs = existing?.GetType().GetProperty("ObservationType")?.GetValue(existing, null);
                            var obsExpr = obs?.GetType().GetProperty("Expression")?.GetValue(obs, null)?.ToString();
                            if (string.Equals(obsExpr?.Trim(), expr, StringComparison.OrdinalIgnoreCase))
                            {
                                return true;
                            }
                        }
                    }

                    var alarmType = FindLoadedType("_3S.CoDeSys.AlarmConfigurationObjects.Alarm");
                    var obsType = FindLoadedType("_3S.CoDeSys.AlarmConfigurationObjects.DigitalObservation");
                    if (alarmType == null || obsType == null)
                    {
                        warnings?.Add($"{label}: Alarm or DigitalObservation type is not loaded.");
                        return false;
                    }

                    var alarmObj = Activator.CreateInstance(alarmType, true);
                    var obsObj = Activator.CreateInstance(obsType, true);
                    SetObjPropIfExists(obsObj, "Expression", expr);
                    SetObjPropIfExists(obsObj, "ExpressionToCompare", "TRUE");
                    SetObjPropIfExists(alarmObj, "ObservationType", obsObj);
                    SetObjPropIfExists(alarmObj, "ID", $"ALM_{alarmCount + 1}");

                    // Assign AlarmClassObject via SetAlarmClass(IAlarmClassObject) — FullAlarmClassName is read-only
                    try
                    {
                        var classGuids = FindProjectObjectsByTypeGuid(objMgr, projectHandle, AlarmClassTypeGuid);
                        object chosenClassObj = null;
                        foreach (var cg in classGuids)
                        {
                            var metaRead = GetMetaObject(objMgr, projectHandle, cg, false);
                            var clsName = metaRead?.GetType().GetProperty("Name")?.GetValue(metaRead, null)?.ToString();
                            var clsObj = metaRead?.GetType().GetProperty("Object")?.GetValue(metaRead, null);
                            if (clsObj == null) continue;
                            if (chosenClassObj == null) chosenClassObj = clsObj;
                            if (string.Equals(clsName, "Error", StringComparison.OrdinalIgnoreCase))
                            {
                                chosenClassObj = clsObj;
                                break;
                            }
                        }
                        if (chosenClassObj != null)
                        {
                            var setClass = alarmObj.GetType().GetMethods()
                                .FirstOrDefault(m => m.Name == "SetAlarmClass" && m.GetParameters().Length == 1);
                            setClass?.Invoke(alarmObj, new[] { chosenClassObj });
                        }
                    }
                    catch (Exception ex)
                    {
                        warnings?.Add($"{label}: SetAlarmClass warning: {(ex.InnerException ?? ex).Message}");
                    }

                    var addAlarmMethod = grpObj.GetType().GetMethod("AddAlarm");
                    if (addAlarmMethod != null)
                    {
                        addAlarmMethod.Invoke(grpObj, new[] { alarmObj });
                        grpCommitted = true;
                    }

                    // Ensure alarm has a MessageID so we can commit the companion TextList (2bef0454-...) separately
                    if (!string.IsNullOrWhiteSpace(alarmMessage))
                    {
                        try
                        {
                            var getMsgId = alarmObj.GetType().GetMethod("GetMessageID", new[] { typeof(int) });
                            var setMsgId = alarmObj.GetType().GetMethod("SetMessageID", new[] { typeof(int), typeof(string) });
                            var addMsg = alarmObj.GetType().GetMethod("AddMessage", Type.EmptyTypes);
                            var cntMsgProp = alarmObj.GetType().GetProperty("CountMessages");

                            int msgCount = cntMsgProp != null ? Convert.ToInt32(cntMsgProp.GetValue(alarmObj, null)) : 0;
                            if (msgCount == 0 && addMsg != null)
                            {
                                addMsg.Invoke(alarmObj, null);
                                msgCount = cntMsgProp != null ? Convert.ToInt32(cntMsgProp.GetValue(alarmObj, null)) : 0;
                            }

                            if (getMsgId != null && msgCount > 0)
                            {
                                try { pendingMsgId = getMsgId.Invoke(alarmObj, new object[] { 0 })?.ToString(); } catch { }
                            }
                            if (string.IsNullOrWhiteSpace(pendingMsgId))
                            {
                                pendingMsgId = $"ALM_{alarmCount + 1}";
                                if (setMsgId != null && msgCount > 0)
                                {
                                    try { setMsgId.Invoke(alarmObj, new object[] { 0, pendingMsgId }); }
                                    catch
                                    {
                                        try { setMsgId.Invoke(alarmObj, new object[] { 1, pendingMsgId }); } catch { }
                                    }
                                }
                            }
                            grpCommitted = true;
                        }
                        catch (Exception ex)
                        {
                            warnings?.Add($"{label}: Alarm MessageID assignment warning: {(ex.InnerException ?? ex).Message}");
                        }
                    }
                }
                finally
                {
                    CommitMetaObject(objMgr, grpMeta, grpCommitted);
                }

                // 5. Commit companion AlarmGroup TextList (TypeGuid 2bef0454-...) as its own IMetaObject
                if (!string.IsNullOrWhiteSpace(alarmMessage) && !string.IsNullOrWhiteSpace(pendingMsgId))
                {
                    Guid alarmTextListGuid = Guid.Empty;
                    try
                    {
                        var cfgReadMeta = GetMetaObject(objMgr, projectHandle, alarmCfgGuid, false);
                        var subGuids = cfgReadMeta?.GetType().GetProperty("SubObjectGuids")?.GetValue(cfgReadMeta, null) as Guid[];
                        var allTls = FindProjectObjectsByTypeGuid(objMgr, projectHandle, TextListTypeGuid);
                        var tlCandidates = new List<Guid>();
                        if (subGuids != null)
                        {
                            foreach (var sg in subGuids)
                            {
                                if (allTls.Contains(sg)) tlCandidates.Add(sg);
                            }
                        }
                        if (tlCandidates.Count == 0) tlCandidates.AddRange(allTls);

                        foreach (var tg in tlCandidates)
                        {
                            var tMeta = GetMetaObject(objMgr, projectHandle, tg, false);
                            string tName = tMeta?.GetType().GetProperty("Name")?.GetValue(tMeta, null)?.ToString();
                            if (alarmTextListGuid == Guid.Empty) alarmTextListGuid = tg;
                            if (!string.IsNullOrWhiteSpace(grpNameForTl) &&
                                string.Equals(tName?.Trim(), grpNameForTl.Trim(), StringComparison.OrdinalIgnoreCase))
                            {
                                alarmTextListGuid = tg;
                                break;
                            }
                        }
                    }
                    catch { }

                    if (alarmTextListGuid != Guid.Empty)
                    {
                        var tlMeta = GetMetaObject(objMgr, projectHandle, alarmTextListGuid, true);
                        bool tlCommitted = false;
                        string actualMsgId = null;
                        try
                        {
                            var tlObj = tlMeta?.GetType().GetProperty("Object")?.GetValue(tlMeta, null);
                            if (tlObj != null)
                            {
                                var countProp = tlObj.GetType().GetProperty("Count");
                                var getRowAt = tlObj.GetType().GetMethod("GetTextListRowAt", new[] { typeof(int) });
                                bool updatedExisting = false;

                                if (countProp != null && getRowAt != null)
                                {
                                    int rowCount = Convert.ToInt32(countProp.GetValue(tlObj, null));
                                    for (int ri = 0; ri < rowCount; ri++)
                                    {
                                        var r = getRowAt.Invoke(tlObj, new object[] { ri });
                                        string ridVal = r?.GetType().GetProperty("ID")?.GetValue(r, null)?.ToString();
                                        if (string.Equals(ridVal?.Trim(), pendingMsgId.Trim(), StringComparison.OrdinalIgnoreCase))
                                        {
                                            SetObjPropIfExists(r, "Default", alarmMessage.Trim());
                                            updatedExisting = true;
                                            tlCommitted = true;
                                            break;
                                        }
                                    }
                                }

                                if (!updatedExisting)
                                {
                                    var addTextMethod = tlObj.GetType().GetMethods()
                                        .FirstOrDefault(m => m.Name == "AddText" && m.GetParameters().Length == 3);
                                    if (addTextMethod != null)
                                    {
                                        var callArgs = new object[] { alarmMessage.Trim(), pendingMsgId, false };
                                        var retId = addTextMethod.Invoke(tlObj, callArgs)?.ToString();
                                        if (!string.IsNullOrWhiteSpace(retId)) actualMsgId = retId;
                                        tlCommitted = true;
                                    }
                                    else if (countProp != null && getRowAt != null)
                                    {
                                        var addEmptyRow = tlObj.GetType().GetMethod("AddEmptyRow", Type.EmptyTypes);
                                        addEmptyRow?.Invoke(tlObj, null);
                                        int rowCount = Convert.ToInt32(countProp.GetValue(tlObj, null));
                                        if (rowCount > 0)
                                        {
                                            var rowObj = getRowAt.Invoke(tlObj, new object[] { rowCount - 1 });
                                            if (rowObj != null)
                                            {
                                                SetObjPropIfExists(rowObj, "ID", pendingMsgId);
                                                SetObjPropIfExists(rowObj, "Default", alarmMessage.Trim());
                                                tlCommitted = true;
                                            }
                                        }
                                    }
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            warnings?.Add($"{label}: Companion TextList commit warning: {(ex.InnerException ?? ex).Message}");
                        }
                        finally
                        {
                            CommitMetaObject(objMgr, tlMeta, tlCommitted);
                        }

                        // If AddText allocated a different ID, update the alarm's MessageID to match
                        if (!string.IsNullOrWhiteSpace(actualMsgId) &&
                            !string.Equals(actualMsgId.Trim(), pendingMsgId.Trim(), StringComparison.OrdinalIgnoreCase))
                        {
                            var grpMeta2 = GetMetaObject(objMgr, projectHandle, alarmGroupGuid, true);
                            bool grpCommitted2 = false;
                            try
                            {
                                var grpObj2 = grpMeta2?.GetType().GetProperty("Object")?.GetValue(grpMeta2, null);
                                var alarms2 = grpObj2?.GetType().GetProperty("Alarms")?.GetValue(grpObj2, null) as Array;
                                if (alarms2 != null && alarms2.Length > 0)
                                {
                                    var targetAlm = alarms2.GetValue(alarms2.Length - 1);
                                    var setMsgId2 = targetAlm?.GetType().GetMethod("SetMessageID", new[] { typeof(int), typeof(string) });
                                    setMsgId2?.Invoke(targetAlm, new object[] { 0, actualMsgId.Trim() });
                                    grpCommitted2 = true;
                                }
                            }
                            catch { }
                            finally
                            {
                                CommitMetaObject(objMgr, grpMeta2, grpCommitted2);
                            }
                        }
                    }
                }

                return true;
            }
            catch (Exception ex)
            {
                warnings?.Add($"{label}: AlarmConfiguration setup failed: {(ex.InnerException ?? ex).Message}");
                return false;
            }
        }

        private static bool PopulateTracePacket(object packet, string resolvedTaskName, List<string> traceVars, List<string> warnings, string label)
        {
            if (packet == null) return false;
            var anyInstance = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;

            if (!string.IsNullOrWhiteSpace(resolvedTaskName))
            {
                SetObjPropIfExists(packet, "TaskName", resolvedTaskName);
            }

            // Mark packet initialized (PacketFlags: Completet=1 | Autostart=2)
            try
            {
                var pfProp = packet.GetType().GetProperty("PacketFlags", anyInstance);
                if (pfProp != null && pfProp.CanWrite && pfProp.PropertyType.IsEnum)
                {
                    var flagsVal = Enum.ToObject(pfProp.PropertyType, 3);
                    pfProp.SetValue(packet, flagsVal, null);
                }
            }
            catch { }

            if (traceVars != null && traceVars.Count > 0)
            {
                var varType = FindLoadedType("_3S.CoDeSys.VisualElem.Trace.Objects.TraceMgrVariable");
                var addVarMethod = packet.GetType().GetMethod("AddVariable", anyInstance);
                var existingVarsProp = packet.GetType().GetProperty("Variables", anyInstance);
                var existingVars = existingVarsProp?.GetValue(packet, null) as System.Collections.IEnumerable;
                var existingNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                if (existingVars != null)
                {
                    foreach (var ev in existingVars)
                    {
                        string vn = ev?.GetType().GetProperty("VariableName", anyInstance)?.GetValue(ev, null)?.ToString();
                        if (!string.IsNullOrWhiteSpace(vn)) existingNames.Add(vn.Trim());
                    }
                }

                if (varType != null && addVarMethod != null)
                {
                    int colorIdx = existingNames.Count;
                    foreach (var vName in traceVars)
                    {
                        if (existingNames.Contains(vName)) continue;
                        var tv = Activator.CreateInstance(varType, true);
                        SetObjPropIfExists(tv, "VariableName", vName);
                        SetObjPropIfExists(tv, "GraphColor", DefaultTraceColors[colorIdx % DefaultTraceColors.Length]);
                        addVarMethod.Invoke(packet, new[] { tv });
                        existingNames.Add(vName);
                        colorIdx++;
                    }
                }
                else
                {
                    warnings?.Add($"{label}: TraceMgrVariable or AddVariable not available.");
                }
            }

            return true;
        }

        private static object FindElementPacketContainer(object rawElem, out object owningMember)
        {
            owningMember = null;
            if (rawElem == null) return null;
            var anyInstance = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var containerIface = FindLoadedType("_3S.CoDeSys.VisualElem.ITraceMgrPacketContainer");

            var membersProp = rawElem.GetType().GetProperty("VisualElemMemberList", anyInstance);
            var members = membersProp?.GetValue(rawElem, null) as System.Collections.IEnumerable;
            if (members == null) return null;

            foreach (var m in members)
            {
                if (m == null) continue;
                var val = m.GetType().GetProperty("Value", anyInstance)?.GetValue(m, null);
                if (val == null) continue;
                if ((containerIface != null && containerIface.IsInstanceOfType(val)) ||
                    val.GetType().Name.IndexOf("ElementPacketBundle", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    owningMember = m;
                    return val;
                }
            }
            return null;
        }

        private static bool EnsureTrendRecordingObject(
            string packetName,
            string taskName,
            List<string> traceVars,
            List<string> warnings,
            string label)
        {
            if (string.IsNullOrWhiteSpace(packetName))
            {
                warnings?.Add($"{label}: Trend PacketName is empty; skipping TrendRecordingObject creation.");
                return false;
            }

            try
            {
                var objMgr = GetObjectMgr(out int projectHandle, out Guid appGuid);
                if (objMgr == null || appGuid == Guid.Empty)
                {
                    warnings?.Add($"{label}: ObjectMgr or active Application Guid unavailable.");
                    return false;
                }

                // 1. Ensure TrendRecordingManagerObject exists under Application
                var existingMgrs = FindProjectObjectsByTypeGuid(objMgr, projectHandle, TrendRecordingManagerTypeGuid);
                Guid mgrGuid = existingMgrs.Count > 0 ? existingMgrs[0] : Guid.Empty;
                if (mgrGuid == Guid.Empty)
                {
                    mgrGuid = CreateProjectObjectWithFactory(
                        objMgr,
                        projectHandle,
                        appGuid,
                        "_3S.CoDeSys.TrendRecordingObjects.TrendRecordingManagerObjectFactory",
                        "Trend Recording Manager",
                        out _,
                        warnings,
                        label);
                    if (mgrGuid == Guid.Empty) return false;
                }

                // 2. Find or create TrendRecordingObject matching PacketName
                var allTrendRecs = FindProjectObjectsByTypeGuid(objMgr, projectHandle, TrendRecordingTypeGuid);
                Guid trendRecGuid = Guid.Empty;
                foreach (var g in allTrendRecs)
                {
                    var metaRead = GetMetaObject(objMgr, projectHandle, g, false);
                    var nm = metaRead?.GetType().GetProperty("Name")?.GetValue(metaRead, null)?.ToString();
                    if (string.Equals(nm?.Trim(), packetName.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        trendRecGuid = g;
                        break;
                    }
                }

                if (trendRecGuid == Guid.Empty)
                {
                    trendRecGuid = CreateProjectObjectWithFactory(
                        objMgr,
                        projectHandle,
                        mgrGuid,
                        "_3S.CoDeSys.TrendRecordingObjects.TrendRecordingObjectFactory",
                        packetName.Trim(),
                        out _,
                        warnings,
                        label);
                }

                if (trendRecGuid == Guid.Empty)
                {
                    warnings?.Add($"{label}: failed to find or create TrendRecordingObject '{packetName}'.");
                    return false;
                }

                // 3. Configure TrendRecordingObject.Packet and ALWAYS commit/release
                var anyInstance = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                var trendMeta = GetMetaObject(objMgr, projectHandle, trendRecGuid, true);
                var trendObj = trendMeta?.GetType().GetProperty("Object")?.GetValue(trendMeta, null);
                if (trendMeta == null || trendObj == null)
                {
                    CommitMetaObject(objMgr, trendMeta, false);
                    warnings?.Add($"{label}: failed to open TrendRecordingObject '{packetName}' for modification.");
                    return false;
                }

                bool committed = false;
                try
                {
                    var packetProp = trendObj.GetType().GetProperty("Packet", anyInstance);
                    object packet = packetProp?.GetValue(trendObj, null);
                    if (packet == null)
                    {
                        var packetType = FindLoadedType("_3S.CoDeSys.VisualElem.Trace.Objects.TraceMgrPacket");
                        if (packetType == null)
                        {
                            warnings?.Add($"{label}: TraceMgrPacket type not loaded.");
                            return false;
                        }
                        packet = Activator.CreateInstance(packetType, true);
                    }

                    SetObjPropIfExists(packet, "PacketName", packetName.Trim());
                    string resolvedTask = ResolveProjectTaskName(taskName);
                    PopulateTracePacket(packet, resolvedTask, traceVars, warnings, label);
                    if (packetProp != null && packetProp.CanWrite)
                    {
                        packetProp.SetValue(trendObj, packet, null);
                    }
                    committed = true;
                    return true;
                }
                finally
                {
                    CommitMetaObject(objMgr, trendMeta, committed);
                }
            }
            catch (Exception ex)
            {
                warnings?.Add($"{label}: EnsureTrendRecordingObject failed: {(ex.InnerException ?? ex).Message}");
                return false;
            }
        }

        private static bool TryApplyRuntimeTraceConfig(
            object visuExt,
            object elem,
            string taskName,
            List<string> traceVars,
            List<string> warnings,
            string label,
            out string packetName)
        {
            packetName = null;
            if (elem == null) return false;
            try
            {
                var anyInstance = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                var getId = elem.GetType().GetMethod("get_id", Type.EmptyTypes);
                int elemId = getId != null ? Convert.ToInt32(getId.Invoke(elem, null)) : -1;
                var rawElem = visuExt != null && elemId >= 0 ? FindModifyableRawElement(visuExt, elemId) : null;
                if (rawElem == null)
                {
                    warnings?.Add($"{label}: could not find raw element (id={elemId}).");
                    return false;
                }

                var container = FindElementPacketContainer(rawElem, out object owningMember);
                if (container == null)
                {
                    warnings?.Add($"{label}: ITraceMgrPacketContainer (ElementPacketBundle) not found on RuntimeTrace element.");
                    return false;
                }

                var packetProp = container.GetType().GetProperty("Packet", anyInstance);
                object packet = packetProp?.GetValue(container, null);
                if (packet == null)
                {
                    var packetType = FindLoadedType("_3S.CoDeSys.VisualElem.Trace.Objects.TraceMgrPacket");
                    if (packetType == null)
                    {
                        warnings?.Add($"{label}: TraceMgrPacket type not loaded.");
                        return false;
                    }
                    packet = Activator.CreateInstance(packetType, true);
                }

                string resolvedTask = ResolveProjectTaskName(taskName);
                PopulateTracePacket(packet, resolvedTask, traceVars, warnings, label);
                try
                {
                    packetName = packet.GetType().GetProperty("PacketName", anyInstance)?.GetValue(packet, null)?.ToString();
                }
                catch { }

                if (packetProp != null && packetProp.CanWrite)
                {
                    packetProp.SetValue(container, packet, null);
                }
                if (owningMember != null)
                {
                    var valProp = owningMember.GetType().GetProperty("Value", anyInstance);
                    if (valProp != null && valProp.CanWrite)
                    {
                        try { valProp.SetValue(owningMember, container, null); } catch { }
                    }
                }
                return true;
            }
            catch (Exception ex)
            {
                warnings?.Add($"{label}: RuntimeTrace configuration failed: {(ex.InnerException ?? ex).Message}");
                return false;
            }
        }

        private static bool TryApplyTrendConfig(
            object visuExt,
            object elem,
            Guid owningVisuGuid,
            string taskName,
            List<string> traceVars,
            List<string> warnings,
            string label)
        {
            if (elem == null) return false;
            try
            {
                var objMgr = GetObjectMgr(out int projectHandle, out Guid appGuid);
                if (objMgr == null || appGuid == Guid.Empty)
                {
                    warnings?.Add($"{label}: ObjectMgr or active Application Guid unavailable.");
                    return false;
                }

                // 1. Ensure TrendRecordingManagerObject exists under Application
                var existingMgrs = FindProjectObjectsByTypeGuid(objMgr, projectHandle, TrendRecordingManagerTypeGuid);
                Guid mgrGuid = existingMgrs.Count > 0 ? existingMgrs[0] : Guid.Empty;
                if (mgrGuid == Guid.Empty)
                {
                    mgrGuid = CreateProjectObjectWithFactory(
                        objMgr,
                        projectHandle,
                        appGuid,
                        "_3S.CoDeSys.TrendRecordingObjects.TrendRecordingManagerObjectFactory",
                        "Trend Recording Manager",
                        out _,
                        warnings,
                        label);
                    if (mgrGuid == Guid.Empty) return false;
                }

                // 2. Locate or create the TrendRecordingObject referenced by this Trend element
                var anyInstance = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                var getId = elem.GetType().GetMethod("get_id", Type.EmptyTypes);
                int elemId = getId != null ? Convert.ToInt32(getId.Invoke(elem, null)) : -1;
                var rawElem = visuExt != null && elemId >= 0 ? FindModifyableRawElement(visuExt, elemId) : null;

                Guid trendRecGuid = Guid.Empty;
                object trendMember = null;
                object trendMemberVal = null;

                if (rawElem != null)
                {
                    var membersProp = rawElem.GetType().GetProperty("VisualElemMemberList", anyInstance);
                    var members = membersProp?.GetValue(rawElem, null) as System.Collections.IEnumerable;
                    if (members != null)
                    {
                        foreach (var m in members)
                        {
                            if (m == null) continue;
                            string mName = m.GetType().GetProperty("Name", anyInstance)?.GetValue(m, null)?.ToString() ?? string.Empty;
                            var val = m.GetType().GetProperty("Value", anyInstance)?.GetValue(m, null);
                            if (mName.IndexOf("TrendRecording", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                (val != null && val.GetType().Name.IndexOf("TrendRecording", StringComparison.OrdinalIgnoreCase) >= 0))
                            {
                                trendMember = m;
                                trendMemberVal = val;
                                if (val is Guid g && g != Guid.Empty)
                                {
                                    trendRecGuid = g;
                                    break;
                                }
                                if (val != null)
                                {
                                    var gProp = val.GetType().GetProperty("Guid", anyInstance)
                                                ?? val.GetType().GetProperty("ObjectGuid", anyInstance)
                                                ?? val.GetType().GetProperty("TrendRecordingGuid", anyInstance);
                                    if (gProp?.GetValue(val, null) is Guid pg && pg != Guid.Empty)
                                    {
                                        trendRecGuid = pg;
                                        break;
                                    }
                                }
                            }
                        }
                    }
                }

                // Fallback: look for existing TrendRecordingObject under manager
                if (trendRecGuid == Guid.Empty)
                {
                    var allTrendRecs = FindProjectObjectsByTypeGuid(objMgr, projectHandle, TrendRecordingTypeGuid);
                    if (allTrendRecs.Count > 0)
                    {
                        trendRecGuid = allTrendRecs[allTrendRecs.Count - 1];
                    }
                    else
                    {
                        string recName = $"TrendRecording_{Math.Max(1, elemId)}";
                        trendRecGuid = CreateProjectObjectWithFactory(
                            objMgr,
                            projectHandle,
                            mgrGuid,
                            "_3S.CoDeSys.TrendRecordingObjects.TrendRecordingObjectFactory",
                            recName,
                            out _,
                            warnings,
                            label);
                    }
                }

                if (trendRecGuid == Guid.Empty)
                {
                    warnings?.Add($"{label}: failed to find or create TrendRecordingObject.");
                    return false;
                }

                // 3. Configure TrendRecordingObject.Packet
                var trendObj = GetObjectFromMeta(objMgr, projectHandle, trendRecGuid, true);
                if (trendObj == null)
                {
                    warnings?.Add($"{label}: failed to open TrendRecordingObject for modification.");
                    return false;
                }

                var packetProp = trendObj.GetType().GetProperty("Packet", anyInstance);
                object packet = packetProp?.GetValue(trendObj, null);
                if (packet == null)
                {
                    var packetType = FindLoadedType("_3S.CoDeSys.VisualElem.Trace.Objects.TraceMgrPacket");
                    if (packetType == null)
                    {
                        warnings?.Add($"{label}: TraceMgrPacket type not loaded.");
                        return false;
                    }
                    packet = Activator.CreateInstance(packetType, true);
                }

                string resolvedTask = ResolveProjectTaskName(taskName);
                PopulateTracePacket(packet, resolvedTask, traceVars, warnings, label);
                if (packetProp != null && packetProp.CanWrite)
                {
                    packetProp.SetValue(trendObj, packet, null);
                }

                // 4. Link TrendRecordingObject Guid back to element member if applicable
                if (trendMember != null)
                {
                    try
                    {
                        var valProp = trendMember.GetType().GetProperty("Value", anyInstance);
                        if (trendMemberVal is Guid && valProp != null && valProp.CanWrite)
                        {
                            valProp.SetValue(trendMember, trendRecGuid, null);
                        }
                        else if (trendMemberVal != null)
                        {
                            var gProp = trendMemberVal.GetType().GetProperty("Guid", anyInstance)
                                        ?? trendMemberVal.GetType().GetProperty("ObjectGuid", anyInstance)
                                        ?? trendMemberVal.GetType().GetProperty("TrendRecordingGuid", anyInstance);
                            if (gProp != null && gProp.CanWrite)
                            {
                                gProp.SetValue(trendMemberVal, trendRecGuid, null);
                                if (valProp != null && valProp.CanWrite) valProp.SetValue(trendMember, trendMemberVal, null);
                            }
                            else
                            {
                                warnings?.Add($"{label}: TrendRecording member value type is '{trendMemberVal.GetType().Name}' (no writable Guid property).");
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        warnings?.Add($"{label}: TrendRecording link warning: {(ex.InnerException ?? ex).Message}");
                    }
                }
                else
                {
                    // Also check direct packet container as fallback (some Trend versions expose Packet directly)
                    var container = FindElementPacketContainer(rawElem, out object pktMember);
                    if (container != null)
                    {
                        var cp = container.GetType().GetProperty("Packet", anyInstance);
                        if (cp != null && cp.CanWrite) cp.SetValue(container, packet, null);
                        if (pktMember != null)
                        {
                            var vp = pktMember.GetType().GetProperty("Value", anyInstance);
                            if (vp != null && vp.CanWrite) { try { vp.SetValue(pktMember, container, null); } catch { } }
                        }
                    }
                }

                return true;
            }
            catch (Exception ex)
            {
                warnings?.Add($"{label}: Trend configuration failed: {(ex.InnerException ?? ex).Message}");
                return false;
            }
        }

        private static void SetObjPropIfExists(object target, string propName, object value)
        {
            if (target == null || string.IsNullOrEmpty(propName)) return;
            var p = target.GetType().GetProperty(propName, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (p != null && p.CanWrite)
            {
                p.SetValue(target, value, null);
            }
        }

        private static object AddAndWrapRawElement(object elemListObj, object rawElem)
        {
            if (elemListObj == null || rawElem == null) return null;

            var addElemMethod = elemListObj.GetType().GetMethods(
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .FirstOrDefault(m => m.Name == "AddElement" && m.GetParameters().Length == 2);
            if (addElemMethod == null) return null;

            var baseField = elemListObj.GetType().GetField("_base",
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var baseObj = baseField?.GetValue(elemListObj);
            var getMod = baseObj?.GetType().GetMethod("GetModifyable",
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var holder = getMod?.Invoke(baseObj, null);
            if (holder == null) return null;

            var addResult = addElemMethod.Invoke(elemListObj, new[] { holder, rawElem });
            if (addResult != null) return addResult;

            var wrapMethod = elemListObj.GetType().GetMethods(
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .FirstOrDefault(m => m.Name == "Wrap" && m.GetParameters().Length == 1);
            if (wrapMethod != null)
            {
                return wrapMethod.Invoke(elemListObj, new[] { rawElem });
            }
            return null;
        }

        private static object CreateRepositoryElement(object elemListObj, string repoTypeName, string instanceName, Guid owningVisuGuid, List<string> warnings)
        {
            if (elemListObj == null || string.IsNullOrWhiteSpace(repoTypeName)) return null;

            // Primary path: Universal GenericVisualElem + VisualElemInitDataWithRepository (supports all 57 controls on 3.5.20 & 3.5.22)
            try
            {
                var genericElemType = FindLoadedType("_3S.CoDeSys.VisualElem.GenericVisualElem");
                var initDataType = FindLoadedType("_3S.CoDeSys.VisualElem.VisualElemInitDataWithRepository");
                var initDataIfaceType = initDataType?.GetInterface("_3S.CoDeSys.VisualElem.IVisualElemInitData")
                                        ?? FindLoadedType("_3S.CoDeSys.VisualElem.IVisualElemInitData");
                if (genericElemType != null && initDataType != null && initDataIfaceType != null)
                {
                    var ctor = initDataType.GetConstructors(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)
                        .FirstOrDefault(c => c.GetParameters().Length == 5);
                    var initMethod = genericElemType.GetMethod("Init", new[] { initDataIfaceType });
                    if (ctor != null && initMethod != null)
                    {
                        var rawElem = Activator.CreateInstance(genericElemType);
                        var initData = ctor.Invoke(new object[] { repoTypeName, instanceName, owningVisuGuid, true, null });
                        initMethod.Invoke(rawElem, new[] { initData });
                        var wrapped = AddAndWrapRawElement(elemListObj, rawElem);
                        if (wrapped != null) return wrapped;
                    }
                }
            }
            catch (Exception ex)
            {
                warnings?.Add($"GenericVisualElem init '{repoTypeName}' failed: {(ex.InnerException ?? ex).Message}");
            }

            // Fallback path: VisualElemCreatorFactory (27 built-in mappings)
            try
            {
                var factoryType = FindLoadedType("_3S.CoDeSys.VisualElem.ElementCreation.VisualElemCreatorFactory");
                if (factoryType == null) return null;

                var createInst = factoryType.GetMethod("CreateInstance", new[] { typeof(string) });
                if (createInst == null) return null;

                object factoryInstance = createInst.IsStatic ? null : Activator.CreateInstance(factoryType, true);
                var creator = createInst.Invoke(factoryInstance, new object[] { repoTypeName });
                if (creator == null) return null;

                var createElem = creator.GetType().GetMethod("CreateVisualElement", new[] { typeof(string) });
                if (createElem == null) return null;

                var rawElem = createElem.Invoke(creator, new object[] { instanceName });
                if (rawElem == null) return null;

                return AddAndWrapRawElement(elemListObj, rawElem);
            }
            catch (Exception ex)
            {
                warnings?.Add($"Repository create '{repoTypeName}' failed: {(ex.InnerException ?? ex).Message}");
                return null;
            }
        }

        private static VisuCreateResult TryCreateVisualizationNative(
            string visuName,
            int width,
            int height,
            List<VisuControlSpec> controls,
            string parentPath,
            bool overwrite,
            out string fallbackReason)
        {
            fallbackReason = null;

            var visualElemEnumType = FindLoadedType("_3S.CoDeSys.ScriptDriverVisualization.VisualObject.VisualElementType");
            var containerType = FindLoadedType("_3S.CoDeSys.ScriptDriverVisualization.VisualObject.IScriptVisualObjectContainer");
            var visuObjType = FindLoadedType("_3S.CoDeSys.ScriptDriverVisualization.VisualObject.IScriptVisualObject");
            var eventEnumType = FindLoadedType("_3S.CoDeSys.ScriptDriverVisualization.VisualObject.InputActionEventType");
            var actionFactoryType = FindLoadedType("_3S.CoDeSys.ScriptDriverVisualization.VisualObject.ScriptInputActionFactory");

            if (visualElemEnumType == null || containerType == null || visuObjType == null)
            {
                fallbackReason = "ScriptDriverVisualization plugin types not loaded in AppDomain.";
                return null;
            }

            try
            {
                return CodesysContext.RunOnPrimaryThread(() =>
                {
                    var warnings = new List<string>();
                    var proj = CodesysContext.PrimaryProject;
                    if (proj == null) throw new InvalidOperationException("No active project open.");

                    object targetObj = string.IsNullOrWhiteSpace(parentPath)
                        ? (GetActiveApplicationObject(proj) ?? proj)
                        : (FindObjectByName(parentPath.Trim()) ?? EnsureFolderPath(parentPath.Trim()));

                    int conflictsResolved = 0;
                    object createdObj = null;
                    bool reusedExisting = false;
                    var parentTree = targetObj as IScriptTreeObject ?? GetExtension<IScriptTreeObject>(targetObj);
                    if (parentTree != null)
                    {
                        var existing = parentTree.find(visuName, false);
                        if (existing != null && existing.Count > 0)
                        {
                            if (!overwrite)
                            {
                                return new VisuCreateResult
                                {
                                    success = false,
                                    visuName = visuName,
                                    elementCount = 0,
                                    creationMode = "native_api",
                                    conflictsResolved = 0,
                                    message = $"Visualization '{visuName}' already exists and overwrite=false."
                                };
                            }
                            foreach (var exObj in existing)
                            {
                                var exVisuExt = GetExtensionByType(exObj, visuObjType);
                                if (exVisuExt != null && createdObj == null)
                                {
                                    createdObj = exObj;
                                    reusedExisting = true;
                                    conflictsResolved++;
                                }
                                else
                                {
                                    var so = exObj as IScriptObject ?? (exObj as IExtendedObject<IScriptObject>)?.BaseObject;
                                    so?.remove();
                                    conflictsResolved++;
                                }
                            }
                        }
                    }

                    if (createdObj == null)
                    {
                        var container = GetExtensionByType(targetObj, containerType);
                        if (container == null)
                        {
                            throw new InvalidOperationException($"Target container '{parentPath ?? "Application"}' does not expose IScriptVisualObjectContainer.");
                        }

                        var createMethod = container.GetType().GetMethod("create_visualobject", new[] { typeof(string) });
                        if (createMethod == null)
                        {
                            throw new InvalidOperationException("IScriptVisualObjectContainer.create_visualobject(string) not found.");
                        }

                        createdObj = createMethod.Invoke(container, new object[] { visuName });
                        if (createdObj == null)
                        {
                            throw new InvalidOperationException($"create_visualobject('{visuName}') returned null.");
                        }
                    }

                    var visuExt = GetExtensionByType(createdObj, visuObjType);
                    if (visuExt == null)
                    {
                        throw new InvalidOperationException($"Created visualization '{visuName}' does not expose IScriptVisualObject.");
                    }

                    var beginMod = visuExt.GetType().GetMethod("begin_modify",
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    var endMod = visuExt.GetType().GetMethod("end_modify",
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

                    object actionFactory = null;
                    if (actionFactoryType != null)
                    {
                        try { actionFactory = Activator.CreateInstance(actionFactoryType, true); }
                        catch (Exception ex) { warnings.Add($"ScriptInputActionFactory init failed: {(ex.InnerException ?? ex).Message}"); }
                    }

                    int addedCount = 0;
                    var list = controls ?? new List<VisuControlSpec>();
                    var pendingTrends = new List<PendingTrendConfig>();

                    // Pre-create project-level AlarmConfiguration outside begin_modify/end_modify
                    for (int i = 0; i < list.Count; i++)
                    {
                        var ctrl = list[i] ?? new VisuControlSpec();
                        var map = ResolveNativeVisuControl(ctrl.type);
                        string repoTypeName = map.RepositoryTypeName ?? string.Empty;
                        if (string.Equals(repoTypeName, "VisuFbElemAlarmBanner", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(repoTypeName, "VisuFbElemAlarmTable", StringComparison.OrdinalIgnoreCase))
                        {
                            string alarmExpr = !string.IsNullOrWhiteSpace(ctrl.alarmExpression) ? ctrl.alarmExpression : ctrl.variable;
                            EnsureAlarmConfiguration(alarmExpr, ctrl.alarmMessage, warnings, $"ctrl[{i}:{map.NormalizedType}].alarm");
                        }
                    }

                    Guid owningVisuGuid = Guid.Empty;
                    if (beginMod != null) beginMod.Invoke(visuExt, null);
                    try
                    {
                        var elemListProp = visuExt.GetType().GetProperty("visual_element_list");
                        var elemListObj = elemListProp?.GetValue(visuExt, null);
                        if (elemListObj == null)
                            throw new InvalidOperationException("IScriptVisualObject.visual_element_list is null.");

                        if (reusedExisting)
                        {
                            var lenMethod = elemListObj.GetType().GetMethod("__len__",
                                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                            var removeAtMethod = elemListObj.GetType().GetMethod("remove_at", new[] { typeof(int) });
                            if (lenMethod != null && removeAtMethod != null)
                            {
                                int safety = 0;
                                while (safety++ < 2000 && Convert.ToInt32(lenMethod.Invoke(elemListObj, null)) > 0)
                                {
                                    removeAtMethod.Invoke(elemListObj, new object[] { 0 });
                                }
                            }
                        }

                        var addByEnum = elemListObj.GetType().GetMethod("add_element", new[] { visualElemEnumType });
                        var createdScriptObj = createdObj as IScriptObject ?? (createdObj as IExtendedObject<IScriptObject>)?.BaseObject;
                        owningVisuGuid = createdScriptObj != null ? createdScriptObj.guid : Guid.Empty;

                        for (int i = 0; i < list.Count; i++)
                        {
                            var ctrl = list[i] ?? new VisuControlSpec();
                            var map = ResolveNativeVisuControl(ctrl.type);
                            string label = $"ctrl[{i}:{map.NormalizedType}]";
                            var elem = AddVisuControlElement(
                                visuExt,
                                elemListObj,
                                addByEnum,
                                visualElemEnumType,
                                owningVisuGuid,
                                ctrl,
                                $"McpElem_{i + 1}",
                                actionFactory,
                                eventEnumType,
                                warnings,
                                label);
                            if (elem != null)
                            {
                                addedCount++;
                                if (string.Equals(map.RepositoryTypeName, "VisuFbElemTrend", StringComparison.OrdinalIgnoreCase))
                                {
                                    var getId = elem.GetType().GetMethod("get_id", Type.EmptyTypes);
                                    int elemId = getId != null ? Convert.ToInt32(getId.Invoke(elem, null)) : -1;
                                    string pktName = null;
                                    var rawElem = elemId >= 0 ? FindModifyableRawElement(visuExt, elemId) : null;
                                    var ctn = FindElementPacketContainer(rawElem, out _);
                                    if (ctn != null)
                                    {
                                        var anyI = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                                        var pkt = ctn.GetType().GetProperty("Packet", anyI)?.GetValue(ctn, null);
                                        pktName = pkt?.GetType().GetProperty("PacketName", anyI)?.GetValue(pkt, null)?.ToString();
                                    }
                                    if (!string.IsNullOrWhiteSpace(pktName))
                                    {
                                        pendingTrends.Add(new PendingTrendConfig
                                        {
                                            ElementId = elemId,
                                            PacketName = pktName,
                                            TaskName = ctrl.taskName,
                                            TraceVariables = NormalizeTraceVariableList(ctrl.traceVariables, ctrl.variable),
                                            Label = $"{label}.trend"
                                        });
                                    }
                                }
                            }
                        }
                    }
                    finally
                    {
                        if (endMod != null) endMod.Invoke(visuExt, null);
                    }

                    // Ensure matching TrendRecordingObject exists and is configured outside begin_modify/end_modify
                    foreach (var pt in pendingTrends)
                    {
                        EnsureTrendRecordingObject(pt.PacketName, pt.TaskName, pt.TraceVariables, warnings, pt.Label);
                    }

                    return new VisuCreateResult
                    {
                        success = true,
                        visuName = visuName,
                        elementCount = addedCount,
                        creationMode = "native_api",
                        importResult = "native_ok",
                        conflictsResolved = conflictsResolved,
                        warnings = warnings,
                        message = $"Created native Visualization '{visuName}' with {addedCount} control(s)" +
                                  (warnings.Count > 0 ? $" ({warnings.Count} warning(s))." : ".")
                    };
                });
            }
            catch (Exception ex)
            {
                fallbackReason = (ex.InnerException ?? ex).Message;
                return null;
            }
        }

        public static VisuCreateResult CreateVisualization(
            string visuName,
            int width = 800,
            int height = 600,
            List<VisuControlSpec> controls = null,
            string parentPath = null,
            bool overwrite = true)
        {
            if (string.IsNullOrWhiteSpace(visuName))
                throw new ArgumentException("Parameter 'visu_name' is required.");

            string cleanName = visuName.Trim();
            string fallbackReason;
            var nativeRes = TryCreateVisualizationNative(cleanName, width, height, controls, parentPath, overwrite, out fallbackReason);
            if (nativeRes != null)
            {
                return nativeRes;
            }

            string xml = BuildNativeVisuXml(cleanName, width, height, controls);
            string tempDir = Path.Combine(Path.GetTempPath(), "codesys_visu_created");
            if (!Directory.Exists(tempDir)) Directory.CreateDirectory(tempDir);
            string tempPath = Path.Combine(tempDir, $"{cleanName}_{DateTime.UtcNow:yyyyMMdd_HHmmss_fff}.export");
            File.WriteAllText(tempPath, xml, new UTF8Encoding(false));

            var imp = ImportVisuXml(tempPath, parentPath, overwrite);
            var warnings = new List<string>();
            if (!string.IsNullOrEmpty(fallbackReason))
                warnings.Add($"Native API unavailable, used XML fallback: {fallbackReason}");

            bool noChanges = string.Equals(imp.importResult, "no_changes", StringComparison.OrdinalIgnoreCase);
            var hints = McpFeedbackHelper.BuildVisuCreateHints(cleanName, fallbackReason, imp.importResult);
            bool effectiveSuccess = imp.success && !noChanges;

            string msg;
            if (noChanges)
                msg = $"Visualization '{cleanName}' was NOT modified (XML fallback returned no_changes).";
            else if (imp.success)
                msg = $"Created Visualization '{cleanName}' with {(controls != null ? controls.Count : 0)} control(s) via XML fallback ({imp.importResult}).";
            else
                msg = imp.message;

            return new VisuCreateResult
            {
                success = effectiveSuccess,
                visuName = cleanName,
                elementCount = controls != null ? controls.Count : 0,
                creationMode = "xml_fallback",
                importResult = imp.importResult,
                conflictsResolved = imp.conflictsResolved,
                xmlPath = tempPath,
                warnings = warnings,
                hints = hints,
                message = msg
            };
        }

        public static VisuEditResult EditVisualization(string visuName, List<VisuElementPatch> operations = null)
        {
            if (string.IsNullOrWhiteSpace(visuName))
                throw new ArgumentException("Parameter 'visu_name' is required.");

            string cleanName = visuName.Trim();
            var ops = operations ?? new List<VisuElementPatch>();

            // Pure validation before touching IDE
            for (int i = 0; i < ops.Count; i++)
            {
                var p = ops[i];
                if (p == null)
                    throw new ArgumentException($"operations[{i}] is null.");
                string op = (p.op ?? string.Empty).Trim().ToLowerInvariant();
                if (op != "add" && op != "update" && op != "delete")
                    throw new ArgumentException($"operations[{i}]: invalid op '{p.op}'. Supported: 'add', 'update', 'delete'.");
                if ((op == "update" || op == "delete") && !p.id.HasValue && string.IsNullOrWhiteSpace(p.name) && !p.index.HasValue)
                    throw new ArgumentException($"operations[{i}] ('{op}'): requires at least one selector ('id', 'name', or 'index').");
            }

            if (!CodesysContext.HasSystem)
            {
                return new VisuEditResult
                {
                    success = false,
                    visuName = cleanName,
                    message = "CODESYS IDE context is not available (offline)."
                };
            }

            var visualElemEnumType = FindLoadedType("_3S.CoDeSys.ScriptDriverVisualization.VisualObject.VisualElementType");
            var visuObjType = FindLoadedType("_3S.CoDeSys.ScriptDriverVisualization.VisualObject.IScriptVisualObject");
            var eventEnumType = FindLoadedType("_3S.CoDeSys.ScriptDriverVisualization.VisualObject.InputActionEventType");
            var actionFactoryType = FindLoadedType("_3S.CoDeSys.ScriptDriverVisualization.VisualObject.ScriptInputActionFactory");

            if (visualElemEnumType == null || visuObjType == null)
            {
                return new VisuEditResult
                {
                    success = false,
                    visuName = cleanName,
                    message = "ScriptDriverVisualization plugin types not loaded in AppDomain (no XML fallback for incremental editing)."
                };
            }

            return CodesysContext.RunOnPrimaryThread(() =>
            {
                var warnings = new List<string>();
                var proj = CodesysContext.PrimaryProject;
                if (proj == null)
                    throw new InvalidOperationException("No active project open.");

                var foundObj = FindObjectByName(cleanName);
                if (foundObj == null)
                {
                    return new VisuEditResult
                    {
                        success = false,
                        visuName = cleanName,
                        message = $"Visualization '{cleanName}' not found. Use create_visualization to create a new Visualization."
                    };
                }

                var visuExt = GetExtensionByType(foundObj, visuObjType);
                if (visuExt == null)
                {
                    return new VisuEditResult
                    {
                        success = false,
                        visuName = cleanName,
                        message = $"Object '{cleanName}' does not expose IScriptVisualObject."
                    };
                }

                var elemListProp = visuExt.GetType().GetProperty("visual_element_list");
                var elemListObj = elemListProp?.GetValue(visuExt, null);
                if (elemListObj == null)
                    throw new InvalidOperationException("IScriptVisualObject.visual_element_list is null.");

                var beforeList = ReadAllVisuElements(elemListObj);

                if (ops.Count == 0)
                {
                    return new VisuEditResult
                    {
                        success = true,
                        visuName = cleanName,
                        elementsBefore = beforeList.Count,
                        elementsAfter = beforeList.Count,
                        elements = beforeList,
                        message = $"Read-only inventory of Visualization '{cleanName}': {beforeList.Count} element(s)."
                    };
                }

                // Fail-fast pre-validation: resolve every update/delete selector before any mutation
                var resolvedTargets = new Dictionary<int, VisuElementInfo>();
                var deletedIds = new HashSet<int>();
                for (int i = 0; i < ops.Count; i++)
                {
                    var p = ops[i];
                    string op = p.op.Trim().ToLowerInvariant();
                    if (op == "add") continue;

                    string selErr;
                    var target = ResolveVisuElementSelector(beforeList, p, out selErr);
                    if (target == null)
                    {
                        return new VisuEditResult
                        {
                            success = false,
                            visuName = cleanName,
                            elementsBefore = beforeList.Count,
                            elementsAfter = beforeList.Count,
                            elements = beforeList,
                            message = $"Aborted before modification — operations[{i}] ('{op}'): {selErr}"
                        };
                    }
                    if (deletedIds.Contains(target.id))
                    {
                        return new VisuEditResult
                        {
                            success = false,
                            visuName = cleanName,
                            elementsBefore = beforeList.Count,
                            elementsAfter = beforeList.Count,
                            elements = beforeList,
                            message = $"Aborted before modification — operations[{i}] ('{op}'): element id={target.id} was already targeted for deletion."
                        };
                    }
                    resolvedTargets[i] = target;
                    if (op == "delete") deletedIds.Add(target.id);
                }

                var beginMod = visuExt.GetType().GetMethod("begin_modify",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var endMod = visuExt.GetType().GetMethod("end_modify",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

                object actionFactory = null;
                if (actionFactoryType != null)
                {
                    try { actionFactory = Activator.CreateInstance(actionFactoryType, true); }
                    catch (Exception ex) { warnings.Add($"ScriptInputActionFactory init failed: {(ex.InnerException ?? ex).Message}"); }
                }

                var foundScriptObj = foundObj as IScriptObject ?? (foundObj as IExtendedObject<IScriptObject>)?.BaseObject;
                Guid owningVisuGuid = foundScriptObj != null ? foundScriptObj.guid : Guid.Empty;
                int nextIdx = NextMcpElemIndex(beforeList.Select(e => e.name));
                int added = 0, updated = 0, deleted = 0;
                var pendingTrends = new List<PendingTrendConfig>();

                // Pre-create project-level AlarmConfiguration outside begin_modify/end_modify
                for (int i = 0; i < ops.Count; i++)
                {
                    var p = ops[i];
                    if (p == null) continue;
                    string op = (p.op ?? string.Empty).Trim().ToLowerInvariant();
                    if (op == "add")
                    {
                        var map = ResolveNativeVisuControl(p.type ?? "label");
                        string repoTypeName = map.RepositoryTypeName ?? string.Empty;
                        if (string.Equals(repoTypeName, "VisuFbElemAlarmBanner", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(repoTypeName, "VisuFbElemAlarmTable", StringComparison.OrdinalIgnoreCase))
                        {
                            string alarmExpr = !string.IsNullOrWhiteSpace(p.alarmExpression) ? p.alarmExpression : p.variable;
                            EnsureAlarmConfiguration(alarmExpr, p.alarmMessage, warnings, $"ops[{i}:add].alarm");
                        }
                    }
                    else if (op == "update" && resolvedTargets.ContainsKey(i))
                    {
                        string targetType = resolvedTargets[i].type ?? string.Empty;
                        if (targetType.IndexOf("AlarmBanner", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            targetType.IndexOf("AlarmTable", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            !string.IsNullOrWhiteSpace(p.alarmExpression))
                        {
                            string alarmExpr = !string.IsNullOrWhiteSpace(p.alarmExpression) ? p.alarmExpression : p.variable;
                            EnsureAlarmConfiguration(alarmExpr, p.alarmMessage, warnings, $"ops[{i}:update].alarm");
                        }
                    }
                }

                if (beginMod != null) beginMod.Invoke(visuExt, null);
                try
                {
                    var addByEnum = elemListObj.GetType().GetMethod("add_element", new[] { visualElemEnumType });
                    var removeById = elemListObj.GetType().GetMethod("remove_id", new[] { typeof(int) });

                    for (int i = 0; i < ops.Count; i++)
                    {
                        var p = ops[i];
                        string op = p.op.Trim().ToLowerInvariant();
                        string label = $"ops[{i}:{op}]";

                        if (op == "delete")
                        {
                            var target = resolvedTargets[i];
                            if (removeById == null)
                                throw new InvalidOperationException("IScriptVisualElementList.remove_id(int) not found.");
                            removeById.Invoke(elemListObj, new object[] { target.id });
                            deleted++;
                        }
                        else if (op == "update")
                        {
                            var target = resolvedTargets[i];
                            var elem = FindScriptVisualElementById(elemListObj, target.id);
                            if (elem == null)
                            {
                                warnings.Add($"{label}: element id={target.id} no longer found during update.");
                                continue;
                            }

                            if ((p.points != null && p.points.Count >= 2) ||
                                (IsNonRectangularElement(elem) && (p.x.HasValue || p.y.HasValue || p.width.HasValue || p.height.HasValue)))
                            {
                                TryApplyVertexGeometry(visuExt, elem, p.points, p.x, p.y, p.width, p.height, true, warnings, label);
                            }
                            else
                            {
                                if (p.x.HasValue) TrySetVisuProperty(elem, new[] { "Position.X" }, p.x.Value, warnings, label);
                                if (p.y.HasValue) TrySetVisuProperty(elem, new[] { "Position.Y" }, p.y.Value, warnings, label);
                                if (p.width.HasValue) TrySetVisuProperty(elem, new[] { "Position.Width" }, p.width.Value, warnings, label);
                                if (p.height.HasValue) TrySetVisuProperty(elem, new[] { "Position.Height" }, p.height.Value, warnings, label);
                            }

                            if (p.text != null)
                            {
                                TrySetVisuProperty(elem, new[] { "Texts.Text", "Text properties.Text", "Text" }, p.text, warnings, label);
                            }

                            if (p.fontSize.HasValue && p.fontSize.Value > 0)
                            {
                                TrySetVisuProperty(elem, new[] { "Font variables.Font size", "Text properties.Font size" }, p.fontSize.Value, null, null);
                            }

                            if (p.variable != null)
                            {
                                var map = ResolveNativeVisuControl(target.type);
                                if (map.UsesValueVariable)
                                {
                                    TrySetVisuProperty(elem, new[] { "Variable", "Value" }, p.variable, warnings, label);
                                }
                                else
                                {
                                    TrySetVisuProperty(elem, new[] { "Text variables.Text variable", "TextVariable" }, p.variable, warnings, label);
                                }
                            }

                            if (p.frameReferences != null)
                            {
                                TrySetFrameReferences(visuExt, elem, p.frameReferences, warnings, label);
                            }

                            if (p.action != null || p.stCode != null || p.targetVisu != null)
                            {
                                string effAction = (p.action ?? string.Empty).Trim().ToLowerInvariant();
                                if (string.IsNullOrEmpty(effAction) && !string.IsNullOrWhiteSpace(p.stCode))
                                {
                                    effAction = "st_code";
                                }
                                if (TryClearInputActions(visuExt, target.id, warnings, label) && effAction != "none")
                                {
                                    ApplyVisuInputAction(
                                        elem, effAction, p.variable, p.stCode,
                                        p.targetVisu, p.dialogResult, p.dialogModal, p.dialogCentered,
                                        actionFactory, eventEnumType, warnings, label);
                                }
                            }

                            if (!string.IsNullOrWhiteSpace(p.toggleColorVariable))
                            {
                                TrySetVisuProperty(elem, new[] { "Color variables.Toggle color" }, p.toggleColorVariable.Trim(), warnings, $"{label}.toggle_color_variable");
                            }
                            if (!string.IsNullOrWhiteSpace(p.fillColor))
                            {
                                ApplyVisuColorProperty(elem, "Normal state.Fill color", p.fillColor, warnings, $"{label}.fill_color");
                            }
                            if (!string.IsNullOrWhiteSpace(p.frameColor))
                            {
                                ApplyVisuColorProperty(elem, "Normal state.Frame color", p.frameColor, warnings, $"{label}.frame_color");
                            }
                            if (!string.IsNullOrWhiteSpace(p.alarmFillColor))
                            {
                                ApplyVisuColorProperty(elem, "Alarm state.Fill color", p.alarmFillColor, warnings, $"{label}.alarm_fill_color");
                            }
                            if (!string.IsNullOrWhiteSpace(p.alarmFrameColor))
                            {
                                ApplyVisuColorProperty(elem, "Alarm state.Frame color", p.alarmFrameColor, warnings, $"{label}.alarm_frame_color");
                            }

                            if (!string.IsNullOrWhiteSpace(p.dataArray))
                            {
                                TryApplyDataArrayConfig(visuExt, elem, owningVisuGuid, p.dataArray, warnings, $"{label}.data_array");
                            }

                            if ((p.curves != null && p.curves.Count > 0) ||
                                (!string.IsNullOrWhiteSpace(p.xVariable) && !string.IsNullOrWhiteSpace(p.yVariable)))
                            {
                                TryApplyXyChartConfig(visuExt, elem, p.xVariable, p.yVariable, p.curves, warnings, $"{label}.xy_chart");
                            }

                            string targetType = target.type ?? string.Empty;
                            if (targetType.IndexOf("RuntimeTrace", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                targetType.IndexOf("Trend", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                var traceVars = NormalizeTraceVariableList(p.traceVariables, p.variable);
                                if (!string.IsNullOrWhiteSpace(p.taskName) || traceVars.Count > 0)
                                {
                                    string cfgLabel = targetType.IndexOf("Trend", StringComparison.OrdinalIgnoreCase) >= 0
                                        ? $"{label}.trend"
                                        : $"{label}.runtime_trace";
                                    TryApplyRuntimeTraceConfig(visuExt, elem, p.taskName, traceVars, warnings, cfgLabel, out string outPktName);
                                    if (targetType.IndexOf("Trend", StringComparison.OrdinalIgnoreCase) >= 0 && !string.IsNullOrWhiteSpace(outPktName))
                                    {
                                        pendingTrends.Add(new PendingTrendConfig
                                        {
                                            ElementId = target.id,
                                            PacketName = outPktName,
                                            TaskName = p.taskName,
                                            TraceVariables = traceVars,
                                            Label = cfgLabel
                                        });
                                    }
                                }
                            }

                            if (p.properties != null)
                            {
                                foreach (var kv in p.properties)
                                {
                                    TrySetVisuProperty(elem, new[] { kv.Key }, kv.Value, warnings, $"{label}.{kv.Key}");
                                }
                            }

                            updated++;
                        }
                        else if (op == "add")
                        {
                            var spec = new VisuControlSpec
                            {
                                type = !string.IsNullOrWhiteSpace(p.type) ? p.type : "label",
                                text = p.text ?? string.Empty,
                                variable = p.variable ?? string.Empty,
                                dataArray = p.dataArray ?? string.Empty,
                                xVariable = p.xVariable ?? string.Empty,
                                yVariable = p.yVariable ?? string.Empty,
                                curves = p.curves,
                                taskName = p.taskName ?? string.Empty,
                                traceVariables = p.traceVariables,
                                alarmExpression = p.alarmExpression ?? string.Empty,
                                alarmMessage = p.alarmMessage ?? string.Empty,
                                action = p.action ?? string.Empty,
                                stCode = p.stCode ?? string.Empty,
                                targetVisu = p.targetVisu ?? string.Empty,
                                dialogResult = p.dialogResult ?? string.Empty,
                                dialogModal = p.dialogModal,
                                dialogCentered = p.dialogCentered,
                                frameReferences = p.frameReferences,
                                toggleColorVariable = p.toggleColorVariable ?? string.Empty,
                                fillColor = p.fillColor ?? string.Empty,
                                frameColor = p.frameColor ?? string.Empty,
                                alarmFillColor = p.alarmFillColor ?? string.Empty,
                                alarmFrameColor = p.alarmFrameColor ?? string.Empty,
                                properties = p.properties,
                                x = p.x ?? 20,
                                y = p.y ?? 20,
                                width = p.width ?? 180,
                                height = p.height ?? 40,
                                points = p.points,
                                fontSize = p.fontSize ?? 12
                            };
                            var elem = AddVisuControlElement(
                                visuExt,
                                elemListObj,
                                addByEnum,
                                visualElemEnumType,
                                owningVisuGuid,
                                spec,
                                $"McpElem_{nextIdx++}",
                                actionFactory,
                                eventEnumType,
                                warnings,
                                label);
                            if (elem != null)
                            {
                                added++;
                            }
                        }
                    }
                }
                finally
                {
                    if (endMod != null) endMod.Invoke(visuExt, null);
                }

                    // Ensure matching TrendRecordingObject exists and is configured outside begin_modify/end_modify
                    foreach (var pt in pendingTrends)
                    {
                        EnsureTrendRecordingObject(pt.PacketName, pt.TaskName, pt.TraceVariables, warnings, pt.Label);
                    }

                var afterList = ReadAllVisuElements(elemListObj);
                return new VisuEditResult
                {
                    success = true,
                    visuName = cleanName,
                    elementsBefore = beforeList.Count,
                    elementsAfter = afterList.Count,
                    added = added,
                    updated = updated,
                    deleted = deleted,
                    elements = afterList,
                    warnings = warnings,
                    message = $"Edited Visualization '{cleanName}': +{added} ~{updated} -{deleted} (elements {beforeList.Count} -> {afterList.Count})" +
                              (warnings.Count > 0 ? $" ({warnings.Count} warning(s))." : ".")
                };
            });
        }
    }
}
