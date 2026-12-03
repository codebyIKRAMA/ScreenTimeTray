# Screen Time Tray

A small Windows taskbar app that shows which apps you spend the most time in. It sits under the **^** arrow.

![Today, this week and last week, shown with sample data](assets/screenshot.png)

## What it shows

- Your top 5 apps for **today** (from 12:00 AM) and **this week** (from Sunday), with totals.
- A total for each day of this week and the previous week. Click a day to see its apps.
- Top sites inside **Chrome** and **Edge**. Click the browser's row to open them.
- A quick summary when you hover over the icon.

## Install

1. Download `ScreenTimeSetup.exe` from the [latest release](../../releases/latest).
2. Run it and choose **Yes**.
3. Find the icon in the taskbar under **^**. Drag it onto the taskbar if you want it always visible.

Windows will probably show **"Windows protected your PC"**, because the app is not code-signed. If you trust it, choose **More info → Run anyway**. You can also build it yourself from this source (below).

No administrator rights are needed. To remove it, use **Settings → Apps → Installed apps → Screen Time**. You are asked whether to delete your history too.

Built and tested on 64-bit Windows 11. Windows 10 has not been tested.

## Privacy

- Everything stays on your PC. The app makes no network connections.
- It stores only the date, app name, site name (such as `youtube.com`) and seconds, in `%LOCALAPPDATA%\ScreenTimeTray`. Never full addresses or page titles. History is kept for 60 days.
- Incognito, InPrivate and Guest windows count toward the browser's total, but no site is recorded.
- Per-site times work only when Chrome or Edge is set to **English**. In other languages the app cannot reliably recognise private windows, so it records no sites at all.

## How time is counted

- Only the app in front counts.
- Counting pauses when the PC is locked or asleep, or after 5 minutes without mouse or keyboard input, unless sound is playing.
- Music playing while you are away therefore still counts.
- In a full-screen browser, time counts toward the last site seen.

Right-click the icon for **Open**, **Start with Windows** and **Quit**.

## Build from source

Nothing to install: the build uses the C# compiler that comes with Windows.

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1 -Test
```

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

The first runs the tests. The second creates `bin\ScreenTimeTray.exe` and `bin\ScreenTimeSetup.exe`.

## Licence

[MIT](LICENSE)
