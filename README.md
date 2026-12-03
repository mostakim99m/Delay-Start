# Delay Start

A Windows app that starts your chosen programs a few seconds after you sign in, each with its own delay, so Windows isn't flooded with everything at once.

**Download:** https://github.com/mostakim99m/Delay-Start/releases

## Features

- **Delay per program:** give each entry its own delay (for example Spotify after 30 s, Docker after 90 s). Countdowns are shown live.
- **Any kind of file:** programs (.exe), shortcuts (.lnk), batch files, PowerShell (.ps1) and Python (.py) scripts, documents. Programs that need admin rights get the normal UAC prompt.
- **On/off switch per entry:** switching an entry off also cancels its countdown if it is already running.
- **Run now, edit, delete** from each row; **Run All** for everything at once.
- **Console log** of what was started and when.
- Starts with Windows (in the tray) and runs the enabled entries only then. Opening the app yourself doesn't launch anything.

## How to use

1. Download **DelayStart-Setup-x.y.z.exe** from Releases and run it (no admin rights needed).
   It runs on the .NET Framework 4.8 that is built into Windows 10/11, so there is nothing else to install.
   Windows SmartScreen may warn because the app is not code-signed: **More info › Run anyway**.
2. Click **Add Entry**, pick the program and set the delay in seconds.
3. Open **Settings** and turn on **Start with Windows** and **Run All at Windows Startup**.
4. Remove those programs from Windows' own startup list (Task Manager › Startup apps) so they don't start twice.

**Portable:** unzip **DelayStart-Portable-x.y.z.zip** anywhere, e.g. `E:\`, and run `E:\DelayStart\DelayStart.exe`. The entry list is kept in `%USERPROFILE%\.delayed_startup_manager.json`, so the installed and portable versions share it.

Formerly called *Delayed Startup Manager*. Your entries carry over, and the old startup entry is replaced on first start.

## Building

- **On GitHub:** Actions › **Build Windows** › **Run workflow**. The Setup .exe and portable zip appear under the run's Artifacts and, with *Publish a Release* ticked, as a Release. Pushing a tag like `v2.2.1` does the same.
  The version comes from `<Version>` in `DelayStart/DelayStart.csproj`.
- **On your PC:** install the .NET SDK (`winget install Microsoft.DotNet.SDK.8`) and double-click `build.bat`. It runs the core tests and builds `dist\DelayStart\DelayStart.exe`.

Built with C# / .NET Framework 4.8 (WinForms).

## Privacy

- Everything stays on your PC. No internet, no account.

## বাংলায় সংক্ষেপে

Windows চালু হওয়ার পর আপনার বেছে নেওয়া প্রোগ্রামগুলো প্রত্যেকটা নিজের দেরিতে (যেমন ৩০ সেকেন্ড, ৯০ সেকেন্ড পর) চালু করে, যাতে সব একসাথে চালু হয়ে পিসি ধীর না হয়। **Add Entry** দিয়ে প্রোগ্রাম যোগ করুন, Settings-এ **Start with Windows** চালু করুন। Releases থেকে Setup .exe বা পোর্টেবল zip নামান।

---

Made by **Mostakim Alam**
