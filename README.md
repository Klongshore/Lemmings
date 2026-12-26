# Lemmings
Copy of Lemmings game. Named Sproutlings 

## Sproutling Trek

An original walker-rescue puzzle game for Windows. You hand out jobs to a line of little plant creatures, the Sproutlings, to get them safely to their door. It plays in the spirit of the classic, with its own name, art, levels, music and sound.

![Trek 13, One at a Time](docs/one-at-a-time.png)

- 13 treks, each opening the next.
- Seven limited jobs: Glide, Cling, Halt, Plank, Burrow, Tunnel and Slope.
- Two free ones: **Wake** sends a halting Sproutling on its way again, and **Puff** makes a stuck one burst into seeds.
- **Finish** ends a trek early and tells you first whether enough are home.
- **Edit levels** lets you add, change, copy and remove levels with the mouse, the built-in treks included. The originals can always come back.

All controls are in [README.txt](README.txt), which also ships with the game.

![A Sproutling going to seed](docs/puff-burst.png)

![The level editor](docs/level-editor.png)

Your own levels are text files in `%LOCALAPPDATA%\SproutlingTrek\levels`, one per level. A damaged file is left out and named, and the game starts as usual.

## Build and test

You need the .NET 8 SDK (or a newer one that can build .NET 8 projects).

```
dotnet test tests/SproutlingTrek.Core.Tests
dotnet publish src/SproutlingTrek -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o out/win-x64
```

The second command makes `out/win-x64/SproutlingTrek.exe`, which needs nothing installed.

## What is where

- `src/SproutlingTrek.Core`: the whole game (rules, treks, drawing, sound), with no Windows code in it.
- `src/SproutlingTrek`: the Windows window, input and sound output.
- `tests/SproutlingTrek.Core.Tests`: MSTest and Moq tests. They play every trek to show it can be won, and check that treks 11 to 13 can't be won without waking a halter.
- `LevelText.cs` in Core describes the level file format, and `LevelStore.cs` reads and writes the files.
- `tools/Snapshot`: draws the game's screens to PNG files, to look at them without Windows.
