using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using SDL;
using static SDL.SDL3;

namespace NBlox
{
    static unsafe class Program
    {
        static int Main()
        {
            SDL_SetHint(SDL_HINT_FRAMEBUFFER_ACCELERATION, "0"u8);
            SDL_SetHint("SDL_VIDEO_X11_XINPUT2"u8, "0"u8);
            if (!SDL_Init(SDL_InitFlags.SDL_INIT_VIDEO))
            {
                Console.Error.WriteLine("N-Blox needs a graphical desktop: " + SDL_GetError());
                return 1;
            }
            try { return Run(); }
            finally { SDL_Quit(); }
        }

        static int Run()
        {
            SDL_InitSubSystem(SDL_InitFlags.SDL_INIT_AUDIO);
            Audio audio = new Audio();
            App app = new App(Settings.Default(), ScoreStore.Default(), audio);
            View view = new View(app);

            SDL_Rect area;
            int screen = SDL_GetDisplayUsableBounds(SDL_GetPrimaryDisplay(), &area) ? area.h : 720;
            float scale = View.DefaultScale(screen, app.Lib.Height);
            SDL_SetAppMetadata("N-Blox", "1.0", "n-blox");
            SDL_Window* window = SDL_CreateWindow("N-Blox", (int)(app.Lib.Width * scale), (int)(app.Lib.Height * scale),
                SDL_WindowFlags.SDL_WINDOW_RESIZABLE | SDL_WindowFlags.SDL_WINDOW_HIGH_PIXEL_DENSITY);
            if (window == null)
            {
                Console.Error.WriteLine("Could not open a window: " + SDL_GetError());
                return 1;
            }
            SDL_SetWindowMinimumSize(window, (int)app.Lib.Width, (int)app.Lib.Height);
            SetIcon(window, app);
            SDL_Cursor* arrow = SDL_CreateSystemCursor(SDL_SystemCursor.SDL_SYSTEM_CURSOR_DEFAULT);
            SDL_Cursor* hand = SDL_CreateSystemCursor(SDL_SystemCursor.SDL_SYSTEM_CURSOR_POINTER);

            Stopwatch clock = Stopwatch.StartNew();
            double last = 0;
            bool dirty = true, typing = false;
            while (true)
            {
                SDL_Event e;
                for (bool any = SDL_WaitEventTimeout(&e, 10); any; any = SDL_PollEvent(&e))
                {
                    float density = SDL_GetWindowPixelDensity(window);
                    switch (e.Type)
                    {
                        case SDL_EventType.SDL_EVENT_QUIT: return 0;
                        case SDL_EventType.SDL_EVENT_WINDOW_FOCUS_LOST: app.FocusLost(); break;
                        case SDL_EventType.SDL_EVENT_WINDOW_EXPOSED:
                        case SDL_EventType.SDL_EVENT_WINDOW_PIXEL_SIZE_CHANGED: dirty = true; break;
                        case SDL_EventType.SDL_EVENT_KEY_DOWN:
                            if ((e.key.mod & SDL_Keymod.SDL_KMOD_ALT) != 0) break;
                            app.KeyDown(Translate(e.key.key), e.key.repeat);
                            dirty = true;
                            break;
                        case SDL_EventType.SDL_EVENT_TEXT_INPUT:
                            app.Typed(e.text.GetText() ?? "");
                            dirty = true;
                            break;
                        case SDL_EventType.SDL_EVENT_KEY_UP: app.KeyUp(Translate(e.key.key)); break;
                        case SDL_EventType.SDL_EVENT_MOUSE_MOTION:
                            if (view.Canvas == null) break;
                            dirty |= app.MouseMove(view.ToStage(e.motion.x * density, e.motion.y * density), out bool over);
                            SDL_SetCursor(over ? hand : arrow);
                            break;
                        case SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN:
                        case SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP:
                            if (view.Canvas == null || e.button.button != 1) break;
                            PointF p = view.ToStage(e.button.x * density, e.button.y * density);
                            if (e.button.down) app.MouseDown(p);
                            else app.MouseUp(p);
                            dirty = true;
                            break;
                    }
                }
                double now = clock.Elapsed.TotalMilliseconds;
                dirty |= app.Update(Math.Min(now - last, 250));
                last = now;
                if (typing != app.EnteringName)
                {
                    typing = !typing;
                    if (typing) SDL_StartTextInput(window);
                    else SDL_StopTextInput(window);
                }
                audio.KeepThemeGoing();
                if (dirty) dirty = !Show(window, view);
            }
        }

        static bool Show(SDL_Window* window, View view)
        {
            SDL_Surface* target = SDL_GetWindowSurface(window);
            if (target == null || target->w <= 0 || target->h <= 0) return false;
            view.Resize(target->w, target->h);
            view.Draw();
            fixed (int* pixels = view.Canvas.Pixels)
            {
                SDL_Surface* frame = SDL_CreateSurfaceFrom(target->w, target->h, SDL_PixelFormat.SDL_PIXELFORMAT_XRGB8888, (IntPtr)pixels, target->w * 4);
                SDL_BlitSurface(frame, null, target, null);
                SDL_DestroySurface(frame);
            }
            return SDL_UpdateWindowSurface(window);
        }

        static void SetIcon(SDL_Window* window, App app)
        {
            const int Size = 64;
            Canvas c = new Canvas(Size, Size);
            c.M = new float[] { 1, 0, 0, 1, 1, 11 };
            foreach (int cell in new int[] { 0, 1, 2, 5 })
                Node.DrawPlaced(c, new float[] { 1, 0, 0, 1, cell % 4 * 20 + 1, cell / 4 * 20 + 1 }, app.Lib.Chars[4], Tint.None, null);
            fixed (int* pixels = c.Pixels)
            {
                SDL_Surface* icon = SDL_CreateSurfaceFrom(Size, Size, SDL_PixelFormat.SDL_PIXELFORMAT_ARGB8888, (IntPtr)pixels, Size * 4);
                SDL_SetWindowIcon(window, icon);
                SDL_DestroySurface(icon);
            }
        }

        static Key Translate(SDL_Keycode k)
        {
            if (k >= SDL_Keycode.SDLK_0 && k <= SDL_Keycode.SDLK_9) return Key.D0 + (int)(k - SDL_Keycode.SDLK_0);
            if (k >= SDL_Keycode.SDLK_KP_1 && k <= SDL_Keycode.SDLK_KP_9) return Key.D1 + (int)(k - SDL_Keycode.SDLK_KP_1);
            switch (k)
            {
                case SDL_Keycode.SDLK_KP_0: return Key.D0;
                case SDL_Keycode.SDLK_LEFT: return Key.Left;
                case SDL_Keycode.SDLK_RIGHT: return Key.Right;
                case SDL_Keycode.SDLK_UP: return Key.Up;
                case SDL_Keycode.SDLK_DOWN: return Key.Down;
                case SDL_Keycode.SDLK_SPACE: return Key.Space;
                case SDL_Keycode.SDLK_LCTRL: case SDL_Keycode.SDLK_RCTRL: return Key.Ctrl;
                case SDL_Keycode.SDLK_RETURN: case SDL_Keycode.SDLK_KP_ENTER: return Key.Enter;
                case SDL_Keycode.SDLK_ESCAPE: return Key.Escape;
                case SDL_Keycode.SDLK_END: return Key.End;
                case SDL_Keycode.SDLK_APOSTROPHE: return Key.Quote;
                case SDL_Keycode.SDLK_PLUS: case SDL_Keycode.SDLK_EQUALS: case SDL_Keycode.SDLK_KP_PLUS: return Key.Plus;
                case SDL_Keycode.SDLK_MINUS: case SDL_Keycode.SDLK_KP_MINUS: return Key.Minus;
                case SDL_Keycode.SDLK_BACKSPACE: return Key.Backspace;
                case SDL_Keycode.SDLK_A: return Key.A;
                case SDL_Keycode.SDLK_D: return Key.D;
                case SDL_Keycode.SDLK_H: return Key.H;
                case SDL_Keycode.SDLK_K: return Key.K;
                case SDL_Keycode.SDLK_M: return Key.M;
                case SDL_Keycode.SDLK_N: return Key.N;
                case SDL_Keycode.SDLK_P: return Key.P;
                case SDL_Keycode.SDLK_Q: return Key.Q;
                case SDL_Keycode.SDLK_S: return Key.S;
                case SDL_Keycode.SDLK_T: return Key.T;
                case SDL_Keycode.SDLK_W: return Key.W;
                case SDL_Keycode.SDLK_X: return Key.X;
                case SDL_Keycode.SDLK_Y: return Key.Y;
                case SDL_Keycode.SDLK_Z: return Key.Z;
                default: return Key.None;
            }
        }

        sealed class Sound
        {
            readonly byte[] pcm;
            readonly SDL_AudioStream* stream;

            public Sound(string resource)
            {
                using MemoryStream ms = new MemoryStream();
                using (Stream s = App.Resource(resource)) s.CopyTo(ms);
                byte[] wav = ms.ToArray();
                pcm = wav[44..];
                SDL_AudioSpec spec = new SDL_AudioSpec { format = SDL_AudioFormat.SDL_AUDIO_S16LE, channels = 1, freq = BitConverter.ToInt32(wav, 24) };
                stream = SDL_OpenAudioDeviceStream(SDL_AUDIO_DEVICE_DEFAULT_PLAYBACK, &spec, null, IntPtr.Zero);
                if (stream != null) SDL_ResumeAudioStreamDevice(stream);
            }

            public int Length { get { return pcm.Length; } }
            public int Queued { get { return stream == null ? 0 : SDL_GetAudioStreamQueued(stream); } }

            public void Add()
            {
                if (stream == null) return;
                fixed (byte* p = pcm) SDL_PutAudioStreamData(stream, (IntPtr)p, pcm.Length);
            }

            public void Play()
            {
                Stop();
                Add();
                if (stream != null) SDL_FlushAudioStream(stream);
            }

            public void Stop() { if (stream != null) SDL_ClearAudioStream(stream); }

            public void Pause(bool on)
            {
                if (stream == null) return;
                if (on) SDL_PauseAudioStreamDevice(stream);
                else SDL_ResumeAudioStreamDevice(stream);
            }
        }

        sealed class Audio : IAudio
        {
            readonly Dictionary<Sfx, Sound> sounds = new Dictionary<Sfx, Sound>();
            readonly Sound theme = new Sound("theme.wav");
            bool themeOn;

            public Audio()
            {
                foreach (Sfx id in Enum.GetValues<Sfx>()) sounds[id] = new Sound("sound_" + (int)id + ".wav");
            }

            public void Play(Sfx id) { sounds[id].Play(); }

            public void StartTheme(bool silent)
            {
                theme.Stop();
                theme.Pause(silent);
                themeOn = true;
                KeepThemeGoing();
            }

            public void StopTheme()
            {
                themeOn = false;
                theme.Stop();
            }

            public void SilenceTheme(bool silent) { theme.Pause(silent); }

            public void KeepThemeGoing()
            {
                if (themeOn && theme.Queued < theme.Length / 4) theme.Add();
            }
        }
    }
}