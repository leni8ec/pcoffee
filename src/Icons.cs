using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;

namespace Pcoffee
{
    internal static class Icons
    {
        // Fixed slots, order: hold, sleep, awake.
        // Color dots sit on one circle of radius R around the icon center at fixed angles.
        private const double Radius = 12.75;
        private static readonly double[] ColorAnglesDeg = new[] { -40.0, -75.0, -5.0 };
        // Upward triangle INSIDE the cup body: base = hold (left) + sleep (right), apex = awake.
        // Lucide cup inner walls at 32px: x = 5.0 and x = 21.0 -> center x = 13.0.
        // Dot centers: hold (9,21), sleep (17,21), awake (13,16), i.e. 4x4 rects symmetric about x = 13.
        // Coordinates in 32px space; drawn at 64px and downsampled for smooth round dots.
        private static readonly Rectangle[] MonoDots = new[]
        {
            new Rectangle(7, 19, 4, 4),  // hold: lower left, center (9,21)
            new Rectangle(15, 19, 4, 4), // sleep: lower right, center (17,21)
            new Rectangle(11, 14, 4, 4)  // awake: upper apex, center (13,16)
        };

        private static Rectangle ColorDot(double angleDeg)
        {
            double rad = angleDeg * Math.PI / 180.0;
            double cx = 16.0 + Radius * Math.Cos(rad);
            double cy = 16.0 + Radius * Math.Sin(rad);
            return new Rectangle((int)Math.Round(cx - 3.5), (int)Math.Round(cy - 3.5), 7, 7);
        }

        // active[0..2] = hold, sleep, awake timers enabled; locked = a program lease holds sleep.
        public static Icon Make(string theme, bool awake, bool[] active, bool locked)
        {
            return theme == "mono" ? MakeMono(awake, active, locked) : MakeColor(awake, active, locked);
        }

        private static void DrawLockBadge(Graphics g, float scale, Color badgeColor, Color glyphColor)
        {
            float cx = 6.5f * scale;
            float cy = 26.5f * scale;
            float radius = 4.8f * scale;
            using (var badge = new SolidBrush(badgeColor))
                g.FillEllipse(badge, cx - radius, cy - radius, radius * 2f, radius * 2f);
            using (var shackle = new Pen(glyphColor, 1.15f * scale))
                g.DrawArc(shackle, 5.0f * scale, 22.8f * scale, 3.0f * scale, 4.0f * scale, 180f, 180f);
            using (var body = new SolidBrush(glyphColor))
                g.FillRectangle(body, 4.5f * scale, 24.8f * scale, 4.0f * scale, 3.4f * scale);
        }

        // Clone owns an independent HICON; release the temporary bitmap handle.
        private static Icon FromBitmap(Bitmap bmp)
        {
            IntPtr handle = bmp.GetHicon();
            try { return (Icon)Icon.FromHandle(handle).Clone(); }
            finally { Native.DestroyIcon(handle); }
        }

        private static Icon MakeColor(bool awake, bool[] active, bool locked)
        {
            using (var bmp = new Bitmap(32, 32))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                Color fill = awake
                    ? Color.FromArgb(169, 113, 69)   // muted coffee brown
                    : Color.FromArgb(110, 118, 130); // slate grey
                // Dots are always brighter than the base icon.
                Color dotColor = awake
                    ? Color.FromArgb(255, 201, 102)
                    : Color.FromArgb(169, 113, 69);
                using (var brush = new SolidBrush(fill))
                    g.FillEllipse(brush, 2, 2, 28, 28);
                using (var pen = new Pen(Color.White, 2.2f))
                {
                    g.DrawArc(pen, 8, 8, 16, 16, 0, 280);
                    g.DrawLine(pen, 16, 16, 16, 10);
                }
                using (var dot = new SolidBrush(dotColor))
                {
                    for (int i = 0; i < ColorAnglesDeg.Length && i < active.Length; i++)
                        if (active[i]) g.FillEllipse(dot, ColorDot(ColorAnglesDeg[i]));
                }
                if (locked)
                    DrawLockBadge(g, 1f, Color.FromArgb(255, 236, 200), Color.FromArgb(88, 54, 28));
                return FromBitmap(bmp);
            }
        }

        // Exact Lucide "coffee" geometry (ISC, see assets/LUCIDE-LICENSE.txt):
        // off = black cup without steam, on = white cup with three steam strokes.
        // The timer dot triangle is drawn inside the cup body.
        private static Icon MakeMono(bool awake, bool[] active, bool locked)
        {
            string resource = awake ? "icon.cup.steam.png" : "icon.cup.png";
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
            {
                if (stream == null) return MakeColor(awake, active, locked);
                using (var source = new Bitmap(stream))
                using (var hi = new Bitmap(64, 64))
                using (var bmp = new Bitmap(32, 32))
                {
                    for (int y = 0; y < 64; y++)
                    {
                        for (int x = 0; x < 64; x++)
                        {
                            Color c = source.GetPixel(x, y);
                            hi.SetPixel(x, y, awake
                                ? Color.FromArgb(c.A, 245, 245, 245)
                                : Color.FromArgb(c.A, 15, 15, 15));
                        }
                    }
                    using (var g = Graphics.FromImage(hi))
                    using (var dot = new SolidBrush(Color.FromArgb(245, 245, 245)))
                    {
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        for (int i = 0; i < MonoDots.Length && i < active.Length; i++)
                        {
                            if (!active[i]) continue;
                            Rectangle r = MonoDots[i];
                            g.FillEllipse(dot, r.X * 2, r.Y * 2, r.Width * 2, r.Height * 2);
                        }
                        if (locked)
                            DrawLockBadge(g, 2f, Color.FromArgb(15, 15, 15), Color.FromArgb(245, 245, 245));
                    }
                    using (var g = Graphics.FromImage(bmp))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.DrawImage(hi, 0, 0, 32, 32);
                    }
                    return FromBitmap(bmp);
                }
            }
        }
    }
}
