# Nobunaga's Ambition: Reppuden with Power Up Kit – unofficial English patch (Steam)

A free fan translation of the PC version ([Steam app 628110](https://store.steampowered.com/app/628110/)), which is only sold in Japanese.
**You need the original game.** This download contains only the differences; the English files are made from your own copy.

> **This is an AI translation.** The text was translated with an AI model (Claude), staying close to the Japanese.
> No fluent Japanese speaker has proofread it. Expect some mistakes, and please report them.

## What is in English
- Menus, buttons, labels and menu graphics
- Dialogue, historical events, battles, goals and scenario texts
- Officer, clan, castle and place names, court titles, treasures and biographies
- The Power Up Kit's extras: Short Play Mode, New Daimyo Play Mode and the editors
- The launcher and the PDF manual, with English screenshots

## Install
1. Close the game and its launcher.
2. Download `Reppuden-English-Patch.exe` from the [Releases page](../../releases/latest) and start it. It looks for the Steam game by itself; otherwise choose the folder with `Nobunaga8WPK.exe`.
3. Click **Install English**.

Windows may warn about an unknown publisher, because the program is not signed. The full source is in `src`, and `src/build.cmd` builds the same program with the compiler that comes with Windows.

To update from an older version of this patch, let Steam verify the game files first, then install the new one.

If you use another patch or mod, let Steam verify the game files first. The patch needs the original files and stops, without changing anything, if it finds others.

## Back to Japanese
1. Steam > right-click the game > Properties > Installed Files > *Verify integrity of game files*. No backup is made.
2. Delete `KoeidevO.dll` and `WINSPOOL.DRV` in the game's folder. Steam does not remove them, and `WINSPOOL.DRV` keeps the launcher in English. Do not delete them while the patch is installed. `Koeidev.dll` (without the O at the end) belongs to the game.

If Steam updates or verifies the game, install the patch again.

## Known issues
- A few labels are shortened where there is no room (Leader., Sup. Comm., No Form. ...).
- Long names are drawn with narrower letters. The input fields of the editors show the short form the game stores.
- The logos, the clan crests, the movies and the old Windows help files are still Japanese.
- Start a new campaign. Saves made in Japanese keep their Japanese names, which can look garbled on an English Windows.
- Also in the Japanese game: with two or more human players, it can crash after the chronology of the conquest ending if another player's clan still exists.

Please report problems with a screenshot under [Issues](../../issues).

## Legal
Unofficial, not connected with or approved by KOEI TECMO GAMES. All rights to the game belong to them. The patch is free; please do not sell it, and do not upload patched game files. It does not remove any copy protection of the game and does not work without it.
