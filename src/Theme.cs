using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace NetFix
{
    internal static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(244, 247, 251);
        public static readonly Color Surface = Color.White;
        public static readonly Color Text = Color.FromArgb(15, 23, 42);
        public static readonly Color Muted = Color.FromArgb(100, 116, 139);
        public static readonly Color Faint = Color.FromArgb(148, 163, 184);
        public static readonly Color Border = Color.FromArgb(226, 232, 240);
        public static readonly Color Primary = Color.FromArgb(37, 99, 235);
        public static readonly Color PrimaryHover = Color.FromArgb(29, 78, 216);
        public static readonly Color PrimaryDown = Color.FromArgb(30, 64, 175);
        public static readonly Color Teal = Color.FromArgb(13, 148, 136);
        public static readonly Color TealHover = Color.FromArgb(15, 118, 110);
        public static readonly Color TealDown = Color.FromArgb(17, 94, 89);
        public static readonly Color GhostHover = Color.FromArgb(241, 245, 249);
        public static readonly Color GhostDown = Color.FromArgb(226, 232, 240);
        public static readonly Color GhostBorder = Color.FromArgb(203, 213, 225);
        public static readonly Color GhostText = Color.FromArgb(51, 65, 85);

        private static string _familyName;

        public static string FamilyName
        {
            get
            {
                if (_familyName == null)
                {
                    _familyName = ResolveFamily();
                }
                return _familyName;
            }
        }

        private static string ResolveFamily()
        {
            try
            {
                using (InstalledFontCollection collection = new InstalledFontCollection())
                {
                    string[] preferred = { "Microsoft YaHei UI", "Microsoft YaHei", "SimSun", "NSimSun", "Segoe UI", "Tahoma" };
                    foreach (string want in preferred)
                    {
                        foreach (FontFamily family in collection.Families)
                        {
                            if (string.Equals(family.Name, want, StringComparison.OrdinalIgnoreCase))
                            {
                                return family.Name;
                            }
                        }
                    }
                }
            }
            catch
            {
            }
            try
            {
                return SystemFonts.MessageBoxFont.FontFamily.Name;
            }
            catch
            {
                return "Microsoft Sans Serif";
            }
        }

        public static Font Font(float size, FontStyle style)
        {
            return new Font(FamilyName, size, style, GraphicsUnit.Point);
        }

        public static Color ToneFg(CheckState state)
        {
            switch (state)
            {
                case CheckState.Ok:
                    return Color.FromArgb(21, 128, 61);
                case CheckState.Warn:
                    return Color.FromArgb(180, 83, 9);
                case CheckState.Fail:
                    return Color.FromArgb(185, 28, 28);
                case CheckState.Running:
                    return Color.FromArgb(29, 78, 216);
                default:
                    return Color.FromArgb(100, 116, 139);
            }
        }

        public static Color ToneBg(CheckState state)
        {
            switch (state)
            {
                case CheckState.Ok:
                    return Color.FromArgb(220, 252, 231);
                case CheckState.Warn:
                    return Color.FromArgb(254, 243, 199);
                case CheckState.Fail:
                    return Color.FromArgb(254, 226, 226);
                case CheckState.Running:
                    return Color.FromArgb(219, 234, 254);
                default:
                    return Color.FromArgb(226, 232, 240);
            }
        }

        public static GraphicsPath RoundRect(RectangleF rect, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            if (rect.Width <= 0f || rect.Height <= 0f)
            {
                return path;
            }

            float diameter = radius * 2f;
            if (diameter > rect.Width)
            {
                diameter = rect.Width;
            }
            if (diameter > rect.Height)
            {
                diameter = rect.Height;
            }
            if (diameter <= 0.01f)
            {
                path.AddRectangle(rect);
                path.CloseFigure();
                return path;
            }

            path.AddArc(rect.X, rect.Y, diameter, diameter, 180f, 90f);
            path.AddArc(rect.Right - diameter, rect.Y, diameter, diameter, 270f, 90f);
            path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0f, 90f);
            path.AddArc(rect.X, rect.Bottom - diameter, diameter, diameter, 90f, 90f);
            path.CloseFigure();
            return path;
        }

        public static void DrawCard(Graphics g, float width, float height, float radius, float scale)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            float bottomSpace = 3f * scale;

            RectangleF shadowRect = new RectangleF(1f, 2f * scale, Math.Max(1f, width - 2f), Math.Max(1f, height - bottomSpace - 1f));
            using (GraphicsPath shadow = RoundRect(shadowRect, radius))
            using (SolidBrush shadowBrush = new SolidBrush(Color.FromArgb(16, 15, 23, 42)))
            {
                g.FillPath(shadowBrush, shadow);
            }

            RectangleF cardRect = new RectangleF(0.5f, 0.5f, Math.Max(1f, width - 1.5f), Math.Max(1f, height - bottomSpace - 1f));
            using (GraphicsPath card = RoundRect(cardRect, radius))
            using (SolidBrush cardBrush = new SolidBrush(Surface))
            using (Pen border = new Pen(Border, Math.Max(1f, scale)))
            {
                g.FillPath(cardBrush, card);
                g.DrawPath(border, card);
            }
        }
    }
}
