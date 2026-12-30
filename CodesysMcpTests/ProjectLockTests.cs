using System;
using System.Collections.Generic;
using System.IO;
using CodesysMcp;

namespace CodesysMcpTests
{
    public class ProjectLockTests
    {
        private string CreateTempDir()
        {
            string dir = Path.Combine(Path.GetTempPath(), "cds_lock_test_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            return dir;
        }

        private void CleanupDir(string dir)
        {
            try
            {
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                {
                    Directory.Delete(dir, true);
                }
            }
            catch { }
        }

        [TestMethod]
        public void TestParseCodesysLockFile_ValidAndMalformed()
        {
            string dir = CreateTempDir();
            try
            {
                string lockPath = Path.Combine(dir, "Demo.~u");
                long ticks = new DateTime(2026, 12, 29, 22, 51, 0, DateTimeKind.Utc).Ticks;
                File.WriteAllText(lockPath, $"vboxuser\r\nWIN11\r\n2324\r\n{ticks}\r\n");

                Assert.IsTrue(ProjectLockHelper.TryParseCodesysLockFile(lockPath, out string user, out string machine, out int pid, out DateTime? hb));
                Assert.AreEqual("vboxuser", user);
                Assert.AreEqual("WIN11", machine);
                Assert.AreEqual(2324, pid);
                Assert.IsTrue(hb.HasValue);
                Assert.AreEqual(ticks, hb.Value.Ticks);

                string badPath = Path.Combine(dir, "Bad.~u");
                File.WriteAllText(badPath, "only\ntwo\nnot_a_pid\n");
                Assert.IsFalse(ProjectLockHelper.TryParseCodesysLockFile(badPath, out _, out _, out _, out _));

                Assert.IsFalse(ProjectLockHelper.TryParseCodesysLockFile(Path.Combine(dir, "Missing.~u"), out _, out _, out _, out _));
            }
            finally
            {
                CleanupDir(dir);
            }
        }

        [TestMethod]
        public void TestInspectProjectLock_ActiveLocalLockAndPipeHint()
        {
            string dir = CreateTempDir();
            try
            {
                string projPath = Path.Combine(dir, "Demo.project");
                string lockPath = ProjectLockHelper.GetLockFilePath(projPath);
                File.WriteAllText(projPath, "dummy");
                long ticks = new DateTime(2026, 12, 29, 22, 51, 0, DateTimeKind.Utc).Ticks;
                File.WriteAllText(lockPath, $"alice\r\nWIN11\r\n4321\r\n{ticks}\r\n");

                var instances = new List<CodesysInstanceRecord>
                {
                    new CodesysInstanceRecord { pid = 4321, pipeName = "codesys_mcp_pipe_4321", projectPath = projPath }
                };

                var info = ProjectLockHelper.InspectProjectLock(
                    projPath,
                    currentOpenProjectPath: null,
                    currentPidOverride: 1000,
                    currentMachineOverride: "WIN11",
                    isProcessAlive: p => p == 4321,
                    listInstances: () => instances);

                Assert.IsTrue(info.isLocked);
                Assert.IsFalse(info.lockedByCurrentInstance);
                Assert.AreEqual("codesys_lock_file", info.lockSource);
                Assert.AreEqual("alice", info.holderUser);
                Assert.AreEqual("WIN11", info.holderMachine);
                Assert.AreEqual(4321, info.holderPid);
                Assert.AreEqual("codesys_mcp_pipe_4321", info.holderPipeName);
                Assert.IsTrue(info.message.Contains("switch_codesys_instance"));
                Assert.IsTrue(info.message.Contains("codesys_mcp_pipe_4321"));
            }
            finally
            {
                CleanupDir(dir);
            }
        }

        [TestMethod]
        public void TestInspectProjectLock_StaleDeadPidAllowed()
        {
            string dir = CreateTempDir();
            try
            {
                string projPath = Path.Combine(dir, "Stale.project");
                File.WriteAllText(projPath, "dummy");
                File.WriteAllText(ProjectLockHelper.GetLockFilePath(projPath), "alice\r\nWIN11\r\n9876\r\n639341814601618559\r\n");

                var info = ProjectLockHelper.InspectProjectLock(
                    projPath,
                    currentOpenProjectPath: null,
                    currentPidOverride: 1000,
                    currentMachineOverride: "WIN11",
                    isProcessAlive: p => false,
                    listInstances: () => new List<CodesysInstanceRecord>());

                Assert.IsFalse(info.isLocked);
                Assert.IsTrue(info.isStaleLock);
                Assert.AreEqual("none", info.lockSource);
                Assert.AreEqual(9876, info.holderPid);
            }
            finally
            {
                CleanupDir(dir);
            }
        }

        [TestMethod]
        public void TestInspectProjectLock_RemoteMachineLocked()
        {
            string dir = CreateTempDir();
            try
            {
                string projPath = Path.Combine(dir, "Remote.project");
                File.WriteAllText(projPath, "dummy");
                File.WriteAllText(ProjectLockHelper.GetLockFilePath(projPath), "bob\r\nREMOTE-PC\r\n5555\r\n639341814601618559\r\n");

                var info = ProjectLockHelper.InspectProjectLock(
                    projPath,
                    currentOpenProjectPath: null,
                    currentPidOverride: 1000,
                    currentMachineOverride: "LOCAL-PC",
                    isProcessAlive: p => false,
                    listInstances: () => new List<CodesysInstanceRecord>());

                Assert.IsTrue(info.isLocked);
                Assert.AreEqual("codesys_lock_file", info.lockSource);
                Assert.AreEqual("bob", info.holderUser);
                Assert.AreEqual("REMOTE-PC", info.holderMachine);
                Assert.IsTrue(info.message.Contains("bob@REMOTE-PC"));
            }
            finally
            {
                CleanupDir(dir);
            }
        }

        [TestMethod]
        public void TestInspectProjectLock_SameInstanceAlreadyOpen()
        {
            string dir = CreateTempDir();
            try
            {
                string projPath = Path.Combine(dir, "Same.project");
                File.WriteAllText(projPath, "dummy");

                var info = ProjectLockHelper.InspectProjectLock(
                    projPath,
                    currentOpenProjectPath: projPath.ToUpperInvariant(),
                    currentPidOverride: 2324,
                    currentMachineOverride: "WIN11",
                    isProcessAlive: p => true,
                    listInstances: () => new List<CodesysInstanceRecord>());

                Assert.IsTrue(info.isLocked);
                Assert.IsTrue(info.lockedByCurrentInstance);
                Assert.AreEqual("current_instance", info.lockSource);
                Assert.AreEqual(2324, info.holderPid);
            }
            finally
            {
                CleanupDir(dir);
            }
        }

        [TestMethod]
        public void TestInspectProjectLock_InstanceRegistryAndOsFileLock()
        {
            string dir = CreateTempDir();
            try
            {
                string projPath = Path.Combine(dir, "Reg.project");
                File.WriteAllText(projPath, "dummy");

                var instances = new List<CodesysInstanceRecord>
                {
                    new CodesysInstanceRecord { pid = 7777, pipeName = "codesys_mcp_pipe_7777", projectPath = projPath }
                };

                var regInfo = ProjectLockHelper.InspectProjectLock(
                    projPath,
                    currentOpenProjectPath: null,
                    currentPidOverride: 1000,
                    currentMachineOverride: "WIN11",
                    isProcessAlive: p => true,
                    listInstances: () => instances);

                Assert.IsTrue(regInfo.isLocked);
                Assert.AreEqual("instance_registry", regInfo.lockSource);
                Assert.AreEqual(7777, regInfo.holderPid);
                Assert.AreEqual("codesys_mcp_pipe_7777", regInfo.holderPipeName);

                string osLockedPath = Path.Combine(dir, "OsLocked.project");
                File.WriteAllText(osLockedPath, "dummy");
                using (new FileStream(osLockedPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    var osInfo = ProjectLockHelper.InspectProjectLock(
                        osLockedPath,
                        currentOpenProjectPath: null,
                        currentPidOverride: 1000,
                        currentMachineOverride: "WIN11",
                        isProcessAlive: p => false,
                        listInstances: () => new List<CodesysInstanceRecord>());

                    Assert.IsTrue(osInfo.isLocked);
                    Assert.AreEqual("os_file_lock", osInfo.lockSource);
                }
            }
            finally
            {
                CleanupDir(dir);
            }
        }
    }
}
