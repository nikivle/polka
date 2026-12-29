<img align="left" src="images/polka.png" width="54" height="54" alt="">

# Polka · Полка

[Русский](README.ru.md) · [Changelog](CHANGELOG.md) · [MIT](LICENSE) · [@nikivle](https://github.com/nikivle)

[![Windows build and release](https://github.com/nikivle/polka/actions/workflows/windows.yml/badge.svg)](https://github.com/nikivle/polka/actions/workflows/windows.yml) [![Latest version](https://img.shields.io/github/v/release/nikivle/polka)](https://github.com/nikivle/polka/releases/latest)

Polka groups Windows desktop icons by task. Keep work tools together, place games in a separate corner and drag a whole group by its label. Preview the result before moving anything.

**[Download Polka.exe](https://github.com/nikivle/polka/releases/latest/download/Polka.exe)** · [Release files and SHA-256 checksums](https://github.com/nikivle/polka/releases/latest)

Windows 10 and 11 · .NET Framework 4.8 · Russian interface · No installer. The executable is unsigned. Tested on Windows 10 and 11.

<p>
  <img src="images/frames.png" width="46%" alt="Frame editor with a preview of a browser group">
  <img src="images/settings.png" width="50%" alt="Theme and sorting preferences in light mode">
</p>

## Try a layout

1. Open **Рабочий стол** and click **Снимок** to save the current icon positions. Turn off automatic icon arrangement in Windows before moving icons.
2. Select **Умная раскладка** and open **Предпросмотр**. Compare 12 layouts, drag icons between groups and move groups by their labels.
3. Click **Применить** to accept, or **Назад** to discard the preview. Use **История** to restore saved positions.

Smart layouts move icons on the selected displays. Classification uses local rules and remembers manual corrections. Separate folder and auto-sort modes can move personal shortcuts into folders. Automatic sorting starts disabled. Start and taskbar layouts are exported for use with Windows policies.

## Organize the Start menu

Open **Меню «Пуск»** and choose one of ten schemes, including tasks, product suites, publishers, custom rules or dates. Browse the filtered catalog without moving files. Assign your own folders, protect subfolders and review support links separately. Open the plan to exclude individual shortcuts or entire groups before moving them. Use History to undo.

This mode moves .lnk and .url files in the Windows apps list. Shared shortcuts require administrator rights and explicit opt-in. Startup and standard system folders are protected. Check existing pins after moving a shortcut.

## Make the desktop your own

- Change the border, opacity, label and visibility of each group. Lock the frames or hide them all.
- Choose light, dark or Windows appearance and a custom or system accent. Optionally keep separate frame styles for each theme.
- Find missing shortcuts, check duplicates and review past changes. Settings and history stay under `%LOCALAPPDATA%\PolkaDesk`.

## New in 2.0

Review ambiguous groups, compare three layouts, select and align icons, and save named desktops. Optional tray controls, keyboard shortcuts and display-specific placement keep layouts accessible. A local shortcut archive supports undo. Favourites track only launches from that panel.

## Update Polka

Starting with 1.7, open **Настройки → Обновления → Проверить** to check GitHub for a stable release. Select **Скачать** to download it, then **Обновить и перезапустить** to install and restart. For 1.6 and earlier, close the app and replace the executable manually once.

Automatic updates are opt-in. Polka checks at startup and daily while running, then installs the verified download on normal exit. Uncheck the option to cancel. The installation folder must be writable. Checks compare the file size and SHA-256 with GitHub metadata and the checksum file from the same repository. Desktop data and settings stay local.

Before replacement, Polka saves icon positions in History. If the startup check fails, the previous executable is restored. Backups are stored under `%LOCALAPPDATA%\PolkaDesk\Updates`.

## Build and publish

Run `src\build.cmd` on Windows with .NET Framework 4.8 to create `src\Polka.exe`. No external packages are required. Run `src\Run-QA.cmd ci` for the automated checks. The full local suite, `src\Run-QA.cmd`, also reads the current desktop and writes diagnostics under the source folder. Keep these private.

[GitHub Actions](.github/workflows/windows.yml) tests pull requests and publishes successful builds of application changes pushed to `main`. Updating only the project pages does not create a release. A new version uses `vX.Y.Z`. Further builds of the same version use `vX.Y.Z+build.N`. The latest download link stays the same.
