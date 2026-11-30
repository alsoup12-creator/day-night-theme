using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using Microsoft.Win32;

namespace DayNightTheme
{
    internal sealed class LogonStartup
    {
        private const string LegacyRun = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string LegacyEntry = "DayNightTheme";
        private const int TaskNotFound = unchecked((int)0x80070002);
        private const int InteractiveToken = 3;
        private const int CreateOrUpdate = 6;
        private const int LogonTrigger = 9;
        private const int ExecuteAction = 0;
        private const int IgnoreNewInstance = 2;
        private readonly string userSid;
        private readonly string taskName;

        public LogonStartup()
        {
            using (var identity = WindowsIdentity.GetCurrent()) userSid = identity.User.Value;
            taskName = "DayNightTheme-" + userSid;
        }

        public bool IsEnabled()
        {
            try
            {
                dynamic task = FindTask(Connect().GetFolder(@"\"));
                if (task != null) return task.Enabled;
            }
            catch (COMException) { }
            catch (UnauthorizedAccessException) { }

            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(LegacyRun))
                return key != null && key.GetValue(LegacyEntry) != null;
        }

        public void SetEnabled(bool enabled, string executablePath)
        {
            dynamic service = Connect();
            dynamic folder = service.GetFolder(@"\");
            if (enabled)
            {
                dynamic task = service.NewTask(0);
                task.RegistrationInfo.Description = "登录 Windows 后在托盘运行昼夜主题。";
                task.Principal.UserId = userSid;
                task.Principal.LogonType = InteractiveToken;
                task.Settings.DisallowStartIfOnBatteries = false;
                task.Settings.StopIfGoingOnBatteries = false;
                task.Settings.ExecutionTimeLimit = "PT0S";
                task.Settings.MultipleInstances = IgnoreNewInstance;
                dynamic trigger = task.Triggers.Create(LogonTrigger);
                trigger.UserId = userSid;
                trigger.Delay = "PT10S";
                dynamic action = task.Actions.Create(ExecuteAction);
                action.Path = executablePath;
                action.Arguments = "--tray";
                action.WorkingDirectory = Path.GetDirectoryName(executablePath);

                folder.RegisterTaskDefinition(taskName, task, CreateOrUpdate, userSid, null, InteractiveToken, null);
                RemoveLegacyEntry();
                return;
            }

            RemoveLegacyEntry();
            if (FindTask(folder) != null) folder.DeleteTask(taskName, 0);
        }

        private dynamic FindTask(dynamic folder)
        {
            try { return folder.GetTask(taskName); }
            catch (FileNotFoundException) { return null; }
            catch (COMException error) when (error.ErrorCode == TaskNotFound) { return null; }
        }

        private static dynamic Connect()
        {
            dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", true));
            service.Connect();
            return service;
        }

        private static void RemoveLegacyEntry()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(LegacyRun, true))
                if (key != null) key.DeleteValue(LegacyEntry, false);
        }
    }
}
