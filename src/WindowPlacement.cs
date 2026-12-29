using System;
using System.Drawing;
using System.Windows.Forms;

namespace Pcoffee
{
    internal static class WindowPlacement
    {
        public static void Restore(Form form, string key, Form owner)
        {
            int x = Loc.GetInt(key + "_x", int.MinValue);
            int y = Loc.GetInt(key + "_y", int.MinValue);
            if (x != int.MinValue && y != int.MinValue)
            {
                form.StartPosition = FormStartPosition.Manual;
                form.Location = Clamp(new Point(x, y), form.Size);
                return;
            }
            form.StartPosition = owner != null ? FormStartPosition.CenterParent : FormStartPosition.CenterScreen;
        }

        public static void Save(Form form, string key)
        {
            Loc.SetInt(key + "_x", form.Location.X);
            Loc.SetInt(key + "_y", form.Location.Y);
            Loc.Save();
        }

        public static Point Clamp(Point location, Size size)
        {
            Screen target = Screen.PrimaryScreen;
            int bestArea = 0;
            Rectangle desired = new Rectangle(location, size);
            foreach (Screen screen in Screen.AllScreens)
            {
                Rectangle inter = Rectangle.Intersect(desired, screen.WorkingArea);
                int area = inter.Width > 0 && inter.Height > 0 ? inter.Width * inter.Height : 0;
                if (area > bestArea)
                {
                    bestArea = area;
                    target = screen;
                }
            }
            if (bestArea == 0)
            {
                foreach (Screen screen in Screen.AllScreens)
                {
                    if (screen.WorkingArea.Contains(location))
                    {
                        target = screen;
                        break;
                    }
                }
            }
            Rectangle areaRect = target.WorkingArea;
            int left = location.X;
            int top = location.Y;
            if (size.Width <= areaRect.Width)
            {
                if (left < areaRect.Left) left = areaRect.Left;
                if (left + size.Width > areaRect.Right) left = areaRect.Right - size.Width;
            }
            else
            {
                left = areaRect.Left;
            }
            if (size.Height <= areaRect.Height)
            {
                if (top < areaRect.Top) top = areaRect.Top;
                if (top + size.Height > areaRect.Bottom) top = areaRect.Bottom - size.Height;
            }
            else
            {
                top = areaRect.Top;
            }
            return new Point(left, top);
        }
    }
}
