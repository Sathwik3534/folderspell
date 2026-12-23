# Folderspell

**Name a folder. It obeys.**

Make a folder called `small enough for Discord` and drop a huge video in. A small one comes out. Call it `just the audio` and you get an MP3. Nothing to open, no menus, no website.

![Folders whose icons show what they understood](docs/icons.png)

The icon answers you before you drop anything in. **Green** means it understood, and the symbol shows what it will do. **A grey question mark** means it did not, and it does nothing.

- **Your files are only ever read.** Results go into a `done` folder next to them. Nothing is overwritten.
- **Nothing leaves your computer.** There is no network code in it.
- **One file, under 5 MB.** It uses the video, photo, PDF and text tools that Windows already has.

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
| `no background`, `cut out`, `white background` | The main thing in a photo, see-through or on white |
| `remove location`, `strip metadata` | Photos and videos without the place, camera and dates hidden inside |
| `heic to jpg`, `png`, `black and white` | Photos changed |
| `copy the text` | The words in a photo or PDF, as a text file |
| `all into one pdf`, `merge` | Photos and PDFs joined in name order |
| `no sound and under 8 MB` | Two things at once |

## Get it

1. **[Download Folderspell.zip](https://github.com/Sathwik3534/folderspell/releases/latest/download/Folderspell.zip)** and unpack it.
2. Run `Folderspell.exe`. It makes a `Folderspell` folder in your user folder and opens it.
3. Drop a file into one of the green folders and look in `done`.

There is nothing to install. Look for the green folder near the clock to quit, or to start it with Windows.

Windows may warn you the first time, because the program is new and not signed. If you would rather not trust a download, build the same program yourself in a few seconds with the compiler that is already inside Windows:

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

## Good to know

- It only acts on folders directly inside the `Folderspell` folder, never anywhere else on your computer.
- When something cannot be done, a short note in `done` says why.
- Cutting out works best with one clear subject. When it is not sure what that is, it says so instead of guessing. Soft shadows and fine hair can be rough.
- Joining or shrinking a PDF turns its pages into pictures, so their text can no longer be selected.
- Text reading is made for print. Handwriting often fails.
- It cannot see places shown in the picture itself, such as a street sign.
- iPhone photos and some phone videos need the free HEIF and the HEVC add-ons from the Microsoft Store. Many computers already have them.
- Names are understood in English. Tested on Windows 11 only.

## How it understands names

Fixed rules, no AI guessing. [`src/Spells.cs`](src/Spells.cs) holds them, and [`tests/names.tsv`](tests/names.tsv) lists 619 names with what each must do, so a change shows exactly what else it moved. If your folder got a question mark and should not have, [tell me the name](https://github.com/Sathwik3534/folderspell/issues/new?title=This+name+got+a+question+mark) and what you wanted it to do. That is the best way to help.

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1 -Test
```

## Licence and thanks

MIT. Finding the main thing in a photo is done by the small version of [U²-Net](https://github.com/xuebinqin/U-2-Net) by Xuebin Qin and others ([Apache 2.0](licenses/u2netp-Apache-2.0.txt)), in the form published by [rembg](https://github.com/danielgatis/rembg). It is packed inside the program and runs on your computer.
