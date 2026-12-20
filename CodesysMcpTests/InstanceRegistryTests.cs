using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;
using CodesysMcp;

namespace CodesysMcpTests
{
    public class InstanceRegistryTests
    {
        private readonly McpServer _server = new McpServer();
        private readonly JavaScriptSerializer _json = new JavaScriptSerializer();

        [TestMethod]
        public void TestResolveEffectivePipeName_DefaultFreeOccupiedAutoAndCustom()
        {
            string tempFile = Path.Combine(Path.GetTempPath(), "cds_inst_pipe_" + Guid.NewGuid().ToString("N") + ".json");
            string origEnv = Environment.GetEnvironmentVariable("CODESYS_MCP_INSTANCES_FILE");
            var origChecker = InstanceRegistry.ProcessAliveCheckerForTesting;

            try
            {
                Environment.SetEnvironmentVariable("CODESYS_MCP_INSTANCES_FILE", tempFile);
                InstanceRegistry.ProcessAliveCheckerForTesting = pid => pid == 1001 || pid == 2002;

                // Free default pipe
                Assert.AreEqual("codesys_mcp_pipe", InstanceRegistry.ResolveEffectivePipeName(null, 2002, p => false));
                Assert.AreEqual("codesys_mcp_pipe", InstanceRegistry.ResolveEffectivePipeName("codesys_mcp_pipe", 2002, p => false));

                // Occupied default pipe -> fallback to _<pid>
                Assert.AreEqual("codesys_mcp_pipe_2002", InstanceRegistry.ResolveEffectivePipeName("codesys_mcp_pipe", 2002, p => true));

                // Explicit auto -> _<pid>
                Assert.AreEqual("codesys_mcp_pipe_2002", InstanceRegistry.ResolveEffectivePipeName("auto", 2002, p => false));

                // Explicit custom -> preserved verbatim
                Assert.AreEqual("my_custom_pipe", InstanceRegistry.ResolveEffectivePipeName("my_custom_pipe", 2002, p => true));

                // Registry has another live instance holding default pipe -> fallback
                InstanceRegistry.RegisterInstance(new CodesysInstanceRecord { pid = 1001, pipeName = "codesys_mcp_pipe", projectName = "A.project" });
                Assert.AreEqual("codesys_mcp_pipe_2002", InstanceRegistry.ResolveEffectivePipeName("codesys_mcp_pipe", 2002, p => false));
            }
            finally
            {
                InstanceRegistry.ProcessAliveCheckerForTesting = origChecker;
                Environment.SetEnvironmentVariable("CODESYS_MCP_INSTANCES_FILE", origEnv);
                if (File.Exists(tempFile)) { try { File.Delete(tempFile); } catch { } }
            }
        }

        [TestMethod]
        public void TestInstanceRegistry_RegisterUpdatePruneAndUnregister()
        {
            string tempFile = Path.Combine(Path.GetTempPath(), "cds_inst_reg_" + Guid.NewGuid().ToString("N") + ".json");
            string origEnv = Environment.GetEnvironmentVariable("CODESYS_MCP_INSTANCES_FILE");
            var origChecker = InstanceRegistry.ProcessAliveCheckerForTesting;

            try
            {
                Environment.SetEnvironmentVariable("CODESYS_MCP_INSTANCES_FILE", tempFile);
                var aliveSet = new HashSet<int> { 101, 202 };
                InstanceRegistry.ProcessAliveCheckerForTesting = pid => aliveSet.Contains(pid);

                InstanceRegistry.RegisterInstance(new CodesysInstanceRecord { pid = 101, pipeName = "pipe_a", ideVersion = "3.5.22.20", projectName = "Old.project" });
                InstanceRegistry.RegisterInstance(new CodesysInstanceRecord { pid = 202, pipeName = "pipe_b", ideVersion = "3.5.20.50", projectName = "B.project" });
                InstanceRegistry.RegisterInstance(new CodesysInstanceRecord { pid = 303, pipeName = "pipe_dead", ideVersion = "3.5.20.50", projectName = "Dead.project" });

                InstanceRegistry.UpdateProject(101, "A.project", "C:\\A.project");

                var live = InstanceRegistry.ListLiveInstances("pipe_b");
                Assert.AreEqual(2, live.Count, "Dead PID 303 should be pruned automatically");
                var recA = live.Find(r => r.pid == 101);
                var recB = live.Find(r => r.pid == 202);
                Assert.IsNotNull(recA);
                Assert.IsNotNull(recB);
                Assert.AreEqual("A.project", recA.projectName);
                Assert.AreEqual("C:\\A.project", recA.projectPath);
                Assert.IsFalse(recA.isCurrent);
                Assert.IsTrue(recB.isCurrent);

                InstanceRegistry.UnregisterInstance(202);
                var remaining = InstanceRegistry.ListLiveInstances("pipe_a");
                Assert.AreEqual(1, remaining.Count);
                Assert.AreEqual(101, remaining[0].pid);
            }
            finally
            {
                InstanceRegistry.ProcessAliveCheckerForTesting = origChecker;
                Environment.SetEnvironmentVariable("CODESYS_MCP_INSTANCES_FILE", origEnv);
                if (File.Exists(tempFile)) { try { File.Delete(tempFile); } catch { } }
            }
        }

        [TestMethod]
        public void TestListCodesysInstancesToolOffline()
        {
            string tempFile = Path.Combine(Path.GetTempPath(), "cds_inst_tool_" + Guid.NewGuid().ToString("N") + ".json");
            string origEnv = Environment.GetEnvironmentVariable("CODESYS_MCP_INSTANCES_FILE");
            var origChecker = InstanceRegistry.ProcessAliveCheckerForTesting;

            try
            {
                Environment.SetEnvironmentVariable("CODESYS_MCP_INSTANCES_FILE", tempFile);
                InstanceRegistry.ProcessAliveCheckerForTesting = pid => pid == 777;
                InstanceRegistry.RegisterInstance(new CodesysInstanceRecord { pid = 777, pipeName = "pipe_777", projectName = "Demo.project" });

                object raw = _server.ProcessJsonRpc("{\"jsonrpc\":\"2.0\",\"id\":42,\"method\":\"tools/call\",\"params\":{\"name\":\"list_codesys_instances\",\"arguments\":{}}}");
                var dict = _json.Deserialize<Dictionary<string, object>>(_json.Serialize(raw));
                var result = dict["result"] as Dictionary<string, object>;
                var content = result["content"] as ArrayList;
                var first = content[0] as Dictionary<string, object>;
                var payload = _json.Deserialize<Dictionary<string, object>>(first["text"].ToString());

                Assert.AreEqual(1, Convert.ToInt32(payload["count"]));
                Assert.IsTrue(payload.ContainsKey("activePipe"));
                var instances = payload["instances"] as ArrayList;
                Assert.AreEqual(1, instances.Count);
            }
            finally
            {
                InstanceRegistry.ProcessAliveCheckerForTesting = origChecker;
                Environment.SetEnvironmentVariable("CODESYS_MCP_INSTANCES_FILE", origEnv);
                if (File.Exists(tempFile)) { try { File.Delete(tempFile); } catch { } }
            }
        }
    }
}
