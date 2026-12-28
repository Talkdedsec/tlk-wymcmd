# Security

Found a way to make wymcmd run something it should not, or change a task the user did not choose? Open a GitHub issue
with the word "security" in the title, or write to talkdedsec@proton.me. Please include the version and what you did.

## What wymcmd v2 can change

Only when you press the button for it:

- a scheduled task: run it without a window, disable it, or put it back as it was
- a startup entry of your own account: turn it off or on
- its own startup entries: "Windows ile başlat" and the recorder ("Kapalıyken de kaydet")

It runs without administrator rights. If a task belongs to the system, Windows asks for approval for that one change.

## What stays on the computer

Recorded windows are kept in the `kayitlar` folder next to the program; the recorder keeps its own under
`%LOCALAPPDATA%\wymcmd2` until the program picks them up. Nothing is sent anywhere. Command lines can contain passwords,
so do not share that folder.

## Versions

v2 gets fixes. **v1 (0.4.4 and older) no longer gets updates**, security fixes included.
