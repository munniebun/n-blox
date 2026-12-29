# N-Blox for Windows and Linux

A native port of Tetris N-Blox, the 2003–2009 Flash game by Paul Neave and Tetris
Holding, rebuilt from the game's SWF files.

| System | File | Needs |
|---|---|---|
| Windows | `N-Blox.exe` | Windows 10 or 11 |
| Linux | `N-Blox-linux-x64.tar.gz` | 64-bit Intel/AMD, glibc 2.34 or newer, a desktop using X11 or Wayland |

The Linux version should run on most up-to-date distros, as long as they have glibc
2.34 or newer. If you use one of these, the oldest version that works is:

- **Ubuntu:** 22.04
- **Debian:** 12
- **Fedora:** 35

Download the finished games from the [Releases page](../../releases), or build them
yourself as described below.

On Linux, unpack it and start the program:

    tar xzf N-Blox-linux-x64.tar.gz
    ./n-blox/n-blox

If the window has no title bar on Wayland, install `libdecor` (`libdecor-0-0` and
`libdecor-0-plugin-1-cairo` on Debian and Ubuntu).

## Controls

| Key | Action |
|---|---|
| Left / Right, or A / D | Move |
| Down or S | Soft drop |
| Space or Ctrl | Hard drop |
| Up, W or X | Rotate clockwise |
| Z, End or ' | Rotate counter-clockwise |
| P | Pause and help |
| T | Theme tune on or off (off at first) |
| M | Mute |
| K | Faster keys on or off |
| Q or Esc | Quit to the menu |
| Arrows, 0–9, Enter | Choose a level and start (0 is level 10) |
| H | High scores, from the menu; arrows turn the page, Enter or Esc closes them |

The mouse works for everything except the pieces. The window can be resized.
The K and T choices are remembered in `%APPDATA%\N-Blox\settings.txt` on Windows
and `~/.config/N-Blox/settings.txt` on Linux.

## What is the same

The pieces and how they are dealt, rotation, speeds, scoring, artwork, animations,
font and sounds come from the game's SWF files. The original loaded its theme tune
from a separate file; it is included here.

## What is different

- There is a list of the 100 best scores on this computer. When a game makes the
  list, it asks for a name; leave it blank to skip. The list is in `scores.txt`,
  next to `settings.txt`, and includes scores from the first version of this port.
- Fixed: clearing a line duplicated blocks on the top row.
- Holding Space or Ctrl drops one piece, not one after another.
- With faster keys on, a held key moves at once and then every 40 ms.
- The game pauses when the window loses focus.
- The menus work from the keyboard, and Esc quits as well as Q.
- The Tetris Friends web address is shown but cannot be clicked, and there are no
  ads or visitor tracking.

## Building

| To build | You need |
|---|---|
| The Windows version | Windows 10 or 11. Its .NET Framework 4 already includes the C# compiler |
| The Linux version | Linux or Windows, the .NET 10 SDK, Python 3, and internet access for the first build, which downloads SDL from nuget.org |

Run the commands in the project folder.

Windows version, in Command Prompt. This makes `N-Blox.exe`:

    %WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /optimize+ ^
      /target:winexe /out:N-Blox.exe ^
      /win32icon:assets\icon.ico /win32manifest:src\windows\app.manifest ^
      /r:System.dll,System.Core.dll,System.Drawing.dll,System.Windows.Forms.dll ^
      /resource:assets\scene.txt,scene.txt ^
      /resource:assets\sound_33.wav,sound_33.wav ^
      /resource:assets\sound_34.wav,sound_34.wav ^
      /resource:assets\sound_35.wav,sound_35.wav ^
      /resource:assets\sound_36.wav,sound_36.wav ^
      /resource:assets\sound_37.wav,sound_37.wav ^
      /resource:assets\sound_38.wav,sound_38.wav ^
      /resource:assets\theme.wav,theme.wav ^
      src\*.cs src\windows\*.cs

To build the tests instead, replace the second line with
`/target:exe /main:NBlox.Tests /out:Tests.exe ^`, remove the third and add
`tests\Tests.cs` at the end. Then run `Tests.exe shots`, which saves pictures of the
screens in `shots`.

Linux version. This makes `N-Blox-linux-x64.tar.gz` (on Windows, use `python`):

    dotnet publish src/linux/n-blox.csproj -c Release -o build/linux
    python3 tools/pack_linux.py build/linux/n-blox N-Blox-linux-x64.tar.gz

The files in `assets/` are already included, so a normal build does not need this
step. `tools/make_icon.ps1` draws the icon, and `tools/extract_assets.py` (needs
Python and ffmpeg) takes the rest from the game's SWF files, without running them:

    python -I tools/extract_assets.py game.swf assets music.swf

| File | Purpose |
|---|---|
| `src/Game.cs` | The rules |
| `src/App.cs` | Screens and controls |
| `src/Scene.cs`, `src/Canvas.cs` | Draw the original vector art and animations |
| `src/Settings.cs`, `src/Scores.cs` | Remembered choices and high scores |
| `src/ScoreScreens.cs` | The high score list and name box |
| `src/windows/`, `src/linux/` | The window and sound on each system |
| `tests/Tests.cs` | The automatic tests |
| `tools/` | Make the assets and pack the Linux version |

## About this project

This is a fan project, made for fun and as a way to learn. It is non-profit and is
not affiliated with or endorsed by the game's owners.

Tetris and N-Blox are trademarks of Tetris Holding, which also owns the artwork.
The theme tune and sounds belong to their respective owners.
