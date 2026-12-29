using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace NBlox
{
    static class Tests
    {
        sealed class Recorder : IAudio
        {
            public readonly List<Sfx> Log = new List<Sfx>();
            public string Theme = "off";
            public int Starts;
            public void Play(Sfx s) { Log.Add(s); }
            public void StartTheme(bool silent) { Theme = silent ? "silent" : "on"; Starts++; }
            public void StopTheme() { Theme = "off"; }
            public void SilenceTheme(bool silent) { Theme = silent ? "silent" : "on"; }
        }

        static int failed, passed;
        static string shots;

        static void Check(string what, bool ok)
        {
            if (ok) passed++;
            else { failed++; Console.WriteLine("FAIL  " + what); }
        }

        static void Same(string what, object expected, object actual)
        {
            Check(what + ": expected " + expected + ", got " + actual, expected.Equals(actual));
        }

        const int O = 0, T = 1, I = 6;

        static Game NewGame(int level, List<Sfx> log, params int[] shapes)
        {
            int n = 0;
            Game g = new Game(level, delegate { return shapes[Math.Min(n++, shapes.Length - 1)]; }, log.Add);
            g.Start();
            return g;
        }

        static void DropToLock(Game g)
        {
            int before = g.ShownScore;
            while (g.ShownScore == before && !g.Over) g.Step();
        }

        static void Rules()
        {
            List<Sfx> log = new List<Sfx>();
            Game g = NewGame(1, log, O, T, I);
            Same("spawn column", 3, g.X);
            Same("spawn row", -1, g.Y);
            for (int i = 0; i < 20; i++) g.Move(-1);
            Same("O against left wall", -1, g.X);
            for (int i = 0; i < 20; i++) g.Move(1);
            Same("O against right wall", 7, g.X);
            DropToLock(g);
            Same("O rests on the floor", 1, g[17, 8]);
            Same("16 rows fallen + locking tick", 17, g.Score);
            Same("next piece is the previewed one", T, g.Piece);
            Same("lock sound", Sfx.PopLo, log[log.Count - 1]);

            g = NewGame(1, log, T);
            g.Rotate(true); Same("clockwise", 1, g.Rotation);
            g.Rotate(false); g.Rotate(false); Same("counter-clockwise wraps", 3, g.Rotation);

            g = NewGame(1, log, I);
            g.Step();
            g.Rotate(true);
            for (int i = 0; i < 20; i++) g.Move(-1);
            Same("vertical I at left wall", -1, g.X);
            g.Rotate(true);
            Same("no wall kick", 1, g.Rotation);

            foreach (int[] c in new int[][] { new int[] { 1, 40 }, new int[] { 2, 100 }, new int[] { 3, 300 }, new int[] { 4, 1200 } })
            {
                g = NewGame(3, log, I, O);
                for (int r = 18 - c[0]; r < 18; r++)
                    for (int x = 0; x < 9; x++) g[r, x] = 1;
                Same("no lines yet", 0, g.Lines);
                g[17 - c[0], 0] = 5;
                g.Step();
                g.Rotate(true);
                for (int i = 0; i < 20; i++) g.Move(1);
                int before = g.Score;
                int falls = 0;
                while (!g.Clearing) { g.Step(); falls++; }
                Same(c[0] + " lines x level 3", before + falls + c[1] * 3, g.Score);
                Same(c[0] + " lines counted", c[0], g.Lines);
                g.Update(Game.FrameMs * 5.5);
                Check("still flashing", g.Clearing);
                g.Update(Game.FrameMs);
                Check("cleared", !g.Clearing);
                Same("marker fell", 5, g[17, 0]);
                Same("nothing left above it", 0, g[16, 0]);
            }

            g = NewGame(1, log, I, O);
            for (int x = 0; x < 9; x++) g[17, x] = 1;
            g[0, 0] = 5;
            g.Step(); g.Rotate(true);
            for (int i = 0; i < 20; i++) g.Move(1);
            while (!g.Clearing) g.Step();
            g.Update(Game.FrameMs * 7);
            Same("top row is not duplicated (row 0)", 0, g[0, 0]);
            Same("top row is not duplicated (row 1)", 5, g[1, 0]);

            g = NewGame(1, log, O);
            Same("level 1 speed", 550.0, g.GravityMs);
            g.Update(549); Same("no fall yet", -1, g.Y);
            g.Update(2); Same("gravity", 0, g.Y);
            g.SetSoftDrop(true); g.SetSoftDrop(false);
            g.Update(Game.FrameMs); Same("a quick tap still drops one row", 1, g.Y);
            g.SetSoftDrop(true); g.SetPaused(true);
            g.Update(5000); Same("paused with Down held", 1, g.Y);
            g.SetPaused(false); g.SetSoftDrop(false);
            for (int i = 0; i < 5; i++) { g.SetPaused(true); g.SetPaused(false); }
            g.Update(560); Same("pausing does not speed gravity up", 2, g.Y);
            Same("level 9 speed", 150.0, NewGame(9, log, O).GravityMs);
            Same("level 10 speed", 100.0, NewGame(10, log, O).GravityMs);

            g = NewGame(1, log, O);
            log.Clear();
            for (int i = 0; i < 9; i++) { Check("not over yet", !g.Over); DropToLock(g); }
            Check("stack of nine O pieces ends the game", g.Over);
            Same("one end sound", 1, log.FindAll(delegate(Sfx s) { return s == Sfx.End; }).Count);

            g = NewGame(1, log, O, T);
            log.Clear();
            g.HardDrop();
            Same("hard drop lands", 1, g[17, 4]);
            Same("hard drop score", 17, g.Score);
            Same("hard drop shows the score", 17, g.ShownScore);
            Same("hard drop sounds", "Drop,PopLo", string.Join(",", log));
            Same("hard drop brings the next piece", T, g.Piece);
            g.SetPaused(true); g.HardDrop(); Same("no hard drop while paused", 17, g.Score);
            g = NewGame(1, log, O);
            for (int i = 0; i < 50; i++) g.HardDrop();
            Check("hard drops end the game", g.Over);
            Same("nine O pieces, then no scoring", 17 + 15 + 13 + 11 + 9 + 7 + 5 + 3 + 1, g.Score);

            g = NewGame(1, log, O);
            for (int row = 2; row < 18; row++) g[row, 0] = g[row, 1] = 1;
            for (int i = 0; i < 9; i++) g.Move(-1);
            g.HardDrop();
            Check("a piece locked at the top edge does not end the game", !g.Over);

            for (int seed = 0; seed < 200; seed++)
            {
                Bag bag = new Bag(new Random(seed));
                for (int i = 0; i < 7; i++) bag.Next();
                for (int set = 0; set < 5; set++)
                {
                    int[] count = new int[7];
                    for (int i = 0; i < 8; i++) count[bag.Next()]++;
                    Array.Sort(count);
                    Same("shapes in a set", "1,1,1,1,1,1,2", string.Join(",", count));
                }
            }
            int[] first = new int[7];
            for (int seed = 0; seed < 7000; seed++) first[new Bag(new Random(seed)).Next()]++;
            foreach (int n in first) Check("first shape is evenly random: " + n, n > 850 && n < 1150);

            Random rnd = new Random(12345);
            for (int round = 0; round < 300; round++)
            {
                g = new Game(1 + round % 10, new Bag(rnd).Next, delegate { });
                g.Start();
                int guard = 0;
                while (!g.Over && guard++ < 100000)
                {
                    int a = rnd.Next(40);
                    if (a == 0) g.Move(-1);
                    if (a == 1) g.Move(1);
                    if (a == 2) g.Rotate(rnd.Next(2) == 0);
                    if (a == 3) g.SetSoftDrop(rnd.Next(2) == 0);
                    if (a == 4) g.HardDrop();
                    g.Update(rnd.Next(60));
                    if (!g.Over && !g.Clearing && !g.Fits(g.X, g.Y, g.Rotation)) { Check("piece overlaps the board", false); break; }
                }
                Check("random game ends", g.Over);
            }
        }

        static void SettingsFile()
        {
            string dir = Path.Combine(shots, "settings"), f = Path.Combine(dir, "settings.txt");
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Settings s = new Settings(f);
            Check("slower keys at first", !s.FastKeys);
            Check("no music at first", !s.Music);
            s.FastKeys = true; s.Save();
            Check("remembers the keys", new Settings(f).FastKeys && !new Settings(f).Music);
            s.FastKeys = false; s.Music = true; s.Save();
            Check("remembers the music", !new Settings(f).FastKeys && new Settings(f).Music);
            File.WriteAllText(f, "garbage\n\0=\n");
            Check("ignores a damaged file", !new Settings(f).FastKeys && !new Settings(f).Music);
            using (File.Open(f, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) s.Save();
        }

        static string Table(ScoreStore s)
        {
            List<string> all = new List<string>();
            foreach (ScoreStore.Entry e in s.Entries) all.Add(e.Name + "=" + e.Score);
            return string.Join(" ", all);
        }

        static void ScoreFile()
        {
            string dir = Path.Combine(shots, "scores"), f = Path.Combine(dir, "scores.txt");
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            ScoreStore s = new ScoreStore(f);
            bool saved;
            Same("empty at first", 0, s.Entries.Count);
            Check("nothing for nothing", !s.Qualifies(0) && s.Qualifies(1));
            Same("first place", 0, s.Submit("ann", 50, out saved)); Check("saved", saved);
            Same("better", 0, s.Submit("bob", 70, out saved));
            Same("a tie goes below", 1, s.Submit("cat", 70, out saved));
            Same("order", "bob=70 cat=70 ann=50", Table(new ScoreStore(f)));
            Same("last name used", "cat", new ScoreStore(f).PlayerName);

            File.WriteAllText(f, "player\trobin\r\n5230\trobin\r\n12\tan-old name\r\n");
            s = new ScoreStore(f);
            Same("reads the first version's list", "robin=5230 an-old name=12", Table(s));
            Same("and its name", "robin", s.PlayerName);
            ScoreStore other = new ScoreStore(f);
            other.Submit("dan", 300, out saved);
            Same("sees another copy's scores", 2, s.Submit("eve", 200, out saved));
            Same("and keeps them", "robin=5230 dan=300 eve=200 an-old name=12", Table(new ScoreStore(f)));

            string before = File.ReadAllText(f);
            using (File.Open(f, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                Same("a locked list still ranks", 0, s.Submit("fay", 9000, out saved));
                Check("but reports the failure", !saved);
            }
            Same("and is not overwritten", before, File.ReadAllText(f));
            File.WriteAllText(f, "garbage\n-5\tx\n\t\n99999999999\ty\n7\tok\n");
            Same("ignores damaged lines", "ok=7", Table(new ScoreStore(f)));

            File.Delete(f);
            s = new ScoreStore(f);
            for (int i = 1; i <= 105; i++) s.Submit("p" + i, i, out saved);
            Same("keeps 100", 100, new ScoreStore(f).Entries.Count);
            Same("drops the lowest", 6, s.Entries[99].Score);
            Check("full list", !s.Qualifies(6) && s.Qualifies(7));
            Same("names", "a b.9!", ScoreStore.CleanName("A b\u00e9.\t9-!"));
            Same("name length", 16, ScoreStore.CleanName(new string('x', 40)).Length);
        }

        static void Type(App app, string text)
        {
            foreach (char c in text)
            {
                app.KeyDown(Key.None, false);
                app.Typed(c.ToString());
            }
            Run(app, 20);
        }

        static void EndGame(App app)
        {
            for (int i = 0; i < 400 && !app.Game.Over; i++) Press(app, Key.Space);
        }

        static void ScoreScreen()
        {
            string dir = Path.Combine(shots, "list"), f = Path.Combine(dir, "scores.txt");
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            App app = new App(new Settings(Path.Combine(dir, "settings.txt")), new ScoreStore(f), new Recorder());
            Run(app, 500);
            Click(app, 250, 348); Run(app, 50);
            Check("high scores button", app.ShowingScores);
            Shot(app, "9-no-scores", 2);
            Click(app, 191, 348); Run(app, 50); Same("menu button", 2, app.Main.Frame);
            Press(app, Key.H); Check("H opens the list", app.ShowingScores);
            Press(app, Key.Escape); Same("Esc closes it", 2, app.Main.Frame);

            Press(app, Key.Enter); Run(app, 1000);
            app.KeyDown(Key.S, false);
            EndGame(app);
            Check("asks for a name", app.EnteringName);
            app.KeyDown(Key.None, false); app.Typed("s"); Press(app, Key.Enter);
            Check("keys still being hit are ignored", app.EnteringName && app.PlayerName == "");
            Run(app, 500);
            app.KeyDown(Key.S, true); app.Typed("s"); Same("so is a key held since the game", "", app.PlayerName);
            Type(app, "  Robin-x"); Same("typing", "robinx", app.PlayerName);
            app.KeyDown(Key.Backspace, false); Same("backspace", "robin", app.PlayerName);
            Press(app, Key.M); Check("M is a letter here", !app.Muted);
            Shot(app, "10-name", 2);
            Type(app, " wwwwwwwwwwwwwwwwwww"); Same("16 letters at most", 16, app.PlayerName.Length);
            Shot(app, "10-name-long", 2);
            for (int i = 0; i < 30; i++) app.KeyDown(Key.Backspace, i > 0);
            Same("all gone", "", app.PlayerName);
            Type(app, "robin");
            int score = app.Game.Score;
            Click(app, 110, 139); Run(app, 50);
            Check("ok shows the list", app.ShowingScores);
            Same("the score is on it", "robin=" + score, Table(new ScoreStore(f)));
            Shot(app, "11-first-score", 2);
            Press(app, Key.Enter); Same("Enter returns to the menu", 2, app.Main.Frame);

            bool saved;
            for (int i = 1; i <= 24; i++) app.Scores.Submit(i % 3 == 0 ? "wwwwwwwwwwwwwwww" : "player " + i, i * i * i * 97, out saved);
            app.Scores.Submit("robin", 7, out saved);
            app.PlayerName = "robin";
            Press(app, Key.Enter); Run(app, 1000);
            EndGame(app); Run(app, 600);
            Same("remembers the name", "robin", app.PlayerName);
            Press(app, Key.Enter); Check("Enter adds it", app.ShowingScores && app.Scores.Entries.Count == 27);
            Shot(app, "12-marked", 2);
            Press(app, Key.Left); Press(app, Key.Left); Press(app, Key.Left);
            Shot(app, "13-page-1", 2);
            Shot(app, "13-page-1-1x", 1);
            Click(app, 340, 348); Click(app, 340, 348); Click(app, 340, 348); Run(app, 50);
            Shot(app, "14-last-page", 2);
            Click(app, 42, 348); Click(app, 191, 348); Run(app, 50); Same("back to the menu", 2, app.Main.Frame);

            Press(app, Key.Enter); Run(app, 1000);
            EndGame(app); Run(app, 600);
            for (int i = 0; i < 30; i++) app.KeyDown(Key.Backspace, i > 0);
            Press(app, Key.Enter);
            Check("a blank name adds nothing", app.ShowingScores && app.Scores.Entries.Count == 27);
            Press(app, Key.Escape);
            app.PlayerName = "eve";
            Press(app, Key.Enter); Run(app, 1000);
            EndGame(app); Run(app, 600);
            using (File.Open(f, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) Press(app, Key.Enter);
            Shot(app, "15-not-saved", 2);
            Press(app, Key.H); Press(app, Key.H);
            Check("and again", app.ShowingScores);

            for (int i = 0; i < 100; i++) app.Scores.Submit("top", 1000000, out saved);
            Press(app, Key.Escape); Press(app, Key.Enter); Run(app, 1000);
            EndGame(app); Run(app, 600);
            Check("no name asked", !app.EnteringName);
            Click(app, 110, 90); Run(app, 50); Same("play again", 2, app.Main.Frame);
        }

        static void Keyboard()
        {
            Same("Enter", Key.Enter, MainForm.Translate(Keys.Enter));
            Same("Ctrl", Key.Ctrl, MainForm.Translate(Keys.ControlKey));
            Same("7", Key.D7, MainForm.Translate(Keys.D7));
            Same("keypad 9", Key.D9, MainForm.Translate(Keys.NumPad9));
            Same("unused key", Key.None, MainForm.Translate(Keys.F5));
            HashSet<Key> seen = new HashSet<Key>();
            foreach (Keys k in Enum.GetValues(typeof(Keys))) seen.Add(MainForm.Translate(k));
            Same("every game key is on the keyboard", Enum.GetValues(typeof(Key)).Length, seen.Count);
        }

        static void Shot(App app, string name, float scale)
        {
            Shot(app, name, (int)(app.Lib.Width * scale), (int)(app.Lib.Height * scale));
        }

        static void Shot(App app, string name, int w, int h)
        {
            View view = new View(app);
            view.Resize(w, h);
            view.Draw();
            using (Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppRgb))
            {
                BitmapData d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
                Marshal.Copy(view.Canvas.Pixels, 0, d.Scan0, w * h);
                b.UnlockBits(d);
                b.Save(Path.Combine(shots, name + ".png"));
            }
        }

        static void Run(App app, double ms)
        {
            for (double t = 0; t < ms; t += 10) app.Update(10);
        }

        static void Click(App app, float x, float y)
        {
            bool over;
            app.MouseMove(new PointF(x, y), out over);
            app.MouseDown(new PointF(x, y));
            app.MouseUp(new PointF(x, y));
        }

        static void Press(App app, Key key)
        {
            app.KeyDown(key, false);
            app.KeyUp(key);
            Run(app, 50);
        }

        static void Screens()
        {
            string f = Path.Combine(shots, "screens", "settings.txt");
            if (File.Exists(f)) File.Delete(f);
            Recorder audio = new Recorder();
            List<Sfx> log = audio.Log;
            string sf = Path.Combine(shots, "screens", "scores.txt");
            if (File.Exists(sf)) File.Delete(sf);
            App app = new App(new Settings(f), new ScoreStore(sf), audio);
            Run(app, 500);
            Same("starts on the menu", 2, app.Main.Frame);
            Shot(app, "1-menu", 2);
            Click(app, 142, 284); Same("cannot go below level 1", 1, app.StartLevel);
            Click(app, 238, 284); Click(app, 238, 284); Same("level up", 3, app.StartLevel);
            Click(app, 142, 284); Same("level down", 2, app.StartLevel);
            for (int i = 0; i < 20; i++) app.KeyDown(Key.Up, i > 0);
            Same("level stops at 10", 10, app.StartLevel);
            Press(app, Key.D7); Same("number keys", 7, app.StartLevel);
            Press(app, Key.D0); Same("0 means 10", 10, app.StartLevel);
            for (int i = 0; i < 20; i++) app.KeyDown(Key.Minus, i > 0);
            Same("level stops at 1", 1, app.StartLevel);
            Click(app, 130, 348);
            Run(app, 300);
            Shot(app, "2-intro", 2);
            Click(app, 100, 100);
            Run(app, 700);
            Check("game running", app.InGame && app.Game.Started && !app.Game.Paused);

            for (int r = 14; r < 18; r++)
                for (int c = 0; c < 10; c++) app.Game[r, c] = (r + c) % 8;
            app.KeyDown(Key.S, false); Run(app, 200); app.KeyUp(Key.S);
            Check("S soft drops", app.Game.Y >= 2);
            Shot(app, "3-game", 2);
            Shot(app, "3-game-1x", 1);
            Shot(app, "3-game-wide", 1300, 700);

            int x = app.Game.X;
            Press(app, Key.A); Same("A moves left", x - 1, app.Game.X);
            Press(app, Key.D); Same("D moves right", x, app.Game.X);
            int turn = app.Game.Rotation;
            Press(app, Key.W); Press(app, Key.X); Press(app, Key.Up);
            Same("W, X and Up turn right", (turn + 3) % 4, app.Game.Rotation);
            Press(app, Key.Z); Press(app, Key.End); Press(app, Key.Quote);
            Same("Z, End and ' turn left", turn, app.Game.Rotation);

            Press(app, Key.K); Check("faster keys on", app.FastKeys && new Settings(f).FastKeys);
            for (int i = 0; i < 9; i++) Press(app, Key.D);
            int far = app.Game.X;
            app.KeyDown(Key.Left, false);
            Same("moves at once", far - 1, app.Game.X);
            Run(app, 60); Same("a tap moves once", far - 1, app.Game.X);
            Run(app, 30); Same("then every 40 ms", far - 2, app.Game.X);
            Run(app, 40); Same("and again", far - 3, app.Game.X);
            app.KeyUp(Key.Right); Run(app, 40); Same("other keys do not stop it", far - 4, app.Game.X);
            app.KeyUp(Key.Left); Run(app, 100); Same("stops on release", far - 4, app.Game.X);
            Press(app, Key.K); Check("faster keys off", !app.FastKeys);

            Press(app, Key.P); Check("paused", app.Game.Paused);
            Shot(app, "4-paused", 2);
            Click(app, 100, 100); Run(app, 50); Check("clicking the board resumes", !app.Game.Paused);
            Click(app, 300, 240); Run(app, 50); Check("pause/help button", app.Game.Paused);
            Press(app, Key.Q); Check("quit dialog", app.QuitDialog);
            Shot(app, "5-quit", 2);
            Press(app, Key.Q); Check("Q again closes it, still paused", !app.QuitDialog && app.Game.Paused);
            Press(app, Key.P);
            Press(app, Key.Q);
            Click(app, 141, 168); Run(app, 50); Check("'no' resumes", !app.QuitDialog && !app.Game.Paused);
            app.FocusLost(); Run(app, 50); Check("focus loss pauses", app.Game.Paused);
            Press(app, Key.P);

            Click(app, 229, 240); Run(app, 50); Check("mute button", app.Muted && !app.Game.Paused);
            log.Clear();
            Press(app, Key.P); Press(app, Key.P); Same("silent when muted", 0, log.Count);
            Shot(app, "6-muted", 2);
            Press(app, Key.M); Check("M unmutes", !app.Muted);
            Press(app, Key.P); Press(app, Key.P); Same("sound is back", 2, log.Count);

            Same("no theme tune yet", "off", audio.Theme);
            Press(app, Key.T); Same("T starts the theme tune", "on", audio.Theme);
            Check("and it is remembered", new Settings(f).Music);
            Press(app, Key.M); Same("mute silences it", "silent", audio.Theme);
            Press(app, Key.P); Press(app, Key.P); Same("still silent after a pause", "silent", audio.Theme);
            Press(app, Key.M); Same("unmute", "on", audio.Theme);
            Press(app, Key.P); Same("pausing stops it", "off", audio.Theme);
            Press(app, Key.T); Check("T does nothing while paused", app.Music);
            Press(app, Key.P); Same("resuming starts it again", "on", audio.Theme);
            Press(app, Key.Q); Same("the quit dialog stops it", "off", audio.Theme);
            Press(app, Key.N); Same("until 'no'", "on", audio.Theme);
            Same("started once per interruption", 4, audio.Starts);

            for (int r = 0; r < 18; r++) for (int c = 0; c < 10; c++) app.Game[r, c] = r < 16 ? 0 : c == 0 ? 0 : 1 + c % 7;
            app.Game[16, 0] = app.Game[17, 0] = 4;
            app.KeyDown(Key.Space, false);
            Check("clearing", app.Game.Clearing);
            Run(app, 50);
            Shot(app, "7-clear", 2);
            Same("250 ms flash is under way", true, app.Game.Clearing);
            Run(app, 230); Check("cleared", !app.Game.Clearing);
            int score = app.Game.Score;
            app.KeyDown(Key.Space, true); Same("holding Space does not keep dropping", score, app.Game.Score);
            app.KeyUp(Key.Space);

            for (int i = 0; i < 400 && !app.Game.Over; i++) Press(app, i % 2 == 0 ? Key.Space : Key.Ctrl);
            Check("over", app.Game.Over);
            Shot(app, "8-over", 2);
            Same("no theme tune once over", "off", audio.Theme);
            Click(app, 300, 240); Check("no pausing once over", !app.Game.Paused);
            Run(app, 600); Press(app, Key.Enter); Press(app, Key.Enter);
            Same("back on the menu", 2, app.Main.Frame);

            Press(app, Key.M);
            app.KeyDown(Key.Enter, false); Run(app, 1000);
            Check("a fresh game", app.InGame && !app.Game.Paused && app.Game.Lines == 0 && !app.Muted);
            Same("the theme tune comes back with a new game", "on", audio.Theme);
            Press(app, Key.T); Same("T stops it", "off", audio.Theme);
            Press(app, Key.Escape); Click(app, 85, 168); Run(app, 50);
            Same("'yes' returns to the menu", 2, app.Main.Frame);
            app.KeyDown(Key.Enter, false); Run(app, 1000);

            for (int r = 1; r < 18; r++) for (int c = 0; c < 10; c++) app.Game[r, c] = 1 + (r + c) % 7;
            View view = new View(app);
            view.Resize(1146, 1260);
            view.Draw();
            System.Diagnostics.Stopwatch w = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 50; i++) view.Draw();
            Console.WriteLine("full board at 3x: " + w.ElapsedMilliseconds / 50.0 + " ms per frame");
        }

        static void ReusedPicture()
        {
            App app = new App(new Settings(Path.Combine(shots, "reuse", "settings.txt")), new ScoreStore(Path.Combine(shots, "reuse", "scores.txt")), new Recorder());
            View reused = new View(app);
            reused.Resize(500, 480);
            Random rnd = new Random(7);
            Key[] keys = { Key.Left, Key.Right, Key.Up, Key.Down, Key.Space, Key.M, Key.P, Key.Q, Key.K, Key.Enter };
            int wrong = 0, playing = 0;
            for (int i = 0; i < 1500; i++)
            {
                Key k = keys[rnd.Next(keys.Length)];
                if (k == Key.Enter && app.QuitDialog) k = Key.N;
                app.KeyDown(k, false);
                app.KeyUp(k);
                bool over;
                app.MouseMove(new PointF(rnd.Next(382), rnd.Next(4) == 0 ? 240 : rnd.Next(420)), out over);
                if (rnd.Next(6) == 0 && app.Game != null && app.InGame)
                    for (int c = 0; c < 10; c++) if (app.Game[17, c] == 0) app.Game[17, c] = 3;
                app.Update(rnd.Next(80));
                if (app.StillKey != null) playing++;
                reused.Draw();
                View fresh = new View(app);
                fresh.Resize(500, 480);
                Canvas whole = new Canvas(500, 480);
                whole.DrawBackdrop(fresh.Origin, fresh.Scale, app.Lib.Background, App.Stripe);
                whole.M = new float[] { fresh.Scale, 0, 0, fresh.Scale, fresh.Origin.X, fresh.Origin.Y };
                app.Draw(whole);
                for (int p = 0; p < whole.Pixels.Length; p++)
                    if (whole.Pixels[p] != reused.Canvas.Pixels[p]) { wrong++; break; }
            }
            Same("frames that differ from a full redraw", 0, wrong);
            Check("enough of them were in play: " + playing, playing > 300);
        }

        static void Drawing()
        {
            Canvas c = new Canvas(40, 30);
            c.FillRectangle(-5, -5, 100, 100, Color.White);
            foreach (int p in c.Pixels) if (p != -1) { Check("a fill covers the canvas past its edges", false); break; }
            c.FillRectangle(2.5f, 3, 4, 2, Color.Black);
            Same("half-covered edge", 0x7F, c.Pixels[3 * 40 + 2] & 255);
            Same("inside", 0, c.Pixels[3 * 40 + 4] & 255);
            Same("right edge", 0x7F, c.Pixels[3 * 40 + 6] & 255);
            Same("outside", 255, c.Pixels[5 * 40 + 4] & 255);
            Random rnd = new Random(1);
            for (int n = 0; n < 500; n++)
            {
                double x = rnd.NextDouble() * 20 + 10, y = rnd.NextDouble() * 10 + 10, r = rnd.NextDouble() * 8 + 0.5, a = rnd.NextDouble() * 6;
                Outline o = new Outline();
                for (int i = 0; i < 5; i++)
                {
                    float px = (float)(x + r * Math.Cos(a + i * Math.PI * 0.4)), py = (float)(y + r * Math.Sin(a + i * Math.PI * 0.4));
                    if (i == 0) o.MoveTo(px, py); else o.LineTo(px, py);
                }
                c.FillRectangle(0, 0, 40, 30, Color.Black);
                c.Fill(o, Color.White);
                double sum = 0;
                foreach (int p in c.Pixels) sum += (p & 255) / 255.0;
                double area = 2.5 * r * r * Math.Sin(Math.PI * 0.4);
                Check("pentagon area " + area + " drawn as " + sum, Math.Abs(sum - area) < 0.02 * area + 0.35);
            }
        }
        static void Sounds()
        {
            using (SoundBank bank = new SoundBank())
            {
                foreach (Sfx id in Enum.GetValues(typeof(Sfx)))
                    Console.WriteLine("sound " + id + ": " + (bank.TryPlay(id) && bank.TryPlay(id) ? "ok" : "no audio device"));
                Console.WriteLine("theme tune: " + (bank.TryTheme() && bank.TryTheme() ? "ok" : "no audio device"));
                bank.SilenceTheme(false);
                System.Threading.Thread.Sleep(100);
            }
        }

        static int Main(string[] args)
        {
            shots = Path.GetFullPath(args[0]);
            Directory.CreateDirectory(shots);
            Rules();
            SettingsFile();
            ScoreFile();
            ScoreScreen();
            Keyboard();
            Drawing();
            ReusedPicture();
            Screens();
            Sounds();
            Console.WriteLine(passed + " checks passed, " + failed + " failed");
            return failed == 0 ? 0 : 1;
        }
    }
}
