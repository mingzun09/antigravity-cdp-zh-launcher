$ErrorActionPreference = 'Stop'

$ScriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$OutIco = Join-Path $ScriptDir 'app.ico'
$PreviewPng = $args[0]

$CSharpSource = @'
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

public static class IconGenerator
{
    public static void Generate(string icoPath, string pngPreviewPath)
    {
        int[] sizes = new int[] { 16, 24, 32, 48, 64, 128, 256 };
        byte[][] pngDatas = new byte[sizes.Length][];
        for (int i = 0; i < sizes.Length; i++)
        {
            using (Bitmap bmp = RenderIcon(sizes[i]))
            using (MemoryStream ms = new MemoryStream())
            {
                bmp.Save(ms, ImageFormat.Png);
                pngDatas[i] = ms.ToArray();
                if (sizes[i] == 256 && !string.IsNullOrEmpty(pngPreviewPath))
                {
                    bmp.Save(pngPreviewPath, ImageFormat.Png);
                }
            }
        }

        using (FileStream fs = new FileStream(icoPath, FileMode.Create, FileAccess.Write))
        using (BinaryWriter bw = new BinaryWriter(fs))
        {
            bw.Write((ushort)0);
            bw.Write((ushort)1);
            bw.Write((ushort)sizes.Length);
            int offset = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++)
            {
                int s = sizes[i];
                bw.Write((byte)(s >= 256 ? 0 : s));
                bw.Write((byte)(s >= 256 ? 0 : s));
                bw.Write((byte)0);
                bw.Write((byte)0);
                bw.Write((ushort)1);
                bw.Write((ushort)32);
                bw.Write((uint)pngDatas[i].Length);
                bw.Write((uint)offset);
                offset += pngDatas[i].Length;
            }
            for (int i = 0; i < sizes.Length; i++)
            {
                bw.Write(pngDatas[i]);
            }
        }
    }

    private static PointF Pt(float ox, float oy, float sc, float x, float y)
    {
        return new PointF(ox + x * sc, oy + y * sc);
    }

    private static Bitmap RenderIcon(int size)
    {
        Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.Transparent);

            float pad = size * 0.04f;
            float w = size - pad * 2f;
            float r = w * 0.24f;

            using (GraphicsPath bgPath = RoundedRect(pad, pad, w, w, r))
            using (LinearGradientBrush bgBrush = new LinearGradientBrush(
                new PointF(pad, pad),
                new PointF(pad + w, pad + w),
                Color.FromArgb(255, 30, 41, 82),
                Color.FromArgb(255, 15, 23, 42)))
            {
                g.FillPath(bgBrush, bgPath);
                using (Pen border = new Pen(Color.FromArgb(95, 147, 197, 253), Math.Max(1f, size * 0.024f)))
                {
                    g.DrawPath(border, bgPath);
                }
            }

            float ox = size * 0.07f;
            float oy = size * 0.05f;
            float sc = size * 0.85f / 18f;

            using (GraphicsPath arch = new GraphicsPath())
            {
                arch.AddBezier(Pt(ox, oy, sc, 7.1f, 1.8f), Pt(ox, oy, sc, 9.1f, 1.8f), Pt(ox, oy, sc, 10.6f, 3.6f), Pt(ox, oy, sc, 11.8f, 7.2f));
                arch.AddLine(Pt(ox, oy, sc, 11.8f, 7.2f), Pt(ox, oy, sc, 12.4f, 9.2f));
                arch.AddLine(Pt(ox, oy, sc, 12.4f, 9.2f), Pt(ox, oy, sc, 10.1f, 10.7f));
                arch.AddBezier(Pt(ox, oy, sc, 10.1f, 10.7f), Pt(ox, oy, sc, 9.1f, 9.0f), Pt(ox, oy, sc, 8.2f, 8.2f), Pt(ox, oy, sc, 7.1f, 8.2f));
                arch.AddBezier(Pt(ox, oy, sc, 7.1f, 8.2f), Pt(ox, oy, sc, 5.1f, 8.2f), Pt(ox, oy, sc, 3.8f, 10.9f), Pt(ox, oy, sc, 2.6f, 13.9f));
                arch.AddBezier(Pt(ox, oy, sc, 2.6f, 13.9f), Pt(ox, oy, sc, 2.1f, 14.9f), Pt(ox, oy, sc, 1.2f, 15.0f), Pt(ox, oy, sc, 0.9f, 14.3f));
                arch.AddBezier(Pt(ox, oy, sc, 0.9f, 14.3f), Pt(ox, oy, sc, 0.7f, 13.7f), Pt(ox, oy, sc, 1.2f, 12.0f), Pt(ox, oy, sc, 2.4f, 7.2f));
                arch.AddBezier(Pt(ox, oy, sc, 2.4f, 7.2f), Pt(ox, oy, sc, 3.6f, 3.6f), Pt(ox, oy, sc, 5.1f, 1.8f), Pt(ox, oy, sc, 7.1f, 1.8f));
                arch.CloseFigure();

                using (LinearGradientBrush archBrush = new LinearGradientBrush(
                    new PointF(0, 0), new PointF(size, size),
                    Color.FromArgb(255, 255, 255, 255),
                    Color.FromArgb(255, 147, 197, 253)))
                {
                    g.FillPath(archBrush, arch);
                }
            }

            float bSize = size * 0.44f;
            float bx = size - pad - bSize * 1.04f;
            float by = size - pad - bSize * 1.04f;
            float br = bSize * 0.28f;
            using (GraphicsPath badgePath = RoundedRect(bx, by, bSize, bSize, br))
            using (LinearGradientBrush badgeBrush = new LinearGradientBrush(
                new PointF(bx, by), new PointF(bx + bSize, by + bSize),
                Color.FromArgb(255, 59, 130, 246),
                Color.FromArgb(255, 124, 58, 237)))
            {
                using (Pen halo = new Pen(Color.FromArgb(255, 18, 26, 50), Math.Max(1.5f, size * 0.045f)))
                {
                    g.DrawPath(halo, badgePath);
                }
                g.FillPath(badgeBrush, badgePath);
            }

            float cx = bx + bSize * 0.5f;
            float cy = by + bSize * 0.5f;
            float stroke = Math.Max(1.2f, bSize * 0.11f);
            using (Pen whitePen = new Pen(Color.White, stroke))
            {
                whitePen.StartCap = LineCap.Round;
                whitePen.EndCap = LineCap.Round;
                whitePen.LineJoin = LineJoin.Round;
                float kw = bSize * 0.54f;
                float kh = bSize * 0.34f;
                g.DrawRectangle(whitePen, cx - kw * 0.5f, cy - kh * 0.5f, kw, kh);
                g.DrawLine(whitePen, cx, by + bSize * 0.17f, cx, by + bSize * 0.83f);
            }
        }
        return bmp;
    }

    private static GraphicsPath RoundedRect(float x, float y, float w, float h, float r)
    {
        GraphicsPath path = new GraphicsPath();
        float d = r * 2f;
        path.AddArc(x, y, d, d, 180, 90);
        path.AddArc(x + w - d, y, d, d, 270, 90);
        path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
        path.AddArc(x, y + h - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
'@

Add-Type -TypeDefinition $CSharpSource -ReferencedAssemblies System.Drawing
if ($PreviewPng) {
    $previewDir = Split-Path -Parent $PreviewPng
    if ($previewDir) { New-Item -ItemType Directory -Force -Path $previewDir | Out-Null }
}
[IconGenerator]::Generate($OutIco, $PreviewPng)
Get-Item $OutIco | Select-Object FullName, Length
