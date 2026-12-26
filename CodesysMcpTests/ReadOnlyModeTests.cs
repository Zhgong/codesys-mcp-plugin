using System;
using System.Collections;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using CodesysMcp;

namespace CodesysMcpTests
{
    public class ReadOnlyModeTests
    {
        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer();

        private static Dictionary<string, object> Call(string requestJson)
        {
            var server = new McpServer();
            object res = server.ProcessJsonRpc(requestJson);
            if (res == null) return null;
            return Json.Deserialize<Dictionary<string, object>>(Json.Serialize(res));
        }

        private static void WithReadOnlyEnv(string value, Action action)
        {
            string prev = Environment.GetEnvironmentVariable(McpServer.ReadOnlyEnvVar);
            try
            {
                Environment.SetEnvironmentVariable(McpServer.ReadOnlyEnvVar, value);
                action();
            }
            finally
            {
                Environment.SetEnvironmentVariable(McpServer.ReadOnlyEnvVar, prev);
            }
        }

        [TestMethod]
        public void TestParseReadOnlyFlagValues()
        {
            string[] truthy = { "1", "true", "TRUE", " yes ", "On", "  True\t" };
            foreach (var v in truthy)
            {
                Assert.IsTrue(McpServer.ParseReadOnlyFlag(v), $"Expected '{v}' to parse as true.");
            }

            string[] falsy = { null, "", "   ", "0", "false", "no", "off", "2", "enabled" };
            foreach (var v in falsy)
            {
                Assert.IsFalse(McpServer.ParseReadOnlyFlag(v), $"Expected '{v ?? "<null>"}' to parse as false.");
            }
        }

        [TestMethod]
        public void TestReadOnlyModeAllowsReadOnlyTools()
        {
            WithReadOnlyEnv("1", () =>
            {
                Assert.IsTrue(McpServer.IsReadOnlyMode());

                var infoRes = Call("{\"jsonrpc\": \"2.0\", \"id\": 910, \"method\": \"tools/call\", \"params\": {\"name\": \"get_project_info\", \"arguments\": {}}}");
                var infoResultObj = infoRes["result"] as Dictionary<string, object>;
                Assert.IsFalse(Convert.ToBoolean(infoResultObj["isError"]), "get_project_info must be allowed in read-only mode.");
                var infoContent = (infoResultObj["content"] as ArrayList)[0] as Dictionary<string, object>;
                var infoPayload = Json.Deserialize<Dictionary<string, object>>(infoContent["text"].ToString());
                Assert.IsTrue(infoPayload.ContainsKey("readOnlyMode") && Convert.ToBoolean(infoPayload["readOnlyMode"]), "get_project_info should report readOnlyMode=true.");

                CodesysOperations.ClearSnapshotsForTesting();
                var diffRes = Call("{\"jsonrpc\": \"2.0\", \"id\": 911, \"method\": \"tools/call\", \"params\": {\"name\": \"get_diff\", \"arguments\": {}}}");
                var diffResultObj = diffRes["result"] as Dictionary<string, object>;
                Assert.IsFalse(Convert.ToBoolean(diffResultObj["isError"]), "get_diff must be allowed in read-only mode.");

                var msgRes = Call("{\"jsonrpc\": \"2.0\", \"id\": 912, \"method\": \"tools/call\", \"params\": {\"name\": \"get_ide_messages\", \"arguments\": {}}}");
                var msgResultObj = msgRes["result"] as Dictionary<string, object>;
                Assert.IsFalse(Convert.ToBoolean(msgResultObj["isError"]), "get_ide_messages must be allowed in read-only mode.");

                int readOnlyCount = 0;
                foreach (string toolName in McpServer.GetRegisteredToolNames())
                {
                    var ann = McpServer.GetToolAnnotation(toolName);
                    if (ann.readOnlyHint)
                    {
                        readOnlyCount++;
                        bool allowed = McpServer.IsToolAllowedInReadOnlyMode(toolName, new Dictionary<string, object>(), out string reason, out List<string> hints);
                        Assert.IsTrue(allowed, $"Read-only tool '{toolName}' should be allowed. Reason: {reason}");
                    }
                }
                Assert.AreEqual(29, readOnlyCount, "Expected 29 tools annotated with readOnlyHint=true.");
            });
        }

        [TestMethod]
        public void TestReadOnlyModeBlocksMutatingAndHiddenTools()
        {
            string[] blockedTools =
            {
                "write_pou",
                "delete_pou",
                "plc_login",
                "plc_control",
                "write_variable",
                "edit_visualization",
                "configure_webvisu",
                "reload_plugin",
                "diag_online",
                "hot_reload_dll",
                "sync_disk_to_project"
            };

            WithReadOnlyEnv("1", () =>
            {
                int id = 920;
                foreach (string tool in blockedTools)
                {
                    var res = Call($"{{\"jsonrpc\": \"2.0\", \"id\": {id++}, \"method\": \"tools/call\", \"params\": {{\"name\": \"{tool}\", \"arguments\": {{}}}}}}");
                    Assert.IsNotNull(res, $"Response for '{tool}' must not be null.");
                    var resultObj = res["result"] as Dictionary<string, object>;
                    Assert.IsTrue(Convert.ToBoolean(resultObj["isError"]), $"Tool '{tool}' must be blocked in read-only mode.");

                    var content = (resultObj["content"] as ArrayList)[0] as Dictionary<string, object>;
                    var payload = Json.Deserialize<Dictionary<string, object>>(content["text"].ToString());
                    Assert.AreEqual("read_only_mode", payload["error"]?.ToString(), $"Unexpected error code for '{tool}'.");
                    Assert.IsTrue(Convert.ToBoolean(payload["blocked"]), $"blocked flag should be true for '{tool}'.");
                    Assert.IsTrue(Convert.ToBoolean(payload["readOnlyMode"]), $"readOnlyMode flag should be true for '{tool}'.");
                    Assert.AreEqual(tool, payload["tool"]?.ToString(), $"tool field mismatch for '{tool}'.");

                    var hints = payload["hints"] as ArrayList;
                    Assert.IsNotNull(hints, $"hints must be present for '{tool}'.");
                    Assert.IsTrue(hints.Count > 0, $"hints must be non-empty for '{tool}'.");
                    string joinedHints = string.Join(" ", hints.ToArray());
                    Assert.Contains("CODESYS_MCP_READONLY", joinedHints, $"hints for '{tool}' should mention CODESYS_MCP_READONLY.");
                }
            });
        }

        [TestMethod]
        public void TestReadOnlyModeBlocksReadPlcLogsWithClearAfterRead()
        {
            WithReadOnlyEnv("1", () =>
            {
                var emptyArgs = new Dictionary<string, object>();
                Assert.IsTrue(
                    McpServer.IsToolAllowedInReadOnlyMode("read_plc_logs", emptyArgs, out _, out _),
                    "read_plc_logs without clear_after_read should be allowed.");

                var falseArgs = new Dictionary<string, object> { { "clear_after_read", false } };
                Assert.IsTrue(
                    McpServer.IsToolAllowedInReadOnlyMode("read_plc_logs", falseArgs, out _, out _),
                    "read_plc_logs with clear_after_read=false should be allowed.");

                var res = Call("{\"jsonrpc\": \"2.0\", \"id\": 940, \"method\": \"tools/call\", \"params\": {\"name\": \"read_plc_logs\", \"arguments\": {\"clear_after_read\": true}}}");
                var resultObj = res["result"] as Dictionary<string, object>;
                Assert.IsTrue(Convert.ToBoolean(resultObj["isError"]), "read_plc_logs(clear_after_read=true) must be blocked in read-only mode.");

                var content = (resultObj["content"] as ArrayList)[0] as Dictionary<string, object>;
                var payload = Json.Deserialize<Dictionary<string, object>>(content["text"].ToString());
                Assert.AreEqual("read_only_mode", payload["error"]?.ToString());
                var hints = payload["hints"] as ArrayList;
                Assert.IsNotNull(hints);
                Assert.Contains("clear_after_read=false", string.Join(" ", hints.ToArray()));
            });
        }

        [TestMethod]
        public void TestReadOnlyModeInitializeAndStartupBanner()
        {
            WithReadOnlyEnv("1", () =>
            {
                var initRes = Call("{\"jsonrpc\": \"2.0\", \"id\": 950, \"method\": \"initialize\"}");
                var resultObj = initRes["result"] as Dictionary<string, object>;
                var serverInfo = resultObj["serverInfo"] as Dictionary<string, object>;
                Assert.IsTrue(serverInfo.ContainsKey("readOnlyMode") && Convert.ToBoolean(serverInfo["readOnlyMode"]), "initialize serverInfo.readOnlyMode must be true.");

                string instructions = resultObj["instructions"]?.ToString() ?? string.Empty;
                Assert.Contains("READ-ONLY MODE", instructions);

                string banner = ServerBootstrap.BuildStartupBanner("codesys_test_pipe");
                Assert.Contains("[READ-ONLY]", banner);

                var typoRes = Call("{\"jsonrpc\": \"2.0\", \"id\": 951, \"method\": \"tools/call\", \"params\": {\"name\": \"plc_start\", \"arguments\": {}}}");
                var typoResult = typoRes["result"] as Dictionary<string, object>;
                Assert.IsTrue(Convert.ToBoolean(typoResult["isError"]));
                var typoContent = (typoResult["content"] as ArrayList)[0] as Dictionary<string, object>;
                Assert.Contains("plc_control", typoContent["text"].ToString());
            });
        }

        [TestMethod]
        public void TestReadOnlyModeDisabledByDefault()
        {
            WithReadOnlyEnv(null, () =>
            {
                Assert.IsFalse(McpServer.IsReadOnlyMode());

                var initRes = Call("{\"jsonrpc\": \"2.0\", \"id\": 960, \"method\": \"initialize\"}");
                var resultObj = initRes["result"] as Dictionary<string, object>;
                var serverInfo = resultObj["serverInfo"] as Dictionary<string, object>;
                Assert.IsTrue(serverInfo.ContainsKey("readOnlyMode") && !Convert.ToBoolean(serverInfo["readOnlyMode"]), "initialize serverInfo.readOnlyMode must be false when unset.");

                string banner = ServerBootstrap.BuildStartupBanner("codesys_test_pipe");
                Assert.IsFalse(banner.Contains("[READ-ONLY]"), "Startup banner must not contain [READ-ONLY] when unset.");

                var writeRes = Call("{\"jsonrpc\": \"2.0\", \"id\": 961, \"method\": \"tools/call\", \"params\": {\"name\": \"write_pou\", \"arguments\": {}}}");
                var writeResult = writeRes["result"] as Dictionary<string, object>;
                Assert.IsTrue(Convert.ToBoolean(writeResult["isError"]));
                var content = (writeResult["content"] as ArrayList)[0] as Dictionary<string, object>;
                string text = content["text"].ToString();
                Assert.Contains("name", text);
                Assert.IsFalse(text.Contains("read_only_mode"), "write_pou validation should not be blocked by read_only_mode when unset.");
            });

            WithReadOnlyEnv("0", () =>
            {
                Assert.IsFalse(McpServer.IsReadOnlyMode());
            });
        }
    }
}
