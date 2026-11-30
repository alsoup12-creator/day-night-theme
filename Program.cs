using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace DayNightTheme
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            bool startInTray = Array.IndexOf(args, "--tray") >= 0;
            using (var showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\DayNightTheme.Show"))
            using (var instance = new Mutex(false, @"Local\DayNightTheme.Instance"))
            {
                bool ownsMutex;
                try { ownsMutex = instance.WaitOne(0); }
                catch (AbandonedMutexException) { ownsMutex = true; }
                if (!ownsMutex)
                {
                    if (!startInTray) showSignal.Set();
                    return;
                }

                try
                {
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    using (var app = new TrayApplication(new WindowsSettings(), showSignal, startInTray))
                        Application.Run(app);
                }
                catch (Exception error)
                {
                    MessageBox.Show("无法启动昼夜主题。\n" + error.Message, "昼夜主题", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                finally { instance.ReleaseMutex(); }
            }
        }
    }

    internal sealed class TrayApplication : ApplicationContext
    {
        private readonly WindowsSettings settings;
        private readonly LogonStartup startup = new LogonStartup();
        private readonly EventWaitHandle showSignal;
        private readonly SettingsWindow window;
        private readonly NotifyIcon tray;
        private readonly Icon icon;
        private readonly ContextMenuStrip menu;
        private readonly System.Windows.Forms.Timer timer;
        private Schedule schedule;
        private DateTime? appliedThrough;
        private int refreshAfter;
        private bool? currentTheme;
        private string statusError;

        public TrayApplication(WindowsSettings settings, EventWaitHandle showSignal, bool startInTray)
        {
            this.settings = settings;
            this.showSignal = showSignal;
            schedule = settings.Load();
            icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? (Icon)SystemIcons.Application.Clone();
            window = new SettingsWindow(schedule, startup.IsEnabled());
            window.Icon = icon;
            window.SaveRequested += Save;
            window.ThemeRequested += SetManualTheme;

            menu = new ContextMenuStrip();
            menu.Items.Add("打开设置", null, delegate { ShowSettings(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("立即切换浅色", null, delegate { SetManualTheme(true); });
            menu.Items.Add("立即切换深色", null, delegate { SetManualTheme(false); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("退出昼夜主题", null, delegate { ExitThread(); });
            tray = new NotifyIcon { Icon = icon, ContextMenuStrip = menu, Text = "昼夜主题", Visible = true };
            tray.DoubleClick += delegate { ShowSettings(); };

            timer = new System.Windows.Forms.Timer { Interval = 400 };
            timer.Tick += delegate
            {
                if (showSignal.WaitOne(0)) ShowSettings();
                if (unchecked(Environment.TickCount - refreshAfter) >= 0) RefreshTheme(DateTime.Now);
            };
            if (!startInTray) ShowSettings();
            else RefreshTheme(DateTime.Now);
            timer.Start();
        }

        private void ShowSettings()
        {
            window.Show();
            if (window.WindowState == FormWindowState.Minimized) window.WindowState = FormWindowState.Normal;
            window.Activate();
            RefreshTheme(DateTime.Now);
        }

        private void RefreshTheme(DateTime now)
        {
            refreshAfter = unchecked(Environment.TickCount + 1000);
            try
            {
                DateTime next = schedule.NextChange(now);
                if (schedule.Enabled && appliedThrough != next)
                {
                    ApplyIfNeeded(schedule.IsLight(now.Hour * 60 + now.Minute));
                    appliedThrough = next;
                }
                else currentTheme = settings.ReadTheme();
                if (statusError == "读取或切换 Windows 主题失败。") statusError = null;
            }
            catch (Exception)
            {
                statusError = "读取或切换 Windows 主题失败。";
                refreshAfter = unchecked(Environment.TickCount + 10000);
            }
            UpdateStatus(now);
        }

        private void ApplyIfNeeded(bool light)
        {
            if (settings.ReadTheme() != light) settings.ApplyTheme(light);
            currentTheme = light;
        }

        private void SetManualTheme(bool light)
        {
            try
            {
                ApplyIfNeeded(light);
                appliedThrough = schedule.NextChange(DateTime.Now);
                statusError = null;
                window.ShowFeedback(light ? "已切换为浅色。" : "已切换为深色。", false);
            }
            catch (Exception error)
            {
                window.ShowFeedback("切换失败。" + error.Message, true);
                if (!window.Visible) tray.ShowBalloonTip(3500, "昼夜主题", "切换失败。" + error.Message, ToolTipIcon.Error);
            }
            UpdateStatus(DateTime.Now);
        }

        private void Save(Schedule newSchedule, bool startAtLogin)
        {
            try { settings.Save(newSchedule); }
            catch (Exception error)
            {
                window.ShowFeedback("保存失败。" + error.Message, true);
                return;
            }
            schedule = newSchedule;
            appliedThrough = null;
            statusError = null;
            RefreshTheme(DateTime.Now);
            try
            {
                startup.SetEnabled(startAtLogin, Application.ExecutablePath);
                window.ShowFeedback("已保存设置。", false);
            }
            catch (Exception error)
            {
                window.ShowFeedback("已保存时间，更新登录启动失败。" + error.Message, true);
            }
        }

        private void UpdateStatus(DateTime now)
        {
            string theme = !currentTheme.HasValue ? "自定义" : currentTheme.Value ? "浅色" : "深色";
            string plan = "自动切换已关闭";
            if (schedule.Enabled)
            {
                DateTime next = schedule.NextChange(now);
                string day = next.Date == now.Date ? "今天" : "明天";
                string mode = schedule.IsLight(now.Hour * 60 + now.Minute) ? "深色" : "浅色";
                plan = string.Format("{0} {1:HH:mm} 切至{2}", day, next, mode);
            }
            window.UpdateStatus(theme, statusError ?? plan, now);
            tray.Text = "昼夜主题\n" + (statusError ?? ("当前" + theme + " · " + plan));
        }

        protected override void ExitThreadCore()
        {
            timer.Stop();
            tray.Visible = false;
            base.ExitThreadCore();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                timer.Dispose();
                tray.Dispose();
                window.Dispose();
                menu.Dispose();
                icon.Dispose();
            }
            base.Dispose(disposing);
        }

    }
}
