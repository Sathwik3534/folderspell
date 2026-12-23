# Folderspell: design

**What:** Name a folder what you want, drop files in, and it happens. "small enough for Discord" shrinks a video, "just the audio" gives an MP3.
**Who for:** anyone with a Windows PC, no computer knowledge needed. **Why:** everyday file chores should not need an app, a website or a menu.

## What the user meets
- One small program. The first run makes a folder called `Folderspell` in their user folder, with a few ready-made folders inside, and opens it.
- Name a folder inside it. Its icon changes straight away: a green folder with a symbol means "understood", a grey one with "?" means "I'll do nothing". Hovering says it in words.
- Drop files in. Results appear in a `done` folder inside. If a job fails, a short text file there says why in plain words.
- A tray icon: open the folder, names to try, start with Windows (off unless chosen), quit. No other window.

## Rules that matter
1. Originals are only ever read. Nothing is moved, overwritten or deleted, including earlier results.
2. It acts only on folders directly inside the one `Folderspell` folder. Ordinary folders fooled the name rules 15 times out of 80, so this is what keeps the rest of the PC safe.
3. Fixed rules, no AI guessing. Unsure means "?" and nothing happens.
4. Nothing is uploaded and nothing is downloaded. No network code at all.
5. A privacy job that cannot be confirmed must fail loudly, never quietly hand back a file that still holds the location.

## Commands
shrink (with a size such as "under 10 MB" if named), audio, mute, gif, vertical, speed, jpg, png, black and white, remove location, text from photo, to PDF, everything into one PDF, and no background or white background. That last one uses U2-Net small (4.6 MB, Apache 2.0), packed inside the program and run by Windows' own machine learning engine; it refuses photos with no clear subject.

## Approaches
- **Windows' own media, photo, text and PDF features, in C#, built with the compiler already in Windows (picked).** Tiny file, no install, anyone can rebuild it in seconds. Limits: only formats Windows can open, and joined PDFs become pictures of pages.
- FFmpeg inside: opens nearly everything, but about 100 MB to download and ship.
- Electron or Python: quicker to write, large, and slow to start for something that should be invisible.

## Not in this version
Mac and Linux, custom commands, folders dropped inside a command folder, settings screen, speech to text, updates.
