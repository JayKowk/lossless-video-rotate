using System;
using System.IO;

namespace VideoRotator
{
    // 开发用：命令行验证右键菜单的注册表写入 / 删除
    internal static class RegTestMain
    {
        private static void Main(string[] args)
        {
            string cmd = args.Length > 0 ? args[0] : "check";
            string exe = Path.Combine(Environment.GetEnvironmentVariable("VR_EXE") ?? "C:\\x.exe", "");
            if (cmd == "install")
            {
                MenuInstaller.Install(exe);
                Console.WriteLine("installed");
            }
            else if (cmd == "uninstall")
            {
                MenuInstaller.Uninstall();
                Console.WriteLine("uninstalled");
            }
            Console.WriteLine("IsInstalled=" + MenuInstaller.IsInstalled());
        }
    }
}
