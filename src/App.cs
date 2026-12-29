using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;

namespace NBlox
{
    public enum Key
    {
        None, Left, Right, Up, Down, Space, Ctrl, Enter, Escape, End, Quote, Plus, Minus, Backspace,
        A, D, H, K, M, N, P, Q, S, T, W, X, Y, Z,
        D0, D1, D2, D3, D4, D5, D6, D7, D8, D9
    }

    public interface IAudio
    {
        void Play(Sfx sound);
        void StartTheme(bool silent);
        void StopTheme();
        void SilenceTheme(bool silent);
    }

    public sealed class App
    {
        const int Menu = 2, Setup = 3, MuteIcon = 11, Panels = 12, Playing = 19;
        const int HighScores = 20;
        const int LabelBlue = 0x7788AA;
        const double FastKeyMs = 40;
        const double SettleMs = 500;
        public static readonly Color Stripe = Color.FromArgb(0xC4, 0xD6, 0xEB);

        public readonly SceneLibrary Lib;
        public readonly Node Main;
        public Game Game;
        public int StartLevel = 1;
        public bool Muted;

        public readonly ScoreStore Scores;
        public string PlayerName;

        readonly Settings settings;
        readonly IAudio audio;
        readonly Random random = new Random();
        double frameClock, moveClock, nameClock;
        int drawnVersion, moving, page, newPlace;
        bool quitDialog, pausedBeforeQuit, themePlaying, repeating, unsaved;
        Node hovered, pressed;

        public App(Settings settings, ScoreStore scores, IAudio audio)
        {
            this.settings = settings;
            Scores = scores;
            PlayerName = scores.PlayerName;
            this.audio = audio;
            using (StreamReader r = new StreamReader(Resource("scene.txt"))) Lib = SceneLibrary.Load(r);
            ScoreScreens.AddTo(Lib, Menu);
            ((SpriteChar)Lib.Chars[29]).StopFrame = 5;
            ((SpriteChar)Lib.Chars[53]).StopFrame = 1;
            ((SpriteChar)Lib.Chars[71]).StopFrame = 1;
            ((SpriteChar)Lib.Chars[101]).StopFrame = 1;
            Main = new Node(Lib, Lib.Main, null);
            Main.Variables = Variable;
            Enter(Menu);
        }

        public static Stream Resource(string name)
        {
            return Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
        }

        public bool InGame { get { return Main.Frame == Playing; } }
        public bool QuitDialog { get { return quitDialog; } }
        public bool ShowingScores { get { return Main.Frame == HighScores; } }
        public bool EnteringName { get { return InGame && Game.Over && Main.Find("quitGame_mc").Frame == 3; } }
        public bool FastKeys { get { return settings.FastKeys; } }
        public bool Music { get { return settings.Music; } }

        string Variable(string name)
        {
            switch (name)
            {
                case "startLevel": return StartLevel.ToString(CultureInfo.InvariantCulture);
                case "level": return Game.Level.ToString(CultureInfo.InvariantCulture);
                case "lines": return Game.Lines.ToString(CultureInfo.InvariantCulture);
                case "scoreTxt": return Game.ShownScore.ToString("#,0", CultureInfo.InvariantCulture);
                case "scoresTitle": return unsaved ? "could not save!" : "high scores";
                case "scoresNote": return Scores.Entries.Count == 0 ? "no scores yet" : null;
            }
            int n = page + name[name.Length - 1] - '0';
            if (!ShowingScores || n < 0 || n >= Scores.Entries.Count) return null;
            if (name.StartsWith("rank")) return (n + 1) + ".";
            if (name.StartsWith("name")) return Scores.Entries[n].Name;
            return Scores.Entries[n].Score.ToString("#,0", CultureInfo.InvariantCulture);
        }

        void Play(Sfx sound) { if (!Muted) audio.Play(sound); }

        void SyncTheme()
        {
            bool wanted = settings.Music && InGame && !Game.Over && !Game.Paused;
            if (wanted == themePlaying) return;
            themePlaying = wanted;
            if (wanted) audio.StartTheme(Muted);
            else audio.StopTheme();
        }

        void Enter(int frame)
        {
            pressed = null;
            Main.GoTo(frame, true);
            Arrived();
        }

        void Arrived()
        {
            switch (Main.Frame)
            {
                case Menu:
                    Main.Playing = false;
                    Game = null;
                    quitDialog = false;
                    Main.Find("quit_btn").Visible = false;
                    SyncLevelButtons();
                    break;
                case Setup:
                    Game = new Game(StartLevel, new Bag(random).Next, Play);
                    drawnVersion = -1;
                    Main.Find("b_mc").Custom = DrawBoard;
                    Main.Find("next_mc").Custom = DrawNext;
                    break;
                case MuteIcon:
                    Node mute = Main.Find("mute_mc");
                    mute.HitArea = ((ShapeChar)Lib.Chars[49]).Bounds;
                    mute.GoTo(Muted ? 2 : 1, false);
                    Main.Find("quit_btn").Visible = Main.Find("pause_btn").Visible = false;
                    break;
                case Panels:
                    Main.Find("quitGame_mc").Visible = false;
                    Main.Find("paused_mc").Visible = false;
                    Main.Find("paused_mc").GoTo(2, false);
                    break;
                case Playing:
                    Main.Playing = false;
                    Game.Start();
                    break;
                case HighScores:
                    Main.Playing = false;
                    ShowPage(newPlace < 0 ? 0 : newPlace);
                    break;
            }
        }

        public bool Update(double ms)
        {
            bool changed = false;
            if (InGame)
            {
                Game.Update(ms);
                for (moveClock += moving == 0 ? 0 : ms; moveClock >= FastKeyMs; moveClock -= FastKeyMs) Game.Move(moving);
            }
            frameClock += ms;
            while (frameClock >= Game.FrameMs)
            {
                frameClock -= Game.FrameMs;
                int before = Main.Frame;
                changed |= Main.Advance();
                if (Main.Frame != before) Arrived();
            }
            if (Game != null && Game.Version != drawnVersion)
            {
                drawnVersion = Game.Version;
                changed = true;
            }
            if (InGame) SyncPanels();
            if (EnteringName)
            {
                bool caret = CaretShown;
                nameClock += ms;
                changed |= caret != CaretShown;
            }
            SyncTheme();
            return changed;
        }

        void SyncPanels()
        {
            Node panel = Main.Find("quitGame_mc");
            if (Game.Over && panel.Frame == 1)
            {
                bool asks = Scores.Qualifies(Game.Score);
                panel.GoTo(asks ? 3 : 2, false);
                if (asks) panel.Find("name_mc").Custom = DrawName;
                nameClock = 0;
            }
            panel.Visible = Game.Over || quitDialog;
            Main.Find("paused_mc").Visible = Game.Paused && !quitDialog;
            Main.Find("pauseHelp_btn").Visible = !Game.Over;
            Main.Find("unpause_btn").Visible = !Game.Over && !quitDialog;
            Main.Find("b_mc").Visible = Main.Find("next_mc").Visible = !Game.Paused;
        }

        void OpenScores()
        {
            newPlace = -1;
            unsaved = false;
            Enter(HighScores);
        }

        void ShowPage(int place)
        {
            page = place / ScoreScreens.PageSize * ScoreScreens.PageSize;
            for (int i = 0; i < ScoreScreens.PageSize; i++) Main.Find("line" + i + "_mc").GoTo(page + i == newPlace ? 2 : 1, false);
            SetShown(Main.Find("last_btn"), page > 0);
            SetShown(Main.Find("next_btn"), page + ScoreScreens.PageSize < Scores.Entries.Count);
        }

        static void SetShown(Node n, bool on)
        {
            n.Visible = on;
            if (!on) n.Hover = false;
        }

        void TurnPage(int by)
        {
            int to = page + by * ScoreScreens.PageSize;
            if (to >= 0 && to < Scores.Entries.Count) ShowPage(to);
        }

        void FinishName()
        {
            string name = PlayerName.Trim();
            newPlace = -1;
            unsaved = false;
            if (name.Length > 0)
            {
                bool saved;
                newPlace = Scores.Submit(name, Game.Score, out saved);
                unsaved = !saved;
                PlayerName = name;
            }
            Enter(HighScores);
        }

        bool CaretShown { get { return nameClock % 800 < 400; } }

        void DrawName(Canvas g)
        {
            const float Size = 26, Pad = 6;
            FontDef font = ScoreScreens.GameFont(Lib);
            Outline line = new Outline(), placed = new Outline();
            float width = font.Layout(PlayerName, Size, line), room = ScoreScreens.FieldWidth - 2 * Pad - 3;
            float fit = width > room ? room / width : 1;
            float x = (ScoreScreens.FieldWidth - 3 - width * fit) / 2;
            placed.Append(line, fit, 1, x, 23);
            g.Fill(placed, Color.Black);
            if (CaretShown) g.FillRectangle(x + width * fit + 1, 5, 2, ScoreScreens.FieldHeight - 10, Color.Black);
        }

        void SyncLevelButtons()
        {
            SetEnabled(Main.Find("down_btn"), StartLevel > 1);
            SetEnabled(Main.Find("up_btn"), StartLevel < 10);
        }

        static void SetEnabled(Node n, bool on)
        {
            n.Enabled = on;
            n.Alpha = on ? 1 : 0.5f;
            if (!on) n.Hover = false;
        }

        void SetLevel(int level)
        {
            StartLevel = Math.Max(1, Math.Min(10, level));
            SyncLevelButtons();
        }

        void TogglePause()
        {
            if (Game.Over || quitDialog) return;
            Play(Sfx.PopMed);
            Game.SetPaused(!Game.Paused);
        }

        void AskQuit()
        {
            if (Game.Over) return;
            if (quitDialog) { CancelQuit(); return; }
            Play(Sfx.PopMed);
            pausedBeforeQuit = Game.Paused;
            quitDialog = true;
            Game.SetPaused(true);
            Game.Version++;
        }

        void CancelQuit()
        {
            Play(Sfx.PopMed);
            quitDialog = false;
            Game.SetPaused(pausedBeforeQuit);
            Game.Version++;
        }

        void ToggleMute()
        {
            Muted = !Muted;
            if (themePlaying) audio.SilenceTheme(Muted);
            Main.Find("mute_mc").GoTo(Muted ? 2 : 1, false);
            Game.Version++;
        }

        void ToggleMusic()
        {
            if (Game.Paused) return;
            settings.Music = !settings.Music;
            settings.Save();
            Play(Sfx.PopMed);
        }

        void ToggleFastKeys()
        {
            settings.FastKeys = !settings.FastKeys;
            settings.Save();
            moving = 0;
            Play(Sfx.PopMed);
        }

        public void FocusLost()
        {
            moving = 0;
            if (Game != null) Game.SetSoftDrop(false);
            if (InGame && !Game.Over && !Game.Paused) Game.SetPaused(true);
        }

        void Activate(string button)
        {
            switch (button)
            {
                case "down_btn": SetLevel(StartLevel - 1); break;
                case "up_btn": SetLevel(StartLevel + 1); break;
                case "ok_btn": Main.Playing = true; break;
                case "mute_mc": ToggleMute(); break;
                case "pauseHelp_btn": case "unpause_btn": if (InGame) TogglePause(); break;
                case "yes_btn": case "again_btn": Enter(Menu); break;
                case "no_btn": CancelQuit(); break;
                case "scores_btn": OpenScores(); break;
                case "menu_btn": Enter(Menu); break;
                case "last_btn": TurnPage(-1); break;
                case "next_btn": TurnPage(1); break;
                case "name_btn": if (EnteringName) FinishName(); break;
            }
        }

        public bool MouseMove(PointF p, out bool overButton)
        {
            Node hit = Main.ButtonAt(p);
            overButton = hit != null;
            if (hovered == hit) return false;
            SetHover(hovered, false);
            SetHover(hit, true);
            hovered = hit;
            return true;
        }

        static void SetHover(Node n, bool on)
        {
            if (n == null) return;
            n.Hover = on;
            if (n.HitArea != null) n.Recolor = Tint.Solid(on ? 0 : LabelBlue);
        }

        public void MouseDown(PointF p) { pressed = Main.ButtonAt(p); }

        public void MouseUp(PointF p)
        {
            Node was = pressed;
            pressed = null;
            if (was != null && Main.ButtonAt(p) == was) Activate(was.Name);
        }

        public void KeyDown(Key key, bool repeat)
        {
            repeating = repeat;
            if (InGame && !Game.Over && !quitDialog) GameKey(key, repeat);
            else if (Main.Frame == Menu && !Main.Playing) MenuKey(key, repeat);
            else if (ShowingScores) ScoresKey(key, repeat);
            else if (EnteringName) NameKey(key, repeat);
            else if (InGame && !repeat)
            {
                if (key == Key.M) ToggleMute();
                else if (Game.Over)
                {
                    if (key == Key.Enter) Activate("again_btn");
                }
                else if (key == Key.Y || key == Key.Enter) Activate("yes_btn");
                else if (key == Key.N || key == Key.Escape || key == Key.Q) CancelQuit();
            }
        }

        void ScoresKey(Key key, bool repeat)
        {
            if (key == Key.Left || key == Key.Up) TurnPage(-1);
            else if (key == Key.Right || key == Key.Down) TurnPage(1);
            else if (!repeat && (key == Key.Enter || key == Key.Escape || key == Key.H)) Enter(Menu);
        }

        void NameKey(Key key, bool repeat)
        {
            if (nameClock < SettleMs) return;
            if (key == Key.Enter && !repeat) FinishName();
            else if (key == Key.Backspace && PlayerName.Length > 0)
            {
                PlayerName = PlayerName.Substring(0, PlayerName.Length - 1);
                nameClock = SettleMs * 1.6;
                Game.Version++;
            }
        }

        public void Typed(string text)
        {
            if (!EnteringName || nameClock < SettleMs || repeating) return;
            string name = ScoreStore.CleanName((PlayerName + text).TrimStart());
            if (name == PlayerName) return;
            PlayerName = name;
            nameClock = SettleMs * 1.6;
            Game.Version++;
        }

        void MenuKey(Key key, bool repeat)
        {
            if (key == Key.Up || key == Key.Right || key == Key.Plus) SetLevel(StartLevel + 1);
            else if (key == Key.Down || key == Key.Left || key == Key.Minus) SetLevel(StartLevel - 1);
            else if (key == Key.D0) SetLevel(10);
            else if (key >= Key.D1 && key <= Key.D9) SetLevel(key - Key.D0);
            else if (key == Key.Enter && !repeat) Activate("ok_btn");
            else if (key == Key.H && !repeat) OpenScores();
        }

        void GameKey(Key key, bool repeat)
        {
            switch (key)
            {
                case Key.Left: case Key.A: MoveKey(-1, repeat); break;
                case Key.Right: case Key.D: MoveKey(1, repeat); break;
                case Key.Down: case Key.S: Game.SetSoftDrop(true); break;
                case Key.Up: case Key.W: case Key.X: Game.Rotate(true); break;
                case Key.Z: case Key.End: case Key.Quote: Game.Rotate(false); break;
                case Key.Space: case Key.Ctrl: if (!repeat) Game.HardDrop(); break;
                case Key.K: if (!repeat) ToggleFastKeys(); break;
                case Key.T: if (!repeat) ToggleMusic(); break;
                case Key.M: if (!repeat) ToggleMute(); break;
                case Key.P: if (!repeat) TogglePause(); break;
                case Key.Q: case Key.Escape: if (!repeat) AskQuit(); break;
            }
        }

        void MoveKey(int by, bool repeat)
        {
            if (!settings.FastKeys) Game.Move(by);
            else if (!repeat)
            {
                Game.Move(by);
                moving = by;
                moveClock = -FastKeyMs;
            }
        }

        public void KeyUp(Key key)
        {
            if ((key == Key.Down || key == Key.S) && Game != null) Game.SetSoftDrop(false);
            if (key == Key.Left || key == Key.A) { if (moving < 0) moving = 0; }
            if (key == Key.Right || key == Key.D) { if (moving > 0) moving = 0; }
        }

        public float Fit(int width, int height, out PointF origin)
        {
            float s = Math.Min(width / Lib.Width, height / Lib.Height);
            origin = new PointF((float)Math.Floor((width - Lib.Width * s) / 2), (float)Math.Floor((height - Lib.Height * s) / 2));
            return s;
        }

        public void Draw(Canvas g) { Main.Draw(g, Tint.None); }

        public string StillKey
        {
            get
            {
                if (!InGame || Game.Over || Game.Paused || quitDialog) return null;
                return string.Join(" ", Game.Level, Game.ShownScore, Game.Lines, Muted,
                    Main.Find("pauseHelp_btn").Hover, Main.Find("mute_mc").Hover, Main.Find("mute_mc").Recolor != null);
            }
        }

        public void DrawWithoutPieces(Canvas g)
        {
            Node board = Main.Find("b_mc"), next = Main.Find("next_mc");
            board.Visible = next.Visible = false;
            Draw(g);
            board.Visible = next.Visible = true;
        }

        public void DrawPieces(Canvas g)
        {
            Main.Find("b_mc").Draw(g, Tint.None);
            Main.Find("next_mc").Draw(g, Tint.None);
        }

        void DrawTile(Canvas g, int tile, int col, int row)
        {
            Node.DrawPlaced(g, new float[] { 1, 0, 0, 1, col * 20, row * 20 }, Lib.Chars[tile + 2], Tint.None, null);
        }

        void DrawBoard(Canvas g)
        {
            if (Game == null) return;
            int[] live = new int[4];
            for (int i = 0; i < 4; i++)
            {
                int cell = Game.Cell(Game.Piece, Game.Rotation, i);
                live[i] = Game.PieceVisible ? (Game.Y + cell / 4) * Game.Cols + Game.X + cell % 4 : -1;
            }
            for (int row = 0; row < Game.Rows; row++)
                for (int col = 0; col < Game.Cols; col++)
                {
                    int tile = Array.IndexOf(live, row * Game.Cols + col) >= 0 ? Game.Piece + 1 : Game[row, col];
                    if (tile > 0) DrawTile(g, tile, col, row);
                }
            if (Game.FlashOn)
                foreach (int row in Game.ClearingRows) g.FillRectangle(0, row * 20, Game.Cols * 20, 20, Color.White);
        }

        void DrawNext(Canvas g)
        {
            if (Game == null || !Game.Started) return;
            for (int i = 0; i < 4; i++)
            {
                int cell = Game.Cell(Game.Next, 0, i);
                DrawTile(g, Game.Next + 1, cell % 4, cell / 4);
            }
        }
    }

    public sealed class View
    {
        readonly App app;
        Canvas backdrop, still;
        string stillKey;
        public Canvas Canvas;
        public float Scale;
        public PointF Origin;

        public View(App app) { this.app = app; }

        public void Resize(int width, int height)
        {
            if (Canvas != null && Canvas.Width == width && Canvas.Height == height) return;
            Scale = app.Fit(width, height, out Origin);
            Canvas = new Canvas(width, height);
            still = null;
            stillKey = null;
            backdrop = new Canvas(width, height);
            backdrop.DrawBackdrop(Origin, Scale, app.Lib.Background, App.Stripe);
        }

        public PointF ToStage(float x, float y) { return new PointF((x - Origin.X) / Scale, (y - Origin.Y) / Scale); }

        public void Draw()
        {
            string key = app.StillKey;
            if (key == null)
            {
                Start(Canvas, backdrop);
                app.Draw(Canvas);
                return;
            }
            if (still == null) still = new Canvas(Canvas.Width, Canvas.Height);
            if (key != stillKey)
            {
                Start(still, backdrop);
                app.DrawWithoutPieces(still);
                stillKey = key;
            }
            Start(Canvas, still);
            app.DrawPieces(Canvas);
        }

        void Start(Canvas to, Canvas from)
        {
            Array.Copy(from.Pixels, to.Pixels, to.Pixels.Length);
            to.M = new float[] { Scale, 0, 0, Scale, Origin.X, Origin.Y };
        }

        public static float DefaultScale(int screenHeight, float stageHeight)
        {
            return Math.Max(1, (float)Math.Floor(screenHeight * 0.8f / stageHeight * 2) / 2);
        }
    }
}