using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Web.Script.Serialization;
using CodesysMcp;

namespace CodesysMcpTests
{
    public class CompilerMessagesCategoryTests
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

        [TestMethod]
        public void TestToolsListContainsGetMessageCategories()
        {
            var res = Call("{\"jsonrpc\": \"2.0\", \"id\": 1, \"method\": \"tools/list\"}");
            Assert.IsNotNull(res, "Response should not be null");
            var result = res["result"] as Dictionary<string, object>;
            Assert.IsNotNull(result, "Result should not be null");
            var tools = result["tools"] as ArrayList;
            Assert.IsNotNull(tools, "Tools should not be null");

            bool foundGetCategories = false;
            bool foundCompilerMessagesWithCategory = false;

            foreach (Dictionary<string, object> tool in tools)
            {
                string name = tool["name"] as string;
                if (name == "get_message_categories")
                {
                    foundGetCategories = true;
                }
                else if (name == "get_compiler_messages")
                {
                    var schema = tool["inputSchema"] as Dictionary<string, object>;
                    if (schema != null && schema.ContainsKey("properties"))
                    {
                        var props = schema["properties"] as Dictionary<string, object>;
                        if (props != null && props.ContainsKey("category") && props.ContainsKey("min_severity"))
                        {
                            foundCompilerMessagesWithCategory = true;
                        }
                    }
                }
            }

            Assert.IsTrue(foundGetCategories, "tools/list must contain 'get_message_categories'");
            Assert.IsTrue(foundCompilerMessagesWithCategory, "get_compiler_messages schema must contain 'category' and 'min_severity'");
        }

        [TestMethod]
        public void TestGetMessageCategoriesOfflineReturnsStructure()
        {
            var res = Call("{\"jsonrpc\": \"2.0\", \"id\": 2, \"method\": \"tools/call\", \"params\": {\"name\": \"get_message_categories\", \"arguments\": {}}}");
            Assert.IsNotNull(res, "Response should not be null");
            var result = res["result"] as Dictionary<string, object>;
            Assert.IsNotNull(result, "Result should not be null");

            var content = result["content"] as ArrayList;
            Assert.IsNotNull(content, "Content should not be null");
            Assert.IsTrue(content.Count > 0, "Content should not be empty");

            var item = content[0] as Dictionary<string, object>;
            string text = item["text"] as string;
            Assert.IsNotNull(text, "Text payload should not be null");

            var data = _json.Deserialize<Dictionary<string, object>>(text);
            Assert.IsTrue(data.ContainsKey("categories"), "Result json must contain 'categories' property");
        }

        [TestMethod]
        public void TestGetCompilerMessagesWithCategoryParamOffline()
        {
            var res = Call("{\"jsonrpc\": \"2.0\", \"id\": 3, \"method\": \"tools/call\", \"params\": {\"name\": \"get_compiler_messages\", \"arguments\": {\"category\": \"Build\", \"min_severity\": \"Warning\"}}}");
            Assert.IsNotNull(res, "Response should not be null");
            var result = res["result"] as Dictionary<string, object>;
            Assert.IsNotNull(result, "Result should not be null");

            var content = result["content"] as ArrayList;
            Assert.IsNotNull(content, "Content should not be null");
            var item = content[0] as Dictionary<string, object>;
            string text = item["text"] as string;
            Assert.IsNotNull(text, "Text payload should not be null");

            var data = _json.Deserialize<Dictionary<string, object>>(text);
            Assert.IsTrue(data.ContainsKey("messages"), "Result json must contain 'messages'");
            Assert.IsTrue(data.ContainsKey("errorCount"), "Result json must contain 'errorCount'");
        }

        [TestMethod]
        public void TestCompilerMessageResultHasCategoryProperty()
        {
            PropertyInfo prop = typeof(CompilerMessageResult).GetProperty("category");
            Assert.IsNotNull(prop, "CompilerMessageResult must have a 'category' property");
            Assert.AreEqual(typeof(string), prop.PropertyType, "'category' property must be of type string");
        }

        [TestMethod]
        public void TestResolveMessageCategoryGuid_DefaultScriptAndGuidParsing()
        {
            var method = typeof(CodesysContext).GetMethod("ResolveMessageCategoryGuid", BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(method, "CodesysContext.ResolveMessageCategoryGuid should exist");

            Func<string, Guid?> resolve = cat => (Guid?)method.Invoke(null, new object[] { null, cat });

            Assert.AreEqual(CodesysContext.ScriptMessagesCategoryGuid, resolve(null));
            Assert.AreEqual(CodesysContext.ScriptMessagesCategoryGuid, resolve(""));
            Assert.AreEqual(CodesysContext.ScriptMessagesCategoryGuid, resolve("script"));
            Assert.AreEqual(CodesysContext.ScriptMessagesCategoryGuid, resolve("script message"));
            Assert.AreEqual(CodesysContext.ScriptMessagesCategoryGuid, resolve("Script Messages"));

            var customGuid = new Guid("d4129827-8acf-4df7-8782-9bb8df720749");
            Assert.AreEqual(customGuid, resolve("d4129827-8acf-4df7-8782-9bb8df720749"));
            Assert.AreEqual(customGuid, resolve("{d4129827-8acf-4df7-8782-9bb8df720749}"));
            Assert.IsNull(resolve("NonExistentCategory"));
        }

        [TestMethod]
        public void TestFormatScriptMessage_WithAndWithoutErrorNumber()
        {
            Assert.AreEqual("[Information] Bootstrap complete", CodesysContext.FormatScriptMessageText("Information", null, 0, "Bootstrap complete"));
            Assert.AreEqual("[Error] C123: Unknown identifier", CodesysContext.FormatScriptMessageText("Error", "C", 123, "Unknown identifier"));
            Assert.AreEqual("[Warning] 42: Check value", CodesysContext.FormatScriptMessageText("Warning", "", 42, "Check value"));
        }

        [TestMethod]
        public void TestMcpIdeMessageImplementsIMessageContract()
        {
            var method = typeof(CodesysContext).GetMethod("CreateIdeMessage", BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(method, "CodesysContext.CreateIdeMessage should exist");
            var sevParamType = method.GetParameters()[1].ParameterType;
            object warningSev = Enum.Parse(sevParamType, "Warning");
            object msg = method.Invoke(null, new object[] { "[CodesysMcp] Hello IDE", warningSev });
            Assert.IsNotNull(msg);
            Assert.AreEqual("[CodesysMcp] Hello IDE", msg.GetType().GetProperty("Text").GetValue(msg, null));
            Assert.AreEqual(warningSev, msg.GetType().GetProperty("Severity").GetValue(msg, null));
            Assert.AreEqual(Guid.Empty, msg.GetType().GetProperty("ObjectGuid").GetValue(msg, null));
            Assert.AreEqual(0, msg.GetType().GetProperty("ProjectHandle").GetValue(msg, null));
            Assert.AreEqual(0L, msg.GetType().GetProperty("Position").GetValue(msg, null));
        }

        [TestMethod]
        public void TestResolveSeverityHandlesUintUnderlyingEnum()
        {
            var method = typeof(CodesysContext).GetMethod("ResolveSeverity", BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(method, "CodesysContext.ResolveSeverity should exist");

            Assert.AreEqual("FatalError", method.Invoke(null, new object[] { 1 }).ToString());
            Assert.AreEqual("Error", method.Invoke(null, new object[] { 2 }).ToString());
            Assert.AreEqual("Warning", method.Invoke(null, new object[] { 4 }).ToString());
            Assert.AreEqual("Information", method.Invoke(null, new object[] { 8 }).ToString());
            Assert.AreEqual("Text", method.Invoke(null, new object[] { 16 }).ToString());
            Assert.AreEqual("Information", method.Invoke(null, new object[] { 999 }).ToString());
            Assert.AreEqual("Information", method.Invoke(null, new object[] { -1 }).ToString());
        }
    }
}
