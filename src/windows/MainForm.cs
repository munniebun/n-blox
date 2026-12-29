using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

[assembly: AssemblyTitle("N-Blox")]
[assembly: AssemblyProduct("N-Blox")]
[assembly: AssemblyDescription("Desktop port of the Flash game Tetris N-Blox")]
[assembly: AssemblyVersion("1.0.0.0")]

namespace NBlox
{
    public sealed class MainForm : Form
    {
        readonly SoundBank sounds = new SoundBank();
        readonly App app;
        readonly View view;
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly Timer timer = new Timer();
        readonly HashSet<Keys> held = new HashSet<Keys>();
        Bitmap frame;
        double last;

        public MainForm(Settings settings, ScoreStore scores)
        {
            app = new App(settings, scores, sounds);
            view = new View(app);

            Text = "N-Blox";
            AutoScaleMode = AutoScaleMode.None;
            BackColor = app.Lib.Background;
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Opaque, true);
            StartPosition = FormStartPosition.CenterScreen;
            float scale = View.DefaultScale(Screen.PrimaryScreen.WorkingArea.Height, app.Lib.Height);
            ClientSize = new Size((int)(app.Lib.Width * scale), (int)(app.Lib.Height * scale));
            MinimumSize = SizeFromClientSize(new Size((int)app.Lib.Width, (int)app.Lib.Height));

            timer.Interval = 10;
            timer.Tick += delegate { Tick(); };
            timer.Start();
        }

        void Tick()
        {
            double now = clock.Elapsed.TotalMilliseconds;
            double ms = Math.Min(now - last, 250);
            last = now;
            if (app.Update(ms)) Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            int w = ClientSize.Width, h = ClientSize.Height;
            if (w <= 0 || h <= 0) return;
            view.Resize(w, h);
            view.Draw();
            if (frame == null || frame.Width != w || frame.Height != h)
            {
                if (frame != null) frame.Dispose();
                frame = new Bitmap(w, h, PixelFormat.Format32bppRgb);
            }
            BitmapData data = frame.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
            Marshal.Copy(view.Canvas.Pixels, 0, data.Scan0, w * h);
            frame.UnlockBits(data);
            e.Graphics.DrawImageUnscaled(frame, 0, 0);
        }

        public static Key Translate(Keys k)
        {
            if (k >= Keys.D0 && k <= Keys.D9) return Key.D0 + (k - Keys.D0);
            if (k >= Keys.NumPad0 && k <= Keys.NumPad9) return Key.D0 + (k - Keys.NumPad0);
            switch (k)
            {
                case Keys.Left: return Key.Left;
                case Keys.Right: return Key.Right;
                case Keys.Up: return Key.Up;
                case Keys.Down: return Key.Down;
                case Keys.Space: return Key.Space;
                case Keys.ControlKey: return Key.Ctrl;
                case Keys.Enter: return Key.Enter;
                case Keys.Escape: return Key.Escape;
                case Keys.End: return Key.End;
                case Keys.OemQuotes: return Key.Quote;
                case Keys.Oemplus: case Keys.Add: return Key.Plus;
                case Keys.OemMinus: case Keys.Subtract: return Key.Minus;
                case Keys.Back: return Key.Backspace;
                case Keys.A: return Key.A;
                case Keys.D: return Key.D;
                case Keys.H: return Key.H;
                case Keys.K: return Key.K;
                case Keys.M: return Key.M;
                case Keys.N: return Key.N;
                case Keys.P: return Key.P;
                case Keys.Q: return Key.Q;
                case Keys.S: return Key.S;
                case Keys.T: return Key.T;
                case Keys.W: return Key.W;
                case Keys.X: return Key.X;
                case Keys.Y: return Key.Y;
                case Keys.Z: return Key.Z;
                default: return Key.None;
            }
        }
        protected override bool IsInputKey(Keys keyData) { return true; }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.Alt) return;
            app.KeyDown(Translate(e.KeyCode), !held.Add(e.KeyCode));
            Invalidate();
        }

        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            base.OnKeyPress(e);
            app.Typed(e.KeyChar.ToString());
            Invalidate();
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);
            held.Remove(e.KeyCode);
            app.KeyUp(Translate(e.KeyCode));
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (view.Canvas == null) return;
            bool over;
            if (app.MouseMove(view.ToStage(e.X, e.Y), out over)) Invalidate();
            Cursor = over ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && view.Canvas != null) app.MouseDown(view.ToStage(e.X, e.Y));
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left || view.Canvas == null) return;
            app.MouseUp(view.ToStage(e.X, e.Y));
            Invalidate();
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            held.Clear();
            app.FocusLost();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                timer.Dispose();
                sounds.Dispose();
                if (frame != null) frame.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.Run(new MainForm(Settings.Default(), ScoreStore.Default()));
        }
    }
}