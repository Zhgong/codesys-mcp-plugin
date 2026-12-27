using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;
using CodesysMcp;

namespace CodesysMcpTests
{
    public class SoftPlcManagerTests
    {
        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer();

        [TestMethod]
        public void TestNormalizeAction_ValidAndInvalid()
        {
            Assert.AreEqual("status", SoftPlcManager.NormalizeAction(null));
            Assert.AreEqual("status", SoftPlcManager.NormalizeAction(""));
            Assert.AreEqual("status", SoftPlcManager.NormalizeAction("  STATUS "));
            Assert.AreEqual("start", SoftPlcManager.NormalizeAction("Start"));
            Assert.AreEqual("stop", SoftPlcManager.NormalizeAction("stop"));
            Assert.AreEqual("restart", SoftPlcManager.NormalizeAction("RESTART"));

            bool threw = false;
            try
            {
                SoftPlcManager.NormalizeAction("reboot");
            }
            catch (ArgumentException)
            {
                threw = true;
            }
            Assert.IsTrue(threw, "Invalid action should throw ArgumentException.");
        }

        [TestMethod]
        public void TestParseScQueryState_RunningStoppedAndNotInstalled()
        {
            int code;
            Assert.AreEqual("Running", SoftPlcManager.ParseScQueryState(
                "SERVICE_NAME: CODESYS Control Win V3 - x64\r\n        STATE              : 4  RUNNING", out code));
            Assert.AreEqual(4, code);

            Assert.AreEqual("Stopped", SoftPlcManager.ParseScQueryState(
                "        状态               : 1  STOPPED", out code));
            Assert.AreEqual(1, code);

            Assert.AreEqual("NotInstalled", SoftPlcManager.ParseScQueryState(
                "[SC] EnumQueryServicesStatus:OpenService FAILED 1060:\r\nThe specified service does not exist.", out code));
            Assert.AreEqual(1060, code);

            Assert.AreEqual("Unknown", SoftPlcManager.ParseScQueryState("", out code));
            Assert.AreEqual(0, code);
        }

        [TestMethod]
        public void TestResolveSoftPlcExecutable_ExplicitActiveIdeAndVersionPreference()
        {
            var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                @"C:\Program Files\CODESYS 3.5.22.20\GatewayPLC\CODESYSControlService.exe",
                @"C:\Program Files (x86)\CODESYS 3.5.20.50\GatewayPLC\CODESYSControlService.exe",
                @"C:\Custom\CODESYSControlService.exe"
            };
            Func<string, bool> fileExists = p => existing.Contains(p);
            Func<IEnumerable<string>> roots = () => new[]
            {
                @"C:\Program Files (x86)\CODESYS 3.5.20.50",
                @"C:\Program Files\CODESYS 3.5.22.20"
            };

            Assert.AreEqual(
                @"C:\Custom\CODESYSControlService.exe",
                SoftPlcManager.ResolveSoftPlcExecutable("auto", @"C:\Custom\CODESYSControlService.exe", null, fileExists, roots));

            bool threw = false;
            try
            {
                SoftPlcManager.ResolveSoftPlcExecutable("auto", @"C:\Missing\CODESYSControlService.exe", null, fileExists, roots);
            }
            catch (FileNotFoundException)
            {
                threw = true;
            }
            Assert.IsTrue(threw, "Missing explicit exe_path should throw FileNotFoundException.");

            Assert.AreEqual(
                @"C:\Program Files (x86)\CODESYS 3.5.20.50\GatewayPLC\CODESYSControlService.exe",
                SoftPlcManager.ResolveSoftPlcExecutable(
                    "auto",
                    null,
                    @"C:\Program Files (x86)\CODESYS 3.5.20.50\CODESYS\Common\CODESYS.exe",
                    fileExists,
                    roots));

            Assert.AreEqual(
                @"C:\Program Files\CODESYS 3.5.22.20\GatewayPLC\CODESYSControlService.exe",
                SoftPlcManager.ResolveSoftPlcExecutable("auto", null, null, fileExists, roots));

            Assert.AreEqual(
                @"C:\Program Files (x86)\CODESYS 3.5.20.50\GatewayPLC\CODESYSControlService.exe",
                SoftPlcManager.ResolveSoftPlcExecutable("3.5.20", null, null, fileExists, roots));

            Assert.IsNull(SoftPlcManager.ResolveSoftPlcExecutable("3.5.19", null, null, fileExists, roots));
        }

        [TestMethod]
        public void TestManageSoftPlcReadOnlyPolicyAndSchemaRegistration()
        {
            var server = new McpServer("test_softplc_schema_pipe");
            string resp = Json.Serialize(server.ProcessJsonRpc("{\"jsonrpc\":\"2.0\",\"id\":5801,\"method\":\"tools/list\",\"params\":{}}"));
            var dict = Json.Deserialize<Dictionary<string, object>>(resp);
            var result = (Dictionary<string, object>)dict["result"];
            var tools = (System.Collections.ArrayList)result["tools"];

            bool found = false;
            foreach (Dictionary<string, object> tool in tools)
            {
                if (string.Equals(tool["name"]?.ToString(), "manage_softplc", StringComparison.OrdinalIgnoreCase))
                {
                    found = true;
                    break;
                }
            }
            Assert.IsTrue(found, "tools/list must include 'manage_softplc'.");

            string reason;
            List<string> hints;
            Assert.IsTrue(McpServer.IsToolAllowedInReadOnlyMode("manage_softplc", new Dictionary<string, object>(), out reason, out hints));
            Assert.IsTrue(McpServer.IsToolAllowedInReadOnlyMode("manage_softplc", new Dictionary<string, object> { { "action", "status" } }, out reason, out hints));
            Assert.IsFalse(McpServer.IsToolAllowedInReadOnlyMode("manage_softplc", new Dictionary<string, object> { { "action", "start" } }, out reason, out hints));
            Assert.IsFalse(McpServer.IsToolAllowedInReadOnlyMode("manage_softplc", new Dictionary<string, object> { { "action", "stop" } }, out reason, out hints));
            Assert.IsFalse(McpServer.IsToolAllowedInReadOnlyMode("manage_softplc", new Dictionary<string, object> { { "action", "restart" } }, out reason, out hints));
        }

        [TestMethod]
        public void TestBuildPlcLoginErrorMessage_IncludesSoftPlcHintOnDisconnect()
        {
            var creds = new DeviceCredentials { Username = "admin", Password = "", Source = "Default" };

            string discMsg = CodesysOnlineHelper.BuildPlcLoginErrorMessage(
                "Login failed: No connection to the device. Please rescan your network.",
                creds);
            Assert.Contains("[SoftPlcHint]", discMsg);
            Assert.Contains("manage_softplc", discMsg);
            Assert.IsFalse(discMsg.Contains("[AuthHint]"));

            string authMsg = CodesysOnlineHelper.BuildPlcLoginErrorMessage(
                "Login failed: Invalid user authentication on the target",
                creds);
            Assert.Contains("[AuthHint]", authMsg);
            Assert.IsFalse(authMsg.Contains("[SoftPlcHint]"));
        }
    }
}
