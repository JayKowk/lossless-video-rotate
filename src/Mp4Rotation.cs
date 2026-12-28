using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace VideoRotator
{
    /// <summary>四种旋转方式。（Reset = 清除旋转标记，回到编码时的原始方向）</summary>
    public enum RotKind
    {
        CW90,
        CCW90,
        Rot180,
        Reset
    }

    public class RotateResult
    {
        public string Path = string.Empty;
        public bool Ok;
        public string Message = string.Empty;
        public double OldAngle = -1;
        public double NewAngle = -1;
        public bool Changed;
    }

    /// <summary>
    /// 无损旋转核心：只改写 MP4/MOV 容器里 tkhd 的显示矩阵（display matrix），
    /// 不碰任何码流数据，因此不重新编码、画质与文件大小都不变，毫秒级完成。
    /// </summary>
    public static class Mp4Rotation
    {
        private const int One = 65536; // 16.16 定点小数里的 1.0

        private static readonly string[] Exts = new string[]
        {
            ".mp4", ".m4v", ".mov", ".3gp", ".3g2"
        };

        public static string[] SupportedExtensions
        {
            get { return Exts; }
        }

        public static string ExtensionFilter
        {
            get
            {
                StringBuilder sb = new StringBuilder();
                foreach (string e in Exts)
                {
                    if (sb.Length > 0) sb.Append(';');
                    sb.Append('*').Append(e);
                }
                return sb.ToString();
            }
        }

        public static bool IsSupportedFile(string path)
        {
            string ext = Path.GetExtension(path);
            if (string.IsNullOrEmpty(ext)) return false;
            ext = ext.ToLowerInvariant();
            foreach (string e in Exts)
            {
                if (e == ext) return true;
            }
            return false;
        }

        public static RotKind ParseKind(string text)
        {
            if (text == null) return RotKind.CW90;
            switch (text.Trim().ToLowerInvariant())
            {
                case "cw90":
                case "cw":
                case "right":
                    return RotKind.CW90;
                case "ccw90":
                case "ccw":
                case "left":
                    return RotKind.CCW90;
                case "180":
                case "rot180":
                    return RotKind.Rot180;
                case "reset":
                case "0":
                    return RotKind.Reset;
                default:
                    return RotKind.CW90;
            }
        }

        public static string KindText(RotKind kind)
        {
            switch (kind)
            {
                case RotKind.CW90: return "顺时针 90°";
                case RotKind.CCW90: return "逆时针 90°";
                case RotKind.Rot180: return "旋转 180°";
                default: return "清除旋转";
            }
        }

        public static double DeltaOf(RotKind kind)
        {
            switch (kind)
            {
                case RotKind.CW90: return 90.0;
                case RotKind.CCW90: return -90.0;
                case RotKind.Rot180: return 180.0;
                default: return 0.0;
            }
        }

        public static string FormatAngle(double deg)
        {
            if (deg < 0) return "-";
            double rounded = Math.Round(deg);
            if (Math.Abs(deg - rounded) < 0.05) return ((int)rounded).ToString(CultureInfo.InvariantCulture) + "°";
            return deg.ToString("0.0", CultureInfo.InvariantCulture) + "°";
        }

        // ---------------- 对外主入口 ----------------

        public static RotateResult Apply(string path, RotKind kind)
        {
            return Apply(path, kind, false);
        }

        public static RotateResult Apply(string path, RotKind kind, bool dryRun)
        {
            RotateResult r = new RotateResult();
            r.Path = path;
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                r.Message = "文件不存在";
                return r;
            }
            if (!IsSupportedFile(path))
            {
                r.Message = "该格式不支持无损旋转（仅 MP4 / MOV / M4V / 3GP 系列）";
                return r;
            }

            FileStream fs = null;
            try
            {
                fs = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.Read);
            }
            catch (UnauthorizedAccessException)
            {
                r.Message = "没有写权限（文件可能是只读的）";
                return r;
            }
            catch (IOException)
            {
                r.Message = "文件被占用，请先在其他程序里关闭它";
                return r;
            }

            try
            {
                return ApplyCore(fs, path, kind, dryRun);
            }
            catch (IOException ex)
            {
                r.Message = "读写失败：" + ex.Message;
                return r;
            }
            catch (Exception ex)
            {
                r.Message = "处理失败：" + ex.Message;
                return r;
            }
            finally
            {
                try { fs.Dispose(); }
                catch { }
            }
        }

        private static RotateResult ApplyCore(FileStream fs, string path, RotKind kind, bool dryRun)
        {
            RotateResult r = new RotateResult();
            r.Path = path;

            long len = fs.Length;
            if (len < 32)
            {
                r.Message = "文件太小，不是有效视频";
                return r;
            }

            List<Box> top = ListBoxes(fs, 0, len);
            Box moov = default(Box);
            bool hasMoov = false;
            bool hasMoof = false;
            string firstType = top.Count > 0 ? top[0].Type : string.Empty;
            foreach (Box b in top)
            {
                if (b.Type == "moov") { moov = b; hasMoov = true; }
                if (b.Type == "moof") hasMoof = true;
            }

            if (!hasMoov)
            {
                r.Message = "找不到 moov，不是标准 MP4/MOV 文件（可能已损坏或被截断）";
                return r;
            }

            List<long> matrixOffsets = new List<long>();
            List<int[]> matrices = new List<int[]>();

            List<Box> moovChildren = ListBoxes(fs, moov.ContentStart, moov.End);
            foreach (Box child in moovChildren)
            {
                if (child.Type == "cmov")
                {
                    r.Message = "该文件的 moov 是压缩存储的（cmov），暂不支持无损改写";
                    return r;
                }
                if (child.Type != "trak") continue;

                string handler = HandlerOf(fs, child);
                if (handler != "vide") continue;

                Box tkhd = default(Box);
                bool hasTkhd = false;
                foreach (Box c in ListBoxes(fs, child.ContentStart, child.End))
                {
                    if (c.Type == "tkhd") { tkhd = c; hasTkhd = true; break; }
                }
                if (!hasTkhd) continue;

                long moff = MatrixOffsetOf(fs, tkhd);
                if (moff < 0 || moff + 36 > tkhd.End)
                {
                    r.Message = "tkhd 结构异常，未做修改";
                    return r;
                }
                matrixOffsets.Add(moff);
                matrices.Add(ReadMatrix(fs, moff));
            }

            if (matrixOffsets.Count == 0)
            {
                r.Message = "文件里没有视频轨道（可能只有音频）";
                return r;
            }

            double oldAngle = AngleOf(matrices[0]);

            List<int[]> newMatrices = new List<int[]>();
            for (int i = 0; i < matrices.Count; i++)
            {
                string err;
                int[] nm = Compose(kind, matrices[i], out err);
                if (nm == null)
                {
                    r.Message = err != null ? err : "显示矩阵异常，已跳过";
                    return r;
                }
                newMatrices.Add(nm);
            }

            bool unchanged = true;
            for (int i = 0; i < matrices.Count; i++)
            {
                for (int k = 0; k < 9; k++)
                {
                    if (matrices[i][k] != newMatrices[i][k]) { unchanged = false; break; }
                }
                if (!unchanged) break;
            }

            r.OldAngle = oldAngle;
            r.NewAngle = kind == RotKind.Reset ? 0.0 : NormalizeDeg(oldAngle + DeltaOf(kind));
            r.Ok = true;

            if (unchanged)
            {
                r.Message = kind == RotKind.Reset ? "已经是原始方向，未修改" : "已经是该角度，未修改";
                return r;
            }

            if (dryRun)
            {
                r.Message = "（预览）未写入";
                return r;
            }

            // 先留一份原始字节，写失败时尽力恢复
            byte[] backup = new byte[36 * matrices.Count];
            for (int i = 0; i < matrices.Count; i++)
            {
                fs.Position = matrixOffsets[i];
                ReadFull(fs, backup, i * 36, 36);
            }

            try
            {
                for (int i = 0; i < matrices.Count; i++)
                {
                    byte[] buf = WriteMatrixBytes(newMatrices[i]);
                    fs.Position = matrixOffsets[i];
                    fs.Write(buf, 0, 36);
                }
                fs.Flush(true);
            }
            catch
            {
                try
                {
                    for (int i = 0; i < matrices.Count; i++)
                    {
                        fs.Position = matrixOffsets[i];
                        fs.Write(backup, i * 36, 36);
                    }
                    fs.Flush(true);
                }
                catch { }
                throw;
            }

            r.Message = hasMoof ? "已写入（注意：这是分片 MP4，部分播放器可能不读取旋转标记）" : "已写入";
            r.Changed = true;
            return r;
        }

        // ---------------- 诊断信息 ----------------

        public static string GetInfo(string path)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("文件: " + path);
            try
            {
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    List<Box> top = ListBoxes(fs, 0, fs.Length);
                    Box moov = default(Box);
                    bool hasMoov = false;
                    foreach (Box b in top)
                    {
                        sb.AppendLine("  top box: " + b.Type + "  size=" + (b.End - b.Start));
                        if (b.Type == "moov") { moov = b; hasMoov = true; }
                    }
                    if (!hasMoov)
                    {
                        sb.AppendLine("  没有 moov");
                        return sb.ToString();
                    }
                    foreach (Box child in ListBoxes(fs, moov.ContentStart, moov.End))
                    {
                        if (child.Type != "trak") continue;
                        string handler = HandlerOf(fs, child);
                        sb.AppendLine("  trak handler=" + handler);
                        if (handler != "vide") continue;
                        foreach (Box c in ListBoxes(fs, child.ContentStart, child.End))
                        {
                            if (c.Type != "tkhd") continue;
                            long moff = MatrixOffsetOf(fs, c);
                            int[] m = ReadMatrix(fs, moff);
                            double ang = AngleOf(m);
                            double det = (m[0] / (double)One) * (m[4] / (double)One) - (m[1] / (double)One) * (m[3] / (double)One);
                            sb.AppendLine("    tkhd size=" + (c.End - c.Start) + " matrixOffset=" + moff);
                            sb.AppendLine("    matrix=[");
                            sb.AppendLine(string.Format("      {0,6} {1,6} {2,6}", m[0], m[1], m[2]));
                            sb.AppendLine(string.Format("      {0,6} {1,6} {2,6}", m[3], m[4], m[5]));
                            sb.AppendLine(string.Format("      {0,6} {1,6} {2,6}", m[6], m[7], m[8]));
                            sb.AppendLine("    ]");                            sb.AppendLine("    angle=" + FormatAngle(ang) + "  det=" + det.ToString("0.00", CultureInfo.InvariantCulture));
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                sb.AppendLine("  读取出错: " + ex.Message);
            }
            return sb.ToString();
        }

        // ---------------- 矩阵数学 ----------------
        // 约定：顺时针角度 θ 对应 2x3 部分为 [[cos, sin], [-sin, cos]]（文件里的 a,b,c,d 顺序）。
        // 已用 ffmpeg 按播放器规则解码出帧、肉眼比对方向校准过（见 README 的验证说明）。

        public static double AngleOf(int[] m)
        {
            double a = m[0] / (double)One;
            double b = m[1] / (double)One;
            double theta = Math.Atan2(b, a) * 180.0 / Math.PI;
            return NormalizeDeg(theta);
        }

        public static double NormalizeDeg(double deg)
        {
            double d = deg % 360.0;
            if (d < 0) d += 360.0;
            return d;
        }

        private static double[,] RotationMatrix(double cwDeg)
        {
            double rad = cwDeg * Math.PI / 180.0;
            double cos = Math.Cos(rad);
            double sin = Math.Sin(rad);
            if (Math.Abs(cos) < 1e-12) cos = 0;
            if (Math.Abs(sin) < 1e-12) sin = 0;
            return new double[,] { { cos, sin, 0 }, { -sin, cos, 0 }, { 0, 0, 1 } };
        }

        private static int[] Compose(RotKind kind, int[] m, out string error)
        {
            error = null;
            if (kind == RotKind.Reset)
            {
                int[] ident = StandardMatrix(0);
                ident[8] = m[8];
                return ident;
            }
            double[,] r = RotationMatrix(DeltaOf(kind));
            double[,] src = new double[3, 3];
            src[0, 0] = m[0] / (double)One; src[0, 1] = m[1] / (double)One; src[0, 2] = m[2] / (double)One;
            src[1, 0] = m[3] / (double)One; src[1, 1] = m[4] / (double)One; src[1, 2] = m[5] / (double)One;
            src[2, 0] = m[6] / (double)One; src[2, 1] = m[7] / (double)One; src[2, 2] = m[8] / (double)One;

            // 拒绝损坏或镜像的矩阵
            double det = src[0, 0] * src[1, 1] - src[0, 1] * src[1, 0];
            if (Math.Abs(det) < 1e-3)
            {
                error = "显示矩阵异常（行列式为 0），已跳过";
                return null;
            }
            if (det < 0)
            {
                error = "该视频带镜像信息，无损旋转会导致画面错位，已跳过";
                return null;
            }

            double[,] p = new double[3, 3];
            for (int i = 0; i < 3; i++)
            {
                for (int j = 0; j < 3; j++)
                {
                    double s = 0;
                    for (int k = 0; k < 3; k++) s += r[i, k] * src[k, j];
                    p[i, j] = s;
                }
            }

            int[] result = new int[9];
            for (int i = 0; i < 3; i++)
            {
                for (int j = 0; j < 3; j++)
                {
                    double v = p[i, j] * One;
                    if (v > int.MaxValue) v = int.MaxValue;
                    if (v < int.MinValue) v = int.MinValue;
                    result[i * 3 + j] = (int)Math.Round(v);
                }
            }

            // 结果贴近 90° 的整数倍时吸附到标准矩阵，避免多次累加产生误差
            double ang2 = AngleOf(result);
            double nearest = Math.Round(ang2 / 90.0) * 90.0;
            double diff = Math.Abs(NormalizeDeg(ang2 - nearest));
            if (diff < 0.05 || diff > 359.95)
            {
                result = StandardMatrix(nearest);
            }

            // 保留原文件的第 9 个元素（ffmpeg / 苹果写的是 0x40000000，不是 1.0）
            result[8] = m[8];
            return result;
        }

        public static int[] StandardMatrix(double cwDeg)
        {
            // 标准 0/90/180/270 矩阵（16.16 定点，整数值）；第 9 个元素由调用方按原文件补齐
            int v = (int)Math.Round(NormalizeDeg(cwDeg) / 90.0) % 4;
            switch (v)
            {
                case 1: // 顺时针 90°
                    return new int[] { 0, One, 0, -One, 0, 0, 0, 0, One };
                case 2: // 180°
                    return new int[] { -One, 0, 0, 0, -One, 0, 0, 0, One };
                case 3: // 顺时针 270°（即逆时针 90°）
                    return new int[] { 0, -One, 0, One, 0, 0, 0, 0, One };
                default:
                    return new int[] { One, 0, 0, 0, One, 0, 0, 0, One };
            }
        }

        // ---------------- 底层读写 ----------------

        private struct Box
        {
            public string Type;
            public long Start;
            public long ContentStart;
            public long End;
        }

        private static void ReadFull(Stream s, byte[] buf, int offset, int count)
        {
            int got = 0;
            while (got < count)
            {
                int n = s.Read(buf, offset + got, count - got);
                if (n <= 0) throw new EndOfStreamException("文件被截断");
                got += n;
            }
        }

        private static uint BE32(byte[] b, int off)
        {
            return ((uint)b[off] << 24) | ((uint)b[off + 1] << 16) | ((uint)b[off + 2] << 8) | b[off + 3];
        }

        private static long BE64(byte[] b, int off)
        {
            long hi = BE32(b, off);
            long lo = BE32(b, off + 4);
            return (hi << 32) | lo;
        }

        private static byte[] WriteMatrixBytes(int[] m)
        {
            byte[] buf = new byte[36];
            for (int i = 0; i < 9; i++)
            {
                uint v = (uint)m[i];
                buf[i * 4] = (byte)(v >> 24);
                buf[i * 4 + 1] = (byte)(v >> 16);
                buf[i * 4 + 2] = (byte)(v >> 8);
                buf[i * 4 + 3] = (byte)v;
            }
            return buf;
        }

        private static int[] ReadMatrix(FileStream fs, long offset)
        {
            byte[] buf = new byte[36];
            fs.Position = offset;
            ReadFull(fs, buf, 0, 36);
            int[] m = new int[9];
            for (int i = 0; i < 9; i++)
            {
                m[i] = (int)BE32(buf, i * 4);
            }
            return m;
        }

        private static long MatrixOffsetOf(FileStream fs, Box tkhd)
        {
            byte[] v = new byte[4];
            fs.Position = tkhd.ContentStart;
            ReadFull(fs, v, 0, 4);
            int version = v[0];
            // version0: 4+4+4+4+4+4 = 24，再 8（reserved），再 8（layer/group/volume/reserved）
            // version1: 4+8+8+4+4+8 = 36，同上
            long matrixOffset = tkhd.ContentStart + (version == 1 ? 36L : 24L) + 8L + 8L;
            return matrixOffset;
        }

        private static List<Box> ListBoxes(FileStream fs, long start, long end)
        {
            List<Box> result = new List<Box>();
            long pos = start;
            byte[] head = new byte[16];
            while (pos >= 0 && pos + 8 <= end)
            {
                fs.Position = pos;
                int want = (int)Math.Min(16L, end - pos);
                try
                {
                    ReadFull(fs, head, 0, want);
                }
                catch
                {
                    break;
                }
                long size = (long)BE32(head, 0);
                string type = Encoding.ASCII.GetString(head, 4, 4);
                long headerLen = 8;
                if (size == 1)
                {
                    if (want < 16) break;
                    size = BE64(head, 8);
                    headerLen = 16;
                }
                else if (size == 0)
                {
                    size = end - pos;
                }
                if (size < headerLen || pos + size > end) break;

                Box b;
                b.Type = type;
                b.Start = pos;
                b.ContentStart = pos + headerLen;
                b.End = pos + size;
                result.Add(b);
                pos += size;
            }
            return result;
        }

        private static string HandlerOf(FileStream fs, Box trak)
        {
            foreach (Box c in ListBoxes(fs, trak.ContentStart, trak.End))
            {
                if (c.Type != "mdia") continue;
                foreach (Box d in ListBoxes(fs, c.ContentStart, c.End))
                {
                    if (d.Type != "hdlr") continue;
                    if (d.ContentStart + 12 > d.End) return string.Empty;
                    byte[] buf = new byte[4];
                    fs.Position = d.ContentStart + 8;
                    ReadFull(fs, buf, 0, 4);
                    return Encoding.ASCII.GetString(buf, 0, 4);
                }
            }
            return string.Empty;
        }
    }
}
