using System;
using CodesysMcp;

namespace CodesysMcpTests
{
    public class DeviceLogonCredentialTests
    {
        [TestMethod]
        public void TestResolveDeviceCredentials_DefaultsToAdminEmptyPassword()
        {
            string origUser = Environment.GetEnvironmentVariable("CODESYS_DEVICE_USER");
            string origPass = Environment.GetEnvironmentVariable("CODESYS_DEVICE_PASSWORD");
            Environment.SetEnvironmentVariable("CODESYS_DEVICE_USER", null);
            Environment.SetEnvironmentVariable("CODESYS_DEVICE_PASSWORD", null);

            try
            {
                var creds = CodesysOnlineHelper.ResolveDeviceCredentials(null, null);
                Assert.IsNotNull(creds);
                Assert.AreEqual("admin", creds.Username, "Default username should be 'admin'");
                Assert.AreEqual(string.Empty, creds.Password, "Default password should be empty when not configured");
                Assert.AreEqual("Default", creds.Source);
            }
            finally
            {
                Environment.SetEnvironmentVariable("CODESYS_DEVICE_USER", origUser);
                Environment.SetEnvironmentVariable("CODESYS_DEVICE_PASSWORD", origPass);
            }
        }

        [TestMethod]
        public void TestResolveDeviceCredentials_RespectsEnvironmentVariables()
        {
            string origUser = Environment.GetEnvironmentVariable("CODESYS_DEVICE_USER");
            string origPass = Environment.GetEnvironmentVariable("CODESYS_DEVICE_PASSWORD");

            try
            {
                Environment.SetEnvironmentVariable("CODESYS_DEVICE_USER", "operator_env");
                Environment.SetEnvironmentVariable("CODESYS_DEVICE_PASSWORD", "Pass999");

                var creds = CodesysOnlineHelper.ResolveDeviceCredentials(null, null);
                Assert.IsNotNull(creds);
                Assert.AreEqual("operator_env", creds.Username);
                Assert.AreEqual("Pass999", creds.Password);
                Assert.AreEqual("Environment", creds.Source);
            }
            finally
            {
                Environment.SetEnvironmentVariable("CODESYS_DEVICE_USER", origUser);
                Environment.SetEnvironmentVariable("CODESYS_DEVICE_PASSWORD", origPass);
            }
        }

        [TestMethod]
        public void TestResolveDeviceCredentials_ExplicitArgumentsOverride()
        {
            string origUser = Environment.GetEnvironmentVariable("CODESYS_DEVICE_USER");
            string origPass = Environment.GetEnvironmentVariable("CODESYS_DEVICE_PASSWORD");

            try
            {
                Environment.SetEnvironmentVariable("CODESYS_DEVICE_USER", "env_user");
                Environment.SetEnvironmentVariable("CODESYS_DEVICE_PASSWORD", "env_pass");

                var creds = CodesysOnlineHelper.ResolveDeviceCredentials("explicit_user", "explicit_pass");
                Assert.IsNotNull(creds);
                Assert.AreEqual("explicit_user", creds.Username);
                Assert.AreEqual("explicit_pass", creds.Password);
                Assert.AreEqual("Explicit", creds.Source);
            }
            finally
            {
                Environment.SetEnvironmentVariable("CODESYS_DEVICE_USER", origUser);
                Environment.SetEnvironmentVariable("CODESYS_DEVICE_PASSWORD", origPass);
            }
        }

        [TestMethod]
        public void TestResolveDeviceCredentials_PartialExplicitFallsBackPerField()
        {
            string origUser = Environment.GetEnvironmentVariable("CODESYS_DEVICE_USER");
            string origPass = Environment.GetEnvironmentVariable("CODESYS_DEVICE_PASSWORD");

            try
            {
                Environment.SetEnvironmentVariable("CODESYS_DEVICE_USER", "env_user");
                Environment.SetEnvironmentVariable("CODESYS_DEVICE_PASSWORD", "env_secret");

                var userOnly = CodesysOnlineHelper.ResolveDeviceCredentials("explicit_user", null);
                Assert.AreEqual("explicit_user", userOnly.Username);
                Assert.AreEqual("env_secret", userOnly.Password);
                Assert.AreEqual("Explicit", userOnly.Source);

                var passOnly = CodesysOnlineHelper.ResolveDeviceCredentials(null, "explicit_pass");
                Assert.AreEqual("env_user", passOnly.Username);
                Assert.AreEqual("explicit_pass", passOnly.Password);
                Assert.AreEqual("Explicit", passOnly.Source);

                var explicitEmptyPass = CodesysOnlineHelper.ResolveDeviceCredentials("explicit_user", "");
                Assert.AreEqual("explicit_user", explicitEmptyPass.Username);
                Assert.AreEqual(string.Empty, explicitEmptyPass.Password, "Explicit empty password must override env var.");
                Assert.AreEqual("Explicit", explicitEmptyPass.Source);
            }
            finally
            {
                Environment.SetEnvironmentVariable("CODESYS_DEVICE_USER", origUser);
                Environment.SetEnvironmentVariable("CODESYS_DEVICE_PASSWORD", origPass);
            }
        }

        [TestMethod]
        public void TestWatchdogMatchesDeviceLogonDialog()
        {
            Assert.IsTrue(DeviceLogonWatchdog.IsDeviceLogonTitle("Device User Logon"));
            Assert.IsTrue(DeviceLogonWatchdog.IsDeviceLogonTitle("device user logon"));
            Assert.IsTrue(DeviceLogonWatchdog.IsDeviceLogonTitle("Device Logon"));
            Assert.IsTrue(DeviceLogonWatchdog.IsDeviceLogonTitle("User Logon (Device)"));
            Assert.IsTrue(DeviceLogonWatchdog.IsDeviceLogonTitle("Device User Login"));
            Assert.IsTrue(DeviceLogonWatchdog.IsDeviceLogonTitle("User Login (Device)"));
            Assert.IsTrue(DeviceLogonWatchdog.IsDeviceLogonTitle("设备用户登录"));
            Assert.IsTrue(DeviceLogonWatchdog.IsDeviceLogonTitle("Gerätebenutzeranmeldung"));
            Assert.IsFalse(DeviceLogonWatchdog.IsDeviceLogonTitle("CODESYS MCP Server Diagnostics"));
            Assert.IsFalse(DeviceLogonWatchdog.IsDeviceLogonTitle("MainForm"));
            Assert.IsFalse(DeviceLogonWatchdog.IsDeviceLogonTitle(""));
            Assert.IsFalse(DeviceLogonWatchdog.IsDeviceLogonTitle(null));

            Assert.IsTrue(DeviceLogonWatchdog.IsConfirmPromptDialog("#32770", "CODESYS"));
            Assert.IsTrue(DeviceLogonWatchdog.IsConfirmPromptDialog("WindowsForms10.Window.8.app.0.13965fa_r6_ad1", "CODESYS"));
            Assert.IsFalse(DeviceLogonWatchdog.IsConfirmPromptDialog("#32770", "Other App"));
            Assert.IsFalse(DeviceLogonWatchdog.IsConfirmPromptDialog("WindowsForms10.Window.8.app.0.13965fa_r6_ad1", "CounterVisuDemo.project - CODESYS V3.5 SP22 Patch 2"));
        }

        [TestMethod]
        public void TestWatchdogConfirmButtonCaptionMatching()
        {
            Assert.IsTrue(DeviceLogonWatchdog.IsConfirmButtonCaption("是(&Y)"));
            Assert.IsTrue(DeviceLogonWatchdog.IsConfirmButtonCaption("&Yes"));
            Assert.IsTrue(DeviceLogonWatchdog.IsConfirmButtonCaption("Yes"));
            Assert.IsTrue(DeviceLogonWatchdog.IsConfirmButtonCaption("确定"));
            Assert.IsTrue(DeviceLogonWatchdog.IsConfirmButtonCaption("确定(&O)"));
            Assert.IsTrue(DeviceLogonWatchdog.IsConfirmButtonCaption("OK"));
            Assert.IsTrue(DeviceLogonWatchdog.IsConfirmButtonCaption("&OK"));
            Assert.IsFalse(DeviceLogonWatchdog.IsConfirmButtonCaption("否(&N)"));
            Assert.IsFalse(DeviceLogonWatchdog.IsConfirmButtonCaption("No"));
            Assert.IsFalse(DeviceLogonWatchdog.IsConfirmButtonCaption("Cancel"));
            Assert.IsFalse(DeviceLogonWatchdog.IsConfirmButtonCaption("取消"));
            Assert.IsFalse(CodesysMcp.DeviceLogonWatchdog.IsConfirmButtonCaption(""));
            Assert.IsFalse(CodesysMcp.DeviceLogonWatchdog.IsConfirmButtonCaption(null));
        }

        [TestMethod]
        public void TestIsSafeOpenProjectPromptText()
        {
            Assert.IsTrue(DeviceLogonWatchdog.IsSafeOpenProjectPromptText(
                "Do you want to upgrade the storage format to 'CODESYS V3.5 SP22 Patch 2' for this project?"));
            Assert.IsTrue(DeviceLogonWatchdog.IsSafeOpenProjectPromptText(
                "Möchten Sie das Speicherformat aktualisieren?"));
            Assert.IsTrue(DeviceLogonWatchdog.IsSafeOpenProjectPromptText(
                "Please update the storage format for this project."));
            Assert.IsFalse(DeviceLogonWatchdog.IsSafeOpenProjectPromptText(
                "The project was created with a newer version of CODESYS."));
            Assert.IsFalse(DeviceLogonWatchdog.IsSafeOpenProjectPromptText(""));
            Assert.IsFalse(DeviceLogonWatchdog.IsSafeOpenProjectPromptText(null));
        }

        [TestMethod]
        public void TestFormatModalDialogSummary()
        {
            string longText = new string('A', 350);
            string summary = DeviceLogonWatchdog.FormatModalDialogSummary(
                "#32770",
                "CODESYS",
                new[] { "Line 1\r\n  Line 2", "", longText },
                new[] { "是(&Y)", "否(&N)", "取消" });

            Assert.IsTrue(summary.Contains("class='#32770'"));
            Assert.IsTrue(summary.Contains("title='CODESYS'"));
            Assert.IsTrue(summary.Contains("Line 1 Line 2"));
            Assert.IsTrue(summary.Contains("..."));
            Assert.IsTrue(summary.Contains("buttons=[是(&Y), 否(&N), 取消]"));
        }

        [TestMethod]
        public void TestInspectVisibleDialogsSafeOnZeroThreadId()
        {
            var dialogs = DeviceLogonWatchdog.InspectVisibleDialogs(0);
            Assert.IsNotNull(dialogs);
            Assert.AreEqual(0, dialogs.Count);
        }

        [TestMethod]
        public void TestIsInspectableModalDialog()
        {
            Assert.IsTrue(DeviceLogonWatchdog.IsInspectableModalDialog("#32770", "CODESYS"));
            Assert.IsTrue(DeviceLogonWatchdog.IsInspectableModalDialog("WindowsForms10.Window.8.app.0.13965fa_r6_ad1", "Device User Logon"));
            Assert.IsTrue(DeviceLogonWatchdog.IsInspectableModalDialog("WindowsForms10.Window.8.app.0.13965fa_r6_ad1", "CODESYS"));
            Assert.IsFalse(DeviceLogonWatchdog.IsInspectableModalDialog("WindowsForms10.Window.8.app.0.13965fa_r6_ad1", "WaferPinLifter.project - CODESYS V3.5 SP22 Patch 2"));
            Assert.IsFalse(DeviceLogonWatchdog.IsInspectableModalDialog("Edit", "CODESYS"));
            Assert.IsFalse(DeviceLogonWatchdog.IsInspectableModalDialog("WindowsForms10.Window.8.app.0.13965fa_r6_ad1", "Other Dialog"));
        }

        [TestMethod]
        public void TestIsDismissButtonCaptionAndSafeAutoDismissErrorDialog()
        {
            Assert.IsTrue(DeviceLogonWatchdog.IsDismissButtonCaption("Cancel"));
            Assert.IsTrue(DeviceLogonWatchdog.IsDismissButtonCaption("&Cancel"));
            Assert.IsTrue(DeviceLogonWatchdog.IsDismissButtonCaption("取消"));
            Assert.IsTrue(DeviceLogonWatchdog.IsDismissButtonCaption("取消(&C)"));
            Assert.IsTrue(DeviceLogonWatchdog.IsDismissButtonCaption("No"));
            Assert.IsTrue(DeviceLogonWatchdog.IsDismissButtonCaption("否(&N)"));
            Assert.IsTrue(DeviceLogonWatchdog.IsDismissButtonCaption("Close"));
            Assert.IsTrue(DeviceLogonWatchdog.IsDismissButtonCaption("关闭"));
            Assert.IsFalse(DeviceLogonWatchdog.IsDismissButtonCaption("Yes"));
            Assert.IsFalse(DeviceLogonWatchdog.IsDismissButtonCaption("OK"));
            Assert.IsFalse(DeviceLogonWatchdog.IsDismissButtonCaption("确定"));
            Assert.IsFalse(DeviceLogonWatchdog.IsDismissButtonCaption(""));
            Assert.IsFalse(DeviceLogonWatchdog.IsDismissButtonCaption(null));

            // Device User Logon is always safe to dismiss (via Cancel)
            Assert.IsTrue(DeviceLogonWatchdog.IsSafeAutoDismissErrorDialog("Device User Logon", "Please enter credentials", new[] { "OK", "Cancel" }));
            // Single-button CODESYS alert boxes
            Assert.IsTrue(DeviceLogonWatchdog.IsSafeAutoDismissErrorDialog("CODESYS", "Any single-button notice", new[] { "确定" }));
            Assert.IsTrue(DeviceLogonWatchdog.IsSafeAutoDismissErrorDialog("CODESYS", "Invalid user authentication on the target", new[] { "OK" }));
            // Multi-button known fatal login/auth errors
            Assert.IsTrue(DeviceLogonWatchdog.IsSafeAutoDismissErrorDialog("CODESYS", "Invalid user authentication on the target", new[] { "Yes", "No" }));
            Assert.IsTrue(DeviceLogonWatchdog.IsSafeAutoDismissErrorDialog("CODESYS", "目标设备无效用户验证", new[] { "是(&Y)", "否(&N)" }));
            Assert.IsTrue(DeviceLogonWatchdog.IsSafeAutoDismissErrorDialog("CODESYS", "No connection to the device. Please rescan your network.", new[] { "OK", "Cancel" }));
            // Multi-button unknown prompt must NOT be auto-dismissed
            Assert.IsFalse(DeviceLogonWatchdog.IsSafeAutoDismissErrorDialog("CODESYS", "Do you want to delete all applications?", new[] { "Yes", "No" }));
            // Non-CODESYS title must NOT be auto-dismissed
            Assert.IsFalse(DeviceLogonWatchdog.IsSafeAutoDismissErrorDialog("Other App", "Invalid user authentication on the target", new[] { "OK" }));
        }

        [TestMethod]
        public void TestFormatModalDialogSummary_InvalidUserAuthAndZeroThreadSafe()
        {
            string summary = DeviceLogonWatchdog.FormatModalDialogSummary(
                "#32770",
                "CODESYS",
                new[] { "Invalid user authentication on the target" },
                new[] { "OK" });
            Assert.AreEqual(
                "Dialog(class='#32770', title='CODESYS', text='Invalid user authentication on the target', buttons=[OK])",
                summary);

            var dismissed = DeviceLogonWatchdog.InspectAndDismissLoginErrorDialogs(0);
            Assert.IsNotNull(dismissed);
            Assert.AreEqual(0, dismissed.Count);

            DeviceLogonWatchdog.StartPostFailureErrorSweep(0, 100);
            DeviceLogonWatchdog.CancelPostFailureErrorSweep();
        }

        [TestMethod]
        public void TestWatchdogCancelLogonWithoutCredentialsFlag()
        {
            using (var watchdog = new DeviceLogonWatchdog(
                0,
                "admin",
                string.Empty,
                confirmGenericPrompts: false,
                confirmTextFilter: null,
                cancelLogonWithoutCredentials: true))
            {
                Assert.IsFalse(watchdog.LogonDialogCancelledDueToMissingCredentials);
            }
        }
    }
}
