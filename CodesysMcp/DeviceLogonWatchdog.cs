using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace CodesysMcp
{
    public sealed class DeviceLogonWatchdog : IDisposable
    {
        private readonly int _targetThreadId;
        private readonly string _username;
        private readonly string _password;
        private readonly bool _confirmGenericPrompts;
        private readonly Func<string, bool> _confirmTextFilter;
        private readonly bool _cancelLogonWithoutCredentials;
        private readonly Thread _watchThread;
        private volatile bool _stopRequested;
        private bool _dialogHandled;
        private volatile bool _logonDialogCancelledDueToMissingCredentials;

        public bool DialogHandled => _dialogHandled;
        public bool LogonDialogCancelledDueToMissingCredentials => _logonDialogCancelledDueToMissingCredentials;

        private delegate bool EnumThreadWndProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool EnumThreadWindows(int dwThreadId, EnumThreadWndProc lpfn, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool EnumChildWindows(IntPtr hWndParent, EnumThreadWndProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern int GetDlgCtrlID(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter, string lpszClass, string lpszWindow);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessage(IntPtr hWnd, uint Msg, IntPtr wParam, string lParam);

        [DllImport("user32.dll")]
        private static extern IntPtr PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll")]
        public static extern int GetCurrentThreadId();

        private const uint WM_SETTEXT = 0x000C;
        private const uint WM_COMMAND = 0x0111;
        private const uint BM_CLICK = 0x00F5;
        private const int IDOK = 1;
        private const int IDCANCEL = 2;
        private const int IDYES = 6;
        private const int IDNO = 7;
        private static int _postFailureSweepGeneration = 0;

        public DeviceLogonWatchdog(
            int targetThreadId,
            string username,
            string password,
            bool confirmGenericPrompts = false,
            Func<string, bool> confirmTextFilter = null,
            bool cancelLogonWithoutCredentials = false)
        {
            _targetThreadId = targetThreadId;
            _username = username ?? "admin";
            _password = password ?? string.Empty;
            _confirmGenericPrompts = confirmGenericPrompts;
            _confirmTextFilter = confirmTextFilter;
            _cancelLogonWithoutCredentials = cancelLogonWithoutCredentials;

            _watchThread = new Thread(WatchLoop)
            {
                IsBackground = true,
                Name = confirmGenericPrompts ? "CodesysPromptConfirmWatchdog" : "CodesysDeviceLogonWatchdog"
            };
            _watchThread.Start();
        }

        public static bool IsDeviceLogonTitle(string title)
        {
            if (string.IsNullOrEmpty(title)) return false;
            return title.IndexOf("Device User Logon", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   title.IndexOf("Device User Login", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   title.IndexOf("User Logon", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   title.IndexOf("User Login", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   ((title.IndexOf("Logon", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     title.IndexOf("Login", StringComparison.OrdinalIgnoreCase) >= 0) &&
                    title.IndexOf("Device", StringComparison.OrdinalIgnoreCase) >= 0) ||
                   title.IndexOf("设备用户登录", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   title.IndexOf("Gerätebenutzer", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static bool IsConfirmPromptDialog(string className, string title)
        {
            if (string.IsNullOrEmpty(className)) return false;
            bool isDialogClass = string.Equals(className, "#32770", StringComparison.OrdinalIgnoreCase) ||
                                 className.StartsWith("WindowsForms10.Window", StringComparison.OrdinalIgnoreCase);
            return isDialogClass &&
                   string.Equals((title ?? string.Empty).Trim(), "CODESYS", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsSafeOpenProjectPromptText(string dialogText)
        {
            if (string.IsNullOrWhiteSpace(dialogText)) return false;
            return dialogText.IndexOf("upgrade the storage format", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   dialogText.IndexOf("update the storage format", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   dialogText.IndexOf("Speicherformat", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static string FormatModalDialogSummary(string className, string title, IEnumerable<string> staticTexts, IEnumerable<string> buttonCaptions)
        {
            var normalizedTexts = new List<string>();
            if (staticTexts != null)
            {
                foreach (var t in staticTexts)
                {
                    if (string.IsNullOrWhiteSpace(t)) continue;
                    string clean = t.Replace("\r", " ").Replace("\n", " ").Trim();
                    while (clean.Contains("  ")) clean = clean.Replace("  ", " ");
                    if (!string.IsNullOrEmpty(clean)) normalizedTexts.Add(clean);
                }
            }

            string summaryText = string.Join(" | ", normalizedTexts);
            if (summaryText.Length > 300)
            {
                summaryText = summaryText.Substring(0, 300) + "...";
            }

            var buttons = new List<string>();
            if (buttonCaptions != null)
            {
                foreach (var b in buttonCaptions)
                {
                    if (!string.IsNullOrWhiteSpace(b)) buttons.Add(b.Trim());
                }
            }

            return $"Dialog(class='{className ?? string.Empty}', title='{title ?? string.Empty}', text='{summaryText}', buttons=[{string.Join(", ", buttons)}])";
        }

        public static bool IsInspectableModalDialog(string className, string title)
        {
            return string.Equals(className, "#32770", StringComparison.OrdinalIgnoreCase) ||
                   IsDeviceLogonTitle(title) ||
                   IsConfirmPromptDialog(className, title);
        }

        public static bool IsDismissButtonCaption(string caption)
        {
            if (string.IsNullOrWhiteSpace(caption)) return false;
            string s = caption.Replace("&", string.Empty).Trim();
            if (s.Length >= 4 && s[s.Length - 1] == ')' && s[s.Length - 3] == '(' && char.IsLetter(s[s.Length - 2]))
            {
                s = s.Substring(0, s.Length - 3).Trim();
            }
            return string.Equals(s, "Cancel", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(s, "取消", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(s, "No", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(s, "否", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(s, "Close", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(s, "关闭", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(s, "Abort", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(s, "中止", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsLoginFatalErrorText(string dialogText)
        {
            if (string.IsNullOrWhiteSpace(dialogText)) return false;
            if (CodesysOnlineHelper.IsAuthenticationFailureMessage(dialogText)) return true;

            string[] keywords =
            {
                "No connection to the device",
                "Unable to connect",
                "Login failed",
                "未连接到设备",
                "无法连接到设备",
                "Keine Verbindung zum Gerät",
                "Verbindung fehlgeschlagen"
            };
            foreach (var kw in keywords)
            {
                if (dialogText.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        public static bool IsSafeAutoDismissErrorDialog(string title, string staticText, IEnumerable<string> buttonCaptions)
        {
            if (IsDeviceLogonTitle(title)) return true;
            if (!string.Equals((title ?? string.Empty).Trim(), "CODESYS", StringComparison.OrdinalIgnoreCase))
                return false;

            var buttons = new List<string>();
            if (buttonCaptions != null)
            {
                foreach (var b in buttonCaptions)
                {
                    if (!string.IsNullOrWhiteSpace(b)) buttons.Add(b.Trim());
                }
            }

            if (buttons.Count == 1 && (IsConfirmButtonCaption(buttons[0]) || IsDismissButtonCaption(buttons[0])))
                return true;

            if (IsLoginFatalErrorText(staticText))
                return true;

            return false;
        }

        public static List<string> InspectVisibleDialogs(int win32ThreadId)
        {
            var results = new List<string>();
            if (win32ThreadId == 0) return results;

            try
            {
                EnumThreadWindows(win32ThreadId, (hWnd, lParam) =>
                {
                    if (!IsWindowVisible(hWnd)) return true;

                    var sbClass = new StringBuilder(64);
                    GetClassName(hWnd, sbClass, 64);
                    string cls = sbClass.ToString();

                    var sbTitle = new StringBuilder(256);
                    GetWindowText(hWnd, sbTitle, 256);
                    string title = sbTitle.ToString();

                    if (!IsInspectableModalDialog(cls, title))
                        return true;

                    var staticTexts = new List<string>();
                    var buttonCaptions = new List<string>();
                    EnumChildWindows(hWnd, (ch, lp) =>
                    {
                        var cbClass = new StringBuilder(64);
                        GetClassName(ch, cbClass, 64);
                        string chCls = cbClass.ToString();

                        var cbText = new StringBuilder(512);
                        GetWindowText(ch, cbText, 512);
                        string chText = (cbText.ToString() ?? string.Empty).Trim();

                        if (chCls.IndexOf("STATIC", StringComparison.OrdinalIgnoreCase) >= 0 && !string.IsNullOrEmpty(chText))
                        {
                            staticTexts.Add(chText);
                        }
                        else if (chCls.IndexOf("BUTTON", StringComparison.OrdinalIgnoreCase) >= 0 && !string.IsNullOrEmpty(chText))
                        {
                            buttonCaptions.Add(chText);
                        }
                        return true;
                    }, IntPtr.Zero);

                    results.Add(FormatModalDialogSummary(cls, title, staticTexts, buttonCaptions));
                    return true;
                }, IntPtr.Zero);
            }
            catch
            {
            }

            return results;
        }

        public static List<string> InspectAndDismissLoginErrorDialogs(int win32ThreadId)
        {
            var results = new List<string>();
            if (win32ThreadId == 0) return results;

            try
            {
                EnumThreadWindows(win32ThreadId, (hWnd, lParam) =>
                {
                    if (!IsWindowVisible(hWnd)) return true;

                    var sbClass = new StringBuilder(64);
                    GetClassName(hWnd, sbClass, 64);
                    string cls = sbClass.ToString();

                    var sbTitle = new StringBuilder(256);
                    GetWindowText(hWnd, sbTitle, 256);
                    string title = sbTitle.ToString();

                    if (!IsInspectableModalDialog(cls, title))
                        return true;

                    var staticTexts = new List<string>();
                    var buttonCaptions = new List<string>();
                    var buttonInfos = new List<Tuple<IntPtr, int, string, bool>>();

                    EnumChildWindows(hWnd, (ch, lp) =>
                    {
                        var cbClass = new StringBuilder(64);
                        GetClassName(ch, cbClass, 64);
                        string chCls = cbClass.ToString();

                        var cbText = new StringBuilder(512);
                        GetWindowText(ch, cbText, 512);
                        string chText = (cbText.ToString() ?? string.Empty).Trim();

                        if (chCls.IndexOf("STATIC", StringComparison.OrdinalIgnoreCase) >= 0 && !string.IsNullOrEmpty(chText))
                        {
                            staticTexts.Add(chText);
                        }
                        else if (chCls.IndexOf("BUTTON", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            int id = GetDlgCtrlID(ch);
                            bool visible = IsWindowVisible(ch);
                            if (!string.IsNullOrEmpty(chText))
                            {
                                buttonCaptions.Add(chText);
                            }
                            buttonInfos.Add(Tuple.Create(ch, id, chText, visible));
                        }
                        return true;
                    }, IntPtr.Zero);

                    string summary = FormatModalDialogSummary(cls, title, staticTexts, buttonCaptions);
                    results.Add(summary);

                    string combinedStatic = string.Join(" | ", staticTexts);
                    if (IsSafeAutoDismissErrorDialog(title, combinedStatic, buttonCaptions))
                    {
                        bool isLogon = IsDeviceLogonTitle(title);
                        bool isSingleButton = buttonCaptions.Count == 1;
                        IntPtr chosenHandle = IntPtr.Zero;
                        string chosenDesc = null;

                        // Prefer Cancel/No/Close dismiss button first (especially for Device User Logon or multi-button dialogs)
                        foreach (var btn in buttonInfos)
                        {
                            if (!btn.Item4) continue;
                            if (IsDismissButtonCaption(btn.Item3) || btn.Item2 == IDCANCEL || btn.Item2 == IDNO)
                            {
                                chosenHandle = btn.Item1;
                                chosenDesc = $"ID={btn.Item2} '{btn.Item3}'";
                                break;
                            }
                        }

                        // Fallback to OK/confirm button only for single-button alerts or non-logon fatal error boxes without a dismiss button
                        if (chosenHandle == IntPtr.Zero && (isSingleButton || !isLogon))
                        {
                            foreach (var btn in buttonInfos)
                            {
                                if (!btn.Item4) continue;
                                if (IsConfirmButtonCaption(btn.Item3) || btn.Item2 == IDOK)
                                {
                                    chosenHandle = btn.Item1;
                                    chosenDesc = $"ID={btn.Item2} '{btn.Item3}'";
                                    break;
                                }
                            }
                        }

                        if (chosenHandle != IntPtr.Zero)
                        {
                            PostMessage(chosenHandle, BM_CLICK, IntPtr.Zero, IntPtr.Zero);
                        }
                        else if (isLogon || !isSingleButton)
                        {
                            chosenDesc = "Fallback(WM_COMMAND IDCANCEL)";
                            PostMessage(hWnd, WM_COMMAND, new IntPtr(IDCANCEL), IntPtr.Zero);
                        }
                        else
                        {
                            chosenDesc = "Fallback(WM_COMMAND IDOK)";
                            PostMessage(hWnd, WM_COMMAND, new IntPtr(IDOK), IntPtr.Zero);
                        }

                        CodesysContext.WriteToSessionLog(
                            $"[WATCHDOG] Dismissed post-failure modal dialog '{title}' on UI Thread {win32ThreadId}: {summary} Chosen={chosenDesc}");
                    }
                    else
                    {
                        CodesysContext.WriteToSessionLog(
                            $"[WATCHDOG] Detected lingering modal dialog '{title}' on UI Thread {win32ThreadId} (not auto-dismissed): {summary}");
                    }

                    return true;
                }, IntPtr.Zero);
            }
            catch
            {
            }

            return results;
        }

        public static void CancelPostFailureErrorSweep()
        {
            Interlocked.Increment(ref _postFailureSweepGeneration);
        }

        public static void StartPostFailureErrorSweep(int win32ThreadId, int durationMs = 1500)
        {
            if (win32ThreadId == 0 || durationMs <= 0) return;
            int myGen = Interlocked.Increment(ref _postFailureSweepGeneration);

            var sweepThread = new Thread(() =>
            {
                const int stepMs = 100;
                int elapsed = 0;
                while (elapsed < durationMs && Volatile.Read(ref _postFailureSweepGeneration) == myGen)
                {
                    try
                    {
                        InspectAndDismissLoginErrorDialogs(win32ThreadId);
                    }
                    catch { }

                    Thread.Sleep(stepMs);
                    elapsed += stepMs;
                }
            })
            {
                IsBackground = true,
                Name = "CodesysPostFailureModalSweep"
            };
            sweepThread.Start();
        }

        public static bool IsConfirmButtonCaption(string caption)
        {
            if (string.IsNullOrWhiteSpace(caption)) return false;
            string s = caption.Replace("&", string.Empty).Trim();
            if (s.Length >= 4 && s[s.Length - 1] == ')' && s[s.Length - 3] == '(' && char.IsLetter(s[s.Length - 2]))
            {
                s = s.Substring(0, s.Length - 3).Trim();
            }
            return string.Equals(s, "确定", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(s, "OK", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(s, "是", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(s, "YES", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(s, "继续", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(s, "CONTINUE", StringComparison.OrdinalIgnoreCase);
        }

        private void WatchLoop()
        {
            int elapsedMs = 0;
            const int pollIntervalMs = 150;
            int maxWaitMs = _confirmGenericPrompts ? 110000 : 15000;

            while (!_stopRequested && elapsedMs < maxWaitMs)
            {
                bool handledInPass = false;
                try
                {
                    EnumThreadWindows(_targetThreadId, (hWnd, lParam) =>
                    {
                        if (!IsWindowVisible(hWnd)) return true;

                        var sbTitle = new StringBuilder(256);
                        GetWindowText(hWnd, sbTitle, 256);
                        string title = sbTitle.ToString();

                        if (IsDeviceLogonTitle(title))
                        {
                            HandleDialog(hWnd, title);
                            handledInPass = true;
                            return false;
                        }

                        if (_confirmGenericPrompts)
                        {
                            var sbClass = new StringBuilder(64);
                            GetClassName(hWnd, sbClass, 64);
                            if (IsConfirmPromptDialog(sbClass.ToString(), title))
                            {
                                HandleConfirmDialog(hWnd, title);
                                handledInPass = true;
                                return false;
                            }
                        }
                        return true;
                    }, IntPtr.Zero);

                    if (_dialogHandled && !_confirmGenericPrompts) break;
                }
                catch
                {
                }

                int sleepMs = handledInPass ? 500 : pollIntervalMs;
                Thread.Sleep(sleepMs);
                elapsedMs += sleepMs;
            }
        }

        private void HandleConfirmDialog(IntPtr hWnd, string title)
        {
            try
            {
                var staticTexts = new List<string>();
                var buttons = new List<string>();
                IntPtr hBtn = IntPtr.Zero;
                string chosenDesc = "Fallback(WM_COMMAND IDYES+IDOK)";

                EnumChildWindows(hWnd, (ch, lParam) =>
                {
                    var sbClass = new StringBuilder(64);
                    GetClassName(ch, sbClass, 64);
                    string cls = sbClass.ToString();

                    var sbText = new StringBuilder(512);
                    GetWindowText(ch, sbText, 512);
                    string text = (sbText.ToString() ?? string.Empty).Trim();

                    if (cls.IndexOf("STATIC", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        if (!string.IsNullOrEmpty(text))
                        {
                            staticTexts.Add(text.Replace("\r", " ").Replace("\n", " "));
                        }
                    }
                    else if (cls.IndexOf("BUTTON", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        int id = GetDlgCtrlID(ch);
                        buttons.Add($"ID={id} '{text}'");
                        if (hBtn == IntPtr.Zero && IsWindowVisible(ch) &&
                            (IsConfirmButtonCaption(text) || id == IDYES || id == IDOK))
                        {
                            hBtn = ch;
                            chosenDesc = $"ID={id} '{text}'";
                        }
                    }
                    return true;
                }, IntPtr.Zero);

                string staticSummary = string.Join(" | ", staticTexts);
                if (staticSummary.Length > 200)
                {
                    staticSummary = staticSummary.Substring(0, 200) + "...";
                }

                if (_confirmTextFilter != null && !_confirmTextFilter(staticSummary))
                {
                    CodesysContext.WriteToSessionLog(
                        $"[WATCHDOG] Skipping non-matching modal dialog '{title}' on UI Thread {_targetThreadId}. " +
                        $"Static='{staticSummary}' Buttons=[{string.Join(", ", buttons)}]");
                    return;
                }

                _dialogHandled = true;
                CodesysContext.WriteToSessionLog(
                    $"[WATCHDOG] Auto-confirming CODESYS modal dialog '{title}' on UI Thread {_targetThreadId}. " +
                    $"Static='{staticSummary}' Buttons=[{string.Join(", ", buttons)}] Chosen={chosenDesc}");

                if (hBtn != IntPtr.Zero)
                {
                    PostMessage(hBtn, BM_CLICK, IntPtr.Zero, IntPtr.Zero);
                }
                else
                {
                    PostMessage(hWnd, WM_COMMAND, new IntPtr(IDYES), IntPtr.Zero);
                    PostMessage(hWnd, WM_COMMAND, new IntPtr(IDOK), IntPtr.Zero);
                }
            }
            catch (Exception ex)
            {
                CodesysContext.WriteToSessionLog($"[WATCHDOG] Error auto-confirming dialog '{title}': {ex.Message}");
            }
        }

        private void HandleDialog(IntPtr hWnd, string title)
        {
            _dialogHandled = true;
            CodesysContext.WriteToSessionLog($"[WATCHDOG] Detected modal dialog '{title}' on UI Thread {_targetThreadId}. Intercepting...");

            try
            {
                if (_cancelLogonWithoutCredentials)
                {
                    _logonDialogCancelledDueToMissingCredentials = true;
                    CodesysContext.WriteToSessionLog(
                        $"[WATCHDOG] Detected modal dialog '{title}' while no explicit/env credentials were provided; dismissing via Cancel to avoid poisoning credentials or blocking UI.");

                    IntPtr hDismiss = FindWindowEx(hWnd, IntPtr.Zero, "Button", "Cancel");
                    if (hDismiss == IntPtr.Zero)
                    {
                        hDismiss = FindWindowEx(hWnd, IntPtr.Zero, "Button", "取消");
                    }
                    if (hDismiss == IntPtr.Zero)
                    {
                        EnumChildWindows(hWnd, (ch, lParam) =>
                        {
                            var sbClass = new StringBuilder(64);
                            GetClassName(ch, sbClass, 64);
                            if (sbClass.ToString().IndexOf("BUTTON", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                var sbText = new StringBuilder(256);
                                GetWindowText(ch, sbText, 256);
                                if (IsDismissButtonCaption(sbText.ToString()))
                                {
                                    hDismiss = ch;
                                    return false;
                                }
                            }
                            return true;
                        }, IntPtr.Zero);
                    }

                    if (hDismiss != IntPtr.Zero)
                    {
                        PostMessage(hDismiss, BM_CLICK, IntPtr.Zero, IntPtr.Zero);
                    }
                    else
                    {
                        PostMessage(hWnd, WM_COMMAND, new IntPtr(IDCANCEL), IntPtr.Zero);
                    }
                    return;
                }

                IntPtr hUser = FindWindowEx(hWnd, IntPtr.Zero, "Edit", null);
                IntPtr hPass = hUser != IntPtr.Zero ? FindWindowEx(hWnd, hUser, "Edit", null) : IntPtr.Zero;

                if (hUser != IntPtr.Zero && !string.IsNullOrEmpty(_username))
                {
                    SendMessage(hUser, WM_SETTEXT, IntPtr.Zero, _username);
                }

                if (hPass != IntPtr.Zero && !string.IsNullOrEmpty(_password))
                {
                    SendMessage(hPass, WM_SETTEXT, IntPtr.Zero, _password);
                }

                IntPtr hOk = FindWindowEx(hWnd, IntPtr.Zero, "Button", "OK");
                if (hOk != IntPtr.Zero)
                {
                    PostMessage(hOk, BM_CLICK, IntPtr.Zero, IntPtr.Zero);
                }
                else
                {
                    PostMessage(hWnd, WM_COMMAND, new IntPtr(IDOK), IntPtr.Zero);
                }

                CodesysContext.WriteToSessionLog($"[WATCHDOG] Auto-submitted credentials (user='{_username}') to dialog '{title}'.");

                Thread.Sleep(1000);
                if (IsWindowVisible(hWnd))
                {
                    CodesysContext.WriteToSessionLog($"[WATCHDOG] Dialog '{title}' did not close after submit. Dismissing via Cancel to unfreeze primary thread.");
                    IntPtr hCancel = FindWindowEx(hWnd, IntPtr.Zero, "Button", "Cancel");
                    if (hCancel != IntPtr.Zero)
                    {
                        PostMessage(hCancel, BM_CLICK, IntPtr.Zero, IntPtr.Zero);
                    }
                    else
                    {
                        PostMessage(hWnd, WM_COMMAND, new IntPtr(IDCANCEL), IntPtr.Zero);
                    }
                }
            }
            catch (Exception ex)
            {
                CodesysContext.WriteToSessionLog($"[WATCHDOG] Error handling dialog '{title}': {ex.Message}");
            }
        }

        public void Dispose()
        {
            _stopRequested = true;
            try
            {
                if (_watchThread != null && _watchThread.IsAlive)
                {
                    _watchThread.Join(200);
                }
            }
            catch { }
        }
    }
}
