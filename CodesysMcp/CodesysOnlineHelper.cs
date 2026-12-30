using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using _3S.CoDeSys.ScriptEngine;
using _3S.CoDeSys.ScriptEngine.BasicFunctionality;

namespace CodesysMcp
{
    public class DeviceCredentials
    {
        public string Username { get; set; }
        public string Password { get; set; }
        public string Source { get; set; }
    }

    public class OnlineStatusResult
    {
        public bool isLoggedIn { get; set; }
        public string applicationState { get; set; } = "Unknown";
        public string operationState { get; set; } = "Unknown";
        public bool isException { get; set; } = false;
        public string exceptionDetails { get; set; }
        public List<string> decodedOperationFlags { get; set; } = new List<string>();
        public string activeApplication { get; set; }
        public List<string> forcedExpressions { get; set; } = new List<string>();
        public bool recoveredFromException { get; set; }
        public bool autoStarted { get; set; }
        public string message { get; set; }
    }

    public class PulseVariableResult
    {
        public bool success { get; set; }
        public string name { get; set; }
        public string activeValue { get; set; }
        public string inactiveValue { get; set; }
        public int pulseMs { get; set; }
        public long elapsedMs { get; set; }
        public string finalValue { get; set; }
        public bool verified { get; set; }
        public string message { get; set; }
    }

    public class WaitForVariableResult
    {
        public bool success { get; set; }
        public bool matched { get; set; }
        public bool timedOut { get; set; }
        public string name { get; set; }
        public string targetValue { get; set; }
        public string op { get; set; }
        public string lastValue { get; set; }
        public long elapsedMs { get; set; }
        public int samplesCount { get; set; }
        public string message { get; set; }
    }

    public class ReadVariablesResult
    {
        public bool success { get; set; }
        public int invalidCount { get; set; }
        public Dictionary<string, string> values { get; set; } = new Dictionary<string, string>();
        public List<string> hints { get; set; } = new List<string>();
        public string message { get; set; }
    }

    public class WriteVariableResult
    {
        public bool success { get; set; }
        public string name { get; set; }
        public string value { get; set; }
        public string actualValue { get; set; }
        public bool verified { get; set; }
        public bool isForced { get; set; }
        public string message { get; set; }
    }

    public class BatchWriteItemResult
    {
        public string target { get; set; }
        public string actual { get; set; }
        public bool verified { get; set; }
        public string error { get; set; }
    }

    public class BatchWriteResult
    {
        public bool success { get; set; }
        public int totalCount { get; set; }
        public int succeededCount { get; set; }
        public int failedCount { get; set; }
        public bool allVerified { get; set; }
        public Dictionary<string, BatchWriteItemResult> details { get; set; } = new Dictionary<string, BatchWriteItemResult>();
        public string message { get; set; }
    }

    public class ReadArrayResult
    {
        public bool success { get; set; }
        public string variable { get; set; }
        public int startIndex { get; set; }
        public int count { get; set; }
        public List<string> items { get; set; } = new List<string>();
        public string message { get; set; }
    }

    public class ReadStructResult
    {
        public bool success { get; set; }
        public string variable { get; set; }
        public string typeName { get; set; }
        public object value { get; set; }
        public Dictionary<string, object> values { get; set; } = new Dictionary<string, object>();
        public string rawText { get; set; }
        public int leafCount { get; set; }
        public int maxDepth { get; set; }
        public int maxElements { get; set; }
        public int maxArrayLength { get; set; }
        public bool truncated { get; set; }
        public List<string> truncationReasons { get; set; } = new List<string>();
        public List<string> truncatedPaths { get; set; } = new List<string>();
        public long elapsedMs { get; set; }
        public string schemaSource { get; set; }
        public string message { get; set; }
    }

    public class BootApplicationResult
    {
        public bool success { get; set; }
        public string mode { get; set; } = "online";
        public string applicationName { get; set; }
        public string applicationState { get; set; }
        public bool isLoggedIn { get; set; }
        public string outputPath { get; set; }
        public string invocationPath { get; set; }
        public string message { get; set; }
        public List<string> hints { get; set; } = new List<string>();
    }

    public static partial class CodesysOnlineHelper
    {
        private static object _cachedOnlineApp;
        public static object GetCachedOnlineApp() => _cachedOnlineApp;
        public static void SetCachedOnlineAppForTesting(object mockOnlineApp)
        {
            ResetOnlineMethodCache();
            _cachedOnlineApp = mockOnlineApp;
        }

        public static string NormalizeIecValue(string raw)
        {
            if (raw == null) return string.Empty;
            string s = raw.Trim();
            int hashIdx = s.IndexOf('#');
            if (hashIdx >= 0)
            {
                s = s.Substring(hashIdx + 1).Trim();
            }
            return s;
        }

        public static bool ValuesMatch(string actual, string target)
        {
            string normActual = NormalizeIecValue(actual);
            string normTarget = NormalizeIecValue(target);

            if (string.Equals(normActual, normTarget, StringComparison.OrdinalIgnoreCase))
                return true;

            if (double.TryParse(normActual, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var d1) &&
                double.TryParse(normTarget, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var d2))
            {
                return Math.Abs(d1 - d2) < 0.001;
            }

            if (bool.TryParse(normActual, out var b1) && bool.TryParse(normTarget, out var b2))
            {
                return b1 == b2;
            }

            // Bidirectional enum symbol resolution equivalence (e.g. "E_PressProfileId.PROFILE_STEEL_HEAVY" == "2" or "PROFILE_STEEL_HEAVY")
            string shortActual = normActual.Contains(".") ? normActual.Substring(normActual.LastIndexOf('.') + 1).Trim() : normActual;
            string shortTarget = normTarget.Contains(".") ? normTarget.Substring(normTarget.LastIndexOf('.') + 1).Trim() : normTarget;
            if (string.Equals(shortActual, shortTarget, StringComparison.OrdinalIgnoreCase))
                return true;

            string enumActual = ResolveEnumSymbolToIntString(normActual);
            string enumTarget = ResolveEnumSymbolToIntString(normTarget);
            if (!string.IsNullOrEmpty(enumActual) && string.Equals(enumActual, enumTarget ?? normTarget, StringComparison.OrdinalIgnoreCase))
                return true;
            if (!string.IsNullOrEmpty(enumTarget) && string.Equals(normActual, enumTarget, StringComparison.OrdinalIgnoreCase))
                return true;

            return false;
        }

        public static void ClearSession()
        {
            try
            {
                if (_cachedOnlineApp != null)
                {
                    var logoutMethod = _cachedOnlineApp.GetType().GetMethod("logout");
                    logoutMethod?.Invoke(_cachedOnlineApp, null);

                    var disp = _cachedOnlineApp as IDisposable;
                    disp?.Dispose();
                }
            }
            catch { }
            finally
            {
                _cachedOnlineApp = null;
                ResetOnlineMethodCache();
                ClearDutMembersCache();
                try { ClearScriptOnlineCredentials(CodesysContext.Online); } catch { }
            }
        }

        private static object GetMemberValue(object target, string name)
        {
            if (target == null) return null;
            var type = target.GetType();
            var prop = type.GetProperty(name);
            if (prop != null)
            {
                try { return prop.GetValue(target, null); } catch { }
            }
            var method = type.GetMethod(name, Type.EmptyTypes);
            if (method != null)
            {
                try { return method.Invoke(target, null); } catch { }
            }
            return null;
        }

        public static string EnsureExecutionStack()
        {
            if (CodesysContext.Online == null) return "Online object is null";
            try
            {
                var onlineType = CodesysContext.Online.GetType();
                var stackField = onlineType.GetField("_executionStack", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (stackField == null) return "No _executionStack field on " + onlineType.FullName;

                var stackObj = stackField.GetValue(CodesysContext.Online);
                if (stackObj == null) return "_executionStack value is null";

                var countProp = stackObj.GetType().GetProperty("Count");
                int count = countProp != null ? Convert.ToInt32(countProp.GetValue(stackObj, null)) : -1;
                if (count > 0)
                {
                    try
                    {
                        var peekMethod = stackObj.GetType().GetMethod("Peek");
                        var currentTop = peekMethod?.Invoke(stackObj, null);
                        if (currentTop != null)
                        {
                            AppDomain.CurrentDomain.SetData("CodesysMcp_ExecArgs", currentTop);
                        }
                    }
                    catch { }
                    return $"_executionStack Count={count}";
                }

                if (count == 0)
                {
                    var pushMethod = stackObj.GetType().GetMethod("Push");
                    if (pushMethod != null)
                    {
                        var argType = pushMethod.GetParameters()[0].ParameterType;
                        object dummyArgs = AppDomain.CurrentDomain.GetData("CodesysMcp_ExecArgs");

                        if (dummyArgs == null)
                        {
                            // Find concrete subclass of ScriptExecutionEventArgs in loaded assemblies
                            Type concreteType = null;
                            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                            {
                                try
                                {
                                    foreach (var t in asm.GetTypes())
                                    {
                                        if (!t.IsAbstract && !t.IsInterface && argType.IsAssignableFrom(t))
                                        {
                                            concreteType = t;
                                            break;
                                        }
                                    }
                                    if (concreteType != null) break;
                                }
                                catch { }
                            }

                            if (concreteType != null)
                            {
                                try
                                {
                                    dummyArgs = Activator.CreateInstance(concreteType, true);
                                }
                                catch
                                {
                                    dummyArgs = System.Runtime.Serialization.FormatterServices.GetUninitializedObject(concreteType);
                                }
                            }
                        }

                        if (dummyArgs != null)
                        {
                            AppDomain.CurrentDomain.SetData("CodesysMcp_ExecArgs", dummyArgs);
                            pushMethod.Invoke(stackObj, new object[] { dummyArgs });
                            return $"Pushed {dummyArgs.GetType().FullName} onto _executionStack (Count=1)";
                        }
                        return $"Could not find concrete type for {argType.FullName}";
                    }
                }
                return $"_executionStack Count={count}";
            }
            catch (Exception ex)
            {
                return "EnsureExecutionStack error: " + (ex.InnerException?.Message ?? ex.Message);
            }
        }

        private static object GetOrCreateOnlineApp(string appName = null)
        {
            EnsureExecutionStack();

            if (_cachedOnlineApp != null)
            {
                try
                {
                    var isLoggedVal = GetMemberValue(_cachedOnlineApp, "is_logged_in");
                    bool loggedIn = isLoggedVal != null && Convert.ToBoolean(isLoggedVal);
                    if (loggedIn)
                    {
                        return _cachedOnlineApp;
                    }
                }
                catch
                {
                    _cachedOnlineApp = null;
                }
                _cachedOnlineApp = null;
            }

            if (CodesysContext.Online == null)
            {
                throw new InvalidOperationException("CODESYS Online engine is not available. Please ensure online module is passed during session startup.");
            }

            var proj = CodesysContext.PrimaryProject;
            if (proj == null)
            {
                throw new InvalidOperationException("No active CODESYS project is currently open.");
            }

            object appTarget = null;
            if (!string.IsNullOrEmpty(appName))
            {
                appTarget = CodesysOperations.FindObjectByName(appName);
                if (appTarget == null)
                {
                    throw new FileNotFoundException($"Application object '{appName}' not found in active project.");
                }
            }
            else
            {
                try
                {
                    var activeAppProp = proj.GetType().GetProperty("active_application");
                    appTarget = activeAppProp?.GetValue(proj, null);
                }
                catch { }
            }

            MethodInfo createZeroArg = null;
            MethodInfo createOneArg = null;
            foreach (var m in CodesysContext.Online.GetType().GetMethods())
            {
                if (m.Name == "create_online_application")
                {
                    int len = m.GetParameters().Length;
                    if (len == 0) createZeroArg = m;
                    else if (len == 1) createOneArg = m;
                }
            }

            try
            {
                if (appTarget != null && createOneArg != null)
                {
                    _cachedOnlineApp = createOneArg.Invoke(CodesysContext.Online, new object[] { appTarget });
                }
                else if (createZeroArg != null)
                {
                    _cachedOnlineApp = createZeroArg.Invoke(CodesysContext.Online, new object[0]);
                }
                else if (createOneArg != null)
                {
                    _cachedOnlineApp = createOneArg.Invoke(CodesysContext.Online, new object[] { appTarget });
                }
                else
                {
                    throw new InvalidOperationException("Method 'create_online_application' not found on CODESYS online object.");
                }
            }
            catch (TargetInvocationException ex)
            {
                throw ex.InnerException ?? ex;
            }
            return _cachedOnlineApp;
        }

        public static OnlineStatusResult GetOnlineStatus()
        {
            return CodesysContext.RunOnPrimaryThread(() =>
            {
                var res = new OnlineStatusResult();
                if (_cachedOnlineApp == null && CodesysContext.Online != null && CodesysContext.PrimaryProject != null)
                {
                    try
                    {
                        GetOrCreateOnlineApp();
                    }
                    catch { }
                }

                if (_cachedOnlineApp == null)
                {
                    res.isLoggedIn = false;
                    res.applicationState = "Offline";
                    res.message = "Not logged in to any PLC or SoftPLC instance.";
                    try
                    {
                        if (CodesysContext.IsInitialized)
                        {
                            InstanceRegistry.UpdateOnlineState(System.Diagnostics.Process.GetCurrentProcess().Id, res.isLoggedIn, res.applicationState);
                        }
                    }
                    catch { }
                    return res;
                }

                try
                {
                    var isLoggedVal = GetMemberValue(_cachedOnlineApp, "is_logged_in");
                    res.isLoggedIn = isLoggedVal != null && Convert.ToBoolean(isLoggedVal);

                    var appStateVal = GetMemberValue(_cachedOnlineApp, "application_state");
                    res.applicationState = appStateVal?.ToString() ?? "Unknown";

                    var opStateVal = GetMemberValue(_cachedOnlineApp, "operation_state");
                    res.operationState = opStateVal?.ToString() ?? "Unknown";

                    // Decode operationState bitmask and detect IEC runtime exceptions (bit 0x0020 = 32)
                    if (int.TryParse(res.operationState, out int opCode))
                    {
                        if ((opCode & 0x0001) != 0) res.decodedOperationFlags.Add("ProgramLoaded");
                        if ((opCode & 0x0002) != 0) res.decodedOperationFlags.Add("DebugActive");
                        if ((opCode & 0x0004) != 0) res.decodedOperationFlags.Add("ForceActive");
                        if ((opCode & 0x0008) != 0) res.decodedOperationFlags.Add("FlowActive");
                        if ((opCode & 0x0010) != 0) res.decodedOperationFlags.Add("BreakpointHit");
                        if ((opCode & 0x0020) != 0)
                        {
                            res.decodedOperationFlags.Add("Exception");
                            res.isException = true;
                        }
                        if ((opCode & 0x1000) != 0) res.decodedOperationFlags.Add("OnlineConnected");
                    }
                    if (res.applicationState.IndexOf("exception", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        res.isException = true;
                    }

                    if (res.isException)
                    {
                        res.exceptionDetails = $"CRITICAL: CODESYS PLC Runtime Exception detected! (State: {res.applicationState}, Operation: {res.operationState} [{string.Join("|", res.decodedOperationFlags)}]). Program execution is halted.";
                    }

                    var forcedProp = _cachedOnlineApp.GetType().GetMethod("get_forced_expressions");
                    if (forcedProp != null)
                    {
                        var forcedList = forcedProp.Invoke(_cachedOnlineApp, null) as IEnumerable;
                        if (forcedList != null)
                        {
                            foreach (var item in forcedList)
                            {
                                if (item != null) res.forcedExpressions.Add(item.ToString());
                            }
                        }
                    }

                    if (res.isException)
                    {
                        res.message = res.exceptionDetails;
                    }
                    else
                    {
                        res.message = res.isLoggedIn
                            ? $"Connected to PLC (State: {res.applicationState}, Operation: {res.operationState} [{string.Join("|", res.decodedOperationFlags)}])."
                            : "Online application session is disconnected.";
                    }
                }
                catch (Exception ex)
                {
                    res.isLoggedIn = false;
                    res.message = "Failed to query PLC state: " + ex.Message;
                }

                try
                {
                    if (CodesysContext.IsInitialized)
                    {
                        InstanceRegistry.UpdateOnlineState(System.Diagnostics.Process.GetCurrentProcess().Id, res.isLoggedIn, res.applicationState);
                    }
                }
                catch { }

                return res;
            });
        }

        public static DeviceCredentials ResolveDeviceCredentials(string username = null, string password = null)
        {
            string envUser = Environment.GetEnvironmentVariable("CODESYS_DEVICE_USER");
            string envPass = Environment.GetEnvironmentVariable("CODESYS_DEVICE_PASSWORD");

            bool hasExplicitUser = !string.IsNullOrEmpty(username);
            bool hasExplicitPass = password != null;
            if (hasExplicitUser || hasExplicitPass)
            {
                return new DeviceCredentials
                {
                    Username = hasExplicitUser ? username : (!string.IsNullOrEmpty(envUser) ? envUser : "admin"),
                    Password = hasExplicitPass ? password : (envPass ?? string.Empty),
                    Source = "Explicit"
                };
            }

            if (!string.IsNullOrEmpty(envUser) || !string.IsNullOrEmpty(envPass))
            {
                return new DeviceCredentials
                {
                    Username = !string.IsNullOrEmpty(envUser) ? envUser : "admin",
                    Password = envPass ?? string.Empty,
                    Source = "Environment"
                };
            }

            // Default SoftPLC development credentials (password supplied via env or explicit args)
            return new DeviceCredentials
            {
                Username = "admin",
                Password = string.Empty,
                Source = "Default"
            };
        }

        public static bool ShouldApplyScriptDefaultCredentials(DeviceCredentials creds)
        {
            return creds != null
                   && !string.IsNullOrEmpty(creds.Username)
                   && !string.Equals(creds.Source, "Default", StringComparison.OrdinalIgnoreCase);
        }

        public static bool ClearScriptOnlineCredentials(object onlineObj)
        {
            if (onlineObj == null) return false;
            bool cleaned = false;
            var type = onlineObj.GetType();

            try
            {
                var clearMethod = type.GetMethod(
                    "clear_all_credentials",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
                    null,
                    Type.EmptyTypes,
                    null);
                if (clearMethod != null)
                {
                    clearMethod.Invoke(onlineObj, null);
                    cleaned = true;
                }
            }
            catch { }

            try
            {
                var subField = type.GetField(
                    "_onlineManagerSubscription",
                    BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (subField != null)
                {
                    var sub = subField.GetValue(onlineObj);
                    if (sub != null)
                    {
                        try
                        {
                            (sub as IDisposable)?.Dispose();
                        }
                        catch { }
                        try
                        {
                            subField.SetValue(onlineObj, null);
                        }
                        catch { }
                        cleaned = true;
                    }
                }
            }
            catch { }

            return cleaned;
        }

        /// <summary>
        /// Optionally recovers an online application from Exception state (via Download) and starts it if stopped.
        /// Extracted as a testable helper for PlcLogin self-healing.
        /// </summary>
        public static OnlineStatusResult EnsureOnlineAppRunningAndHealthy(
            object onlineApp,
            OnlineStatusResult status,
            bool ensureRunning,
            bool autoRecoverException,
            Func<OnlineStatusResult> downloadRecoveryCallback,
            Func<OnlineStatusResult> statusRefreshCallback)
        {
            if (status == null || !status.isLoggedIn || onlineApp == null)
                return status;

            bool recovered = false;
            bool autoStarted = false;

            if (autoRecoverException && status.isException && downloadRecoveryCallback != null)
            {
                CodesysContext.LogToIde("[HEAL] plc_login: PLC is in Exception state; triggering download recovery...");
                status = downloadRecoveryCallback() ?? status;
                recovered = true;
            }

            if (ensureRunning && !string.Equals(status.applicationState, "run", StringComparison.OrdinalIgnoreCase))
            {
                var startMethod = onlineApp.GetType().GetMethod("start");
                if (startMethod != null)
                {
                    startMethod.Invoke(onlineApp, null);
                    autoStarted = true;
                    CodesysContext.LogToIde("[HEAL] plc_login: Auto-started PLC execution (RUN).");
                    if (statusRefreshCallback != null)
                    {
                        status = statusRefreshCallback() ?? status;
                    }
                }
            }

            status.recoveredFromException = recovered;
            status.autoStarted = autoStarted;
            return status;
        }

        public static bool IsAuthenticationFailureMessage(string message)
        {
            if (string.IsNullOrWhiteSpace(message)) return false;

            string[] patterns =
            {
                // English
                "Invalid user authentication",
                "Invalid password",
                "Password expired",
                "user management",
                "authentication failed",
                "not authorized",
                "access denied",
                "credentials",
                "Device User Logon",
                "Device User Login",
                // Chinese (zh-CHS)
                "无效用户验证",
                "密码无效",
                "密码失效",
                "用户管理",
                // German (de)
                "Ungültige Benutzerauthentifizierung",
                "Ungültiges Passwort",
                "Passwort abgelaufen",
                "Benutzerverwaltung"
            };

            foreach (var p in patterns)
            {
                if (message.IndexOf(p, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        public static bool IsGatewayNotConfiguredMessage(string message)
        {
            if (string.IsNullOrWhiteSpace(message)) return false;

            string[] patterns =
            {
                "Gateway not configured properly",
                "No gateway configured",
                "网关未正确配置",
                "Gateway ist nicht richtig konfiguriert"
            };

            foreach (var p in patterns)
            {
                if (message.IndexOf(p, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        public static bool ShouldAttemptSessionRebuildFallback(int optionVal, string errorMessage)
        {
            if (optionVal == 3) return false;
            if (string.IsNullOrWhiteSpace(errorMessage)) return false;
            if (IsAuthenticationFailureMessage(errorMessage)) return false;
            if (IsGatewayNotConfiguredMessage(errorMessage)) return false;
            return errorMessage.IndexOf("Login failed", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static bool IsConnectionUnavailableMessage(string message)
        {
            if (string.IsNullOrWhiteSpace(message)) return false;

            string[] patterns =
            {
                "No connection to the device",
                "rescan your network",
                "Could not establish connection",
                "无法连接到设备",
                "Keine Verbindung zum Gerät"
            };

            foreach (var p in patterns)
            {
                if (message.IndexOf(p, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        public static string BuildPlcLoginErrorMessage(string rawError, DeviceCredentials creds, IEnumerable<string> visibleDialogs = null)
        {
            string baseErr = string.IsNullOrWhiteSpace(rawError) ? "PLC login failed." : rawError.Trim();
            var sb = new StringBuilder(baseErr);

            if (IsAuthenticationFailureMessage(baseErr))
            {
                string user = creds?.Username ?? "admin";
                string source = creds?.Source ?? "Unknown";
                bool hasPassword = !string.IsNullOrEmpty(creds?.Password);
                sb.Append("\n[AuthHint] Target PLC rejected device credentials (user='")
                  .Append(user)
                  .Append("', source='")
                  .Append(source)
                  .Append("', passwordSet=")
                  .Append(hasPassword ? "true" : "false")
                  .Append("). Skipped UI-native rawApp.Login fallback to avoid blocking modal dialogs. Retry with explicit plc_login(username=\"...\", password=\"...\") or set CODESYS_DEVICE_USER / CODESYS_DEVICE_PASSWORD environment variables.");
            }
            else if (IsGatewayNotConfiguredMessage(baseErr))
            {
                sb.Append("\n[GatewayHint] Active communication path / gateway is not configured on this project's Device node. Call set_device_gateway(ip_address=\"127.0.0.1\") (or get_device_gateway(scan_network=true) to inspect available gateways and devices), then retry plc_login(mode=\"download\", ensure_running=true).");
            }
            else if (IsConnectionUnavailableMessage(baseErr))
            {
                sb.Append("\n[SoftPlcHint] Target device appears unreachable or stopped (e.g. 2-hour SoftPLC demo timer expired). Call manage_softplc(action=\"status\") or manage_softplc(action=\"restart\") to recover a local user-mode SoftPLC, then retry plc_login(mode=\"download\", ensure_running=true).");
            }

            if (visibleDialogs != null)
            {
                var dialogs = new List<string>();
                foreach (var d in visibleDialogs)
                {
                    if (!string.IsNullOrWhiteSpace(d)) dialogs.Add(d.Trim());
                }
                if (dialogs.Count > 0)
                {
                    sb.Append("\n[ModalDialogs] ").Append(string.Join("; ", dialogs));
                }
            }

            return sb.ToString();
        }

        public static bool InvokePlcLoginWithFallback(
            int optionVal,
            Action primaryLogin,
            Action rebuildSessionAndRetryScriptLogin,
            Action nativeRawLoginFallback,
            Func<bool> checkIsLoggedIn,
            out Exception finalException)
        {
            finalException = null;
            try
            {
                primaryLogin?.Invoke();
                return true;
            }
            catch (Exception ex)
            {
                var inner = (ex is TargetInvocationException tie && tie.InnerException != null) ? tie.InnerException : ex;
                if (!ShouldAttemptSessionRebuildFallback(optionVal, inner.Message))
                {
                    finalException = inner;
                    return false;
                }

                bool retryHitAuthError = false;
                Exception retryAuthEx = null;
                try
                {
                    rebuildSessionAndRetryScriptLogin?.Invoke();
                    if (checkIsLoggedIn != null && checkIsLoggedIn())
                    {
                        return true;
                    }
                }
                catch (Exception srEx)
                {
                    var srInner = (srEx is TargetInvocationException tieSr && tieSr.InnerException != null) ? tieSr.InnerException : srEx;
                    if (IsAuthenticationFailureMessage(srInner.Message))
                    {
                        retryHitAuthError = true;
                        retryAuthEx = srInner;
                    }
                }

                if (retryHitAuthError)
                {
                    finalException = retryAuthEx;
                    return false;
                }

                try
                {
                    nativeRawLoginFallback?.Invoke();
                    if (checkIsLoggedIn != null && checkIsLoggedIn())
                    {
                        return true;
                    }
                }
                catch (Exception fbEx)
                {
                    var fbInner = (fbEx is TargetInvocationException tieFb && tieFb.InnerException != null) ? tieFb.InnerException : fbEx;
                    if (IsAuthenticationFailureMessage(fbInner.Message))
                    {
                        finalException = fbInner;
                        return false;
                    }
                }

                finalException = inner;
                return false;
            }
        }

        public static OnlineStatusResult PlcLogin(
            string mode = "try_online_change",
            bool deleteForeignApps = true,
            string appName = null,
            string username = null,
            string password = null,
            bool ensureRunning = false,
            bool autoRecoverException = false)
        {
            return CodesysContext.RunOnPrimaryThread(() =>
            {
                DeviceLogonWatchdog.CancelPostFailureErrorSweep();
                int win32ThreadId = DeviceLogonWatchdog.GetCurrentThreadId();
                var creds = ResolveDeviceCredentials(username, password);
                bool applyScriptCreds = ShouldApplyScriptDefaultCredentials(creds);
                bool logonCancelledNoCreds = false;

                try
                {
                    ClearScriptOnlineCredentials(CodesysContext.Online);
                    if (applyScriptCreds && CodesysContext.Online != null)
                    {
                        try
                        {
                            var setCredMethod = CodesysContext.Online.GetType().GetMethod("set_default_credentials", new Type[] { typeof(string), typeof(string) });
                            if (setCredMethod != null)
                            {
                                setCredMethod.Invoke(CodesysContext.Online, new object[] { creds.Username, creds.Password ?? string.Empty });
                                CodesysContext.LogToIde($"[INFO] plc_login: Applied device credentials for user '{creds.Username}' ({creds.Source}) via online.set_default_credentials.");
                            }
                        }
                        catch (Exception ex)
                        {
                            CodesysContext.LogToIde($"[WARNING] plc_login: set_default_credentials failed: {ex.Message}");
                        }
                    }
                    else
                    {
                        CodesysContext.LogToIde("[INFO] plc_login: No explicit or environment device credentials configured (source='Default'); skipping online.set_default_credentials to preserve IDE session credentials and avoid poisoning auth cache.");
                    }

                    var onlineApp = GetOrCreateOnlineApp(appName);
                    var loginMethod = onlineApp.GetType().GetMethod("login");
                    if (loginMethod == null)
                    {
                        throw new InvalidOperationException("Method 'login' not found on online application.");
                    }

                    var param0Type = loginMethod.GetParameters()[0].ParameterType;

                    // OnlineChangeOption: Never = 0 (Download), Try = 1 (Online Change with Download fallback), Force = 2, Keep = 3
                    int optionVal = 1; // Default to Try
                    string m = (mode ?? "").Trim().ToLowerInvariant();
                    if (m == "download" || m == "never")
                    {
                        optionVal = 0;
                    }
                    else if (m == "try" || m == "try_online_change")
                    {
                        optionVal = 1;
                    }
                    else if (m == "force" || m == "force_online_change")
                    {
                        optionVal = 2;
                    }
                    else if (m == "keep" || m == "login_only")
                    {
                        optionVal = 3;
                    }

                    object changeOptionObj = Enum.ToObject(param0Type, optionVal);
                    object[] loginArgs = new object[] { changeOptionObj, deleteForeignApps };

                    try
                    {
                        CodesysContext.LogToIde($"[STEP] plc_login: Calling login({changeOptionObj}, deleteForeignApps={deleteForeignApps}) on Thread={System.Threading.Thread.CurrentThread.ManagedThreadId} (Win32={win32ThreadId}, Apartment={System.Threading.Thread.CurrentThread.GetApartmentState()})...");

                        using (var logonWatchdog = new DeviceLogonWatchdog(
                            win32ThreadId,
                            creds.Username,
                            creds.Password,
                            confirmGenericPrompts: true,
                            cancelLogonWithoutCredentials: !applyScriptCreds))
                        {
                            try
                            {
                                loginMethod.Invoke(onlineApp, loginArgs);
                            }
                            finally
                            {
                                logonCancelledNoCreds = logonWatchdog.LogonDialogCancelledDueToMissingCredentials;
                            }
                        }

                        TryEvictOnlineVarRefs(onlineApp, null);
                        CodesysContext.LogToIde($"[STEP] plc_login: loginMethod.Invoke returned! Querying status...");
                        var status = GetOnlineStatus();

                        if (ensureRunning || autoRecoverException)
                        {
                            status = EnsureOnlineAppRunningAndHealthy(
                                onlineApp,
                                status,
                                ensureRunning,
                                autoRecoverException,
                                () =>
                                {
                                    object downloadOpt = Enum.ToObject(param0Type, 0);
                                    using (new DeviceLogonWatchdog(
                                        win32ThreadId,
                                        creds.Username,
                                        creds.Password,
                                        confirmGenericPrompts: true,
                                        cancelLogonWithoutCredentials: !applyScriptCreds))
                                    {
                                        loginMethod.Invoke(onlineApp, new object[] { downloadOpt, true });
                                    }
                                    TryEvictOnlineVarRefs(onlineApp, null);
                                    return GetOnlineStatus();
                                },
                                GetOnlineStatus);
                        }

                        if (status.isLoggedIn)
                        {
                            CodesysContext.LogToIde($"[SUCCESS] plc_login: Connected to SoftPLC (State: {status.applicationState}, Operation: {status.operationState})");
                        }
                        else
                        {
                            CodesysContext.LogToIde($"[WARNING] plc_login: Session login returned false.");
                        }
                        return status;
                    }
                    catch (TargetInvocationException ex)
                    {
                        var inner = ex.InnerException ?? ex;
                        if (logonCancelledNoCreds)
                        {
                            string cancelledMsg = "Target PLC requested Device User Logon credentials, but none were provided. " + inner.Message;
                            CodesysContext.LogToIde($"[INFO] plc_login: {cancelledMsg}; fast-failing and skipping session rebuild / rawApp.Login fallback.");
                            var visibleDialogsCancel = DeviceLogonWatchdog.InspectAndDismissLoginErrorDialogs(win32ThreadId);
                            DeviceLogonWatchdog.StartPostFailureErrorSweep(win32ThreadId, 1500);
                            string fullCancelErr = BuildPlcLoginErrorMessage(cancelledMsg, creds, visibleDialogsCancel);
                            CodesysContext.LogToIde($"[ERROR] plc_login failed: {fullCancelErr}");
                            throw new Exception(fullCancelErr);
                        }

                        if (ShouldAttemptSessionRebuildFallback(optionVal, inner.Message))
                        {
                            CodesysContext.LogToIde($"[INFO] plc_login: ScriptDriverOnline.login failed ({inner.Message}); rebuilding stale session and retrying under DeviceLogonWatchdog...");
                            try
                            {
                                // Rebuild stale PLC session before retrying (prevents Invalid SessionID on Download)
                                ClearSession();
                                System.Threading.Thread.Sleep(250);
                                if (applyScriptCreds && CodesysContext.Online != null)
                                {
                                    try
                                    {
                                        var setCredMethod = CodesysContext.Online.GetType().GetMethod("set_default_credentials", new Type[] { typeof(string), typeof(string) });
                                        setCredMethod?.Invoke(CodesysContext.Online, new object[] { creds.Username, creds.Password ?? string.Empty });
                                    }
                                    catch { }
                                }
                                onlineApp = GetOrCreateOnlineApp(appName);
                                loginMethod = onlineApp.GetType().GetMethod("login");

                                var rawAppMethod = onlineApp.GetType().GetMethod("get_Application",
                                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                                object rawApp = rawAppMethod?.Invoke(onlineApp, null);

                                bool retryHitAuthError = false;
                                Exception authRetryEx = null;
                                using (var retryWatchdog = new DeviceLogonWatchdog(
                                    win32ThreadId,
                                    creds.Username,
                                    creds.Password,
                                    confirmGenericPrompts: true,
                                    cancelLogonWithoutCredentials: !applyScriptCreds))
                                {
                                    bool scriptRetryOk = false;
                                    if (loginMethod != null)
                                    {
                                        try
                                        {
                                            CodesysContext.LogToIde("[INFO] plc_login (session rebuild): retrying ScriptDriverOnline.login(Never, true) on fresh session...");
                                            loginMethod.Invoke(onlineApp, new object[] { Enum.ToObject(param0Type, 0), true });
                                            scriptRetryOk = GetOnlineStatus().isLoggedIn;
                                        }
                                        catch (Exception srEx)
                                        {
                                            var srInner = (srEx is TargetInvocationException t && t.InnerException != null) ? t.InnerException : srEx;
                                            if (retryWatchdog.LogonDialogCancelledDueToMissingCredentials || IsAuthenticationFailureMessage(srInner.Message))
                                            {
                                                retryHitAuthError = true;
                                                authRetryEx = retryWatchdog.LogonDialogCancelledDueToMissingCredentials
                                                    ? new InvalidOperationException("Target PLC requested Device User Logon credentials, but none were provided. " + srInner.Message)
                                                    : srInner;
                                                CodesysContext.LogToIde($"[INFO] plc_login (session rebuild): Authentication failure detected on retry; skipping UI-native rawApp.Login fallback.");
                                            }
                                            else
                                            {
                                                CodesysContext.LogToIde($"[INFO] plc_login (session rebuild): ScriptDriverOnline retry note: {srInner.Message}");
                                            }
                                        }
                                    }

                                    if (!scriptRetryOk && !retryHitAuthError && rawApp != null)
                                    {
                                        var nativeLogin = rawApp.GetType().GetMethod("Login", new[] { typeof(bool) });
                                        if (nativeLogin != null)
                                        {
                                            nativeLogin.Invoke(rawApp, new object[] { false });
                                        }

                                        var midStatus = GetOnlineStatus();
                                        bool hasProgram = midStatus.decodedOperationFlags.Contains("ProgramLoaded")
                                                          && !string.Equals(midStatus.applicationState, "none", StringComparison.OrdinalIgnoreCase);
                                        if (!midStatus.isLoggedIn || !hasProgram)
                                        {
                                            CodesysContext.LogToIde($"[INFO] plc_login (native fallback): isLoggedIn={midStatus.isLoggedIn}, state={midStatus.applicationState}, hasProgram={hasProgram}; invoking CreateAppOnDevice + Download(false)...");
                                            var createApp = rawApp.GetType().GetMethod("CreateAppOnDevice", new[] { typeof(string) });
                                            if (createApp != null)
                                            {
                                                try { createApp.Invoke(rawApp, new object[] { string.Empty }); }
                                                catch (Exception caEx)
                                                {
                                                    var caInner = (caEx is TargetInvocationException t && t.InnerException != null) ? t.InnerException : caEx;
                                                    CodesysContext.LogToIde($"[INFO] plc_login (native fallback): CreateAppOnDevice note: {caInner.Message}");
                                                }
                                            }
                                            var nativeDownload = rawApp.GetType().GetMethod("Download", new[] { typeof(bool) });
                                            if (nativeDownload != null)
                                            {
                                                nativeDownload.Invoke(rawApp, new object[] { false });
                                                CodesysContext.LogToIde("[INFO] plc_login (native fallback): Download(false) completed.");
                                            }
                                        }
                                    }
                                }

                                if (retryHitAuthError && authRetryEx != null)
                                {
                                    inner = authRetryEx;
                                }
                                else
                                {
                                    TryEvictOnlineVarRefs(onlineApp, null);
                                    var fbStatus = GetOnlineStatus();
                                    if (fbStatus.isLoggedIn)
                                    {
                                        if (ensureRunning || autoRecoverException)
                                        {
                                            fbStatus = EnsureOnlineAppRunningAndHealthy(
                                                onlineApp,
                                                fbStatus,
                                                ensureRunning,
                                                autoRecoverException,
                                                () =>
                                                {
                                                    var nativeDl = rawApp?.GetType().GetMethod("Download", new[] { typeof(bool) });
                                                    using (new DeviceLogonWatchdog(
                                                        win32ThreadId,
                                                        creds.Username,
                                                        creds.Password,
                                                        confirmGenericPrompts: true,
                                                        cancelLogonWithoutCredentials: !applyScriptCreds))
                                                    {
                                                        nativeDl?.Invoke(rawApp, new object[] { false });
                                                    }
                                                    TryEvictOnlineVarRefs(onlineApp, null);
                                                    return GetOnlineStatus();
                                                },
                                                GetOnlineStatus);
                                        }
                                        CodesysContext.LogToIde($"[SUCCESS] plc_login (session rebuild): Connected to SoftPLC (State: {fbStatus.applicationState}, Operation: {fbStatus.operationState})");
                                        return fbStatus;
                                    }
                                }
                            }
                            catch (Exception fbEx)
                            {
                                var fbInner = (fbEx is TargetInvocationException tie && tie.InnerException != null) ? tie.InnerException : fbEx;
                                CodesysContext.LogToIde($"[WARNING] plc_login session rebuild fallback failed: {fbInner.Message}");
                                if (IsAuthenticationFailureMessage(fbInner.Message))
                                {
                                    inner = fbInner;
                                }
                            }
                        }
                        else if (IsAuthenticationFailureMessage(inner.Message))
                        {
                            CodesysContext.LogToIde($"[INFO] plc_login: Authentication failure detected ({inner.Message}); fast-failing and skipping session rebuild / rawApp.Login fallback.");
                        }

                        var visibleDialogs = DeviceLogonWatchdog.InspectAndDismissLoginErrorDialogs(win32ThreadId);
                        DeviceLogonWatchdog.StartPostFailureErrorSweep(win32ThreadId, 1500);
                        string fullErr = BuildPlcLoginErrorMessage(inner.ToString(), creds, visibleDialogs);
                        CodesysContext.LogToIde($"[ERROR] plc_login failed: {fullErr}");
                        throw new Exception(fullErr);
                    }
                    catch (Exception ex)
                    {
                        string rawMsg = logonCancelledNoCreds && !IsAuthenticationFailureMessage(ex.Message)
                            ? "Target PLC requested Device User Logon credentials, but none were provided. " + ex.Message
                            : ex.ToString();
                        var visibleDialogs = DeviceLogonWatchdog.InspectAndDismissLoginErrorDialogs(win32ThreadId);
                        DeviceLogonWatchdog.StartPostFailureErrorSweep(win32ThreadId, 1500);
                        string fullErr = BuildPlcLoginErrorMessage(rawMsg, creds, visibleDialogs);
                        CodesysContext.LogToIde($"[ERROR] plc_login failed: {fullErr}");
                        throw new Exception(fullErr);
                    }
                }
                finally
                {
                    ClearScriptOnlineCredentials(CodesysContext.Online);
                }
            }, 120000);
        }

        public static OnlineStatusResult PlcLogout()
        {
            return CodesysContext.RunOnPrimaryThread(() =>
            {
                ClearSession();
                CodesysContext.LogToIde("plc_logout: Disconnected and logged out from PLC");
                return GetOnlineStatus();
            }, 120000);
        }

        public static OnlineStatusResult PlcControl(string action)
        {
            return CodesysContext.RunOnPrimaryThread(() =>
            {
                var onlineApp = GetOrCreateOnlineApp();
                if (string.IsNullOrEmpty(action))
                    throw new ArgumentException("Parameter 'action' is required (e.g. 'start', 'stop', 'reset').");

                string act = action.Trim().ToLowerInvariant();
                if (act == "start")
                {
                    var curState = GetMemberValue(onlineApp, "application_state")?.ToString() ?? "";
                    if (!string.Equals(curState, "run", StringComparison.OrdinalIgnoreCase))
                    {
                        var startMethod = onlineApp.GetType().GetMethod("start");
                        startMethod?.Invoke(onlineApp, null);
                    }
                    CodesysContext.LogToIde("plc_control: Started PLC execution (RUN)");
                }
                else if (act == "stop")
                {
                    var curState = GetMemberValue(onlineApp, "application_state")?.ToString() ?? "";
                    if (!string.Equals(curState, "stop", StringComparison.OrdinalIgnoreCase))
                    {
                        var stopMethod = onlineApp.GetType().GetMethod("stop");
                        stopMethod?.Invoke(onlineApp, null);
                    }
                    CodesysContext.LogToIde("plc_control: Stopped PLC execution (STOP)");
                }
                else if (act == "reset")
                {
                    var resetMethod = onlineApp.GetType().GetMethod("reset");
                    if (resetMethod != null)
                    {
                        var p = resetMethod.GetParameters();
                        if (p.Length == 0)
                        {
                            resetMethod.Invoke(onlineApp, null);
                        }
                        else if (p.Length == 1)
                        {
                            object resetOpt = Enum.ToObject(p[0].ParameterType, 0);
                            resetMethod.Invoke(onlineApp, new object[] { resetOpt });
                        }
                        else if (p.Length == 2)
                        {
                            object resetOpt = Enum.ToObject(p[0].ParameterType, 0);
                            resetMethod.Invoke(onlineApp, new object[] { resetOpt, false });
                        }
                    }
                    TryEvictOnlineVarRefs(onlineApp, null);
                    CodesysContext.LogToIde("plc_control: Reset PLC application");
                }
                else
                {
                    throw new NotSupportedException($"Action '{action}' is not supported. Use 'start', 'stop', or 'reset'.");
                }

                return GetOnlineStatus();
            }, 120000);
        }

        public static string NormalizeBootApplicationMode(string mode, string outputPath)
        {
            string trimmedMode = string.IsNullOrWhiteSpace(mode) ? null : mode.Trim().ToLowerInvariant();
            string trimmedOutputPath = string.IsNullOrWhiteSpace(outputPath) ? null : outputPath.Trim();

            if (trimmedMode == null)
            {
                return trimmedOutputPath != null ? "offline" : "online";
            }

            if (trimmedMode == "online")
            {
                if (trimmedOutputPath != null)
                {
                    throw new ArgumentException("Parameter 'output_path' is only valid when mode='offline'. Omit 'output_path' for online boot application creation or pass mode='offline'.");
                }
                return "online";
            }

            if (trimmedMode == "offline")
            {
                return "offline";
            }

            throw new ArgumentException($"Invalid mode '{mode}'. Supported values: 'online', 'offline'.");
        }

        public static BootApplicationResult InvokeOnlineCreateBootApplication(object onlineApp, string appName = null, Action<Action> dialogGuard = null)
        {
            var res = new BootApplicationResult
            {
                mode = "online",
                applicationName = appName
            };

            if (onlineApp == null)
            {
                res.success = false;
                res.isLoggedIn = false;
                res.applicationState = "Offline";
                res.message = "Not logged in to any active PLC/SoftPLC application.";
                res.hints = McpFeedbackHelper.TrimHints(new List<string>
                {
                    "Call plc_login(mode=\"download\", ensure_running=true) first, then retry create_boot_application().",
                    "To export an offline boot project file without connecting to a PLC, pass mode=\"offline\" (and optional output_path)."
                }).ToList();
                return res;
            }

            var isLoggedVal = GetMemberValue(onlineApp, "is_logged_in") ?? GetMemberValue(onlineApp, "IsLoggedIn");
            bool isLoggedIn = isLoggedVal != null && Convert.ToBoolean(isLoggedVal);
            string appState = (GetMemberValue(onlineApp, "application_state") ?? GetMemberValue(onlineApp, "ApplicationState"))?.ToString() ?? "Unknown";

            res.isLoggedIn = isLoggedIn;
            res.applicationState = appState;

            if (!isLoggedIn)
            {
                res.success = false;
                res.message = $"PLC online application is not logged in (state: {appState}). Cannot create online boot application.";
                res.hints = McpFeedbackHelper.TrimHints(new List<string>
                {
                    "Call plc_login(mode=\"download\", ensure_running=true) to log in and download first, then retry create_boot_application().",
                    "If you want an offline boot application file instead, call create_boot_application(mode=\"offline\", output_path=\"...\")."
                }).ToList();
                return res;
            }

            if (string.Equals(appState, "none", StringComparison.OrdinalIgnoreCase))
            {
                res.success = false;
                res.message = "No application is downloaded on the target PLC (applicationState='none'). Cannot create boot application.";
                res.hints = McpFeedbackHelper.TrimHints(new List<string>
                {
                    "Download the application first via plc_login(mode=\"download\", ensure_running=true), then call create_boot_application()."
                }).ToList();
                return res;
            }

            Action<Action> run = dialogGuard ?? (a => a());
            Exception lastError = null;
            bool foundAnyMethod = false;
            string appSuffix = string.IsNullOrEmpty(appName) ? string.Empty : $" for '{appName}'";

            var scriptMethod = onlineApp.GetType().GetMethod("create_boot_application", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
            if (scriptMethod != null)
            {
                foundAnyMethod = true;
                try
                {
                    run(() => scriptMethod.Invoke(onlineApp, null));
                    res.success = true;
                    res.invocationPath = "IScriptOnlineApplication.create_boot_application";
                    string refreshedState = (GetMemberValue(onlineApp, "application_state") ?? GetMemberValue(onlineApp, "ApplicationState"))?.ToString();
                    if (!string.IsNullOrEmpty(refreshedState)) res.applicationState = refreshedState;
                    res.message = $"Boot application created on active PLC{appSuffix} (state: {res.applicationState}).";
                    return res;
                }
                catch (Exception ex)
                {
                    lastError = (ex is TargetInvocationException tie && tie.InnerException != null) ? tie.InnerException : ex;
                }
            }

            object rawApp = null;
            try
            {
                var getRawAppMethod = onlineApp.GetType().GetMethod("get_Application", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null, Type.EmptyTypes, null);
                if (getRawAppMethod != null)
                {
                    rawApp = getRawAppMethod.Invoke(onlineApp, null);
                }
            }
            catch (Exception ex)
            {
                if (lastError == null)
                {
                    lastError = (ex is TargetInvocationException tie && tie.InnerException != null) ? tie.InnerException : ex;
                }
            }

            object nativeTarget = rawApp ?? onlineApp;
            var nativeMethod = nativeTarget.GetType().GetMethod("CreateBootProject", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
            if (nativeMethod == null && rawApp != null)
            {
                nativeTarget = onlineApp;
                nativeMethod = onlineApp.GetType().GetMethod("CreateBootProject", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
            }

            if (nativeMethod != null)
            {
                foundAnyMethod = true;
                try
                {
                    run(() => nativeMethod.Invoke(nativeTarget, null));
                    res.success = true;
                    res.invocationPath = "IOnlineApplication3.CreateBootProject";
                    string refreshedState = (GetMemberValue(onlineApp, "application_state") ?? GetMemberValue(onlineApp, "ApplicationState"))?.ToString();
                    if (!string.IsNullOrEmpty(refreshedState)) res.applicationState = refreshedState;
                    res.message = $"Boot application created on active PLC via native IOnlineApplication3{appSuffix} (state: {res.applicationState}).";
                    return res;
                }
                catch (Exception ex)
                {
                    lastError = (ex is TargetInvocationException tie && tie.InnerException != null) ? tie.InnerException : ex;
                }
            }

            res.success = false;
            if (lastError != null)
            {
                res.message = $"Failed to create online boot application{appSuffix}: {lastError.Message}";
            }
            else if (!foundAnyMethod)
            {
                res.message = $"Online application type '{onlineApp.GetType().FullName}' does not expose create_boot_application() or CreateBootProject().";
            }
            else
            {
                res.message = $"Failed to create online boot application{appSuffix}.";
            }

            res.hints = McpFeedbackHelper.TrimHints(new List<string>
            {
                "Verify the PLC connection and runtime state via get_online_status().",
                "Ensure the project is compiled and downloaded with plc_login(mode=\"download\", ensure_running=true), then retry.",
                "To generate offline boot project files on disk instead, call create_boot_application(mode=\"offline\", output_path=\"...\")."
            }).ToList();
            return res;
        }

        public static string TryExtractScriptObjectName(object obj)
        {
            if (obj == null) return null;

            try
            {
                if (obj is IScriptObject scriptObj)
                {
                    string n = scriptObj.get_name();
                    if (!string.IsNullOrWhiteSpace(n)) return n;
                }
                else if (obj is IExtendedObject<IScriptObject> extObj && extObj.BaseObject != null)
                {
                    string n = extObj.BaseObject.get_name();
                    if (!string.IsNullOrWhiteSpace(n)) return n;
                }
            }
            catch { }

            try
            {
                var baseObj = obj.GetType().GetProperty("BaseObject")?.GetValue(obj, null);
                if (baseObj != null && !ReferenceEquals(baseObj, obj))
                {
                    string nested = TryExtractScriptObjectName(baseObj);
                    if (!string.IsNullOrWhiteSpace(nested)) return nested;
                }
            }
            catch { }

            string direct = GetMemberValue(obj, "get_name")?.ToString()
                ?? GetMemberValue(obj, "name")?.ToString()
                ?? GetMemberValue(obj, "Name")?.ToString();
            return string.IsNullOrWhiteSpace(direct) ? null : direct;
        }

        public static BootApplicationResult CreateBootApplication(string appName = null, string mode = null, string outputPath = null)
        {
            string normalizedMode = NormalizeBootApplicationMode(mode, outputPath);
            string trimmedOutputPath = string.IsNullOrWhiteSpace(outputPath) ? null : outputPath.Trim();

            return CodesysContext.RunOnPrimaryThread(() =>
            {
                var proj = CodesysContext.PrimaryProject;
                if (proj == null)
                {
                    return new BootApplicationResult
                    {
                        success = false,
                        mode = normalizedMode,
                        isLoggedIn = false,
                        applicationState = "Offline",
                        outputPath = trimmedOutputPath,
                        message = "No active CODESYS project is currently open.",
                        hints = McpFeedbackHelper.TrimHints(new List<string>
                        {
                            "Open a CODESYS project first with open_project(path=\"...\")."
                        }).ToList()
                    };
                }

                string resolvedAppName = string.IsNullOrWhiteSpace(appName) ? null : appName.Trim();
                if (resolvedAppName == null)
                {
                    try
                    {
                        resolvedAppName = TryExtractScriptObjectName(proj.active_application);
                    }
                    catch { }
                }

                if (normalizedMode == "online")
                {
                    object onlineApp = null;
                    if (_cachedOnlineApp != null)
                    {
                        bool reuseCached = true;
                        if (!string.IsNullOrWhiteSpace(appName))
                        {
                            try
                            {
                                var cachedAppObj = GetMemberValue(_cachedOnlineApp, "application")
                                    ?? GetMemberValue(_cachedOnlineApp, "get_application");
                                string cachedAppName = TryExtractScriptObjectName(cachedAppObj);
                                if (string.IsNullOrEmpty(cachedAppName) || !string.Equals(cachedAppName, appName.Trim(), StringComparison.OrdinalIgnoreCase))
                                {
                                    reuseCached = false;
                                }
                            }
                            catch
                            {
                                reuseCached = false;
                            }
                        }

                        if (reuseCached)
                        {
                            try
                            {
                                var loggedVal = GetMemberValue(_cachedOnlineApp, "is_logged_in") ?? GetMemberValue(_cachedOnlineApp, "IsLoggedIn");
                                bool logged = loggedVal != null && Convert.ToBoolean(loggedVal);
                                if (logged)
                                {
                                    onlineApp = _cachedOnlineApp;
                                }
                            }
                            catch { }
                        }
                    }

                    if (onlineApp == null && CodesysContext.Online != null)
                    {
                        try
                        {
                            onlineApp = GetOrCreateOnlineApp(string.IsNullOrWhiteSpace(appName) ? null : appName.Trim());
                        }
                        catch (FileNotFoundException fnf)
                        {
                            return new BootApplicationResult
                            {
                                success = false,
                                mode = "online",
                                applicationName = resolvedAppName,
                                isLoggedIn = false,
                                applicationState = "Unknown",
                                message = fnf.Message,
                                hints = McpFeedbackHelper.TrimHints(new List<string>
                                {
                                    "Call get_project_tree() to inspect available application names, or omit app_name to use the active application."
                                }).ToList()
                            };
                        }
                        catch
                        {
                            onlineApp = null;
                        }
                    }

                    var creds = ResolveDeviceCredentials();
                    int win32ThreadId = DeviceLogonWatchdog.GetCurrentThreadId();
                    Action<Action> dialogGuard = action =>
                    {
                        using (new DeviceLogonWatchdog(win32ThreadId, creds.Username, creds.Password, confirmGenericPrompts: true))
                        {
                            action();
                        }
                    };

                    var onlineResult = InvokeOnlineCreateBootApplication(onlineApp, resolvedAppName, dialogGuard);
                    CodesysContext.LogToIde($"create_boot_application(online): success={onlineResult.success}, path={onlineResult.invocationPath}, msg={onlineResult.message}");
                    return onlineResult;
                }

                // Offline boot application file export
                _3S.CoDeSys.ScriptEngine.BasicFunctionality.IScriptApplication app = null;
                if (!string.IsNullOrWhiteSpace(appName))
                {
                    var ext = CodesysOperations.FindObjectByName(appName.Trim());
                    if (ext != null)
                    {
                        app = CodesysOperations.GetExtension<_3S.CoDeSys.ScriptEngine.BasicFunctionality.IScriptApplication>(ext);
                    }
                }

                if (app == null)
                {
                    try
                    {
                        var prop = proj.GetType().GetProperty("active_application");
                        var activeAppExt = prop?.GetValue(proj, null);
                        if (activeAppExt != null)
                        {
                            app = CodesysOperations.GetExtension<_3S.CoDeSys.ScriptEngine.BasicFunctionality.IScriptApplication>(activeAppExt);
                        }
                    }
                    catch { }
                }

                if (app == null)
                {
                    return new BootApplicationResult
                    {
                        success = false,
                        mode = "offline",
                        applicationName = resolvedAppName,
                        outputPath = trimmedOutputPath,
                        message = "Could not resolve active application to create offline boot project.",
                        hints = McpFeedbackHelper.TrimHints(new List<string>
                        {
                            "Call get_project_tree() to verify an application exists in the active project, or pass a valid app_name."
                        }).ToList()
                    };
                }

                try
                {
                    if (trimmedOutputPath != null)
                    {
                        string parentDir = Path.GetDirectoryName(trimmedOutputPath);
                        if (!string.IsNullOrEmpty(parentDir) && !Directory.Exists(parentDir))
                        {
                            Directory.CreateDirectory(parentDir);
                        }
                    }

                    var creds = ResolveDeviceCredentials();
                    int win32ThreadId = DeviceLogonWatchdog.GetCurrentThreadId();
                    using (new DeviceLogonWatchdog(win32ThreadId, creds.Username, creds.Password, confirmGenericPrompts: true))
                    {
                        app.create_boot_application(trimmedOutputPath);
                    }

                    CodesysContext.LogToIde($"create_boot_application(offline): Successfully created boot project{(trimmedOutputPath != null ? $" at '{trimmedOutputPath}'" : string.Empty)}");
                    return new BootApplicationResult
                    {
                        success = true,
                        mode = "offline",
                        applicationName = resolvedAppName,
                        outputPath = trimmedOutputPath,
                        invocationPath = "IScriptApplication.create_boot_application",
                        message = trimmedOutputPath != null
                            ? $"Offline boot application exported to '{trimmedOutputPath}'."
                            : "Offline boot application created successfully."
                    };
                }
                catch (Exception ex)
                {
                    var inner = (ex is TargetInvocationException tie && tie.InnerException != null) ? tie.InnerException : ex;
                    CodesysContext.LogToIde($"[ERROR] create_boot_application(offline) failed: {inner.Message}");
                    return new BootApplicationResult
                    {
                        success = false,
                        mode = "offline",
                        applicationName = resolvedAppName,
                        outputPath = trimmedOutputPath,
                        message = $"Failed to create offline boot application: {inner.Message}",
                        hints = McpFeedbackHelper.TrimHints(new List<string>
                        {
                            "Ensure the project compiles cleanly via compile_project() and output_path is writable."
                        }).ToList()
                    };
                }
            }, 120000);
        }

        public static object InspectOnline(string targetName = "Device")
        {
            return CodesysContext.RunOnPrimaryThread(() =>
            {
                var dict = new Dictionary<string, object>();
                
                if (CodesysContext.Online != null)
                {
                    dict["online_type"] = CodesysContext.Online.GetType().FullName;
                    var onlineMethods = new List<string>();
                    foreach (var m in CodesysContext.Online.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
                    {
                        onlineMethods.Add($"{m.ReturnType.Name} {m.Name}({string.Join(", ", m.GetParameters().Select(p => p.ParameterType.Name + " " + p.Name))})");
                    }
                    dict["online_methods"] = onlineMethods;

                    try
                    {
                        var getGateways = CodesysContext.Online.GetType().GetMethod("get_gateways");
                        var gwObj = getGateways?.Invoke(CodesysContext.Online, null);
                        if (gwObj != null)
                        {
                            dict["gateways_type"] = gwObj.GetType().FullName;
                            var gwMethods = new List<string>();
                            foreach (var m in gwObj.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
                            {
                                gwMethods.Add($"{m.ReturnType.Name} {m.Name}({string.Join(", ", m.GetParameters().Select(p => p.ParameterType.Name + " " + p.Name))})");
                            }
                            dict["gateways_methods"] = gwMethods;

                            // Scan Gateway-1
                            try
                            {
                                if (gwObj is IEnumerable gwEnumScan)
                                {
                                    foreach (var g in gwEnumScan)
                                    {
                                        var scanMethod = g.GetType().GetMethod("perform_network_scan");
                                        if (scanMethod != null)
                                        {
                                            var scanRes = scanMethod.Invoke(g, null) as IEnumerable;
                                            var scannedList = new List<Dictionary<string, object>>();
                                            if (scanRes != null)
                                            {
                                                foreach (var item in scanRes)
                                                {
                                                    var idict = new Dictionary<string, object>();
                                                    idict["type"] = item.GetType().FullName;
                                                    var iprops = new List<string>();
                                                    foreach (var prop in item.GetType().GetProperties())
                                                    {
                                                        try { iprops.Add($"{prop.Name} = {prop.GetValue(item, null)}"); } catch { }
                                                    }
                                                    idict["properties"] = iprops;
                                                    scannedList.Add(idict);
                                                }
                                            }
                                            dict["scanned_devices"] = scannedList;
                                        }
                                        break;
                                    }
                                }
                            }
                            catch (Exception scEx)
                            {
                                dict["scan_error"] = scEx.ToString();
                            }

                            // If enumerable, list gateways
                            var gwList = new List<Dictionary<string, object>>();
                            if (gwObj is IEnumerable gwEnum)
                            {
                                foreach (var g in gwEnum)
                                {
                                    var gd = new Dictionary<string, object>();
                                    gd["type"] = g.GetType().FullName;
                                    var gp = new List<string>();
                                    foreach (var p in g.GetType().GetProperties())
                                    {
                                        try { gp.Add($"{p.Name} = {p.GetValue(g, null)}"); } catch { }
                                    }
                                    gd["properties"] = gp;
                                    var gm = new List<string>();
                                    foreach (var m in g.GetType().GetMethods())
                                    {
                                        gm.Add($"{m.ReturnType.Name} {m.Name}({string.Join(", ", m.GetParameters().Select(p => p.ParameterType.Name + " " + p.Name))})");
                                    }
                                    gd["methods"] = gm;
                                    gwList.Add(gd);
                                }
                            }
                            dict["gateways_list"] = gwList;
                        }
                    }
                    catch (Exception gwx)
                    {
                        dict["gateways_error"] = gwx.ToString();
                    }
                }

                var devObj = CodesysOperations.FindObjectByName(targetName);
                if (devObj != null)
                {
                    // Inspect message categories
                    try
                    {
                        var sys3 = CodesysContext.System as ISystem3;
                        if (sys3 != null)
                        {
                            var catList = new List<Dictionary<string, object>>();
                            foreach (var cat in sys3.get_message_categories())
                            {
                                var cd = new Dictionary<string, object>();
                                cd["guid"] = cat.ToString();
                                var msgs = sys3.get_message_objects(cat);
                                cd["count"] = msgs != null ? msgs.Count : 0;
                                var sample = new List<string>();
                                if (msgs != null)
                                {
                                    foreach (var m in msgs)
                                    {
                                        if (m is IScriptMessage sm)
                                        {
                                            sample.Add($"[{sm.severity}] {sm.prefix}{sm.number}: {sm.text}");
                                        }
                                    }
                                }
                                cd["messages"] = sample;
                                catList.Add(cd);
                            }
                            dict["message_categories"] = catList;
                        }
                    }
                    catch (Exception mex)
                    {
                        dict["message_categories_error"] = mex.ToString();
                    }
                    dict["target_type"] = devObj.GetType().FullName;
                    var extList = new List<string>();
                    var extProps = new Dictionary<string, object>();
                    var ext = devObj as IExtendedObject<IScriptObject>;
                    if (ext != null && ext.Extensions != null)
                    {
                        foreach (var e in ext.Extensions)
                        {
                            string eType = e.GetType().FullName;
                            extList.Add(eType);
                            var pList = new List<string>();
                            foreach (var prop in e.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
                            {
                                try
                                {
                                    var val = prop.GetValue(e, null);
                                    pList.Add($"{prop.Name} = {val}");
                                }
                                catch (Exception px)
                                {
                                    pList.Add($"{prop.Name} = <ERR: {px.Message}>");
                                }
                            }
                            extProps[eType] = pList;
                        }
                    }
                    dict["extensions"] = extList;
                    dict["extension_properties"] = extProps;

                    // Inspect connectors
                    var connInfo = new List<Dictionary<string, object>>();
                    if (ext != null && ext.Extensions != null)
                    {
                        foreach (var e in ext.Extensions)
                    {
                        var connProp = e.GetType().GetProperty("connectors");
                        if (connProp != null)
                        {
                            var connSet = connProp.GetValue(e, null) as IEnumerable;
                            if (connSet != null)
                            {
                                foreach (var c in connSet)
                                {
                                    var cd = new Dictionary<string, object>();
                                    cd["type"] = c.GetType().FullName;
                                    var cProps = new List<string>();
                                    foreach (var cp in c.GetType().GetProperties())
                                    {
                                        try { cProps.Add($"{cp.Name} = {cp.GetValue(c, null)}"); }
                                        catch (Exception cpx) { cProps.Add($"{cp.Name} = <ERR: {cpx.Message}>"); }
                                    }
                                    cd["properties"] = cProps;

                                    var cMethods = new List<string>();
                                    foreach (var cm in c.GetType().GetMethods())
                                    {
                                        cMethods.Add($"{cm.ReturnType.Name} {cm.Name}({string.Join(", ", cm.GetParameters().Select(p => p.ParameterType.Name + " " + p.Name))})");
                                    }
                                    cd["methods"] = cMethods;
                                    connInfo.Add(cd);
                                }
                            }
                        }
                    }
                    }
                    dict["connectors"] = connInfo;

                    var methods = new List<string>();
                    foreach (var m in devObj.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
                    {
                        methods.Add($"{m.ReturnType.Name} {m.Name}({string.Join(", ", m.GetParameters().Select(p => p.ParameterType.Name + " " + p.Name))})");
                    }
                    dict["target_methods"] = methods;

                    if (CodesysContext.Online != null)
                    {
                        try
                        {
                            MethodInfo createDevMethod = null;
                            foreach (var cm in CodesysContext.Online.GetType().GetMethods())
                            {
                                if (cm.Name == "create_online_device")
                                {
                                    createDevMethod = cm;
                                    break;
                                }
                            }
                            if (createDevMethod != null)
                            {
                                var odev = createDevMethod.Invoke(CodesysContext.Online, new object[] { devObj });
                                if (odev != null)
                                {
                                    dict["online_device_type"] = odev.GetType().FullName;
                                    var odevMethods = new List<string>();
                                    foreach (var m in odev.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
                                    {
                                        odevMethods.Add($"{m.ReturnType.Name} {m.Name}({string.Join(", ", m.GetParameters().Select(p => p.ParameterType.Name + " " + p.Name))})");
                                    }
                                    dict["online_device_methods"] = odevMethods;
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            dict["create_online_device_error"] = ex.ToString();
                        }
                    }
                }

                return dict;
            });
        }
    }
}
