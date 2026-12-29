using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using _3S.CoDeSys.ScriptEngine;
using _3S.CoDeSys.ScriptEngine.BasicFunctionality;

namespace CodesysMcp
{
    public class DeviceCommunicationPathInfo
    {
        public string gatewayGuid { get; set; }
        public string gatewayName { get; set; }
        public string deviceAddress { get; set; }
        public string deviceName { get; set; }
        public string scannedDeviceName { get; set; }
        public string scannedIpAddressAndPort { get; set; }
        public string scannedTargetName { get; set; }
        public string scannedTargetType { get; set; }
        public string scannedTargetId { get; set; }
        public string scannedTargetVersion { get; set; }
        public string scannedTargetVendor { get; set; }
        public bool? isCommunicationEncrypted { get; set; }
        public bool? secureOnlineMode { get; set; }
        public bool? promptAtLogin { get; set; }
        public int? monitoringIntervalMs { get; set; }
    }

    public class ScannedDeviceInfo
    {
        public string deviceName { get; set; }
        public string typeName { get; set; }
        public string vendorName { get; set; }
        public string address { get; set; }
        public string parentAddress { get; set; }
        public string deviceId { get; set; }
        public string blockDriver { get; set; }
        public bool lockedInCache { get; set; }
    }

    public class GatewayInfo
    {
        public string name { get; set; }
        public string guid { get; set; }
        public string driverName { get; set; }
        public string driverGuid { get; set; }
        public Dictionary<string, string> configParams { get; set; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public List<ScannedDeviceInfo> scannedDevices { get; set; } = new List<ScannedDeviceInfo>();
    }

    public class GetDeviceGatewayResult
    {
        public bool success { get; set; }
        public string deviceName { get; set; }
        public bool isConfigured { get; set; }
        public bool scanPerformed { get; set; }
        public DeviceCommunicationPathInfo currentPath { get; set; }
        public List<GatewayInfo> gateways { get; set; } = new List<GatewayInfo>();
        public string message { get; set; }
        public List<string> hints { get; set; } = new List<string>();
    }

    public class SetDeviceGatewayResult
    {
        public bool success { get; set; }
        public string deviceName { get; set; }
        public string gatewayName { get; set; }
        public string gatewayGuid { get; set; }
        public bool gatewayCreated { get; set; }
        public string mode { get; set; }
        public string target { get; set; }
        public int? port { get; set; }
        public bool saved { get; set; }
        public bool isConfigured { get; set; }
        public DeviceCommunicationPathInfo currentPath { get; set; }
        public string message { get; set; }
        public List<string> hints { get; set; } = new List<string>();
    }

    public sealed class GatewayBindTarget
    {
        public string Mode { get; set; }
        public string Value { get; set; }
        public ushort? Port { get; set; }
    }

    public static partial class CodesysOnlineHelper
    {
        public static GatewayBindTarget ResolveGatewayBindTarget(
            string ipAddress,
            int? port,
            string address,
            string targetDeviceName)
        {
            string ip = (ipAddress ?? string.Empty).Trim();
            string addr = (address ?? string.Empty).Trim();
            string dev = (targetDeviceName ?? string.Empty).Trim();

            int specifiedCount = 0;
            if (!string.IsNullOrEmpty(ip)) specifiedCount++;
            if (!string.IsNullOrEmpty(addr)) specifiedCount++;
            if (!string.IsNullOrEmpty(dev)) specifiedCount++;

            if (specifiedCount > 1)
            {
                throw new ArgumentException("Specify at most one of 'ip_address', 'address', or 'target_device_name'.");
            }

            if (port.HasValue)
            {
                if (port.Value < 1 || port.Value > 65535)
                {
                    throw new ArgumentException($"Parameter 'port' must be between 1 and 65535 (got {port.Value}).");
                }
                if (!string.IsNullOrEmpty(addr) || !string.IsNullOrEmpty(dev))
                {
                    throw new ArgumentException("Parameter 'port' is only supported with 'ip_address'.");
                }
            }

            if (!string.IsNullOrEmpty(addr))
            {
                return new GatewayBindTarget { Mode = "address", Value = addr, Port = null };
            }

            if (!string.IsNullOrEmpty(dev))
            {
                return new GatewayBindTarget { Mode = "device_name", Value = dev, Port = null };
            }

            return new GatewayBindTarget
            {
                Mode = "ip",
                Value = string.IsNullOrEmpty(ip) ? "127.0.0.1" : ip,
                Port = port.HasValue ? (ushort?)port.Value : null
            };
        }

        public static GatewayInfo SelectGatewayEntry(IList<GatewayInfo> gateways, string requestedGateway)
        {
            if (gateways == null || gateways.Count == 0) return null;

            if (!string.IsNullOrWhiteSpace(requestedGateway))
            {
                string req = requestedGateway.Trim();
                string reqGuidNorm = req.Trim('{', '}');

                foreach (var gw in gateways)
                {
                    if (gw == null) continue;
                    string gNorm = (gw.guid ?? string.Empty).Trim().Trim('{', '}');
                    if (!string.IsNullOrEmpty(gNorm) && string.Equals(gNorm, reqGuidNorm, StringComparison.OrdinalIgnoreCase))
                    {
                        return gw;
                    }
                }

                foreach (var gw in gateways)
                {
                    if (gw == null) continue;
                    if (string.Equals((gw.name ?? string.Empty).Trim(), req, StringComparison.OrdinalIgnoreCase))
                    {
                        return gw;
                    }
                }

                return null;
            }

            foreach (var gw in gateways)
            {
                if (gw != null && string.Equals((gw.name ?? string.Empty).Trim(), "Gateway-1", StringComparison.OrdinalIgnoreCase))
                {
                    return gw;
                }
            }

            return gateways[0];
        }

        public static bool IsCommunicationPathConfigured(DeviceCommunicationPathInfo path, IList<GatewayInfo> availableGateways = null)
        {
            if (path == null) return false;
            if (string.IsNullOrWhiteSpace(path.gatewayGuid)) return false;

            string normGuid = path.gatewayGuid.Trim().Trim('{', '}');
            if (Guid.TryParse(normGuid, out Guid parsed) && parsed == Guid.Empty)
            {
                return false;
            }

            if (availableGateways != null)
            {
                bool matchesKnownGateway = availableGateways.Any(gw =>
                    gw != null &&
                    !string.IsNullOrWhiteSpace(gw.guid) &&
                    string.Equals(gw.guid.Trim().Trim('{', '}'), normGuid, StringComparison.OrdinalIgnoreCase));
                if (!matchesKnownGateway)
                {
                    return false;
                }
            }

            return !string.IsNullOrWhiteSpace(path.deviceAddress)
                || !string.IsNullOrWhiteSpace(path.deviceName)
                || !string.IsNullOrWhiteSpace(path.scannedDeviceName)
                || !string.IsNullOrWhiteSpace(path.scannedIpAddressAndPort);
        }

        private static object GetGatewaysCollection()
        {
            if (CodesysContext.Online == null)
            {
                throw new InvalidOperationException("CODESYS Online engine is not available.");
            }

            var type = CodesysContext.Online.GetType();
            var prop = type.GetProperty("gateways", BindingFlags.Public | BindingFlags.Instance);
            if (prop != null)
            {
                return prop.GetValue(CodesysContext.Online, null);
            }

            var method = type.GetMethod("get_gateways", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
            if (method != null)
            {
                return method.Invoke(CodesysContext.Online, null);
            }

            throw new InvalidOperationException($"Online object '{type.FullName}' does not expose 'gateways' / 'get_gateways()'.");
        }

        private static List<ScannedDeviceInfo> ReadScannedDevices(object gwObj, bool scanNetwork)
        {
            var result = new List<ScannedDeviceInfo>();
            if (gwObj == null) return result;

            string methodName = scanNetwork ? "perform_network_scan" : "get_cached_network_scan_result";
            var method = gwObj.GetType().GetMethod(methodName, BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
            if (method == null) return result;

            IEnumerable items = null;
            try
            {
                items = method.Invoke(gwObj, null) as IEnumerable;
            }
            catch (Exception ex)
            {
                var inner = (ex is TargetInvocationException tie && tie.InnerException != null) ? tie.InnerException : ex;
                CodesysContext.LogToIde($"[Gateway] {methodName}() failed: {inner.Message}");
                return result;
            }

            if (items == null) return result;

            foreach (var item in items)
            {
                if (item == null) continue;
                var info = new ScannedDeviceInfo
                {
                    deviceName = GetMemberValue(item, "device_name")?.ToString(),
                    typeName = GetMemberValue(item, "type_name")?.ToString(),
                    vendorName = GetMemberValue(item, "vendor_name")?.ToString(),
                    address = GetMemberValue(item, "address")?.ToString(),
                    parentAddress = GetMemberValue(item, "parent_address")?.ToString(),
                    deviceId = GetMemberValue(item, "device_id")?.ToString(),
                    blockDriver = GetMemberValue(item, "block_driver")?.ToString()
                };

                var lockedObj = GetMemberValue(item, "locked_in_cache");
                if (lockedObj != null)
                {
                    try { info.lockedInCache = Convert.ToBoolean(lockedObj); } catch { }
                }

                result.Add(info);
            }

            return result;
        }

        private static List<GatewayInfo> ReadGatewaysInternal(
            object gatewaysObj,
            bool scanNetwork,
            string gatewayFilter,
            out List<object> rawGateways)
        {
            var list = new List<GatewayInfo>();
            rawGateways = new List<object>();

            if (!(gatewaysObj is IEnumerable gwEnum)) return list;

            string filterNorm = (gatewayFilter ?? string.Empty).Trim();
            string filterGuidNorm = filterNorm.Trim('{', '}');

            foreach (var gw in gwEnum)
            {
                if (gw == null) continue;

                string gwName = GetMemberValue(gw, "name")?.ToString();
                string gwGuid = GetMemberValue(gw, "guid")?.ToString();

                var info = new GatewayInfo
                {
                    name = gwName,
                    guid = gwGuid
                };

                var driver = GetMemberValue(gw, "gateway_driver");
                if (driver != null)
                {
                    info.driverName = GetMemberValue(driver, "name")?.ToString();
                    info.driverGuid = GetMemberValue(driver, "guid")?.ToString();
                }

                var configParams = GetMemberValue(gw, "config_params");
                if (configParams is IDictionary dict)
                {
                    foreach (DictionaryEntry entry in dict)
                    {
                        if (entry.Key == null) continue;
                        info.configParams[entry.Key.ToString()] = entry.Value?.ToString() ?? string.Empty;
                    }
                }

                bool matchesFilter = string.IsNullOrEmpty(filterNorm)
                    || string.Equals((gwName ?? string.Empty).Trim(), filterNorm, StringComparison.OrdinalIgnoreCase)
                    || string.Equals((gwGuid ?? string.Empty).Trim().Trim('{', '}'), filterGuidNorm, StringComparison.OrdinalIgnoreCase);

                bool shouldScan = scanNetwork && matchesFilter;
                info.scannedDevices = ReadScannedDevices(gw, shouldScan);

                rawGateways.Add(gw);
                list.Add(info);
            }

            return list;
        }

        private static object ResolveTargetDeviceObject(string deviceName, out string resolvedName)
        {
            resolvedName = null;
            object devObj = null;

            if (!string.IsNullOrWhiteSpace(deviceName))
            {
                string trimmed = deviceName.Trim();
                devObj = CodesysOperations.FindObjectByName(trimmed);
                if (devObj == null && string.Equals(trimmed, "Device", StringComparison.OrdinalIgnoreCase))
                {
                    devObj = CodesysOperations.FindRootDeviceObject();
                }
            }
            else
            {
                devObj = CodesysOperations.FindRootDeviceObject();
            }

            if (devObj == null)
            {
                return null;
            }

            var baseObj = (devObj as IExtendedObject<IScriptObject>)?.BaseObject ?? devObj as IScriptObject;
            if (baseObj != null)
            {
                try { resolvedName = baseObj.get_name(); } catch { }
            }
            if (string.IsNullOrWhiteSpace(resolvedName))
            {
                resolvedName = string.IsNullOrWhiteSpace(deviceName) ? "Device" : deviceName.Trim();
            }

            return devObj;
        }

        private static IScriptDeviceObject ExtractDeviceExtension(object devObj)
        {
            if (devObj == null) return null;
            return devObj as IScriptDeviceObject ?? CodesysOperations.GetExtension<IScriptDeviceObject>(devObj);
        }

        private static DeviceCommunicationPathInfo ReadDeviceCommunicationPathInternal(object devObj, IList<GatewayInfo> gateways)
        {
            var info = new DeviceCommunicationPathInfo();
            var devExt = ExtractDeviceExtension(devObj);
            if (devExt == null) return info;

            try
            {
                Guid gwGuid = devExt.get_gateway();
                info.gatewayGuid = gwGuid.ToString();
            }
            catch { }

            try
            {
                info.deviceAddress = devExt.get_address();
            }
            catch { }

            try
            {
                var getCommMethod = devExt.GetType().GetMethod(
                    "get_device_communication_settings",
                    BindingFlags.Public | BindingFlags.Instance,
                    null,
                    Type.EmptyTypes,
                    null);
                var comm = getCommMethod?.Invoke(devExt, null);
                if (comm != null)
                {
                    var commGuidObj = GetMemberValue(comm, "gateway_guid");
                    if (commGuidObj != null)
                    {
                        string commGuidStr = commGuidObj.ToString();
                        if (!string.IsNullOrWhiteSpace(commGuidStr) &&
                            (string.IsNullOrWhiteSpace(info.gatewayGuid) ||
                             (Guid.TryParse(info.gatewayGuid, out var g0) && g0 == Guid.Empty)))
                        {
                            info.gatewayGuid = commGuidStr;
                        }
                    }

                    var commAddr = GetMemberValue(comm, "device_address")?.ToString();
                    if (!string.IsNullOrWhiteSpace(commAddr))
                    {
                        info.deviceAddress = commAddr;
                    }

                    info.deviceName = GetMemberValue(comm, "device_name")?.ToString();
                    info.scannedDeviceName = GetMemberValue(comm, "scanned_device_name")?.ToString();
                    info.scannedIpAddressAndPort = GetMemberValue(comm, "scanned_ip_address_and_port")?.ToString();
                    info.scannedTargetName = GetMemberValue(comm, "scanned_target_name")?.ToString();
                    info.scannedTargetType = GetMemberValue(comm, "scanned_target_type")?.ToString();
                    info.scannedTargetId = GetMemberValue(comm, "scanned_target_id")?.ToString();
                    info.scannedTargetVersion = GetMemberValue(comm, "scanned_target_version")?.ToString();
                    info.scannedTargetVendor = GetMemberValue(comm, "scanned_target_vendor")?.ToString();

                    var encObj = GetMemberValue(comm, "is_communication_encrypted");
                    if (encObj != null)
                    {
                        try { info.isCommunicationEncrypted = Convert.ToBoolean(encObj); } catch { }
                    }

                    var secObj = GetMemberValue(comm, "secure_online_mode");
                    if (secObj != null)
                    {
                        try { info.secureOnlineMode = Convert.ToBoolean(secObj); } catch { }
                    }

                    var promptObj = GetMemberValue(comm, "prompt_at_login");
                    if (promptObj != null)
                    {
                        try { info.promptAtLogin = Convert.ToBoolean(promptObj); } catch { }
                    }

                    var monObj = GetMemberValue(comm, "monitoring_interval_msec");
                    if (monObj != null)
                    {
                        try { info.monitoringIntervalMs = Convert.ToInt32(monObj); } catch { }
                    }
                }
            }
            catch (Exception ex)
            {
                var inner = (ex is TargetInvocationException tie && tie.InnerException != null) ? tie.InnerException : ex;
                CodesysContext.LogToIde($"[Gateway] get_device_communication_settings() failed: {inner.Message}");
            }

            if (gateways != null && !string.IsNullOrWhiteSpace(info.gatewayGuid))
            {
                string norm = info.gatewayGuid.Trim().Trim('{', '}');
                foreach (var gw in gateways)
                {
                    if (gw == null) continue;
                    string gNorm = (gw.guid ?? string.Empty).Trim().Trim('{', '}');
                    if (!string.IsNullOrEmpty(gNorm) && string.Equals(gNorm, norm, StringComparison.OrdinalIgnoreCase))
                    {
                        info.gatewayName = gw.name;
                        break;
                    }
                }
            }

            return info;
        }

        private static object EnsureLocalGatewayInternal(object gatewaysObj, string preferredName)
        {
            if (gatewaysObj == null)
            {
                throw new InvalidOperationException("CODESYS gateways collection is null.");
            }

            string gwName = string.IsNullOrWhiteSpace(preferredName) ? "Gateway-1" : preferredName.Trim();
            var parameters = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase)
            {
                { "ipaddress", "localhost" },
                { "port", 1217 }
            };

            MethodInfo addMethod = null;
            foreach (var m in gatewaysObj.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
            {
                if (!string.Equals(m.Name, "add_new_gateway", StringComparison.Ordinal)) continue;
                var ps = m.GetParameters();
                if (ps.Length == 4 && ps[0].ParameterType == typeof(string))
                {
                    addMethod = m;
                    break;
                }
            }

            if (addMethod == null)
            {
                throw new InvalidOperationException($"Method 'add_new_gateway(string, IDictionary<string, object>, IScriptGatewayDriver, Guid?)' not found on '{gatewaysObj.GetType().FullName}'.");
            }

            try
            {
                return addMethod.Invoke(gatewaysObj, new object[] { gwName, parameters, null, null });
            }
            catch (TargetInvocationException tie) when (tie.InnerException != null)
            {
                throw tie.InnerException;
            }
        }

        private static MethodInfo FindExactGatewaySetMethod(Type targetType, string methodName, Type[] argTypes)
        {
            return targetType.GetMethod(
                methodName,
                BindingFlags.Public | BindingFlags.Instance,
                null,
                argTypes,
                null);
        }

        private static void InvokeSetGatewayInternal(
            object devExt,
            object rawGateway,
            Guid gwGuid,
            string gwName,
            GatewayBindTarget target)
        {
            if (devExt == null) throw new ArgumentNullException(nameof(devExt));
            if (target == null) throw new ArgumentNullException(nameof(target));

            Type t = devExt.GetType();
            MethodInfo method = null;
            object[] args = null;

            string methodName = target.Mode == "address"
                ? "set_gateway_and_address"
                : target.Mode == "device_name"
                    ? "set_gateway_and_device_name"
                    : "set_gateway_and_ip_address";

            bool hasPort = target.Mode == "ip" && target.Port.HasValue;

            // 1. Prefer Guid overload (avoids interface assembly mismatch)
            if (gwGuid != Guid.Empty)
            {
                if (hasPort)
                {
                    method = FindExactGatewaySetMethod(t, methodName, new[] { typeof(Guid), typeof(string), typeof(ushort) });
                    if (method != null) args = new object[] { gwGuid, target.Value, target.Port.Value };
                }
                else
                {
                    method = FindExactGatewaySetMethod(t, methodName, new[] { typeof(Guid), typeof(string) });
                    if (method != null) args = new object[] { gwGuid, target.Value };
                }
            }

            // 2. Fallback to IScriptGateway overload
            if (method == null && rawGateway != null)
            {
                foreach (var candidate in t.GetMethods(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (!string.Equals(candidate.Name, methodName, StringComparison.Ordinal)) continue;
                    var ps = candidate.GetParameters();
                    if (hasPort)
                    {
                        if (ps.Length == 3 && ps[1].ParameterType == typeof(string) && ps[2].ParameterType == typeof(ushort) && ps[0].ParameterType.IsInstanceOfType(rawGateway))
                        {
                            method = candidate;
                            args = new object[] { rawGateway, target.Value, target.Port.Value };
                            break;
                        }
                    }
                    else
                    {
                        if (ps.Length == 2 && ps[1].ParameterType == typeof(string) && ps[0].ParameterType.IsInstanceOfType(rawGateway))
                        {
                            method = candidate;
                            args = new object[] { rawGateway, target.Value };
                            break;
                        }
                    }
                }
            }

            // 3. Fallback to String gateway-name overload
            if (method == null && !string.IsNullOrWhiteSpace(gwName))
            {
                if (hasPort)
                {
                    method = FindExactGatewaySetMethod(t, methodName, new[] { typeof(string), typeof(string), typeof(ushort) });
                    if (method != null) args = new object[] { gwName, target.Value, target.Port.Value };
                }
                else
                {
                    method = FindExactGatewaySetMethod(t, methodName, new[] { typeof(string), typeof(string) });
                    if (method != null) args = new object[] { gwName, target.Value };
                }
            }

            if (method == null)
            {
                throw new InvalidOperationException($"Could not locate matching overload '{methodName}' on '{t.FullName}'.");
            }

            try
            {
                method.Invoke(devExt, args);
            }
            catch (TargetInvocationException tie) when (tie.InnerException != null)
            {
                throw tie.InnerException;
            }
        }

        private static void ClearDisconnectedOnlineAppCache()
        {
            if (_cachedOnlineApp == null) return;
            try
            {
                var isLoggedVal = GetMemberValue(_cachedOnlineApp, "is_logged_in");
                bool loggedIn = isLoggedVal != null && Convert.ToBoolean(isLoggedVal);
                if (!loggedIn)
                {
                    try { (_cachedOnlineApp as IDisposable)?.Dispose(); } catch { }
                    _cachedOnlineApp = null;
                    ResetOnlineMethodCache();
                }
            }
            catch
            {
                _cachedOnlineApp = null;
                ResetOnlineMethodCache();
            }
        }

        public static GetDeviceGatewayResult GetDeviceGateway(
            string deviceName = null,
            bool scanNetwork = false,
            string gatewayFilter = null)
        {
            return CodesysContext.RunOnPrimaryThread(() =>
            {
                var gatewaysObj = GetGatewaysCollection();
                var gateways = ReadGatewaysInternal(gatewaysObj, scanNetwork, gatewayFilter, out _);

                var devObj = ResolveTargetDeviceObject(deviceName, out string resolvedName);
                DeviceCommunicationPathInfo currentPath = null;
                bool isConfigured = false;
                if (devObj != null)
                {
                    currentPath = ReadDeviceCommunicationPathInternal(devObj, gateways);
                    isConfigured = IsCommunicationPathConfigured(currentPath, gateways);
                }

                var hints = new List<string>();
                if (devObj == null)
                {
                    hints.Add("No active project device node found. Open or create a project first.");
                }
                else if (!isConfigured)
                {
                    hints.Add("Call set_device_gateway(ip_address=\"127.0.0.1\") to bind the local SoftPLC gateway.");
                }
                else if (!scanNetwork)
                {
                    hints.Add("Pass scan_network=true to perform a live network scan (~10s).");
                }

                string msg = devObj == null
                    ? $"Found {gateways.Count} gateway(s); target device was not found."
                    : isConfigured
                        ? $"Device '{resolvedName}' is configured on gateway '{currentPath.gatewayName ?? currentPath.gatewayGuid}' (address='{currentPath.deviceAddress}', device='{currentPath.deviceName}')."
                        : $"Device '{resolvedName}' does not have an active gateway/communication path configured ({gateways.Count} gateway(s) available).";

                return new GetDeviceGatewayResult
                {
                    success = true,
                    deviceName = resolvedName,
                    isConfigured = isConfigured,
                    scanPerformed = scanNetwork,
                    currentPath = currentPath,
                    gateways = gateways,
                    message = msg,
                    hints = McpFeedbackHelper.TrimHints(hints).ToList()
                };
            }, scanNetwork ? 60000 : 30000);
        }

        public static SetDeviceGatewayResult SetDeviceGateway(
            string deviceName = null,
            string gateway = null,
            string ipAddress = null,
            int? port = null,
            string address = null,
            string targetDeviceName = null,
            bool createGatewayIfMissing = true,
            bool save = false)
        {
            var target = ResolveGatewayBindTarget(ipAddress, port, address, targetDeviceName);

            return CodesysContext.RunOnPrimaryThread(() =>
            {
                if (CodesysContext.PrimaryProject == null)
                {
                    throw new InvalidOperationException("No active CODESYS project is currently open.");
                }

                var devObj = ResolveTargetDeviceObject(deviceName, out string resolvedName);
                if (devObj == null)
                {
                    throw new InvalidOperationException(
                        string.IsNullOrWhiteSpace(deviceName)
                            ? "Root PLC device node not found in the active project."
                            : $"Device '{deviceName}' not found in the active project.");
                }

                var devExt = ExtractDeviceExtension(devObj);
                if (devExt == null)
                {
                    throw new InvalidOperationException($"Device '{resolvedName}' does not expose IScriptDeviceObject.");
                }

                var gatewaysObj = GetGatewaysCollection();
                var gateways = ReadGatewaysInternal(gatewaysObj, false, null, out var rawGateways);
                bool gatewayCreated = false;

                if (gateways.Count == 0 && createGatewayIfMissing)
                {
                    string createName = string.IsNullOrWhiteSpace(gateway) ? "Gateway-1" : gateway.Trim();
                    EnsureLocalGatewayInternal(gatewaysObj, createName);
                    gatewayCreated = true;
                    gateways = ReadGatewaysInternal(gatewaysObj, false, null, out rawGateways);
                }

                var selected = SelectGatewayEntry(gateways, gateway);
                if (selected == null)
                {
                    if (!string.IsNullOrWhiteSpace(gateway))
                    {
                        string available = string.Join(", ", gateways.Select(g => $"'{g.name}' ({g.guid})"));
                        throw new InvalidOperationException($"Gateway '{gateway}' not found. Available: [{available}].");
                    }
                    throw new InvalidOperationException("No CODESYS gateway is configured. Pass create_gateway_if_missing=true or add a gateway in CODESYS.");
                }

                int selectedIdx = gateways.IndexOf(selected);
                object rawSelected = (selectedIdx >= 0 && selectedIdx < rawGateways.Count) ? rawGateways[selectedIdx] : null;
                Guid gwGuid = Guid.Empty;
                if (!string.IsNullOrWhiteSpace(selected.guid))
                {
                    Guid.TryParse(selected.guid.Trim().Trim('{', '}'), out gwGuid);
                }

                InvokeSetGatewayInternal(devExt, rawSelected, gwGuid, selected.name, target);
                ClearDisconnectedOnlineAppCache();

                if (save)
                {
                    CodesysContext.PrimaryProject.save();
                }

                var currentPath = ReadDeviceCommunicationPathInternal(devObj, gateways);
                bool isConfigured = IsCommunicationPathConfigured(currentPath, gateways);

                string targetDesc = target.Port.HasValue ? $"{target.Value}:{target.Port.Value}" : target.Value;
                string msg = $"Bound device '{resolvedName}' to gateway '{selected.name}' ({target.Mode}='{targetDesc}')" +
                             (gatewayCreated ? " [created local gateway]" : string.Empty) +
                             (save ? " [saved]." : ".");

                var hints = new List<string>();
                if (!isConfigured)
                {
                    hints.Add("CODESYS did not report an active communication path after binding. Verify the SoftPLC is running and try get_device_gateway(scan_network=true).");
                }
                else
                {
                    hints.Add("Call plc_login(mode=\"download\", ensure_running=true) to connect.");
                }

                return new SetDeviceGatewayResult
                {
                    success = true,
                    deviceName = resolvedName,
                    gatewayName = selected.name,
                    gatewayGuid = selected.guid,
                    gatewayCreated = gatewayCreated,
                    mode = target.Mode,
                    target = target.Value,
                    port = target.Port.HasValue ? (int?)target.Port.Value : null,
                    saved = save,
                    isConfigured = isConfigured,
                    currentPath = currentPath,
                    message = msg,
                    hints = McpFeedbackHelper.TrimHints(hints).ToList()
                };
            }, 60000);
        }

        internal static bool TryConfigureLocalGatewayOnDevice(
            object devObj,
            out string gwName,
            out string gwAddress,
            out string warning)
        {
            gwName = null;
            gwAddress = null;
            warning = null;

            try
            {
                if (devObj == null)
                {
                    warning = "Root device object is null.";
                    return false;
                }

                var devExt = ExtractDeviceExtension(devObj);
                if (devExt == null)
                {
                    warning = "Root device object does not expose IScriptDeviceObject.";
                    return false;
                }

                var gatewaysObj = GetGatewaysCollection();
                var gateways = ReadGatewaysInternal(gatewaysObj, false, null, out var rawGateways);
                if (gateways.Count == 0)
                {
                    EnsureLocalGatewayInternal(gatewaysObj, "Gateway-1");
                    gateways = ReadGatewaysInternal(gatewaysObj, false, null, out rawGateways);
                }

                var selected = SelectGatewayEntry(gateways, null);
                if (selected == null)
                {
                    warning = "No CODESYS gateway available to bind.";
                    return false;
                }

                int selectedIdx = gateways.IndexOf(selected);
                object rawSelected = (selectedIdx >= 0 && selectedIdx < rawGateways.Count) ? rawGateways[selectedIdx] : null;
                Guid gwGuid = Guid.Empty;
                if (!string.IsNullOrWhiteSpace(selected.guid))
                {
                    Guid.TryParse(selected.guid.Trim().Trim('{', '}'), out gwGuid);
                }

                var target = new GatewayBindTarget { Mode = "ip", Value = "127.0.0.1", Port = null };
                InvokeSetGatewayInternal(devExt, rawSelected, gwGuid, selected.name, target);

                var currentPath = ReadDeviceCommunicationPathInternal(devObj, gateways);
                gwName = currentPath.gatewayName ?? selected.name;
                gwAddress = currentPath.deviceAddress;
                return IsCommunicationPathConfigured(currentPath, gateways);
            }
            catch (Exception ex)
            {
                var inner = (ex is TargetInvocationException tie && tie.InnerException != null) ? tie.InnerException : ex;
                warning = inner.Message;
                return false;
            }
        }
    }
}
