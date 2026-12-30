using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace CodesysMcp
{
    public class WebVisuScreenshotResult
    {
        public bool success { get; set; }
        public string filePath { get; set; }
        public string url { get; set; }
        public string browserPath { get; set; }
        public int width { get; set; }
        public int height { get; set; }
        public int canvasWidth { get; set; }
        public int canvasHeight { get; set; }
        public int fileSizeBytes { get; set; }
        public int uniqueSampleColors { get; set; }
        public double nonBgRatio { get; set; }
        public string pixelHash { get; set; }
        public int renderMs { get; set; }
        public bool isWebVisu { get; set; }
        public int cdsCanvasCount { get; set; }
        public string message { get; set; }
        public List<string> hints { get; set; } = new List<string>();
    }

    public static class WebVisuScreenshotHelper
    {
        public const string DefaultWebVisuUrl = "http://localhost:8080/webvisu.htm";
        public const int DefaultWidth = 1024;
        public const int DefaultHeight = 768;
        public const int DefaultTimeoutMs = 15000;
        public const int DefaultSettleMs = 500;

        private const int ReachabilityTimeoutMs = 2500;
        private const int BrowserLaunchTimeoutMs = 15000;

        private static readonly string[] CandidateBrowsers =
        {
            @"C:\Program Files\Google\Chrome\Application\chrome.exe",
            @"C:\Program Files (x86)\Google\Chrome\Application\chrome.exe",
            @"C:\Program Files\Microsoft\Edge\Application\msedge.exe",
            @"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"
        };

        private static readonly byte[] PngMagic = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

        private const string CanvasSampleJs = @"
(() => {
  const root = document.getElementById('cdsRoot');
  let canvases = [];
  if (root) {
    canvases = Array.from(root.querySelectorAll('canvas')).filter(c => {
      const r = c.getBoundingClientRect();
      return r.width > 0 && r.height > 0 && c.width > 0 && c.height > 0;
    });
  }
  if (canvases.length === 0) {
    canvases = Array.from(document.querySelectorAll('canvas')).filter(c => {
      const r = c.getBoundingClientRect();
      return r.width > 0 && r.height > 0 && c.width > 0 && c.height > 0;
    }).sort((a, b) => (b.width * b.height) - (a.width * a.height)).slice(0, 1);
  }
  if (canvases.length === 0) {
    return { width: 0, height: 0, count: 0, isWebVisu: (typeof window.Webvisu !== 'undefined'), cdsCanvasCount: 0, uniqueColors: 0, nonBgRatio: 0, hash: '' };
  }
  let maxW = 0, maxH = 0;
  for (const c of canvases) {
    if (c.width > maxW) maxW = c.width;
    if (c.height > maxH) maxH = c.height;
  }
  const off = document.createElement('canvas');
  off.width = maxW;
  off.height = maxH;
  const ctx = off.getContext('2d', { willReadFrequently: true });
  ctx.fillStyle = '#ffffff';
  ctx.fillRect(0, 0, maxW, maxH);
  for (const c of canvases) {
    try { ctx.drawImage(c, 0, 0); } catch (e) {}
  }
  const grid = 32;
  let total = 0;
  const seen = new Set();
  const counts = new Map();
  let h = 2166136261 >>> 0;
  const data = ctx.getImageData(0, 0, maxW, maxH).data;
  for (let gy = 0; gy < grid; gy++) {
    const y = Math.min(maxH - 1, Math.floor((gy + 0.5) * maxH / grid));
    for (let gx = 0; gx < grid; gx++) {
      const x = Math.min(maxW - 1, Math.floor((gx + 0.5) * maxW / grid));
      const idx = (y * maxW + x) * 4;
      const r = data[idx], g = data[idx + 1], b = data[idx + 2], a = data[idx + 3];
      total++;
      const key = `${r >> 3},${g >> 3},${b >> 3},${a >> 3}`;
      seen.add(key);
      counts.set(key, (counts.get(key) || 0) + 1);
      h ^= r; h = Math.imul(h, 16777619) >>> 0;
      h ^= g; h = Math.imul(h, 16777619) >>> 0;
      h ^= b; h = Math.imul(h, 16777619) >>> 0;
      h ^= a; h = Math.imul(h, 16777619) >>> 0;
    }
  }
  let maxBucket = 0;
  for (const v of counts.values()) { if (v > maxBucket) maxBucket = v; }
  const nonBgRatio = total > 0 ? (total - maxBucket) / total : 0;
  const isWebVisu = (typeof window.Webvisu !== 'undefined');
  const cdsCanvasCount = document.querySelectorAll('#cdsRoot canvas[id^=""cdsCanvas""]').length;
  return {
    width: maxW,
    height: maxH,
    count: canvases.length,
    isWebVisu,
    cdsCanvasCount,
    uniqueColors: seen.size,
    nonBgRatio: Math.round(nonBgRatio * 10000) / 10000,
    hash: h.toString(16).padStart(8, '0')
  };
})()";

        internal const string RootClipJs = @"
(() => {
  const el = document.getElementById('cdsRoot') || document.querySelector('canvas');
  if (!el) return null;
  const r = el.getBoundingClientRect();
  if (r.width <= 0 || r.height <= 0) return null;
  return { x: Math.max(0, r.left), y: Math.max(0, r.top), width: r.width, height: r.height, scale: 1 };
})()";

        internal class CanvasSampleMetrics
        {
            public int Width;
            public int Height;
            public int Count;
            public bool IsWebVisu;
            public int CdsCanvasCount;
            public int UniqueColors;
            public double NonBgRatio;
            public string Hash = string.Empty;
        }

        public static string NormalizeAndValidateUrl(string url)
        {
            string trimmed = string.IsNullOrWhiteSpace(url) ? DefaultWebVisuUrl : url.Trim();
            if (!Uri.TryCreate(trimmed, UriKind.Absolute, out Uri uri))
            {
                throw new ArgumentException($"Invalid URL '{trimmed}'. Expected an absolute http:// or https:// URL (e.g. '{DefaultWebVisuUrl}').");
            }

            if (!string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException($"Unsupported URL scheme '{uri.Scheme}' in '{trimmed}'. Only 'http' and 'https' URLs are allowed.");
            }

            return uri.AbsoluteUri;
        }

        public static void ValidateCaptureOptions(int width, int height, int timeoutMs, int settleMs)
        {
            if (width < 320 || width > 3840)
                throw new ArgumentException($"Parameter 'width' ({width}) must be between 320 and 3840.");
            if (height < 240 || height > 2160)
                throw new ArgumentException($"Parameter 'height' ({height}) must be between 240 and 2160.");
            if (timeoutMs < 1000 || timeoutMs > 60000)
                throw new ArgumentException($"Parameter 'timeout_ms' ({timeoutMs}) must be between 1000 and 60000.");
            if (settleMs < 0 || settleMs > 10000)
                throw new ArgumentException($"Parameter 'settle_ms' ({settleMs}) must be between 0 and 10000.");
        }

        public static string ResolveOutputPath(string outputPath)
        {
            if (string.IsNullOrWhiteSpace(outputPath))
            {
                return Path.Combine(Path.GetTempPath(), $"codesys_webvisu_{DateTime.Now:yyyyMMdd_HHmmss}.png");
            }
            return Path.GetFullPath(outputPath.Trim());
        }

        public static string FindChromiumBrowser(string explicitPath, out string errorMessage)
        {
            errorMessage = null;

            if (!string.IsNullOrWhiteSpace(explicitPath))
            {
                string trimmed = explicitPath.Trim();
                if (File.Exists(trimmed))
                {
                    return Path.GetFullPath(trimmed);
                }
                errorMessage = $"Specified browser executable not found: '{trimmed}'.";
                return null;
            }

            string[] envVars = { "CODESYS_WEBVISU_BROWSER", "CHROME_BIN", "EDGE_BIN" };
            foreach (string envName in envVars)
            {
                string envVal = Environment.GetEnvironmentVariable(envName);
                if (!string.IsNullOrWhiteSpace(envVal) && File.Exists(envVal.Trim()))
                {
                    return Path.GetFullPath(envVal.Trim());
                }
            }

            foreach (string candidate in CandidateBrowsers)
            {
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }

            string pathVar = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
            string[] exeNames = { "chrome.exe", "msedge.exe" };
            foreach (string dir in pathVar.Split(new[] { Path.PathSeparator }, StringSplitOptions.RemoveEmptyEntries))
            {
                string cleanDir = dir.Trim().Trim('"');
                if (string.IsNullOrEmpty(cleanDir) || !Directory.Exists(cleanDir)) continue;
                foreach (string exe in exeNames)
                {
                    try
                    {
                        string full = Path.Combine(cleanDir, exe);
                        if (File.Exists(full)) return full;
                    }
                    catch { }
                }
            }

            errorMessage = "No Chromium-based browser (Microsoft Edge or Google Chrome) was found on this machine.";
            return null;
        }

        public static bool ProbeHttpReachability(string url, int timeoutMs, out int statusCode, out string errorDetail)
        {
            statusCode = 0;
            errorDetail = null;
            try
            {
                var req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "GET";
                req.Timeout = timeoutMs;
                req.ReadWriteTimeout = timeoutMs;
                req.AllowAutoRedirect = true;
                using (var resp = (HttpWebResponse)req.GetResponse())
                {
                    statusCode = (int)resp.StatusCode;
                    return statusCode >= 200 && statusCode < 400;
                }
            }
            catch (WebException wex)
            {
                if (wex.Response is HttpWebResponse errResp)
                {
                    statusCode = (int)errResp.StatusCode;
                    errorDetail = $"HTTP {statusCode} {errResp.StatusDescription}";
                    errResp.Dispose();
                }
                else
                {
                    errorDetail = wex.Message;
                }
                return false;
            }
            catch (Exception ex)
            {
                errorDetail = ex.Message;
                return false;
            }
        }

        public static bool IsCanvasSampleReady(int width, int height, int uniqueColors, bool isWebVisu, int cdsCanvasCount)
        {
            bool readyCanvas = !isWebVisu || cdsCanvasCount > 0;
            return readyCanvas && width > 0 && height > 0 && uniqueColors >= 2;
        }

        public static WebVisuScreenshotResult CaptureWebVisuScreenshot(
            string url = null,
            string outputPath = null,
            int width = DefaultWidth,
            int height = DefaultHeight,
            int timeoutMs = DefaultTimeoutMs,
            int settleMs = DefaultSettleMs,
            bool clipRoot = false,
            string browserPath = null)
        {
            string targetUrl = NormalizeAndValidateUrl(url);
            ValidateCaptureOptions(width, height, timeoutMs, settleMs);
            string resolvedOut = ResolveOutputPath(outputPath);

            string resolvedBrowser = FindChromiumBrowser(browserPath, out string browserErr);
            if (resolvedBrowser == null)
            {
                return new WebVisuScreenshotResult
                {
                    success = false,
                    url = targetUrl,
                    width = width,
                    height = height,
                    message = browserErr,
                    hints = McpFeedbackHelper.TrimHints(new List<string>
                    {
                        "Install Microsoft Edge or Google Chrome, or pass browser_path to an existing Chromium executable.",
                        "Alternatively set CODESYS_WEBVISU_BROWSER (or CHROME_BIN / EDGE_BIN) in the CODESYS IDE process environment."
                    }).ToList()
                };
            }

            if (!ProbeHttpReachability(targetUrl, ReachabilityTimeoutMs, out int httpStatus, out string httpErr))
            {
                return new WebVisuScreenshotResult
                {
                    success = false,
                    url = targetUrl,
                    browserPath = resolvedBrowser,
                    width = width,
                    height = height,
                    message = $"WebVisu endpoint '{targetUrl}' is not reachable ({httpErr}).",
                    hints = McpFeedbackHelper.TrimHints(new List<string>
                    {
                        "Verify the SoftPLC/PLC is running and logged in via get_online_status() or plc_login(mode=\"download\", ensure_running=true).",
                        "Check the WebVisu start page and htmFileName via configure_webvisu(), or pass an explicit url parameter."
                    }).ToList()
                };
            }

            int debugPort = PickFreeLoopbackPort();
            string tempProfileDir = Path.Combine(Path.GetTempPath(), "cds_webvisu_cdp_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempProfileDir);

            Process browserProc = null;
            ClientWebSocket ws = null;
            var json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var sw = Stopwatch.StartNew();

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
                {
                    throw new InvalidOperationException($"Failed to launch headless browser process '{resolvedBrowser}'.");
                }
                browserProc.BeginOutputReadLine();
                browserProc.BeginErrorReadLine();

                string wsUrl = WaitForDebugWebSocketUrl(debugPort, BrowserLaunchTimeoutMs, json);
                if (string.IsNullOrEmpty(wsUrl))
                {
                    throw new TimeoutException($"Timed out waiting for headless browser CDP endpoint on port {debugPort}.");
                }

                ws = new ClientWebSocket();
                using (var connCts = new CancellationTokenSource(10000))
                {
                    ws.ConnectAsync(new Uri(wsUrl), connCts.Token).GetAwaiter().GetResult();
                }

                int nextId = 1;
                SendCdpCommand(ws, nextId++, "Emulation.setDeviceMetricsOverride", new Dictionary<string, object>
                {
                    { "width", width },
                    { "height", height },
                    { "deviceScaleFactor", 1 },
                    { "mobile", false }
                }, 10000, json);

                SendCdpCommand(ws, nextId++, "Page.enable", null, 10000, json);
                SendCdpCommand(ws, nextId++, "Page.navigate", new Dictionary<string, object> { { "url", targetUrl } }, 15000, json);

                var sample = new CanvasSampleMetrics();
                var waitSw = Stopwatch.StartNew();
                while (waitSw.ElapsedMilliseconds < timeoutMs)
                {
                    Thread.Sleep(150);
                    try
                    {
                        sample = EvaluateCanvasSample(ws, ref nextId, json);
                        if (IsCanvasSampleReady(sample.Width, sample.Height, sample.UniqueColors, sample.IsWebVisu, sample.CdsCanvasCount))
                        {
                            break;
                        }
                    }
                    catch { }
                }

                if (settleMs > 0)
                {
                    Thread.Sleep(settleMs);
                    try
                    {
                        sample = EvaluateCanvasSample(ws, ref nextId, json);
                    }
                    catch { }
                }

                int renderMs = (int)sw.ElapsedMilliseconds;
                var shotParams = new Dictionary<string, object> { { "format", "png" } };
                if (clipRoot)
                {
                    try
                    {
                        var clipResp = SendCdpCommand(ws, nextId++, "Runtime.evaluate", new Dictionary<string, object>
                        {
                            { "expression", RootClipJs },
                            { "returnByValue", true }
                        }, 5000, json);
                        if (TryGetNestedDict(clipResp, "result", out var rDict) &&
                            rDict.TryGetValue("value", out object clipObj) &&
                            clipObj is Dictionary<string, object> clipDict)
                        {
                            shotParams["clip"] = clipDict;
                        }
                    }
                    catch { }
                }

                var shotResp = SendCdpCommand(ws, nextId++, "Page.captureScreenshot", shotParams, 15000, json);
                if (!shotResp.TryGetValue("data", out object dataObj) || dataObj == null)
                {
                    throw new InvalidOperationException("CDP Page.captureScreenshot returned no image data.");
                }

                byte[] pngBytes = Convert.FromBase64String(dataObj.ToString());
                bool hasPngHeader = HasValidPngHeader(pngBytes);
                if (hasPngHeader)
                {
                    string parentDir = Path.GetDirectoryName(resolvedOut);
                    if (!string.IsNullOrEmpty(parentDir) && !Directory.Exists(parentDir))
                    {
                        Directory.CreateDirectory(parentDir);
                    }
                    File.WriteAllBytes(resolvedOut, pngBytes);
                }

                bool ready = IsCanvasSampleReady(sample.Width, sample.Height, sample.UniqueColors, sample.IsWebVisu, sample.CdsCanvasCount);
                bool ok = hasPngHeader && ready;

                var result = new WebVisuScreenshotResult
                {
                    success = ok,
                    filePath = hasPngHeader ? resolvedOut : null,
                    url = targetUrl,
                    browserPath = resolvedBrowser,
                    width = width,
                    height = height,
                    canvasWidth = sample.Width,
                    canvasHeight = sample.Height,
                    fileSizeBytes = pngBytes.Length,
                    uniqueSampleColors = sample.UniqueColors,
                    nonBgRatio = sample.NonBgRatio,
                    pixelHash = sample.Hash,
                    renderMs = renderMs,
                    isWebVisu = sample.IsWebVisu,
                    cdsCanvasCount = sample.CdsCanvasCount
                };

                if (ok)
                {
                    result.message = $"Captured WebVisu screenshot from '{targetUrl}' ({pngBytes.Length} bytes, canvas={sample.Width}x{sample.Height}, colors={sample.UniqueColors}, renderMs={renderMs}).";
                }
                else
                {
                    result.message = $"Page loaded from '{targetUrl}', but canvas rendering did not reach ready state within {timeoutMs}ms (canvas={sample.Width}x{sample.Height}, isWebVisu={sample.IsWebVisu}, cdsCanvasCount={sample.CdsCanvasCount}, colors={sample.UniqueColors}).";
                    result.hints = McpFeedbackHelper.TrimHints(new List<string>
                    {
                        "Ensure the PLC application is in RUN state via get_online_status() / plc_control(action=\"start\").",
                        "If WebVisu takes longer to initialize, retry with a higher timeout_ms (e.g. 30000) and inspect the saved PNG if present."
                    }).ToList();
                }

                return result;
            }
            catch (Exception ex)
            {
                return new WebVisuScreenshotResult
                {
                    success = false,
                    url = targetUrl,
                    browserPath = resolvedBrowser,
                    width = width,
                    height = height,
                    renderMs = (int)sw.ElapsedMilliseconds,
                    message = $"Failed to capture WebVisu screenshot from '{targetUrl}': {ex.Message}",
                    hints = McpFeedbackHelper.TrimHints(new List<string>
                    {
                        "Verify the WebVisu URL is reachable and the SoftPLC/PLC is in RUN state.",
                        "Try passing an explicit browser_path or increasing timeout_ms."
                    }).ToList()
                };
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

                TryDeleteDirectory(tempProfileDir);
            }
        }

        internal static bool HasValidPngHeader(byte[] bytes)
        {
            if (bytes == null || bytes.Length < PngMagic.Length) return false;
            for (int i = 0; i < PngMagic.Length; i++)
            {
                if (bytes[i] != PngMagic[i]) return false;
            }
            return true;
        }

        internal static int PickFreeLoopbackPort()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            return port;
        }

        internal static string WaitForDebugWebSocketUrl(int port, int timeoutMs, JavaScriptSerializer json)
        {
            string listUrl = $"http://127.0.0.1:{port}/json/list";
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < timeoutMs)
            {
                try
                {
                    var req = (HttpWebRequest)WebRequest.Create(listUrl);
                    req.Timeout = 1500;
                    req.ReadWriteTimeout = 1500;
                    using (var resp = (HttpWebResponse)req.GetResponse())
                    using (var stream = resp.GetResponseStream())
                    using (var reader = new StreamReader(stream, Encoding.UTF8))
                    {
                        string body = reader.ReadToEnd();
                        var targets = json.DeserializeObject(body) as IEnumerable;
                        if (targets != null)
                        {
                            foreach (var item in targets)
                            {
                                if (item is Dictionary<string, object> target &&
                                    target.TryGetValue("type", out object typeObj) &&
                                    string.Equals(typeObj?.ToString(), "page", StringComparison.OrdinalIgnoreCase) &&
                                    target.TryGetValue("webSocketDebuggerUrl", out object wsUrlObj) &&
                                    !string.IsNullOrWhiteSpace(wsUrlObj?.ToString()))
                                {
                                    return wsUrlObj.ToString();
                                }
                            }
                        }
                    }
                }
                catch { }
                Thread.Sleep(100);
            }
            return null;
        }

        internal static Dictionary<string, object> SendCdpCommand(
            ClientWebSocket ws,
            int id,
            string method,
            Dictionary<string, object> paramsObj,
            int timeoutMs,
            JavaScriptSerializer json)
        {
            var payload = new Dictionary<string, object>
            {
                { "id", id },
                { "method", method }
            };
            if (paramsObj != null && paramsObj.Count > 0)
            {
                payload["params"] = paramsObj;
            }

            byte[] sendBytes = Encoding.UTF8.GetBytes(json.Serialize(payload));
            using (var cts = new CancellationTokenSource(timeoutMs))
            {
                ws.SendAsync(new ArraySegment<byte>(sendBytes), WebSocketMessageType.Text, true, cts.Token).GetAwaiter().GetResult();

                var buffer = new byte[65536];
                while (true)
                {
                    using (var ms = new MemoryStream())
                    {
                        WebSocketReceiveResult recv;
                        do
                        {
                            recv = ws.ReceiveAsync(new ArraySegment<byte>(buffer), cts.Token).GetAwaiter().GetResult();
                            if (recv.MessageType == WebSocketMessageType.Close)
                            {
                                throw new IOException("CDP WebSocket closed by headless browser.");
                            }
                            if (recv.Count > 0)
                            {
                                ms.Write(buffer, 0, recv.Count);
                            }
                        } while (!recv.EndOfMessage);

                        if (recv.MessageType != WebSocketMessageType.Text) continue;

                        string text = Encoding.UTF8.GetString(ms.ToArray());
                        var msg = json.Deserialize<Dictionary<string, object>>(text);
                        if (msg == null) continue;

                        if (msg.TryGetValue("id", out object idObj) && idObj != null && Convert.ToInt32(idObj) == id)
                        {
                            if (msg.TryGetValue("error", out object errObj) && errObj != null)
                            {
                                throw new InvalidOperationException($"CDP '{method}' error: {json.Serialize(errObj)}");
                            }
                            if (msg.TryGetValue("result", out object resObj) && resObj is Dictionary<string, object> resDict)
                            {
                                return resDict;
                            }
                            return new Dictionary<string, object>();
                        }
                    }
                }
            }
        }

        internal static CanvasSampleMetrics EvaluateCanvasSample(ClientWebSocket ws, ref int nextId, JavaScriptSerializer json)
        {
            var resp = SendCdpCommand(ws, nextId++, "Runtime.evaluate", new Dictionary<string, object>
            {
                { "expression", CanvasSampleJs },
                { "returnByValue", true }
            }, 5000, json);

            var metrics = new CanvasSampleMetrics();
            if (TryGetNestedDict(resp, "result", out var resObj) &&
                resObj.TryGetValue("value", out object valObj) &&
                valObj is Dictionary<string, object> d)
            {
                if (d.TryGetValue("width", out object w) && w != null) metrics.Width = Convert.ToInt32(w);
                if (d.TryGetValue("height", out object h) && h != null) metrics.Height = Convert.ToInt32(h);
                if (d.TryGetValue("count", out object c) && c != null) metrics.Count = Convert.ToInt32(c);
                if (d.TryGetValue("isWebVisu", out object iw) && iw != null) metrics.IsWebVisu = Convert.ToBoolean(iw);
                if (d.TryGetValue("cdsCanvasCount", out object cc) && cc != null) metrics.CdsCanvasCount = Convert.ToInt32(cc);
                if (d.TryGetValue("uniqueColors", out object uc) && uc != null) metrics.UniqueColors = Convert.ToInt32(uc);
                if (d.TryGetValue("nonBgRatio", out object nb) && nb != null) metrics.NonBgRatio = Convert.ToDouble(nb);
                if (d.TryGetValue("hash", out object hs) && hs != null) metrics.Hash = hs.ToString();
            }
            return metrics;
        }

        internal static bool TryGetNestedDict(Dictionary<string, object> parent, string key, out Dictionary<string, object> child)
        {
            child = null;
            if (parent != null && parent.TryGetValue(key, out object val) && val is Dictionary<string, object> dict)
            {
                child = dict;
                return true;
            }
            return false;
        }

        internal static void TryDeleteDirectory(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            for (int i = 0; i < 3; i++)
            {
                try
                {
                    if (Directory.Exists(path))
                    {
                        Directory.Delete(path, true);
                    }
                    return;
                }
                catch
                {
                    Thread.Sleep(150);
                }
            }
        }
    }
}
