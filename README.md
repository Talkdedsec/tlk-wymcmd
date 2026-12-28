<p align="center"><img src="docs/img/banner.png" alt="wymcmd: who opened that black window?" width="920"></p>

# wymcmd

**Why did my CMD open?** wymcmd catches the console window (cmd, PowerShell) that flashes up and vanishes, then tells you what ran, who opened it and how to stop it.

[Türkçe](README.tr.md) · [Site](https://talkdedsec.github.io/tlk-wymcmd/en/) · [Download](https://github.com/Talkdedsec/tlk-wymcmd/releases/latest)

| Version | Status |
|---|---|
| **v2** | Current. Written from scratch; development happens here. English and Turkish. |
| **v1** (0.4.4 and older) | **No longer gets updates.** The [code](https://github.com/Talkdedsec/tlk-wymcmd/tree/v1) and the [last release](https://github.com/Talkdedsec/tlk-wymcmd/releases/tag/v0.4.4) stay available, in English and Turkish. |

![The wymcmd window, with sample records](docs/img/ekran-en.png)

## What it does

- **Who opened it:** a program, a scheduled task, a Windows service or a startup entry
- **What happened:** the full command, how long it stayed, whether it failed, how often it comes back
- **How to stop it:** run the task without a window or disable it, turn off the startup entry, or run the command again with the window kept open
- **Did it work:** it watches after the fix and tells you if the window returns
- **Recorder:** optional, keeps recording while the program is closed and starts with Windows
- **Names a task only when it is sure:** it uses the process number Windows gives. If it can only guess, it says so and offers no button that changes the task
- **Hidden commands:** decodes PowerShell commands written with `-EncodedCommand`

## Use

1. Download `wymcmd.exe` from the [latest release](https://github.com/Talkdedsec/tlk-wymcmd/releases/latest), put it in a folder it can stay in and run it. No installation, no administrator rights.
2. Open the gear at the top right and turn on **Record while closed too**.
3. When a console window appears, press **How to fix it** in the notification.

The program is not code-signed, so Windows may warn you the first time. It follows the language of Windows; you can switch it in the settings.

### Export

Settings > **Export records**, or without opening the window:

```powershell
.\wymcmd.exe --export records.csv
```

`.csv` and `.json` work. Exit code 0 means the file was written, 1 means it was not.

### Tasks that ran while nothing was watching

Settings > **Tasks that ran while closed** reads the last 7 days of the Windows task history. That history is off on most computers; wymcmd offers to turn it on, which needs administrator approval once.

## Coming from v1

v2 is a separate program for the same job. It does not install over v1 and does not take over its records. To remove v1, use its own command: `wymcmd uninstall --purge`.

Not in v2: the full command line, history from the Security log and Sysmon, the black box, rules that end programs, and a native ARM64 build. If you need those, v1 keeps working, without updates.

## Build

It uses the C# compiler that ships with Windows; nothing else to install:

```powershell
powershell -ExecutionPolicy Bypass -File .\derle.ps1
```

Run the tests with `.\test.ps1`. `.\test.ps1 -Gercek` also opens real console windows and creates two temporary scheduled tasks, then deletes them.

## Privacy

Records stay on your computer and are not sent anywhere. "Search the web" opens your browser with only the name of the program or task. Command lines can contain passwords, so do not share the `kayitlar` folder.

## Limits

- It only catches windows that open while the program or the recorder is running.
- A window that closes within a few milliseconds is recorded, but its opener may stay unknown.
- It does not count new tabs in a Terminal that is already open.
- Tested on 64-bit Windows 11. Not tested on Windows 10, or with windows opened by services and elevated programs.
- It is not an antivirus; the suspicious command mark is only a hint.

## License

Source-available, not open source: free to use; no modification, redistribution or resale. See [LICENSE](LICENSE).

---

[Talkdedsec](https://talkdedsec.com) · [github.com/Talkdedsec](https://github.com/Talkdedsec)
