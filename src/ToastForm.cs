using System;
using System.Drawing;
using System.Windows.Forms;

namespace VideoRotator
{
    /// <summary>右下角自动消失的小提示，用完自动关闭。</summary>
    public class ToastForm : Form
    {
        private Timer _timer;

        public ToastForm(string message)
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.FromArgb(46, 52, 64);
            Padding = new Padding(0);

            Label lbl = new Label();
            lbl.AutoSize = true;
            lbl.MaximumSize = new Size(460, 0);
            lbl.Text = message;
            lbl.ForeColor = Color.FromArgb(236, 239, 244);
            lbl.Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lbl.Padding = new Padding(22, 16, 22, 16);
            Controls.Add(lbl);

            Size size = lbl.PreferredSize;
            ClientSize = new Size(size.Width, size.Height);

            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(area.Right - Width - 24, area.Bottom - Height - 24);

            _timer = new Timer();
            _timer.Interval = 1600;
            _timer.Tick += new EventHandler(TimerTick);
            _timer.Start();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Activate();
        }

        private void TimerTick(object sender, EventArgs e)
        {
            _timer.Stop();
            Close();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _timer != null)
            {
                _timer.Dispose();
                _timer = null;
            }
            base.Dispose(disposing);
        }
    }
}
