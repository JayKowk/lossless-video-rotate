using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

// 开发用：用 Shell 的 IContextMenu 真实构建右键菜单，把菜单树打印出来
// 用法: menutest.exe <文件路径> <输出txt> [variant]
internal static class MenuTestMain
{
    private const string RegPath = @"Software\Classes\SystemFileAssociations\.mp4\shell\VideoLosslessRotate";
    private const string StarPath = @"Software\Classes\*\shell\VideoLosslessRotate";
    private const string CtxPath = @"Software\Classes\SystemFileAssociations\.mp4\ContextMenus\VideoLosslessRotate";

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHParseDisplayName(string name, IntPtr pbc, out IntPtr pidl, uint sfgaoIn, out uint psfgaoOut);

    [DllImport("shell32.dll")]
    private static extern int SHBindToParent(IntPtr pidl, [MarshalAs(UnmanagedType.LPStruct)] Guid riid, out IShellFolder ppv, out IntPtr ppidlLast);

    [DllImport("user32.dll")]
    private static extern IntPtr CreatePopupMenu();

    [DllImport("user32.dll")]
    private static extern bool DestroyMenu(IntPtr hMenu);

    [DllImport("user32.dll")]
    private static extern int GetMenuItemCount(IntPtr hMenu);

    [DllImport("user32.dll")]
    private static extern IntPtr GetSubMenu(IntPtr hMenu, int nPos);

    [DllImport("user32.dll")]
    private static extern int GetMenuItemID(IntPtr hMenu, int nPos);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetMenuString(IntPtr hMenu, uint wIDItem, StringBuilder lpString, int nMaxCount, uint wFlags);

    private const uint MF_BYPOSITION = 0x400;

    [ComImport, Guid("000214F2-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IEnumIDList
    {
        [PreserveSig] int Next(int celt, out IntPtr rgelt, out int pceltFetched);
    }

    [ComImport, Guid("000214E6-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellFolder
    {
        [PreserveSig] int ParseDisplayName(IntPtr hwnd, IntPtr pbc, IntPtr psz, IntPtr pchEaten, IntPtr ppidl, IntPtr attrs);
        [PreserveSig] int EnumObjects(IntPtr hwnd, uint flags, IntPtr list);
        [PreserveSig] int BindToObject(IntPtr pidl, IntPtr pbc, IntPtr riid, IntPtr ppv);
        [PreserveSig] int BindToStorage(IntPtr pidl, IntPtr pbc, IntPtr riid, IntPtr ppv);
        [PreserveSig] int CompareIDs(IntPtr lParam, IntPtr pidl1, IntPtr pidl2);
        [PreserveSig] int CreateViewObject(IntPtr hwnd, IntPtr riid, IntPtr ppv);
        [PreserveSig] int GetAttributesOf(uint cidl, IntPtr apidl, IntPtr rgfInOut);
        [PreserveSig] int GetUIObjectOf(IntPtr hwnd, uint cidl, IntPtr apidl, IntPtr riid, IntPtr reserved, out IntPtr ppv);
    }

    [ComImport, Guid("000214E4-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IContextMenu
    {
        [PreserveSig] int QueryContextMenu(IntPtr hmenu, uint indexMenu, int idCmdFirst, int idCmdLast, uint uFlags);
        [PreserveSig] int InvokeCommand(IntPtr pici);
        [PreserveSig] int GetCommandString(IntPtr idCmd, uint uType, IntPtr reserved, IntPtr pszName, uint cchMax);
    }

    private static string Indent(int n)
    {
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < n; i++) sb.Append("    ");
        return sb.ToString();
    }

    private static void DumpMenu(IntPtr hMenu, int depth, StringBuilder outSb, ref int count)
    {
        int n = GetMenuItemCount(hMenu);
        for (int i = 0; i < n; i++)
        {
            int id = GetMenuItemID(hMenu, i);
            StringBuilder text = new StringBuilder(512);
            GetMenuString(hMenu, (uint)i, text, 512, MF_BYPOSITION);
            IntPtr sub = GetSubMenu(hMenu, i);
            string label = text.ToString();
            if (id == -1) label = "[SEPARATOR]";

            outSb.AppendLine(Indent(depth) + label + (sub != IntPtr.Zero ? "   <有子菜单>" : ""));
            count++;
            if (sub != IntPtr.Zero) DumpMenu(sub, depth + 1, outSb, ref count);
        }
    }

    private static readonly string[] VerbNames = new string[] { "cw90", "ccw90", "rot180", "reset" };
    private static readonly string[] VerbTexts = new string[] { "顺时针旋转 90°", "逆时针旋转 90°", "旋转 180°", "清除旋转（复位）" };
    // 待测程序的位置：优先环境变量 VR_EXE，否则找与本工具同目录或其上一层的 视频无损旋转.exe
    private static readonly string ExePath = ResolveExePath();

    private static string ResolveExePath()
    {
        string fromEnv = Environment.GetEnvironmentVariable("VR_EXE");
        if (!string.IsNullOrEmpty(fromEnv)) return fromEnv;

        string dir = AppDomain.CurrentDomain.BaseDirectory;
        string same = Path.Combine(dir, "视频无损旋转.exe");
        if (File.Exists(same)) return same;

        return Path.GetFullPath(Path.Combine(dir, "..", "视频无损旋转.exe"));
    }

    private static void WriteVerbChild(RegistryKey parentShellKey, int i)
    {
        using (RegistryKey sub = parentShellKey.CreateSubKey(VerbNames[i]))
        {
            sub.SetValue("MUIVerb", VerbTexts[i], RegistryValueKind.String);
            using (RegistryKey cmd = sub.CreateSubKey("command"))
            {
                cmd.SetValue(string.Empty, "\"" + ExePath + "\" --rotate " + VerbNames[i] + " \"%1\"", RegistryValueKind.String);
            }
        }
    }

    private static void ApplyVariant(string variant)
    {
        Registry.CurrentUser.DeleteSubKeyTree(RegPath, false);
        Registry.CurrentUser.DeleteSubKeyTree(StarPath, false);
        Registry.CurrentUser.DeleteSubKeyTree(CtxPath, false);
        // 清掉平铺方案的 4 个键
        using (RegistryKey s = Registry.CurrentUser.OpenSubKey(@"Software\Classes\SystemFileAssociations\.mp4\shell", true))
        {
            if (s != null)
            {
                string[] names = s.GetSubKeyNames();
                foreach (string n in names)
                    if (n.StartsWith("VideoRotate")) s.DeleteSubKeyTree(n, false);
            }
        }
        if (variant == "none") return;

        if (variant == "extsub" || variant == "extsub_star")
        {
            // 官方方式：父动词给 MUIVerb + ExtendedSubCommandsKey，子动词放在 ContextMenus 子键的 shell 下
            using (RegistryKey root = Registry.CurrentUser.CreateSubKey(RegPath))
            {
                root.SetValue("MUIVerb", "无损旋转视频", RegistryValueKind.String);
                root.SetValue("Icon", ExePath, RegistryValueKind.String);
                root.SetValue("ExtendedSubCommandsKey",
                    @"SystemFileAssociations\.mp4\ContextMenus\VideoLosslessRotate", RegistryValueKind.String);
            }
            using (RegistryKey shell = Registry.CurrentUser.CreateSubKey(CtxPath + @"\shell"))
            {
                for (int i = 0; i < VerbNames.Length; i++) WriteVerbChild(shell, i);
            }
            return;
        }

        if (variant == "direct_selfref" || variant == "direct_docstyle")
        {
            string dirPath = @"Software\Classes\.mp4\shell\VideoLosslessRotate";
            Registry.CurrentUser.DeleteSubKeyTree(dirPath, false);
            using (RegistryKey root = Registry.CurrentUser.CreateSubKey(dirPath))
            {
                root.SetValue("MUIVerb", "无损旋转视频", RegistryValueKind.String);
                root.SetValue("Icon", ExePath, RegistryValueKind.String);
                if (variant == "direct_selfref")
                {
                    root.SetValue("ExtendedSubCommandsKey", @".mp4\shell\VideoLosslessRotate", RegistryValueKind.String);
                    using (RegistryKey shell = root.CreateSubKey("shell"))
                        for (int i = 0; i < VerbNames.Length; i++) WriteVerbChild(shell, i);
                }
                else
                {
                    using (RegistryKey shell = root.CreateSubKey(@"ExtendedSubCommandsKey\Shell"))
                        for (int i = 0; i < VerbNames.Length; i++) WriteVerbChild(shell, i);
                }
            }
            return;
        }

        if (variant == "flat4")
        {
            using (RegistryKey shellRoot = Registry.CurrentUser.CreateSubKey(@"Software\Classes\SystemFileAssociations\.mp4\shell"))
            {
                for (int i = 0; i < VerbNames.Length; i++)
                {
                    using (RegistryKey k = shellRoot.CreateSubKey("VideoRotate" + (i + 1) + "-" + VerbNames[i]))
                    {
                        k.SetValue("MUIVerb", "无损旋转 · " + VerbTexts[i], RegistryValueKind.String);
                        k.SetValue("Icon", ExePath, RegistryValueKind.String);
                        k.SetValue("MultiSelectModel", "Player", RegistryValueKind.String);
                        using (RegistryKey cmd = k.CreateSubKey("command"))
                            cmd.SetValue(string.Empty, "\"" + ExePath + "\" --rotate " + VerbNames[i] + " \"%1\"", RegistryValueKind.String);
                    }
                }
            }
            return;
        }

        if (variant == "subhkcu" || variant == "subhklm")
        {
            // SubCommands + CommandStore 路线（subhklm 需要管理员）
            string storeRoot = (variant == "subhklm")
                ? @"HKLM\Software\Microsoft\Windows\CurrentVersion\Explorer\CommandStore\shell"
                : @"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\CommandStore\shell";
            RegistryKey storeBase = (variant == "subhklm")
                ? Registry.LocalMachine.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\CommandStore\shell", true)
                : Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\CommandStore\shell");
            if (storeBase == null)
            {
                Console.WriteLine("WARN: 无法写入 CommandStore（缺管理员权限）");
                return;
            }
            using (storeBase)
            {
                for (int i = 0; i < VerbNames.Length; i++)
                {
                    using (RegistryKey k = storeBase.CreateSubKey("VLR" + VerbNames[i]))
                    {
                        k.SetValue("MUIVerb", VerbTexts[i], RegistryValueKind.String);
                        k.SetValue("Icon", ExePath, RegistryValueKind.String);
                        using (RegistryKey cmd = k.CreateSubKey("command"))
                            cmd.SetValue(string.Empty, "\"" + ExePath + "\" --rotate " + VerbNames[i] + " \"%1\"", RegistryValueKind.String);
                    }
                }
            }
            using (RegistryKey root = Registry.CurrentUser.CreateSubKey(RegPath))
            {
                root.SetValue("MUIVerb", "无损旋转视频", RegistryValueKind.String);
                root.SetValue("Icon", ExePath, RegistryValueKind.String);
                root.SetValue("SubCommands", "VLRcw90;VLRccw90;VLRrot180;VLRreset", RegistryValueKind.String);
            }
            return;
        }

        if (variant == "docstyle")
        {
            // 文档写法：ExtendedSubCommandsKey 作为“子键”，里面再放 Shell\verb
            using (RegistryKey root = Registry.CurrentUser.CreateSubKey(RegPath))
            {
                root.SetValue("MUIVerb", "无损旋转视频", RegistryValueKind.String);
                root.SetValue("Icon", ExePath, RegistryValueKind.String);
                using (RegistryKey shell = root.CreateSubKey(@"ExtendedSubCommandsKey\Shell"))
                {
                    for (int i = 0; i < VerbNames.Length; i++) WriteVerbChild(shell, i);
                }
            }
            return;
        }

        string parentPath;
        string selfRef;
        if (variant == "selfref_star") { parentPath = StarPath; selfRef = @"*\shell\VideoLosslessRotate"; }
        else { parentPath = RegPath; selfRef = @"SystemFileAssociations\.mp4\shell\VideoLosslessRotate"; }

        using (RegistryKey root = Registry.CurrentUser.CreateSubKey(parentPath))
        {
            root.SetValue("MUIVerb", "无损旋转视频", RegistryValueKind.String);
            root.SetValue("Icon", ExePath, RegistryValueKind.String);
            if (variant == "selfref" || variant == "selfref_star")
                root.SetValue("ExtendedSubCommandsKey", selfRef, RegistryValueKind.String);
            if (variant == "nested_pos") root.SetValue("Position", "Top", RegistryValueKind.String);
            if (variant == "nested_multi") root.SetValue("MultiSelectModel", "Player", RegistryValueKind.String);
            using (RegistryKey shell = root.CreateSubKey("shell"))
            {
                for (int i = 0; i < VerbNames.Length; i++) WriteVerbChild(shell, i);
            }
        }
    }

    private static void Main(string[] args)
    {
        string file = args[0];
        string outFile = args[1];
        string variant = args.Length > 2 ? args[2] : "skip";

        if (variant != "skip") { ApplyVariant(variant); Console.WriteLine("step: variant done"); }

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("file: " + file);
        sb.AppendLine("variant: " + variant);

        IntPtr pidl = IntPtr.Zero;
        uint sfgao = 0;
        int hr = SHParseDisplayName(file, IntPtr.Zero, out pidl, 0, out sfgao);
        sb.AppendLine("SHParseDisplayName hr=0x" + hr.ToString("X8"));

        IShellFolder folder = null;
        IntPtr childPidl = IntPtr.Zero;
        Guid iidShellFolder = new Guid("000214E6-0000-0000-C000-000000000046");
        hr = SHBindToParent(pidl, iidShellFolder, out folder, out childPidl);
        sb.AppendLine("SHBindToParent hr=0x" + hr.ToString("X8"));
        Console.WriteLine("step: bind hr=0x" + hr.ToString("X8"));

        IntPtr ctxPtr = IntPtr.Zero;
        IntPtr apidlPtr = Marshal.AllocCoTaskMem(IntPtr.Size);
        Marshal.WriteIntPtr(apidlPtr, childPidl);
        IntPtr iidPtr = Marshal.AllocCoTaskMem(16);
        Marshal.StructureToPtr(new Guid("000214E4-0000-0000-C000-000000000046"), iidPtr, false);
        hr = folder.GetUIObjectOf(IntPtr.Zero, 1, apidlPtr, iidPtr, IntPtr.Zero, out ctxPtr);
        sb.AppendLine("GetUIObjectOf(IContextMenu) hr=0x" + hr.ToString("X8"));
        Console.WriteLine("step: ctx hr=0x" + hr.ToString("X8"));

        IContextMenu ctx = null;
        if (hr == 0 && ctxPtr != IntPtr.Zero)
        {
            ctx = (IContextMenu)Marshal.GetObjectForIUnknown(ctxPtr);
        }

        if (ctx != null)
        {
            Console.WriteLine("step: query start");
            IntPtr hmenu = CreatePopupMenu();
            int qhr = ctx.QueryContextMenu(hmenu, 0, 1, 0x7FFF, 0);
            sb.AppendLine("QueryContextMenu hr=0x" + qhr.ToString("X8") + "  itemCount=" + GetMenuItemCount(hmenu));
            sb.AppendLine("---------- 菜单树 ----------");
            int count = 0;
            DumpMenu(hmenu, 0, sb, ref count);
            sb.AppendLine("---------- 共 " + count + " 项 ----------");
            DestroyMenu(hmenu);
        }

        File.WriteAllText(outFile, sb.ToString(), Encoding.UTF8);
        Console.WriteLine("written: " + outFile);
    }
}
