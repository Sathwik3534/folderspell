# Folderspell Implementation Plan

> **For agentic workers:** built natively in one session. Steps use checkbox syntax.

**Goal:** A Windows tray program where a folder's name is the command.
**Architecture:** `Spells` turns a name into commands (pure text, no files). `Work` performs one command on one file using Windows' own APIs. `Keeper` compares the disk with what is done and queues work; `Faces` draws and sets the icons; `Program` is the tray.
**Tech Stack:** C# 5, .NET Framework 4.8, WinRT, `csc.exe` from Windows. No packages.
**Spec:** docs/superpowers/specs/2026-12-23-folderspell-design.md

## Global Constraints
- Originals are opened for reading only. No output ever overwrites a file.
- No network code. No packages. Builds with `build.ps1` on a clean Windows 11.
- The name rules are a straight port of the tested version; `tests/names.tsv` pins every result.

## Review Focus
1. A phone video filmed upright (rotation flag) must not come out sideways or squashed.
2. A file still being copied in must not be read half-finished.
3. A photo with a location must have none afterwards, including inside embedded previews.
4. A second file with the same name must not replace the first result.
5. A video with no sound track, or too long for the size asked, must give a plain explanation, not an empty file.

## Tasks
- [x] 1. `src/Spells.cs`: `List<Spell> Spells.Read(string name)`; `Spell { Does, Mb, By, Label, Says }`. Test: every line of `tests/names.tsv`.
- [x] 2. `src/Work.cs`: `Task<string> Work.Run(string input, List<Spell> spells, string workDir)` returns the finished temp file; throws `Sorry` with words for the user. `Task Work.Join(List<string> files, string output)`. Test: each command on generated files, plus Review Focus 1, 3, 5.
- [x] 3. `src/Faces.cs`, `src/Keeper.cs`, `src/Program.cs`: icons, watching, queue, tray. Test: a real folder end to end, plus Review Focus 2 and 4.
- [x] 4. `README.md`, `LICENSE`.
