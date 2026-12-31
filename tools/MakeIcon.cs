using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

public static class MakeIcon
{
    public static int Main(string[] args)
    {
        if (args.Length < 1)
        {
            Console.Error.WriteLine("usage: MakeIcon.exe output.ico");
            return 2;
        }

        int[] sizes = { 16, 20, 24, 32, 40, 48, 64, 128, 256 };
        List<byte[]> images = new List<byte[]>();
        foreach (int size in sizes)
        {
            using (Bitmap bitmap = Render(size))
            using (MemoryStream stream = new MemoryStream())
            {
                bitmap.Save(stream, ImageFormat.Png);
                images.Add(stream.ToArray());
            }
        }

        using (FileStream file = File.Create(args[0]))
        using (BinaryWriter writer = new BinaryWriter(file))
        {
            writer.Write((ushort)0);
            writer.Write((ushort)1);
            writer.Write((ushort)sizes.Length);

            int offset = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++)
            {
                byte dimension = (byte)(sizes[i] >= 256 ? 0 : sizes[i]);
                writer.Write(dimension);
                writer.Write(dimension);
                writer.Write((byte)0);
                writer.Write((byte)0);
                writer.Write((ushort)1);
                writer.Write((ushort)32);
                writer.Write((uint)images[i].Length);
                writer.Write((uint)offset);
                offset += images[i].Length;
            }

            foreach (byte[] image in images)
            {
                writer.Write(image);
            }
        }
        return 0;
    }

    private static Bitmap Render(int size)
    {
        Bitmap bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(bitmap))
        {
            g.Clear(Color.Transparent);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.CompositingQuality = CompositingQuality.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;

            float s = size;
            RectangleF rect = new RectangleF(0.5f, 0.5f, s - 1f, s - 1f);
            float radius = s * 0.24f;
            using (GraphicsPath path = RoundedRect(rect, radius))
            using (LinearGradientBrush brush = new LinearGradientBrush(new RectangleF(0f, 0f, s, s), Color.FromArgb(37, 99, 235), Color.FromArgb(14, 165, 233), 50f))
            {
                g.FillPath(brush, path);
            }

            // Wi-Fi symbol
            float cx = s * 0.5f;
            float cy = s * 0.755f;
            using (Pen pen = new Pen(Color.White, Math.Max(1.4f, s * 0.085f)))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                float[] radii = { 0.20f, 0.34f, 0.48f };
                foreach (float factor in radii)
                {
                    float r = s * factor;
                    g.DrawArc(pen, cx - r, cy - r, r * 2f, r * 2f, 225f, 90f);
                }
            }
            float dot = s * 0.075f;
            using (SolidBrush white = new SolidBrush(Color.White))
            {
                g.FillEllipse(white, cx - dot, cy - dot, dot * 2f, dot * 2f);
            }

            if (size >= 24)
            {
                float badge = s * 0.36f;
                float bx = s - badge - 1f;
                float by = s - badge - 1f;
                using (SolidBrush green = new SolidBrush(Color.FromArgb(34, 197, 94)))
                {
                    g.FillEllipse(green, bx, by, badge, badge);
                }
                using (Pen ring = new Pen(Color.White, Math.Max(1.2f, s * 0.058f)))
                {
                    g.DrawEllipse(ring, bx, by, badge, badge);
                }
                using (Pen check = new Pen(Color.White, Math.Max(1.3f, s * 0.068f)))
                {
                    check.StartCap = LineCap.Round;
                    check.EndCap = LineCap.Round;
                    check.LineJoin = LineJoin.Round;
                    PointF[] points =
                    {
                        new PointF(bx + badge * 0.26f, by + badge * 0.53f),
                        new PointF(bx + badge * 0.44f, by + badge * 0.70f),
                        new PointF(bx + badge * 0.75f, by + badge * 0.31f)
                    };
                    g.DrawLines(check, points);
                }
            }
        }
        return bitmap;
    }

    private static GraphicsPath RoundedRect(RectangleF rect, float radius)
    {
        GraphicsPath path = new GraphicsPath();
        float d = radius * 2f;
        if (d > rect.Width)
        {
            d = rect.Width;
        }
        if (d > rect.Height)
        {
            d = rect.Height;
        }
        path.AddArc(rect.X, rect.Y, d, d, 180f, 90f);
        path.AddArc(rect.Right - d, rect.Y, d, d, 270f, 90f);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0f, 90f);
        path.AddArc(rect.X, rect.Bottom - d, d, d, 90f, 90f);
        path.CloseFigure();
        return path;
    }
}
