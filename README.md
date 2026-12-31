# Folderize

Adds an Explorer command that moves selected files into a new folder named after the file you right-click.

The command uses the file you right-click. It creates a folder with that name, without the extension, in the same place, and moves the selected files into it. The originals do not stay behind. Folders in the selection are left where they are.

Folderize is a per-user Windows app. It does not need an administrator account, and it does not change anything under `HKEY_LOCAL_MACHINE`.

## Requirements

- Windows 10 or Windows 11, 64-bit
- .NET Framework 4, which is included with Windows

The context-menu command is a classic shell extension. On Windows 11 it appears in the full menu. If you only see the short menu, choose **Show more options**, or hold Shift while you right-click.

## Install

Download [Folderize 1.2.0](https://github.com/CallMePoupee/Folderize/releases/tag/v1.2.0) and extract `Folderize-1.2.0-windows-x64.zip`.

Run `Installer.bat`. It copies Folderize into `%LOCALAPPDATA%\MoveToNamedFolder` and opens the install window. You can also copy those files there yourself and run:

```bat
Folderize.exe --install --dll "%LOCALAPPDATA%\MoveToNamedFolder\MoveToNamedFolder.dll"
```

Add `--quiet` to install without opening the window.

Installation registers four things for the current user:

- the context-menu handler on `HKEY_CURRENT_USER\Software\Classes\*\shellex\ContextMenuHandlers\MoveToNamedFolder`
- the shell class `{B7E4C2A1-9D58-4F63-8A70-1C5E6D3F2B90}`
- an uninstall entry named Folderize
- a Start menu shortcut named Folderize

If the command does not appear, close File Explorer and open it again. Explorer keeps a shell extension loaded until it restarts, so replacing the DLL does not update a menu that is already open.

## Use

1. Select one or more files in File Explorer.
2. Right-click one of the selected files. That file is the one that names the folder.
3. Click the Folderize command. In French it reads **Déplacer vers le dossier "name"**.

Nothing else is shown when every selected file moves. A dialog appears only when Folderize needs a choice, or when a file could not be moved.

### Folder name

The folder is named from the file you right-click.

| File | Folder |
| --- | --- |
| `Report.pdf` | `Report` |
| `photo.v2.jpg` | `photo.v2` |
| `.gitignore` | `.gitignore` |
| `readme` | `readme` |
| `CON.txt` | `CON (1)` |

The last extension is removed. A leading dot is kept, so a name like `.gitignore` stays whole. Spaces and dots at the end of the name are removed. Windows device names such as `CON`, `PRN`, `AUX`, `NUL`, and `COM1` become `name (1)`, because Windows will not create a folder with those names. If nothing usable remains, the folder is named `dossier`.

### When the name is already taken

If a folder with that name is already there, Folderize asks whether to add the files to it or to create `name (1)`, then `name (2)`, and so on.

If a file already uses that name, Folderize sets it aside, creates the folder, and moves it inside. If that file is not part of the selection, Folderize asks before creating `name (1)`.

If a file inside the destination already has the same name, the choices are **keep both**, **replace**, and **skip**. Keep both saves the incoming file as `name (1).ext`. **Apply to all** remembers the choice for the rest of the selection.

A new folder that ends up empty is removed. A file that was set aside is put back if the move never happens.

Directories are skipped. On the same drive, files are moved. Across drives, they are copied and then the original is deleted.

## Language

Folderize follows the Windows display language. French Canada (`fr-CA`) uses French. Brazilian Portuguese stays `pt-BR`. Traditional Chinese (`zh-TW`, `zh-HK`, `zh-MO`, or a `Hant` locale) stays Traditional Chinese. Norwegian Bokmål, Nynorsk, and `no` use Norwegian. Any other language uses its two-letter code when that translation exists.

These languages are included:

French, English, Spanish, German, Italian, Portuguese, Brazilian Portuguese, Dutch, Polish, Russian, Ukrainian, Swedish, Danish, Norwegian, Finnish, Czech, Romanian, Hungarian, Turkish, Greek, Japanese, Korean, Simplified Chinese, Traditional Chinese, and Arabic.

If the Windows language is not in that list, the command and the windows are in English. There is no language picker. Install records `Language` as `auto` under `HKEY_CURRENT_USER\Software\MoveToNamedFolder`. The running language always comes from Windows, not from a saved choice.

## Uninstall

Open Folderize from the Start menu and click **Uninstall**, or run:

```bat
"%LOCALAPPDATA%\MoveToNamedFolder\Folderize.exe" --uninstall
```

`--quiet` removes it without asking. This deletes the context-menu handler, the shell class, the uninstall entry, and the Start menu shortcut. Close File Explorer and open it again if the command is still visible.

The program files in `%LOCALAPPDATA%\MoveToNamedFolder` are left in place.

## Build from source

The build uses the C# compiler that ships with .NET Framework. Visual Studio is not required.

Double-click `Folderize.bat`, or run it from a command prompt. The script compiles a 64-bit `Folderize.exe` and `MoveToNamedFolder.dll` into `%LOCALAPPDATA%\MoveToNamedFolder`, copies the fonts and icons there, and opens the installer.

The compiler is `csc.exe` for C# 5. The project stays in that language: no string interpolation, no `nameof`, no null-conditional operators, and no expression-bodied members. `Strings.cs` and `MoveToNamedFolder.cs` are UTF-8 with a byte order mark.

To check the move rules and the shipped text without opening a window:

```bat
"%LOCALAPPDATA%\MoveToNamedFolder\Folderize.exe" --selftest
```

A good run prints `PASS`.

`Build-Icon.ps1` can rebuild `icon.ico` from `icon.png`. The normal build does not run it. `icon.ico` is the window, taskbar, shortcut, and menu image. `icon.png` is only a fallback for the menu.

## What is in this repository

| Path | Purpose |
| --- | --- |
| `Folderize.bat` | Compiles and installs for the current user |
| `MoveToNamedFolder.cs` | The shell command, the mover, and the windows |
| `Strings.cs` | The text for every shipped language |
| `app.manifest` | Per-monitor DPI awareness and `asInvoker` |
| `icon.ico`, `icon.png` | The Folderize icon |
| `fonts\` | FF Kaytek Rounded and Font Awesome 7 Free Solid |

The interface uses FF Kaytek Rounded. Close, minimize, and the other small icons use Font Awesome 7 Free Solid. The Font Awesome license is `fonts/FontAwesome-LICENSE.txt`.

Version 1.2.0 is assembly version `1.2.0.0`.
