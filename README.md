# Folderspell

**Name a folder. It obeys.**

Make a folder called `small enough for Discord` and drop a huge video in. A small one comes out. Call it `just the audio` and you get an MP3. Nothing to open, no menus, no website.

![Folders whose icons show what they understood](docs/icons.png)

The icon answers you before you drop anything in. **Green** means it understood, and the symbol shows what it will do. **A grey question mark** means it did not, and it does nothing.

- **Your files are only ever read.** Results go into a `done` folder next to them. Nothing is overwritten.
- **Nothing leaves your computer.** There is no network code in it.
- **One file of about 150 KB.** It uses the video, photo, PDF and text tools that Windows already has.

## Names to try

Say it your own way. These are only examples.

| Name | What happens |
|---|---|
| `small enough for Discord`, `under 8 MB`, `make smaller` | Smaller videos, photos, sound files and PDFs |
| `just the audio`, `mp3` | The sound of a video, as an MP3 |
| `no sound`, `mute` | The video without its sound. The picture is copied, not squeezed again |
| `make it a gif`, `loop it` | A GIF that loops (videos up to a minute) |
| `vertical for TikTok`, `9x16` | Cropped to a tall shape |
| `2x`, `1.5x`, `speed it up` | Faster, with voices at their normal pitch |
| `remove location`, `strip metadata` | Photos and videos without the place, camera and dates hidden inside |
| `heic to jpg`, `png`, `black and white` | Photos changed |
| `copy the text` | The words in a photo or PDF, as a text file |
| `all into one pdf`, `merge` | Photos and PDFs joined in name order |
| `no sound and under 8 MB` | Two things at once |

## Get it

Build it yourself with the compiler that is already inside Windows 11. There is nothing to install:

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

Then run `bin\Folderspell.exe`. It makes a `Folderspell` folder in your user folder and opens it. Look for the green folder near the clock to quit or to start it with Windows.

## Good to know

- It only acts on folders directly inside the `Folderspell` folder, never anywhere else on your computer.
- When something cannot be done, a short note in `done` says why.
- `no background` is not ready yet, so it gets a question mark.
- Joining or shrinking a PDF turns its pages into pictures, so their text can no longer be selected.
- Text reading is made for print. Handwriting often fails.
- It cannot see places shown in the picture itself, such as a street sign.
- iPhone photos and some phone videos need the free HEIF and the HEVC add-ons from the Microsoft Store. Many computers already have them.
- Names are understood in English. Tested on Windows 11 only.

## How it understands names

Fixed rules, no AI. [`src/Spells.cs`](src/Spells.cs) holds them, and [`tests/names.tsv`](tests/names.tsv) lists 619 names with what each must do, so a change shows exactly what else it moved. If your folder got a question mark and should not have, adding its name there is the best way to help.

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1 -Test
```

MIT licence.
