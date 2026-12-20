using System;
using System.Collections;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using CodesysMcp;

namespace CodesysMcpTests
{
    public class PouOrganizationTests
    {
        private readonly McpServer _server = new McpServer();
        private readonly JavaScriptSerializer _json = new JavaScriptSerializer();

        private Dictionary<string, object> Call(string requestJson)
        {
            object res = _server.ProcessJsonRpc(requestJson);
            if (res == null) return null;
            string serialized = _json.Serialize(res);
            return _json.Deserialize<Dictionary<string, object>>(serialized);
        }

        private bool IsToolError(Dictionary<string, object> res)
        {
            var result = res["result"] as Dictionary<string, object>;
            return result != null && result.ContainsKey("isError") && Convert.ToBoolean(result["isError"]);
        }

        [TestMethod]
        public void TestIsValidIecIdentifier()
        {
            Assert.IsTrue(CodesysOperations.IsValidIecIdentifier("PRG_Main"));
            Assert.IsTrue(CodesysOperations.IsValidIecIdentifier("_Helper123"));
            Assert.IsTrue(CodesysOperations.IsValidIecIdentifier("FB_ServoAxis"));
            Assert.IsFalse(CodesysOperations.IsValidIecIdentifier(""));
            Assert.IsFalse(CodesysOperations.IsValidIecIdentifier("   "));
            Assert.IsFalse(CodesysOperations.IsValidIecIdentifier(null));
            Assert.IsFalse(CodesysOperations.IsValidIecIdentifier("123Invalid"));
            Assert.IsFalse(CodesysOperations.IsValidIecIdentifier("Bad Name"));
            Assert.IsFalse(CodesysOperations.IsValidIecIdentifier("Bad-Name"));
            Assert.IsFalse(CodesysOperations.IsValidIecIdentifier("A.B"));
        }

        [TestMethod]
        public void TestIsProtectedRootObjectName()
        {
            Assert.IsTrue(CodesysOperations.IsProtectedRootObjectName("Device"));
            Assert.IsTrue(CodesysOperations.IsProtectedRootObjectName("application"));
            Assert.IsTrue(CodesysOperations.IsProtectedRootObjectName("Plc Logic"));
            Assert.IsFalse(CodesysOperations.IsProtectedRootObjectName("PRG_Main"));
            Assert.IsFalse(CodesysOperations.IsProtectedRootObjectName("FB_Motor"));
            Assert.IsFalse(CodesysOperations.IsProtectedRootObjectName("_MatrixFolder"));
        }

        [TestMethod]
        public void TestIsCyclicMovePath()
        {
            Assert.IsTrue(CodesysOperations.IsCyclicMovePath("FolderA", "FolderA"));
            Assert.IsTrue(CodesysOperations.IsCyclicMovePath("FolderA", "FolderA/Sub"));
            Assert.IsTrue(CodesysOperations.IsCyclicMovePath("folderA", "FolderA\\Sub\\Deep"));
            Assert.IsFalse(CodesysOperations.IsCyclicMovePath("FolderA", "FolderB"));
            Assert.IsFalse(CodesysOperations.IsCyclicMovePath("FolderA", "FolderAB"));
            Assert.IsFalse(CodesysOperations.IsCyclicMovePath("FolderA/PRG_Test", "FolderB"));
        }

        [TestMethod]
        public void TestMovePouAndRenamePouValidation()
        {
            // Missing target_folder
            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/call\",\"params\":{\"name\":\"move_pou\",\"arguments\":{\"name\":\"PRG_A\"}}}")));
            // Missing name/names
            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":2,\"method\":\"tools/call\",\"params\":{\"name\":\"move_pou\",\"arguments\":{\"target_folder\":\"Motion\"}}}")));
            // Protected root move
            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":3,\"method\":\"tools/call\",\"params\":{\"name\":\"move_pou\",\"arguments\":{\"name\":\"Application\",\"target_folder\":\"Motion\"}}}")));
            // Missing new_name
            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":4,\"method\":\"tools/call\",\"params\":{\"name\":\"rename_pou\",\"arguments\":{\"name\":\"PRG_A\"}}}")));
            // Invalid IEC identifier
            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":5,\"method\":\"tools/call\",\"params\":{\"name\":\"rename_pou\",\"arguments\":{\"name\":\"PRG_A\",\"new_name\":\"123 Bad\"}}}")));
            // Protected root rename
            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":6,\"method\":\"tools/call\",\"params\":{\"name\":\"rename_pou\",\"arguments\":{\"name\":\"Device\",\"new_name\":\"MyDevice\"}}}")));
        }
    }
}
