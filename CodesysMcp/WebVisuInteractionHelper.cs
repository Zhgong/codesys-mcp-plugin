using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.WebSockets;
using System.Threading;
using System.Web.Script.Serialization;
using System.Xml.Linq;

namespace CodesysMcp
{
    public class WebVisuActionSpec
    {
        public string type { get; set; } = string.Empty; // "click_logical" | "click_element" | "wait_ms" | "screenshot"
        public double? x { get; set; }
        public double? y { get; set; }
        public int? logicalWidth { get; set; }
        public int? logicalHeight { get; set; }
        public string visuName { get; set; }
        public string xmlPath { get; set; }
        public int? elementId { get; set; }
        public string elementName { get; set; }
        public string elementText { get; set; }
        public double offsetX { get; set; }
        public double offsetY { get; set; }
        public int holdMs { get; set; } = 80;
        public string button { get; set; } = "left";
        public int ms { get; set; } = 300;
        public string outputPath { get; set; }
        public bool clipRoot { get; set; }
    }

    public class WebVisuActionStepResult
    {
        public int index { get; set; }
        public string type { get; set; } = string.Empty;
        public bool success { get; set; }
        public int elapsedMs { get; set; }
        public string resolvedElement { get; set; }
        public double? logicalX { get; set; }
        public double? logicalY { get; set; }
        public double? viewportX { get; set; }
        public double? viewportY { get; set; }
        public double? scale { get; set; }
        public string filePath { get; set; }
        public int? fileSizeBytes { get; set; }
        public string pixelHash { get; set; }
        public int? uniqueSampleColors { get; set; }
        public double? nonBgRatio { get; set; }
        public string message { get; set; } = string.Empty;
    }

    public class WebVisuInteractResult
    {
        public bool success { get; set; }
        public string url { get; set; }
        public string browserPath { get; set; }
        public int width { get; set; }
        public int height { get; set; }
        public int logicalWidth { get; set; }
        public int logicalHeight { get; set; }
        public Dictionary<string, double> rootRect { get; set; }
        public int canvasWidth { get; set; }
        public int canvasHeight { get; set; }
        public int totalSteps { get; set; }
        public int completedSteps { get; set; }
        public int elapsedMs { get; set; }
        public List<WebVisuActionStepResult> steps { get; set; } = new List<WebVisuActionStepResult>();
        public string message { get; set; } = string.Empty;
        public List<string> hints { get; set; } = new List<string>();
    }

    public static class WebVisuInteractionHelper
    {
        public const int MaxActionsPerCall = 100;
        private const int ReachabilityTimeoutMs = 2500;
        private const int BrowserLaunchTimeoutMs = 15000;

        public static void MapLogicalToViewport(
            double logicalX,
            double logicalY,
            double logicalWidth,
            double logicalHeight,
            double rootLeft,
            double rootTop,
            double rootWidth,
            double rootHeight,
            out double viewportX,
            out double viewportY,
            out double scale)
        {
            if (logicalWidth <= 0 || logicalHeight <= 0)
                throw new ArgumentException($"Logical dimensions must be positive (got {logicalWidth}x{logicalHeight}).");
            if (rootWidth <= 0 || rootHeight <= 0)
                throw new ArgumentException($"Root element dimensions must be positive (got {rootWidth}x{rootHeight}).");

            scale = Math.Min(rootWidth / logicalWidth, rootHeight / logicalHeight);
            double padX = (rootWidth - logicalWidth * scale) / 2.0;
            double padY = (rootHeight - logicalHeight * scale) / 2.0;
            viewportX = rootLeft + padX + logicalX * scale;
            viewportY = rootTop + padY + logicalY * scale;
        }

        public static bool ResolveVisuElementTarget(
            IList<VisuElementInfo> elements,
            int? elementId,
            string elementName,
            string elementText,
            double offsetX,
            double offsetY,
            out VisuElementInfo matched,
            out double logicalX,
            out double logicalY,
            out string error)
        {
            matched = null;
            logicalX = 0;
            logicalY = 0;
            error = null;

            if (elements == null || elements.Count == 0)
            {
                error = "Visualization has no elements to match.";
                return false;
            }

            List<VisuElementInfo> candidates = null;
            string selectorDesc = string.Empty;

            if (elementId.HasValue)
            {
                selectorDesc = $"element_id={elementId.Value}";
                candidates = elements.Where(e => e != null && e.id == elementId.Value).ToList();
            }
            else if (!string.IsNullOrWhiteSpace(elementName))
            {
                string target = elementName.Trim();
                selectorDesc = $"element_name='{target}'";
                candidates = elements.Where(e => e != null && string.Equals(e.name?.Trim(), target, StringComparison.OrdinalIgnoreCase)).ToList();
                if (candidates.Count == 0)
                {
                    candidates = elements.Where(e => e != null && (e.name ?? string.Empty).IndexOf(target, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
                }
            }
            else if (!string.IsNullOrWhiteSpace(elementText))
            {
                string target = elementText.Trim();
                selectorDesc = $"element_text='{target}'";
                candidates = elements.Where(e => e != null && string.Equals((e.text ?? string.Empty).Trim(), target, StringComparison.OrdinalIgnoreCase)).ToList();
                if (candidates.Count == 0)
                {
                    candidates = elements.Where(e => e != null && (e.text ?? string.Empty).IndexOf(target, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
                }
            }
            else
            {
                error = "click_element requires at least one selector: 'element_id', 'element_name', or 'element_text'.";
                return false;
            }

            if (candidates.Count == 0)
            {
                error = $"No visualization element matched {selectorDesc}.";
                return false;
            }
            if (candidates.Count > 1)
            {
                string matches = string.Join(", ", candidates.Take(5).Select(e => $"{e.name}(id={e.id},text='{e.text}')"));
                error = $"Ambiguous selector {selectorDesc}: matched {candidates.Count} element(s) [{matches}].";
                return false;
            }

            matched = candidates[0];
            if (!CodesysOperations.TryComputeElementRect(matched, out var rect))
            {
                error = $"Matched element '{matched.name}' (id={matched.id}) has no bounding box geometry.";
                return false;
            }

            logicalX = rect.x + rect.width / 2.0 + offsetX;
            logicalY = rect.y + rect.height / 2.0 + offsetY;
            return true;
        }

        private class CachedVisuInventory
        {
            public List<VisuElementInfo> Elements { get; set; } = new List<VisuElementInfo>();
            public int? LogicalWidth { get; set; }
            public int? LogicalHeight { get; set; }
        }

        private static CachedVisuInventory LoadVisuInventory(string visuName, string xmlPath)
        {
            if (!string.IsNullOrWhiteSpace(xmlPath))
            {
                string path = xmlPath.Trim();
                if (!File.Exists(path))
                    throw new FileNotFoundException("Visu XML file not found: " + path);
                var doc = XDocument.Load(path);
                var elems = CodesysOperations.ExtractVisuGeometryFromXml(doc, out int? w, out int? h);
                return new CachedVisuInventory { Elements = elems, LogicalWidth = w, LogicalHeight = h };
            }

            if (string.IsNullOrWhiteSpace(visuName))
                throw new ArgumentException("click_element requires 'visu_name' (either on the action or at the top level) or 'xml_path'.");

            string cleanName = visuName.Trim();
            var editRes = CodesysOperations.EditVisualization(cleanName, operations: null);
            if (!editRes.success)
                throw new InvalidOperationException($"Failed to read element inventory for '{cleanName}': {editRes.message}");

            int? xmlW = null;
            int? xmlH = null;
            try
            {
                var exp = CodesysOperations.ExportVisuXml(cleanName, null, false);
                try
                {
                    if (!string.IsNullOrEmpty(exp.path) && File.Exists(exp.path))
                    {
                        var doc = XDocument.Load(exp.path);
                        CodesysOperations.ExtractVisuGeometryFromXml(doc, out xmlW, out xmlH);
                    }
                }
                finally
                {
                    try { if (!string.IsNullOrEmpty(exp.path) && File.Exists(exp.path)) File.Delete(exp.path); } catch { }
                }
            }
            catch { }

            return new CachedVisuInventory
            {
                Elements = editRes.elements ?? new List<VisuElementInfo>(),
                LogicalWidth = xmlW,
                LogicalHeight = xmlH
            };
        }

        private static Dictionary<string, double> EvaluateRootRect(ClientWebSocket ws, ref int nextId, JavaScriptSerializer json)
        {
            var resp = WebVisuScreenshotHelper.SendCdpCommand(ws, nextId++, "Runtime.evaluate", new Dictionary<string, object>
            {
                { "expression", WebVisuScreenshotHelper.RootClipJs },
                { "returnByValue", true }
            }, 5000, json);

            if (WebVisuScreenshotHelper.TryGetNestedDict(resp, "result", out var resDict) &&
                resDict.TryGetValue("value", out object valObj) &&
                valObj is Dictionary<string, object> d)
            {
                double x = d.ContainsKey("x") && d["x"] != null ? Convert.ToDouble(d["x"]) : 0;
                double y = d.ContainsKey("y") && d["y"] != null ? Convert.ToDouble(d["y"]) : 0;
                double w = d.ContainsKey("width") && d["width"] != null ? Convert.ToDouble(d["width"]) : 0;
                double h = d.ContainsKey("height") && d["height"] != null ? Convert.ToDouble(d["height"]) : 0;
                if (w > 0 && h > 0)
                {
                    return new Dictionary<string, double>
                    {
                        { "x", x }, { "y", y }, { "width", w }, { "height", h }
                    };
                }
            }
            return null;
        }

        public static WebVisuInteractResult InteractWebVisu(
            string url = null,
            IList<WebVisuActionSpec> actions = null,
            string visuName = null,
            int? logicalWidth = null,
            int? logicalHeight = null,
            int width = WebVisuScreenshotHelper.DefaultWidth,
            int height = WebVisuScreenshotHelper.DefaultHeight,
            int timeoutMs = WebVisuScreenshotHelper.DefaultTimeoutMs,
            int settleMs = WebVisuScreenshotHelper.DefaultSettleMs,
            string browserPath = null)
        {
            string targetUrl = WebVisuScreenshotHelper.NormalizeAndValidateUrl(url);
            WebVisuScreenshotHelper.ValidateCaptureOptions(width, height, timeoutMs, settleMs);

            if (actions == null || actions.Count == 0)
                throw new ArgumentException("Parameter 'actions' must contain at least one action step.");
            if (actions.Count > MaxActionsPerCall)
                throw new ArgumentException($"Parameter 'actions' exceeds maximum of {MaxActionsPerCall} steps.");

            int effLogW = (logicalWidth.HasValue && logicalWidth.Value > 0) ? logicalWidth.Value : CodesysOperations.DefaultVisuLintCanvasWidth;
            int effLogH = (logicalHeight.HasValue && logicalHeight.Value > 0) ? logicalHeight.Value : CodesysOperations.DefaultVisuLintCanvasHeight;

            // Pre-validate & resolve click_element targets before launching Chromium (fail-fast)
            var inventoryCache = new Dictionary<string, CachedVisuInventory>(StringComparer.OrdinalIgnoreCase);
            var resolvedTargets = new Dictionary<int, Tuple<VisuElementInfo, double, double, int, int>>();
            for (int i = 0; i < actions.Count; i++)
            {
                var a = actions[i];
                if (a == null) throw new ArgumentException($"actions[{i}] is null.");
                string t = (a.type ?? string.Empty).Trim().ToLowerInvariant();
                if (t == "click_logical")
                {
                    if (!a.x.HasValue || !a.y.HasValue)
                        throw new ArgumentException($"actions[{i}] ('click_logical') requires numeric 'x' and 'y'.");
                }
                else if (t == "click_element" || t == "click_visu_element")
                {
                    string stepVisu = !string.IsNullOrWhiteSpace(a.visuName) ? a.visuName.Trim() : visuName?.Trim();
                    string stepXml = !string.IsNullOrWhiteSpace(a.xmlPath) ? a.xmlPath.Trim() : null;
                    string cacheKey = $"{stepVisu ?? string.Empty}|{stepXml ?? string.Empty}";
                    if (!inventoryCache.TryGetValue(cacheKey, out var inv))
                    {
                        inv = LoadVisuInventory(stepVisu, stepXml);
                        inventoryCache[cacheKey] = inv;
                    }

                    if (!ResolveVisuElementTarget(
                            inv.Elements,
                            a.elementId,
                            a.elementName,
                            a.elementText,
                            a.offsetX,
                            a.offsetY,
                            out var matched,
                            out double lx,
                            out double ly,
                            out string err))
                    {
                        throw new ArgumentException($"actions[{i}] ('{t}'): {err}");
                    }

                    int stepLogW = (a.logicalWidth.HasValue && a.logicalWidth.Value > 0) ? a.logicalWidth.Value : (logicalWidth ?? inv.LogicalWidth ?? effLogW);
                    int stepLogH = (a.logicalHeight.HasValue && a.logicalHeight.Value > 0) ? a.logicalHeight.Value : (logicalHeight ?? inv.LogicalHeight ?? effLogH);
                    resolvedTargets[i] = Tuple.Create(matched, lx, ly, stepLogW, stepLogH);
                }
                else if (t == "wait_ms" || t == "wait")
                {
                    // valid
                }
                else if (t == "screenshot")
                {
                    // valid
                }
                else
                {
                    throw new ArgumentException($"actions[{i}]: unsupported action type '{a.type}'. Supported: 'click_logical', 'click_element', 'wait_ms', 'screenshot'.");
                }
            }

            string resolvedBrowser = WebVisuScreenshotHelper.FindChromiumBrowser(browserPath, out string browserErr);
            if (resolvedBrowser == null)
            {
                return new WebVisuInteractResult
                {
                    success = false,
                    url = targetUrl,
                    width = width,
                    height = height,
                    logicalWidth = effLogW,
                    logicalHeight = effLogH,
                    totalSteps = actions.Count,
                    message = browserErr,
                    hints = new List<string> { "Install Microsoft Edge or Google Chrome, or pass browser_path." }
                };
            }

            if (!WebVisuScreenshotHelper.ProbeHttpReachability(targetUrl, ReachabilityTimeoutMs, out _, out string httpErr))
            {
                return new WebVisuInteractResult
                {
                    success = false,
                    url = targetUrl,
                    browserPath = resolvedBrowser,
                    width = width,
                    height = height,
                    logicalWidth = effLogW,
                    logicalHeight = effLogH,
                    totalSteps = actions.Count,
                    message = $"WebVisu endpoint '{targetUrl}' is not reachable ({httpErr}).",
                    hints = new List<string> { "Verify SoftPLC is running and WebVisu is enabled via get_online_status() / plc_login()." }
                };
            }

            int debugPort = WebVisuScreenshotHelper.PickFreeLoopbackPort();
            string tempProfileDir = Path.Combine(Path.GetTempPath(), "cds_webvisu_act_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempProfileDir);

            Process browserProc = null;
            ClientWebSocket ws = null;
            var json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var totalSw = Stopwatch.StartNew();

            var result = new WebVisuInteractResult
            {
                url = targetUrl,
                browserPath = resolvedBrowser,
                width = width,
                height = height,
                logicalWidth = effLogW,
                logicalHeight = effLogH,
                totalSteps = actions.Count
            };

            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = resolvedBrowser,
                    Arguments = string.Format(
                        "--headless=new --disable-gpu --no-first-run --no-default-browser-check --disable-extensions --disable-background-networking --remote-allow-origins=* --remote-debugging-port={0} --user-data-dir=\"{1}\" --window-size={2},{3} about:blank",
                        debugPort,
                        tempProfileDir,
                        width,
                        height),
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };

                browserProc = Process.Start(psi);
                if (browserProc == null)
                    throw new InvalidOperationException($"Failed to launch headless browser '{resolvedBrowser}'.");
                browserProc.BeginOutputReadLine();
                browserProc.BeginErrorReadLine();

                string wsUrl = WebVisuScreenshotHelper.WaitForDebugWebSocketUrl(debugPort, BrowserLaunchTimeoutMs, json);
                if (string.IsNullOrEmpty(wsUrl))
                    throw new TimeoutException($"Timed out waiting for CDP endpoint on port {debugPort}.");

                ws = new ClientWebSocket();
                using (var connCts = new CancellationTokenSource(10000))
                {
                    ws.ConnectAsync(new Uri(wsUrl), connCts.Token).GetAwaiter().GetResult();
                }

                int nextId = 1;
                WebVisuScreenshotHelper.SendCdpCommand(ws, nextId++, "Emulation.setDeviceMetricsOverride", new Dictionary<string, object>
                {
                    { "width", width },
                    { "height", height },
                    { "deviceScaleFactor", 1 },
                    { "mobile", false }
                }, 10000, json);

                WebVisuScreenshotHelper.SendCdpCommand(ws, nextId++, "Page.enable", null, 10000, json);
                WebVisuScreenshotHelper.SendCdpCommand(ws, nextId++, "Page.navigate", new Dictionary<string, object> { { "url", targetUrl } }, 15000, json);

                var sample = new WebVisuScreenshotHelper.CanvasSampleMetrics();
                var waitSw = Stopwatch.StartNew();
                while (waitSw.ElapsedMilliseconds < timeoutMs)
                {
                    Thread.Sleep(150);
                    try
                    {
                        sample = WebVisuScreenshotHelper.EvaluateCanvasSample(ws, ref nextId, json);
                        if (WebVisuScreenshotHelper.IsCanvasSampleReady(sample.Width, sample.Height, sample.UniqueColors, sample.IsWebVisu, sample.CdsCanvasCount))
                            break;
                    }
                    catch { }
                }

                if (settleMs > 0)
                {
                    Thread.Sleep(settleMs);
                    try { sample = WebVisuScreenshotHelper.EvaluateCanvasSample(ws, ref nextId, json); } catch { }
                }

                result.canvasWidth = sample.Width;
                result.canvasHeight = sample.Height;
                result.rootRect = EvaluateRootRect(ws, ref nextId, json) ?? new Dictionary<string, double>
                {
                    { "x", 0 }, { "y", 0 }, { "width", width }, { "height", height }
                };

                for (int i = 0; i < actions.Count; i++)
                {
                    var a = actions[i];
                    string t = a.type.Trim().ToLowerInvariant();
                    var stepSw = Stopwatch.StartNew();
                    var stepRes = new WebVisuActionStepResult { index = i, type = t };

                    try
                    {
                        if (t == "click_logical" || t == "click_element" || t == "click_visu_element")
                        {
                            var rr = EvaluateRootRect(ws, ref nextId, json) ?? result.rootRect;
                            result.rootRect = rr;

                            double lx, ly;
                            int lw, lh;
                            if (t == "click_logical")
                            {
                                lx = a.x.Value;
                                ly = a.y.Value;
                                lw = (a.logicalWidth.HasValue && a.logicalWidth.Value > 0) ? a.logicalWidth.Value : effLogW;
                                lh = (a.logicalHeight.HasValue && a.logicalHeight.Value > 0) ? a.logicalHeight.Value : effLogH;
                            }
                            else
                            {
                                var tuple = resolvedTargets[i];
                                lx = tuple.Item2;
                                ly = tuple.Item3;
                                lw = tuple.Item4;
                                lh = tuple.Item5;
                                stepRes.resolvedElement = $"{tuple.Item1.name} (id={tuple.Item1.id}, text='{tuple.Item1.text}')";
                            }

                            MapLogicalToViewport(
                                lx, ly, lw, lh,
                                rr["x"], rr["y"], rr["width"], rr["height"],
                                out double vx, out double vy, out double scale);

                            string btn = string.IsNullOrWhiteSpace(a.button) ? "left" : a.button.Trim().ToLowerInvariant();
                            int hold = Math.Max(0, Math.Min(5000, a.holdMs));

                            WebVisuScreenshotHelper.SendCdpCommand(ws, nextId++, "Input.dispatchMouseEvent", new Dictionary<string, object>
                            {
                                { "type", "mouseMoved" }, { "x", vx }, { "y", vy }
                            }, 5000, json);
                            WebVisuScreenshotHelper.SendCdpCommand(ws, nextId++, "Input.dispatchMouseEvent", new Dictionary<string, object>
                            {
                                { "type", "mousePressed" }, { "x", vx }, { "y", vy }, { "button", btn }, { "clickCount", 1 }
                            }, 5000, json);
                            if (hold > 0) Thread.Sleep(hold);
                            WebVisuScreenshotHelper.SendCdpCommand(ws, nextId++, "Input.dispatchMouseEvent", new Dictionary<string, object>
                            {
                                { "type", "mouseReleased" }, { "x", vx }, { "y", vy }, { "button", btn }, { "clickCount", 1 }
                            }, 5000, json);

                            stepRes.logicalX = Math.Round(lx, 2);
                            stepRes.logicalY = Math.Round(ly, 2);
                            stepRes.viewportX = Math.Round(vx, 2);
                            stepRes.viewportY = Math.Round(vy, 2);
                            stepRes.scale = Math.Round(scale, 4);
                            stepRes.success = true;
                            stepRes.message = $"Clicked logical ({stepRes.logicalX},{stepRes.logicalY}) -> viewport ({stepRes.viewportX},{stepRes.viewportY}, scale={stepRes.scale}).";
                        }
                        else if (t == "wait_ms" || t == "wait")
                        {
                            int ms = Math.Max(0, Math.Min(30000, a.ms));
                            if (ms > 0) Thread.Sleep(ms);
                            stepRes.success = true;
                            stepRes.message = $"Waited {ms}ms.";
                        }
                        else if (t == "screenshot")
                        {
                            var snapSample = WebVisuScreenshotHelper.EvaluateCanvasSample(ws, ref nextId, json);
                            var shotParams = new Dictionary<string, object> { { "format", "png" } };
                            if (a.clipRoot)
                            {
                                var rr = EvaluateRootRect(ws, ref nextId, json);
                                if (rr != null)
                                {
                                    shotParams["clip"] = new Dictionary<string, object>
                                    {
                                        { "x", Math.Max(0, rr["x"]) },
                                        { "y", Math.Max(0, rr["y"]) },
                                        { "width", rr["width"] },
                                        { "height", rr["height"] },
                                        { "scale", 1 }
                                    };
                                }
                            }

                            var shotResp = WebVisuScreenshotHelper.SendCdpCommand(ws, nextId++, "Page.captureScreenshot", shotParams, 15000, json);
                            if (!shotResp.TryGetValue("data", out object dataObj) || dataObj == null)
                                throw new InvalidOperationException("CDP Page.captureScreenshot returned no image data.");

                            byte[] pngBytes = Convert.FromBase64String(dataObj.ToString());
                            if (!WebVisuScreenshotHelper.HasValidPngHeader(pngBytes))
                                throw new InvalidOperationException("Captured screenshot bytes do not have a valid PNG header.");

                            string outPath = string.IsNullOrWhiteSpace(a.outputPath)
                                ? Path.Combine(Path.GetTempPath(), $"codesys_webvisu_step{i}_{DateTime.Now:yyyyMMdd_HHmmss_fff}.png")
                                : Path.GetFullPath(a.outputPath.Trim());
                            string parentDir = Path.GetDirectoryName(outPath);
                            if (!string.IsNullOrEmpty(parentDir) && !Directory.Exists(parentDir))
                                Directory.CreateDirectory(parentDir);
                            File.WriteAllBytes(outPath, pngBytes);

                            stepRes.filePath = outPath;
                            stepRes.fileSizeBytes = pngBytes.Length;
                            stepRes.pixelHash = snapSample.Hash;
                            stepRes.uniqueSampleColors = snapSample.UniqueColors;
                            stepRes.nonBgRatio = snapSample.NonBgRatio;
                            stepRes.success = true;
                            stepRes.message = $"Captured screenshot ({pngBytes.Length} bytes, hash={snapSample.Hash}, colors={snapSample.UniqueColors}).";
                        }

                        stepSw.Stop();
                        stepRes.elapsedMs = (int)stepSw.ElapsedMilliseconds;
                        result.steps.Add(stepRes);
                        result.completedSteps++;
                    }
                    catch (Exception stepEx)
                    {
                        stepSw.Stop();
                        stepRes.elapsedMs = (int)stepSw.ElapsedMilliseconds;
                        stepRes.success = false;
                        stepRes.message = $"Step {i} ('{t}') failed: {stepEx.Message}";
                        result.steps.Add(stepRes);
                        break;
                    }
                }

                totalSw.Stop();
                result.elapsedMs = (int)totalSw.ElapsedMilliseconds;
                result.success = result.completedSteps == result.totalSteps;
                result.message = result.success
                    ? $"Executed {result.completedSteps}/{result.totalSteps} WebVisu action(s) on '{targetUrl}' in {result.elapsedMs}ms."
                    : $"Completed {result.completedSteps}/{result.totalSteps} WebVisu action(s) on '{targetUrl}' before failure.";
                return result;
            }
            catch (Exception ex)
            {
                totalSw.Stop();
                result.elapsedMs = (int)totalSw.ElapsedMilliseconds;
                result.success = false;
                result.message = $"Failed to interact with WebVisu '{targetUrl}': {ex.Message}";
                return result;
            }
            finally
            {
                if (ws != null)
                {
                    try { ws.Dispose(); } catch { }
                }
                if (browserProc != null)
                {
                    try
                    {
                        if (!browserProc.HasExited)
                        {
                            browserProc.Kill();
                            browserProc.WaitForExit(3000);
                        }
                    }
                    catch { }
                    try { browserProc.Dispose(); } catch { }
                }
                WebVisuScreenshotHelper.TryDeleteDirectory(tempProfileDir);
            }
        }
    }
}
