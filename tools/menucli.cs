using System;
using VideoRotator;

// 开发用：命令行安装/卸载右键菜单（不弹窗），验证注册表用
internal static class MenuCliMain
{
    private static void Main(string[] args)
    {
        if (args.Length >= 1 && args[0] == "install")
        {
            MenuInstaller.Install(args.Length > 1 ? args[1] : System.Reflection.Assembly.GetEntryAssembly().Location);
            Console.WriteLine("installed: " + MenuInstaller.IsInstalled());
            return;
        }
        MenuInstaller.Uninstall();
        Console.WriteLine("uninstalled: installed=" + MenuInstaller.IsInstalled());
    }
}
