using System;
using System.Collections.Generic;
using System.Drawing;

namespace NBlox
{
    public sealed class Outline
    {
        readonly List<char> ops = new List<char>();
        readonly List<float> xy = new List<float>();

        public bool Empty { get { return ops.Count == 0; } }

        public void MoveTo(float x, float y) { ops.Add('M'); xy.Add(x); xy.Add(y); }
        public void LineTo(float x, float y) { ops.Add('L'); xy.Add(x); xy.Add(y); }

        public void CurveTo(float cx, float cy, float x, float y)
        {
            ops.Add('Q');
            xy.Add(cx); xy.Add(cy); xy.Add(x); xy.Add(y);
        }

        public void Append(Outline o, float scaleX, float scaleY, float x, float y)
        {
            ops.AddRange(o.ops);
            for (int i = 0; i < o.xy.Count; i += 2)
            {
                xy.Add(o.xy[i] * scaleX + x);
                xy.Add(o.xy[i + 1] * scaleY + y);
            }
        }

        public void Flatten(float[] m, bool close, Action<float, float, float, float> segment)
        {
            float sx = 0, sy = 0, x = 0, y = 0;
            int n = 0;
            foreach (char op in ops)
            {
                float ax = xy[n] * m[0] + xy[n + 1] * m[2] + m[4], ay = xy[n] * m[1] + xy[n + 1] * m[3] + m[5];
                n += 2;
                if (op == 'M')
                {
                    if (close && (x != sx || y != sy)) segment(x, y, sx, sy);
                    sx = ax; sy = ay;
                }
                else if (op == 'L') segment(x, y, ax, ay);
                else
                {
                    float ex = xy[n] * m[0] + xy[n + 1] * m[2] + m[4], ey = xy[n] * m[1] + xy[n + 1] * m[3] + m[5];
                    n += 2;
                    float bend = Math.Abs(x - 2 * ax + ex) + Math.Abs(y - 2 * ay + ey);
                    int steps = Math.Max(1, Math.Min(64, (int)Math.Ceiling(Math.Sqrt(bend * 2.5f))));
                    float px = x, py = y;
                    for (int i = 1; i <= steps; i++)
                    {
                        float t = (float)i / steps, u = 1 - t;
                        float qx = u * u * x + 2 * u * t * ax + t * t * ex, qy = u * u * y + 2 * u * t * ay + t * t * ey;
                        segment(px, py, qx, qy);
                        px = qx; py = qy;
                    }
                    ax = ex; ay = ey;
                }
                x = ax; y = ay;
            }
            if (close && (x != sx || y != sy)) segment(x, y, sx, sy);
        }

        public bool Contains(PointF p)
        {
            bool inside = false;
            Flatten(Canvas.Identity, true, delegate(float x0, float y0, float x1, float y1)
            {
                if (y0 > p.Y != y1 > p.Y && p.X < (x1 - x0) * (p.Y - y0) / (y1 - y0) + x0) inside = !inside;
            });
            return inside;
        }
    }

    public sealed class Gradient
    {
        public PointF From, To;
        public readonly List<KeyValuePair<float, Color>> Stops = new List<KeyValuePair<float, Color>>();

        public Color At(float t)
        {
            int i = 1;
            while (i < Stops.Count - 1 && t > Stops[i].Key) i++;
            KeyValuePair<float, Color> a = Stops[i - 1], b = Stops[i];
            float f = t <= a.Key ? 0 : t >= b.Key ? 1 : (t - a.Key) / (b.Key - a.Key);
            return Color.FromArgb((int)(a.Value.R + (b.Value.R - a.Value.R) * f),
                (int)(a.Value.G + (b.Value.G - a.Value.G) * f), (int)(a.Value.B + (b.Value.B - a.Value.B) * f));
        }
    }

    public sealed class Canvas
    {
        public static readonly float[] Identity = { 1, 0, 0, 1, 0, 0 };

        public readonly int Width, Height;
        public readonly int[] Pixels;
        public float[] M = Identity;

        readonly float[] area;
        readonly int stride;
        int left, right, top, bottom;

        public Canvas(int width, int height)
        {
            Width = width;
            Height = height;
            Pixels = new int[width * height];
            stride = width + 3;
            area = new float[stride * height];
        }

        public static float[] Combine(float[] m, float[] outer)
        {
            return new float[]
            {
                m[0] * outer[0] + m[1] * outer[2], m[0] * outer[1] + m[1] * outer[3],
                m[2] * outer[0] + m[3] * outer[2], m[2] * outer[1] + m[3] * outer[3],
                m[4] * outer[0] + m[5] * outer[2] + outer[4], m[4] * outer[1] + m[5] * outer[3] + outer[5]
            };
        }

        public void DrawBackdrop(PointF origin, float scale, Color background, Color line)
        {
            double period = 6 * scale, first = 2 * origin.X + origin.Y + 3 * scale, root5 = Math.Sqrt(5);
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                {
                    double d = (2 * (x + 0.5) + y + 0.5 - first) % period;
                    if (d < 0) d += period;
                    double cover = 1 - Math.Min(d, period - d) / root5;
                    Pixels[y * Width + x] = Mix(background.ToArgb(), line.ToArgb(), (int)(Math.Max(0, cover) * 256));
                }
        }

        public void FillRectangle(float x, float y, float w, float h, Color c)
        {
            Outline o = new Outline();
            o.MoveTo(x, y); o.LineTo(x + w, y); o.LineTo(x + w, y + h); o.LineTo(x, y + h);
            Fill(o, c);
        }

        public void Fill(Outline o, Color c)
        {
            if (c.A == 0) return;
            Begin();
            o.Flatten(M, true, Edge);
            Paint(delegate { return c; });
        }

        public void Fill(Outline o, Gradient g, Tint tint)
        {
            Begin();
            o.Flatten(M, true, Edge);
            float from = g.From.Y * M[3] + M[5], length = (g.To.Y - g.From.Y) * M[3];
            Paint(delegate(int y) { return tint.Apply(g.At((y + 0.5f - from) / length)); });
        }

        public void Stroke(Outline o, float width, Color c)
        {
            if (c.A == 0) return;
            float scale = (float)Math.Sqrt(Math.Abs(M[0] * M[3] - M[1] * M[2]));
            float r = Math.Max(width * scale, 1) / 2;
            Begin();
            o.Flatten(M, false, delegate(float x0, float y0, float x1, float y1)
            {
                double angle = Math.Atan2(y1 - y0, x1 - x0) - Math.PI / 2;
                const int Steps = 8;
                float fx = 0, fy = 0, px = 0, py = 0;
                for (int i = 0; i < 2 * (Steps + 1); i++)
                {
                    bool far = i <= Steps;
                    double a = angle + Math.PI * (far ? i : i - 1) / Steps;
                    float x = (far ? x1 : x0) + (float)Math.Cos(a) * r, y = (far ? y1 : y0) + (float)Math.Sin(a) * r;
                    if (i == 0) { fx = x; fy = y; }
                    else Edge(px, py, x, y);
                    px = x; py = y;
                }
                Edge(px, py, fx, fy);
            });
            Paint(delegate { return c; });
        }

        void Begin()
        {
            left = Width; right = -1;
            top = Height; bottom = -1;
        }

        void Edge(float x0, float y0, float x1, float y1)
        {
            if (y0 == y1) return;
            float dir = 1;
            if (y0 > y1)
            {
                float t = x0; x0 = x1; x1 = t;
                t = y0; y0 = y1; y1 = t;
                dir = -1;
            }
            if (y1 <= 0 || y0 >= Height) return;
            float slope = (x1 - x0) / (y1 - y0), x = x0;
            if (y0 < 0) { x -= y0 * slope; y0 = 0; }
            int last = Math.Min(Height, (int)Math.Ceiling(y1));
            top = Math.Min(top, (int)y0);
            bottom = Math.Max(bottom, last - 1);
            for (int row = (int)y0; row < last; row++)
            {
                float dy = Math.Min(row + 1, y1) - Math.Max(row, y0), next = x + slope * dy, d = dy * dir;
                float a = Math.Min(x, next), b = Math.Max(x, next);
                x = next;
                a = Math.Max(0, Math.Min(Width, a));
                b = Math.Max(0, Math.Min(Width, b));
                int ia = (int)a, ib = (int)Math.Ceiling(b), at = row * stride + ia;
                left = Math.Min(left, ia);
                right = Math.Max(right, Math.Max(ib, ia + 1));
                if (ib <= ia + 1)
                {
                    float mid = (a + b) / 2 - ia;
                    area[at] += d * (1 - mid);
                    area[at + 1] += d * mid;
                    continue;
                }
                float s = 1 / (b - a), fa = a - ia, fb = b - ib + 1;
                float head = s * (1 - fa) * (1 - fa) / 2, tail = s * fb * fb / 2;
                area[at] += d * head;
                if (ib == ia + 2) area[at + 1] += d * (1 - head - tail);
                else
                {
                    float second = s * (1.5f - fa);
                    area[at + 1] += d * (second - head);
                    for (int i = 2; i < ib - ia - 1; i++) area[at + i] += d * s;
                    area[at + ib - ia - 1] += d * (1 - (second + (ib - ia - 3) * s) - tail);
                }
                area[at + ib - ia] += d * tail;
            }
        }

        void Paint(Func<int, Color> rowColor)
        {
            int end = Math.Min(right, Width - 1);
            for (int y = top; y <= bottom; y++)
            {
                Color c = rowColor(y);
                int solid = c.ToArgb();
                float alpha = c.A * 256 / 255f;
                float sum = 0;
                int at = y * stride, pixel = y * Width, a = 0;
                for (int x = left; x <= end; x++)
                {
                    float change = area[at + x];
                    if (change != 0)
                    {
                        sum += change;
                        a = (int)(Math.Min(1, Math.Abs(sum)) * alpha + 0.5f);
                    }
                    if (a >= 256) Pixels[pixel + x] = solid;
                    else if (a > 0) Pixels[pixel + x] = Mix(Pixels[pixel + x], solid, a);
                }
                if (right >= left) Array.Clear(area, at + left, right - left + 1);
            }
        }

        static int Mix(int under, int over, int a)
        {
            uint u = unchecked((uint)under), o = unchecked((uint)over), x = (uint)a, y = 256 - x;
            uint redBlue = ((u & 0xFF00FF) * y + (o & 0xFF00FF) * x) >> 8 & 0xFF00FF;
            uint green = ((u & 0xFF00) * y + (o & 0xFF00) * x) >> 8 & 0xFF00;
            return unchecked((int)(0xFF000000 | redBlue | green));
        }
    }
}