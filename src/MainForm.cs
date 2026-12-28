using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace VideoRotator
{
    public class MainForm : Form
    {
        private static readonly Color Accent = Color.FromArgb(71, 86, 214);
        private static readonly Color AccentHot = Color.FromArgb(92, 106, 226);
        private static readonly Color Ink = Color.FromArgb(31, 36, 48);
        private static readonly Color Muted = Color.FromArgb(112, 120, 135);
        private static readonly Color PageBack = Color.FromArgb(245, 246, 248);

        private readonly float S; // 几何缩放系数：真实窗口 DPI / 96

        private Panel _dropPanel;
        private Label _dropLabel;
        private TableLayoutPanel _dropInner;
        private ListView _list;
        private Label _status;
        private Label _menuState;
        private Label _footer;
        private bool _dragHot;

        public MainForm()
        {
            S = UiScale.Get();
            AutoScaleMode = AutoScaleMode.None;
            Text = "视频无损旋转";
            ClientSize = Fit(new Size(D(830), D(610)));
            MinimumSize = new Size(D(700), D(520));
            StartPosition = FormStartPosition.Manual;
            BackColor = PageBack;
            Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular, GraphicsUnit.Point, 134);
            try { Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch { }

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 1;
            root.RowCount = 6;
            root.Padding = new Padding(D(18), D(14), D(18), D(12));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, Df(60)));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, Df(124)));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, Df(60)));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, Df(50)));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, Df(50)));
            Controls.Add(root);

            root.Controls.Add(BuildHeader(), 0, 0);
            root.Controls.Add(BuildDropPanel(), 0, 1);
            root.Controls.Add(BuildButtons(), 0, 2);
            root.Controls.Add(BuildList(), 0, 3);
            root.Controls.Add(BuildMenuRow(), 0, 4);
            root.Controls.Add(BuildFooter(), 0, 5);

            RefreshMenuState();
            EnableDrop(this);
        }

        private int D(float v) { return (int)Math.Round(v * S); }
        private float Df(float v) { return (float)Math.Round(v * S); }

        /// <summary>别让窗口超出屏幕工作区。</summary>
        private Size Fit(Size wanted)
        {
            Rectangle wa = NativeScreen.WorkArea();
            int w = Math.Min(wanted.Width, wa.Width - D(30));
            int h = Math.Min(wanted.Height, wa.Height - D(40));
            if (w < D(600)) w = D(600);
            if (h < D(460)) h = D(460);
            return new Size(w, h);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            Rectangle wa = NativeScreen.WorkArea();
            int x = wa.X + (wa.Width - Width) / 2;
            int y = wa.Y + (wa.Height - Height) / 2;
            if (x < wa.X) x = wa.X;
            if (y < wa.Y) y = wa.Y;
            NativeScreen.MoveWindow(Handle, x, y, Width, Height);
        }

        // ---------------- 界面搭建 ----------------

        private Control BuildHeader()
        {
            Panel p = new Panel();
            p.Dock = DockStyle.Fill;
            p.Margin = new Padding(0);

            Label title = new Label();
            title.Text = "视频无损旋转";
            title.Font = new Font("Microsoft YaHei UI", 16F, FontStyle.Bold, GraphicsUnit.Point, 134);
            title.ForeColor = Ink;
            title.AutoSize = true;
            title.Location = new Point(D(2), 0);
            p.Controls.Add(title);

            Label sub = new Label();
            sub.Text = "只改写容器里的旋转标记，不重新编码 —— 画质和文件大小完全不变，几秒钟能转上百个。";
            sub.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular, GraphicsUnit.Point, 134);
            sub.ForeColor = Muted;
            sub.AutoSize = true;
            sub.Location = new Point(D(4), D(36));
            p.Controls.Add(sub);

            return p;
        }

        private Control BuildDropPanel()
        {
            _dropPanel = new Panel();
            _dropPanel.Dock = DockStyle.Fill;
            _dropPanel.Margin = new Padding(0, D(6), 0, D(10));
            _dropPanel.BackColor = Color.White;
            _dropPanel.Paint += DropPanelPaint;

            _dropInner = new TableLayoutPanel();
            _dropInner.Dock = DockStyle.Fill;
            _dropInner.BackColor = Color.Transparent;
            _dropInner.ColumnCount = 1;
            _dropInner.RowCount = 5;
            _dropInner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            _dropInner.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
            _dropInner.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _dropInner.RowStyles.Add(new RowStyle(SizeType.Absolute, Df(8)));
            _dropInner.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _dropInner.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
            _dropPanel.Controls.Add(_dropInner);

            _dropLabel = new Label();
            _dropLabel.Text = "把视频拖到这里（可以一次拖多个）";
            _dropLabel.Dock = DockStyle.Fill;
            _dropLabel.TextAlign = ContentAlignment.MiddleCenter;
            _dropLabel.ForeColor = Ink;
            _dropLabel.Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Regular, GraphicsUnit.Point, 134);
            _dropInner.Controls.Add(_dropLabel, 0, 1);

            Button pick = MakeButton("选择视频文件…", false);
            pick.AutoSize = false;
            pick.Size = new Size(D(150), D(34));
            pick.Anchor = AnchorStyles.None;
            pick.Click += delegate { PickFiles(); };
            _dropInner.Controls.Add(pick, 0, 3);

            EnableDrop(_dropPanel);
            EnableDrop(_dropInner);
            EnableDrop(_dropLabel);
            return _dropPanel;
        }

        private Control BuildButtons()
        {
            FlowLayoutPanel flow = new FlowLayoutPanel();
            flow.Dock = DockStyle.Fill;
            flow.FlowDirection = FlowDirection.LeftToRight;
            flow.WrapContents = false;
            flow.Margin = new Padding(0, 0, 0, D(8));
            flow.Padding = new Padding(0, D(2), 0, 0);

            string[] texts = new string[] { "顺时针 90°", "逆时针 90°", "旋转 180°", "清除旋转（复位）" };
            RotKind[] kinds = new RotKind[] { RotKind.CW90, RotKind.CCW90, RotKind.Rot180, RotKind.Reset };
            string[] tips = new string[]
            {
                "把画面顺时针转 90°（竖屏拍歪了最常用）",
                "把画面逆时针转 90°",
                "把画面转 180°（上下颠倒时用）",
                "清掉旋转标记，回到视频编码时的原始方向"
            };

            ToolTip tip = new ToolTip();
            tip.AutoPopDelay = 6000;

            for (int i = 0; i < texts.Length; i++)
            {
                RotKind kind = kinds[i];
                Button b = MakeButton(texts[i], i != 3);
                b.Size = new Size(D(i == 3 ? 156 : 126), D(42));
                b.Margin = new Padding(0, 0, D(10), 0);
                b.Click += delegate { ProcessFromDialog(kind); };
                tip.SetToolTip(b, tips[i]);
                flow.Controls.Add(b);
            }
            return flow;
        }

        private Control BuildList()
        {
            Panel wrap = new Panel();
            wrap.Dock = DockStyle.Fill;
            wrap.Margin = new Padding(0, 0, 0, D(6));
            wrap.BackColor = Color.Transparent;

            _status = new Label();
            _status.Dock = DockStyle.Bottom;
            _status.Height = D(26);
            _status.TextAlign = ContentAlignment.MiddleLeft;
            _status.ForeColor = Muted;
            _status.Text = "还没有处理过视频。拖进来，或者点上面的按钮。";
            wrap.Controls.Add(_status);

            _list = new ListView();
            _list.Dock = DockStyle.Fill;
            _list.View = View.Details;
            _list.FullRowSelect = true;
            _list.HideSelection = false;
            _list.MultiSelect = true;
            _list.BorderStyle = BorderStyle.FixedSingle;
            _list.BackColor = Color.White;
            _list.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular, GraphicsUnit.Point, 134);
            _list.Columns.Add("文件", D(320));
            _list.Columns.Add("原角度", D(76), HorizontalAlignment.Center);
            _list.Columns.Add("旋转后", D(76), HorizontalAlignment.Center);
            _list.Columns.Add("状态", D(320));
            _list.DoubleClick += ListDoubleClick;
            wrap.Controls.Add(_list);
            _list.BringToFront();
            return wrap;
        }

        private Control BuildMenuRow()
        {
            Panel p = new Panel();
            p.Dock = DockStyle.Fill;
            p.Margin = new Padding(0, D(4), 0, D(4));

            _menuState = new Label();
            _menuState.AutoSize = true;
            _menuState.ForeColor = Muted;
            _menuState.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular, GraphicsUnit.Point, 134);
            _menuState.Location = new Point(D(2), D(12));
            p.Controls.Add(_menuState);

            FlowLayoutPanel flow = new FlowLayoutPanel();
            flow.Dock = DockStyle.Right;
            flow.FlowDirection = FlowDirection.RightToLeft;
            flow.WrapContents = false;
            flow.Width = D(320);
            p.Controls.Add(flow);

            Button install = MakeButton("添加到右键菜单", false);
            install.Size = new Size(D(140), D(34));
            install.Margin = new Padding(0, D(4), 0, 0);
            install.Click += InstallClick;
            flow.Controls.Add(install);

            Button remove = MakeButton("移除", true);
            remove.Size = new Size(D(76), D(34));
            remove.Margin = new Padding(0, D(4), D(8), 0);
            remove.Click += UninstallClick;
            flow.Controls.Add(remove);

            return p;
        }

        private Control BuildFooter()
        {
            _footer = new Label();
            _footer.Dock = DockStyle.Fill;
            _footer.ForeColor = Muted;
            _footer.Font = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            _footer.Text = "支持 .mp4 / .mov / .m4v / .3gp / .3g2。MKV、AVI 这类格式里没有旋转标记，无损旋转做不了。\n"
                + "转完如果某个软件画面没变，说明它不读旋转标记（Windows 照片、剪映、Pr、达芬奇等主流软件都认）。";
            return _footer;
        }

        private Button MakeButton(string text, bool ghost)
        {
            Button b = new Button();
            b.Text = text;
            b.FlatStyle = FlatStyle.Flat;
            b.UseVisualStyleBackColor = false;
            b.FlatAppearance.BorderSize = ghost ? 1 : 0;
            b.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            b.Cursor = Cursors.Hand;
            if (ghost)
            {
                b.BackColor = Color.White;
                b.ForeColor = Ink;
                b.FlatAppearance.BorderColor = Color.FromArgb(206, 212, 222);
                b.FlatAppearance.MouseOverBackColor = Color.FromArgb(242, 243, 246);
            }
            else
            {
                b.BackColor = Accent;
                b.ForeColor = Color.White;
                b.FlatAppearance.MouseOverBackColor = AccentHot;
            }
            return b;
        }

        private void DropPanelPaint(object sender, PaintEventArgs e)
        {
            Rectangle r = new Rectangle(1, 1, _dropPanel.Width - 3, _dropPanel.Height - 3);
            Color c = _dragHot ? Accent : Color.FromArgb(206, 212, 222);
            using (Pen pen = new Pen(c, _dragHot ? 2f * S : 1.2f * S))
            {
                pen.DashStyle = DashStyle.Dash;
                e.Graphics.DrawRectangle(pen, r);
            }
            _dropPanel.BackColor = _dragHot ? Color.FromArgb(244, 246, 255) : Color.White;
        }

        // ---------------- 拖放 ----------------

        private void EnableDrop(Control c)
        {
            c.AllowDrop = true;
            c.DragEnter += DropDragEnter;
            c.DragOver += DropDragEnter;
            c.DragLeave += DropDragLeave;
            c.DragDrop += DropDragDrop;
        }

        private void DropDragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effect = DragDropEffects.Copy;
                if (!_dragHot)
                {
                    _dragHot = true;
                    _dropPanel.Invalidate();
                }
            }
            else e.Effect = DragDropEffects.None;
        }

        private void DropDragLeave(object sender, EventArgs e)
        {
            _dragHot = false;
            _dropPanel.Invalidate();
        }

        private void DropDragDrop(object sender, DragEventArgs e)
        {
            _dragHot = false;
            _dropPanel.Invalidate();
            string[] items = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (items == null || items.Length == 0) return;
            List<string> files = ExpandPaths(items);
            if (files.Count == 0)
            {
                MessageBox.Show(this, "拖进来的东西里没有可处理的 MP4 / MOV 视频。", "提示",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            ChooseKindAndRun(files);
        }

        private void PickFiles()
        {
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Title = "选择要旋转的视频";
                dlg.Multiselect = true;
                dlg.Filter = "视频文件|" + Mp4Rotation.ExtensionFilter + "|所有文件|*.*";
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    List<string> files = ExpandPaths(dlg.FileNames);
                    if (files.Count > 0) ChooseKindAndRun(files);
                }
            }
        }

        private List<string> ExpandPaths(string[] paths)
        {
            List<string> files = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string p in paths)
            {
                if (string.IsNullOrEmpty(p)) continue;
                if (Directory.Exists(p))
                {
                    try
                    {
                        foreach (string ext in Mp4Rotation.SupportedExtensions)
                        {
                            foreach (string f in Directory.GetFiles(p, "*" + ext, SearchOption.AllDirectories))
                            {
                                if (seen.Add(f)) files.Add(f);
                            }
                        }
                    }
                    catch { }
                }
                else if (File.Exists(p))
                {
                    if (seen.Add(p)) files.Add(p);
                }
            }
            return files;
        }

        private void ChooseKindAndRun(List<string> files)
        {
            using (KindDialog dlg = new KindDialog(files.Count))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                ProcessFiles(files, dlg.Kind);
            }
        }

        private void ProcessFromDialog(RotKind kind)
        {
            List<string> files = new List<string>();
            foreach (ListViewItem it in _list.Items)
            {
                string p = it.Tag as string;
                if (!string.IsNullOrEmpty(p)) files.Add(p);
            }
            if (files.Count == 0)
            {
                MessageBox.Show(this, "先把视频拖进上面的框（或者点「选择视频文件」），再点旋转按钮。",
                    "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            ProcessFiles(files, kind);
        }

        // ---------------- 处理 ----------------

        public void ProcessFiles(List<string> files, RotKind kind)
        {
            if (files == null || files.Count == 0) return;
            Cursor = Cursors.WaitCursor;
            _list.BeginUpdate();
            _list.Items.Clear();
            int ok = 0, fail = 0, unchanged = 0;

            foreach (string f in files)
            {
                RotateResult r;
                if (!Mp4Rotation.IsSupportedFile(f))
                {
                    r = new RotateResult();
                    r.Path = f;
                    r.Message = "该格式不支持无损旋转";
                }
                else
                {
                    r = Mp4Rotation.Apply(f, kind);
                }

                ListViewItem it = new ListViewItem(Path.GetFileName(f));
                it.Tag = f;
                it.SubItems.Add(r.OldAngle >= 0 ? Mp4Rotation.FormatAngle(r.OldAngle) : "-");
                it.SubItems.Add(r.NewAngle >= 0 && r.Ok ? Mp4Rotation.FormatAngle(r.NewAngle) : "-");
                it.SubItems.Add(r.Message);

                if (r.Ok && !r.Changed)
                {
                    unchanged++;
                    it.ForeColor = Color.FromArgb(150, 155, 165);
                }
                else if (r.Ok)
                {
                    ok++;
                    it.ForeColor = Color.FromArgb(30, 130, 80);
                }
                else
                {
                    fail++;
                    it.ForeColor = Color.FromArgb(200, 60, 60);
                }

                _list.Items.Add(it);
                Application.DoEvents();
            }

            _list.EndUpdate();
            Cursor = Cursors.Default;

            List<string> parts = new List<string>();
            parts.Add("完成 " + ok + " 个");
            if (unchanged > 0) parts.Add(unchanged + " 个无需改动");
            if (fail > 0) parts.Add(fail + " 个跳过");
            _status.Text = string.Join("，", parts.ToArray()) + "　·　" + Mp4Rotation.KindText(kind);
        }

        private void ListDoubleClick(object sender, EventArgs e)
        {
            if (_list.SelectedItems.Count == 0) return;
            string path = _list.SelectedItems[0].Tag as string;
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
            try
            {
                System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + path + "\"");
            }
            catch { }
        }

        // ---------------- 右键菜单 ----------------

        private void InstallClick(object sender, EventArgs e)
        {
            DialogResult r = MessageBox.Show(this,
                "把「无损旋转」加到鼠标右键菜单吗？\n\n"
                + "· 会加 4 条命令：顺时针 90° / 逆时针 90° / 旋转 180° / 清除（复位）\n"
                + "· 只写入当前用户的注册表，不需要管理员权限\n"
                + "· 会挂到 .mp4 / .m4v / .mov / .3gp / .3g2 上\n"
                + "· 程序换了位置，需要重新添加一次",
                "添加到右键菜单", MessageBoxButtons.OKCancel, MessageBoxIcon.Question);
            if (r != DialogResult.OK) return;
            try
            {
                MenuInstaller.Install(Application.ExecutablePath);
                RefreshMenuState();
                MessageBox.Show(this, "已添加。\n\n现在在资源管理器里右键点一个 MP4 视频，就会看到「无损旋转 · 顺时针 90°」等 4 条命令，可以多选后一起处理。\nWindows 11 需要先点右键菜单最下面的「显示更多选项」。",
                    "完成", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "添加失败：" + ex.Message, "出错了", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void UninstallClick(object sender, EventArgs e)
        {
            try
            {
                MenuInstaller.Uninstall();
                RefreshMenuState();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "移除失败：" + ex.Message, "出错了", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void RefreshMenuState()
        {
            bool installed = MenuInstaller.IsInstalled();
            _menuState.Text = installed
                ? "右键菜单：已添加（右键视频 →「无损旋转 · …」，共 4 条命令）"
                : "右键菜单：未添加，加一次之后就能在资源管理器里直接右键旋转";
            _menuState.ForeColor = installed ? Color.FromArgb(30, 130, 80) : Muted;
        }
    }

    /// <summary>用系统 API 直接拿工作区（Windows 的 DPI 虚拟化会让 WinForms 的数值不可靠）。</summary>
    public static class NativeScreen
    {
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool SystemParametersInfo(int action, int param, ref RECT rect, int winIni);

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, int flags);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr GetDesktopWindow();

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

        public static void MoveWindow(IntPtr hWnd, int x, int y, int w, int h)
        {
            const int SWP_NOZORDER = 0x0004;
            const int SWP_NOACTIVATE = 0x0010;
            try { SetWindowPos(hWnd, IntPtr.Zero, x, y, w, h, SWP_NOZORDER | SWP_NOACTIVATE); }
            catch { }
        }

        /// <summary>
        /// 用桌面窗口的矩形当屏幕边界。这条路径和 SetWindowPos 用同一套坐标系，
        /// 不会被系统 DPI 虚拟化坑到（SPI_GETWORKAREA 在本机会返回放大过的值）。
        /// </summary>
        public static Rectangle WorkArea()
        {
            try
            {
                RECT r = new RECT();
                if (GetWindowRect(GetDesktopWindow(), out r))
                {
                    int w = r.Right - r.Left;
                    int h = r.Bottom - r.Top;
                    if (w > 0 && h > 0) return new Rectangle(r.Left, r.Top, w, h);
                }
            }
            catch { }
            return Screen.PrimaryScreen.Bounds;
        }
    }

    /// <summary>把真实窗口 DPI 换算成几何缩放系数。</summary>
    public static class UiScale
    {        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr hWnd);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [System.Runtime.InteropServices.DllImport("gdi32.dll")]
        private static extern int GetDeviceCaps(IntPtr hDC, int index);

        public static float Get()
        {
            float dpi = 96f;
            try
            {
                IntPtr hdc = GetDC(IntPtr.Zero);
                if (hdc != IntPtr.Zero)
                {
                    int v = GetDeviceCaps(hdc, 88); // LOGPIXELSX
                    ReleaseDC(IntPtr.Zero, hdc);
                    if (v > 0) dpi = v;
                }
            }
            catch { }
            float s = dpi / 96f;
            if (s < 1f) s = 1f;
            if (s > 3f) s = 3f;
            return s;
        }
    }

    /// <summary>从"选择文件"进入时，让用户先选旋转方式的轻量弹窗。</summary>
    public class KindDialog : Form
    {
        public RotKind Kind;

        public KindDialog(int fileCount)
        {
            float s = UiScale.Get();
            AutoScaleMode = AutoScaleMode.None;
            Text = "选择旋转方式";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size((int)(420 * s), (int)(250 * s));
            BackColor = Color.White;
            Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular, GraphicsUnit.Point, 134);
            Padding = new Padding((int)(14 * s));

            Label lbl = new Label();
            lbl.Text = "要对这 " + fileCount + " 个视频做哪种旋转？";
            lbl.AutoSize = true;
            lbl.Location = new Point((int)(16 * s), (int)(16 * s));
            Controls.Add(lbl);

            string[] texts = new string[] { "顺时针 90°", "逆时针 90°", "旋转 180°", "清除旋转（复位）" };
            RotKind[] kinds = new RotKind[] { RotKind.CW90, RotKind.CCW90, RotKind.Rot180, RotKind.Reset };

            for (int i = 0; i < texts.Length; i++)
            {
                Button b = new Button();
                b.Text = texts[i];
                b.FlatStyle = FlatStyle.Flat;
                b.BackColor = i == 3 ? Color.White : Color.FromArgb(71, 86, 214);
                b.ForeColor = i == 3 ? Color.FromArgb(31, 36, 48) : Color.White;
                b.FlatAppearance.BorderColor = Color.FromArgb(206, 212, 222);
                b.FlatAppearance.BorderSize = i == 3 ? 1 : 0;
                b.Size = new Size((int)(188 * s), (int)(40 * s));
                b.Location = new Point((int)((16 + (i % 2) * 196) * s), (int)((54 + (i / 2) * 48) * s));
                RotKind k = kinds[i];
                b.Click += delegate { Kind = k; DialogResult = DialogResult.OK; Close(); };
                Controls.Add(b);
            }

            Button cancel = new Button();
            cancel.Text = "取消";
            cancel.FlatStyle = FlatStyle.Flat;
            cancel.BackColor = Color.White;
            cancel.Size = new Size((int)(78 * s), (int)(32 * s));
            cancel.Location = new Point(ClientSize.Width - (int)(94 * s), (int)(198 * s));
            cancel.FlatAppearance.BorderColor = Color.FromArgb(206, 212, 222);
            cancel.DialogResult = DialogResult.Cancel;
            Controls.Add(cancel);

            CancelButton = cancel;
        }
    }
}
