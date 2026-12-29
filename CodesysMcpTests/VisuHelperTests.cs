using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;
using CodesysMcp;

namespace CodesysMcpTests
{
    public class VisuHelperTests
    {
        private readonly McpServer _server = new McpServer();
        private readonly JavaScriptSerializer _json = new JavaScriptSerializer();

        private Dictionary<string, object> Call(string requestJson)
        {
            object res = _server.ProcessJsonRpc(requestJson);
            if (res == null) return null;
            return _json.Deserialize<Dictionary<string, object>>(_json.Serialize(res));
        }

        private bool IsToolError(Dictionary<string, object> res)
        {
            var result = res["result"] as Dictionary<string, object>;
            return result != null && result.ContainsKey("isError") && Convert.ToBoolean(result["isError"]);
        }

        [TestMethod]
        public void TestClassifyVisuTypeGuid()
        {
            Assert.AreEqual("Visualization", CodesysOperations.ClassifyVisuTypeGuid("f18bec89-9fef-401d-9953-2f11739a6808"));
            Assert.AreEqual("Visualization", CodesysOperations.ClassifyVisuTypeGuid("f18bec89-d4a5-40a1-9e58-9f56009d58f4"));
            Assert.AreEqual("Visualization", CodesysOperations.ClassifyVisuTypeGuid("{F18BEC89-D4A5-40A1-9E58-9F56009D58F4}"));
            Assert.AreEqual("VisualizationManager", CodesysOperations.ClassifyVisuTypeGuid("4d3fdb8f-ab50-4c35-9d3a-d4bb9bb9a628"));
            Assert.AreEqual("WebVisu", CodesysOperations.ClassifyVisuTypeGuid("0fdbf158-1ae0-47d9-9269-cd84be308e9d"));
            Assert.AreEqual("TargetVisu", CodesysOperations.ClassifyVisuTypeGuid("bc63f5fa-d286-4786-994e-7b27e4f97bd5"));
            Assert.AreEqual("GlobalTextList", CodesysOperations.ClassifyVisuTypeGuid("63784cbb-9ba0-45e6-9d69-babf3f040511"));
            Assert.AreEqual("GlobalImagePool", CodesysOperations.ClassifyVisuTypeGuid("bb0b9044-714e-4614-ad3e-33cbdf34d16b"));
            Assert.IsNull(CodesysOperations.ClassifyVisuTypeGuid("6f9dac99-8de1-4efc-8465-68ac443b7d08"));
            Assert.IsNull(CodesysOperations.ClassifyVisuTypeGuid(""));
        }

        [TestMethod]
        public void TestParseVisuExportXml_ExtractsBindingsAndStaticTexts()
        {
            string sampleXml = @"<?xml version=""1.0"" encoding=""utf-8""?>
<ExportFile>
  <StructuredView Guid=""{d9b2b2cc-ea99-4c3b-aa42-1e5c49e65b84}"">
    <Single Name=""VisuElems"" Type=""object"">
      <o>
        <v n=""ElementName"">BtnStart</v>
        <v n=""ToggleVariable"">MOTION_PRG.bHmiStart</v>
        <v n=""Text"">Start Press</v>
        <v n=""Invisible"">FALSE</v>
      </o>
      <o>
        <v n=""ElementName"">LblForce</v>
        <v n=""TextVariable"">MOTION_PRG.rDispForce</v>
        <v n=""Text"">%3.1f</v>
        <v n=""Variable"">MOTION_PRG.rDispForce</v>
      </o>
      <o>
        <v n=""ElementName"">IndAlarm</v>
        <v n=""Invisible"">NOT MOTION_PRG.bDispError</v>
        <v n=""Tooltip"">Alarm Indicator</v>
      </o>
    </Single>
  </StructuredView>
</ExportFile>";

            var res = CodesysOperations.ParseVisuExportXml(sampleXml, "Visualization", "sample.export");
            Assert.IsTrue(res.success, res.message);
            Assert.AreEqual(4, res.bindingCount, "Should extract 4 valid variable bindings (ignoring FALSE)");
            Assert.AreEqual(3, res.uniqueVariables.Count, "Should deduplicate MOTION_PRG.rDispForce");
            Assert.IsTrue(res.uniqueVariables.Contains("MOTION_PRG.bHmiStart"));
            Assert.IsTrue(res.uniqueVariables.Contains("MOTION_PRG.rDispForce"));
            Assert.IsTrue(res.uniqueVariables.Contains("NOT MOTION_PRG.bDispError"));
            Assert.IsTrue(res.staticTexts.Contains("Start Press"));
            Assert.IsTrue(res.staticTexts.Contains("Alarm Indicator"));
            Assert.IsFalse(res.staticTexts.Contains("%3.1f"), "Pure format specifiers should be excluded from static texts");
        }

        [TestMethod]
        public void TestParseVisuExportXml_HandlesInvalidXmlGracefully()
        {
            var emptyRes = CodesysOperations.ParseVisuExportXml("");
            Assert.IsFalse(emptyRes.success);

            var badRes = CodesysOperations.ParseVisuExportXml("<broken><xml>");
            Assert.IsFalse(badRes.success);
            Assert.Contains("Invalid Visu XML", badRes.message);
        }

        [TestMethod]
        public void TestInspectVisuBindingsOfflineWithXmlFile()
        {
            string tempXml = Path.Combine(Path.GetTempPath(), "cds_visu_test_" + Guid.NewGuid().ToString("N") + ".export");
            try
            {
                File.WriteAllText(tempXml, "<ExportFile><o><v n=\"ElementName\">LedRun</v><v n=\"Variable\">GVL.bRunning</v><v n=\"Text\">Running</v></o></ExportFile>");
                var raw = Call("{\"jsonrpc\":\"2.0\",\"id\":99,\"method\":\"tools/call\",\"params\":{\"name\":\"inspect_visu_bindings\",\"arguments\":{\"xml_path\":\"" + tempXml.Replace("\\", "\\\\") + "\"}}}");
                Assert.IsFalse(IsToolError(raw));
                var result = raw["result"] as Dictionary<string, object>;
                var content = result["content"] as ArrayList;
                var first = content[0] as Dictionary<string, object>;
                var payload = _json.Deserialize<Dictionary<string, object>>(first["text"].ToString());
                Assert.IsTrue(Convert.ToBoolean(payload["success"]));
                Assert.AreEqual(1, Convert.ToInt32(payload["bindingCount"]));
            }
            finally
            {
                if (File.Exists(tempXml)) { try { File.Delete(tempXml); } catch { } }
            }
        }

        [TestMethod]
        public void TestParseVisuExportXml_SupportsSingleNameFormat()
        {
            string xml = @"<ExportFile>
  <StructuredView Guid=""{d9b2b2cc-ea99-4c3b-aa42-1e5c49e65b84}"">
    <Single Type=""{6198ad31-4b98-445c-927f-3258a0e82fe3}"">
      <Single Name=""Name"" Type=""string"">BtnJog</Single>
      <Single Name=""Variable"" Type=""string"">MOTION_PRG.rDispPos</Single>
      <Single Name=""Text"" Type=""string"">Servo Press</Single>
    </Single>
  </StructuredView>
</ExportFile>";

            var res = CodesysOperations.ParseVisuExportXml(xml, "MainVisu", "main.export");
            Assert.IsTrue(res.success, res.message);
            Assert.AreEqual(1, res.bindingCount);
            Assert.IsTrue(res.uniqueVariables.Contains("MOTION_PRG.rDispPos"));
            Assert.AreEqual("BtnJog", res.bindings[0].elementHint);
            Assert.IsTrue(res.staticTexts.Contains("Servo Press"));
        }

        [TestMethod]
        public void TestParseVisuExportXml_SupportsNativeVisualElementList()
        {
            string xml = @"<ExportFile>
  <StructuredView Guid=""{d9b2b2cc-ea99-4c3b-aa42-1e5c49e65b84}"">
    <List Name=""VisualElementList"" Type=""{ef9d0b20-c96e-48db-b361-2ded4063150e}"">
      <Single Type=""{f86c2928-8614-4cca-824b-e819ac4d58c4}"">
        <Array Name=""ConfiguredComplexInputs"" Type=""{1de566f6-72a7-494c-9353-9a418172c96e}"">
          <Single Type=""{1de566f6-72a7-494c-9353-9a418172c96e}"">
            <List Name=""VisualElemMemberList"">
              <Single Type=""{c694e3a2-5c0b-4177-ab35-cb06bd5a6a02}"">
                <Single Name=""Id"" Type=""long"">1186196937</Single>
                <Single Name=""Value"" Type=""string"">PRG_ServoPressMain.xStartCmd</Single>
              </Single>
            </List>
          </Single>
        </Array>
        <List Name=""VisualElemMemberList"">
          <Single Type=""{c694e3a2-5c0b-4177-ab35-cb06bd5a6a02}"">
            <Single Name=""Id"" Type=""long"">1225741287</Single>
            <Single Name=""Value"" Type=""string"">VISU_ST_STYLE</Single>
          </Single>
          <Single Type=""{c694e3a2-5c0b-4177-ab35-cb06bd5a6a02}"">
            <Single Name=""Id"" Type=""long"">2340015797</Single>
            <Single Name=""Value"" Type=""string"">HCENTER</Single>
          </Single>
          <Single Type=""{c694e3a2-5c0b-4177-ab35-cb06bd5a6a02}"">
            <Single Name=""Id"" Type=""long"">1603690730</Single>
            <Single Name=""Value"" Type=""string"">Arial</Single>
          </Single>
          <Single Type=""{c694e3a2-5c0b-4177-ab35-cb06bd5a6a02}"">
            <Single Name=""Id"" Type=""long"">1999528970</Single>
            <Single Name=""Value"" Type=""string"">&lt;toggle/tap variable&gt;</Single>
          </Single>
          <Single Type=""{c694e3a2-5c0b-4177-ab35-cb06bd5a6a02}"">
            <Single Name=""Id"" Type=""long"">390574330</Single>
            <Single Name=""Value"" Type=""string"">xStartCmd</Single>
          </Single>
        </List>
        <Single Name=""VisualElementName"" Type=""string"">Rectangle</Single>
        <Single Name=""VisualElementIdentifier"" Type=""string"">GenElemInst_7</Single>
      </Single>
      <Single Type=""{f86c2928-8614-4cca-824b-e819ac4d58c4}"">
        <List Name=""VisualElemMemberList"">
          <Single Type=""{c694e3a2-5c0b-4177-ab35-cb06bd5a6a02}"">
            <Single Name=""Id"" Type=""long"">1857479516</Single>
            <Single Name=""Value"" Type=""string"">PRG_ServoPressMain.fbEval.sWindowsJson</Single>
          </Single>
          <Single Type=""{c694e3a2-5c0b-4177-ab35-cb06bd5a6a02}"">
            <Single Name=""Id"" Type=""long"">2477733581</Single>
            <Single Name=""Value"" Type=""string"">PRG_ServoPressMain.iSimPreset</Single>
          </Single>
          <Single Type=""{c694e3a2-5c0b-4177-ab35-cb06bd5a6a02}"">
            <Single Name=""Id"" Type=""long"">390574330</Single>
            <Single Name=""Value"" Type=""string"">iSimPreset:%d</Single>
          </Single>
        </List>
        <Single Name=""VisualElementName"" Type=""string"">Rectangle</Single>
        <Single Name=""VisualElementIdentifier"" Type=""string"">GenElemInst_8</Single>
      </Single>
    </List>
  </StructuredView>
</ExportFile>";

            var res = CodesysOperations.ParseVisuExportXml(xml, "Visualization", "real.export");
            Assert.IsTrue(res.success, res.message);
            Assert.AreEqual(2, res.elementCount, "Should count 2 native visual elements");
            Assert.AreEqual(3, res.bindingCount, "Should extract ToggleVariable, Member_1857479516, and TextVariable");
            Assert.IsTrue(res.uniqueVariables.Contains("PRG_ServoPressMain.xStartCmd"));
            Assert.IsTrue(res.uniqueVariables.Contains("PRG_ServoPressMain.fbEval.sWindowsJson"));
            Assert.IsTrue(res.uniqueVariables.Contains("PRG_ServoPressMain.iSimPreset"));
            Assert.IsTrue(res.staticTexts.Contains("xStartCmd"));
            Assert.IsTrue(res.staticTexts.Contains("iSimPreset:%d"));
        }

        [TestMethod]
        public void TestResolveVisuExportRecursive()
        {
            const string visuMgrGuid = "4d3fdb8f-ab50-4c35-9d3a-d4bb9bb9a628";
            const string visuLeafGuid = "f18bec89-d4a5-40a1-9e58-9f56009d58f4";

            Assert.IsTrue(CodesysOperations.ResolveVisuExportRecursive(visuMgrGuid, false, null), "VisualizationManager should default to recursive=true");
            Assert.IsTrue(CodesysOperations.ResolveVisuExportRecursive(visuLeafGuid, true, null), "Objects with children should default to recursive=true");
            Assert.IsFalse(CodesysOperations.ResolveVisuExportRecursive(visuLeafGuid, false, null), "Leaf Visualization with no children should default to recursive=false");
            Assert.IsFalse(CodesysOperations.ResolveVisuExportRecursive(visuMgrGuid, true, false), "Explicit recursive=false must be respected");
            Assert.IsTrue(CodesysOperations.ResolveVisuExportRecursive(visuLeafGuid, false, true), "Explicit recursive=true must be respected");
        }

        [TestMethod]
        public void TestBuildNativeVisuXml_RoundtripWithParser()
        {
            var controls = new List<VisuControlSpec>
            {
                new VisuControlSpec { type = "label", text = "Counter Control Panel", x = 40, y = 30, width = 420, height = 45 },
                new VisuControlSpec { type = "display", text = "Status: %s", variable = "PLC_PRG.sStatus", x = 40, y = 95, width = 420, height = 45 },
                new VisuControlSpec { type = "display", text = "Counter: %d", variable = "PLC_PRG.diCounter", x = 40, y = 155, width = 420, height = 60 },
                new VisuControlSpec { type = "toggle_button", text = "Start / Stop", variable = "PLC_PRG.xStart", x = 40, y = 235, width = 200, height = 50 },
                new VisuControlSpec { type = "toggle_button", text = "Reset", variable = "PLC_PRG.xReset", x = 260, y = 235, width = 200, height = 50 }
            };

            string xml = CodesysOperations.BuildNativeVisuXml("VisuCounter", 800, 600, controls);
            var parsed = CodesysOperations.ParseVisuExportXml(xml, "VisuCounter", "generated.export");
            Assert.IsTrue(parsed.success, parsed.message);
            Assert.AreEqual(5, parsed.elementCount);
            Assert.AreEqual(4, parsed.bindingCount);
            Assert.IsTrue(parsed.uniqueVariables.Contains("PLC_PRG.sStatus"));
            Assert.IsTrue(parsed.uniqueVariables.Contains("PLC_PRG.diCounter"));
            Assert.IsTrue(parsed.uniqueVariables.Contains("PLC_PRG.xStart"));
            Assert.IsTrue(parsed.uniqueVariables.Contains("PLC_PRG.xReset"));
            Assert.IsTrue(parsed.staticTexts.Contains("Counter Control Panel"));
            Assert.IsTrue(parsed.staticTexts.Contains("Start / Stop"));
            Assert.IsTrue(parsed.staticTexts.Contains("Reset"));
        }

        [TestMethod]
        public void TestCreateProjectAndVisuValidation()
        {
            var preset = CodesysOperations.ResolveDevicePreset("control_win_x64", null, null, null, "3.5.22.20");
            Assert.AreEqual(4096, preset.deviceType);
            Assert.AreEqual("0000 0004", preset.deviceId);
            Assert.AreEqual("3.5.22.20", preset.deviceVersion);

            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":10,\"method\":\"tools/call\",\"params\":{\"name\":\"create_project\",\"arguments\":{}}}")));
            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":11,\"method\":\"tools/call\",\"params\":{\"name\":\"create_visualization\",\"arguments\":{}}}")));
        }

        [TestMethod]
        public void TestVisuToolValidation()
        {
            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/call\",\"params\":{\"name\":\"export_visu_xml\",\"arguments\":{}}}")));
            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":2,\"method\":\"tools/call\",\"params\":{\"name\":\"inspect_visu_bindings\",\"arguments\":{}}}")));
            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":3,\"method\":\"tools/call\",\"params\":{\"name\":\"import_visu_xml\",\"arguments\":{}}}")));
        }

        [TestMethod]
        public void TestResolveNativeVisuControlMappings()
        {
            var btn = CodesysOperations.ResolveNativeVisuControl("button");
            Assert.AreEqual("Button", btn.EnumName);
            Assert.AreEqual("VisuFbElemButton", btn.RepositoryTypeName);

            var toggleBtn = CodesysOperations.ResolveNativeVisuControl("toggle_button");
            Assert.AreEqual("Button", toggleBtn.EnumName);
            Assert.AreEqual("toggle", toggleBtn.DefaultAction);

            var lbl = CodesysOperations.ResolveNativeVisuControl("label");
            Assert.IsNull(lbl.EnumName);
            Assert.AreEqual("VisuFbLabel", lbl.RepositoryTypeName);
            Assert.AreEqual("Rectangle", lbl.FallbackEnumName);

            var tf = CodesysOperations.ResolveNativeVisuControl("textfield");
            Assert.IsNull(tf.EnumName);
            Assert.AreEqual("VisuFbElemTextfield", tf.RepositoryTypeName);

            var disp = CodesysOperations.ResolveNativeVisuControl("display");
            Assert.AreEqual("VisuFbElemTextfield", disp.RepositoryTypeName);

            var lamp = CodesysOperations.ResolveNativeVisuControl("lamp");
            Assert.AreEqual("Lamp", lamp.EnumName);
            Assert.IsTrue(lamp.UsesValueVariable);

            Assert.AreEqual("PushSwitch", CodesysOperations.ResolveNativeVisuControl("push_switch").EnumName);
            Assert.AreEqual("PushSwitchLed", CodesysOperations.ResolveNativeVisuControl("push_switch_led").EnumName);
            Assert.AreEqual("RockerSwitch", CodesysOperations.ResolveNativeVisuControl("rocker_switch").EnumName);
            Assert.AreEqual("PowerSwitch", CodesysOperations.ResolveNativeVisuControl("power_switch").EnumName);
            Assert.AreEqual("Rectangle", CodesysOperations.ResolveNativeVisuControl("rectangle").EnumName);
            Assert.AreEqual("RoundedRectangle", CodesysOperations.ResolveNativeVisuControl("rounded_rectangle").EnumName);
            Assert.AreEqual("Ellipse", CodesysOperations.ResolveNativeVisuControl("ellipse").EnumName);
            Assert.AreEqual("Line", CodesysOperations.ResolveNativeVisuControl("line").EnumName);
            Assert.AreEqual("Polygon", CodesysOperations.ResolveNativeVisuControl("polygon").EnumName);
            Assert.AreEqual("Polyline", CodesysOperations.ResolveNativeVisuControl("polyline").EnumName);
            Assert.AreEqual("BezierCurve", CodesysOperations.ResolveNativeVisuControl("bezier_curve").EnumName);
            Assert.AreEqual("VisuFbElemBarDisplay", CodesysOperations.ResolveNativeVisuControl("bar_display").RepositoryTypeName);
            Assert.AreEqual("VisuFbProgressBar", CodesysOperations.ResolveNativeVisuControl("progress_bar").RepositoryTypeName);
            Assert.AreEqual("VisuFbCheckbox", CodesysOperations.ResolveNativeVisuControl("checkbox").RepositoryTypeName);
            Assert.AreEqual("VisuFbElemSlider", CodesysOperations.ResolveNativeVisuControl("slider").RepositoryTypeName);
            Assert.AreEqual("VisuFbElemMeter", CodesysOperations.ResolveNativeVisuControl("meter").RepositoryTypeName);
            Assert.AreEqual("VisuFbElemMeter90", CodesysOperations.ResolveNativeVisuControl("meter_90").RepositoryTypeName);
            Assert.AreEqual("VisuFbElemMeter180", CodesysOperations.ResolveNativeVisuControl("meter_180").RepositoryTypeName);
            Assert.AreEqual("VisuFbElemMeter360", CodesysOperations.ResolveNativeVisuControl("meter_360").RepositoryTypeName);
            Assert.AreEqual("VisuFbElemPotentiometer", CodesysOperations.ResolveNativeVisuControl("potentiometer").RepositoryTypeName);
            Assert.AreEqual("VisuFbElemPotentiometer360", CodesysOperations.ResolveNativeVisuControl("potentiometer_360").RepositoryTypeName);
            Assert.AreEqual("VisuFbElemSpinControl", CodesysOperations.ResolveNativeVisuControl("spin_control").RepositoryTypeName);
            Assert.AreEqual("VisuFbComboBoxInteger", CodesysOperations.ResolveNativeVisuControl("combo_box").RepositoryTypeName);
            Assert.AreEqual("VisuFbComboBoxArray", CodesysOperations.ResolveNativeVisuControl("combo_box_array").RepositoryTypeName);
            Assert.AreEqual("VisuFbRadioButton", CodesysOperations.ResolveNativeVisuControl("radio_button").RepositoryTypeName);
            Assert.AreEqual("Frame", CodesysOperations.ResolveNativeVisuControl("frame").EnumName);
            Assert.AreEqual("VisuFbElemTable", CodesysOperations.ResolveNativeVisuControl("table").RepositoryTypeName);
            Assert.AreEqual("VisuFbElemTrend", CodesysOperations.ResolveNativeVisuControl("trend").RepositoryTypeName);
            var rawClock = CodesysOperations.ResolveNativeVisuControl("VisuFbAnalogClockElement");
            Assert.AreEqual("VisuFbAnalogClockElement", rawClock.RepositoryTypeName);
            Assert.IsNull(rawClock.EnumName);
            Assert.AreEqual("VisuFbWebBrowser", CodesysOperations.ResolveNativeVisuControl("VisuFbWebBrowser").RepositoryTypeName);
            Assert.AreEqual("Rectangle", CodesysOperations.ResolveNativeVisuControl("unknown_widget").EnumName);
        }

        [TestMethod]
        public void TestParseVisuBindingsNativeButtonAndLamp()
        {
            const string xml = @"<ExportFile>
  <StructuredView>
    <List Name=""VisualElementList"">
      <Single Type=""{f86c2928-8614-4cca-824b-e819ac4d58c4}"">
        <List Name=""VisualElemMemberList"">
          <Single Type=""{c694e3a2-5c0b-4177-ab35-cb06bd5a6a02}"">
            <Single Name=""Id"" Type=""long"">390574330</Single>
            <Single Name=""Value"" Type=""string"">Start / Stop</Single>
          </Single>
          <Single Type=""{c694e3a2-5c0b-4177-ab35-cb06bd5a6a02}"">
            <Single Name=""Id"" Type=""long"">1186196937</Single>
            <Single Name=""Value"" Type=""string"">PLC_PRG.xStart</Single>
          </Single>
        </List>
        <Single Name=""VisualElementName"" Type=""string"">Button</Single>
        <Single Name=""VisualElementIdentifier"" Type=""string"">GenElemInst_1</Single>
      </Single>
      <Single Type=""{f86c2928-8614-4cca-824b-e819ac4d58c4}"">
        <List Name=""VisualElemMemberList"">
          <Single Type=""{c694e3a2-5c0b-4177-ab35-cb06bd5a6a02}"">
            <Single Name=""Id"" Type=""long"">122825614</Single>
            <Single Name=""Value"" Type=""string"">PLC_PRG.xStart</Single>
          </Single>
        </List>
        <Single Name=""VisualElementName"" Type=""string"">Lamp</Single>
        <Single Name=""VisualElementIdentifier"" Type=""string"">GenElemInst_2</Single>
      </Single>
      <Single Type=""{f86c2928-8614-4cca-824b-e819ac4d58c4}"">
        <List Name=""VisualElemMemberList"">
          <Single Type=""{c694e3a2-5c0b-4177-ab35-cb06bd5a6a02}"">
            <Single Name=""Id"" Type=""long"">390574330</Single>
            <Single Name=""Value"" Type=""string"">Counter: %d</Single>
          </Single>
          <Single Type=""{c694e3a2-5c0b-4177-ab35-cb06bd5a6a02}"">
            <Single Name=""Id"" Type=""long"">2477733581</Single>
            <Single Name=""Value"" Type=""string"">PLC_PRG.diCounter</Single>
          </Single>
        </List>
        <Single Name=""VisualElementName"" Type=""string"">Textfield</Single>
        <Single Name=""VisualElementIdentifier"" Type=""string"">GenElemInst_3</Single>
      </Single>
      <Single Type=""{f86c2928-8614-4cca-824b-e819ac4d58c4}"">
        <Single Name=""STSnippet"" Type=""string"">PLC_PRG.xReset := TRUE;</Single>
        <Single Name=""VisualElementName"" Type=""string"">Button</Single>
        <Single Name=""VisualElementIdentifier"" Type=""string"">GenElemInst_4</Single>
      </Single>
    </List>
  </StructuredView>
</ExportFile>";

            var res = CodesysOperations.ParseVisuExportXml(xml, "VisuCounter", "native.export");
            Assert.IsTrue(res.success, res.message);
            Assert.AreEqual(4, res.elementCount);
            Assert.AreEqual(4, res.bindingCount);
            Assert.IsTrue(res.uniqueVariables.Contains("PLC_PRG.xStart"));
            Assert.IsTrue(res.uniqueVariables.Contains("PLC_PRG.diCounter"));
            Assert.IsTrue(res.uniqueVariables.Contains("PLC_PRG.xReset"));
            Assert.IsTrue(res.bindings.Exists(b => b.elementHint == "GenElemInst_1 (Button)"));
            Assert.IsTrue(res.bindings.Exists(b => b.elementHint == "GenElemInst_2 (Lamp)"));
            Assert.IsTrue(res.bindings.Exists(b => b.elementHint == "GenElemInst_3 (Textfield)"));
            Assert.IsTrue(res.bindings.Exists(b => b.propertyName == "STSnippet" && b.expression == "PLC_PRG.xReset"));
        }

        [TestMethod]
        [STAThread]
        public void TestScriptDriverVisualizationContractIfInstalled()
        {
            string[] candidateRoots =
            {
                @"C:\Program Files (x86)\CODESYS 3.5.20.50\CODESYS",
                @"C:\Program Files\CODESYS 3.5.22.20\CODESYS"
            };

            int checkedCount = 0;
            foreach (var root in candidateRoots)
            {
                if (!System.IO.Directory.Exists(root)) continue;
                var sdvFiles = System.IO.Directory.GetFiles(root, "ScriptDriverVisualization.plugin.dll", System.IO.SearchOption.AllDirectories);
                var veFiles = System.IO.Directory.GetFiles(root, "VisualElem.plugin.dll", System.IO.SearchOption.AllDirectories);
                if (sdvFiles.Length == 0 || veFiles.Length == 0) continue;

                var index = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var dll in System.IO.Directory.GetFiles(root, "*.dll", System.IO.SearchOption.AllDirectories))
                {
                    string key = System.IO.Path.GetFileNameWithoutExtension(dll);
                    if (!index.ContainsKey(key)) index[key] = dll;
                }

                ResolveEventHandler resolver = (s, e) =>
                {
                    string name = new System.Reflection.AssemblyName(e.Name).Name;
                    if (index.TryGetValue(name, out string p)) return System.Reflection.Assembly.LoadFrom(p);
                    if (index.TryGetValue(name + ".plugin", out string pp)) return System.Reflection.Assembly.LoadFrom(pp);
                    return null;
                };

                AppDomain.CurrentDomain.AssemblyResolve += resolver;
                try
                {
                    var sdvAsm = System.Reflection.Assembly.LoadFrom(sdvFiles[0]);
                    var veAsm = System.Reflection.Assembly.LoadFrom(veFiles[0]);

                    var enumType = sdvAsm.GetType("_3S.CoDeSys.ScriptDriverVisualization.VisualObject.VisualElementType", true);
                    var enumNames = Enum.GetNames(enumType);
                    foreach (var required in new[] { "Button", "Lamp", "PushSwitch", "RockerSwitch", "PowerSwitch", "Rectangle", "RoundedRectangle", "Ellipse" })
                    {
                        Assert.IsTrue(Array.IndexOf(enumNames, required) >= 0, $"Missing VisualElementType.{required} in {root}");
                    }

                    var containerType = sdvAsm.GetType("_3S.CoDeSys.ScriptDriverVisualization.VisualObject.IScriptVisualObjectContainer", true);
                    Assert.IsNotNull(containerType.GetMethod("create_visualobject", new[] { typeof(string) }));

                    var visuObjType = sdvAsm.GetType("_3S.CoDeSys.ScriptDriverVisualization.VisualObject.IScriptVisualObject", true);
                    Assert.IsNotNull(visuObjType.GetProperty("visual_element_list"));

                    var elemListType = sdvAsm.GetType("_3S.CoDeSys.ScriptDriverVisualization.VisualObject.IScriptVisualElementList", true);
                    Assert.IsNotNull(elemListType.GetMethod("add_element", new[] { enumType }));
                    Assert.IsNotNull(elemListType.GetMethod("remove_id", new[] { typeof(int) }));

                    var elemListImpl = sdvAsm.GetType("_3S.CoDeSys.ScriptDriverVisualization.VisualObject.ScriptVisualElementList", true);
                    Assert.IsNotNull(elemListImpl.GetMethod("__len__", Type.EmptyTypes));
                    Assert.IsNotNull(elemListImpl.GetMethod("get_Item", new[] { typeof(int) }));

                    var elemType = sdvAsm.GetType("_3S.CoDeSys.ScriptDriverVisualization.VisualObject.IScriptVisualElement", true);
                    Assert.IsNotNull(elemType.GetMethod("get_id", Type.EmptyTypes));
                    Assert.IsNotNull(elemType.GetMethod("get_property", new[] { typeof(string) }));
                    Assert.IsNotNull(elemType.GetMethod("set_property", new[] { typeof(string), typeof(object) }));
                    Assert.IsNotNull(elemType.GetMethod("get_ReadOnlyElement", Type.EmptyTypes));

                    var icImpl = veAsm.GetType("_3S.CoDeSys.VisualElem.InputConfigurationImpl", true);
                    Assert.IsTrue(Array.Exists(icImpl.GetMethods(), m => m.Name == "SetInputActions" && m.GetParameters().Length == 2),
                        $"Missing InputConfigurationImpl.SetInputActions in {root}");

                    var factoryType = sdvAsm.GetType("_3S.CoDeSys.ScriptDriverVisualization.VisualObject.ScriptInputActionFactory", true);
                    Assert.IsNotNull(factoryType.GetMethod("create_execute_st_code", new[] { typeof(string) }));
                    Assert.IsNotNull(Array.Find(factoryType.GetMethods(), m => m.Name == "create_change_shown_visualization" && m.GetParameters().Length == 2));
                    Assert.IsNotNull(Array.Find(factoryType.GetMethods(), m => m.Name == "create_open_dialog" && m.GetParameters().Length == 7));
                    Assert.IsNotNull(Array.Find(factoryType.GetMethods(), m => m.Name == "create_close_dialog" && m.GetParameters().Length == 2));
                    Assert.IsNotNull(visuObjType.GetMethod("create_frame_reference", new[] { typeof(string) }));
                    Assert.IsNotNull(Array.Find(elemType.GetMethods(), m => m.Name == "set_frame_references" && m.GetParameters().Length == 1));

                    var creatorFactory = veAsm.GetType("_3S.CoDeSys.VisualElem.ElementCreation.VisualElemCreatorFactory", true);
                    Assert.IsNotNull(creatorFactory.GetMethod("CreateInstance", new[] { typeof(string) }));

                    var genericElem = veAsm.GetType("_3S.CoDeSys.VisualElem.GenericVisualElem", true);
                    var initData = veAsm.GetType("_3S.CoDeSys.VisualElem.VisualElemInitDataWithRepository", true);
                    var initDataIface = initData.GetInterface("_3S.CoDeSys.VisualElem.IVisualElemInitData");
                    Assert.IsNotNull(initDataIface, $"Missing IVisualElemInitData interface on VisualElemInitDataWithRepository in {root}");
                    Assert.IsNotNull(genericElem.GetMethod("Init", new[] { initDataIface }));
                    Assert.IsTrue(Array.Exists(initData.GetConstructors(), c => c.GetParameters().Length == 5),
                        $"Missing 5-arg VisualElemInitDataWithRepository ctor in {root}");

                    Assert.IsNotNull(genericElem.GetProperty("Points"), $"Missing GenericVisualElem.Points in {root}");
                    Assert.IsNotNull(genericElem.GetProperty("RectangleType"), $"Missing GenericVisualElem.RectangleType in {root}");
                    Assert.IsNotNull(genericElem.GetMethod("SetRect", new[] { typeof(int), typeof(int), typeof(int), typeof(int) }));
                    Assert.IsNotNull(genericElem.GetMethod("Offset", new[] { typeof(int), typeof(int) }));
                    Assert.IsNotNull(genericElem.GetMethod("GetSurroundingRect", new[] { typeof(System.Drawing.Rectangle).MakeByRefType() }));

                    checkedCount++;
                }
                finally
                {
                    AppDomain.CurrentDomain.AssemblyResolve -= resolver;
                }
            }

            if (checkedCount == 0)
            {
                Console.WriteLine("[SKIP] No local CODESYS 3.5.20.50 / 3.5.22.20 installation found.");
            }
        }

        [TestMethod]
        public void TestNormalizeVisuColorExpression()
        {
            Assert.AreEqual("16#FF0091DC", CodesysOperations.NormalizeVisuColorExpression("rgb(0, 145, 220)"));
            Assert.AreEqual("16#FFDC2626", CodesysOperations.NormalizeVisuColorExpression("RGB(220,38,38)"));
            Assert.AreEqual("16#80DC2626", CodesysOperations.NormalizeVisuColorExpression("rgba(220, 38, 38, 128)"));
            Assert.AreEqual("16#FF0091DC", CodesysOperations.NormalizeVisuColorExpression("#0091dc"));
            Assert.AreEqual("16#80DC2626", CodesysOperations.NormalizeVisuColorExpression("#80dc2626"));
            Assert.AreEqual("16#FFDC2626", CodesysOperations.NormalizeVisuColorExpression("16#FFDC2626"));
            Assert.AreEqual("PLC_PRG.dwRunColor", CodesysOperations.NormalizeVisuColorExpression("PLC_PRG.dwRunColor"));
            Assert.IsNull(CodesysOperations.NormalizeVisuColorExpression(null));
            Assert.IsNull(CodesysOperations.NormalizeVisuColorExpression("   "));
        }

        [TestMethod]
        public void TestTryParseStaticVisuColor()
        {
            System.Drawing.Color c;
            Assert.IsTrue(CodesysOperations.TryParseStaticVisuColor("rgb(0, 145, 220)", out c));
            Assert.AreEqual(255, c.A);
            Assert.AreEqual(0, c.R);
            Assert.AreEqual(145, c.G);
            Assert.AreEqual(220, c.B);

            Assert.IsTrue(CodesysOperations.TryParseStaticVisuColor("rgba(220, 38, 38, 128)", out c));
            Assert.AreEqual(128, c.A);
            Assert.AreEqual(220, c.R);
            Assert.AreEqual(38, c.G);
            Assert.AreEqual(38, c.B);

            Assert.IsTrue(CodesysOperations.TryParseStaticVisuColor("#0091dc", out c));
            Assert.AreEqual(255, c.A);
            Assert.AreEqual(0, c.R);
            Assert.AreEqual(145, c.G);
            Assert.AreEqual(220, c.B);

            Assert.IsTrue(CodesysOperations.TryParseStaticVisuColor("16#80DC2626", out c));
            Assert.AreEqual(128, c.A);
            Assert.AreEqual(220, c.R);
            Assert.AreEqual(38, c.G);
            Assert.AreEqual(38, c.B);

            Assert.IsFalse(CodesysOperations.TryParseStaticVisuColor("PLC_PRG.dwRunColor", out c));
            Assert.IsFalse(CodesysOperations.TryParseStaticVisuColor("   ", out c));
            Assert.IsFalse(CodesysOperations.TryParseStaticVisuColor(null, out c));
        }

        [TestMethod]
        public void TestIsSameDeviceIdentification()
        {
            Assert.IsTrue(CodesysOperations.IsSameDeviceIdentification(4096, "0000 0004", "3.5.22.20", 4096, "0000 0004", "3.5.22.20"));
            Assert.IsTrue(CodesysOperations.IsSameDeviceIdentification(4096, " 0000 0004 ", "3.5.22.20", 4096, "0000 0004", " 3.5.22.20 "));
            Assert.IsFalse(CodesysOperations.IsSameDeviceIdentification(4096, "0000 0002", "3.5.22.20", 4096, "0000 0004", "3.5.22.20"));
            Assert.IsFalse(CodesysOperations.IsSameDeviceIdentification(4096, "0000 0004", "3.5.20.50", 4096, "0000 0004", "3.5.22.20"));
            Assert.IsFalse(CodesysOperations.IsSameDeviceIdentification(4095, "0000 0004", "3.5.22.20", 4096, "0000 0004", "3.5.22.20"));
        }

        [TestMethod]
        public void TestNextMcpElemIndex()
        {
            Assert.AreEqual(1, CodesysOperations.NextMcpElemIndex(null));
            Assert.AreEqual(1, CodesysOperations.NextMcpElemIndex(new string[0]));
            Assert.AreEqual(1, CodesysOperations.NextMcpElemIndex(new[] { "GenElemInst_1", "GenElemInst_9" }));
            Assert.AreEqual(13, CodesysOperations.NextMcpElemIndex(new[] { "McpElem_3", "mcpelem_12", "GenElemInst_50", "McpElem_bad" }));
        }

        [TestMethod]
        public void TestResolveVisuElementSelector()
        {
            var list = new List<VisuElementInfo>
            {
                new VisuElementInfo { index = 0, id = 10, name = "McpElem_1", type = "Button", text = "Start" },
                new VisuElementInfo { index = 1, id = 20, name = "McpElem_2", type = "Lamp", text = "Run" },
                new VisuElementInfo { index = 2, id = 30, name = "DupName", type = "Label", text = "A" },
                new VisuElementInfo { index = 3, id = 40, name = "DupName", type = "Label", text = "B" }
            };

            string err;
            var hitId = CodesysOperations.ResolveVisuElementSelector(list, new VisuElementPatch { op = "update", id = 20 }, out err);
            Assert.IsNotNull(hitId);
            Assert.AreEqual("McpElem_2", hitId.name);

            var hitName = CodesysOperations.ResolveVisuElementSelector(list, new VisuElementPatch { op = "update", name = "mcpelem_1" }, out err);
            Assert.IsNotNull(hitName);
            Assert.AreEqual(10, hitName.id);

            var hitIdx = CodesysOperations.ResolveVisuElementSelector(list, new VisuElementPatch { op = "delete", index = 1 }, out err);
            Assert.IsNotNull(hitIdx);
            Assert.AreEqual(20, hitIdx.id);

            var missId = CodesysOperations.ResolveVisuElementSelector(list, new VisuElementPatch { op = "update", id = 999 }, out err);
            Assert.IsNull(missId);
            Assert.IsTrue(err.Contains("999"));

            var ambig = CodesysOperations.ResolveVisuElementSelector(list, new VisuElementPatch { op = "delete", name = "DupName" }, out err);
            Assert.IsNull(ambig);
            Assert.IsTrue(err.Contains("Ambiguous"));

            var noSel = CodesysOperations.ResolveVisuElementSelector(list, new VisuElementPatch { op = "update" }, out err);
            Assert.IsNull(noSel);
            Assert.IsTrue(err.Contains("selector"));

            var oob = CodesysOperations.ResolveVisuElementSelector(list, new VisuElementPatch { op = "delete", index = 9 }, out err);
            Assert.IsNull(oob);
            Assert.IsTrue(err.Contains("out of range"));
        }

        [TestMethod]
        public void TestEditVisualizationValidation()
        {
            bool threwEmpty = false;
            try { CodesysOperations.EditVisualization("  "); }
            catch (ArgumentException) { threwEmpty = true; }
            Assert.IsTrue(threwEmpty, "Empty visu_name should throw ArgumentException");

            bool threwBadOp = false;
            try { CodesysOperations.EditVisualization("Visu1", new List<VisuElementPatch> { new VisuElementPatch { op = "bogus" } }); }
            catch (ArgumentException) { threwBadOp = true; }
            Assert.IsTrue(threwBadOp, "Invalid op should throw ArgumentException");

            bool threwNoSel = false;
            try { CodesysOperations.EditVisualization("Visu1", new List<VisuElementPatch> { new VisuElementPatch { op = "delete" } }); }
            catch (ArgumentException) { threwNoSel = true; }
            Assert.IsTrue(threwNoSel, "delete without selector should throw ArgumentException");

            var offlineRes = CodesysOperations.EditVisualization("Visu1");
            Assert.IsFalse(offlineRes.success);
            Assert.IsTrue(offlineRes.message.Contains("offline") || offlineRes.message.Contains("not available"));
        }

        [TestMethod]
        public void TestParseVisuPoints()
        {
            Assert.IsNull(CodesysOperations.ParseVisuPoints(null));
            Assert.IsNull(CodesysOperations.ParseVisuPoints(new List<int[]>()));
            Assert.IsNull(CodesysOperations.ParseVisuPoints(new List<int[]> { new[] { 10 } }));

            var pts = CodesysOperations.ParseVisuPoints(new List<int[]>
            {
                new[] { 10, 20 },
                null,
                new[] { 5 },
                new[] { 100, 80 },
                new[] { 50, 120 }
            });
            Assert.IsNotNull(pts);
            Assert.AreEqual(3, pts.Length);
            Assert.AreEqual(10, pts[0].X);
            Assert.AreEqual(20, pts[0].Y);
            Assert.AreEqual(100, pts[1].X);
            Assert.AreEqual(80, pts[1].Y);
            Assert.AreEqual(50, pts[2].X);
            Assert.AreEqual(120, pts[2].Y);
        }

        [TestMethod]
        public void TestArrayAndChartControlMappings()
        {
            var tableMap = CodesysOperations.ResolveNativeVisuControl("table");
            Assert.AreEqual("VisuFbElemTable", tableMap.RepositoryTypeName);

            var comboMap = CodesysOperations.ResolveNativeVisuControl("combo_box_array");
            Assert.AreEqual("VisuFbComboBoxArray", comboMap.RepositoryTypeName);

            var xyMap = CodesysOperations.ResolveNativeVisuControl("xy_chart");
            Assert.AreEqual("VisuFbElemXYChart", xyMap.RepositoryTypeName);

            var xyAlias = CodesysOperations.ResolveNativeVisuControl("xychart");
            Assert.AreEqual("VisuFbElemXYChart", xyAlias.RepositoryTypeName);

            var histMap = CodesysOperations.ResolveNativeVisuControl("histogram");
            Assert.AreEqual("VisuFbHistogram", histMap.RepositoryTypeName);
        }

        [TestMethod]
        [STAThread]
        public void TestArrayAndChartRealDllContractIfInstalled()
        {
            string[] candidateRoots =
            {
                @"C:\Program Files (x86)\CODESYS 3.5.20.50\CODESYS",
                @"C:\Program Files\CODESYS 3.5.22.20\CODESYS"
            };

            int checkedCount = 0;
            foreach (var root in candidateRoots)
            {
                if (!System.IO.Directory.Exists(root)) continue;
                var veFiles = System.IO.Directory.GetFiles(root, "VisualElem.plugin.dll", System.IO.SearchOption.AllDirectories);
                if (veFiles.Length == 0) continue;

                var index = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var dll in System.IO.Directory.GetFiles(root, "*.dll", System.IO.SearchOption.AllDirectories))
                {
                    string key = System.IO.Path.GetFileNameWithoutExtension(dll);
                    if (!index.ContainsKey(key)) index[key] = dll;
                }

                ResolveEventHandler resolver = (sender, e) =>
                {
                    try
                    {
                        var an = new System.Reflection.AssemblyName(e.Name).Name;
                        if (index.TryGetValue(an, out var p)) return System.Reflection.Assembly.LoadFrom(p);
                    }
                    catch { }
                    return null;
                };

                AppDomain.CurrentDomain.AssemblyResolve += resolver;
                try
                {
                    var veAsm = System.Reflection.Assembly.LoadFrom(veFiles[0]);
                    var listener = veAsm.GetType("_3S.CoDeSys.VisualElem.Table.ComplexPropertyChangeListener.DataArrayComplexPropertyChangeListener");
                    Assert.IsNotNull(listener, $"DataArrayComplexPropertyChangeListener missing in {root}");
                    var updateMethod = Array.Find(
                        listener.GetMethods(
                            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance),
                        m => m.Name == "UpdateDataArray" && m.GetParameters().Length == 2);
                    Assert.IsNotNull(updateMethod, $"UpdateDataArray(rawElem, guid) missing in {root}");

                    var pktType = veAsm.GetType("_3S.CoDeSys.VisualElem.XYChart.Packet.XYChartPropertiesPacket");
                    var crvType = veAsm.GetType("_3S.CoDeSys.VisualElem.XYChart.Packet.XYChartPropertiesCurve");
                    var axisType = veAsm.GetType("_3S.CoDeSys.VisualElem.XYChart.Packet.XYChartPropertiesAxis");
                    var bundleType = veAsm.GetType("_3S.CoDeSys.VisualElem.RendererEditor.XYChart.XYElementPacketBundle");
                    Assert.IsNotNull(pktType, $"XYChartPropertiesPacket missing in {root}");
                    Assert.IsNotNull(crvType, $"XYChartPropertiesCurve missing in {root}");
                    Assert.IsNotNull(axisType, $"XYChartPropertiesAxis missing in {root}");
                    Assert.IsNotNull(axisType.GetProperty("AxisPosition"), $"XYChartPropertiesAxis.AxisPosition missing in {root}");
                    Assert.IsNotNull(bundleType, $"XYElementPacketBundle missing in {root}");
                    Assert.IsNotNull(bundleType.GetProperty("Packet"), $"XYElementPacketBundle.Packet missing in {root}");
                    Assert.IsNotNull(pktType.GetMethod("AddCurve"), $"AddCurve missing in {root}");
                    Assert.IsNotNull(crvType.GetProperty("DataXVariable"), $"DataXVariable missing in {root}");
                    Assert.IsNotNull(crvType.GetProperty("DataYVariable"), $"DataYVariable missing in {root}");
                    checkedCount++;
                }
                finally
                {
                    AppDomain.CurrentDomain.AssemblyResolve -= resolver;
                }
            }

            Console.WriteLine($"    (Verified array/chart real-DLL contract across {checkedCount} CODESYS installation(s))");
        }

        private class MockXyAxis
        {
            public string AxisName { get; set; }
            public string AxisPosition { get; set; }
        }

        [TestMethod]
        public void ResolveDefaultXyYAxisName_SkipsAxisXAndSelectsYAxis()
        {
            var axes = new[]
            {
                new MockXyAxis { AxisName = "AxisX", AxisPosition = "Axis_X" },
                new MockXyAxis { AxisName = "AxisY1", AxisPosition = "Axis_Left" },
                new MockXyAxis { AxisName = "AxisY2", AxisPosition = "Axis_Right" }
            };
            Assert.AreEqual("AxisY1", CodesysOperations.ResolveDefaultXyYAxisName(axes));

            var onlyX = new[]
            {
                new MockXyAxis { AxisName = "AxisX", AxisPosition = "Axis_X" }
            };
            Assert.AreEqual("AxisY1", CodesysOperations.ResolveDefaultXyYAxisName(onlyX));

            var customNameXPos = new[]
            {
                new MockXyAxis { AxisName = "XMain", AxisPosition = "Axis_X" },
                new MockXyAxis { AxisName = "PressureY", AxisPosition = "Axis_Left" }
            };
            Assert.AreEqual("PressureY", CodesysOperations.ResolveDefaultXyYAxisName(customNameXPos));

            Assert.AreEqual("AxisY1", CodesysOperations.ResolveDefaultXyYAxisName(null));
        }

        [TestMethod]
        public void TestResolveDefaultTaskName()
        {
            Assert.AreEqual("MainTask", CodesysOperations.ResolveDefaultTaskName(null));
            Assert.AreEqual("MainTask", CodesysOperations.ResolveDefaultTaskName(new string[0]));
            Assert.AreEqual("MainTask", CodesysOperations.ResolveDefaultTaskName(new[] { "VISU_TASK", "FastTask", "MainTask" }));
            Assert.AreEqual("FastTask", CodesysOperations.ResolveDefaultTaskName(new[] { "VISU_TASK", "FastTask", "SlowTask" }));
            Assert.AreEqual("VISU_TASK", CodesysOperations.ResolveDefaultTaskName(new[] { "VISU_TASK" }));
        }

        [TestMethod]
        public void TestNormalizeTraceVariableList()
        {
            var vars = CodesysOperations.NormalizeTraceVariableList(new[] { " PLC_PRG.rA ", "", "plc_prg.ra", "PLC_PRG.rB" }, "PLC_PRG.rC");
            Assert.AreEqual(3, vars.Count);
            Assert.AreEqual("PLC_PRG.rA", vars[0]);
            Assert.AreEqual("PLC_PRG.rB", vars[1]);
            Assert.AreEqual("PLC_PRG.rC", vars[2]);

            var onlyShorthand = CodesysOperations.NormalizeTraceVariableList(null, "PLC_PRG.rX");
            Assert.AreEqual(1, onlyShorthand.Count);
            Assert.AreEqual("PLC_PRG.rX", onlyShorthand[0]);
        }

        [TestMethod]
        public void TestResolveManagerBackedControlAliases()
        {
            var ab = CodesysOperations.ResolveNativeVisuControl("alarm_banner");
            Assert.AreEqual("VisuFbElemAlarmBanner", ab.RepositoryTypeName);

            var at = CodesysOperations.ResolveNativeVisuControl("alarm_table");
            Assert.AreEqual("VisuFbElemAlarmTable", at.RepositoryTypeName);

            var rt = CodesysOperations.ResolveNativeVisuControl("runtime_trace");
            Assert.AreEqual("VisuFbElemRuntimeTrace", rt.RepositoryTypeName);

            var tr = CodesysOperations.ResolveNativeVisuControl("trend");
            Assert.AreEqual("VisuFbElemTrend", tr.RepositoryTypeName);
        }

        [TestMethod]
        public void TestManagerBackedControlsContractIfInstalled()
        {
            var roots = new[]
            {
                @"C:\Program Files (x86)\CODESYS 3.5.20.50\CODESYS",
                @"C:\Program Files\CODESYS 3.5.22.20\CODESYS"
            };
            int checkedCount = 0;

            foreach (var root in roots)
            {
                if (!System.IO.Directory.Exists(root)) continue;

                var commonDir = System.IO.Path.Combine(root, "Common");
                bool inResolve = false;
                ResolveEventHandler resolver = (s, e) =>
                {
                    if (inResolve) return null;
                    inResolve = true;
                    try
                    {
                        var an = new System.Reflection.AssemblyName(e.Name).Name;
                        var cand = System.IO.Path.Combine(commonDir, an + ".dll");
                        if (System.IO.File.Exists(cand)) return System.Reflection.Assembly.LoadFrom(cand);
                        return null;
                    }
                    finally { inResolve = false; }
                };

                AppDomain.CurrentDomain.AssemblyResolve += resolver;
                try
                {
                    var acFiles = System.IO.Directory.GetFiles(root, "AlarmConfigurationObjects.plugin.dll", System.IO.SearchOption.AllDirectories);
                    var trFiles = System.IO.Directory.GetFiles(root, "TrendRecordingObjects.plugin.dll", System.IO.SearchOption.AllDirectories);
                    var veFiles = System.IO.Directory.GetFiles(root, "VisualElem.plugin.dll", System.IO.SearchOption.AllDirectories);
                    Assert.IsTrue(acFiles.Length > 0, $"AlarmConfigurationObjects.plugin.dll missing in {root}");
                    Assert.IsTrue(trFiles.Length > 0, $"TrendRecordingObjects.plugin.dll missing in {root}");
                    Assert.IsTrue(veFiles.Length > 0, $"VisualElem.plugin.dll missing in {root}");

                    var acAsm = System.Reflection.Assembly.LoadFrom(acFiles[0]);
                    Assert.IsNotNull(acAsm.GetType("_3S.CoDeSys.AlarmConfigurationObjects.AlarmConfigurationObject"), $"AlarmConfigurationObject missing in {root}");
                    Assert.IsNotNull(acAsm.GetType("_3S.CoDeSys.AlarmConfigurationObjects.AlarmConfigurationObjectFactory"), $"AlarmConfigurationObjectFactory missing in {root}");
                    Assert.IsNotNull(acAsm.GetType("_3S.CoDeSys.AlarmConfigurationObjects.AlarmGroupObject"), $"AlarmGroupObject missing in {root}");
                    Assert.IsNotNull(acAsm.GetType("_3S.CoDeSys.AlarmConfigurationObjects.Alarm"), $"Alarm missing in {root}");
                    Assert.IsNotNull(acAsm.GetType("_3S.CoDeSys.AlarmConfigurationObjects.DigitalObservation"), $"DigitalObservation missing in {root}");

                    var trAsm = System.Reflection.Assembly.LoadFrom(trFiles[0]);
                    Assert.IsNotNull(trAsm.GetType("_3S.CoDeSys.TrendRecordingObjects.TrendRecordingManagerObject"), $"TrendRecordingManagerObject missing in {root}");
                    Assert.IsNotNull(trAsm.GetType("_3S.CoDeSys.TrendRecordingObjects.TrendRecordingManagerObjectFactory"), $"TrendRecordingManagerObjectFactory missing in {root}");
                    Assert.IsNotNull(trAsm.GetType("_3S.CoDeSys.TrendRecordingObjects.TrendRecordingObject"), $"TrendRecordingObject missing in {root}");
                    Assert.IsNotNull(trAsm.GetType("_3S.CoDeSys.TrendRecordingObjects.TrendRecordingObjectFactory"), $"TrendRecordingObjectFactory missing in {root}");

                    var veAsm = System.Reflection.Assembly.LoadFrom(veFiles[0]);
                    Assert.IsNotNull(veAsm.GetType("_3S.CoDeSys.VisualElem.RendererEditor.Trace.ElementPacketBundle"), $"ElementPacketBundle missing in {root}");
                    Assert.IsNotNull(veAsm.GetType("_3S.CoDeSys.VisualElem.Trace.Objects.TraceMgrPacket"), $"TraceMgrPacket missing in {root}");
                    Assert.IsNotNull(veAsm.GetType("_3S.CoDeSys.VisualElem.Trace.Objects.TraceMgrVariable"), $"TraceMgrVariable missing in {root}");

                    checkedCount++;
                }
                finally
                {
                    AppDomain.CurrentDomain.AssemblyResolve -= resolver;
                }
            }

            Console.WriteLine($"    (Verified manager-backed Alarm/Trend/RuntimeTrace real-DLL contract across {checkedCount} CODESYS installation(s))");
        }

        [TestMethod]
        public void TestPreventiveDiagnostics_DuplicateInvisibleVariable()
        {
            var dupControls = new List<VisuControlSpec>
            {
                new VisuControlSpec
                {
                    type = "VisuFbGroupBox",
                    properties = new Dictionary<string, object> { { "State variables.Invisible", "PLC_PRG.xHideDummy" } }
                },
                new VisuControlSpec
                {
                    type = "VisuFbWaitingCube",
                    properties = new Dictionary<string, object> { { "state variables.invisible", "plc_prg.xhidedummy" } }
                }
            };
            var warnings = new List<string>();
            var hints = new List<string>();
            CodesysOperations.AnalyzeVisuPreventiveDiagnostics(
                CodesysOperations.BuildVisuDiagnosticSnapshots(dupControls), warnings, hints);
            Assert.AreEqual(1, warnings.Count);
            Assert.Contains("[duplicate-invisible]", warnings[0]);
            Assert.Contains("PLC_PRG.xHideDummy", warnings[0]);
            Assert.AreEqual(1, hints.Count);
            Assert.Contains("xHide_", hints[0]);

            var okControls = new List<VisuControlSpec>
            {
                new VisuControlSpec { type = "label", properties = new Dictionary<string, object> { { "State variables.Invisible", "PLC_PRG.xHide_1" } } },
                new VisuControlSpec { type = "label", properties = new Dictionary<string, object> { { "State variables.Invisible", "PLC_PRG.xHide_2" } } },
                new VisuControlSpec { type = "label", properties = new Dictionary<string, object> { { "State variables.Invisible", "FALSE" } } },
                new VisuControlSpec { type = "label", properties = new Dictionary<string, object> { { "State variables.Invisible", "false" } } },
                new VisuControlSpec { type = "label", properties = new Dictionary<string, object> { { "State variables.Invisible", "TRUE" } } },
                new VisuControlSpec { type = "label", properties = new Dictionary<string, object> { { "State variables.Invisible", "true" } } }
            };
            var okWarnings = new List<string>();
            var okHints = new List<string>();
            CodesysOperations.AnalyzeVisuPreventiveDiagnostics(
                CodesysOperations.BuildVisuDiagnosticSnapshots(okControls), okWarnings, okHints);
            Assert.AreEqual(0, okWarnings.Count, "Distinct variables and TRUE/FALSE literals must not trigger duplicate-invisible warning.");
            Assert.AreEqual(0, okHints.Count);
        }

        [TestMethod]
        public void TestPreventiveDiagnostics_EmptyVisuFbGroup()
        {
            var emptyGroup = new List<VisuElementDiagnosticSnapshot>
            {
                new VisuElementDiagnosticSnapshot { label = "McpElem_1 (id=1)", typeName = "VisuFbGroup", repositoryTypeName = "VisuFbGroup", nestedElementCount = 0 }
            };
            var warnings = new List<string>();
            var hints = new List<string>();
            CodesysOperations.AnalyzeVisuPreventiveDiagnostics(emptyGroup, warnings, hints);
            Assert.AreEqual(1, warnings.Count);
            Assert.Contains("[empty-group]", warnings[0]);
            Assert.AreEqual(1, hints.Count);
            Assert.Contains("VisuFbGroupBox", hints[0]);

            var okGroups = new List<VisuElementDiagnosticSnapshot>
            {
                new VisuElementDiagnosticSnapshot { label = "McpElem_2 (id=2)", typeName = "VisuFbGroupBox", repositoryTypeName = "VisuFbGroupBox", nestedElementCount = 0 },
                new VisuElementDiagnosticSnapshot { label = "McpElem_3 (id=3)", typeName = "VisuFbGroup", repositoryTypeName = "VisuFbGroup", nestedElementCount = 2 }
            };
            var okWarnings = new List<string>();
            var okHints = new List<string>();
            CodesysOperations.AnalyzeVisuPreventiveDiagnostics(okGroups, okWarnings, okHints);
            Assert.AreEqual(0, okWarnings.Count, "VisuFbGroupBox and non-empty VisuFbGroup must not trigger empty-group warning.");
            Assert.AreEqual(0, okHints.Count);
        }

        [TestMethod]
        public void TestPreventiveDiagnostics_UnconfiguredWebBrowser()
        {
            var badControls = new List<VisuControlSpec>
            {
                new VisuControlSpec { type = "VisuFbWebBrowser" },
                new VisuControlSpec { type = "VisuFbWebBrowser", properties = new Dictionary<string, object> { { "Control variables.URL", "  " } } },
                new VisuControlSpec { type = "VisuFbWebBrowser", properties = new Dictionary<string, object> { { "URL", "''" } } },
                new VisuControlSpec { type = "VisuFbWebBrowser", properties = new Dictionary<string, object> { { "URL", "\"\"" } } }
            };
            var warnings = new List<string>();
            var hints = new List<string>();
            CodesysOperations.AnalyzeVisuPreventiveDiagnostics(
                CodesysOperations.BuildVisuDiagnosticSnapshots(badControls), warnings, hints);
            Assert.AreEqual(4, warnings.Count);
            foreach (var w in warnings) Assert.Contains("[unconfigured-webbrowser]", w);
            Assert.AreEqual(1, hints.Count, "Duplicate webbrowser hints should be deduplicated.");
            Assert.Contains("Control variables.URL", hints[0]);

            var okControls = new List<VisuControlSpec>
            {
                new VisuControlSpec { type = "VisuFbWebBrowser", properties = new Dictionary<string, object> { { "Control variables.URL", "PLC_PRG.sWebUrl" } } },
                new VisuControlSpec { type = "VisuFbWebBrowser", properties = new Dictionary<string, object> { { "URL", "'https://example.com'" } } }
            };
            var okWarnings = new List<string>();
            var okHints = new List<string>();
            CodesysOperations.AnalyzeVisuPreventiveDiagnostics(
                CodesysOperations.BuildVisuDiagnosticSnapshots(okControls), okWarnings, okHints);
            Assert.AreEqual(0, okWarnings.Count, "Configured VisuFbWebBrowser must not trigger warning.");
            Assert.AreEqual(0, okHints.Count);
        }

        [TestMethod]
        public void TestPreventiveDiagnostics_CombinedAllThreeNonBlocking()
        {
            var combined = new List<VisuControlSpec>
            {
                new VisuControlSpec { type = "VisuFbGroup", properties = new Dictionary<string, object> { { "State variables.Invisible", "PLC_PRG.xShared" } } },
                new VisuControlSpec { type = "VisuFbWebBrowser", properties = new Dictionary<string, object> { { "State variables.Invisible", "PLC_PRG.xShared" } } }
            };
            var warnings = new List<string>();
            var hints = new List<string>();
            CodesysOperations.AnalyzeVisuPreventiveDiagnostics(
                CodesysOperations.BuildVisuDiagnosticSnapshots(combined), warnings, hints);
            Assert.AreEqual(3, warnings.Count);
            Assert.IsTrue(warnings.Exists(w => w.Contains("[duplicate-invisible]")));
            Assert.IsTrue(warnings.Exists(w => w.Contains("[empty-group]")));
            Assert.IsTrue(warnings.Exists(w => w.Contains("[unconfigured-webbrowser]")));
            Assert.IsTrue(hints.Count == 3 && hints.Count <= McpFeedbackHelper.MaxHints);
        }

        [TestMethod]
        public void TestConfigureWebVisuOfflineAndValidation()
        {
            var offlineRes = Call("{\"jsonrpc\":\"2.0\",\"id\":421,\"method\":\"tools/call\",\"params\":{\"name\":\"configure_webvisu\",\"arguments\":{}}}");
            var resultObj = offlineRes["result"] as Dictionary<string, object>;
            Assert.IsFalse(Convert.ToBoolean(resultObj["isError"]));
            var content = (resultObj["content"] as ArrayList)[0] as Dictionary<string, object>;
            var payload = _json.Deserialize<Dictionary<string, object>>(content["text"].ToString());
            Assert.IsFalse(Convert.ToBoolean(payload["success"]));
            Assert.Contains("offline", payload["message"].ToString());

            var badStart = Call("{\"jsonrpc\":\"2.0\",\"id\":422,\"method\":\"tools/call\",\"params\":{\"name\":\"configure_webvisu\",\"arguments\":{\"start_visualization\":\"   \"}}}");
            Assert.IsTrue(IsToolError(badStart), "Whitespace start_visualization must return an error.");

            var badHtm = Call("{\"jsonrpc\":\"2.0\",\"id\":423,\"method\":\"tools/call\",\"params\":{\"name\":\"configure_webvisu\",\"arguments\":{\"htm_file_name\":\"\"}}}");
            Assert.IsTrue(IsToolError(badHtm), "Empty htm_file_name must return an error.");

            string aliasHint = McpFeedbackHelper.SuggestClosestTool("set_webvisu_start_page", McpServer.GetRegisteredToolNames());
            Assert.Contains("configure_webvisu", aliasHint);
        }

        [TestMethod]
        [STAThread]
        public void TestWebVisuAndGroupRealDllContractIfInstalled()
        {
            string[] candidateRoots =
            {
                @"C:\Program Files (x86)\CODESYS 3.5.20.50\CODESYS",
                @"C:\Program Files\CODESYS 3.5.22.20\CODESYS"
            };

            int checkedCount = 0;
            foreach (var root in candidateRoots)
            {
                if (!System.IO.Directory.Exists(root)) continue;
                var voFiles = System.IO.Directory.GetFiles(root, "VisualObject.plugin.dll", System.IO.SearchOption.AllDirectories);
                var veFiles = System.IO.Directory.GetFiles(root, "VisualElem.plugin.dll", System.IO.SearchOption.AllDirectories);
                if (voFiles.Length == 0 || veFiles.Length == 0) continue;

                var index = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var dll in System.IO.Directory.GetFiles(root, "*.dll", System.IO.SearchOption.AllDirectories))
                {
                    if (dll.Contains("\\de\\") || dll.Contains("\\en\\") || dll.Contains("\\es\\") || dll.Contains("\\fr\\") ||
                        dll.Contains("\\it\\") || dll.Contains("\\ja\\") || dll.Contains("\\pt-BR\\") || dll.Contains("\\ru\\") ||
                        dll.Contains("\\tr\\") || dll.Contains("\\zh-CHS\\")) continue;
                    string key = System.IO.Path.GetFileNameWithoutExtension(dll);
                    if (!index.ContainsKey(key)) index[key] = dll;
                }

                ResolveEventHandler resolver = (s, e) =>
                {
                    try
                    {
                        string name = new System.Reflection.AssemblyName(e.Name).Name;
                        if (index.TryGetValue(name, out string p)) return System.Reflection.Assembly.LoadFrom(p);
                        if (index.TryGetValue(name + ".plugin", out string pp)) return System.Reflection.Assembly.LoadFrom(pp);
                    }
                    catch { }
                    return null;
                };

                AppDomain.CurrentDomain.AssemblyResolve += resolver;
                try
                {
                    var voAsm = System.Reflection.Assembly.LoadFrom(voFiles[0]);
                    var webVisuType = voAsm.GetType("_3S.CoDeSys.VisualObject.WebVisualizationObject", true);

                    Guid foundTypeGuid = Guid.Empty;
                    foreach (var attr in webVisuType.GetCustomAttributesData())
                    {
                        if (attr.AttributeType.Name == "TypeGuidAttribute" && attr.ConstructorArguments.Count > 0)
                        {
                            Guid.TryParse(attr.ConstructorArguments[0].Value?.ToString(), out foundTypeGuid);
                        }
                    }
                    Assert.AreEqual(new Guid("0FDBF158-1AE0-47d9-9269-CD84BE308E9D"), foundTypeGuid, $"WebVisualizationObject TypeGuid mismatch in {root}");

                    var vsProp = webVisuType.GetProperty("ViewSettings");
                    Assert.IsNotNull(vsProp, $"WebVisualizationObject.ViewSettings missing in {root}");

                    var webVisuInst = Activator.CreateInstance(webVisuType, true);
                    Assert.IsNotNull(webVisuInst, $"Failed to instantiate WebVisualizationObject in {root}");

                    string applyErr;
                    Assert.IsTrue(
                        CodesysOperations.ApplyVisuClientSettingsToObject(webVisuInst, "VisuDemoStart", "demo_web", "VisuLogin", out applyErr),
                        $"ApplyVisuClientSettingsToObject failed in {root}: {applyErr}");

                    var readBack = new WebVisuConfigResult();
                    Assert.IsTrue(
                        CodesysOperations.ReadVisuClientSettingsFromObject(webVisuInst, readBack),
                        $"ReadVisuClientSettingsFromObject failed in {root}");
                    Assert.AreEqual("VisuDemoStart", readBack.startVisualization, $"StartVisu round-trip mismatch in {root}");
                    Assert.AreEqual("demo_web", readBack.htmFileName, $"HtmFileName round-trip mismatch in {root}");
                    Assert.AreEqual("VisuLogin", readBack.loginVisualization, $"LoginVisu round-trip mismatch in {root}");

                    var veAsm = System.Reflection.Assembly.LoadFrom(veFiles[0]);
                    var groupElemType = veAsm.GetType("_3S.CoDeSys.VisualElem.GenericVisualElem+VisualGroupElem", true);
                    var nestedProp = groupElemType.GetProperty(
                        "NestedElements",
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    Assert.IsNotNull(nestedProp, $"VisualGroupElem.NestedElements missing in {root}");
                    Assert.IsTrue(nestedProp.PropertyType.IsArray, $"VisualGroupElem.NestedElements should be an array in {root}");

                    checkedCount++;
                }
                finally
                {
                    AppDomain.CurrentDomain.AssemblyResolve -= resolver;
                }
            }

            Console.WriteLine($"    (Verified WebVisu/VisualGroupElem real-DLL contract across {checkedCount} CODESYS installation(s))");
        }

        [TestMethod]
        public void TestWebVisuScreenshotUrlAndOptionsValidation()
        {
            Assert.AreEqual(WebVisuScreenshotHelper.DefaultWebVisuUrl, WebVisuScreenshotHelper.NormalizeAndValidateUrl(null));
            Assert.AreEqual(WebVisuScreenshotHelper.DefaultWebVisuUrl, WebVisuScreenshotHelper.NormalizeAndValidateUrl("   "));
            Assert.AreEqual("http://127.0.0.1:8080/webvisu.htm", WebVisuScreenshotHelper.NormalizeAndValidateUrl("http://127.0.0.1:8080/webvisu.htm"));
            Assert.AreEqual("https://plc.local/visu.htm", WebVisuScreenshotHelper.NormalizeAndValidateUrl("https://plc.local/visu.htm"));

            foreach (string badUrl in new[] { "file:///C:/Windows/win.ini", "javascript:alert(1)", "not-a-url", "ftp://127.0.0.1/a.htm" })
            {
                bool threw = false;
                try { WebVisuScreenshotHelper.NormalizeAndValidateUrl(badUrl); }
                catch (ArgumentException) { threw = true; }
                Assert.IsTrue(threw, $"URL '{badUrl}' must be rejected with ArgumentException.");
            }

            WebVisuScreenshotHelper.ValidateCaptureOptions(1024, 768, 15000, 500);
            bool badWidth = false;
            try { WebVisuScreenshotHelper.ValidateCaptureOptions(100, 768, 15000, 500); }
            catch (ArgumentException) { badWidth = true; }
            Assert.IsTrue(badWidth);

            bool badTimeout = false;
            try { WebVisuScreenshotHelper.ValidateCaptureOptions(1024, 768, 100, 500); }
            catch (ArgumentException) { badTimeout = true; }
            Assert.IsTrue(badTimeout);

            // WebVisu spinner guard: must require cdsCanvasCount > 0 when isWebVisu=true
            Assert.IsFalse(WebVisuScreenshotHelper.IsCanvasSampleReady(1024, 768, 10, true, 0));
            Assert.IsTrue(WebVisuScreenshotHelper.IsCanvasSampleReady(1024, 768, 10, true, 2));
            Assert.IsTrue(WebVisuScreenshotHelper.IsCanvasSampleReady(400, 300, 3, false, 0));
            Assert.IsFalse(WebVisuScreenshotHelper.IsCanvasSampleReady(400, 300, 1, false, 0));
        }

        [TestMethod]
        public void TestWebVisuScreenshotGracefulDegradationAndAliases()
        {
            // Missing browser executable -> graceful success=false with hints (not crash)
            var noBrowserRaw = Call("{\"jsonrpc\":\"2.0\",\"id\":441,\"method\":\"tools/call\",\"params\":{\"name\":\"capture_webvisu_screenshot\",\"arguments\":{\"browser_path\":\"C:\\\\nonexistent_dir_44\\\\msedge.exe\"}}}");
            Assert.IsFalse(IsToolError(noBrowserRaw));
            var noBrowserPayload = _json.Deserialize<Dictionary<string, object>>(((noBrowserRaw["result"] as Dictionary<string, object>)["content"] as ArrayList)[0] is Dictionary<string, object> nb ? nb["text"].ToString() : "{}");
            Assert.IsFalse(Convert.ToBoolean(noBrowserPayload["success"]));
            Assert.IsTrue((noBrowserPayload["hints"] as ArrayList).Count > 0);

            // Unreachable loopback port -> fast failure with hints
            var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
            listener.Start();
            int closedPort = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();

            var unreachRaw = Call("{\"jsonrpc\":\"2.0\",\"id\":442,\"method\":\"tools/call\",\"params\":{\"name\":\"capture_webvisu_screenshot\",\"arguments\":{\"url\":\"http://127.0.0.1:" + closedPort + "/webvisu.htm\"}}}");
            Assert.IsFalse(IsToolError(unreachRaw));
            var unreachPayload = _json.Deserialize<Dictionary<string, object>>(((unreachRaw["result"] as Dictionary<string, object>)["content"] as ArrayList)[0] is Dictionary<string, object> ur ? ur["text"].ToString() : "{}");
            Assert.IsFalse(Convert.ToBoolean(unreachPayload["success"]));
            Assert.IsTrue((unreachPayload["hints"] as ArrayList).Count > 0);

            // Disallowed URL scheme -> isError=true
            var badScheme = Call("{\"jsonrpc\":\"2.0\",\"id\":443,\"method\":\"tools/call\",\"params\":{\"name\":\"capture_webvisu_screenshot\",\"arguments\":{\"url\":\"file:///C:/Windows/win.ini\"}}}");
            Assert.IsTrue(IsToolError(badScheme));

            // Tool alias hint
            string aliasHint = McpFeedbackHelper.SuggestClosestTool("webvisu_screenshot", McpServer.GetRegisteredToolNames());
            Assert.Contains("capture_webvisu_screenshot", aliasHint);

            // Read-only mode must allow capture_webvisu_screenshot
            string prevRo = Environment.GetEnvironmentVariable("CODESYS_MCP_READONLY");
            try
            {
                Environment.SetEnvironmentVariable("CODESYS_MCP_READONLY", "1");
                bool allowed = McpServer.IsToolAllowedInReadOnlyMode("capture_webvisu_screenshot", new Dictionary<string, object>(), out string reason, out List<string> hints);
                Assert.IsTrue(allowed, $"capture_webvisu_screenshot must be allowed in read-only mode. Reason: {reason}");
            }
            finally
            {
                Environment.SetEnvironmentVariable("CODESYS_MCP_READONLY", prevRo);
            }
        }

        [TestMethod]
        public void TestWebVisuScreenshotLoopbackCanvasIfBrowserInstalled()
        {
            string browser = WebVisuScreenshotHelper.FindChromiumBrowser(null, out _);
            if (browser == null)
            {
                Console.WriteLine("    (Skipped loopback CDP test: no Chromium browser installed)");
                return;
            }

            string html = "<!doctype html><html><body style='margin:0;background:#222'>"
                + "<canvas id='c' width='400' height='300'></canvas>"
                + "<script>const g=document.getElementById('c').getContext('2d');"
                + "g.fillStyle='#1f77b4';g.fillRect(0,0,400,300);"
                + "g.fillStyle='#ff7f0e';g.fillRect(40,40,180,140);"
                + "g.fillStyle='#2ca02c';g.fillRect(160,120,180,140);</script></body></html>";
            byte[] htmlBytes = System.Text.Encoding.UTF8.GetBytes(html);

            var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
            listener.Start();
            int port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
            bool stop = false;
            var serverThread = new System.Threading.Thread(() =>
            {
                while (!stop)
                {
                    try
                    {
                        using (var client = listener.AcceptTcpClient())
                        using (var stream = client.GetStream())
                        {
                            var buf = new byte[1024];
                            stream.Read(buf, 0, buf.Length);
                            string header = "HTTP/1.1 200 OK\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: "
                                + htmlBytes.Length + "\r\nConnection: close\r\n\r\n";
                            byte[] hdrBytes = System.Text.Encoding.ASCII.GetBytes(header);
                            stream.Write(hdrBytes, 0, hdrBytes.Length);
                            stream.Write(htmlBytes, 0, htmlBytes.Length);
                        }
                    }
                    catch { }
                }
            }) { IsBackground = true };
            serverThread.Start();

            string outPng = Path.Combine(Path.GetTempPath(), "cds_issue44_loopback_" + Guid.NewGuid().ToString("N") + ".png");
            try
            {
                string escapedOut = outPng.Replace("\\", "\\\\");
                var raw = Call("{\"jsonrpc\":\"2.0\",\"id\":444,\"method\":\"tools/call\",\"params\":{\"name\":\"capture_webvisu_screenshot\",\"arguments\":{\"url\":\"http://127.0.0.1:" + port + "/index.html\",\"output_path\":\"" + escapedOut + "\",\"width\":640,\"height\":480,\"timeout_ms\":10000,\"settle_ms\":150}}}");
                Assert.IsFalse(IsToolError(raw));
                var text = (((raw["result"] as Dictionary<string, object>)["content"] as ArrayList)[0] as Dictionary<string, object>)["text"].ToString();
                var payload = _json.Deserialize<Dictionary<string, object>>(text);
                Assert.IsTrue(Convert.ToBoolean(payload["success"]), $"Loopback capture failed: {text}");
                Assert.IsTrue(File.Exists(outPng), "Expected output PNG file to exist.");
                Assert.IsTrue(Convert.ToInt32(payload["fileSizeBytes"]) > 100);
                byte[] headerBytes = File.ReadAllBytes(outPng);
                Assert.AreEqual(0x89, headerBytes[0]);
                Assert.AreEqual(0x50, headerBytes[1]);
                Assert.AreEqual(0x4E, headerBytes[2]);
                Assert.AreEqual(0x47, headerBytes[3]);
                Assert.AreEqual(400, Convert.ToInt32(payload["canvasWidth"]));
                Assert.AreEqual(300, Convert.ToInt32(payload["canvasHeight"]));
                Assert.IsTrue(Convert.ToInt32(payload["uniqueSampleColors"]) >= 2);
                Console.WriteLine($"    (Verified headless CDP loopback capture via {Path.GetFileName(browser)}: {payload["fileSizeBytes"]} bytes)");
            }
            finally
            {
                stop = true;
                try { listener.Stop(); } catch { }
                if (File.Exists(outPng)) { try { File.Delete(outPng); } catch { } }
            }
        }

        [TestMethod]
        public void TestBuildNativeVisuXml_WithInterfaceAndPouPoolPath()
        {
            string ifaceDecl = "VAR_IN_OUT\n    stSummary : ST_UnitTestSummary;\n    xRunReq : BOOL;\nEND_VAR\nVAR_INPUT\n    sTitle : STRING(40) := 'PLC Unit Tests';\nEND_VAR";
            var controls = new List<VisuControlSpec>
            {
                new VisuControlSpec { type = "label", text = "Header", variable = "sTitle", x = 10, y = 10, width = 300, height = 30 }
            };

            string xml = CodesysOperations.BuildNativeVisuXml("Visu_PlcUnitPanel", 1000, 608, controls, ifaceDecl, "POUs/04_Visu");
            Assert.Contains("<Single Name=\"TextBlobForSerialisation\" Type=\"string\">", xml);
            Assert.Contains("stSummary : ST_UnitTestSummary;", xml);
            Assert.Contains("sTitle : STRING(40) := &apos;PLC Unit Tests&apos;;", xml);
            Assert.Contains("<Single Type=\"string\">04_Visu</Single>", xml);
            Assert.IsFalse(xml.Contains("<Single Type=\"string\">Application</Single>"), "POUs pool XML must not hardcode Application path.");

            var parsed = CodesysOperations.ParseVisuExportXml(xml, "Visu_PlcUnitPanel", "lib_frame.export");
            Assert.IsTrue(parsed.success, parsed.message);
            Assert.IsNotNull(parsed.interfaceDeclaration);
            Assert.Contains("xRunReq : BOOL;", parsed.interfaceDeclaration);
            Assert.Contains("sTitle : STRING(40) := 'PLC Unit Tests';", parsed.interfaceDeclaration);

            string rootPouXml = CodesysOperations.BuildNativeVisuXml("Visu_RootLib", 640, 480, controls, null, "POUs");
            Assert.Contains("<Array Name=\"Path\" Type=\"string\" />", rootPouXml);
        }

        [TestMethod]
        public void TestResolveFrameReferenceParamsForTarget()
        {
            var map = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase)
            {
                {
                    "PlcUnit.Visu_PlcUnitPanel",
                    new Dictionary<string, string> { { "stSummary", "PRG.stSummary" }, { "xRunReq", "PRG.xRun" } }
                },
                {
                    "Visu_LocalPanel",
                    new Dictionary<string, string> { { "sTitle", "'Local'" } }
                },
                {
                    "Unmatched_Frame",
                    new Dictionary<string, string> { { "a", "1" } }
                }
            };

            var matched = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            var exact = CodesysOperations.ResolveFrameReferenceParamsForTarget("plcunit.visu_plcunitpanel", map, matched);
            Assert.IsNotNull(exact);
            Assert.AreEqual("PRG.stSummary", exact["stSummary"]);

            var fallback = CodesysOperations.ResolveFrameReferenceParamsForTarget("MyLib.Visu_LocalPanel", map, matched);
            Assert.IsNotNull(fallback);
            Assert.AreEqual("'Local'", fallback["sTitle"]);

            var missing = CodesysOperations.ResolveFrameReferenceParamsForTarget("Other.Unknown", map, matched);
            Assert.IsNull(missing);

            Assert.IsTrue(matched.Contains("PlcUnit.Visu_PlcUnitPanel"));
            Assert.IsTrue(matched.Contains("Visu_LocalPanel"));
            Assert.IsFalse(matched.Contains("Unmatched_Frame"));
        }

        [TestMethod]
        public void TestVisuInterfaceAndFrameParamsSchemaRegistration()
        {
            var listRes = Call("{\"jsonrpc\":\"2.0\",\"id\":5401,\"method\":\"tools/list\",\"params\":{}}");
            var tools = ((listRes["result"] as Dictionary<string, object>)["tools"] as ArrayList);
            bool foundCreateIface = false, foundCreateFrameParams = false;
            bool foundEditIface = false, foundEditFrameParams = false;

            foreach (Dictionary<string, object> tool in tools)
            {
                string name = tool["name"].ToString();
                string serialized = _json.Serialize(tool);
                if (name == "create_visualization")
                {
                    foundCreateIface = serialized.Contains("interface_declaration");
                    foundCreateFrameParams = serialized.Contains("frame_reference_parameters");
                }
                else if (name == "edit_visualization")
                {
                    foundEditIface = serialized.Contains("interface_declaration");
                    foundEditFrameParams = serialized.Contains("frame_reference_parameters");
                }
            }

            Assert.IsTrue(foundCreateIface, "create_visualization schema must expose interface_declaration");
            Assert.IsTrue(foundCreateFrameParams, "create_visualization schema must expose frame_reference_parameters");
            Assert.IsTrue(foundEditIface, "edit_visualization schema must expose interface_declaration");
            Assert.IsTrue(foundEditFrameParams, "edit_visualization schema must expose frame_reference_parameters");

            string prevRo = Environment.GetEnvironmentVariable("CODESYS_MCP_READONLY");
            try
            {
                Environment.SetEnvironmentVariable("CODESYS_MCP_READONLY", "1");
                var args = new Dictionary<string, object>
                {
                    { "visu_name", "Visu_Test" },
                    { "interface_declaration", "VAR_IN_OUT\n xFlag : BOOL;\nEND_VAR" }
                };
                bool allowed = McpServer.IsToolAllowedInReadOnlyMode("edit_visualization", args, out string reason, out _);
                Assert.IsFalse(allowed, "edit_visualization with interface_declaration must be blocked in read-only mode.");
            }
            finally
            {
                Environment.SetEnvironmentVariable("CODESYS_MCP_READONLY", prevRo);
            }
        }

        [TestMethod]
        public void TestVisuFrameAndInterfaceRealDllContractIfInstalled()
        {
            var roots = new[]
            {
                new KeyValuePair<string, string>("3.5.20.50", @"C:\Program Files (x86)\CODESYS 3.5.20.50\CODESYS"),
                new KeyValuePair<string, string>("3.5.22.20", @"C:\Program Files\CODESYS 3.5.22.20\CODESYS")
            };

            int verified = 0;
            foreach (var kv in roots)
            {
                if (!Directory.Exists(kv.Value)) continue;
                string sdvRoot = Path.Combine(kv.Value, @"AdditionalFolders\Default\PlugIns\c8982789-29fe-47c1-89f5-74f7c1656027");
                if (!Directory.Exists(sdvRoot)) continue;
                string[] sdvHits = Directory.GetFiles(sdvRoot, "ScriptDriverVisualization.plugin.dll", SearchOption.AllDirectories);
                if (sdvHits.Length == 0) continue;
                string voPath = Path.Combine(kv.Value, @"Common\VisualObject.dll");
                if (!File.Exists(voPath)) continue;

                var setup = new AppDomainSetup { ApplicationBase = kv.Value };
                var ad = AppDomain.CreateDomain("VisuContract_" + kv.Key.Replace(".", "_"), null, setup);
                try
                {
                    var verifier = (VisuFrameContractVerifier)ad.CreateInstanceFromAndUnwrap(
                        typeof(VisuFrameContractVerifier).Assembly.Location,
                        typeof(VisuFrameContractVerifier).FullName);
                    string summary = verifier.VerifyInstallation(kv.Value, sdvHits[0], voPath);
                    Console.WriteLine($"    (Verified {kv.Key} Visu contract: {summary})");
                    verified++;
                }
                finally
                {
                    AppDomain.Unload(ad);
                }
            }

            if (verified == 0)
            {
                Console.WriteLine("    (Skipped Visu real-DLL contract test: neither CODESYS 3.5.20.50 nor 3.5.22.20 installed)");
            }
        }

        [TestMethod]
        public void TestCoerceVisuPropertyValue()
        {
            var rInt = CodesysOperations.CoerceVisuPropertyValue("Scale.Main scale", 50, typeof(float));
            Assert.IsTrue(rInt is float, "int should coerce to float when existingType is float.");
            Assert.AreEqual(50f, (float)rInt);

            var rLong = CodesysOperations.CoerceVisuPropertyValue("Custom.Gain", 25L, typeof(float));
            Assert.IsTrue(rLong is float, "long should coerce to float when existingType is float.");
            Assert.AreEqual(25f, (float)rLong);

            var rDbl = CodesysOperations.CoerceVisuPropertyValue("Custom.Offset", 12.5d, typeof(float));
            Assert.IsTrue(rDbl is float, "double should coerce to float when existingType is float.");
            Assert.AreEqual(12.5f, (float)rDbl);

            foreach (var prop in new[] { "Scale.Main scale", "Scale.Subscale", "Scale.Scale start", "Scale.Scale end" })
            {
                var fbLong = CodesysOperations.CoerceVisuPropertyValue(prop, 100L, null);
                Assert.IsTrue(fbLong is float, $"{prop} long should coerce to float when existingType is null.");
                Assert.AreEqual(100f, (float)fbLong);

                var fbDbl = CodesysOperations.CoerceVisuPropertyValue(prop, 2.5d, null);
                Assert.IsTrue(fbDbl is float, $"{prop} double should coerce to float when existingType is null.");
                Assert.AreEqual(2.5f, (float)fbDbl);
            }

            var rShort = CodesysOperations.CoerceVisuPropertyValue("Text properties.Font size", 14L, typeof(short));
            Assert.IsTrue(rShort is short, "long should coerce to short when existingType is short.");
            Assert.AreEqual((short)14, (short)rShort);

            var rExpr = CodesysOperations.CoerceVisuPropertyValue("Scale.Scale end", "PRG.rMax", typeof(float));
            Assert.IsTrue(rExpr is string, "String expression must remain untouched.");
            Assert.AreEqual("PRG.rMax", (string)rExpr);

            var rUnknown = CodesysOperations.CoerceVisuPropertyValue("Custom.IntProp", 42L, null);
            Assert.IsTrue(rUnknown is long, "Non-Scale property with null existingType must remain untouched.");
            Assert.AreEqual(42L, (long)rUnknown);
        }

        [TestMethod]
        public void TestOrderVisuProperties()
        {
            var props = new Dictionary<string, object>
            {
                { "Texts.Text", "A" },
                { "Scale.Subscale", 25 },
                { "Scale.Main scale", 50 },
                { "Scale.Scale end", 200 },
                { "Scale.Scale start", 0 }
            };

            foreach (var curSub in new float?[] { null, 4f })
            {
                var ordered = CodesysOperations.OrderVisuProperties(props, curSub);
                var keys = new List<string>();
                foreach (var kv in ordered) keys.Add(kv.Key);
                int idxStart = keys.IndexOf("Scale.Scale start");
                int idxEnd = keys.IndexOf("Scale.Scale end");
                int idxMain = keys.IndexOf("Scale.Main scale");
                int idxSub = keys.IndexOf("Scale.Subscale");
                int idxText = keys.IndexOf("Texts.Text");

                Assert.IsTrue(idxEnd < idxMain && idxStart < idxMain, "Scale start/end must come before Main scale.");
                Assert.IsTrue(idxMain < idxSub, "Main scale must come before Subscale when increasing or creating.");
                Assert.IsTrue(idxSub < idxText, "Scale properties must come before other properties.");
            }

            var decProps = new Dictionary<string, object>
            {
                { "Scale.Main scale", 2 },
                { "Scale.Subscale", 1 }
            };
            var decOrdered = CodesysOperations.OrderVisuProperties(decProps, 4f);
            Assert.AreEqual("Scale.Subscale", decOrdered[0].Key, "Subscale must come before Main scale when new Main scale < current Subscale.");
            Assert.AreEqual("Scale.Main scale", decOrdered[1].Key);
        }

        [TestMethod]
        public void TestComputeVisuOperationTimeoutMs()
        {
            Assert.AreEqual(60000, CodesysOperations.ComputeVisuOperationTimeoutMs(0));
            Assert.AreEqual(60000, CodesysOperations.ComputeVisuOperationTimeoutMs(-5));
            Assert.AreEqual(186000, CodesysOperations.ComputeVisuOperationTimeoutMs(84));
            Assert.AreEqual(300000, CodesysOperations.ComputeVisuOperationTimeoutMs(500));
        }

        [TestMethod]
        public void TestFormatVisuNativeExceptionAndFallbackFailureMessage()
        {
            Assert.AreEqual("", CodesysOperations.FormatVisuNativeException(null));
            Assert.AreEqual(
                "InvalidOperationException: boom",
                CodesysOperations.FormatVisuNativeException(new InvalidOperationException("boom")));
            Assert.AreEqual(
                "NullReferenceException: inner",
                CodesysOperations.FormatVisuNativeException(
                    new System.Reflection.TargetInvocationException("outer", new NullReferenceException("inner"))));

            string combined = CodesysOperations.FormatVisuFallbackFailureMessage(
                "Visu_PlcUnitPanel",
                "TimeoutException: timed out",
                new InvalidOperationException("Target container 'POUs' does not implement IScriptObject2.import_native."));
            Assert.Contains("Visu_PlcUnitPanel", combined);
            Assert.Contains("TimeoutException: timed out", combined);
            Assert.Contains("IScriptObject2.import_native", combined);

            string noNative = CodesysOperations.FormatVisuFallbackFailureMessage(
                "Visu_A",
                null,
                new InvalidOperationException("xml fail"));
            Assert.Contains("Visu_A", noNative);
            Assert.Contains("xml fail", noNative);
            Assert.IsFalse(noNative.Contains("Native API failed"));

            string noXml = CodesysOperations.FormatVisuFallbackFailureMessage(
                "Visu_A",
                "native fail",
                null);
            Assert.Contains("Visu_A", noXml);
            Assert.Contains("native fail", noXml);
            Assert.Contains("unknown XML fallback error", noXml);
        }
    }

    public sealed class VisuFrameContractVerifier : MarshalByRefObject
    {
        public string VerifyInstallation(string root, string sdvPath, string voPath)
        {
            string sdvDir = Path.GetDirectoryName(sdvPath);
            AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
            {
                string dllName = new System.Reflection.AssemblyName(e.Name).Name + ".dll";
                foreach (var dir in new[] { sdvDir, Path.Combine(root, "Common"), Path.Combine(root, "PlugIns") })
                {
                    string candidate = Path.Combine(dir, dllName);
                    if (File.Exists(candidate)) return System.Reflection.Assembly.LoadFrom(candidate);
                }
                return null;
            };

            const System.Reflection.BindingFlags anyInstance =
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;

            var sdvAsm = System.Reflection.Assembly.LoadFrom(sdvPath);
            var frIface = sdvAsm.GetType("_3S.CoDeSys.ScriptDriverVisualization.VisualObject.IScriptVisualFrameReference", true);
            var setParam = frIface.GetMethod("set_parameter", new[] { typeof(string), typeof(string) });
            if (setParam == null) throw new InvalidOperationException("Missing IScriptVisualFrameReference.set_parameter(string, string).");
            if (frIface.GetProperty("name") == null) throw new InvalidOperationException("Missing IScriptVisualFrameReference.name.");

            var svoIface = sdvAsm.GetType("_3S.CoDeSys.ScriptDriverVisualization.VisualObject.IScriptVisualObject", true);
            if (svoIface.GetMethod("create_frame_reference", new[] { typeof(string) }) == null)
                throw new InvalidOperationException("Missing IScriptVisualObject.create_frame_reference(string).");

            var svoImpl = sdvAsm.GetType("_3S.CoDeSys.ScriptDriverVisualization.VisualObject.ScriptVisualObject", true);
            if (svoImpl.GetMethod("GetReadable", anyInstance, null, Type.EmptyTypes, null) == null)
                throw new InvalidOperationException("Missing ScriptVisualObject.GetReadable().");
            if (svoImpl.GetMethod("GetModifyable", anyInstance, null, Type.EmptyTypes, null) == null)
                throw new InvalidOperationException("Missing ScriptVisualObject.GetModifyable().");

            var ctrIface = sdvAsm.GetType("_3S.CoDeSys.ScriptDriverVisualization.VisualObject.IScriptVisualObjectContainer", true);
            if (ctrIface.GetMethod("create_visualobject", new[] { typeof(string) }) == null)
                throw new InvalidOperationException("Missing IScriptVisualObjectContainer.create_visualobject(string).");

            var voAsm = System.Reflection.Assembly.LoadFrom(voPath);
            var voIface = voAsm.GetType("_3S.CoDeSys.VisualObject.IVisualObject", true);
            var ifaceProp = voIface.GetProperty("Interface");
            if (ifaceProp == null) throw new InvalidOperationException("Missing IVisualObject.Interface.");
            var textProp = ifaceProp.PropertyType.GetProperty("Text");
            if (textProp == null || !textProp.CanRead || !textProp.CanWrite)
                throw new InvalidOperationException("Missing readable/writable ITextDocument.Text.");
            if (voIface.GetMethod("UpdateLanguageModel", Type.EmptyTypes) == null)
                throw new InvalidOperationException("Missing IVisualObject.UpdateLanguageModel().");

            var vo9Iface = voAsm.GetType("_3S.CoDeSys.VisualObject.IVisualObject9", true);
            if (vo9Iface.GetProperty("FrameInterfaceConfiguration") == null)
                throw new InvalidOperationException("Missing IVisualObject9.FrameInterfaceConfiguration.");
            if (vo9Iface.GetMethod("CreateFrameInterfaceConfiguration", Type.EmptyTypes) == null)
                throw new InvalidOperationException("Missing IVisualObject9.CreateFrameInterfaceConfiguration().");

            return $"SDV={sdvAsm.GetName().Version}, VO={voAsm.GetName().Version}";
        }
    }
}
