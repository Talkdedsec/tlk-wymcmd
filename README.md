<p align="center"><img src="docs/img/banner.png" alt="wymcmd: who opened that black window?" width="920"></p>

# wymcmd

**Why did my CMD open?** wymcmd catches the console window (cmd, PowerShell) that flashes up and vanishes, then tells you what ran, who opened it and how to stop it.

[Türkçe](README.tr.md) · [Site](https://talkdedsec.github.io/tlk-wymcmd/en/) · [Download v2](https://github.com/Talkdedsec/tlk-wymcmd/releases/latest) · [Download v1](https://github.com/Talkdedsec/tlk-wymcmd/releases/tag/v0.4.4)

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

### For technical users

**Expert mode** (in the settings, off by default) adds process numbers, exit codes, the SHA-256 of the file, the full parent chain and **Copy JSON**. It can also end a program now, or every time the same opener runs the same command. That rule asks first, applies only while wymcmd is open, and never fires on a guess. Windows system processes, installers and disk tools are never ended.

**`wymcmd-cli.exe`** is the separate command-line edition. It works on its own and reads the same records:

```powershell
.\wymcmd-cli.exe watch
.\wymcmd-cli.exe why
.\wymcmd-cli.exe history --days 3 --find backup
.\wymcmd-cli.exe openers --json
```

```text
Scheduled task: \File Backup
  id               f1ed36
  Opened           2026-12-28 19:48:00, 0.6 s
  What ran         C:\Windows\system32\cmd.exe /c "C:\Tools\backup.bat"
  Ended with       1 (0x1), general error (code 1)
  How it is known  From the process number Windows gave it, certain
```

| Command | What it does |
|---|---|
| `watch` | shows windows as they open; `--find`, `--count`, `--for`, and `--end` to end the match |
| `why [id]` | everything known about one window |
| `list`, `openers`, `export` | the records, grouped or one by one |
| `history` | programs started while nothing was watching, from the Windows logs: task history, Security (4688), Sysmon, PowerShell script blocks |
| `sources` | which of those logs can be read, and the command that turns one on |
| `tasks`, `task hide\|restore\|off\|on` | tasks that can open a window, and changing them |
| `tree <pid>`, `check` | the process tree, and the settings that affect Command Prompt |

Every command except `help` and `version` takes `--json`. Exit codes: 0 done, 1 error, 2 needs administrator, 3 log is off, 4 not found.

### Tasks that ran while nothing was watching

Settings > **Tasks that ran while closed** reads the last 7 days of the Windows task history. That history is off on most computers; wymcmd offers to turn it on, which needs administrator approval once.

## Remove it

Settings > **Remove wymcmd**, or without opening the window:

```powershell
.\wymcmd.exe --uninstall
```

This stops the recorder and deletes its files, the startup entries, all records and all settings. Then delete `wymcmd.exe` yourself. Tasks you made windowless keep working that way; put them back first if you want to.

## Coming from v1

v2 is a separate program for the same job. It does not install over v1 and does not take over its records. To remove v1, use its own command: `wymcmd uninstall --purge`.

Not in v2: the black box, the watchdog service, rules with patterns, risk scores and a native ARM64 build. If you need those, v1 keeps working, without updates.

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
- It keeps up to 5,000 records. When that is full, the oldest records of the most frequent openers go first; every opener keeps its latest 20.
- When Windows does not tell whose window it is, the owner is a guess and is marked as one.
- Tested on 64-bit Windows 11. Not tested on Windows 10, or with windows opened by services and elevated programs.
- Ending a program is usually immediate, but in Windows Terminal it can take a few seconds, until wymcmd knows whose window it is. A guess is never ended.
- Reading the Security log and Sysmon was tested with sample events only, not on a computer where they are on. `history` lists programs that were started, not windows that were seen. On a very large log it reads the newest part and says so.
- It is not an antivirus; the suspicious command mark is only a hint.

## License

Source-available, not open source: free to use; no modification, redistribution or resale. See [LICENSE](LICENSE).

---

[Talkdedsec](https://talkdedsec.com) · [github.com/Talkdedsec](https://github.com/Talkdedsec)
