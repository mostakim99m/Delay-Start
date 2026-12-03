# Delay Start

Starts selected programs after you sign in to Windows, each after its own delay, so startup stays fast.

<p align="center"><img src="docs/screenshot.png" alt="Delay Start" width="700"></p>

## Features

- Per-program delay with a live countdown.
- Supports programs, shortcuts, batch, PowerShell and Python scripts.
- On/off switch per entry; Run now, edit and delete from each row.
- Runs only at Windows startup — opening the app does not launch anything.

## Download

Get the latest version from **[Releases](https://github.com/mostakim99m/Delay-Start/releases/latest)**:

| File | Description |
|---|---|
| `DelayStart-Setup-x.y.z.exe` | Installer — per-user, no admin rights needed |
| `DelayStart-Portable-x.y.z.zip` | Portable — unzip anywhere and run `DelayStart.exe` |

Requires Windows 10 or 11 (uses the built-in .NET Framework 4.8). Settings are stored in `%USERPROFILE%\.delayed_startup_manager.json`.

> Windows SmartScreen may warn on first run because the app is not code-signed: choose **More info › Run anyway**.

## Getting started

1. Click **Add Entry**, choose a program and set its delay.
2. In **Settings**, enable **Start with Windows**.
3. Remove the same programs from Task Manager's startup list so they do not start twice.

## Building

Run **Actions › Build Windows › Run workflow** to build the installer and portable zip and publish a release (version from `DelayStart/DelayStart.csproj`). To build locally, install the .NET SDK and run `build.bat`.

You can also upload a `.zip` of the updated source to the repo root (**Add file › Upload files**): it is unpacked into the repo, built and released automatically. Bump the version first.

---

Developed by **Mostakim Alam**
