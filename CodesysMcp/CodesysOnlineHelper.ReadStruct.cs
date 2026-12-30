using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;

namespace CodesysMcp
{
    public static partial class CodesysOnlineHelper
    {
        private const int ReadStructDefaultMaxDepth = 6;
        private const int ReadStructDefaultMaxElements = 500;
        private const int ReadStructDefaultMaxArrayLength = 64;
        private const int ReadStructChunkSize = 256;
        private const int ReadStructMaxTruncatedPaths = 32;

        internal enum StructNodeKind
        {
            Leaf,
            Struct,
            Array,
            Truncated
        }

        internal class StructSchemaNode
        {
            public StructNodeKind Kind { get; set; }
            public string Expression { get; set; }
            public string TypeName { get; set; }
            public string TruncationReason { get; set; }
            public List<KeyValuePair<string, StructSchemaNode>> Fields { get; set; } = new List<KeyValuePair<string, StructSchemaNode>>();
            public List<StructSchemaNode> Elements { get; set; } = new List<StructSchemaNode>();
            public int ArrayLowerBound { get; set; }
            public int ArrayUpperBound { get; set; }
        }

        internal class StructTraversalContext
        {
            public bool Recursive { get; set; }
            public int MaxDepth { get; set; }
            public int MaxElements { get; set; }
            public int MaxArrayLength { get; set; }
            public HashSet<string> RootMemberFilter { get; set; }
            public List<string> LeafExpressions { get; } = new List<string>();
            public bool Truncated { get; set; }
            public HashSet<string> TruncationReasons { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            public List<string> TruncatedPaths { get; } = new List<string>();

            public void RecordTruncation(string reason, string path)
            {
                Truncated = true;
                if (!string.IsNullOrEmpty(reason))
                {
                    TruncationReasons.Add(reason);
                }
                if (!string.IsNullOrEmpty(path) && TruncatedPaths.Count < ReadStructMaxTruncatedPaths && !TruncatedPaths.Contains(path))
                {
                    TruncatedPaths.Add(path);
                }
            }

            public bool CanAddLeaf()
            {
                return LeafExpressions.Count < MaxElements;
            }
        }

        public class StructFieldSpec
        {
            public string Name { get; set; }
            public string TypeSpec { get; set; }
        }

        public class ParsedStructDeclaration
        {
            public string BaseType { get; set; }
            public List<StructFieldSpec> Fields { get; set; } = new List<StructFieldSpec>();
        }

        public class ArrayDimensionSpec
        {
            public int LowerBound { get; set; }
            public int UpperBound { get; set; }
            public int Length => UpperBound >= LowerBound ? (UpperBound - LowerBound + 1) : 0;
        }

        public class ParsedArrayTypeSpec
        {
            public List<ArrayDimensionSpec> Dimensions { get; set; } = new List<ArrayDimensionSpec>();
            public string ElementTypeSpec { get; set; }
        }

        public static ReadStructResult ReadStruct(string structName, List<string> memberNames = null)
        {
            return ReadStruct(
                structName,
                memberNames,
                recursive: true,
                maxDepth: ReadStructDefaultMaxDepth,
                maxElements: ReadStructDefaultMaxElements,
                maxArrayLength: ReadStructDefaultMaxArrayLength);
        }

        public static ReadStructResult ReadStruct(
            string structName,
            List<string> memberNames,
            bool recursive,
            int maxDepth = ReadStructDefaultMaxDepth,
            int maxElements = ReadStructDefaultMaxElements,
            int maxArrayLength = ReadStructDefaultMaxArrayLength)
        {
            return CodesysContext.RunOnPrimaryThread(() =>
            {
                var sw = Stopwatch.StartNew();
                int effMaxDepth = Math.Max(1, Math.Min(16, maxDepth));
                int effMaxElements = Math.Max(1, Math.Min(2000, maxElements));
                int effMaxArrayLen = Math.Max(1, Math.Min(1000, maxArrayLength));

                var result = new ReadStructResult
                {
                    variable = structName,
                    maxDepth = effMaxDepth,
                    maxElements = effMaxElements,
                    maxArrayLength = effMaxArrayLen
                };

                if (string.IsNullOrWhiteSpace(structName))
                {
                    sw.Stop();
                    result.elapsedMs = sw.ElapsedMilliseconds;
                    result.success = false;
                    result.message = "Parameter 'structName' is required.";
                    return result;
                }

                string rootExpr = structName.Trim();
                var onlineApp = GetOrCreateOnlineApp();
                EnsureOnlineMethodsCached(onlineApp);

                var ctx = new StructTraversalContext
                {
                    Recursive = recursive,
                    MaxDepth = effMaxDepth,
                    MaxElements = effMaxElements,
                    MaxArrayLength = effMaxArrayLen
                };

                if (memberNames != null && memberNames.Count > 0)
                {
                    ctx.RootMemberFilter = new HashSet<string>(
                        memberNames.Where(m => !string.IsNullOrWhiteSpace(m)).Select(m => m.Trim()),
                        StringComparer.OrdinalIgnoreCase);
                }

                StructSchemaNode rootNode = null;
                string schemaSource = null;

                // Tier 1: Official CODESYS Compiler LanguageModel
                rootNode = TryBuildSchemaFromLanguageModel(onlineApp, rootExpr, ctx, out string lmTypeName);
                if (rootNode != null && (rootNode.Kind == StructNodeKind.Struct || rootNode.Kind == StructNodeKind.Array))
                {
                    schemaSource = "compiler_lm";
                    result.typeName = lmTypeName;
                }
                else
                {
                    // Reset traversal state before fallback
                    ctx.LeafExpressions.Clear();
                    ctx.Truncated = false;
                    ctx.TruncationReasons.Clear();
                    ctx.TruncatedPaths.Clear();
                    rootNode = null;
                }

                // Tier 2: Project AST / DUT Declaration Fallback
                if (rootNode == null)
                {
                    rootNode = TryBuildSchemaFromProjectDeclarations(rootExpr, ctx, out string astTypeName);
                    if (rootNode != null && (rootNode.Kind == StructNodeKind.Struct || rootNode.Kind == StructNodeKind.Array))
                    {
                        schemaSource = "dut_ast";
                        result.typeName = astTypeName;
                    }
                    else
                    {
                        ctx.LeafExpressions.Clear();
                        ctx.Truncated = false;
                        ctx.TruncationReasons.Clear();
                        ctx.TruncatedPaths.Clear();
                        rootNode = null;
                    }
                }

                // Materialize Tier 1 / Tier 2 schema in chunked batch reads
                if (rootNode != null)
                {
                    var leafValues = ReadExpressionsChunked(ctx.LeafExpressions);
                    object rootVal = MaterializeSchemaNode(rootNode, leafValues);

                    sw.Stop();
                    result.value = rootVal;
                    if (rootVal is Dictionary<string, object> rootDict)
                    {
                        result.values = rootDict;
                    }
                    result.leafCount = ctx.LeafExpressions.Count;
                    result.truncated = ctx.Truncated;
                    result.truncationReasons = ctx.TruncationReasons.ToList();
                    result.truncatedPaths = ctx.TruncatedPaths;
                    result.schemaSource = schemaSource;
                    result.elapsedMs = sw.ElapsedMilliseconds;
                    result.success = true;
                    result.message = ctx.Truncated
                        ? $"Read '{rootExpr}' ({result.typeName ?? rootNode.Kind.ToString()}) with {result.leafCount} leaf value(s) via {schemaSource} (truncated: {string.Join(", ", result.truncationReasons)}) in {result.elapsedMs}ms."
                        : $"Successfully read '{rootExpr}' ({result.typeName ?? rootNode.Kind.ToString()}) with {result.leafCount} leaf value(s) via {schemaSource} in {result.elapsedMs}ms.";
                    return result;
                }

                // Explicit member list fallback (100% backward compatible when schema is unavailable)
                if (ctx.RootMemberFilter != null && ctx.RootMemberFilter.Count > 0)
                {
                    var exprs = memberNames.Where(m => !string.IsNullOrWhiteSpace(m)).Select(m => $"{rootExpr}.{m.Trim()}").ToList();
                    var leafValues = ReadExpressionsChunked(exprs);
                    var dict = new Dictionary<string, object>();
                    foreach (var m in memberNames)
                    {
                        if (string.IsNullOrWhiteSpace(m)) continue;
                        string key = m.Trim();
                        string expr = $"{rootExpr}.{key}";
                        if (leafValues.TryGetValue(expr, out string val))
                        {
                            dict[key] = NormalizeIecValue(val);
                        }
                    }

                    sw.Stop();
                    result.values = dict;
                    result.value = dict;
                    result.leafCount = exprs.Count;
                    result.schemaSource = "explicit_members";
                    result.elapsedMs = sw.ElapsedMilliseconds;
                    result.success = true;
                    result.message = $"Successfully read struct '{rootExpr}' with {dict.Count} explicit member(s) in {result.elapsedMs}ms.";
                    return result;
                }

                // Tier 3: Direct read_value tuple parsing fallback
                var readValMethod = _cachedReadValueMethod;
                if (readValMethod != null)
                {
                    try
                    {
                        var rawVal = readValMethod.Invoke(onlineApp, new object[] { rootExpr })?.ToString();
                        result.rawText = rawVal;
                        if (!string.IsNullOrEmpty(rawVal) && rawVal.Trim().StartsWith("(") && rawVal.Trim().EndsWith(")"))
                        {
                            var parsed = ParseIecStructString(rawVal);
                            if (parsed.Count > 0)
                            {
                                sw.Stop();
                                result.values = parsed;
                                result.value = parsed;
                                result.leafCount = parsed.Count;
                                result.schemaSource = "direct_tuple";
                                result.elapsedMs = sw.ElapsedMilliseconds;
                                result.success = true;
                                result.message = $"Successfully read struct '{rootExpr}' with {parsed.Count} field(s) via direct tuple in {result.elapsedMs}ms.";
                                return result;
                            }
                        }
                    }
                    catch { }
                }

                sw.Stop();
                result.elapsedMs = sw.ElapsedMilliseconds;
                result.success = false;
                result.message = $"Could not determine members for struct '{rootExpr}'. Please provide memberNames or ensure DUT exists in project.";
                return result;
            });
        }

        private static Dictionary<string, string> ReadExpressionsChunked(List<string> expressions)
        {
            var merged = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (expressions == null || expressions.Count == 0) return merged;

            for (int offset = 0; offset < expressions.Count; offset += ReadStructChunkSize)
            {
                int count = Math.Min(ReadStructChunkSize, expressions.Count - offset);
                var chunk = expressions.GetRange(offset, count);
                var chunkRes = ReadVariables(chunk);
                if (chunkRes?.values != null)
                {
                    foreach (var kv in chunkRes.values)
                    {
                        merged[kv.Key] = kv.Value;
                    }
                }
            }
            return merged;
        }

        private static object MaterializeSchemaNode(StructSchemaNode node, Dictionary<string, string> leafValues)
        {
            if (node == null) return null;

            switch (node.Kind)
            {
                case StructNodeKind.Leaf:
                    if (leafValues != null && leafValues.TryGetValue(node.Expression, out string rawVal))
                    {
                        return NormalizeIecValue(rawVal);
                    }
                    return string.Empty;

                case StructNodeKind.Truncated:
                    return $"<truncated: {node.TruncationReason ?? "limit"}>";

                case StructNodeKind.Struct:
                    var dict = new Dictionary<string, object>();
                    foreach (var field in node.Fields)
                    {
                        dict[field.Key] = MaterializeSchemaNode(field.Value, leafValues);
                    }
                    return dict;

                case StructNodeKind.Array:
                    var list = new List<object>(node.Elements.Count);
                    foreach (var elem in node.Elements)
                    {
                        list.Add(MaterializeSchemaNode(elem, leafValues));
                    }
                    return list;

                default:
                    return null;
            }
        }

        #region Tier 1: CODESYS Compiler LanguageModel

        private static object GetLanguageModelManagerSafe()
        {
            try
            {
                var siType = typeof(_3S.CoDeSys.Core.SystemInstances);
                var prop = siType.GetProperty("LanguageModelMgrOrNull", BindingFlags.Public | BindingFlags.Static)
                    ?? siType.GetProperty("LanguageModelMgr", BindingFlags.Public | BindingFlags.Static);
                return prop?.GetValue(null, null);
            }
            catch
            {
                return null;
            }
        }

        private static object ResolveCompileContextSafe(object lmMgr, object onlineApp)
        {
            if (lmMgr == null) return null;
            Type lmType = lmMgr.GetType();

            // 1. Try matching active application's GUID via _scriptObject.guid
            try
            {
                var scriptObjField = onlineApp?.GetType().GetField("_scriptObject", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                object scriptObj = scriptObjField?.GetValue(onlineApp);
                if (scriptObj != null)
                {
                    object guidVal = GetPropertyValueSafe(scriptObj, "guid") ?? GetPropertyValueSafe(scriptObj, "Guid");
                    if (guidVal is Guid appGuid && appGuid != Guid.Empty)
                    {
                        var getCtxMethod = FindMethodIncludingInterfaces(lmType, "GetCompileContext", new[] { typeof(Guid) });
                        object ctx = getCtxMethod?.Invoke(lmMgr, new object[] { appGuid });
                        if (ctx != null) return ctx;
                    }
                }
            }
            catch { }

            // 2. Fallback: first non-null compile context
            try
            {
                if (GetPropertyValueSafe(lmMgr, "CompileContexts") is IEnumerable contexts)
                {
                    foreach (var c in contexts)
                    {
                        if (c != null) return c;
                    }
                }
            }
            catch { }

            return null;
        }

        private static MethodInfo FindMethodIncludingInterfaces(Type type, string methodName, Type[] exactParamTypes)
        {
            if (type == null || string.IsNullOrEmpty(methodName)) return null;
            const BindingFlags ConcreteFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            const BindingFlags IfaceFlags = BindingFlags.Instance | BindingFlags.Public;

            var direct = type.GetMethod(methodName, ConcreteFlags, null, exactParamTypes ?? Type.EmptyTypes, null);
            if (direct != null) return direct;

            foreach (var iface in type.GetInterfaces())
            {
                var m = iface.GetMethod(methodName, IfaceFlags, null, exactParamTypes ?? Type.EmptyTypes, null);
                if (m != null) return m;
            }
            return null;
        }

        private static MethodInfo FindMethodByParamCountIncludingInterfaces(Type type, string methodName, int paramCount)
        {
            if (type == null || string.IsNullOrEmpty(methodName)) return null;
            const BindingFlags ConcreteFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            const BindingFlags IfaceFlags = BindingFlags.Instance | BindingFlags.Public;

            var direct = type.GetMethods(ConcreteFlags).FirstOrDefault(x => x.Name == methodName && x.GetParameters().Length == paramCount);
            if (direct != null) return direct;

            foreach (var iface in type.GetInterfaces())
            {
                var m = iface.GetMethods(IfaceFlags).FirstOrDefault(x => x.Name == methodName && x.GetParameters().Length == paramCount);
                if (m != null) return m;
            }
            return null;
        }

        public static object GetPropertyValueSafe(object obj, string propName)
        {
            if (obj == null || string.IsNullOrEmpty(propName)) return null;
            try
            {
                Type type = obj.GetType();
                var prop = type.GetProperty(propName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.IgnoreCase);
                if (prop != null) return prop.GetValue(obj, null);

                foreach (var iface in type.GetInterfaces())
                {
                    prop = iface.GetProperty(propName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.IgnoreCase);
                    if (prop != null) return prop.GetValue(obj, null);
                }
            }
            catch { }
            return null;
        }

        private static int InvokeArrayBorderIntSafe(object dim, string methodName, object scope, out bool valid)
        {
            valid = false;
            if (dim == null) return 0;
            try
            {
                var m = FindMethodByParamCountIncludingInterfaces(dim.GetType(), methodName, 2);
                if (m == null) return 0;

                object[] invokeArgs = new object[] { false, scope };
                object ret = m.Invoke(dim, invokeArgs);
                if (invokeArgs[0] is bool bVal) valid = bVal;
                if (ret is int iVal) return iVal;
            }
            catch { }
            return 0;
        }

        private static string GetTypeClassName(object typeObj)
        {
            object cls = GetPropertyValueSafe(typeObj, "Class");
            return cls?.ToString() ?? string.Empty;
        }

        private static object InvokeGetSignatureById(object compileContext, int signatureId)
        {
            if (compileContext == null) return null;
            try
            {
                var m = FindMethodIncludingInterfaces(compileContext.GetType(), "GetSignatureById", new[] { typeof(int) });
                return m?.Invoke(compileContext, new object[] { signatureId });
            }
            catch
            {
                return null;
            }
        }

        private static StructSchemaNode TryBuildSchemaFromLanguageModel(
            object onlineApp,
            string rootExpr,
            StructTraversalContext ctx,
            out string rootTypeName)
        {
            rootTypeName = null;
            if (onlineApp == null) return null;

            try
            {
                var getVarRefMethod = FindMethodIncludingInterfaces(onlineApp.GetType(), "GetOnlineVarRef", new[] { typeof(string) });
                if (getVarRefMethod == null)
                {
                    CodesysContext.LogToIde($"[read_struct] compiler_lm fallback for '{rootExpr}': GetOnlineVarRef not found");
                    return null;
                }

                object varRef = getVarRefMethod.Invoke(onlineApp, new object[] { rootExpr });
                if (varRef == null)
                {
                    CodesysContext.LogToIde($"[read_struct] compiler_lm fallback for '{rootExpr}': GetOnlineVarRef returned null");
                    return null;
                }

                object exprObj = GetPropertyValueSafe(varRef, "Expression");
                object typeObj = GetPropertyValueSafe(exprObj, "Type");
                if (typeObj == null)
                {
                    CodesysContext.LogToIde($"[read_struct] compiler_lm fallback for '{rootExpr}': expr={exprObj?.GetType().Name ?? "null"}, Type=null");
                    return null;
                }

                object lmMgr = GetLanguageModelManagerSafe();
                object compileContext = ResolveCompileContextSafe(lmMgr, onlineApp);
                if (compileContext == null)
                {
                    CodesysContext.LogToIde($"[read_struct] compiler_lm fallback for '{rootExpr}': lmMgr={lmMgr?.GetType().Name ?? "null"}, compileContext=null");
                    return null;
                }

                object globalScope = null;
                try
                {
                    var createScopeMethod = FindMethodIncludingInterfaces(compileContext.GetType(), "CreateGlobalIScope", Type.EmptyTypes);
                    globalScope = createScopeMethod?.Invoke(compileContext, null);
                }
                catch { }

                var activeSigIds = new HashSet<int>();
                var node = BuildLanguageModelNode(rootExpr, typeObj, compileContext, globalScope, depth: 0, activeSigIds, ctx);
                rootTypeName = node?.TypeName;
                if (node == null || (node.Kind != StructNodeKind.Struct && node.Kind != StructNodeKind.Array))
                {
                    CodesysContext.LogToIde($"[read_struct] compiler_lm fallback for '{rootExpr}': resolved node kind={node?.Kind.ToString() ?? "null"}, type={node?.TypeName ?? GetTypeClassName(typeObj)}");
                }
                return node;
            }
            catch (Exception ex)
            {
                CodesysContext.LogToIde($"[read_struct] compiler_lm fallback for '{rootExpr}': {ex.GetType().Name}: {ex.Message}");
                return null;
            }
        }

        private static StructSchemaNode BuildLanguageModelNode(
            string expr,
            object typeObj,
            object compileContext,
            object globalScope,
            int depth,
            HashSet<int> activeSigIds,
            StructTraversalContext ctx)
        {
            if (typeObj == null)
            {
                return MakeLeafNode(expr, null, ctx);
            }

            string typeClass = GetTypeClassName(typeObj);

            // Unwrap Subrange or Alias only (never Enum/Pointer/Reference/String/WString)
            if (string.Equals(typeClass, "Subrange", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(typeClass, "Alias", StringComparison.OrdinalIgnoreCase))
            {
                object baseType = GetPropertyValueSafe(typeObj, "BaseType") ?? GetPropertyValueSafe(typeObj, "Base");
                if (baseType != null && !ReferenceEquals(baseType, typeObj))
                {
                    return BuildLanguageModelNode(expr, baseType, compileContext, globalScope, depth, activeSigIds, ctx);
                }
            }

            // Array
            if (string.Equals(typeClass, "Array", StringComparison.OrdinalIgnoreCase))
            {
                if (depth >= ctx.MaxDepth)
                {
                    ctx.RecordTruncation("max_depth", expr);
                    return new StructSchemaNode { Kind = StructNodeKind.Truncated, Expression = expr, TypeName = "ARRAY", TruncationReason = "max_depth" };
                }
                if (!ctx.Recursive && depth >= 1)
                {
                    ctx.RecordTruncation("non_recursive", expr);
                    return new StructSchemaNode { Kind = StructNodeKind.Truncated, Expression = expr, TypeName = "ARRAY", TruncationReason = "non_recursive" };
                }

                object elemType = GetPropertyValueSafe(typeObj, "Base");
                var dimsObj = GetPropertyValueSafe(typeObj, "Dimensions") as Array;
                if (elemType == null || dimsObj == null || dimsObj.Length == 0)
                {
                    return MakeLeafNode(expr, "ARRAY", ctx);
                }

                var dims = new List<ArrayDimensionSpec>(dimsObj.Length);
                foreach (var dim in dimsObj)
                {
                    int low = InvokeArrayBorderIntSafe(dim, "LowerBorderInt", globalScope, out bool lowValid);
                    int high = InvokeArrayBorderIntSafe(dim, "UpperBorderInt", globalScope, out bool highValid);
                    if (!lowValid || !highValid || high < low)
                    {
                        return MakeLeafNode(expr, "ARRAY", ctx);
                    }
                    dims.Add(new ArrayDimensionSpec { LowerBound = low, UpperBound = high });
                }

                return BuildArrayNodeRecursive(
                    expr,
                    dims,
                    dimIdx: 0,
                    indexPrefix: new List<int>(),
                    depth: depth,
                    elemTypeName: null,
                    buildElement: (elemExpr, elemDepth) => BuildLanguageModelNode(elemExpr, elemType, compileContext, globalScope, elemDepth, activeSigIds, ctx),
                    ctx: ctx);
            }

            // Userdef (Struct / Union / Type / FB / Program)
            if (string.Equals(typeClass, "Userdef", StringComparison.OrdinalIgnoreCase))
            {
                object sigIdObj = GetPropertyValueSafe(typeObj, "SignatureId");
                int sigId = sigIdObj is int id ? id : 0;
                object sig = sigId != 0 ? InvokeGetSignatureById(compileContext, sigId) : null;

                // Fallback 1: UserdefType.GetSignature(IScope)
                if (sig == null)
                {
                    try
                    {
                        var getSigMethod = FindMethodByParamCountIncludingInterfaces(typeObj.GetType(), "GetSignature", 1);
                        if (getSigMethod != null)
                        {
                            sig = getSigMethod.Invoke(typeObj, new object[] { globalScope });
                        }
                    }
                    catch { }
                }

                // Fallback 2: globalScope.FindSignature(string)
                if (sig == null && globalScope != null)
                {
                    try
                    {
                        string qn = GetQualifiedTypeName(typeObj);
                        if (!string.IsNullOrWhiteSpace(qn))
                        {
                            var findSigMethod = FindMethodIncludingInterfaces(globalScope.GetType(), "FindSignature", new[] { typeof(string) });
                            if (findSigMethod?.Invoke(globalScope, new object[] { qn }) is IEnumerable found)
                            {
                                foreach (var item in found)
                                {
                                    if (item != null) { sig = item; break; }
                                }
                            }
                        }
                    }
                    catch { }
                }

                if (sig == null)
                {
                    string qn = GetQualifiedTypeName(typeObj);
                    if (depth == 0)
                    {
                        CodesysContext.LogToIde($"[read_struct] compiler_lm Userdef sig=null for '{expr}' (sigId={sigId}, type={qn})");
                    }
                    return MakeLeafNode(expr, qn, ctx);
                }

                if (sigId == 0)
                {
                    object resolvedIdObj = GetPropertyValueSafe(sig, "Id");
                    if (resolvedIdObj is int rid) sigId = rid;
                }

                string sigName = GetPropertyValueSafe(sig, "Name")?.ToString() ?? GetQualifiedTypeName(typeObj);
                string pouType = GetPropertyValueSafe(sig, "POUType")?.ToString() ?? string.Empty;

                bool isStructOrUnion = string.Equals(pouType, "Struct", StringComparison.OrdinalIgnoreCase) ||
                                       string.Equals(pouType, "Union", StringComparison.OrdinalIgnoreCase) ||
                                       string.Equals(pouType, "Type", StringComparison.OrdinalIgnoreCase);
                bool isRootPou = depth == 0 && (
                    string.Equals(pouType, "FunctionBlock", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(pouType, "Program", StringComparison.OrdinalIgnoreCase));

                if (!isStructOrUnion && !isRootPou)
                {
                    if (depth == 0)
                    {
                        CodesysContext.LogToIde($"[read_struct] compiler_lm Userdef non-expandable for '{expr}' (sigId={sigId}, sigFound=True, pouType={pouType}, type={sigName})");
                    }
                    // Do not expand nested FunctionBlock internals (e.g. TON, MC_Power)
                    return MakeLeafNode(expr, sigName, ctx);
                }

                if (depth >= ctx.MaxDepth)
                {
                    ctx.RecordTruncation("max_depth", expr);
                    return new StructSchemaNode { Kind = StructNodeKind.Truncated, Expression = expr, TypeName = sigName, TruncationReason = "max_depth" };
                }
                if (!ctx.Recursive && depth >= 1)
                {
                    ctx.RecordTruncation("non_recursive", expr);
                    return new StructSchemaNode { Kind = StructNodeKind.Truncated, Expression = expr, TypeName = sigName, TruncationReason = "non_recursive" };
                }
                if (sigId != 0 && !activeSigIds.Add(sigId))
                {
                    ctx.RecordTruncation("cycle", expr);
                    return new StructSchemaNode { Kind = StructNodeKind.Truncated, Expression = expr, TypeName = sigName, TruncationReason = "cycle" };
                }

                try
                {
                    var fields = CollectSignatureFieldsWithInheritance(sig, compileContext, isRootPou);
                    if (fields.Count == 0 && isStructOrUnion)
                    {
                        if (depth == 0)
                        {
                            CodesysContext.LogToIde($"[read_struct] compiler_lm Userdef has 0 fields for '{expr}' (sigId={sigId}, sigFound=True, pouType={pouType}, type={sigName})");
                        }
                        return MakeLeafNode(expr, sigName, ctx);
                    }

                    var node = new StructSchemaNode
                    {
                        Kind = StructNodeKind.Struct,
                        Expression = expr,
                        TypeName = sigName
                    };

                    foreach (var fieldVar in fields)
                    {
                        string fieldName = GetPropertyValueSafe(fieldVar, "Name")?.ToString();
                        if (string.IsNullOrWhiteSpace(fieldName)) continue;
                        if (depth == 0 && ctx.RootMemberFilter != null && !ctx.RootMemberFilter.Contains(fieldName))
                            continue;

                        string fieldExpr = $"{expr}.{fieldName}";
                        object fieldType = GetPropertyValueSafe(fieldVar, "CompiledType") ?? GetPropertyValueSafe(fieldVar, "Type");

                        if (!ctx.CanAddLeaf() && IsDefinitelyScalarType(fieldType))
                        {
                            ctx.RecordTruncation("max_elements", fieldExpr);
                            break;
                        }

                        var child = BuildLanguageModelNode(fieldExpr, fieldType, compileContext, globalScope, depth + 1, activeSigIds, ctx);
                        node.Fields.Add(new KeyValuePair<string, StructSchemaNode>(fieldName, child));

                        if (!ctx.CanAddLeaf() && ctx.Truncated && ctx.TruncationReasons.Contains("max_elements"))
                        {
                            break;
                        }
                    }

                    return node;
                }
                finally
                {
                    if (sigId != 0) activeSigIds.Remove(sigId);
                }
            }

            // All other types (primitives, Enum, String, WString, Pointer, Reference) are leaves
            return MakeLeafNode(expr, typeClass, ctx);
        }

        private static bool IsDefinitelyScalarType(object typeObj)
        {
            if (typeObj == null) return true;
            string cls = GetTypeClassName(typeObj);
            return !string.Equals(cls, "Array", StringComparison.OrdinalIgnoreCase) &&
                   !string.Equals(cls, "Userdef", StringComparison.OrdinalIgnoreCase);
        }

        private static string GetQualifiedTypeName(object typeObj)
        {
            object qn = GetPropertyValueSafe(typeObj, "Name");
            return qn?.ToString();
        }

        private static List<object> CollectSignatureFieldsWithInheritance(object sig, object compileContext, bool includeIoVars)
        {
            var chain = new List<object>();
            var visited = new HashSet<int>();
            object current = sig;
            while (current != null)
            {
                object idObj = GetPropertyValueSafe(current, "Id");
                int id = idObj is int i ? i : 0;
                if (id != 0 && !visited.Add(id)) break;
                chain.Add(current);

                object baseIdObj = GetPropertyValueSafe(current, "BaseSignatureId");
                int baseId = baseIdObj is int bi ? bi : 0;
                current = baseId != 0 ? InvokeGetSignatureById(compileContext, baseId) : null;
            }

            chain.Reverse(); // base fields first

            var result = new List<object>();
            var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var s in chain)
            {
                var lists = includeIoVars
                    ? new[] { "Inputs", "Outputs", "InOuts", "Locals", "All" }
                    : new[] { "Locals", "All" };

                foreach (string propName in lists)
                {
                    var items = GetPropertyValueSafe(s, propName) as IEnumerable;
                    if (items == null) continue;
                    int addedFromList = 0;
                    foreach (var item in items)
                    {
                        if (item == null) continue;
                        string name = GetPropertyValueSafe(item, "Name")?.ToString();
                        if (string.IsNullOrWhiteSpace(name)) continue;
                        if (seenNames.Add(name))
                        {
                            result.Add(item);
                            addedFromList++;
                        }
                    }
                    // For Struct/Union, if Locals had fields, don't scan All redundantly
                    if (!includeIoVars && propName == "Locals" && addedFromList > 0)
                        break;
                }
            }

            return result;
        }

        #endregion

        #region Tier 2: Project AST / DUT Declaration Fallback (Pure & Testable)

        private static StructSchemaNode TryBuildSchemaFromProjectDeclarations(
            string rootExpr,
            StructTraversalContext ctx,
            out string rootTypeName)
        {
            return BuildSchemaFromDeclarations(rootExpr, LookupProjectDeclarationByName, ctx, out rootTypeName);
        }

        public static Func<string, string> DeclarationLookupOverrideForTesting { get; set; }

        private static string LookupProjectDeclarationByName(string objectName)
        {
            if (string.IsNullOrWhiteSpace(objectName)) return null;
            var overrideLookup = DeclarationLookupOverrideForTesting;
            if (overrideLookup != null)
            {
                return overrideLookup(objectName.Trim());
            }
            try
            {
                string key = objectName.Trim();
                var obj = CodesysOperations.FindObjectByName(key);
                if (obj == null && key.Contains("."))
                {
                    string shortName = key.Substring(key.LastIndexOf('.') + 1).Trim();
                    obj = CodesysOperations.FindObjectByName(shortName);
                    if (obj != null) key = shortName;
                }
                if (obj == null) return null;
                var pou = CodesysOperations.ReadPou(key, includeLiveEditorOverlay: true);
                return pou?.declaration;
            }
            catch
            {
                return null;
            }
        }

        internal static StructSchemaNode BuildSchemaFromDeclarations(
            string rootExpr,
            Func<string, string> declarationLookup,
            StructTraversalContext ctx,
            out string rootTypeName)
        {
            rootTypeName = null;
            if (string.IsNullOrWhiteSpace(rootExpr) || declarationLookup == null) return null;

            string rootTypeSpec = ResolveExpressionTypeSpecFromDeclarations(rootExpr, declarationLookup);
            if (string.IsNullOrWhiteSpace(rootTypeSpec)) return null;

            var activeTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var node = BuildDeclarationNode(rootExpr, rootTypeSpec, declarationLookup, depth: 0, activeTypes, ctx);
            rootTypeName = node?.TypeName;
            return node;
        }

        private static string ResolveExpressionTypeSpecFromDeclarations(string expr, Func<string, string> declarationLookup)
        {
            string clean = expr.Trim();
            string[] parts = clean.Split(new[] { '.' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2)
            {
                // Root might itself be a DUT name or top-level var? Cannot determine var without container.
                return null;
            }

            string currentDecl = declarationLookup(parts[0]);
            if (string.IsNullOrEmpty(currentDecl)) return null;

            string currentTypeSpec = null;
            for (int i = 1; i < parts.Length; i++)
            {
                string memberName = Regex.Replace(parts[i].Trim(), @"\[.*\]$", "");
                currentTypeSpec = TryExtractVariableTypeSpec(currentDecl, memberName);
                if (string.IsNullOrEmpty(currentTypeSpec)) return null;

                if (i < parts.Length - 1)
                {
                    bool hadIndex = parts[i].Contains("[");
                    string nextType = currentTypeSpec;
                    if (hadIndex)
                    {
                        var arr = ParseArrayTypeSpec(nextType, null);
                        if (arr != null) nextType = arr.ElementTypeSpec;
                    }
                    currentDecl = LookupTypeDeclaration(nextType, declarationLookup);
                    if (string.IsNullOrEmpty(currentDecl)) return null;
                }
            }

            return currentTypeSpec;
        }

        private static string LookupTypeDeclaration(string typeName, Func<string, string> declarationLookup)
        {
            if (string.IsNullOrWhiteSpace(typeName)) return null;
            string clean = typeName.Trim();
            string decl = declarationLookup(clean);
            if (!string.IsNullOrEmpty(decl)) return decl;

            if (clean.Contains("."))
            {
                string shortName = clean.Substring(clean.LastIndexOf('.') + 1).Trim();
                return declarationLookup(shortName);
            }
            return null;
        }

        private static string StripIecComments(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            string noBlock = Regex.Replace(text, @"\(\*[\s\S]*?\*\)", " ");
            return Regex.Replace(noBlock, @"//[^\r\n]*", string.Empty);
        }

        internal static string TryExtractVariableTypeSpec(string declaration, string varName)
        {
            if (string.IsNullOrEmpty(declaration) || string.IsNullOrWhiteSpace(varName)) return null;
            string cleaned = StripIecComments(declaration);
            var m = Regex.Match(
                cleaned,
                $@"(?im)^\s*{Regex.Escape(varName.Trim())}(?:\s+AT\s+[^:]+)?\s*:\s*([^;:=]+)");
            return m.Success ? m.Groups[1].Value.Trim() : null;
        }

        public static ParsedStructDeclaration ParseStructFieldsWithTypes(string declaration)
        {
            if (string.IsNullOrWhiteSpace(declaration)) return null;
            string cleaned = StripIecComments(declaration);

            var headerMatch = Regex.Match(
                cleaned,
                @"(?is)\b(?:TYPE\s+[A-Za-z_][A-Za-z0-9_]*\s*(?:EXTENDS\s+([A-Za-z_][A-Za-z0-9_\.]*))?\s*:\s*)?(STRUCT|UNION)(?:\s+EXTENDS\s+([A-Za-z_][A-Za-z0-9_\.]*))?\b([\s\S]*?)\bEND_(?:STRUCT|UNION)\b");
            if (!headerMatch.Success) return null;

            string baseType = !string.IsNullOrWhiteSpace(headerMatch.Groups[1].Value)
                ? headerMatch.Groups[1].Value.Trim()
                : (!string.IsNullOrWhiteSpace(headerMatch.Groups[3].Value) ? headerMatch.Groups[3].Value.Trim() : null);

            string body = headerMatch.Groups[4].Value;
            var result = new ParsedStructDeclaration { BaseType = baseType };

            // Split on semicolons while ignoring pragmas/attributes inside { ... }
            string noPragmas = Regex.Replace(body, @"\{[^}]*\}", " ");
            foreach (string rawStmt in noPragmas.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string stmt = rawStmt.Trim();
                if (string.IsNullOrEmpty(stmt)) continue;

                // Match "field1, field2 : TYPE := init"
                var m = Regex.Match(stmt, @"^(?<names>[A-Za-z_][A-Za-z0-9_\s,]*?)(?:\s+AT\s+[^:]+)?\s*:\s*(?<type>[^:=]+)");
                if (!m.Success) continue;

                string typeSpec = m.Groups["type"].Value.Trim();
                if (string.IsNullOrEmpty(typeSpec)) continue;

                foreach (string rawName in m.Groups["names"].Value.Split(','))
                {
                    string name = rawName.Trim();
                    if (Regex.IsMatch(name, @"^[A-Za-z_][A-Za-z0-9_]*$"))
                    {
                        result.Fields.Add(new StructFieldSpec { Name = name, TypeSpec = typeSpec });
                    }
                }
            }

            return result;
        }

        public static ParsedArrayTypeSpec ParseArrayTypeSpec(string typeSpec, Func<string, int?> constResolver)
        {
            if (string.IsNullOrWhiteSpace(typeSpec)) return null;
            var m = Regex.Match(typeSpec.Trim(), @"(?is)^ARRAY\s*\[(?<dims>[^\]]+)\]\s*OF\s+(?<elem>.+)$");
            if (!m.Success) return null;

            string dimsStr = m.Groups["dims"].Value.Trim();
            string elemType = m.Groups["elem"].Value.Trim();
            var spec = new ParsedArrayTypeSpec { ElementTypeSpec = elemType };

            foreach (string rawDim in dimsStr.Split(','))
            {
                string dim = rawDim.Trim();
                var dm = Regex.Match(dim, @"^(?<low>[^.]+)\.\.(?<high>.+)$");
                if (!dm.Success) return null;

                int? low = ResolveBoundInt(dm.Groups["low"].Value.Trim(), constResolver);
                int? high = ResolveBoundInt(dm.Groups["high"].Value.Trim(), constResolver);
                if (!low.HasValue || !high.HasValue || high.Value < low.Value) return null;

                spec.Dimensions.Add(new ArrayDimensionSpec { LowerBound = low.Value, UpperBound = high.Value });
            }

            return spec.Dimensions.Count > 0 ? spec : null;
        }

        private static int? ResolveBoundInt(string token, Func<string, int?> constResolver)
        {
            if (int.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out int val))
                return val;
            if (constResolver != null)
                return constResolver(token);
            return null;
        }

        private static int? TryResolveIntConstant(string symbol, Func<string, string> declarationLookup)
        {
            if (string.IsNullOrWhiteSpace(symbol) || declarationLookup == null) return null;
            string s = symbol.Trim();
            if (s.Contains("."))
            {
                int dot = s.LastIndexOf('.');
                string container = s.Substring(0, dot).Trim();
                string constName = s.Substring(dot + 1).Trim();
                string decl = declarationLookup(container);
                if (!string.IsNullOrEmpty(decl))
                {
                    string cleaned = StripIecComments(decl);
                    var m = Regex.Match(cleaned, $@"(?im)\b{Regex.Escape(constName)}\s*:\s*[A-Za-z0-9_]+\s*:=\s*(-?\d+)");
                    if (m.Success && int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int cv))
                        return cv;
                }
            }
            return null;
        }

        private static bool IsNonExpandableLeafTypeSpec(string typeSpec)
        {
            if (string.IsNullOrWhiteSpace(typeSpec)) return true;
            string t = typeSpec.Trim().ToUpperInvariant();
            if (t.StartsWith("POINTER TO ") || t.StartsWith("REFERENCE TO ")) return true;
            if (t.StartsWith("STRING") || t.StartsWith("WSTRING")) return true;
            switch (t)
            {
                case "BOOL":
                case "BYTE":
                case "WORD":
                case "DWORD":
                case "LWORD":
                case "SINT":
                case "INT":
                case "DINT":
                case "LINT":
                case "USINT":
                case "UINT":
                case "UDINT":
                case "ULINT":
                case "REAL":
                case "LREAL":
                case "TIME":
                case "LTIME":
                case "DATE":
                case "LDATE":
                case "DT":
                case "DATE_AND_TIME":
                case "LDT":
                case "LDATE_AND_TIME":
                case "TOD":
                case "TIME_OF_DAY":
                case "LTOD":
                case "LTIME_OF_DAY":
                    return true;
                default:
                    return false;
            }
        }

        private static StructSchemaNode BuildDeclarationNode(
            string expr,
            string typeSpec,
            Func<string, string> declarationLookup,
            int depth,
            HashSet<string> activeTypes,
            StructTraversalContext ctx)
        {
            if (string.IsNullOrWhiteSpace(typeSpec))
            {
                return MakeLeafNode(expr, null, ctx);
            }

            string trimmedType = typeSpec.Trim();

            // Array
            var arraySpec = ParseArrayTypeSpec(trimmedType, sym => TryResolveIntConstant(sym, declarationLookup));
            if (arraySpec != null)
            {
                if (depth >= ctx.MaxDepth)
                {
                    ctx.RecordTruncation("max_depth", expr);
                    return new StructSchemaNode { Kind = StructNodeKind.Truncated, Expression = expr, TypeName = trimmedType, TruncationReason = "max_depth" };
                }
                if (!ctx.Recursive && depth >= 1)
                {
                    ctx.RecordTruncation("non_recursive", expr);
                    return new StructSchemaNode { Kind = StructNodeKind.Truncated, Expression = expr, TypeName = trimmedType, TruncationReason = "non_recursive" };
                }

                return BuildArrayNodeRecursive(
                    expr,
                    arraySpec.Dimensions,
                    dimIdx: 0,
                    indexPrefix: new List<int>(),
                    depth: depth,
                    elemTypeName: trimmedType,
                    buildElement: (elemExpr, elemDepth) => BuildDeclarationNode(elemExpr, arraySpec.ElementTypeSpec, declarationLookup, elemDepth, activeTypes, ctx),
                    ctx: ctx);
            }

            if (IsNonExpandableLeafTypeSpec(trimmedType))
            {
                return MakeLeafNode(expr, trimmedType, ctx);
            }

            // Try resolving DUT STRUCT declaration
            string decl = LookupTypeDeclaration(trimmedType, declarationLookup);
            var parsedStruct = ParseStructFieldsWithTypes(decl);
            if (parsedStruct != null && parsedStruct.Fields.Count >= 0)
            {
                if (depth >= ctx.MaxDepth)
                {
                    ctx.RecordTruncation("max_depth", expr);
                    return new StructSchemaNode { Kind = StructNodeKind.Truncated, Expression = expr, TypeName = trimmedType, TruncationReason = "max_depth" };
                }
                if (!ctx.Recursive && depth >= 1)
                {
                    ctx.RecordTruncation("non_recursive", expr);
                    return new StructSchemaNode { Kind = StructNodeKind.Truncated, Expression = expr, TypeName = trimmedType, TruncationReason = "non_recursive" };
                }

                string normTypeKey = trimmedType.Contains(".")
                    ? trimmedType.Substring(trimmedType.LastIndexOf('.') + 1).Trim()
                    : trimmedType;
                if (!activeTypes.Add(normTypeKey))
                {
                    ctx.RecordTruncation("cycle", expr);
                    return new StructSchemaNode { Kind = StructNodeKind.Truncated, Expression = expr, TypeName = trimmedType, TruncationReason = "cycle" };
                }

                try
                {
                    var node = new StructSchemaNode
                    {
                        Kind = StructNodeKind.Struct,
                        Expression = expr,
                        TypeName = trimmedType
                    };

                    var allFields = CollectParsedStructFieldsWithInheritance(parsedStruct, declarationLookup);
                    foreach (var f in allFields)
                    {
                        if (depth == 0 && ctx.RootMemberFilter != null && !ctx.RootMemberFilter.Contains(f.Name))
                            continue;

                        string fieldExpr = $"{expr}.{f.Name}";
                        if (!ctx.CanAddLeaf() && IsNonExpandableLeafTypeSpec(f.TypeSpec))
                        {
                            ctx.RecordTruncation("max_elements", fieldExpr);
                            break;
                        }

                        var child = BuildDeclarationNode(fieldExpr, f.TypeSpec, declarationLookup, depth + 1, activeTypes, ctx);
                        node.Fields.Add(new KeyValuePair<string, StructSchemaNode>(f.Name, child));

                        if (!ctx.CanAddLeaf() && ctx.Truncated && ctx.TruncationReasons.Contains("max_elements"))
                        {
                            break;
                        }
                    }

                    return node;
                }
                finally
                {
                    activeTypes.Remove(normTypeKey);
                }
            }

            // Unknown or ENUM type -> leaf
            return MakeLeafNode(expr, trimmedType, ctx);
        }

        private static List<StructFieldSpec> CollectParsedStructFieldsWithInheritance(
            ParsedStructDeclaration rootStruct,
            Func<string, string> declarationLookup)
        {
            var chain = new List<ParsedStructDeclaration>();
            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var current = rootStruct;
            while (current != null)
            {
                chain.Add(current);
                if (string.IsNullOrWhiteSpace(current.BaseType) || !visited.Add(current.BaseType))
                    break;
                string baseDecl = LookupTypeDeclaration(current.BaseType, declarationLookup);
                current = ParseStructFieldsWithTypes(baseDecl);
            }

            chain.Reverse(); // base fields first
            var merged = new List<StructFieldSpec>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var s in chain)
            {
                foreach (var f in s.Fields)
                {
                    if (seen.Add(f.Name))
                    {
                        merged.Add(f);
                    }
                }
            }
            return merged;
        }

        #endregion

        #region Shared Helpers

        private static StructSchemaNode MakeLeafNode(string expr, string typeName, StructTraversalContext ctx)
        {
            if (!ctx.CanAddLeaf())
            {
                ctx.RecordTruncation("max_elements", expr);
                return new StructSchemaNode { Kind = StructNodeKind.Truncated, Expression = expr, TypeName = typeName, TruncationReason = "max_elements" };
            }
            ctx.LeafExpressions.Add(expr);
            return new StructSchemaNode { Kind = StructNodeKind.Leaf, Expression = expr, TypeName = typeName };
        }

        private static StructSchemaNode BuildArrayNodeRecursive(
            string baseArrayExpr,
            List<ArrayDimensionSpec> dims,
            int dimIdx,
            List<int> indexPrefix,
            int depth,
            string elemTypeName,
            Func<string, int, StructSchemaNode> buildElement,
            StructTraversalContext ctx)
        {
            var dim = dims[dimIdx];
            bool isLastDim = dimIdx == dims.Count - 1;
            var node = new StructSchemaNode
            {
                Kind = StructNodeKind.Array,
                Expression = dimIdx == 0 ? baseArrayExpr : $"{baseArrayExpr}[{string.Join(", ", indexPrefix)}]",
                TypeName = elemTypeName ?? "ARRAY",
                ArrayLowerBound = dim.LowerBound,
                ArrayUpperBound = dim.UpperBound
            };

            int emitted = 0;
            for (int i = dim.LowerBound; i <= dim.UpperBound; i++)
            {
                if (emitted >= ctx.MaxArrayLength)
                {
                    string prefixStr = indexPrefix.Count > 0 ? string.Join(", ", indexPrefix) + ", " : string.Empty;
                    ctx.RecordTruncation("max_array_length", $"{baseArrayExpr}[{prefixStr}{i}..{dim.UpperBound}]");
                    break;
                }
                if (!ctx.CanAddLeaf())
                {
                    string prefixStr = indexPrefix.Count > 0 ? string.Join(", ", indexPrefix) + ", " : string.Empty;
                    ctx.RecordTruncation("max_elements", $"{baseArrayExpr}[{prefixStr}{i}..{dim.UpperBound}]");
                    break;
                }

                indexPrefix.Add(i);
                if (isLastDim)
                {
                    string elemExpr = $"{baseArrayExpr}[{string.Join(", ", indexPrefix)}]";
                    var elemNode = buildElement(elemExpr, depth + 1);
                    node.Elements.Add(elemNode);
                }
                else
                {
                    var subNode = BuildArrayNodeRecursive(baseArrayExpr, dims, dimIdx + 1, indexPrefix, depth, elemTypeName, buildElement, ctx);
                    node.Elements.Add(subNode);
                }
                indexPrefix.RemoveAt(indexPrefix.Count - 1);
                emitted++;
            }

            return node;
        }

        #endregion
    }
}
