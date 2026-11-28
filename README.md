# Sakura Drift Wallpaper

[English](README.md) · [Русский](README.ru.md)

Live ASCII wallpaper for Windows. A pink sakura branch bends gently on a black background and sheds small petals in a seamless 20-second loop. The branch and petal glyphs dim and brighten independently. Every display gets its own centered composition.

![Pink sakura branch made of glyphs on black](media/preview.png)

## Install or preview

1. Open [Sakura Drift Wallpaper.exe](installers/Sakura%20Drift%20Wallpaper.exe) and confirm. The installer adds and applies the theme for your Windows account. It starts the desktop renderer at sign-in.
2. Switch wallpapers in **Settings → Personalization → Themes**. Choosing another theme stops live drawing.
3. To preview in a window, build the project and open the renderer in `dist/app/`. Press **F11** for fullscreen, **Space** to pause, and **Esc** to exit.

The installer accepts Windows 10 21H2 and 22H2, and Windows 11 22H2 or newer. Installer self-checks and frame rendering were tested on Windows 11.

## Build

Run `./build.ps1 -Verify` in PowerShell on 64-bit Windows with .NET Framework 4.x. The installer is in `dist/`. The packed artwork is in `assets/`. To regenerate it, place your source image at `artwork/reference.png` and run `py artwork/prepare_branch.py` with Pillow installed.
