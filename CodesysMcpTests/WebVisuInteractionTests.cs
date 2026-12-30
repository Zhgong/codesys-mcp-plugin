using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using CodesysMcp;

namespace CodesysMcpTests
{
    public class WebVisuInteractionTests
    {
        private readonly McpServer _server = new McpServer();
        private readonly JavaScriptSerializer _json = new JavaScriptSerializer();

        private Dictionary<string, object> Call(string requestJson)
        {
            object res = _server.ProcessJsonRpc(requestJson);
            if (res == null) return null;
            return _json.Deserialize<Dictionary<string, object>>(_json.Serialize(res));
        }

        [TestMethod]
        public void TestMapLogicalToViewport_ExactAspectAndLetterboxedIsotropicScaling()
        {
            // Exact 1:1 mapping
            WebVisuInteractionHelper.MapLogicalToViewport(
                100, 200, 1024, 680, 0, 0, 1024, 680,
                out double vx1, out double vy1, out double s1);
            Assert.AreEqual(1.0, s1, 0.0001);
            Assert.AreEqual(100.0, vx1, 0.001);
            Assert.AreEqual(200.0, vy1, 0.001);

            // Tall container (letterboxed top/bottom): 1000x1000 container for 1000x500 logical canvas
            WebVisuInteractionHelper.MapLogicalToViewport(
                500, 250, 1000, 500, 10, 20, 1000, 1000,
                out double vx2, out double vy2, out double s2);
            Assert.AreEqual(1.0, s2, 0.0001);
            Assert.AreEqual(510.0, vx2, 0.001);
            Assert.AreEqual(520.0, vy2, 0.001); // 20 + 250(padY) + 250

            // Wide container (pillarboxed left/right): 1200x500 container for 1000x500 logical canvas
            WebVisuInteractionHelper.MapLogicalToViewport(
                0, 0, 1000, 500, 0, 0, 1200, 500,
                out double vx3, out double vy3, out double s3);
            Assert.AreEqual(1.0, s3, 0.0001);
            Assert.AreEqual(100.0, vx3, 0.001); // padX = 100
            Assert.AreEqual(0.0, vy3, 0.001);
        }

        [TestMethod]
        public void TestResolveVisuElementTarget_ByIdNameAndTextAndAmbiguity()
        {
            var elems = new List<VisuElementInfo>
            {
                new VisuElementInfo { id = 10, name = "BtnStart", type = "button", x = 100, y = 200, width = 80, height = 40, text = "Start Cycle" },
                new VisuElementInfo { id = 11, name = "TabDiag", type = "button", x = 200, y = 20, width = 120, height = 36, text = "Diagnostics" },
                new VisuElementInfo { id = 12, name = "Dup1", type = "label", x = 10, y = 10, width = 50, height = 20, text = "OK" },
                new VisuElementInfo { id = 13, name = "Dup2", type = "label", x = 70, y = 10, width = 50, height = 20, text = "OK" }
            };

            // By ID
            Assert.IsTrue(WebVisuInteractionHelper.ResolveVisuElementTarget(
                elems, 10, null, null, 0, 0, out var m1, out double x1, out double y1, out _));
            Assert.AreEqual("BtnStart", m1.name);
            Assert.AreEqual(140.0, x1, 0.001);
            Assert.AreEqual(220.0, y1, 0.001);

            // By Name + offset
            Assert.IsTrue(WebVisuInteractionHelper.ResolveVisuElementTarget(
                elems, null, "TabDiag", null, 5, -2, out var m2, out double x2, out double y2, out _));
            Assert.AreEqual(11, m2.id);
            Assert.AreEqual(265.0, x2, 0.001);
            Assert.AreEqual(36.0, y2, 0.001);

            // By Text (case-insensitive substring)
            Assert.IsTrue(WebVisuInteractionHelper.ResolveVisuElementTarget(
                elems, null, null, "diagnostics", 0, 0, out var m3, out _, out _, out _));
            Assert.AreEqual(11, m3.id);

            // Ambiguous text
            Assert.IsFalse(WebVisuInteractionHelper.ResolveVisuElementTarget(
                elems, null, null, "OK", 0, 0, out _, out _, out _, out string err));
            Assert.Contains("Ambiguous", err);
        }

        [TestMethod]
        public void TestInteractWebVisuValidationAndReadOnlyBlocking()
        {
            // Missing actions
            var r1 = Call("{\"jsonrpc\": \"2.0\", \"id\": 1, \"method\": \"tools/call\", \"params\": {\"name\": \"interact_webvisu\", \"arguments\": {\"actions\": []}}}");
            var res1 = r1["result"] as Dictionary<string, object>;
            Assert.IsTrue(Convert.ToBoolean(res1["isError"]));

            // Read-only mode blocks interact_webvisu
            string prevRo = Environment.GetEnvironmentVariable(McpServer.ReadOnlyEnvVar);
            try
            {
                Environment.SetEnvironmentVariable(McpServer.ReadOnlyEnvVar, "1");
                Assert.IsFalse(McpServer.IsToolAllowedInReadOnlyMode("interact_webvisu", new Dictionary<string, object>(), out _, out _));
                var r2 = Call("{\"jsonrpc\": \"2.0\", \"id\": 2, \"method\": \"tools/call\", \"params\": {\"name\": \"interact_webvisu\", \"arguments\": {\"actions\": [{\"type\": \"wait_ms\", \"ms\": 10}]}}}");
                var res2 = r2["result"] as Dictionary<string, object>;
                Assert.IsTrue(Convert.ToBoolean(res2["isError"]));
            }
            finally
            {
                Environment.SetEnvironmentVariable(McpServer.ReadOnlyEnvVar, prevRo);
            }
        }

        [TestMethod]
        public void TestInteractWebVisuLoopbackClickAndScreenshotIfBrowserInstalled()
        {
            string browser = WebVisuScreenshotHelper.FindChromiumBrowser(null, out _);
            if (string.IsNullOrEmpty(browser))
            {
                Console.WriteLine("    (skipped: no Chromium browser installed)");
                return;
            }

            var tcp = new TcpListener(IPAddress.Loopback, 0);
            tcp.Start();
            int port = ((IPEndPoint)tcp.LocalEndpoint).Port;
            tcp.Stop();

            string prefix = $"http://127.0.0.1:{port}/";
            string html = @"<!DOCTYPE html>
<html>
<head><style>html,body{margin:0;padding:0;background:#000;}#cdsRoot{width:640px;height:480px;position:relative;}canvas{display:block;}</style></head>
<body>
<div id='cdsRoot'><canvas id='cdsCanvas1' width='640' height='480'></canvas></div>
<script>
const c = document.getElementById('cdsCanvas1');
const ctx = c.getContext('2d');
function draw(color) {
  ctx.fillStyle = color; ctx.fillRect(0, 0, 640, 480);
  ctx.fillStyle = '#ffffff'; ctx.fillRect(200, 180, 240, 120);
}
draw('#0044cc');
c.addEventListener('mousedown', () => draw('#cc2200'));
c.addEventListener('click', () => draw('#cc2200'));
</script>
</body></html>";

            var listener = new HttpListener();
            listener.Prefixes.Add(prefix);
            listener.Start();
            var cts = new CancellationTokenSource();
            var serverTask = Task.Run(() =>
            {
                while (!cts.IsCancellationRequested)
                {
                    try
                    {
                        var ctx = listener.GetContext();
                        byte[] buf = Encoding.UTF8.GetBytes(html);
                        ctx.Response.ContentType = "text/html; charset=utf-8";
                        ctx.Response.ContentLength64 = buf.Length;
                        ctx.Response.OutputStream.Write(buf, 0, buf.Length);
                        ctx.Response.Close();
                    }
                    catch { break; }
                }
            });

            string p1 = Path.Combine(Path.GetTempPath(), $"wv_act_before_{Guid.NewGuid():N}.png");
            string p2 = Path.Combine(Path.GetTempPath(), $"wv_act_after_{Guid.NewGuid():N}.png");
            try
            {
                var res = WebVisuInteractionHelper.InteractWebVisu(
                    url: prefix + "index.html",
                    actions: new List<WebVisuActionSpec>
                    {
                        new WebVisuActionSpec { type = "screenshot", outputPath = p1 },
                        new WebVisuActionSpec { type = "click_logical", x = 320, y = 240 },
                        new WebVisuActionSpec { type = "wait_ms", ms = 250 },
                        new WebVisuActionSpec { type = "screenshot", outputPath = p2 }
                    },
                    logicalWidth: 640,
                    logicalHeight: 480,
                    width: 640,
                    height: 480,
                    timeoutMs: 15000,
                    settleMs: 200);

                Assert.IsTrue(res.success, res.message);
                Assert.AreEqual(4, res.completedSteps);
                Assert.IsTrue(File.Exists(p1) && File.Exists(p2));
                Assert.IsTrue(res.steps[0].pixelHash != res.steps[3].pixelHash,
                    $"Expected canvas pixelHash to change after click (before={res.steps[0].pixelHash}, after={res.steps[3].pixelHash})");
            }
            finally
            {
                cts.Cancel();
                try { listener.Stop(); } catch { }
                try { listener.Close(); } catch { }
                try { if (File.Exists(p1)) File.Delete(p1); } catch { }
                try { if (File.Exists(p2)) File.Delete(p2); } catch { }
            }
        }
    }
}
