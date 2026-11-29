using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace DayNightTheme
{
    internal sealed class SettingsWindow : Form
    {
        private static readonly Color Ink = Color.FromArgb(25, 36, 59);
        private static readonly Color Paper = Color.FromArgb(248, 247, 241);
        private static readonly Color Muted = Color.FromArgb(80, 92, 115);
        private static readonly Color Night = Color.FromArgb(51, 70, 113);
        private static readonly Color Day = Color.FromArgb(247, 210, 132);
        private static readonly Color Border = Color.FromArgb(199, 204, 215);

        private readonly Font titleFont = new Font("Microsoft YaHei UI", 22, FontStyle.Bold);
        private readonly Font timeFont = new Font("Segoe UI", 17, FontStyle.Regular);
        private readonly Font bodyFont = new Font("Microsoft YaHei UI", 10, FontStyle.Regular);
        private readonly Font smallFont = new Font("Microsoft YaHei UI", 9, FontStyle.Regular);
        private readonly Timeline timeline;
        private readonly Label current;
        private readonly Label next;
        private readonly Label duration;
        private readonly Label feedback;
        private readonly DateTimePicker darkStart;
        private readonly DateTimePicker darkEnd;
        private readonly CheckBox automatic;
        private readonly CheckBox startup;

        public event Action<Schedule, bool> SaveRequested;
        public event Action<bool> ThemeRequested;

        public SettingsWindow(Schedule schedule, bool startsAtLogin)
        {
            Text = "昼夜主题";
            Font = bodyFont;
            SuspendLayout();
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Paper;
            ForeColor = Ink;
            ClientSize = new Size(520, 428);

            var header = new Panel { BackColor = Ink, Bounds = new Rectangle(0, 0, 520, 163) };
            Controls.Add(header);
            AddLabel(header, "昼夜主题", 27, 17, 230, 40, Color.White, titleFont);
            current = AddLabel(header, "", 29, 67, 180, 25, Color.White);
            next = AddLabel(header, "", 235, 68, 255, 24, Color.FromArgb(227, 232, 244), smallFont);
            next.TextAlign = ContentAlignment.MiddleRight;
            timeline = new Timeline(smallFont) { Bounds = new Rectangle(29, 101, 461, 51) };
            header.Controls.Add(timeline);

            var startLabel = AddLabel(this, "深色开始", 29, 181, 180, 24, Ink);
            darkStart = AddTime(29, 210, schedule.DarkMinute, startLabel.Text);
            var endLabel = AddLabel(this, "深色结束", 272, 181, 180, 24, Ink);
            darkEnd = AddTime(272, 210, schedule.LightMinute, endLabel.Text);
            duration = AddLabel(this, "", 29, 249, 460, 24, Muted, smallFont);
            automatic = AddCheck("按此时段自动切换", 281, schedule.Enabled);
            startup = AddCheck("登录 Windows 后启动", 310, startsAtLogin);
            feedback = AddLabel(this, "", 29, 342, 461, 24, Muted, smallFont);
            var light = AddButton("切至浅色", 29, false);
            var dark = AddButton("切至深色", 140, false);
            var save = AddButton("保存设置", 369, true);

            darkStart.ValueChanged += delegate { PreviewSchedule(); };
            darkEnd.ValueChanged += delegate { PreviewSchedule(); };
            automatic.CheckedChanged += delegate { ShowFeedback("", false); };
            startup.CheckedChanged += delegate { ShowFeedback("", false); };
            light.Click += delegate { ThemeRequested(true); };
            dark.Click += delegate { ThemeRequested(false); };
            save.Click += delegate
            {
                try { SaveRequested(new Schedule(automatic.Checked, Minute(darkEnd), Minute(darkStart)), startup.Checked); }
                catch (ArgumentException error) { ShowFeedback(error.Message, true); }
            };
            AcceptButton = save;
            PreviewSchedule();
            ResumeLayout(false);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
            }
        }

        public void UpdateStatus(string currentTheme, string nextChange, DateTime now)
        {
            current.Text = "当前 · " + currentTheme;
            next.Text = nextChange;
            timeline.SetMinute(now.Hour * 60 + now.Minute);
        }

        public void ShowFeedback(string message, bool isError)
        {
            feedback.ForeColor = isError ? Color.FromArgb(151, 45, 48) : Muted;
            feedback.Text = message;
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing)
            {
                titleFont.Dispose();
                timeFont.Dispose();
                bodyFont.Dispose();
                smallFont.Dispose();
            }
        }

        private void PreviewSchedule()
        {
            int start = Minute(darkStart);
            int end = Minute(darkEnd);
            timeline.SetPeriod(start, end);
            duration.Text = start == end ? "请选择不同的开始和结束时间" :
                "每天 " + Schedule.Format(start) + " 至" + (end < start ? "次日 " : " ") + Schedule.Format(end) + " 使用深色";
            ShowFeedback("", false);
        }

        private static int Minute(DateTimePicker picker)
        {
            return picker.Value.Hour * 60 + picker.Value.Minute;
        }

        private Label AddLabel(Control parent, string text, int x, int y, int width, int height, Color color, Font font = null)
        {
            var label = new Label
            {
                Text = text, Bounds = new Rectangle(x, y, width, height),
                ForeColor = color, Font = font ?? bodyFont, TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true
            };
            parent.Controls.Add(label);
            return label;
        }

        private DateTimePicker AddTime(int x, int y, int minute, string name)
        {
            var picker = new DateTimePicker
            {
                Format = DateTimePickerFormat.Custom, CustomFormat = "HH':'mm", ShowUpDown = true,
                Font = timeFont, Bounds = new Rectangle(x, y, 218, 36), AccessibleName = name,
                Value = DateTime.Today.AddMinutes(minute)
            };
            Controls.Add(picker);
            return picker;
        }

        private CheckBox AddCheck(string text, int y, bool value)
        {
            var check = new CheckBox { Text = text, Checked = value, Bounds = new Rectangle(29, y, 450, 25) };
            Controls.Add(check);
            return check;
        }

        private Button AddButton(string text, int x, bool primary)
        {
            var button = new Button
            {
                Text = text, Bounds = new Rectangle(x, 374, primary ? 121 : 101, 37), FlatStyle = FlatStyle.Flat,
                BackColor = primary ? Ink : Paper, ForeColor = primary ? Color.White : Ink
            };
            button.FlatAppearance.BorderColor = primary ? Ink : Border;
            button.FlatAppearance.MouseOverBackColor = primary ? Night : Color.FromArgb(238, 237, 228);
            Controls.Add(button);
            return button;
        }

        private sealed class Timeline : Control
        {
            private int darkStart, darkEnd, minute = -1;

            public Timeline(Font font)
            {
                Font = font;
                BackColor = Ink;
                DoubleBuffered = true;
                AccessibleName = "24 小时深浅色时段";
            }

            public void SetPeriod(int start, int end)
            {
                darkStart = start;
                darkEnd = end;
                AccessibleDescription = "蓝色表示深色时段，金色表示浅色时段。";
                Invalidate();
            }

            public void SetMinute(int value)
            {
                if (minute == value) return;
                minute = value;
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float scale = g.DpiY / 96f;
                float unit = (Width - 2) / 1440f;
                var track = new RectangleF(1, 7 * scale, Width - 2, 15 * scale);
                using (var path = new GraphicsPath())
                using (var day = new SolidBrush(Day))
                using (var night = new SolidBrush(Night))
                using (var rule = new Pen(Color.FromArgb(140, 158, 194), scale))
                using (var pointer = new Pen(Color.White, 2 * scale))
                {
                    path.AddArc(track.Left, track.Top, track.Height, track.Height, 90, 180);
                    path.AddArc(track.Right - track.Height, track.Top, track.Height, track.Height, 270, 180);
                    path.CloseFigure();
                    g.FillPath(day, path);
                    GraphicsState state = g.Save();
                    g.SetClip(path);
                    if (darkStart < darkEnd)
                        g.FillRectangle(night, 1 + darkStart * unit, track.Y, (darkEnd - darkStart) * unit, track.Height);
                    else if (darkStart > darkEnd)
                    {
                        g.FillRectangle(night, 1, track.Y, darkEnd * unit, track.Height);
                        g.FillRectangle(night, 1 + darkStart * unit, track.Y, (1440 - darkStart) * unit, track.Height);
                    }
                    g.Restore(state);
                    g.DrawPath(rule, path);
                    if (minute >= 0)
                    {
                        float x = 1 + minute * unit;
                        g.DrawLine(pointer, x, track.Top - 4 * scale, x, track.Bottom + 4 * scale);
                    }
                }
                for (int hour = 0; hour <= 24; hour += 6)
                {
                    string label = hour.ToString("00") + ":00";
                    int width = TextRenderer.MeasureText(label, Font).Width;
                    int x = Math.Max(0, Math.Min(Width - width, (int)(hour * 60 * unit - width / 2f)));
                    TextRenderer.DrawText(g, label, Font, new Point(x, (int)(29 * scale)), Color.FromArgb(225, 231, 244));
                }
            }
        }
    }
}
