using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace VideoRotator
{
    internal static class Program
    {
        [System.Runtime.InteropServices.DllImport("shcore.dll")]
        private static extern int SetProcessDpiAwareness(int value);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        /// <summary>
        /// 显式声明"系统 DPI 感知"，这样在高分屏上界面不会被系统拉伸成模糊的位图。
        /// （manifest 里的 dpiAware 在某些环境下不生效，所以代码里再来一次）
        /// </summary>
        private static void EnableDpiAwareness()
        {
            try
            {
                if (SetProcessDpiAwareness(1) == 0) return; // 1 = PROCESS_SYSTEM_DPI_AWARE
            }
            catch { }
            try { SetProcessDPIAware(); }
            catch { }
        }

        [STAThread]
        private static void Main(string[] args)
        {
            EnableDpiAwareness();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            string action;
            RotKind kind;
            List<string> files;
            if (TryParseCommandLine(args, out action, out kind, out files))
            {
                try
                {
                    if (action == "install")
                    {
                        MenuInstaller.Install(Application.ExecutablePath);
                        MessageBox.Show("已添加到鼠标右键菜单。\n\n在资源管理器里右键 MP4 / MOV 视频，会看到「无损旋转 · 顺时针 90°」等 4 条命令。\n（Windows 11 需先点「显示更多选项」）",
                            "视频无损旋转", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }
                    if (action == "uninstall")
                    {
                        MenuInstaller.Uninstall();
                        MessageBox.Show("已从鼠标右键菜单中移除。", "视频无损旋转", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }
                    RunCli(kind, files);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("出错了：" + ex.Message, "视频无损旋转", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                return;
            }

            Application.Run(new MainForm());
        }

        private static bool TryParseCommandLine(string[] args, out string action, out RotKind kind, out List<string> files)
        {
            action = string.Empty;
            kind = RotKind.CW90;
            files = new List<string>();

            if (args == null || args.Length == 0) return false;

            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (string.IsNullOrEmpty(a)) continue;
                if (a.StartsWith("--") || a.StartsWith("-") && a.Length > 1 && !File.Exists(a))
                {
                    string flag = a.TrimStart('-').ToLowerInvariant();
                    if (flag == "rotate")
                    {
                        action = "rotate";
                        if (i + 1 < args.Length) { kind = Mp4Rotation.ParseKind(args[i + 1]); i++; }
                    }
                    else if (flag == "install") action = "install";
                    else if (flag == "uninstall") action = "uninstall";
                    continue;
                }
                files.Add(a);
            }
            return action.Length > 0;
        }

        private static void RunCli(RotKind kind, List<string> files)
        {
            if (files.Count == 0)
            {
                // 没有传文件（比如从菜单误点），直接打开界面
                Application.Run(new MainForm());
                return;
            }

            int ok = 0;
            int fail = 0;
            StringBuilder problems = new StringBuilder();

            foreach (string f in files)
            {
                RotateResult r = Mp4Rotation.Apply(f, kind);
                if (r.Ok)
                {
                    ok++;
                }
                else
                {
                    fail++;
                    problems.AppendLine("· " + Path.GetFileName(f) + "：" + r.Message);
                }
            }

            if (fail > 0)
            {
                string head = ok > 0 ? ("已处理 " + ok + " 个，" + fail + " 个失败：\r\n\r\n") : ("处理失败：\r\n\r\n");
                MessageBox.Show(head + problems.ToString(), "视频无损旋转", MessageBoxButtons.OK,
                    fail > 0 && ok == 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
                return;
            }

            string msg;
            if (files.Count == 1)
                msg = "已完成：" + Path.GetFileName(files[0]) + " → " + Mp4Rotation.KindText(kind);
            else
                msg = "已完成 " + ok + " 个视频 · " + Mp4Rotation.KindText(kind);

            using (ToastForm toast = new ToastForm(msg))
            {
                Application.Run(toast);
            }
        }
    }
}
