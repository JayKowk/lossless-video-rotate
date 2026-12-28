using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

// 开发用：把方形 PNG 转成多尺寸 .ico（16/32/48/64/128/256，32 位 BMP）
internal static class MakeIcon
{
    private static void Main(string[] args)
    {
        if (args.Length < 2)
        {
            Console.WriteLine("usage: makeicon <in.png> <out.ico>");
            return;
        }
        int[] sizes = new int[] { 16, 32, 48, 64, 128, 256 };
        List<byte[]> blobs = new List<byte[]>();
        using (Image src = Image.FromFile(args[0]))
        {
            foreach (int s in sizes)
            {
                blobs.Add(ToDib(src, s));
            }
        }

        using (FileStream fs = new FileStream(args[1], FileMode.Create, FileAccess.Write))
        {
            WriteU16(fs, 0);
            WriteU16(fs, 1);
            WriteU16(fs, (ushort)blobs.Count);
            int offset = 6 + 16 * blobs.Count;
            for (int i = 0; i < blobs.Count; i++)
            {
                int dim = sizes[i] >= 256 ? 0 : sizes[i];
                fs.WriteByte((byte)dim);
                fs.WriteByte((byte)dim);
                fs.WriteByte(0);
                fs.WriteByte(0);
                WriteU16(fs, 1);
                WriteU16(fs, 32);
                WriteU32(fs, (uint)blobs[i].Length);
                WriteU32(fs, (uint)offset);
                offset += blobs[i].Length;
            }
            foreach (byte[] b in blobs) fs.Write(b, 0, b.Length);
        }
        Console.WriteLine("ok: " + args[1]);
    }

    private static byte[] ToDib(Image src, int size)
    {
        using (Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb))
        using (Graphics g = Graphics.FromImage(bmp))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.SmoothingMode = SmoothingMode.HighQuality;
            g.Clear(Color.Transparent);
            g.DrawImage(src, 0, 0, size, size);
            g.Flush();
            using (MemoryStream ms = new MemoryStream())
            {
                // 40 字节 BITMAPINFOHEADER
                WriteU32(ms, 40);
                WriteU32(ms, (uint)size);
                WriteU32(ms, (uint)(size * 2));
                WriteU16(ms, 1);
                WriteU16(ms, 32);
                WriteU32(ms, 0);
                WriteU32(ms, (uint)(size * size * 4 + size)); // 粗略大小，读取方一般忽略
                WriteU32(ms, 0);
                WriteU32(ms, 0);
                WriteU32(ms, 0);
                WriteU32(ms, 0);

                // XOR：BGRA 自下而上
                for (int y = size - 1; y >= 0; y--)
                {
                    for (int x = 0; x < size; x++)
                    {
                        Color c = bmp.GetPixel(x, y);
                        ms.WriteByte(c.B);
                        ms.WriteByte(c.G);
                        ms.WriteByte(c.R);
                        ms.WriteByte(c.A);
                    }
                }

                // AND 掩码：每行按 4 字节对齐
                int maskRow = ((size + 31) / 32) * 4;
                for (int y = size - 1; y >= 0; y--)
                {
                    byte[] row = new byte[maskRow];
                    for (int x = 0; x < size; x++)
                    {
                        if (bmp.GetPixel(x, y).A == 0)
                        {
                            row[x / 8] |= (byte)(1 << (7 - (x % 8)));
                        }
                    }
                    ms.Write(row, 0, row.Length);
                }
                return ms.ToArray();
            }
        }
    }

    private static void WriteU16(Stream s, ushort v)
    {
        s.WriteByte((byte)(v & 0xFF));
        s.WriteByte((byte)(v >> 8));
    }

    private static void WriteU32(Stream s, uint v)
    {
        s.WriteByte((byte)(v & 0xFF));
        s.WriteByte((byte)((v >> 8) & 0xFF));
        s.WriteByte((byte)((v >> 16) & 0xFF));
        s.WriteByte((byte)((v >> 24) & 0xFF));
    }
}
