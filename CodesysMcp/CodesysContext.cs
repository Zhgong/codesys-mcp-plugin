using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using _3S.CoDeSys.Core;
using _3S.CoDeSys.Core.Messages;
using _3S.CoDeSys.ScriptEngine;
using _3S.CoDeSys.ScriptEngine.BasicFunctionality;

namespace CodesysMcp
{
    public static class CodesysContext
    {
        public static IScriptProjects Projects { get; private set; }
        public static ISystem System { get; private set; }
        public static object Online { get; private set; }
        public static ILibManager LibraryManager { get; private set; }
        public static IScriptDeviceRepository DeviceRepository { get; private set; }
        public static IScriptProjectArchiveCategories ArchiveCategories { get; private set; }
        public static object RawSystem => _rawSystem;
        private static object _rawSystem;
        private static Thread _primaryThread;
        private static volatile int _primaryWin32ThreadId;
        private static SynchronizationContext _syncContext;

        public static bool HasSystem => _rawSystem != null;
        public static bool HasOnline => Online != null;
        public static bool IsInitialized => Projects != null && System != null;

        public static void SetLibraryManagerForTesting(ILibManager manager)
        {
            LibraryManager = manager;
        }

        public static void SetDeviceRepositoryForTesting(IScriptDeviceRepository repository)
        {
            DeviceRepository = repository;
        }

        public static void SetArchiveCategoriesForTesting(IScriptProjectArchiveCategories categories)
        {
            ArchiveCategories = categories;
        }

        public static void Initialize(object projectsObj, object systemObj, object onlineObj = null)
        {
            _rawSystem = systemObj;
            Projects = (IScriptProjects)projectsObj;
            System = (ISystem)systemObj;
            Online = onlineObj;
            if (LibraryManager == null)
            {
                LibraryManager = AppDomain.CurrentDomain.GetData("CodesysMcp_LibraryManager") as ILibManager;
            }
            if (DeviceRepository == null)
            {
                DeviceRepository = AppDomain.CurrentDomain.GetData("CodesysMcp_DeviceRepository") as IScriptDeviceRepository;
            }
            _primaryThread = Thread.CurrentThread;
            _syncContext = SynchronizationContext.Current;
            CodesysOnlineHelper.EnsureExecutionStack();
        }

        public static ILibManager ResolveLibraryManager()
        {
            if (LibraryManager != null)
            {
                return LibraryManager;
            }

            try
            {
                var fromDomain = AppDomain.CurrentDomain.GetData("CodesysMcp_LibraryManager") as ILibManager;
                if (fromDomain != null)
                {
                    LibraryManager = fromDomain;
                    return LibraryManager;
                }
            }
            catch { }

            // Dynamic hot-reload resolution (verified on CODESYS 3.5.20.50 & 3.5.22.20):
            // ScriptDriverLibManObject.LibManager(IScriptExecutor) stores _executor and delegates
            // repository management directly to APEnvironment.ManagedLibraryMgr.
            try
            {
                Type libMgrType = null;
                Type apEnvType = null;
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    string asmName = null;
                    try { asmName = asm.GetName().Name; } catch { }
                    if (string.IsNullOrEmpty(asmName)) continue;
                    if (asmName.IndexOf("ScriptDriverLibManObject", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        libMgrType = libMgrType ?? asm.GetType("_3S.CoDeSys.ScriptDriverLibManObject.LibManager", false);
                        apEnvType = apEnvType ?? asm.GetType("_3S.CoDeSys.ScriptDriverLibManObject.APEnvironment", false);
                        if (libMgrType != null && apEnvType != null) break;
                    }
                }

                if (libMgrType != null)
                {
                    object executor = TryExtractScriptExecutor(_rawSystem);
                    try
                    {
                        var created = Activator.CreateInstance(
                            libMgrType,
                            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                            null,
                            new object[] { executor },
                            null) as ILibManager;
                        if (created != null)
                        {
                            LibraryManager = created;
                            try { AppDomain.CurrentDomain.SetData("CodesysMcp_LibraryManager", created); } catch { }
                            return created;
                        }
                    }
                    catch { }
                }

                if (apEnvType != null)
                {
                    var prop = apEnvType.GetProperty("ManagedLibraryMgr", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                    object rawMgr = prop?.GetValue(null, null);
                    if (rawMgr != null)
                    {
                        var adapter = new ReflectedManagedLibraryManagerAdapter(rawMgr);
                        LibraryManager = adapter;
                        return adapter;
                    }
                }
            }
            catch { }

            return null;
        }

        public static IScriptDeviceRepository ResolveDeviceRepository()
        {
            if (DeviceRepository != null)
            {
                return DeviceRepository;
            }

            try
            {
                var fromDomain = AppDomain.CurrentDomain.GetData("CodesysMcp_DeviceRepository") as IScriptDeviceRepository;
                if (fromDomain != null)
                {
                    DeviceRepository = fromDomain;
                    return DeviceRepository;
                }
            }
            catch { }

            // Dynamic hot-reload resolution (verified on CODESYS 3.5.20.50 4.1.0.0 & 3.5.22.20 4.2.0.0):
            // ScriptDriverDeviceObject.ScriptDeviceRepository(IScriptExecutor) implements IScriptDeviceRepository.
            try
            {
                Type repoType = null;
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    string asmName = null;
                    try { asmName = asm.GetName().Name; } catch { }
                    if (string.IsNullOrEmpty(asmName)) continue;
                    if (asmName.IndexOf("ScriptDriverDeviceObject", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        repoType = asm.GetType("_3S.CoDeSys.ScriptDriverDeviceObject.ScriptDeviceRepository", false);
                        if (repoType != null) break;
                    }
                }

                if (repoType != null)
                {
                    object executor = TryExtractScriptExecutor(_rawSystem);
                    var created = Activator.CreateInstance(
                        repoType,
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                        null,
                        new object[] { executor },
                        null) as IScriptDeviceRepository;
                    if (created != null)
                    {
                        DeviceRepository = created;
                        try { AppDomain.CurrentDomain.SetData("CodesysMcp_DeviceRepository", created); } catch { }
                        return created;
                    }
                }
            }
            catch { }

            return null;
        }

        public static IScriptProjectArchiveCategories ResolveArchiveCategories()
        {
            if (ArchiveCategories != null)
            {
                return ArchiveCategories;
            }

            try
            {
                var fromDomain = AppDomain.CurrentDomain.GetData("CodesysMcp_ArchiveCategories") as IScriptProjectArchiveCategories;
                if (fromDomain != null)
                {
                    ArchiveCategories = fromDomain;
                    return fromDomain;
                }
            }
            catch { }

            // 1. Inspect Projects object fields for an IScriptDriverProjects2 or ArchiveCategories provider
            try
            {
                if (Projects != null)
                {
                    Type pt = Projects.GetType();
                    while (pt != null && pt != typeof(object))
                    {
                        foreach (var f in pt.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                        {
                            object val = null;
                            try { val = f.GetValue(Projects); } catch { }
                            if (val == null) continue;
                            if (val is IScriptProjectArchiveCategories directCats)
                            {
                                ArchiveCategories = directCats;
                                try { AppDomain.CurrentDomain.SetData("CodesysMcp_ArchiveCategories", directCats); } catch { }
                                return directCats;
                            }
                            if (val is IScriptDriverProjects2 drv2 && drv2.ArchiveCategories != null)
                            {
                                ArchiveCategories = drv2.ArchiveCategories;
                                try { AppDomain.CurrentDomain.SetData("CodesysMcp_ArchiveCategories", drv2.ArchiveCategories); } catch { }
                                return drv2.ArchiveCategories;
                            }
                        }
                        pt = pt.BaseType;
                    }
                }
            }
            catch { }

            // 2. Dynamic hot-reload resolution via ScriptDriverProjects.plugin.dll
            try
            {
                Type catsType = null;
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    string asmName = null;
                    try { asmName = asm.GetName().Name; } catch { }
                    if (string.IsNullOrEmpty(asmName)) continue;
                    if (asmName.IndexOf("ScriptDriverProjects", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        catsType = asm.GetType("_3S.CoDeSys.ScriptDriverProjects.ScriptProjectArchiveCategories", false);
                        if (catsType != null) break;
                    }
                }

                if (catsType != null)
                {
                    var created = Activator.CreateInstance(catsType, true) as IScriptProjectArchiveCategories;
                    if (created != null)
                    {
                        ArchiveCategories = created;
                        try { AppDomain.CurrentDomain.SetData("CodesysMcp_ArchiveCategories", created); } catch { }
                        return created;
                    }
                }
            }
            catch { }

            return null;
        }

        internal static object TryExtractScriptExecutor(object rawSystem)
        {
            if (rawSystem == null) return null;
            try
            {
                Type t = rawSystem.GetType();
                while (t != null && t != typeof(object))
                {
                    foreach (var f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    {
                        if (typeof(IScriptExecutor).IsAssignableFrom(f.FieldType))
                        {
                            var val = f.GetValue(rawSystem);
                            if (val != null) return val;
                        }
                    }
                    t = t.BaseType;
                }
            }
            catch { }
            return null;
        }

        private sealed class ReflectedLibRepositoryAdapter : ILibRepository
        {
            public object Raw { get; }
            public ReflectedLibRepositoryAdapter(object raw) { Raw = raw; }
            public bool editable => GetBool(Raw, "Editable");
            public string name => GetString(Raw, "Name");
            public string root_folder => GetString(Raw, "RootFolder");

            private static bool GetBool(object o, string p)
            {
                try { var v = o?.GetType().GetProperty(p)?.GetValue(o, null); return v != null && Convert.ToBoolean(v); } catch { return false; }
            }
            private static string GetString(object o, string p)
            {
                try { return o?.GetType().GetProperty(p)?.GetValue(o, null)?.ToString(); } catch { return null; }
            }
        }

        private sealed class ReflectedManagedLibAdapter : IManagedLib
        {
            public object Raw { get; }
            public ReflectedManagedLibAdapter(object raw) { Raw = raw; }
            public string displayname => GetString(Raw, "DisplayName");
            public string company => GetString(Raw, "Company");
            public string title => GetString(Raw, "Title");
            public Version version
            {
                get
                {
                    try { return Raw?.GetType().GetProperty("Version")?.GetValue(Raw, null) as Version; } catch { return null; }
                }
            }
            public string default_namespace => GetString(Raw, "DefaultNamespace");
            public IList<object> dependencies
            {
                get
                {
                    try
                    {
                        var val = Raw?.GetType().GetProperty("Dependencies")?.GetValue(Raw, null) as string[];
                        return val != null ? val.Cast<object>().ToList() : new List<object>();
                    }
                    catch { return new List<object>(); }
                }
            }
            public IList<object> categories => new List<object>();

            private static string GetString(object o, string p)
            {
                try { return o?.GetType().GetProperty(p)?.GetValue(o, null)?.ToString(); } catch { return null; }
            }
        }

        private sealed class ReflectedManagedLibraryManagerAdapter : ILibManager
        {
            private readonly object _raw;
            public ReflectedManagedLibraryManagerAdapter(object raw) { _raw = raw; }

            public IList<object> repositories
            {
                get
                {
                    var list = new List<object>();
                    var m = _raw.GetType().GetMethod("GetAllRepositories", Type.EmptyTypes);
                    var rawRepos = m?.Invoke(_raw, null) as Array;
                    if (rawRepos != null)
                    {
                        foreach (var r in rawRepos)
                        {
                            if (r != null) list.Add(new ReflectedLibRepositoryAdapter(r));
                        }
                    }
                    return list;
                }
            }

            public IList<object> categories => new List<object>();
            public IList<object> top_level_categories => new List<object>();

            public ILibRepository insert_repository(string rootfolder, string name, int index)
                => throw new NotSupportedException("insert_repository is not supported by the fallback adapter.");
            public void move_repository(ILibRepository repository, int new_index)
                => throw new NotSupportedException("move_repository is not supported by the fallback adapter.");
            public void remove_repository(ILibRepository repository, bool delete_on_disk)
                => throw new NotSupportedException("remove_repository is not supported by the fallback adapter.");
            public void update_repository(ILibRepository repository, string new_name, string new_location, bool copy_libraries)
                => throw new NotSupportedException("update_repository is not supported by the fallback adapter.");
            public ILibCategory get_category(Guid guid) => null;

            public string get_file_path(IManagedLib library)
            {
                var adapter = library as ReflectedManagedLibAdapter;
                if (adapter == null) return null;
                var m = FindMethod(_raw.GetType(), "GetFilePath", 1);
                return m?.Invoke(_raw, new object[] { adapter.Raw })?.ToString();
            }

            public IManagedLib install_library(string filepath, ILibRepository repository, bool overwrite)
            {
                var repoAdapter = repository as ReflectedLibRepositoryAdapter;
                if (repoAdapter == null) throw new ArgumentException("Repository instance does not match fallback adapter.");
                var m = FindMethod(_raw.GetType(), "InstallLibrary", 3);
                if (m == null) throw new MissingMethodException("IManagedLibraryManager.InstallLibrary(repo, path, overwrite) not found.");
                var installed = m.Invoke(_raw, new object[] { repoAdapter.Raw, filepath, overwrite });
                return installed != null ? new ReflectedManagedLibAdapter(installed) : null;
            }

            public void uninstall_library(ILibRepository repository, IManagedLib library)
            {
                var repoAdapter = repository as ReflectedLibRepositoryAdapter;
                var libAdapter = library as ReflectedManagedLibAdapter;
                if (repoAdapter == null || libAdapter == null) throw new ArgumentException("Repository or library instance does not match fallback adapter.");
                var m = FindMethod(_raw.GetType(), "UninstallLibrary", 2);
                if (m == null) throw new MissingMethodException("IManagedLibraryManager.UninstallLibrary(repo, library) not found.");
                m.Invoke(_raw, new object[] { repoAdapter.Raw, libAdapter.Raw });
            }

            public IManagedLib get_library(string name, ILibRepository repository)
            {
                var repoAdapter = repository as ReflectedLibRepositoryAdapter;
                if (repoAdapter == null) return null;
                var m = FindMethod(_raw.GetType(), "GetLibrary", 2);
                var rawLib = m?.Invoke(_raw, new object[] { repoAdapter.Raw, name });
                return rawLib != null ? new ReflectedManagedLibAdapter(rawLib) : null;
            }

            public IList<object> get_all_libraries(ILibRepository repository)
            {
                var result = new List<object>();
                var repoAdapter = repository as ReflectedLibRepositoryAdapter;
                if (repoAdapter == null) return result;
                var m = _raw.GetType().GetMethods().FirstOrDefault(x => x.Name == "GetAllLibraries" && x.GetParameters().Length == 1 && x.GetParameters()[0].ParameterType != typeof(bool));
                var rawLibs = m?.Invoke(_raw, new object[] { repoAdapter.Raw }) as Array;
                if (rawLibs != null)
                {
                    foreach (var l in rawLibs)
                    {
                        if (l != null) result.Add(new ReflectedManagedLibAdapter(l));
                    }
                }
                return result;
            }

            public IList<object> get_all_libraries(bool exclude_shadowed_libs)
            {
                var result = new List<object>();
                var m = _raw.GetType().GetMethods().FirstOrDefault(x => x.Name == "GetAllLibraries" && x.GetParameters().Length == 1 && x.GetParameters()[0].ParameterType == typeof(bool));
                var rawLibs = m?.Invoke(_raw, new object[] { exclude_shadowed_libs }) as Array;
                if (rawLibs != null)
                {
                    foreach (var l in rawLibs)
                    {
                        if (l != null) result.Add(new ReflectedManagedLibAdapter(l));
                    }
                }
                return result;
            }

            public IList<object> find_library(string display_name)
            {
                var result = new List<object>();
                foreach (var item in get_all_libraries(false))
                {
                    var lib = item as IManagedLib;
                    if (lib != null && (
                        string.Equals(lib.displayname, display_name, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(lib.title, display_name, StringComparison.OrdinalIgnoreCase)))
                    {
                        result.Add(lib);
                    }
                }
                return result;
            }

            private static MethodInfo FindMethod(Type t, string name, int paramCount)
            {
                foreach (var m in t.GetMethods(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (m.Name == name && m.GetParameters().Length == paramCount) return m;
                }
                return null;
            }
        }

        public static IExtendedObject<IScriptProject> PrimaryProjectExtended
        {
            get
            {
                if (Projects == null) return null;
                return Projects.primary;
            }
        }

        public static IScriptProject PrimaryProject
        {
            get
            {
                var prim = PrimaryProjectExtended;
                if (prim == null) return null;
                return prim.BaseObject;
            }
        }

        private static readonly object _queueLock = new object();
        private static readonly System.Collections.Generic.Queue<Action> _workQueue = new System.Collections.Generic.Queue<Action>();

        public static void ProcessQueue(int maxItems = 20)
        {
            _primaryThread = Thread.CurrentThread;
            for (int i = 0; i < maxItems; i++)
            {
                Action act = null;
                lock (_queueLock)
                {
                    if (_workQueue.Count > 0)
                    {
                        act = _workQueue.Dequeue();
                    }
                }
                if (act == null) break;
                try
                {
                    act();
                }
                catch { }
            }
        }

        public static int QueueCount
        {
            get
            {
                lock (_queueLock) { return _workQueue.Count; }
            }
        }

        private static Control TryGetMainWinFormsControl()
        {
            try
            {
                if (SystemInstances.FrameForm is Control ctrl && !ctrl.IsDisposed && ctrl.IsHandleCreated)
                {
                    return ctrl;
                }
            }
            catch { }

            try
            {
                var openForms = Application.OpenForms;
                if (openForms != null && openForms.Count > 0)
                {
                    for (int i = 0; i < openForms.Count; i++)
                    {
                        var f = openForms[i];
                        if (f != null && !f.IsDisposed && f.IsHandleCreated)
                        {
                            if (f.Text.IndexOf("CODESYS", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                f.GetType().Name == "MainForm")
                            {
                                return f;
                            }
                        }
                    }

                    for (int i = 0; i < openForms.Count; i++)
                    {
                        var f = openForms[i];
                        if (f != null && !f.IsDisposed && f.IsHandleCreated)
                        {
                            return f;
                        }
                    }
                }
            }
            catch { }

            return null;
        }

        public static T RunOnPrimaryThread<T>(Func<T> func, int timeoutMs = 30000)
        {
            if (System == null || Thread.CurrentThread == _primaryThread)
            {
                return func();
            }

            // Check if already on the main WinForms UI thread
            var mainCtrl = TryGetMainWinFormsControl();
            if (mainCtrl != null && !mainCtrl.InvokeRequired)
            {
                _primaryThread = Thread.CurrentThread;
                _primaryWin32ThreadId = DeviceLogonWatchdog.GetCurrentThreadId();
                return func();
            }

            try
            {
                if (SystemInstances.FrameForm != null && !SystemInstances.FrameForm.InvokeRequired)
                {
                    _primaryThread = Thread.CurrentThread;
                    _primaryWin32ThreadId = DeviceLogonWatchdog.GetCurrentThreadId();
                    return func();
                }
            }
            catch { }

            T result = default(T);
            Exception capturedException = null;
            using (var done = new ManualResetEvent(false))
            {
                Action wrapper = () =>
                {
                    _primaryThread = Thread.CurrentThread;
                    _primaryWin32ThreadId = DeviceLogonWatchdog.GetCurrentThreadId();
                    try
                    {
                        result = func();
                    }
                    catch (Exception ex)
                    {
                        capturedException = ex;
                    }
                    finally
                    {
                        try { done.Set(); } catch { }
                    }
                };

                bool dispatched = false;

                // 1. Primary Native C# UI Dispatch: WinForms Control.BeginInvoke on Main IDE Window
                if (mainCtrl != null)
                {
                    try
                    {
                        mainCtrl.BeginInvoke(wrapper);
                        dispatched = true;
                    }
                    catch { }
                }

                // 2. Secondary Native C# UI Dispatch: SystemInstances.FrameForm.Invoke or Engine.InvokeInPrimaryThread
                if (!dispatched)
                {
                    try
                    {
                        var frameForm = SystemInstances.FrameForm;
                        if (frameForm != null)
                        {
                            ThreadPool.QueueUserWorkItem(_ =>
                            {
                                try
                                {
                                    frameForm.Invoke(wrapper, null);
                                }
                                catch (Exception ex)
                                {
                                    capturedException = ex;
                                    try { done.Set(); } catch { }
                                }
                            });
                            dispatched = true;
                        }
                    }
                    catch { }
                }

                if (!dispatched)
                {
                    try
                    {
                        var engine = SystemInstances.Engine;
                        if (engine != null && System != null && System.ui_present)
                        {
                            ThreadPool.QueueUserWorkItem(_ =>
                            {
                                try
                                {
                                    engine.InvokeInPrimaryThread(wrapper, null, false);
                                }
                                catch (Exception ex)
                                {
                                    capturedException = ex;
                                    try { done.Set(); } catch { }
                                }
                            });
                            dispatched = true;
                        }
                    }
                    catch { }
                }

                // 3. Fallback for --noUI headless mode (or early startup before FrameForm handle is created)
                if (!dispatched)
                {
                    lock (_queueLock)
                    {
                        _workQueue.Enqueue(wrapper);
                    }

                    // While waiting, if the main window finishes initializing (e.g. right after --runscript exits),
                    // also wake up and dispatch via mainCtrl so requests never get stuck in _workQueue!
                    int waited = 0;
                    const int stepMs = 100;
                    while (waited < timeoutMs)
                    {
                        if (done.WaitOne(stepMs))
                        {
                            break;
                        }
                        waited += stepMs;

                        var lateCtrl = TryGetMainWinFormsControl();
                        if (lateCtrl != null)
                        {
                            Action dequeued = null;
                            lock (_queueLock)
                            {
                                if (_workQueue.Count > 0)
                                {
                                    dequeued = _workQueue.Dequeue();
                                }
                            }
                            if (dequeued != null)
                            {
                                try
                                {
                                    lateCtrl.BeginInvoke(dequeued);
                                    if (done.WaitOne(Math.Max(1000, timeoutMs - waited)))
                                    {
                                        break;
                                    }
                                }
                                catch { }
                            }
                        }
                    }

                    if (!done.WaitOne(0))
                    {
                        string dialogSuffix = string.Empty;
                        var blockingDialogs = DeviceLogonWatchdog.InspectVisibleDialogs(_primaryWin32ThreadId);
                        if (blockingDialogs.Count > 0)
                        {
                            dialogSuffix = " Blocked by modal dialog(s): " + string.Join("; ", blockingDialogs);
                            WriteToSessionLog($"[TIMEOUT_DIALOG] Primary thread dispatch timed out after {timeoutMs}ms.{dialogSuffix}");
                        }
                        throw new TimeoutException($"Primary thread dispatch timed out after {timeoutMs}ms (UI Present: {System?.ui_present}, Pending Queue: {QueueCount}).{dialogSuffix}");
                    }
                }
                else
                {
                    if (!done.WaitOne(timeoutMs))
                    {
                        string dialogSuffix = string.Empty;
                        var blockingDialogs = DeviceLogonWatchdog.InspectVisibleDialogs(_primaryWin32ThreadId);
                        if (blockingDialogs.Count > 0)
                        {
                            dialogSuffix = " Blocked by modal dialog(s): " + string.Join("; ", blockingDialogs);
                            WriteToSessionLog($"[TIMEOUT_DIALOG] Primary UI thread Invoke timed out after {timeoutMs}ms.{dialogSuffix}");
                        }
                        throw new TimeoutException($"Primary UI thread Invoke timed out after {timeoutMs}ms.{dialogSuffix}");
                    }
                }
            }

            if (capturedException != null)
            {
                ExceptionDispatchInfo.Capture(capturedException).Throw();
            }
            return result;
        }

        public static void RunOnPrimaryThread(Action action, int timeoutMs = 30000)
        {
            RunOnPrimaryThread<object>(() =>
            {
                action();
                return null;
            }, timeoutMs);
        }

        private static System.Reflection.MethodInfo _writeMessageMethod;
        private static object _infoSeverityObj;
        private static readonly object _sessionLogLock = new object();
        private const int DefaultMaxLogSizeMb = 10;
        private const int MinMaxLogSizeMb = 1;
        private const int MaxMaxLogSizeMb = 100;
        private const int DefaultMaxLogFiles = 3;
        private const int MinMaxLogFiles = 1;
        private const int MaxMaxLogFiles = 20;

        public static long? MaxLogSizeBytesOverride { get; set; }

        public static long ResolveMaxLogSizeBytes()
        {
            if (MaxLogSizeBytesOverride.HasValue && MaxLogSizeBytesOverride.Value > 0)
            {
                return MaxLogSizeBytesOverride.Value;
            }

            int mb = DefaultMaxLogSizeMb;
            string env = Environment.GetEnvironmentVariable("CODESYS_MCP_LOG_MAX_MB");
            if (!string.IsNullOrWhiteSpace(env) && int.TryParse(env.Trim(), out int parsed))
            {
                if (parsed < MinMaxLogSizeMb) mb = MinMaxLogSizeMb;
                else if (parsed > MaxMaxLogSizeMb) mb = MaxMaxLogSizeMb;
                else mb = parsed;
            }
            return (long)mb * 1024L * 1024L;
        }

        public static int ResolveMaxLogFiles()
        {
            int count = DefaultMaxLogFiles;
            string env = Environment.GetEnvironmentVariable("CODESYS_MCP_LOG_MAX_FILES");
            if (!string.IsNullOrWhiteSpace(env) && int.TryParse(env.Trim(), out int parsed))
            {
                if (parsed < MinMaxLogFiles) count = MinMaxLogFiles;
                else if (parsed > MaxMaxLogFiles) count = MaxMaxLogFiles;
                else count = parsed;
            }
            return count;
        }

        public static void WriteToSessionLog(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            try
            {
                string logPath = CodesysIdeUiHelper.ResolveSessionLogPath();
                if (string.IsNullOrEmpty(logPath)) return;

                string dir = Path.GetDirectoryName(logPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                lock (_sessionLogLock)
                {
                    RollOverIfNeeded(logPath);

                    string timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                    string prefix = message.StartsWith("[CodesysMcp]") ? "" : "[CodesysMcp] ";
                    string line = $"[{timestamp}] {prefix}{message}\r\n";

                    using (var stream = new FileStream(logPath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite))
                    using (var writer = new StreamWriter(stream, Encoding.UTF8))
                    {
                        writer.Write(line);
                    }
                }
            }
            catch
            {
                // Never let file logging failures affect MCP server operations
            }
        }

        private static void RollOverIfNeeded(string logPath)
        {
            try
            {
                long maxBytes = ResolveMaxLogSizeBytes();
                int maxFiles = ResolveMaxLogFiles();

                if (File.Exists(logPath))
                {
                    var fi = new FileInfo(logPath);
                    if (fi.Length >= maxBytes)
                    {
                        string oldest = logPath + "." + maxFiles;
                        if (File.Exists(oldest))
                        {
                            try { File.Delete(oldest); } catch { }
                        }

                        for (int i = maxFiles - 1; i >= 1; i--)
                        {
                            string src = logPath + "." + i;
                            string dst = logPath + "." + (i + 1);
                            if (File.Exists(src))
                            {
                                if (File.Exists(dst))
                                {
                                    try { File.Delete(dst); } catch { }
                                }
                                try { File.Move(src, dst); } catch { }
                            }
                        }

                        string firstArchive = logPath + ".1";
                        if (File.Exists(firstArchive))
                        {
                            try { File.Delete(firstArchive); } catch { }
                        }
                        File.Move(logPath, firstArchive);

                        string legacyOld = logPath + ".old";
                        if (File.Exists(legacyOld))
                        {
                            try { File.Delete(legacyOld); } catch { }
                        }

                        string dir = Path.GetDirectoryName(logPath);
                        string filePrefix = Path.GetFileName(logPath) + ".";
                        if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                        {
                            foreach (var candidate in Directory.GetFiles(dir, filePrefix + "*"))
                            {
                                string baseName = Path.GetFileName(candidate);
                                if (baseName != null && baseName.StartsWith(filePrefix, StringComparison.OrdinalIgnoreCase))
                                {
                                    string suffix = baseName.Substring(filePrefix.Length);
                                    if (int.TryParse(suffix, out int idx) && idx > maxFiles)
                                    {
                                        try { File.Delete(candidate); } catch { }
                                    }
                                }
                            }
                        }
                    }
                }
            }
            catch
            {
            }
        }

        public static readonly Guid ScriptMessagesCategoryGuid = new Guid("194B48A9-AB51-43ae-B9A9-51D3EDAADDF3");

        private sealed class McpIdeMessage : IMessage
        {
            public McpIdeMessage(string text, Severity severity)
            {
                Text = text ?? string.Empty;
                Severity = severity;
            }

            public int ProjectHandle => 0;
            public Guid ObjectGuid => Guid.Empty;
            public long Position => 0L;
            public short PositionOffset => 0;
            public short Length => 0;
            public string Text { get; }
            public Severity Severity { get; }
        }

        private sealed class McpIdeMessageCategory : IMessageCategory
        {
            public string Text => "CODESYS MCP Server";
            public Icon Icon => null;
        }

        private static readonly McpIdeMessageCategory _mcpFallbackCategory = new McpIdeMessageCategory();

        public static IMessage CreateIdeMessage(string text, Severity severity = Severity.Information)
        {
            return new McpIdeMessage(text, severity);
        }

        public static Guid? ResolveMessageCategoryGuid(ISystem3 sys3, string category)
        {
            string trimmed = (category ?? string.Empty).Trim();
            if (trimmed.Length == 0 ||
                string.Equals(trimmed, "script", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(trimmed, "script message", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(trimmed, "script messages", StringComparison.OrdinalIgnoreCase))
            {
                return ScriptMessagesCategoryGuid;
            }

            if (Guid.TryParse(trimmed, out var parsed))
            {
                return parsed;
            }

            if (sys3 != null)
            {
                try
                {
                    var guids = sys3.get_message_categories(false);
                    if (guids != null)
                    {
                        foreach (var g in guids)
                        {
                            string desc = null;
                            try { desc = sys3.get_message_category_description(g); } catch { }
                            if (!string.IsNullOrEmpty(desc) &&
                                string.Equals(desc.Trim(), trimmed, StringComparison.OrdinalIgnoreCase))
                            {
                                return g;
                            }
                        }

                        if (trimmed.Length >= 3)
                        {
                            foreach (var g in guids)
                            {
                                string desc = null;
                                try { desc = sys3.get_message_category_description(g); } catch { }
                                if (!string.IsNullOrEmpty(desc) &&
                                    desc.IndexOf(trimmed, StringComparison.OrdinalIgnoreCase) >= 0)
                                {
                                    return g;
                                }
                            }
                        }
                    }
                }
                catch { }
            }

            return null;
        }

        public static string FormatScriptMessageText(string severity, string prefix, int number, string text)
        {
            string sev = severity ?? string.Empty;
            string pfx = prefix ?? string.Empty;
            string txt = text ?? string.Empty;
            if (!string.IsNullOrEmpty(pfx) || number != 0)
            {
                return $"[{sev}] {pfx}{number}: {txt}";
            }
            return $"[{sev}] {txt}";
        }

        public static string FormatScriptMessage(IScriptMessage msg)
        {
            if (msg == null) return null;
            return FormatScriptMessageText(msg.severity.ToString(), msg.prefix, (int)(msg.number ?? 0), msg.text);
        }

        private static bool _ideLogDiagLogged;

        private static bool CategoryHasGuid(IMessageCategory cat, Guid targetGuid)
        {
            if (cat == null) return false;
            try
            {
                var t = cat.GetType();
                foreach (var propName in new[] { "Guid", "CategoryGuid", "Id", "TypeGuid" })
                {
                    var p = t.GetProperty(propName);
                    if (p != null && p.PropertyType == typeof(Guid))
                    {
                        var val = (Guid)p.GetValue(cat, null);
                        if (val == targetGuid) return true;
                    }
                }
            }
            catch { }
            return false;
        }

        private static bool TryWriteToMessageStorage(string formattedMessage, Severity severity)
        {
            try
            {
                bool avail = SystemInstances.IsMessageStorageAvailable;
                if (!avail)
                {
                    if (!_ideLogDiagLogged)
                    {
                        _ideLogDiagLogged = true;
                        WriteToSessionLog("[IDE_LOG_DIAG] IsMessageStorageAvailable=False");
                    }
                    return false;
                }
                var storage = SystemInstances.MessageStorageOrNull;
                if (storage == null)
                {
                    if (!_ideLogDiagLogged)
                    {
                        _ideLogDiagLogged = true;
                        WriteToSessionLog("[IDE_LOG_DIAG] MessageStorageOrNull=null");
                    }
                    return false;
                }

                IMessageCategory targetCat = null;
                var cats = storage.Categories;
                int catsCount = cats != null ? cats.Length : 0;
                if (cats != null)
                {
                    foreach (var c in cats)
                    {
                        if (CategoryHasGuid(c, ScriptMessagesCategoryGuid))
                        {
                            targetCat = c;
                            break;
                        }
                    }
                    if (targetCat == null)
                    {
                        foreach (var c in cats)
                        {
                            if (c != null && (string.Equals(c.Text, "Script Messages", StringComparison.OrdinalIgnoreCase) ||
                                              string.Equals(c.Text, "脚本消息", StringComparison.OrdinalIgnoreCase)))
                            {
                                targetCat = c;
                                break;
                            }
                        }
                    }
                    if (targetCat == null)
                    {
                        foreach (var c in cats)
                        {
                            if (c != null && c.Text != null &&
                                (c.Text.IndexOf("Script", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 c.Text.IndexOf("脚本", StringComparison.OrdinalIgnoreCase) >= 0))
                            {
                                targetCat = c;
                                break;
                            }
                        }
                    }
                }

                if (targetCat == null)
                {
                    targetCat = _mcpFallbackCategory;
                }

                storage.AddMessage(targetCat, new McpIdeMessage(formattedMessage, severity));
                if (!_ideLogDiagLogged)
                {
                    _ideLogDiagLogged = true;
                    WriteToSessionLog($"[IDE_LOG_DIAG] AddMessage OK | catsCount={catsCount} | target='{targetCat.Text}' ({targetCat.GetType().FullName})");
                }
                return true;
            }
            catch (Exception ex)
            {
                if (!_ideLogDiagLogged)
                {
                    _ideLogDiagLogged = true;
                    WriteToSessionLog($"[IDE_LOG_DIAG] TryWriteToMessageStorage error: {ex.GetType().Name}: {ex.Message}");
                }
                return false;
            }
        }

        public static Severity ResolveSeverity(int severity)
        {
            if (severity > 0)
            {
                uint sevVal = (uint)severity;
                if (Enum.IsDefined(typeof(Severity), sevVal))
                {
                    return (Severity)sevVal;
                }
            }
            return Severity.Information;
        }

        public static void LogToIde(string message, int severity = 8)
        {
            // 1. Immediately log to unified session debug log (thread-safe, offline/headless safe)
            WriteToSessionLog(message);

            // 2. Dispatch to CODESYS IDE GUI message window if system is present
            if (!HasSystem) return;
            try
            {
                RunOnPrimaryThread(() =>
                {
                    string formatted = "[CodesysMcp] " + message;
                    Severity sev = ResolveSeverity(severity);

                    if (TryWriteToMessageStorage(formatted, sev))
                    {
                        return;
                    }

                    try
                    {
                        if (_rawSystem is ISystem3 sys3)
                        {
                            sys3.write_message(sev, formatted, null);
                            return;
                        }
                    }
                    catch { }

                    try
                    {
                        if (_writeMessageMethod == null && _rawSystem != null)
                        {
                            foreach (var m in _rawSystem.GetType().GetMethods())
                            {
                                if (m.Name == "write_message" && m.GetParameters().Length == 5)
                                {
                                    _writeMessageMethod = m;
                                    var sevType = m.GetParameters()[0].ParameterType;
                                    try
                                    {
                                        _infoSeverityObj = Enum.ToObject(sevType, (uint)severity);
                                    }
                                    catch
                                    {
                                        _infoSeverityObj = Enum.ToObject(sevType, severity);
                                    }
                                    break;
                                }
                            }
                        }

                        if (_writeMessageMethod != null)
                        {
                            var args = new object[] { _infoSeverityObj, formatted, null, 0L, (short)0 };
                            _writeMessageMethod.Invoke(_rawSystem, args);
                        }
                    }
                    catch
                    {
                    }
                }, 2000);
            }
            catch (Exception ex)
            {
                if (!_ideLogDiagLogged)
                {
                    _ideLogDiagLogged = true;
                    WriteToSessionLog($"[IDE_LOG_DIAG] LogToIde outer error: {ex.GetType().Name}: {ex.Message}");
                }
            }
        }

        public static System.Collections.Generic.List<string> GetIdeMessages(string category = null)
        {
            var list = new System.Collections.Generic.List<string>();
            if (!HasSystem) return list;
            return RunOnPrimaryThread(() =>
            {
                try
                {
                    // Primary path: ISystem3.get_message_objects(Guid, Severity) works reliably on SP20 & SP22+
                    // (Avoids legacy ISystem.get_messages(string) which hangs indefinitely on CODESYS 3.5.22.20.)
                    if (_rawSystem is ISystem3 sys3)
                    {
                        Guid? catGuid = ResolveMessageCategoryGuid(sys3, category);
                        var sevMask = (Severity)31;
                        var msgs = catGuid.HasValue
                            ? sys3.get_message_objects(catGuid.Value, sevMask)
                            : sys3.get_message_objects(category, sevMask);
                        if (msgs != null)
                        {
                            foreach (var m in msgs)
                            {
                                string formatted = FormatScriptMessage(m);
                                if (formatted != null) list.Add(formatted);
                            }
                        }
                        return list;
                    }

                    // Secondary fallback for legacy hosts or unit-test mocks without ISystem3
                    Guid? fallbackGuid = ResolveMessageCategoryGuid(null, category);
                    if (fallbackGuid.HasValue)
                    {
                        var mGuid = _rawSystem.GetType().GetMethod("get_messages", new Type[] { typeof(Guid) });
                        if (mGuid != null)
                        {
                            var res = mGuid.Invoke(_rawSystem, new object[] { fallbackGuid.Value }) as System.Collections.IEnumerable;
                            if (res != null)
                            {
                                foreach (var item in res)
                                {
                                    if (item != null) list.Add(item.ToString());
                                }
                            }
                            return list;
                        }
                    }

                    string catStr = fallbackGuid.HasValue ? fallbackGuid.Value.ToString("B") : category;
                    var mStr = _rawSystem.GetType().GetMethod("get_messages", new Type[] { typeof(string) });
                    if (mStr != null)
                    {
                        var res = mStr.Invoke(_rawSystem, new object[] { catStr }) as System.Collections.IEnumerable;
                        if (res != null)
                        {
                            foreach (var item in res)
                            {
                                if (item != null) list.Add(item.ToString());
                            }
                        }
                    }
                }
                catch { }
                return list;
            });
        }
    }
}
