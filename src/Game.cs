using System;
using System.Collections.Generic;

namespace NBlox
{
    public enum Sfx { PopLo = 33, PopMed = 34, PopHi = 35, Win = 36, End = 37, Drop = 38 }

    public sealed class Bag
    {
        readonly Random random;
        readonly int[] shapes = new int[8];
        int at;

        public Bag(Random random)
        {
            this.random = random;
            Fill();
            at = 1;
        }

        void Fill()
        {
            for (int i = 0; i < 7; i++) shapes[i] = i;
            shapes[7] = random.Next(7);
            for (int i = 7; i > 0; i--)
            {
                int j = random.Next(i + 1), t = shapes[i];
                shapes[i] = shapes[j];
                shapes[j] = t;
            }
            at = 0;
        }

        public int Next()
        {
            if (at == shapes.Length) Fill();
            return shapes[at++];
        }
    }

    public sealed class Game
    {
        public const int Cols = 10;
        public const int Rows = 18;
        public const double FrameMs = 1000.0 / 24;
        public const int ClearFrames = 6;

        static readonly int[] Shapes =
        {
            5, 6, 9, 10,  5, 6, 9, 10,  5, 6, 9, 10,  5, 6, 9, 10,
            4, 5, 6, 9,   1, 4, 5, 9,   1, 4, 5, 6,   1, 5, 6, 9,
            4, 5, 9, 10,  2, 5, 6, 9,   4, 5, 9, 10,  2, 5, 6, 9,
            5, 6, 8, 9,   1, 5, 6, 10,  5, 6, 8, 9,   1, 5, 6, 10,
            4, 5, 6, 8,   0, 1, 5, 9,   2, 4, 5, 6,   1, 5, 9, 10,
            4, 5, 6, 10,  1, 5, 8, 9,   0, 4, 5, 6,   1, 2, 5, 9,
            4, 5, 6, 7,   1, 5, 9, 13,  4, 5, 6, 7,   1, 5, 9, 13
        };
        static readonly int[] LineScores = { 0, 40, 100, 300, 1200 };

        readonly int[] cells = new int[Cols * Rows];
        readonly List<int> clearing = new List<int>();
        readonly Func<int> nextShape;
        readonly Action<Sfx> play;
        double frameClock, gravityClock;
        int clearFrame;
        bool softDropHeld, softDropTapped;

        public int Piece, Next, Rotation, X, Y;
        public int Score, ShownScore, Lines, Level;
        public readonly int StartLevel;
        public bool Started, Over, Paused;
        public int Version;

        public Game(int startLevel, Func<int> nextShape, Action<Sfx> play)
        {
            StartLevel = Level = startLevel;
            this.nextShape = nextShape;
            this.play = play;
        }

        public bool Clearing { get { return clearing.Count > 0; } }
        public bool PieceVisible { get { return Started && !Clearing; } }
        public bool FlashOn { get { return Clearing && clearFrame % 2 == 1; } }
        public IList<int> ClearingRows { get { return clearing; } }
        public double GravityMs { get { return Level < 10 ? 600 - Level * 50 : 100; } }

        public int this[int row, int col]
        {
            get { return cells[row * Cols + col]; }
            set { cells[row * Cols + col] = value; }
        }

        public static int Cell(int shape, int rotation, int i)
        {
            return Shapes[shape * 16 + rotation * 4 + i];
        }

        public void Start()
        {
            Piece = nextShape();
            Next = nextShape();
            ResetPiecePosition();
            Started = true;
            Version++;
        }

        void ResetPiecePosition()
        {
            X = 3;
            Y = -1;
            Rotation = 0;
        }

        public bool Fits(int x, int y, int rotation)
        {
            for (int i = 0; i < 4; i++)
            {
                int cell = Cell(Piece, rotation, i);
                int col = x + cell % 4, row = y + cell / 4;
                if (col < 0 || col >= Cols || row >= Rows) return false;
                if (row >= 0 && cells[row * Cols + col] != 0) return false;
            }
            return true;
        }

        bool Accepting { get { return Started && !Over && !Paused && !Clearing; } }

        public void Move(int dx)
        {
            if (!Accepting || !Fits(X + dx, Y, Rotation)) return;
            X += dx;
            Version++;
        }

        public void Rotate(bool clockwise)
        {
            if (!Accepting) return;
            int r = (Rotation + (clockwise ? 1 : 3)) % 4;
            if (!Fits(X, Y, r)) return;
            Rotation = r;
            play(Sfx.PopHi);
            Version++;
        }

        public void SetSoftDrop(bool held)
        {
            if (held && !softDropHeld && Accepting) softDropTapped = true;
            softDropHeld = held;
        }

        public void HardDrop()
        {
            if (!Accepting) return;
            play(Sfx.Drop);
            while (Fits(X, Y + 1, Rotation)) Step();
            Step();
        }

        public void SetPaused(bool paused)
        {
            if (Paused == paused) return;
            Paused = paused;
            softDropTapped = false;
            gravityClock = 0;
            Version++;
        }

        public void Update(double ms)
        {
            if (!Started || Paused) return;

            if (!Over && !Clearing)
            {
                gravityClock += ms;
                while (gravityClock >= GravityMs && !Over && !Clearing)
                {
                    gravityClock -= GravityMs;
                    Step();
                }
            }

            frameClock += ms;
            while (frameClock >= FrameMs)
            {
                frameClock -= FrameMs;
                if (Clearing)
                {
                    Version++;
                    if (++clearFrame >= ClearFrames) FinishClear();
                }
                else if (!Over && (softDropHeld || softDropTapped))
                {
                    softDropTapped = false;
                    Step();
                }
            }
        }

        public void Step()
        {
            Score++;
            Version++;
            if (Fits(X, Y + 1, Rotation)) Y++;
            else Lock();
        }

        void Lock()
        {
            for (int i = 0; i < 4; i++)
            {
                int cell = Cell(Piece, Rotation, i);
                int row = Y + cell / 4;
                if (row >= 0) cells[row * Cols + X + cell % 4] = Piece + 1;
            }

            for (int row = 0; row < Rows; row++)
            {
                int col = 0;
                while (col < Cols && cells[row * Cols + col] != 0) col++;
                if (col == Cols) clearing.Add(row);
            }
            clearFrame = 0;
            Lines += clearing.Count;
            Score += LineScores[clearing.Count] * Level;
            ShownScore = Score;


            Level = Lines / 10 + StartLevel;
            if (Clearing) play(Sfx.Win);
            else
            {
                play(Sfx.PopLo);
                Spawn();
            }
        }

        void Spawn()
        {
            Piece = Next;
            Next = nextShape();
            ResetPiecePosition();
            if (!Fits(X, Y, Rotation)) EndGame();
        }

        void EndGame()
        {
            Over = true;
            play(Sfx.End);
        }

        void FinishClear()
        {
            foreach (int cleared in clearing)
            {
                Array.Copy(cells, 0, cells, Cols, cleared * Cols);
                Array.Clear(cells, 0, Cols);
            }
            clearing.Clear();
            gravityClock = 0;
            if (!Over) Spawn();
        }
    }
}
