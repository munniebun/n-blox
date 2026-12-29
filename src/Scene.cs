using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;

namespace NBlox
{
    public struct Tint
    {
        public float MR, MG, MB, MA, AR, AG, AB, AA;

        public static readonly Tint None = new Tint { MR = 1, MG = 1, MB = 1, MA = 1 };

        public static Tint Solid(int rgb)
        {
            return new Tint { MA = 1, AR = rgb >> 16 & 255, AG = rgb >> 8 & 255, AB = rgb & 255 };
        }

        public static Tint Alpha(float a)
        {
            Tint t = None;
            t.MA = a;
            return t;
        }

        public Tint Under(Tint p)
        {
            return new Tint
            {
                MR = MR * p.MR, AR = AR * p.MR + p.AR,
                MG = MG * p.MG, AG = AG * p.MG + p.AG,
                MB = MB * p.MB, AB = AB * p.MB + p.AB,
                MA = MA * p.MA, AA = AA * p.MA + p.AA
            };
        }

        static int Clamp(float v) { return v <= 0 ? 0 : v >= 255 ? 255 : (int)(v + 0.5f); }

        public Color Apply(Color c)
        {
            return Color.FromArgb(Clamp(c.A * MA + AA), Clamp(c.R * MR + AR), Clamp(c.G * MG + AG), Clamp(c.B * MB + AB));
        }
    }

    public sealed class Placement
    {
        public int Depth, Char;
        public float[] M;
        public Tint Tint;
        public string Name;
    }

    public abstract class Character
    {
        public int Id;
        public abstract void Draw(Canvas g, Tint tint, Node node);
    }

    public sealed class ShapeChar : Character
    {
        sealed class Part
        {
            public Outline Outline;
            public Color Color;
            public Gradient Gradient;
            public float Width;
        }

        public RectangleF Bounds;
        readonly List<Part> parts = new List<Part>();

        public void AddFill(Outline o, Color c) { parts.Add(new Part { Outline = o, Color = c }); }
        public void AddFill(Outline o, Gradient g) { parts.Add(new Part { Outline = o, Gradient = g }); }
        public void AddStroke(Outline o, float width, Color c) { parts.Add(new Part { Outline = o, Width = width, Color = c }); }

        public override void Draw(Canvas g, Tint tint, Node node)
        {
            foreach (Part p in parts)
                if (p.Gradient != null) g.Fill(p.Outline, p.Gradient, tint);
                else if (p.Width > 0) g.Stroke(p.Outline, p.Width, tint.Apply(p.Color));
                else g.Fill(p.Outline, tint.Apply(p.Color));
        }

        public bool Contains(PointF p)
        {
            if (!Bounds.Contains(p)) return false;
            foreach (Part part in parts)
                if (part.Width == 0 && part.Outline.Contains(p)) return true;
            return false;
        }
    }

    public sealed class TextChar : Character
    {
        public float[] M;
        public readonly List<KeyValuePair<Color, Outline>> Runs = new List<KeyValuePair<Color, Outline>>();

        public override void Draw(Canvas g, Tint tint, Node node)
        {
            foreach (KeyValuePair<Color, Outline> r in Runs) g.Fill(r.Value, tint.Apply(r.Key));
        }
    }
    public sealed class Glyph
    {
        public float Advance;
        public Outline Outline;
    }

    public sealed class FontDef
    {
        public float Ascent;
        public readonly Dictionary<int, Glyph> ByIndex = new Dictionary<int, Glyph>();
        public readonly Dictionary<char, Glyph> ByChar = new Dictionary<char, Glyph>();

        public float Layout(string text, float size, Outline into)
        {
            float x = 0;
            foreach (char ch in text)
            {
                Glyph gl;
                if (!ByChar.TryGetValue(ch, out gl)) continue;
                into.Append(gl.Outline, size, size, x, 0);
                x += gl.Advance * size;
            }
            return x;
        }
    }

    public sealed class EditChar : Character
    {
        const float Gutter = 2;
        public RectangleF Bounds;
        public FontDef Font;
        public float Size;
        public Color Color;
        public int Align;
        public string Variable;

        public override void Draw(Canvas g, Tint tint, Node node)
        {
            Outline line = new Outline(), placed = new Outline();
            float width = Font.Layout(node.Root.GetText(Variable) ?? "", Size, line);
            float room = Bounds.Width - 2 * Gutter;
            float fit = width > room ? room / width : 1;
            float x = Bounds.X + Gutter + (room - width * fit) * (Align == 1 ? 1 : Align == 2 ? 0.5f : 0);
            placed.Append(line, fit, 1, x, Bounds.Y + Gutter + Font.Ascent * Size);
            g.Fill(placed, tint.Apply(Color));
        }
    }
    public sealed class ButtonChar : Character
    {
        public const int Up = 1, Over = 2, Hit = 8;
        public readonly List<KeyValuePair<int, Placement>> States = new List<KeyValuePair<int, Placement>>();

        public override void Draw(Canvas g, Tint tint, Node node)
        {
            int state = node.Hover ? Over : Up;
            foreach (KeyValuePair<int, Placement> s in States)
                if ((s.Key & state) != 0)
                    Node.DrawPlaced(g, s.Value.M, node.Lib.Chars[s.Value.Char], s.Value.Tint.Under(tint), node);
        }

        public bool Contains(PointF p, SceneLibrary lib)
        {
            foreach (KeyValuePair<int, Placement> s in States)
            {
                ShapeChar shape = lib.Chars[s.Value.Char] as ShapeChar;
                if ((s.Key & Hit) != 0 && shape != null && shape.Contains(Node.Invert(s.Value.M, p))) return true;
            }
            return false;
        }
    }

    public sealed class SpriteChar : Character
    {
        public readonly List<List<Placement>> Frames = new List<List<Placement>>();
        public int StopFrame;

        public override void Draw(Canvas g, Tint tint, Node node) { node.DrawChildren(g, tint); }
    }

    public sealed class Node
    {
        public readonly SceneLibrary Lib;
        public readonly Character Char;
        public readonly Node Root;
        public string Name;
        public float[] M;
        public Tint Tint;
        public int Frame;
        public bool Playing;
        readonly SortedDictionary<int, Node> children = new SortedDictionary<int, Node>();

        public bool Visible = true, Enabled = true, Hover;
        public float Alpha = 1;
        public Tint? Recolor;
        public RectangleF? HitArea;
        public Action<Canvas> Custom;
        public Func<string, string> Variables;

        public Node(SceneLibrary lib, Character ch, Node root)
        {
            Lib = lib;
            Char = ch;
            Root = root ?? this;
            Tint = Tint.None;
            M = new float[] { 1, 0, 0, 1, 0, 0 };
            if (ch is SpriteChar) GoTo(1, true);
        }

        public string GetText(string variable) { return Variables == null ? null : Variables(variable); }

        public Node Find(string path)
        {
            Node n = this;
            foreach (string part in path.Split('.'))
            {
                Node next = null;
                foreach (Node c in n.children.Values)
                    if (c.Name == part) next = c;
                if (next == null) return null;
                n = next;
            }
            return n;
        }

        public void GoTo(int frame, bool play)
        {
            SpriteChar s = (SpriteChar)Char;
            Frame = frame;
            Playing = play && s.Frames.Count > 1 && s.StopFrame != frame;
            List<Placement> list = s.Frames[frame - 1];

            HashSet<int> keep = new HashSet<int>();
            foreach (Placement p in list)
            {
                keep.Add(p.Depth);
                Node c;
                if (!children.TryGetValue(p.Depth, out c) || c.Char.Id != p.Char || c.Name != p.Name)
                    children[p.Depth] = c = new Node(Lib, Lib.Chars[p.Char], Root) { Name = p.Name };
                c.M = p.M;
                c.Tint = p.Tint;
            }
            foreach (int d in new List<int>(children.Keys))
                if (!keep.Contains(d)) children.Remove(d);
        }

        public bool Advance()
        {
            SpriteChar s = Char as SpriteChar;
            if (s == null || !Visible) return false;
            bool changed = false;
            foreach (Node c in new List<Node>(children.Values)) changed |= c.Advance();
            if (Playing)
            {
                GoTo(Frame % s.Frames.Count + 1, true);
                changed = true;
            }
            return changed;
        }

        public void Draw(Canvas g, Tint parent)
        {
            if (!Visible) return;
            Tint t = Recolor ?? Tint;
            if (Alpha < 1) t = t.Under(NBlox.Tint.Alpha(Alpha));
            DrawPlaced(g, M, Char, t.Under(parent), this);
        }

        public void DrawChildren(Canvas g, Tint tint)
        {
            foreach (Node c in children.Values) c.Draw(g, tint);
            if (Custom != null) Custom(g);
        }

        public static void DrawPlaced(Canvas g, float[] m, Character ch, Tint tint, Node node)
        {
            float[] saved = g.M;
            g.M = Canvas.Combine(m, g.M);
            TextChar text = ch as TextChar;
            if (text != null) g.M = Canvas.Combine(text.M, g.M);
            ch.Draw(g, tint, node);
            g.M = saved;
        }
        public static PointF Invert(float[] m, PointF p)
        {
            float det = m[0] * m[3] - m[1] * m[2], x = p.X - m[4], y = p.Y - m[5];
            return new PointF((x * m[3] - y * m[2]) / det, (y * m[0] - x * m[1]) / det);
        }

        public Node ButtonAt(PointF p)
        {
            if (!Visible || !Enabled) return null;
            PointF local = Invert(M, p);
            if (HitArea != null) return HitArea.Value.Contains(local) ? this : null;
            ButtonChar b = Char as ButtonChar;
            if (b != null) return b.Contains(local, Lib) ? this : null;
            Node hit = null;
            foreach (Node c in children.Values) hit = c.ButtonAt(local) ?? hit;
            return hit;
        }
    }

    public sealed class SceneLibrary
    {
        public readonly Dictionary<int, Character> Chars = new Dictionary<int, Character>();
        readonly Dictionary<int, FontDef> fonts = new Dictionary<int, FontDef>();
        public float Width, Height;
        public Color Background;
        public SpriteChar Main;


        static float F(string s) { return float.Parse(s, CultureInfo.InvariantCulture); }
        static int I(string s) { return int.Parse(s, CultureInfo.InvariantCulture); }
        static Color C(string hex) { return Color.FromArgb(255, Color.FromArgb(Convert.ToInt32(hex, 16))); }

        static float[] ReadMatrix(string[] t, int i)
        {
            return new float[] { F(t[i]), F(t[i + 1]), F(t[i + 2]), F(t[i + 3]), F(t[i + 4]) / 20, F(t[i + 5]) / 20 };
        }

        static Placement ReadPlacement(string[] t, int i)
        {
            Placement p = new Placement { Depth = I(t[i]), Char = I(t[i + 1]), M = ReadMatrix(t, i + 2) };
            i += 8;
            p.Tint = new Tint
            {
                MR = F(t[i]) / 256, MG = F(t[i + 1]) / 256, MB = F(t[i + 2]) / 256, MA = F(t[i + 3]) / 256,
                AR = F(t[i + 4]), AG = F(t[i + 5]), AB = F(t[i + 6]), AA = F(t[i + 7])
            };
            p.Name = t[i + 8] == "-" ? null : t[i + 8];
            return p;
        }

        static RectangleF ReadBounds(string[] t, int i)
        {
            return RectangleF.FromLTRB(F(t[i]) / 20, F(t[i + 2]) / 20, F(t[i + 1]) / 20, F(t[i + 3]) / 20);
        }

        static Outline ReadOutline(string[] t, int start, float scale)
        {
            Outline o = new Outline();
            for (int i = start; i < t.Length; i++)
            {
                string[] n = t[i].Substring(1).Split(',');
                float x = F(n[0]) * scale, y = F(n[1]) * scale;
                if (t[i][0] == 'M') o.MoveTo(x, y);
                else if (t[i][0] == 'L') o.LineTo(x, y);
                else o.CurveTo(x, y, F(n[2]) * scale, F(n[3]) * scale);
            }
            return o;
        }

        static Gradient ReadGradient(string[] t)
        {
            Gradient g = new Gradient { From = new PointF(F(t[0]) / 20, F(t[1]) / 20), To = new PointF(F(t[2]) / 20, F(t[3]) / 20) };
            for (int i = 4; i < t.Length; i++)
            {
                string[] stop = t[i].Split(':');
                g.Stops.Add(new KeyValuePair<float, Color>(F(stop[0]) / 255, C(stop[1])));
            }
            return g;
        }
        public static SceneLibrary Load(TextReader r)
        {
            SceneLibrary lib = new SceneLibrary();
            ShapeChar shape = null;
            TextChar text = null;
            ButtonChar button = null;
            SpriteChar sprite = null;
            FontDef font = null;
            string line;
            while ((line = r.ReadLine()) != null)
            {
                string[] t = line.Split(' ');
                switch (t[0])
                {
                    case "STAGE": lib.Width = F(t[1]) / 20; lib.Height = F(t[2]) / 20; break;
                    case "BACKGROUND": lib.Background = C(t[1]); break;
                    case "SHAPE":
                        shape = new ShapeChar { Id = I(t[1]), Bounds = ReadBounds(t, 2) };
                        lib.Chars[shape.Id] = shape;
                        break;
                    case "F":
                        Outline fill = ReadOutline(t, 2, 1 / 20f);
                        if (t[1].IndexOf(',') < 0) shape.AddFill(fill, C(t[1]));
                        else shape.AddFill(fill, ReadGradient(t[1].Split(',')));
                        break;
                    case "L": shape.AddStroke(ReadOutline(t, 3, 1 / 20f), F(t[1]) / 20, C(t[2])); break;
                    case "FONT": lib.fonts[I(t[1])] = font = new FontDef { Ascent = F(t[2]) / 1024 }; break;
                    case "G":
                        Glyph gl = new Glyph { Advance = F(t[3]) / 1024, Outline = ReadOutline(t, 4, 1 / 1024f) };
                        font.ByIndex[I(t[1])] = gl;
                        font.ByChar[(char)I(t[2])] = gl;
                        break;
                    case "TEXT":
                        text = new TextChar { Id = I(t[1]), M = ReadMatrix(t, 2) };
                        lib.Chars[text.Id] = text;
                        break;
                    case "C":
                        Color col = C(t[4]);
                        if (text.Runs.Count == 0 || text.Runs[text.Runs.Count - 1].Key != col)
                            text.Runs.Add(new KeyValuePair<Color, Outline>(col, new Outline()));
                        float size = F(t[3]) / 20;
                        text.Runs[text.Runs.Count - 1].Value.Append(
                            lib.fonts[I(t[1])].ByIndex[I(t[2])].Outline, size, size, F(t[5]) / 20, F(t[6]) / 20);
                        break;
                    case "EDIT":
                        EditChar e = new EditChar
                        {
                            Id = I(t[1]), Bounds = ReadBounds(t, 2), Size = F(t[7]) / 20, Color = C(t[8]),
                            Align = I(t[9]), Variable = t[11], Font = lib.fonts[I(t[6])]
                        };
                        lib.Chars[e.Id] = e;
                        break;
                    case "BUTTON":
                        button = new ButtonChar { Id = I(t[1]) };
                        lib.Chars[button.Id] = button;
                        break;
                    case "S": button.States.Add(new KeyValuePair<int, Placement>(I(t[1]), ReadPlacement(t, 2))); break;
                    case "SPRITE":
                        sprite = new SpriteChar { Id = I(t[1]) };
                        lib.Chars[sprite.Id] = sprite;
                        break;
                    case "MAIN": sprite = lib.Main = new SpriteChar { Id = -1 }; break;
                    case "FRAME": sprite.Frames.Add(new List<Placement>()); break;
                    case "P": sprite.Frames[sprite.Frames.Count - 1].Add(ReadPlacement(t, 1)); break;
                }
            }
            return lib;
        }
    }
}
