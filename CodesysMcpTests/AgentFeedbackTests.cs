using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Script.Serialization;
using CodesysMcp;

namespace CodesysMcpTests
{
    public class AgentFeedbackTests
    {
        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer();

        private static Dictionary<string, object> Call(string jsonReq)
        {
            var server = new McpServer();
            var res = server.ProcessJsonRpc(jsonReq);
            return Json.Deserialize<Dictionary<string, object>>(Json.Serialize(res));
        }

        [TestMethod]
        public void TestSuggestClosestToolAliasesAndFuzzy()
        {
            var tools = McpServer.GetRegisteredToolNames();
            string h1 = McpFeedbackHelper.SuggestClosestTool("plc_start", tools);
            Assert.Contains("plc_control", h1);
            Assert.Contains("start", h1);

            string h2 = McpFeedbackHelper.SuggestClosestTool("get_pou", tools);
            Assert.Contains("read_pou", h2);

            string h3 = McpFeedbackHelper.SuggestClosestTool("inspect_visualization", tools);
            Assert.Contains("inspect_visu_bindings", h3);

            string h4 = McpFeedbackHelper.SuggestClosestTool("compile_projct", tools);
            Assert.Contains("compile_project", h4);
        }

        [TestMethod]
        public void TestUnknownToolResponseIncludesHint()
        {
            var res = Call("{\"jsonrpc\": \"2.0\", \"id\": 801, \"method\": \"tools/call\", \"params\": {\"name\": \"plc_start\", \"arguments\": {}}}");
            var resultObj = res["result"] as Dictionary<string, object>;
            Assert.IsTrue(Convert.ToBoolean(resultObj["isError"]));
            var content = (resultObj["content"] as System.Collections.ArrayList)[0] as Dictionary<string, object>;
            string text = content["text"].ToString();
            Assert.Contains("plc_control", text);
        }

        [TestMethod]
        public void TestWrongParameterNameResponseIncludesHint()
        {
            var res = Call("{\"jsonrpc\": \"2.0\", \"id\": 802, \"method\": \"tools/call\", \"params\": {\"name\": \"inspect_visu_bindings\", \"arguments\": {\"name\": \"VisuCounter\"}}}");
            var resultObj = res["result"] as Dictionary<string, object>;
            Assert.IsTrue(Convert.ToBoolean(resultObj["isError"]));
            var content = (resultObj["content"] as System.Collections.ArrayList)[0] as Dictionary<string, object>;
            string text = content["text"].ToString();
            Assert.Contains("visu_name", text);
        }

        [TestMethod]
        public void TestReadVariablesHintsDetectsApplicationPrefix()
        {
            var vals = new Dictionary<string, string>
            {
                { "Application.PLC_PRG.xValveOpen", "<Error: Invalid expression>" },
                { "Application.PLC_PRG.iFlowOffsetX", "<Error: Invalid expression>" }
            };
            var hints = McpFeedbackHelper.BuildReadVariablesHints(vals, out int invalidCount);
            Assert.AreEqual(2, invalidCount);
            Assert.IsTrue(hints.Count >= 1 && hints.Count <= McpFeedbackHelper.MaxHints);
            Assert.Contains("Application.", hints[0]);
            Assert.Contains("PLC_PRG.xValveOpen", hints[0]);
        }

        [TestMethod]
        public void TestVisuCreateHintsDetectsLoggedInNoChanges()
        {
            var hints = McpFeedbackHelper.BuildVisuCreateHints(
                "VisuProbe",
                "Cannot add an object because it affects a device you are currently logged into.",
                "no_changes");
            Assert.IsTrue(hints.Count >= 1);
            Assert.Contains("plc_logout()", hints[0]);
            Assert.Contains("VisuProbe", hints[0]);
        }

        [TestMethod]
        public void TestAllToolsHaveExplicitAnnotations()
        {
            var res = Call("{\"jsonrpc\": \"2.0\", \"id\": 803, \"method\": \"tools/list\", \"params\": {}}");
            var resultObj = res["result"] as Dictionary<string, object>;
            var tools = resultObj["tools"] as System.Collections.ArrayList;
            Assert.AreEqual(60, tools.Count);

            var missing = new List<string>();
            foreach (Dictionary<string, object> tool in tools)
            {
                string name = tool["name"].ToString();
                Assert.IsTrue(tool.ContainsKey("annotations"), $"Tool '{name}' missing annotations.");
                var ann = tool["annotations"] as Dictionary<string, object>;
                Assert.IsNotNull(ann, $"Tool '{name}' annotations is null.");
                Assert.IsTrue(ann.ContainsKey("readOnlyHint"), $"Tool '{name}' missing readOnlyHint.");
                Assert.IsTrue(ann.ContainsKey("destructiveHint"), $"Tool '{name}' missing destructiveHint.");
                Assert.IsTrue(ann.ContainsKey("idempotentHint"), $"Tool '{name}' missing idempotentHint.");

                if (!McpServer.HasExplicitAnnotation(name))
                    missing.Add(name);
            }

            Assert.AreEqual(0, missing.Count, $"Tools missing explicit annotation classification: {string.Join(", ", missing)}");

            var readAnn = McpServer.GetToolAnnotation("read_pou");
            Assert.IsTrue(readAnn.readOnlyHint);
            Assert.IsFalse(readAnn.destructiveHint);

            var delAnn = McpServer.GetToolAnnotation("delete_pou");
            Assert.IsFalse(delAnn.readOnlyHint);
            Assert.IsTrue(delAnn.destructiveHint);

            var logoutAnn = McpServer.GetToolAnnotation("plc_logout");
            Assert.IsFalse(logoutAnn.readOnlyHint);
            Assert.IsTrue(logoutAnn.idempotentHint);
        }

        [TestMethod]
        public void TestGetProjectInfoIncludesLod0SnapshotFields()
        {
            CodesysOperations.RecordLastCompileStats(2, 5);
            var res = Call("{\"jsonrpc\": \"2.0\", \"id\": 804, \"method\": \"tools/call\", \"params\": {\"name\": \"get_project_info\", \"arguments\": {}}}");
            var resultObj = res["result"] as Dictionary<string, object>;
            Assert.IsFalse(Convert.ToBoolean(resultObj["isError"]));
            var content = (resultObj["content"] as System.Collections.ArrayList)[0] as Dictionary<string, object>;
            var payload = Json.Deserialize<Dictionary<string, object>>(content["text"].ToString());

            Assert.IsTrue(payload.ContainsKey("isLoggedIn"));
            Assert.IsTrue(payload.ContainsKey("plcApplicationState"));
            Assert.IsTrue(payload.ContainsKey("plcIsException"));
            Assert.IsTrue(payload.ContainsKey("lastCompileErrors"));
            Assert.IsTrue(payload.ContainsKey("lastCompileWarnings"));
            Assert.IsTrue(payload.ContainsKey("activePipeName"));
            Assert.AreEqual(2, Convert.ToInt32(payload["lastCompileErrors"]));
            Assert.AreEqual(5, Convert.ToInt32(payload["lastCompileWarnings"]));
        }
    }
}
