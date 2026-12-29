using System.Collections.Generic;
using System.Drawing;

namespace NBlox
{
    static class ScoreScreens
    {
        public const int PageSize = 10;
        public const int FieldWidth = 176, FieldHeight = 30;
        const int Square = 1, LevelText = 20, Arrow = 22, Legal = 32, Footer = 30, GameOver = 70, Panel = 71;
        const int FirstId = 1000;
        const float TextSize = 26;
        static readonly Color Blue = Color.FromArgb(0x66, 0x77, 0x99), Pale = Color.FromArgb(0xDD, 0xEE, 0xFF);

        public static FontDef GameFont(SceneLibrary lib) { return ((EditChar)lib.Chars[LevelText]).Font; }

        public static void AddTo(SceneLibrary lib, int menu)
        {
            List<Placement> frame = lib.Main.Frames[menu - 1];
            foreach (Placement p in frame)
                if (p.Name == "ok_btn") p.M = At(130, p.M[5]);
            frame.Add(Place(700, Button(lib, "high scores"), 197, 348, "scores_btn"));

            frame = new List<Placement>();
            foreach (Placement p in ((SpriteChar)lib.Chars[Panel]).Frames[1])
                if (p.Depth <= 3) frame.Add(p);
            frame.Add(Place(4, Box(lib, new RectangleF(-100, -165, 200, 150), Pale), 0, 0, null));
            frame.Add(Place(5, lib.Chars[GameOver].Id, -48, -158, null));
            frame.Add(Place(6, Text(lib, "your name:", TextSize, Blue, true), 0, -106, null));
            frame.Add(Place(7, Box(lib, new RectangleF(-FieldWidth / 2 - 2, 0, FieldWidth + 4, FieldHeight + 4), Blue), 0, -92, null));
            frame.Add(Place(8, Box(lib, new RectangleF(-FieldWidth / 2, 2, FieldWidth, FieldHeight), Color.White), 0, -92, null));
            SpriteChar field = Add(lib, new SpriteChar());
            field.Frames.Add(new List<Placement>());
            frame.Add(Place(9, field.Id, -FieldWidth / 2, -90, "name_mc"));
            frame.Add(Place(10, Button(lib, "ok"), -18, -36, "name_btn"));
            ((SpriteChar)lib.Chars[Panel]).Frames.Add(frame);

            frame = new List<Placement>();
            frame.Add(Place(1, Box(lib, new RectangleF(26, 14, 330, 316), Blue), 0, 0, null));
            frame.Add(Place(2, Box(lib, new RectangleF(30, 18, 322, 308), Pale), 0, 0, null));
            frame.Add(Place(3, Edit(lib, "scoresTitle", new RectangleF(36, 20, 310, 34), TextSize, Blue, 2), 0, 0, null));
            frame.Add(Place(4, Edit(lib, "scoresNote", new RectangleF(36, 150, 310, 34), TextSize, Blue, 2), 0, 0, null));
            for (int i = 0; i < PageSize; i++)
            {
                SpriteChar line = Add(lib, new SpriteChar());
                line.Frames.Add(Line(lib, i, Blue, Color.Black));
                List<Placement> marked = Line(lib, i, Color.White, Color.White);
                marked.Insert(0, Place(1, Box(lib, new RectangleF(34, 0, 314, 26), Blue), 0, 0, null));
                line.Frames.Add(marked);
                frame.Add(Place(10 + i, line.Id, 0, 58 + i * 26, "line" + i + "_mc"));
            }
            frame.Add(Place(30, Button(lib, "menu"), 157, 348, "menu_btn"));
            Placement last = Place(31, Arrow, 42, 348, "last_btn");
            last.M = new float[] { -1, 0, 0, -1, 42, 348 };
            frame.Add(last);
            frame.Add(Place(32, Arrow, 340, 348, "next_btn"));
            frame.Add(Place(33, Footer, 0, 0, null));
            foreach (Placement p in lib.Main.Frames[menu - 1])
                if (p.Char == Legal) frame.Add(p);
            lib.Main.Frames.Add(frame);
        }

        static List<Placement> Line(SceneLibrary lib, int i, Color rank, Color rest)
        {
            List<Placement> line = new List<Placement>();
            line.Add(Place(2, Edit(lib, "rank" + i, new RectangleF(34, 0, 40, 26), 22, rank, 1), 0, 0, null));
            line.Add(Place(3, Edit(lib, "name" + i, new RectangleF(80, 0, 170, 26), 22, rest, 0), 0, 0, null));
            line.Add(Place(4, Edit(lib, "score" + i, new RectangleF(250, 0, 94, 26), 22, rest, 1), 0, 0, null));
            return line;
        }

        static T Add<T>(SceneLibrary lib, T c) where T : Character
        {
            c.Id = FirstId + lib.Chars.Count;
            lib.Chars[c.Id] = c;
            return c;
        }

        static float[] At(float x, float y) { return new float[] { 1, 0, 0, 1, x, y }; }

        static Placement Place(int depth, int ch, float x, float y, string name)
        {
            return new Placement { Depth = depth, Char = ch, M = At(x, y), Tint = Tint.None, Name = name };
        }

        static int Box(SceneLibrary lib, RectangleF r, Color c)
        {
            Outline o = new Outline();
            o.MoveTo(r.Left, r.Top);
            o.LineTo(r.Right, r.Top);
            o.LineTo(r.Right, r.Bottom);
            o.LineTo(r.Left, r.Bottom);
            o.LineTo(r.Left, r.Top);
            ShapeChar s = Add(lib, new ShapeChar { Bounds = r });
            s.AddFill(o, c);
            return s.Id;
        }

        static int Text(SceneLibrary lib, string text, float size, Color c, bool centred)
        {
            Outline line = new Outline(), placed = new Outline();
            float width = GameFont(lib).Layout(text, size, line);
            placed.Append(line, 1, 1, centred ? -width / 2 : 0, 0);
            TextChar t = Add(lib, new TextChar { M = Canvas.Identity });
            t.Runs.Add(new KeyValuePair<Color, Outline>(c, placed));
            return t.Id;
        }

        static int Edit(SceneLibrary lib, string variable, RectangleF bounds, float size, Color c, int align)
        {
            return Add(lib, new EditChar { Bounds = bounds, Font = GameFont(lib), Size = size, Color = c, Align = align, Variable = variable }).Id;
        }

        static int Button(SceneLibrary lib, string label)
        {
            float width = 16 + GameFont(lib).Layout(label, TextSize, new Outline());
            int text = Text(lib, label, TextSize, Blue, false);
            Tint black = Tint.Solid(0);
            ButtonChar b = Add(lib, new ButtonChar());
            foreach (int state in new int[] { ButtonChar.Up, ButtonChar.Over })
            {
                Placement square = Place(1, Square, 5, 0, null), words = Place(2, text, 16, 3, null);
                square.Tint = state == ButtonChar.Over ? black : Tint.Solid(0x667799);
                if (state == ButtonChar.Over) words.Tint = black;
                b.States.Add(new KeyValuePair<int, Placement>(state, square));
                b.States.Add(new KeyValuePair<int, Placement>(state, words));
            }
            Placement hit = Place(1, Square, width / 2, 0, null);
            hit.M = new float[] { width / 10 + 1, 0, 0, 3.5f, width / 2, 0 };
            b.States.Add(new KeyValuePair<int, Placement>(ButtonChar.Hit, hit));
            return b.Id;
        }
    }
}
