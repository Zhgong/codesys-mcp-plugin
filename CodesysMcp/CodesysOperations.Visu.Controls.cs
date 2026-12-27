using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using _3S.CoDeSys.ScriptEngine;
using _3S.CoDeSys.ScriptEngine.BasicFunctionality;


namespace CodesysMcp
{
    public static partial class CodesysOperations
    {
        public static NativeVisuControlMapping ResolveNativeVisuControl(string type)
        {
            string norm = (type ?? "label").Trim().ToLowerInvariant();
            switch (norm)
            {
                case "button":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "button",
                        EnumName = "Button",
                        RepositoryTypeName = "VisuFbElemButton",
                        FallbackEnumName = "Button",
                        DefaultAction = string.Empty
                    };
                case "toggle_button":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "toggle_button",
                        EnumName = "Button",
                        RepositoryTypeName = "VisuFbElemButton",
                        FallbackEnumName = "Button",
                        DefaultAction = "toggle"
                    };
                case "label":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "label",
                        EnumName = null,
                        RepositoryTypeName = "VisuFbLabel",
                        FallbackEnumName = "Rectangle"
                    };
                case "textfield":
                case "text_field":
                case "display":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = norm,
                        EnumName = null,
                        RepositoryTypeName = "VisuFbElemTextfield",
                        FallbackEnumName = "Rectangle"
                    };
                case "lamp":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "lamp",
                        EnumName = "Lamp",
                        RepositoryTypeName = "VisuFbElemLamp",
                        FallbackEnumName = "Ellipse",
                        UsesValueVariable = true
                    };
                case "push_switch":
                case "switch":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = norm,
                        EnumName = "PushSwitch",
                        RepositoryTypeName = "VisuFbElemPushSwitch",
                        FallbackEnumName = "Button",
                        UsesValueVariable = true
                    };
                case "push_switch_led":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "push_switch_led",
                        EnumName = "PushSwitchLed",
                        RepositoryTypeName = "VisuFbElemPushSwitchLed",
                        FallbackEnumName = "Button",
                        UsesValueVariable = true
                    };
                case "rocker_switch":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "rocker_switch",
                        EnumName = "RockerSwitch",
                        RepositoryTypeName = "VisuFbElemRockerSwitch",
                        FallbackEnumName = "Button",
                        UsesValueVariable = true
                    };
                case "power_switch":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "power_switch",
                        EnumName = "PowerSwitch",
                        RepositoryTypeName = "VisuFbElemPowerSwitch",
                        FallbackEnumName = "Button",
                        UsesValueVariable = true
                    };
                case "rotary_switch":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "rotary_switch",
                        EnumName = "RotarySwitch",
                        RepositoryTypeName = "VisuFbElemRotarySwitch",
                        FallbackEnumName = "Button",
                        UsesValueVariable = true
                    };
                case "dip_switch":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "dip_switch",
                        EnumName = "DipSwitch",
                        RepositoryTypeName = "VisuFbElemDipSwitch",
                        FallbackEnumName = "Button",
                        UsesValueVariable = true
                    };
                case "rectangle":
                case "rect":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "rectangle",
                        EnumName = "Rectangle",
                        RepositoryTypeName = "VisuFbElemSimple",
                        FallbackEnumName = "Rectangle"
                    };
                case "rounded_rectangle":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "rounded_rectangle",
                        EnumName = "RoundedRectangle",
                        RepositoryTypeName = "VisuFbElemSimple",
                        FallbackEnumName = "RoundedRectangle"
                    };
                case "ellipse":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "ellipse",
                        EnumName = "Ellipse",
                        RepositoryTypeName = "VisuFbElemSimple",
                        FallbackEnumName = "Ellipse"
                    };
                case "line":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "line",
                        EnumName = "Line",
                        RepositoryTypeName = "VisuFbElemLine",
                        FallbackEnumName = "Line"
                    };
                case "polygon":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "polygon",
                        EnumName = "Polygon",
                        RepositoryTypeName = "VisuFbElemPolygon",
                        FallbackEnumName = "Polygon"
                    };
                case "polyline":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "polyline",
                        EnumName = "Polyline",
                        RepositoryTypeName = "VisuFbElemPolygon",
                        FallbackEnumName = "Polyline"
                    };
                case "bezier_curve":
                case "bezier":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "bezier_curve",
                        EnumName = "BezierCurve",
                        RepositoryTypeName = "VisuFbElemPolygon",
                        FallbackEnumName = "BezierCurve"
                    };
                case "bar_display":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "bar_display",
                        EnumName = null,
                        RepositoryTypeName = "VisuFbElemBarDisplay",
                        FallbackEnumName = "Rectangle",
                        UsesValueVariable = true
                    };
                case "progress_bar":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "progress_bar",
                        EnumName = null,
                        RepositoryTypeName = "VisuFbProgressBar",
                        FallbackEnumName = "Rectangle",
                        UsesValueVariable = true
                    };
                case "checkbox":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "checkbox",
                        EnumName = null,
                        RepositoryTypeName = "VisuFbCheckbox",
                        FallbackEnumName = "Button",
                        UsesValueVariable = true
                    };
                case "slider":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "slider",
                        EnumName = null,
                        RepositoryTypeName = "VisuFbElemSlider",
                        FallbackEnumName = "Rectangle",
                        UsesValueVariable = true
                    };
                case "meter":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "meter",
                        EnumName = null,
                        RepositoryTypeName = "VisuFbElemMeter",
                        FallbackEnumName = "Rectangle",
                        UsesValueVariable = true
                    };
                case "meter_90":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "meter_90",
                        EnumName = null,
                        RepositoryTypeName = "VisuFbElemMeter90",
                        FallbackEnumName = "Rectangle",
                        UsesValueVariable = true
                    };
                case "meter_180":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "meter_180",
                        EnumName = null,
                        RepositoryTypeName = "VisuFbElemMeter180",
                        FallbackEnumName = "Rectangle",
                        UsesValueVariable = true
                    };
                case "meter_360":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "meter_360",
                        EnumName = null,
                        RepositoryTypeName = "VisuFbElemMeter360",
                        FallbackEnumName = "Rectangle",
                        UsesValueVariable = true
                    };
                case "potentiometer":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "potentiometer",
                        EnumName = null,
                        RepositoryTypeName = "VisuFbElemPotentiometer",
                        FallbackEnumName = "Rectangle",
                        UsesValueVariable = true
                    };
                case "potentiometer_360":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "potentiometer_360",
                        EnumName = null,
                        RepositoryTypeName = "VisuFbElemPotentiometer360",
                        FallbackEnumName = "Rectangle",
                        UsesValueVariable = true
                    };
                case "spin_control":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "spin_control",
                        EnumName = null,
                        RepositoryTypeName = "VisuFbElemSpinControl",
                        FallbackEnumName = "Rectangle",
                        UsesValueVariable = true
                    };
                case "combo_box":
                case "combo_box_integer":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = norm,
                        EnumName = null,
                        RepositoryTypeName = "VisuFbComboBoxInteger",
                        FallbackEnumName = "Rectangle",
                        UsesValueVariable = true
                    };
                case "combo_box_array":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "combo_box_array",
                        EnumName = null,
                        RepositoryTypeName = "VisuFbComboBoxArray",
                        FallbackEnumName = "Rectangle",
                        UsesValueVariable = true
                    };
                case "radio_button":
                case "radio_buttons":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = norm,
                        EnumName = null,
                        RepositoryTypeName = "VisuFbRadioButton",
                        FallbackEnumName = "Rectangle",
                        UsesValueVariable = true
                    };
                case "frame":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "frame",
                        EnumName = "Frame",
                        RepositoryTypeName = "VisuFbFrame",
                        FallbackEnumName = "Frame"
                    };
                case "table":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "table",
                        EnumName = null,
                        RepositoryTypeName = "VisuFbElemTable",
                        FallbackEnumName = "Rectangle"
                    };
                case "xy_chart":
                case "xychart":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "xy_chart",
                        EnumName = null,
                        RepositoryTypeName = "VisuFbElemXYChart",
                        FallbackEnumName = "Rectangle"
                    };
                case "histogram":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "histogram",
                        EnumName = null,
                        RepositoryTypeName = "VisuFbHistogram",
                        FallbackEnumName = "Rectangle"
                    };
                case "trend":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "trend",
                        EnumName = null,
                        RepositoryTypeName = "VisuFbElemTrend",
                        FallbackEnumName = "Rectangle"
                    };
                case "runtime_trace":
                case "runtimetrace":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "runtime_trace",
                        EnumName = null,
                        RepositoryTypeName = "VisuFbElemRuntimeTrace",
                        FallbackEnumName = "Rectangle"
                    };
                case "alarm_banner":
                case "alarmbanner":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "alarm_banner",
                        EnumName = null,
                        RepositoryTypeName = "VisuFbElemAlarmBanner",
                        FallbackEnumName = "Rectangle"
                    };
                case "alarm_table":
                case "alarmtable":
                    return new NativeVisuControlMapping
                    {
                        NormalizedType = "alarm_table",
                        EnumName = null,
                        RepositoryTypeName = "VisuFbElemAlarmTable",
                        FallbackEnumName = "Rectangle"
                    };
                default:
                    {
                        string rawType = (type ?? "label").Trim();
                        if (rawType.StartsWith("VisuFb", StringComparison.OrdinalIgnoreCase))
                        {
                            return new NativeVisuControlMapping
                            {
                                NormalizedType = rawType,
                                EnumName = null,
                                RepositoryTypeName = rawType,
                                FallbackEnumName = "Rectangle"
                            };
                        }
                        return new NativeVisuControlMapping
                        {
                            NormalizedType = norm,
                            EnumName = "Rectangle",
                            RepositoryTypeName = "VisuFbElemSimple",
                            FallbackEnumName = "Rectangle"
                        };
                    }
            }
        }

        private static object GetReadOnlyRawElement(object elem)
        {
            if (elem == null) return null;
            try
            {
                var roProp = elem.GetType().GetProperty("ReadOnlyElement",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (roProp != null)
                {
                    var val = roProp.GetValue(elem, null);
                    if (val != null) return val;
                }
                var roField = elem.GetType().GetField("_readOnlyElem",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (roField != null) return roField.GetValue(elem);
            }
            catch { }
            return null;
        }

        private static bool IsNonRectangularElement(object elem)
        {
            var raw = GetReadOnlyRawElement(elem);
            if (raw == null) return false;
            try
            {
                var rectTypeProp = raw.GetType().GetProperty("RectangleType");
                if (rectTypeProp != null)
                {
                    return !Convert.ToBoolean(rectTypeProp.GetValue(raw, null));
                }
            }
            catch { }
            return false;
        }

        private static object FindModifyableRawElement(object visuExt, int elemId)
        {
            if (visuExt == null) return null;
            var getMod = visuExt.GetType().GetMethod("GetModifyable",
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var modWrapper = getMod?.Invoke(visuExt, null);
            var modObj = modWrapper?.GetType().GetProperty("Object")?.GetValue(modWrapper, null);
            var rawElemList = modObj?.GetType().GetProperty("VisualElemList")?.GetValue(modObj, null) as System.Collections.IEnumerable;
            if (rawElemList == null) return null;

            foreach (var raw in rawElemList)
            {
                if (raw == null) continue;
                var idProp = raw.GetType().GetProperty("Id") ?? raw.GetType().GetProperty("ElementId");
                if (idProp != null && Convert.ToInt32(idProp.GetValue(raw, null)) == elemId)
                {
                    return raw;
                }
            }
            return null;
        }

        private static bool TryGetSurroundingRect(object rawElem, out System.Drawing.Rectangle rect)
        {
            rect = System.Drawing.Rectangle.Empty;
            if (rawElem == null) return false;
            try
            {
                var m = rawElem.GetType().GetMethod("GetSurroundingRect",
                    new[] { typeof(System.Drawing.Rectangle).MakeByRefType() });
                if (m == null) return false;
                object[] invokeArgs = new object[] { rect };
                m.Invoke(rawElem, invokeArgs);
                if (invokeArgs[0] is System.Drawing.Rectangle r)
                {
                    rect = r;
                    return true;
                }
            }
            catch { }
            return false;
        }

        private static bool TryApplyVertexGeometry(
            object visuExt,
            object elem,
            IList<int[]> points,
            int? x,
            int? y,
            int? width,
            int? height,
            bool isUpdate,
            List<string> warnings,
            string label)
        {
            if (visuExt == null || elem == null) return false;
            try
            {
                var getId = elem.GetType().GetMethod("get_id", Type.EmptyTypes);
                int elemId = getId != null ? Convert.ToInt32(getId.Invoke(elem, null)) : -1;
                var rawElem = FindModifyableRawElement(visuExt, elemId);
                if (rawElem == null)
                {
                    warnings?.Add($"{label}: modifyable raw element id={elemId} not found for vertex geometry.");
                    return false;
                }

                var parsedPts = ParseVisuPoints(points);
                if (parsedPts != null && parsedPts.Length >= 2)
                {
                    var anyInstance = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                    var innerField = rawElem.GetType().GetField("_veVisualElem", anyInstance);
                    var inner = innerField != null ? innerField.GetValue(rawElem) : null;
                    if (inner != null)
                    {
                        var it = inner.GetType();
                        var modifyPt = it.GetMethod("ModifyPoint", anyInstance, null, new[] { typeof(int), typeof(System.Drawing.Point) }, null);
                        var countProp = it.GetProperty("PointCount", anyInstance);
                        if (modifyPt != null && countProp != null)
                        {
                            int curCount = Convert.ToInt32(countProp.GetValue(inner, null));
                            int common = Math.Min(curCount, parsedPts.Length);
                            for (int i = 0; i < common; i++)
                                modifyPt.Invoke(inner, new object[] { i, parsedPts[i] });

                            if (parsedPts.Length > curCount)
                            {
                                var addPt = it.GetMethod("AddPoint", anyInstance, null, new[] { typeof(System.Drawing.Point) }, null);
                                if (addPt != null)
                                {
                                    for (int i = curCount; i < parsedPts.Length; i++)
                                        addPt.Invoke(inner, new object[] { parsedPts[i] });
                                }
                            }
                            else if (parsedPts.Length < curCount)
                            {
                                var removePt = it.GetMethod("RemovePoint", anyInstance, null, new[] { typeof(int) }, null);
                                if (removePt != null)
                                {
                                    for (int i = curCount - 1; i >= parsedPts.Length; i--)
                                        removePt.Invoke(inner, new object[] { i });
                                }
                            }

                            var updateCenter = it.GetMethod("UpdateRectCenter", anyInstance, null, Type.EmptyTypes, null);
                            if (updateCenter != null) updateCenter.Invoke(inner, null);
                            return true;
                        }
                    }

                    var setRectFallback = rawElem.GetType().GetMethod("SetRect", new[] { typeof(int), typeof(int), typeof(int), typeof(int) });
                    if (setRectFallback != null)
                    {
                        int minX = parsedPts.Min(p => p.X);
                        int minY = parsedPts.Min(p => p.Y);
                        int maxX = parsedPts.Max(p => p.X);
                        int maxY = parsedPts.Max(p => p.Y);
                        setRectFallback.Invoke(rawElem, new object[] { minX, minY, Math.Max(1, maxX - minX), Math.Max(1, maxY - minY) });
                        return true;
                    }

                    warnings?.Add($"{label}: Points property not writable on {rawElem.GetType().Name}.");
                    return false;
                }

                if (x.HasValue || y.HasValue || width.HasValue || height.HasValue)
                {
                    System.Drawing.Rectangle curRect;
                    TryGetSurroundingRect(rawElem, out curRect);

                    if (isUpdate && !width.HasValue && !height.HasValue)
                    {
                        int dx = (x ?? curRect.X) - curRect.X;
                        int dy = (y ?? curRect.Y) - curRect.Y;
                        var offsetMethod = rawElem.GetType().GetMethod("Offset", new[] { typeof(int), typeof(int) });
                        if (offsetMethod != null)
                        {
                            offsetMethod.Invoke(rawElem, new object[] { dx, dy });
                            return true;
                        }
                    }

                    int left = x ?? curRect.X;
                    int top = y ?? curRect.Y;
                    int w = width.HasValue && width.Value > 0 ? width.Value : Math.Max(1, curRect.Width);
                    int h = height.HasValue && height.Value > 0 ? height.Value : Math.Max(1, curRect.Height);
                    var setRectMethod = rawElem.GetType().GetMethod("SetRect", new[] { typeof(int), typeof(int), typeof(int), typeof(int) });
                    if (setRectMethod != null)
                    {
                        setRectMethod.Invoke(rawElem, new object[] { left, top, w, h });
                        return true;
                    }
                }
            }
            catch (Exception ex)
            {
                warnings?.Add($"{label}: vertex geometry update failed: {(ex.InnerException ?? ex).Message}");
            }
            return false;
        }

        public static Dictionary<string, string> ResolveFrameReferenceParamsForTarget(
            string refName,
            IDictionary<string, Dictionary<string, string>> frameRefParams,
            HashSet<string> matchedKeys = null)
        {
            if (string.IsNullOrWhiteSpace(refName) || frameRefParams == null || frameRefParams.Count == 0)
                return null;

            string trimmed = refName.Trim();
            foreach (var kv in frameRefParams)
            {
                if (string.IsNullOrWhiteSpace(kv.Key)) continue;
                if (string.Equals(kv.Key.Trim(), trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    matchedKeys?.Add(kv.Key);
                    return kv.Value;
                }
            }

            int dotIdx = trimmed.LastIndexOf('.');
            if (dotIdx >= 0 && dotIdx + 1 < trimmed.Length)
            {
                string shortName = trimmed.Substring(dotIdx + 1);
                foreach (var kv in frameRefParams)
                {
                    if (string.IsNullOrWhiteSpace(kv.Key)) continue;
                    if (string.Equals(kv.Key.Trim(), shortName, StringComparison.OrdinalIgnoreCase))
                    {
                        matchedKeys?.Add(kv.Key);
                        return kv.Value;
                    }
                }
            }

            return null;
        }

        private static bool TrySetFrameReferences(
            object visuExt,
            object elem,
            IList<string> frameRefs,
            IDictionary<string, Dictionary<string, string>> frameRefParams,
            List<string> warnings,
            string label)
        {
            if (visuExt == null || elem == null || frameRefs == null || frameRefs.Count == 0) return false;
            try
            {
                var createRef = visuExt.GetType().GetMethod("create_frame_reference", new[] { typeof(string) });
                var setRefs = elem.GetType().GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)
                    .FirstOrDefault(m => m.Name == "set_frame_references" && m.GetParameters().Length == 1);
                if (createRef == null || setRefs == null)
                {
                    warnings?.Add($"{label}: frame reference API not available.");
                    return false;
                }

                var refIfaceType = createRef.ReturnType;
                var listType = typeof(List<>).MakeGenericType(refIfaceType);
                var typedList = Activator.CreateInstance(listType);
                var addMethod = listType.GetMethod("Add");
                var matchedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                int added = 0;
                foreach (var r in frameRefs)
                {
                    if (string.IsNullOrWhiteSpace(r)) continue;
                    string trimmedRef = r.Trim();
                    var frObj = createRef.Invoke(visuExt, new object[] { trimmedRef });
                    if (frObj != null)
                    {
                        var boundParams = ResolveFrameReferenceParamsForTarget(trimmedRef, frameRefParams, matchedKeys);
                        if (boundParams != null && boundParams.Count > 0)
                        {
                            var setParam = frObj.GetType().GetMethod("set_parameter", new[] { typeof(string), typeof(string) });
                            if (setParam == null)
                            {
                                warnings?.Add($"{label}: IScriptVisualFrameReference.set_parameter(string, string) not found for '{trimmedRef}'.");
                            }
                            else
                            {
                                foreach (var kv in boundParams)
                                {
                                    if (string.IsNullOrWhiteSpace(kv.Key)) continue;
                                    try
                                    {
                                        setParam.Invoke(frObj, new object[] { kv.Key.Trim(), kv.Value ?? string.Empty });
                                    }
                                    catch (Exception pex)
                                    {
                                        warnings?.Add($"{label}: set_parameter('{kv.Key.Trim()}') on frame '{trimmedRef}' failed: {(pex.InnerException ?? pex).Message}");
                                    }
                                }
                            }
                        }
                        addMethod.Invoke(typedList, new[] { frObj });
                        added++;
                    }
                }

                if (frameRefParams != null)
                {
                    foreach (var key in frameRefParams.Keys)
                    {
                        if (!string.IsNullOrWhiteSpace(key) && !matchedKeys.Contains(key))
                        {
                            warnings?.Add($"{label}: frame_reference_parameters key '{key}' did not match any entry in frame_references.");
                        }
                    }
                }

                if (added == 0) return false;

                setRefs.Invoke(elem, new[] { typedList });
                return true;
            }
            catch (Exception ex)
            {
                warnings?.Add($"{label}: set_frame_references failed: {(ex.InnerException ?? ex).Message}");
                return false;
            }
        }

        private static void ApplyVisuInputAction(
            object elem,
            string effectiveAction,
            string variable,
            string stCode,
            string targetVisu,
            string dialogResult,
            bool? dialogModal,
            bool? dialogCentered,
            object actionFactory,
            Type eventEnumType,
            List<string> warnings,
            string label)
        {
            if (elem == null || actionFactory == null || eventEnumType == null || string.IsNullOrEmpty(effectiveAction) || effectiveAction == "none")
                return;

            if (effectiveAction == "toggle" && !string.IsNullOrWhiteSpace(variable))
            {
                string st = $"{variable} := NOT {variable};";
                var stMethod = actionFactory.GetType().GetMethod("create_execute_st_code", new[] { typeof(string) });
                var actObj = stMethod?.Invoke(actionFactory, new object[] { st });
                TryAddInputAction(elem, actObj, eventEnumType, "OnMouseClick", warnings, label);
            }
            else if (effectiveAction == "tap" && !string.IsNullOrWhiteSpace(variable))
            {
                var stMethod = actionFactory.GetType().GetMethod("create_execute_st_code", new[] { typeof(string) });
                var downAct = stMethod?.Invoke(actionFactory, new object[] { $"{variable} := TRUE;" });
                var upAct = stMethod?.Invoke(actionFactory, new object[] { $"{variable} := FALSE;" });
                TryAddInputAction(elem, downAct, eventEnumType, "OnMouseDown", warnings, label);
                TryAddInputAction(elem, upAct, eventEnumType, "OnMouseUp", warnings, label);
            }
            else if (effectiveAction == "st_code" && !string.IsNullOrWhiteSpace(stCode))
            {
                var stMethod = actionFactory.GetType().GetMethod("create_execute_st_code", new[] { typeof(string) });
                var actObj = stMethod?.Invoke(actionFactory, new object[] { stCode });
                TryAddInputAction(elem, actObj, eventEnumType, "OnMouseClick", warnings, label);
            }
            else if (effectiveAction == "write_variable")
            {
                var wvMethod = actionFactory.GetType().GetMethod("create_write_variable_default", Type.EmptyTypes);
                var actObj = wvMethod?.Invoke(actionFactory, null);
                TryAddInputAction(elem, actObj, eventEnumType, "OnMouseClick", warnings, label);
            }
            else if (effectiveAction == "change_visu" || effectiveAction == "change_shown_visualization")
            {
                string tgt = (targetVisu ?? string.Empty).Trim();
                if (string.IsNullOrEmpty(tgt))
                {
                    warnings?.Add($"{label}: action '{effectiveAction}' requires target_visu.");
                    return;
                }
                var csvType = actionFactory.GetType().Assembly.GetType(
                    "_3S.CoDeSys.ScriptDriverVisualization.VisualObject.ChangeShownVisualizationType", false);
                var changeMethod = actionFactory.GetType().GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)
                    .FirstOrDefault(m => m.Name == "create_change_shown_visualization" && m.GetParameters().Length == 2);
                if (csvType == null || changeMethod == null)
                {
                    warnings?.Add($"{label}: create_change_shown_visualization API not available.");
                    return;
                }
                object modeVal;
                string assign;
                if (string.Equals(tgt, "previous", StringComparison.OrdinalIgnoreCase))
                {
                    modeVal = Enum.Parse(csvType, "PreviousShownVisualization");
                    assign = string.Empty;
                }
                else if (string.Equals(tgt, "next", StringComparison.OrdinalIgnoreCase))
                {
                    modeVal = Enum.Parse(csvType, "NextShownVisualization");
                    assign = string.Empty;
                }
                else
                {
                    modeVal = Enum.Parse(csvType, "Assignment");
                    assign = tgt;
                }
                try
                {
                    var actObj = changeMethod.Invoke(actionFactory, new object[] { modeVal, assign });
                    TryAddInputAction(elem, actObj, eventEnumType, "OnMouseClick", warnings, label);
                }
                catch (Exception ex)
                {
                    warnings?.Add($"{label}: create_change_shown_visualization('{tgt}') failed: {(ex.InnerException ?? ex).Message}");
                }
            }
            else if (effectiveAction == "open_dialog")
            {
                string dlg = (targetVisu ?? string.Empty).Trim();
                if (string.IsNullOrEmpty(dlg))
                {
                    warnings?.Add($"{label}: action 'open_dialog' requires target_visu (dialog name).");
                    return;
                }
                var openMethod = actionFactory.GetType().GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)
                    .FirstOrDefault(m => m.Name == "create_open_dialog" && m.GetParameters().Length == 7);
                if (openMethod == null)
                {
                    warnings?.Add($"{label}: create_open_dialog API not available.");
                    return;
                }
                try
                {
                    var actObj = openMethod.Invoke(actionFactory, new object[]
                    {
                        dlg,
                        new Dictionary<object, object>(),
                        new List<object>(),
                        dialogModal ?? true,
                        dialogCentered ?? true,
                        string.Empty,
                        string.Empty
                    });
                    TryAddInputAction(elem, actObj, eventEnumType, "OnMouseClick", warnings, label);
                }
                catch (Exception ex)
                {
                    warnings?.Add($"{label}: create_open_dialog('{dlg}') failed: {(ex.InnerException ?? ex).Message}");
                }
            }
            else if (effectiveAction == "close_dialog")
            {
                string dlg = (targetVisu ?? string.Empty).Trim();
                string res = string.IsNullOrWhiteSpace(dialogResult) ? "OK" : dialogResult.Trim();
                var closeMethod = actionFactory.GetType().GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)
                    .FirstOrDefault(m => m.Name == "create_close_dialog" && m.GetParameters().Length == 2);
                if (closeMethod == null)
                {
                    warnings?.Add($"{label}: create_close_dialog API not available.");
                    return;
                }
                try
                {
                    var actObj = closeMethod.Invoke(actionFactory, new object[] { dlg, res });
                    TryAddInputAction(elem, actObj, eventEnumType, "OnMouseClick", warnings, label);
                }
                catch (Exception ex)
                {
                    warnings?.Add($"{label}: create_close_dialog('{dlg}', '{res}') failed: {(ex.InnerException ?? ex).Message}");
                }
            }
        }

        private static object AddVisuControlElement(
            object visuExt,
            object elemListObj,
            System.Reflection.MethodInfo addByEnum,
            Type visualElemEnumType,
            Guid owningVisuGuid,
            VisuControlSpec ctrl,
            string instanceName,
            object actionFactory,
            Type eventEnumType,
            List<string> warnings,
            string label)
        {
            var map = ResolveNativeVisuControl(ctrl.type);
            object elem = null;

            if (!string.IsNullOrEmpty(map.EnumName) && addByEnum != null)
            {
                var enumVal = Enum.Parse(visualElemEnumType, map.EnumName);
                elem = addByEnum.Invoke(elemListObj, new[] { enumVal });
            }
            else
            {
                elem = CreateRepositoryElement(elemListObj, map.RepositoryTypeName, instanceName, owningVisuGuid, warnings);
                if (elem == null && addByEnum != null && !string.IsNullOrEmpty(map.FallbackEnumName))
                {
                    warnings?.Add($"{label}: falling back from '{map.RepositoryTypeName}' to '{map.FallbackEnumName}'.");
                    var fbVal = Enum.Parse(visualElemEnumType, map.FallbackEnumName);
                    elem = addByEnum.Invoke(elemListObj, new[] { fbVal });
                }
            }

            if (elem == null)
            {
                warnings?.Add($"{label}: could not instantiate element.");
                return null;
            }

            int w = ctrl.width > 0 ? ctrl.width : 180;
            int h = ctrl.height > 0 ? ctrl.height : 40;

            if (IsNonRectangularElement(elem) || (ctrl.points != null && ctrl.points.Count >= 2))
            {
                TryApplyVertexGeometry(visuExt, elem, ctrl.points, ctrl.x, ctrl.y, w, h, false, warnings, label);
            }
            else
            {
                TrySetVisuProperty(elem, new[] { "Position.X" }, ctrl.x, warnings, label);
                TrySetVisuProperty(elem, new[] { "Position.Y" }, ctrl.y, warnings, label);
                TrySetVisuProperty(elem, new[] { "Position.Width" }, w, warnings, label);
                TrySetVisuProperty(elem, new[] { "Position.Height" }, h, warnings, label);
            }

            if (!string.IsNullOrEmpty(ctrl.text))
            {
                TrySetVisuProperty(elem, new[] { "Texts.Text", "Text properties.Text", "Text" }, ctrl.text, warnings, label);
            }

            if (ctrl.fontSize > 0)
            {
                TrySetVisuProperty(elem, new[] { "Font variables.Font size", "Text properties.Font size" }, ctrl.fontSize, null, null);
            }

            if (ctrl.frameReferences != null && ctrl.frameReferences.Count > 0)
            {
                TrySetFrameReferences(visuExt, elem, ctrl.frameReferences, ctrl.frameReferenceParameters, warnings, label);
            }

            string effectiveAction = (ctrl.action ?? string.Empty).Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(effectiveAction))
            {
                if (!string.IsNullOrEmpty(ctrl.stCode)) effectiveAction = "st_code";
                else if (!string.IsNullOrEmpty(map.DefaultAction) && !string.IsNullOrWhiteSpace(ctrl.variable)) effectiveAction = map.DefaultAction;
                else if (map.NormalizedType == "button" && !string.IsNullOrWhiteSpace(ctrl.variable)) effectiveAction = "toggle";
            }

            if (!string.IsNullOrWhiteSpace(ctrl.variable))
            {
                if (map.UsesValueVariable)
                {
                    TrySetVisuProperty(elem, new[] { "Variable", "Value" }, ctrl.variable, warnings, label);
                }
                else if (effectiveAction == "none" || string.IsNullOrEmpty(effectiveAction))
                {
                    TrySetVisuProperty(elem, new[] { "Text variables.Text variable", "TextVariable" }, ctrl.variable, warnings, label);
                }
            }

            ApplyVisuInputAction(
                elem, effectiveAction, ctrl.variable, ctrl.stCode,
                ctrl.targetVisu, ctrl.dialogResult, ctrl.dialogModal, ctrl.dialogCentered,
                actionFactory, eventEnumType, warnings, label);

            if (!string.IsNullOrWhiteSpace(ctrl.toggleColorVariable))
            {
                TrySetVisuProperty(elem, new[] { "Color variables.Toggle color" }, ctrl.toggleColorVariable.Trim(), warnings, $"{label}.toggle_color_variable");
            }
            if (!string.IsNullOrWhiteSpace(ctrl.fillColor))
            {
                ApplyVisuColorProperty(elem, "Normal state.Fill color", ctrl.fillColor, warnings, $"{label}.fill_color");
            }
            if (!string.IsNullOrWhiteSpace(ctrl.frameColor))
            {
                ApplyVisuColorProperty(elem, "Normal state.Frame color", ctrl.frameColor, warnings, $"{label}.frame_color");
            }
            if (!string.IsNullOrWhiteSpace(ctrl.alarmFillColor))
            {
                ApplyVisuColorProperty(elem, "Alarm state.Fill color", ctrl.alarmFillColor, warnings, $"{label}.alarm_fill_color");
            }
            if (!string.IsNullOrWhiteSpace(ctrl.alarmFrameColor))
            {
                ApplyVisuColorProperty(elem, "Alarm state.Frame color", ctrl.alarmFrameColor, warnings, $"{label}.alarm_frame_color");
            }

            if (!string.IsNullOrWhiteSpace(ctrl.dataArray))
            {
                TryApplyDataArrayConfig(visuExt, elem, owningVisuGuid, ctrl.dataArray, warnings, $"{label}.data_array");
            }

            if ((ctrl.curves != null && ctrl.curves.Count > 0) ||
                (!string.IsNullOrWhiteSpace(ctrl.xVariable) && !string.IsNullOrWhiteSpace(ctrl.yVariable)))
            {
                TryApplyXyChartConfig(visuExt, elem, ctrl.xVariable, ctrl.yVariable, ctrl.curves, warnings, $"{label}.xy_chart");
            }

            string repoTypeName = map.RepositoryTypeName ?? string.Empty;
            if (string.Equals(repoTypeName, "VisuFbElemRuntimeTrace", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(repoTypeName, "VisuFbElemTrend", StringComparison.OrdinalIgnoreCase))
            {
                var traceVars = NormalizeTraceVariableList(ctrl.traceVariables, ctrl.variable);
                string cfgLabel = string.Equals(repoTypeName, "VisuFbElemTrend", StringComparison.OrdinalIgnoreCase)
                    ? $"{label}.trend"
                    : $"{label}.runtime_trace";
                TryApplyRuntimeTraceConfig(visuExt, elem, ctrl.taskName, traceVars, warnings, cfgLabel, out _);
            }

            if (ctrl.properties != null)
            {
                float? currentSubscale = TryReadFloatVisuProperty(elem, "Scale.Subscale");
                foreach (var kv in OrderVisuProperties(ctrl.properties, currentSubscale))
                {
                    TrySetVisuProperty(elem, new[] { kv.Key }, kv.Value, warnings, $"{label}.{kv.Key}");
                }
            }

            return elem;
        }

        private static bool TryConvertToFloat(object value, out float result)
        {
            result = 0f;
            if (value == null || !IsNumericType(value.GetType())) return false;
            try
            {
                result = Convert.ToSingle(value, System.Globalization.CultureInfo.InvariantCulture);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static float? TryReadFloatVisuProperty(object elem, string path)
        {
            var val = TryGetVisuPropertyValue(elem, new[] { path });
            float f;
            return TryConvertToFloat(val, out f) ? (float?)f : null;
        }

        public static List<KeyValuePair<string, object>> OrderVisuProperties(
            IDictionary<string, object> properties,
            float? currentSubscale = null)
        {
            if (properties == null || properties.Count == 0)
                return new List<KeyValuePair<string, object>>();

            bool hasMain = false;
            bool hasSub = false;
            float? newMainVal = null;
            foreach (var kv in properties)
            {
                string key = (kv.Key ?? string.Empty).Trim();
                if (string.Equals(key, "Scale.Main scale", StringComparison.OrdinalIgnoreCase) ||
                    key.EndsWith(".Main scale", StringComparison.OrdinalIgnoreCase))
                {
                    hasMain = true;
                    float f;
                    if (TryConvertToFloat(kv.Value, out f)) newMainVal = f;
                }
                else if (string.Equals(key, "Scale.Subscale", StringComparison.OrdinalIgnoreCase) ||
                         key.EndsWith(".Subscale", StringComparison.OrdinalIgnoreCase))
                {
                    hasSub = true;
                }
            }

            bool subscaleBeforeMain = hasMain && hasSub && currentSubscale.HasValue &&
                                      newMainVal.HasValue && newMainVal.Value < currentSubscale.Value;

            return properties
                .Select((kv, idx) =>
                {
                    string key = (kv.Key ?? string.Empty).Trim();
                    int priority = 50;
                    if (string.Equals(key, "Scale.Scale start", StringComparison.OrdinalIgnoreCase) ||
                        key.EndsWith(".Scale start", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(key, "Scale.Scale end", StringComparison.OrdinalIgnoreCase) ||
                        key.EndsWith(".Scale end", StringComparison.OrdinalIgnoreCase))
                    {
                        priority = 10;
                    }
                    else if (string.Equals(key, "Scale.Main scale", StringComparison.OrdinalIgnoreCase) ||
                             key.EndsWith(".Main scale", StringComparison.OrdinalIgnoreCase))
                    {
                        priority = subscaleBeforeMain ? 30 : 20;
                    }
                    else if (string.Equals(key, "Scale.Subscale", StringComparison.OrdinalIgnoreCase) ||
                             key.EndsWith(".Subscale", StringComparison.OrdinalIgnoreCase))
                    {
                        priority = subscaleBeforeMain ? 20 : 30;
                    }
                    return new { kv, priority, idx };
                })
                .OrderBy(x => x.priority)
                .ThenBy(x => x.idx)
                .Select(x => x.kv)
                .ToList();
        }

        private static bool TryApplyDataArrayConfig(
            object visuExt,
            object elem,
            Guid owningVisuGuid,
            string dataArrayExpr,
            List<string> warnings,
            string label)
        {
            if (elem == null || string.IsNullOrWhiteSpace(dataArrayExpr)) return false;
            string expr = dataArrayExpr.Trim();
            bool ok = TrySetVisuProperty(elem, new[] { "Data array", "DataArray" }, expr, warnings, label);

            try
            {
                var getId = elem.GetType().GetMethod("get_id", Type.EmptyTypes);
                int elemId = getId != null ? Convert.ToInt32(getId.Invoke(elem, null)) : -1;
                var rawElem = visuExt != null && elemId >= 0 ? FindModifyableRawElement(visuExt, elemId) : null;
                if (rawElem != null)
                {
                    var listenerType = FindLoadedType("_3S.CoDeSys.VisualElem.Table.ComplexPropertyChangeListener.DataArrayComplexPropertyChangeListener");
                    if (listenerType != null)
                    {
                        var updateMethod = listenerType.GetMethods(
                            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance)
                            .FirstOrDefault(m => m.Name == "UpdateDataArray" && m.GetParameters().Length == 2);
                        if (updateMethod != null)
                        {
                            object target = updateMethod.IsStatic ? null : Activator.CreateInstance(listenerType, true);
                            updateMethod.Invoke(target, new object[] { rawElem, owningVisuGuid });
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                warnings?.Add($"{label}: DataArrayComplexPropertyChangeListener.UpdateDataArray warning: {(ex.InnerException ?? ex).Message}");
            }

            return ok;
        }

        public static string ResolveDefaultXyYAxisName(System.Collections.IEnumerable axes)
        {
            const string fallback = "AxisY1";
            if (axes == null) return fallback;

            var anyInstance = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            foreach (var ax in axes)
            {
                if (ax == null) continue;
                var axType = ax.GetType();
                string pos = axType.GetProperty("AxisPosition", anyInstance)?.GetValue(ax, null)?.ToString();
                if (string.Equals(pos?.Trim(), "Axis_X", StringComparison.OrdinalIgnoreCase))
                    continue;

                string name = axType.GetProperty("AxisName", anyInstance)?.GetValue(ax, null)?.ToString();
                if (string.IsNullOrWhiteSpace(name)) continue;
                if (string.Equals(name.Trim(), "AxisX", StringComparison.OrdinalIgnoreCase))
                    continue;

                return name.Trim();
            }
            return fallback;
        }

        private static bool TryApplyXyChartConfig(
            object visuExt,
            object elem,
            string xVarShorthand,
            string yVarShorthand,
            List<VisuXyCurveSpec> curves,
            List<string> warnings,
            string label)
        {
            if (elem == null) return false;
            var effCurves = new List<VisuXyCurveSpec>();
            if (curves != null && curves.Count > 0)
            {
                effCurves.AddRange(curves.Where(c => c != null));
            }
            else if (!string.IsNullOrWhiteSpace(xVarShorthand) && !string.IsNullOrWhiteSpace(yVarShorthand))
            {
                effCurves.Add(new VisuXyCurveSpec
                {
                    name = "Curve1",
                    xVariable = xVarShorthand.Trim(),
                    yVariable = yVarShorthand.Trim()
                });
            }
            if (effCurves.Count == 0) return false;

            try
            {
                var anyInstance = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                object packet = null;
                object container = null;
                object memberObj = null;

                // Primary path: GenericVisualElem member Id=1147327394 ("XYChart") -> Value.XYPacket
                var getId = elem.GetType().GetMethod("get_id", Type.EmptyTypes);
                int elemId = getId != null ? Convert.ToInt32(getId.Invoke(elem, null)) : -1;
                var rawElem = visuExt != null && elemId >= 0 ? FindModifyableRawElement(visuExt, elemId) : null;
                if (rawElem != null)
                {
                    var getMemberById = rawElem.GetType().GetMethod("GetVisualElemMember", new[] { typeof(long) });
                    if (getMemberById != null)
                    {
                        try { memberObj = getMemberById.Invoke(rawElem, new object[] { 1147327394L }); } catch { }
                    }
                    if (memberObj == null)
                    {
                        var getMemberByName = rawElem.GetType().GetMethod("GetVisualElemMember", new[] { typeof(string) });
                        if (getMemberByName != null)
                        {
                            try { memberObj = getMemberByName.Invoke(rawElem, new object[] { "XYChart" }); } catch { }
                        }
                    }

                    if (memberObj != null)
                    {
                        var valProp = memberObj.GetType().GetProperty("Value", anyInstance);
                        container = valProp?.GetValue(memberObj);
                        if (container != null)
                        {
                            var pktProp = container.GetType().GetProperty("Packet", anyInstance)
                                          ?? container.GetType().GetProperty("XYPacket", anyInstance);
                            if (pktProp != null)
                            {
                                packet = pktProp.GetValue(container);
                            }
                            else
                            {
                                var pktField = container.GetType().GetField("_packet", anyInstance)
                                               ?? container.GetType().GetField("XYPacket", anyInstance)
                                               ?? container.GetType().GetField("_xyPacket", anyInstance);
                                packet = pktField?.GetValue(container);
                            }
                        }
                    }
                }

                // Fallback path: direct get_property("XYChart")
                if (packet == null)
                {
                    var getProp = elem.GetType().GetMethod("get_property", new[] { typeof(string) });
                    if (getProp != null)
                    {
                        try { packet = getProp.Invoke(elem, new object[] { "XYChart" }); } catch { }
                    }
                }

                if (packet == null)
                {
                    warnings?.Add($"{label}: could not read 'XYChart' property packet (member={memberObj?.GetType().Name}, container={container?.GetType().Name}).");
                    return false;
                }

                var packetType = packet.GetType();
                var curveType = FindLoadedType("_3S.CoDeSys.VisualElem.XYChart.Packet.XYChartPropertiesCurve");
                var curvesProp = packetType.GetProperty("Curves");
                var axesProp = packetType.GetProperty("Axes");
                var addCurveMethod = packetType.GetMethod("AddCurve");

                string defaultAxisName = ResolveDefaultXyYAxisName(axesProp?.GetValue(packet) as System.Collections.IEnumerable);

                var existingCurves = (curvesProp?.GetValue(packet) as System.Collections.IEnumerable)?.Cast<object>().ToList() ?? new List<object>();

                for (int i = 0; i < effCurves.Count; i++)
                {
                    var spec = effCurves[i];
                    if (string.IsNullOrWhiteSpace(spec.xVariable) || string.IsNullOrWhiteSpace(spec.yVariable))
                    {
                        warnings?.Add($"{label}[{i}]: both x_variable and y_variable are required.");
                        continue;
                    }

                    object curveObj = i < existingCurves.Count ? existingCurves[i] : null;
                    if (curveObj == null && curveType != null && addCurveMethod != null)
                    {
                        curveObj = Activator.CreateInstance(curveType, true);
                        addCurveMethod.Invoke(packet, new[] { curveObj });
                    }
                    if (curveObj == null)
                    {
                        warnings?.Add($"{label}[{i}]: failed to create or retrieve XYChartPropertiesCurve instance.");
                        continue;
                    }

                    string cName = !string.IsNullOrWhiteSpace(spec.name) ? spec.name.Trim() : $"Curve{i + 1}";
                    string baseType = !string.IsNullOrWhiteSpace(spec.baseType) ? spec.baseType.Trim() : "REAL";
                    string existingAxis = curveObj.GetType().GetProperty("AxisToUse", anyInstance)?.GetValue(curveObj, null)?.ToString();
                    string axisName = !string.IsNullOrWhiteSpace(spec.axis)
                        ? spec.axis.Trim()
                        : (!string.IsNullOrWhiteSpace(existingAxis) && !string.Equals(existingAxis.Trim(), "AxisX", StringComparison.OrdinalIgnoreCase)
                            ? existingAxis.Trim()
                            : defaultAxisName);
                    int lo = spec.lowerBound ?? 0;
                    int hi = spec.upperBound ?? 9;

                    SetObjPropIfExists(curveObj, "CurveName", cName);
                    SetObjPropIfExists(curveObj, "AxisToUse", axisName);

                    string xExpr = spec.xVariable.Trim();
                    SetObjPropIfExists(curveObj, "DataXVariable", xExpr);
                    SetObjPropIfExists(curveObj, "DataXVariablePath", xExpr);
                    SetObjPropIfExists(curveObj, "DataXVariableBaseType", baseType);
                    SetObjPropIfExists(curveObj, "ArrayDimX", 1);
                    SetObjPropIfExists(curveObj, "LowerBorderX1", lo);
                    SetObjPropIfExists(curveObj, "UpperBorderX1", hi);

                    string yExpr = spec.yVariable.Trim();
                    SetObjPropIfExists(curveObj, "DataYVariable", yExpr);
                    SetObjPropIfExists(curveObj, "DataYVariablePath", yExpr);
                    SetObjPropIfExists(curveObj, "DataYVariableBaseType", baseType);
                    SetObjPropIfExists(curveObj, "ArrayDimY", 1);
                    SetObjPropIfExists(curveObj, "LowerBorderY1", lo);
                    SetObjPropIfExists(curveObj, "UpperBorderY1", hi);
                }

                // If packet came from GenericVisualElem's XYPacket container, it was mutated in place
                // (also invoke SetModified/Value setter if present so CODESYS marks the element dirty).
                if (container != null)
                {
                    var pktProp = container.GetType().GetProperty("Packet", anyInstance)
                                  ?? container.GetType().GetProperty("XYPacket", anyInstance);
                    if (pktProp != null && pktProp.CanWrite)
                    {
                        try { pktProp.SetValue(container, packet, null); } catch { }
                    }
                    if (memberObj != null)
                    {
                        var valProp = memberObj.GetType().GetProperty("Value", anyInstance);
                        if (valProp != null && valProp.CanWrite)
                        {
                            try { valProp.SetValue(memberObj, container, null); } catch { }
                        }
                    }
                    return true;
                }

                return TrySetVisuProperty(elem, new[] { "XYChart" }, packet, warnings, label);
            }
            catch (Exception ex)
            {
                warnings?.Add($"{label}: XYChart configuration failed: {(ex.InnerException ?? ex).Message}");
                return false;
            }
        }

    }
}
