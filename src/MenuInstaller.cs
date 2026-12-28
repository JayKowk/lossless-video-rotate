using System;
using System.IO;
using Microsoft.Win32;

namespace VideoRotator
{
    /// <summary>
    /// 通过注册表把菜单项挂到"文件关联"上，只写 HKCU（当前用户），不需要管理员权限。
    ///
    /// 结构（每个扩展名 4 个并列动词，不再使用二级子菜单）：
    ///   HKCU\Software\Classes\SystemFileAssociations\.mp4\shell\VideoRotate1-cw90
    ///                                                    \VideoRotate2-ccw90
    ///                                                    \VideoRotate3-rot180
    ///                                                    \VideoRotate4-reset
    /// 每个动词下：MUIVerb（显示文字）/ Icon / MultiSelectModel=Player（支持多选批量）/ command
    ///
    /// 为什么不是二级子菜单：Windows 的级联菜单（嵌套 shell\shell、ExtendedSubCommandsKey、
    /// SubCommands+CommandStore 三种写法）在实测的 Win11 上都无法展开——Shell 要么只画出
    /// 一级、要么把整条菜单隐藏。四个并列动词是最稳的做法，也在各版本 Windows 上一致可用。
    /// 动词键名前缀 VideoRotate1..4 保证菜单里的排列顺序固定。
    /// </summary>
    public static class MenuInstaller
    {
        // 单个动词键：SystemFileAssociations\{扩展名}\shell\{动词名}
        private const string VerbKey = @"Software\Classes\SystemFileAssociations\{0}\shell\{1}";

        // 旧版（二级子菜单）遗留键，安装/卸载时一并清理
        private const string LegacyParentKey = @"Software\Classes\SystemFileAssociations\{0}\shell\VideoLosslessRotate";
        private const string LegacyCtxKey = @"Software\Classes\SystemFileAssociations\{0}\ContextMenus\VideoLosslessRotate";
        private const string LegacyCommandStoreKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\CommandStore\shell";

        private static readonly string[] Exts = new string[] { ".mp4", ".m4v", ".mov", ".3gp", ".3g2" };

        // 顺序即菜单显示顺序（键名里的数字前缀决定枚举顺序）
        private static readonly string[,] Verbs = new string[,]
        {
            { "VideoRotate1-cw90",   "cw90",   "无损旋转 · 顺时针 90°" },
            { "VideoRotate2-ccw90",  "ccw90",  "无损旋转 · 逆时针 90°" },
            { "VideoRotate3-rot180", "rot180", "无损旋转 · 旋转 180°" },
            { "VideoRotate4-reset",  "reset",  "无损旋转 · 清除（复位）" }
        };

        private static string KeyName(int i)
        {
            return Verbs[i, 0];
        }

        private static string ArgName(int i)
        {
            return Verbs[i, 1];
        }

        private static string Text(int i)
        {
            return Verbs[i, 2];
        }

        private static int Count
        {
            get { return Verbs.GetLength(0); }
        }

        public static bool IsInstalled()
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(string.Format(VerbKey, ".mp4", KeyName(0))))
            {
                return k != null;
            }
        }

        public static void Install(string exePath)
        {
            if (!File.Exists(exePath)) throw new FileNotFoundException("找不到程序文件：" + exePath);

            foreach (string ext in Exts)
            {
                // 先清掉旧版子菜单结构，避免残留的 VideoLosslessRotate 干扰
                RemoveLegacy(ext);

                for (int i = 0; i < Count; i++)
                {
                    string key = string.Format(VerbKey, ext, KeyName(i));
                    using (RegistryKey verb = Registry.CurrentUser.CreateSubKey(key))
                    {
                        verb.SetValue("MUIVerb", Text(i), RegistryValueKind.String);
                        verb.SetValue("Icon", exePath, RegistryValueKind.String);
                        verb.SetValue("MultiSelectModel", "Player", RegistryValueKind.String);
                        using (RegistryKey cmd = verb.CreateSubKey("command"))
                        {
                            cmd.SetValue(string.Empty,
                                "\"" + exePath + "\" --rotate " + ArgName(i) + " \"%1\"",
                                RegistryValueKind.String);
                        }
                    }
                }
            }
        }

        public static void Uninstall()
        {
            foreach (string ext in Exts)
            {
                for (int i = 0; i < Count; i++)
                {
                    try
                    {
                        Registry.CurrentUser.DeleteSubKeyTree(string.Format(VerbKey, ext, KeyName(i)), false);
                    }
                    catch { }
                }
                RemoveLegacy(ext);
            }
            // 清掉调试期可能写进 HKCU CommandStore 的试验键（只删我们自己的 VLR 前缀，不动别人的）
            try
            {
                using (RegistryKey store = Registry.CurrentUser.OpenSubKey(LegacyCommandStoreKey, true))
                {
                    if (store != null)
                    {
                        foreach (string name in store.GetSubKeyNames())
                            if (name.StartsWith("VLR")) store.DeleteSubKeyTree(name, false);
                    }
                }
            }
            catch { }
            PruneEmpty(LegacyCommandStoreKey);
        }

        private static void RemoveLegacy(string ext)
        {
            try
            {
                Registry.CurrentUser.DeleteSubKeyTree(string.Format(LegacyParentKey, ext), false);
            }
            catch { }
            try
            {
                Registry.CurrentUser.DeleteSubKeyTree(string.Format(LegacyCtxKey, ext), false);
            }
            catch { }
            // 顺手清掉被我们掏空后残留的 shell / ContextMenus 空容器，别在注册表里留垃圾
            PruneEmpty(string.Format(@"Software\Classes\SystemFileAssociations\{0}\ContextMenus", ext));
            PruneEmpty(string.Format(@"Software\Classes\SystemFileAssociations\{0}\shell", ext));
        }

        private static void PruneEmpty(string path)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(path))
                {
                    if (k == null) return;
                    if (k.SubKeyCount > 0 || k.ValueCount > 0) return;
                }
                Registry.CurrentUser.DeleteSubKeyTree(path, false);
            }
            catch { }
        }

        /// <summary>菜单里那一组命令的统称（用于界面文案）</summary>
        public static string MenuText
        {
            get { return "无损旋转"; }
        }
    }
}
