# Folderize

Adds an Explorer command that moves selected files into a new folder named after the file you right-click.

The command uses the file you right-click. It creates a folder with that name and moves the selected files into it.

Folderize is a per-user Windows app. It does not need an administrator account, and it does not change anything under `HKEY_LOCAL_MACHINE`.

## Requirements

- Windows 10 or Windows 11, 64-bit
- .NET Framework 4, which is included with Windows

The context-menu command is a classic shell extension. On Windows 11 it appears in the full menu. If you only see the short menu, choose **Show more options**, or hold Shift while you right-click.

## Install

Download [Folderize 1.2.0](https://github.com/CallMePoupee/Folderize/releases/tag/v1.2.0) and extract `Folderize-1.2.0-windows-x64.zip`.

Run `Installer.bat`. It copies Folderize into `%LOCALAPPDATA%\Folderize` and opens the install window. You can also copy those files there yourself and run:

If the command does not appear, close File Explorer and open it again.

## Use

1. Select one or more files in File Explorer.
2. Right-click one of the selected files. That file is the one that names the folder.
3. Click the Folderize command in the context menu.

## Language

These languages are included:

French, English, Spanish, German, Italian, Portuguese, Brazilian Portuguese, Dutch, Polish, Russian, Ukrainian, Swedish, Danish, Norwegian, Finnish, Czech, Romanian, Hungarian, Turkish, Greek, Japanese, Korean, Simplified Chinese, Traditional Chinese, and Arabic.

## Uninstall

Open Folderize from the Start menu and click **Uninstall**.
