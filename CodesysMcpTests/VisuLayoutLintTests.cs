using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using CodesysMcp;

namespace CodesysMcpTests
{
    public class VisuLayoutLintTests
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
        public void TestLintVisuLayout_CleanLayoutReturnsZeroIssues()
        {
            var elems = new List<VisuElementInfo>
            {
                new VisuElementInfo { id = 1, name = "Title", type = "label", x = 20, y = 20, width = 300, height = 40, text = "Main" },
                new VisuElementInfo { id = 2, name = "StartBtn", type = "button", x = 20, y = 60, width = 120, height = 40, text = "Start" }, // touching edge only
                new VisuElementInfo { id = 3, name = "StopBtn", type = "button", x = 140, y = 60, width = 120, height = 40, text = "Stop" }  // touching edge only
            };

            var report = CodesysOperations.LintVisuLayout(elems, new VisuLayoutLintOptions
            {
                enabled = true,
                canvasWidth = 1024,
                canvasHeight = 680,
                includeDemoWatermarkZone = true
            });

            Assert.IsTrue(report.clean, "Expected clean layout");
            Assert.AreEqual(3, report.checkedElements);
            Assert.AreEqual(0, report.totalIssues);
            Assert.AreEqual(0, report.outOfBoundsCount);
            Assert.AreEqual(0, report.overlapCount);
            Assert.AreEqual(0, report.reservedZoneCount);
            Assert.AreEqual(1, report.reservedZonesChecked.Count);
        }

        [TestMethod]
        public void TestLintVisuLayout_DetectsOutOfBoundsOnAllEdgesAndPoints()
        {
            var elems = new List<VisuElementInfo>
            {
                new VisuElementInfo { id = 1, name = "NegX", type = "label", x = -10, y = 20, width = 100, height = 30 },
                new VisuElementInfo { id = 2, name = "OverflowRight", type = "button", x = 950, y = 100, width = 120, height = 40 },
                new VisuElementInfo { id = 3, name = "OverflowBottom", type = "label", x = 100, y = 660, width = 100, height = 40 },
                new VisuElementInfo
                {
                    id = 4, name = "BadLine", type = "line",
                    points = new List<int[]> { new[] { 900, 100 }, new[] { 1050, -5 } }
                }
            };

            var report = CodesysOperations.LintVisuLayout(elems, new VisuLayoutLintOptions
            {
                enabled = true,
                canvasWidth = 1024,
                canvasHeight = 680
            });

            Assert.IsFalse(report.clean);
            Assert.AreEqual(4, report.outOfBoundsCount);
            Assert.IsTrue(report.outOfBounds.Any(x => x.element.Contains("NegX") && x.message.Contains("left")));
            Assert.IsTrue(report.outOfBounds.Any(x => x.element.Contains("OverflowRight") && x.message.Contains("right")));
            Assert.IsTrue(report.outOfBounds.Any(x => x.element.Contains("OverflowBottom") && x.message.Contains("bottom")));
            Assert.IsTrue(report.outOfBounds.Any(x => x.element.Contains("BadLine") && x.message.Contains("top") && x.message.Contains("right")));
        }

        [TestMethod]
        public void TestLintVisuLayout_DetectsOverlapsAndExcludesIntentionalContainers()
        {
            var elems = new List<VisuElementInfo>
            {
                // Intentional container frame enclosing two non-overlapping buttons
                new VisuElementInfo { id = 1, name = "BgPanel", type = "rectangle", x = 10, y = 10, width = 400, height = 200, text = "" },
                new VisuElementInfo { id = 2, name = "BtnA", type = "button", x = 30, y = 30, width = 140, height = 40, text = "A" },
                new VisuElementInfo { id = 3, name = "BtnB", type = "button", x = 150, y = 50, width = 140, height = 40, text = "B" }, // overlaps BtnA!
                // Zero-area line should be ignored for overlap checks
                new VisuElementInfo { id = 4, name = "Divider", type = "line", x = 10, y = 45, width = 300, height = 0 }
            };

            var report = CodesysOperations.LintVisuLayout(elems, new VisuLayoutLintOptions
            {
                enabled = true,
                canvasWidth = 1024,
                canvasHeight = 680
            });

            Assert.AreEqual(1, report.overlapCount, "Only BtnA <-> BtnB should be reported as overlapping");
            Assert.IsTrue(report.overlaps[0].element.Contains("BtnA"));
            Assert.IsTrue(report.overlaps[0].otherElement.Contains("BtnB"));
            Assert.AreEqual(20 * 20, report.overlaps[0].overlapArea);
        }

        [TestMethod]
        public void TestLintVisuLayout_DetectsReservedZonesAndDemoWatermarkPreset()
        {
            var elems = new List<VisuElementInfo>
            {
                // Full-canvas background should be ignored for reserved zone check
                new VisuElementInfo { id = 1, name = "RootBg", type = "rectangle", x = 0, y = 0, width = 1024, height = 680 },
                // Status badge colliding with top-right demo watermark (804..1024, 0..48)
                new VisuElementInfo { id = 2, name = "StatusBadge", type = "label", x = 860, y = 10, width = 140, height = 30, text = "OK" },
                // Control colliding with custom footer zone
                new VisuElementInfo { id = 3, name = "FooterBtn", type = "button", x = 200, y = 630, width = 100, height = 40, text = "Next" }
            };

            var report = CodesysOperations.LintVisuLayout(elems, new VisuLayoutLintOptions
            {
                enabled = true,
                canvasWidth = 1024,
                canvasHeight = 680,
                includeDemoWatermarkZone = true,
                reservedZones = new List<VisuReservedZone>
                {
                    new VisuReservedZone { name = "footer_bar", x = 0, y = 640, width = 1024, height = 40 }
                }
            });

            Assert.AreEqual(2, report.reservedZonesChecked.Count);
            Assert.AreEqual(2, report.reservedZoneCount);
            Assert.IsTrue(report.reservedZoneCollisions.Any(c => c.element.Contains("StatusBadge") && c.otherElement == CodesysOperations.DemoWatermarkZoneName));
            Assert.IsTrue(report.reservedZoneCollisions.Any(c => c.element.Contains("FooterBtn") && c.otherElement == "footer_bar"));
        }

        [TestMethod]
        public void TestInspectVisuBindingsXml_ExtractsGeometryAndRunsLayoutLintOffline()
        {
            var controls = new List<VisuControlSpec>
            {
                new VisuControlSpec { type = "label", text = "Header", x = 850, y = 8, width = 160, height = 32 },
                new VisuControlSpec { type = "button", text = "Overflow", x = 960, y = 100, width = 120, height = 40, variable = "PLC_PRG.xStart" }
            };

            string xml = CodesysOperations.BuildNativeVisuXml("LintDemoVisu", 1024, 680, controls);
            string tmp = Path.Combine(Path.GetTempPath(), "visu_lint_test_" + Guid.NewGuid().ToString("N") + ".export");
            try
            {
                File.WriteAllText(tmp, xml);
                var res = CodesysOperations.InspectVisuBindings(
                    xmlPath: tmp,
                    lintOptions: new VisuLayoutLintOptions { enabled = true, includeDemoWatermarkZone = true });

                Assert.IsTrue(res.success, res.message);
                Assert.IsNotNull(res.layoutLint, "layoutLint should be populated when lint=true");
                Assert.AreEqual(1024, res.layoutLint.canvasWidth);
                Assert.AreEqual(680, res.layoutLint.canvasHeight);
                Assert.AreEqual(2, res.layoutLint.checkedElements);
                Assert.AreEqual(1, res.layoutLint.outOfBoundsCount);
                Assert.AreEqual(1, res.layoutLint.reservedZoneCount);
                Assert.IsFalse(res.layoutLint.clean);
            }
            finally
            {
                if (File.Exists(tmp)) File.Delete(tmp);
            }
        }

        [TestMethod]
        public void TestVisuLintSchemaRegistrationAndMcpDispatchOffline()
        {
            var listRes = Call("{\"jsonrpc\": \"2.0\", \"id\": 1, \"method\": \"tools/list\", \"params\": {}}");
            var tools = (listRes["result"] as Dictionary<string, object>)["tools"] as ArrayList;
            foreach (var toolName in new[] { "inspect_visu_bindings", "create_visualization", "edit_visualization" })
            {
                var tool = tools.Cast<Dictionary<string, object>>().FirstOrDefault(t => t["name"]?.ToString() == toolName);
                Assert.IsNotNull(tool, $"Tool '{toolName}' should be registered");
                var props = (tool["inputSchema"] as Dictionary<string, object>)["properties"] as Dictionary<string, object>;
                Assert.IsTrue(props.ContainsKey("lint"), $"{toolName} schema must include 'lint'");
                Assert.IsTrue(props.ContainsKey("canvas_width"), $"{toolName} schema must include 'canvas_width'");
                Assert.IsTrue(props.ContainsKey("canvas_height"), $"{toolName} schema must include 'canvas_height'");
                Assert.IsTrue(props.ContainsKey("include_demo_watermark_zone"), $"{toolName} schema must include 'include_demo_watermark_zone'");
                Assert.IsTrue(props.ContainsKey("reserved_zones"), $"{toolName} schema must include 'reserved_zones'");
            }

            // Offline MCP dispatch check for inspect_visu_bindings with lint=true
            string xml = CodesysOperations.BuildNativeVisuXml("DispatchLint", 800, 600, new List<VisuControlSpec>
            {
                new VisuControlSpec { type = "button", text = "Edge", x = 750, y = 20, width = 100, height = 40 }
            });
            string tmp = Path.Combine(Path.GetTempPath(), "visu_lint_mcp_" + Guid.NewGuid().ToString("N") + ".export");
            try
            {
                File.WriteAllText(tmp, xml);
                string escapedPath = tmp.Replace("\\", "\\\\");
                var callRes = Call(
                    "{\"jsonrpc\": \"2.0\", \"id\": 2, \"method\": \"tools/call\", \"params\": {\"name\": \"inspect_visu_bindings\", \"arguments\": {\"xml_path\": \"" + escapedPath + "\", \"lint\": true, \"reserved_zones\": [\"softplc_demo_watermark\"]}}}");
                var result = callRes["result"] as Dictionary<string, object>;
                var content = result["content"] as ArrayList;
                var payload = _json.Deserialize<Dictionary<string, object>>((content[0] as Dictionary<string, object>)["text"].ToString());
                Assert.IsTrue(Convert.ToBoolean(payload["success"]));
                var lint = payload["layoutLint"] as Dictionary<string, object>;
                Assert.IsNotNull(lint);
                Assert.AreEqual(1, Convert.ToInt32(lint["outOfBoundsCount"]));
                Assert.AreEqual(1, Convert.ToInt32(lint["reservedZoneCount"]));
            }
            finally
            {
                if (File.Exists(tmp)) File.Delete(tmp);
            }
        }
    }
}
