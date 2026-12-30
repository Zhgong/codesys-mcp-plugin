using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace CodesysMcp
{
    public class VisuReservedZone
    {
        public string name { get; set; } = string.Empty;
        public int x { get; set; }
        public int y { get; set; }
        public int width { get; set; }
        public int height { get; set; }
    }

    public class VisuLayoutRect
    {
        public int x { get; set; }
        public int y { get; set; }
        public int width { get; set; }
        public int height { get; set; }
    }

    public class VisuLayoutIssue
    {
        public string kind { get; set; } = string.Empty; // "out_of_bounds" | "overlap" | "reserved_zone"
        public string severity { get; set; } = "warning";
        public string element { get; set; } = string.Empty;
        public string otherElement { get; set; }
        public VisuLayoutRect bounds { get; set; }
        public VisuLayoutRect intersection { get; set; }
        public int overlapArea { get; set; }
        public string message { get; set; } = string.Empty;
    }

    public class VisuLayoutLintOptions
    {
        public bool enabled { get; set; }
        public int? canvasWidth { get; set; }
        public int? canvasHeight { get; set; }
        public List<VisuReservedZone> reservedZones { get; set; } = new List<VisuReservedZone>();
        public bool includeDemoWatermarkZone { get; set; }
    }

    public class VisuLayoutLintReport
    {
        public int canvasWidth { get; set; }
        public int canvasHeight { get; set; }
        public int checkedElements { get; set; }
        public int totalIssues { get; set; }
        public int outOfBoundsCount { get; set; }
        public int overlapCount { get; set; }
        public int reservedZoneCount { get; set; }
        public bool clean { get; set; }
        public List<VisuLayoutIssue> outOfBounds { get; set; } = new List<VisuLayoutIssue>();
        public List<VisuLayoutIssue> overlaps { get; set; } = new List<VisuLayoutIssue>();
        public List<VisuLayoutIssue> reservedZoneCollisions { get; set; } = new List<VisuLayoutIssue>();
        public List<VisuReservedZone> reservedZonesChecked { get; set; } = new List<VisuReservedZone>();
    }

    public static partial class CodesysOperations
    {
        public const int DefaultVisuLintCanvasWidth = 1024;
        public const int DefaultVisuLintCanvasHeight = 680;
        public const string DemoWatermarkZoneName = "softplc_demo_watermark";

        private static string FormatLintElementLabel(VisuElementInfo elem)
        {
            if (elem == null) return "unknown";
            string namePart = !string.IsNullOrWhiteSpace(elem.name)
                ? elem.name.Trim()
                : (elem.id > 0 ? $"id={elem.id}" : $"#{elem.index}");
            return !string.IsNullOrWhiteSpace(elem.type)
                ? $"{namePart} ({elem.type.Trim()})"
                : namePart;
        }

        internal static bool TryComputeElementRect(VisuElementInfo elem, out VisuLayoutRect rect)
        {
            rect = null;
            if (elem == null) return false;

            if (elem.points != null && elem.points.Count >= 2)
            {
                int minX = int.MaxValue, minY = int.MaxValue;
                int maxX = int.MinValue, maxY = int.MinValue;
                int validPts = 0;
                foreach (var p in elem.points)
                {
                    if (p == null || p.Length < 2) continue;
                    if (p[0] < minX) minX = p[0];
                    if (p[1] < minY) minY = p[1];
                    if (p[0] > maxX) maxX = p[0];
                    if (p[1] > maxY) maxY = p[1];
                    validPts++;
                }
                if (validPts >= 2)
                {
                    rect = new VisuLayoutRect
                    {
                        x = minX,
                        y = minY,
                        width = maxX - minX,
                        height = maxY - minY
                    };
                    return true;
                }
            }

            if (elem.x.HasValue && elem.y.HasValue && elem.width.HasValue && elem.height.HasValue)
            {
                rect = new VisuLayoutRect
                {
                    x = elem.x.Value,
                    y = elem.y.Value,
                    width = elem.width.Value,
                    height = elem.height.Value
                };
                return true;
            }

            return false;
        }

        private static bool TryComputeIntersection(VisuLayoutRect a, VisuLayoutRect b, out VisuLayoutRect intersection, out int area)
        {
            intersection = null;
            area = 0;
            if (a == null || b == null) return false;

            int left = Math.Max(a.x, b.x);
            int top = Math.Max(a.y, b.y);
            int right = Math.Min(a.x + a.width, b.x + b.width);
            int bottom = Math.Min(a.y + a.height, b.y + b.height);

            int w = right - left;
            int h = bottom - top;
            if (w <= 0 || h <= 0) return false;

            intersection = new VisuLayoutRect { x = left, y = top, width = w, height = h };
            area = w * h;
            return true;
        }

        public static bool IsContainerOrBackgroundType(string typeName)
        {
            if (string.IsNullOrWhiteSpace(typeName)) return false;
            string t = typeName.Trim().ToLowerInvariant();
            switch (t)
            {
                case "rectangle":
                case "rounded_rectangle":
                case "roundedrectangle":
                case "ellipse":
                case "groupbox":
                case "group_box":
                case "frame":
                case "visufbelemframe":
                case "visufbframe":
                case "line":
                case "polyline":
                case "polygon":
                case "bezier":
                case "visufbelemsimple":
                    return true;
                default:
                    return t.Contains("groupbox") || t.Contains("frame");
            }
        }

        private static bool IsIntentionalContainment(
            VisuElementInfo container,
            VisuLayoutRect containerRect,
            VisuElementInfo inner,
            VisuLayoutRect innerRect,
            int intersectionArea)
        {
            if (!IsContainerOrBackgroundType(container.type)) return false;
            double innerArea = (double)innerRect.width * innerRect.height;
            double containerArea = (double)containerRect.width * containerRect.height;
            if (innerArea <= 0 || containerArea <= 0) return false;

            double containmentRatio = intersectionArea / innerArea;
            if (containmentRatio < 0.85) return false;

            bool emptyText = string.IsNullOrWhiteSpace(container.text);
            return emptyText || containerArea >= 2.0 * innerArea;
        }

        public static List<VisuElementInfo> ConvertControlsToElementInfos(IList<VisuControlSpec> controls)
        {
            var result = new List<VisuElementInfo>();
            if (controls == null) return result;

            for (int i = 0; i < controls.Count; i++)
            {
                var c = controls[i];
                if (c == null) continue;
                result.Add(new VisuElementInfo
                {
                    index = i,
                    id = i + 1,
                    name = $"Control_{i + 1}",
                    type = c.type ?? string.Empty,
                    x = c.x,
                    y = c.y,
                    width = c.width,
                    height = c.height,
                    points = c.points,
                    text = c.text ?? string.Empty
                });
            }
            return result;
        }

        public static VisuLayoutLintReport LintVisuLayout(IList<VisuElementInfo> elements, VisuLayoutLintOptions options = null)
        {
            var opts = options ?? new VisuLayoutLintOptions { enabled = true };
            int canvasW = (opts.canvasWidth.HasValue && opts.canvasWidth.Value > 0)
                ? opts.canvasWidth.Value
                : DefaultVisuLintCanvasWidth;
            int canvasH = (opts.canvasHeight.HasValue && opts.canvasHeight.Value > 0)
                ? opts.canvasHeight.Value
                : DefaultVisuLintCanvasHeight;

            var report = new VisuLayoutLintReport
            {
                canvasWidth = canvasW,
                canvasHeight = canvasH
            };

            // Build effective reserved zones list
            var zones = new List<VisuReservedZone>();
            if (opts.reservedZones != null)
            {
                foreach (var z in opts.reservedZones)
                {
                    if (z == null || z.width <= 0 || z.height <= 0) continue;
                    zones.Add(new VisuReservedZone
                    {
                        name = string.IsNullOrWhiteSpace(z.name) ? "reserved_zone" : z.name.Trim(),
                        x = z.x,
                        y = z.y,
                        width = z.width,
                        height = z.height
                    });
                }
            }
            if (opts.includeDemoWatermarkZone &&
                !zones.Any(z => string.Equals(z.name, DemoWatermarkZoneName, StringComparison.OrdinalIgnoreCase)))
            {
                zones.Add(new VisuReservedZone
                {
                    name = DemoWatermarkZoneName,
                    x = Math.Max(0, canvasW - 220),
                    y = 0,
                    width = 220,
                    height = 48
                });
            }
            report.reservedZonesChecked = zones;

            var rectEntries = new List<KeyValuePair<VisuElementInfo, VisuLayoutRect>>();
            if (elements != null)
            {
                foreach (var elem in elements)
                {
                    if (TryComputeElementRect(elem, out var rect))
                    {
                        rectEntries.Add(new KeyValuePair<VisuElementInfo, VisuLayoutRect>(elem, rect));
                    }
                }
            }
            report.checkedElements = rectEntries.Count;

            // 1. Out-of-bounds check
            foreach (var entry in rectEntries)
            {
                var elem = entry.Key;
                var r = entry.Value;
                var overflows = new List<string>();
                if (r.x < 0) overflows.Add($"left by {-r.x}px");
                if (r.y < 0) overflows.Add($"top by {-r.y}px");
                if (r.x + r.width > canvasW) overflows.Add($"right by {r.x + r.width - canvasW}px");
                if (r.y + r.height > canvasH) overflows.Add($"bottom by {r.y + r.height - canvasH}px");

                if (overflows.Count > 0)
                {
                    string label = FormatLintElementLabel(elem);
                    report.outOfBounds.Add(new VisuLayoutIssue
                    {
                        kind = "out_of_bounds",
                        severity = "warning",
                        element = label,
                        bounds = r,
                        message = $"Element '{label}' ({r.x},{r.y},{r.width}x{r.height}) exceeds {canvasW}x{canvasH} canvas ({string.Join(", ", overflows)})."
                    });
                }
            }

            // 2. Overlap check (excluding intentional containers/backgrounds and zero-area lines)
            for (int i = 0; i < rectEntries.Count; i++)
            {
                var elemA = rectEntries[i].Key;
                var rectA = rectEntries[i].Value;
                if (rectA.width <= 0 || rectA.height <= 0) continue;

                for (int j = i + 1; j < rectEntries.Count; j++)
                {
                    var elemB = rectEntries[j].Key;
                    var rectB = rectEntries[j].Value;
                    if (rectB.width <= 0 || rectB.height <= 0) continue;

                    if (!TryComputeIntersection(rectA, rectB, out var inter, out int interArea))
                        continue;

                    if (IsIntentionalContainment(elemA, rectA, elemB, rectB, interArea) ||
                        IsIntentionalContainment(elemB, rectB, elemA, rectA, interArea))
                    {
                        continue;
                    }

                    string labelA = FormatLintElementLabel(elemA);
                    string labelB = FormatLintElementLabel(elemB);
                    report.overlaps.Add(new VisuLayoutIssue
                    {
                        kind = "overlap",
                        severity = "warning",
                        element = labelA,
                        otherElement = labelB,
                        bounds = rectA,
                        intersection = inter,
                        overlapArea = interArea,
                        message = $"Elements '{labelA}' and '{labelB}' overlap at ({inter.x},{inter.y},{inter.width}x{inter.height}, area={interArea}px^2)."
                    });
                }
            }

            // 3. Reserved zone collision check (skip full-canvas background shapes >= 50% canvas area)
            double canvasArea = (double)canvasW * canvasH;
            foreach (var entry in rectEntries)
            {
                var elem = entry.Key;
                var r = entry.Value;
                if (r.width <= 0 || r.height <= 0) continue;

                double elemArea = (double)r.width * r.height;
                if (IsContainerOrBackgroundType(elem.type) && canvasArea > 0 && elemArea >= 0.5 * canvasArea)
                    continue;

                string label = FormatLintElementLabel(elem);
                foreach (var z in zones)
                {
                    var zRect = new VisuLayoutRect { x = z.x, y = z.y, width = z.width, height = z.height };
                    if (TryComputeIntersection(r, zRect, out var inter, out int interArea))
                    {
                        report.reservedZoneCollisions.Add(new VisuLayoutIssue
                        {
                            kind = "reserved_zone",
                            severity = "warning",
                            element = label,
                            otherElement = z.name,
                            bounds = r,
                            intersection = inter,
                            overlapArea = interArea,
                            message = $"Element '{label}' collides with reserved zone '{z.name}' ({z.x},{z.y},{z.width}x{z.height}) at ({inter.x},{inter.y},{inter.width}x{inter.height})."
                        });
                    }
                }
            }

            report.outOfBoundsCount = report.outOfBounds.Count;
            report.overlapCount = report.overlaps.Count;
            report.reservedZoneCount = report.reservedZoneCollisions.Count;
            report.totalIssues = report.outOfBoundsCount + report.overlapCount + report.reservedZoneCount;
            report.clean = report.totalIssues == 0;
            return report;
        }

        public static List<VisuElementInfo> ExtractVisuGeometryFromXml(
            XDocument doc,
            out int? canvasWidth,
            out int? canvasHeight)
        {
            canvasWidth = null;
            canvasHeight = null;
            var elements = new List<VisuElementInfo>();
            if (doc == null) return elements;

            var sizeXElem = doc.Descendants()
                .FirstOrDefault(x => string.Equals((string)x.Attribute("Name"), "SizeX", StringComparison.OrdinalIgnoreCase) && !x.HasElements);
            var sizeYElem = doc.Descendants()
                .FirstOrDefault(x => string.Equals((string)x.Attribute("Name"), "SizeY", StringComparison.OrdinalIgnoreCase) && !x.HasElements);

            if (sizeXElem != null && int.TryParse(sizeXElem.Value?.Trim(), out int sx) && sx > 0)
                canvasWidth = sx;
            if (sizeYElem != null && int.TryParse(sizeYElem.Value?.Trim(), out int sy) && sy > 0)
                canvasHeight = sy;

            var listElem = doc.Descendants()
                .FirstOrDefault(x => string.Equals((string)x.Attribute("Name"), "VisualElementList", StringComparison.OrdinalIgnoreCase));
            if (listElem == null) return elements;

            int idx = 0;
            foreach (var ve in listElem.Elements("Single"))
            {
                var info = new VisuElementInfo { index = idx++ };

                string idStr = ve.Elements("Single")
                    .FirstOrDefault(x => string.Equals((string)x.Attribute("Name"), "VisualElementId", StringComparison.OrdinalIgnoreCase))?.Value?.Trim();
                if (int.TryParse(idStr, out int elemId))
                    info.id = elemId;

                info.name = ve.Elements("Single")
                    .FirstOrDefault(x => string.Equals((string)x.Attribute("Name"), "VisualElementIdentifier", StringComparison.OrdinalIgnoreCase))?.Value?.Trim()
                    ?? string.Empty;

                string veName = ve.Elements("Single")
                    .FirstOrDefault(x => string.Equals((string)x.Attribute("Name"), "VisualElementName", StringComparison.OrdinalIgnoreCase))?.Value?.Trim();
                string veTypeName = ve.Elements("Single")
                    .FirstOrDefault(x => string.Equals((string)x.Attribute("Name"), "VisualElementTypeName", StringComparison.OrdinalIgnoreCase))?.Value?.Trim();
                info.type = !string.IsNullOrWhiteSpace(veName) ? veName : (veTypeName ?? string.Empty);

                foreach (var member in ve.Descendants()
                    .Where(m => string.Equals((string)m.Attribute("Type"), VisuMemberTypeGuid, StringComparison.OrdinalIgnoreCase)))
                {
                    string mid = member.Elements()
                        .FirstOrDefault(x => string.Equals((string)x.Attribute("Name"), "Id", StringComparison.OrdinalIgnoreCase))?.Value?.Trim();
                    var valElem = member.Elements()
                        .FirstOrDefault(x => string.Equals((string)x.Attribute("Name"), "Value", StringComparison.OrdinalIgnoreCase));
                    if (valElem == null || valElem.HasElements) continue;

                    string rawVal = (valElem.Value ?? string.Empty).Trim();
                    if (mid == "1649127785" && int.TryParse(rawVal, out int xVal)) info.x = xVal;
                    else if (mid == "357335551" && int.TryParse(rawVal, out int yVal)) info.y = yVal;
                    else if (mid == "2422045748" && int.TryParse(rawVal, out int wVal)) info.width = wVal;
                    else if (mid == "2134141914" && int.TryParse(rawVal, out int hVal)) info.height = hVal;
                    else if (mid == "390574330" && string.IsNullOrEmpty(info.text)) info.text = rawVal;
                }

                elements.Add(info);
            }

            return elements;
        }
    }
}
