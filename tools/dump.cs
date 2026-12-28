using System;
using System.IO;

namespace VideoRotator
{
    // 开发用：控制台小工具，用来打印 MP4 里的显示矩阵
    internal static class DumpMain
    {
        private static void Main(string[] args)
        {
            if (args.Length == 0)
            {
                Console.WriteLine("usage: dump.exe <file> [rotate cw90|ccw90|180|reset]");
                return;
            }
            string path = args[0];
            Console.WriteLine(Mp4Rotation.GetInfo(path));
            if (args.Length >= 3 && args[1] == "rotate")
            {
                RotKind kind = Mp4Rotation.ParseKind(args[2]);
                RotateResult r = Mp4Rotation.Apply(path, kind);
                Console.WriteLine("RESULT ok=" + r.Ok + " msg=" + r.Message +
                    " old=" + Mp4Rotation.FormatAngle(r.OldAngle) + " new=" + Mp4Rotation.FormatAngle(r.NewAngle));
                Console.WriteLine(Mp4Rotation.GetInfo(path));
            }
        }
    }
}
