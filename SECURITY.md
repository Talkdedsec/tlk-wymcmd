# Security

Found a way to make wymcmd run something it should not, or change a task the user did not choose? Open a GitHub issue
with the word "security" in the title, or write to talkdedsec@proton.me. Please include the version and what you did.

## What wymcmd v2 can change

Only when you press the button for it:

- a scheduled task: run it without a window, disable it, or put it back as it was
- a startup entry of your own account: turn it off or on
- its own startup entries: "Start with Windows" and the recorder ("Record while closed too")
- the Windows task history: turn it on
- a running program: end it, in expert mode or with `wymcmd-cli watch --find <text> --end`. The expert mode rule "End it
  when it appears" acts by itself after you confirm it once, only for that opener and that command, only while wymcmd is open, and never on
  a guessed owner. If a system process, an installer or a disk tool runs inside the window, nothing is ended. That list
  goes by file name, so a program that takes such a name is left alone too
- its own files: "Remove wymcmd" deletes its records, settings, recorder and startup entries, and only files it knows by name

It runs without administrator rights. If a task belongs to the system, Windows asks for approval for that one change.
The elevated copy takes only the name of the task and what to do with it, reads and writes no files, and exits.

wymcmd runs from a folder you can write to. A program already running under your account could replace it before you
approve the prompt; to rule that out, keep `wymcmd.exe` in a folder only administrators can write, such as Program Files.
Records then go to `%LOCALAPPDATA%\wymcmd2\ana-kayitlar`.

## What stays on the computer

Recorded windows are kept in the `kayitlar` folder next to the program; the recorder keeps its own under
`%LOCALAPPDATA%\wymcmd2` until the program picks them up. Nothing is sent anywhere. Command lines can contain passwords,
so do not share that folder. `wymcmd-cli` prints the same commands, and PowerShell script text from the Windows log.

## Versions

v2 gets fixes. **v1 (0.4.4 and older) no longer gets updates**, security fixes included.
