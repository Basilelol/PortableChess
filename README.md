# ♞ Portable Chess

A small chess board for Windows that stays on top while you work. Play against yourself or against Stockfish at the Elo you choose, and review your games from PGN files.

**[⬇ Download the Windows installer](https://github.com/Basilelol/PortableChess/releases/latest/download/PortableChess-Setup.exe)** · [Portable version (.zip)](https://github.com/Basilelol/PortableChess/releases/latest/download/PortableChess-Portable.zip) · [All releases](https://github.com/Basilelol/PortableChess/releases)

> The app's interface is in Italian. The button names below are given as they appear in the app, with a translation.

---

## Installation

### With the installer (recommended)

1. Download **`PortableChess-Setup.exe`** from the latest [release](https://github.com/Basilelol/PortableChess/releases/latest).
2. Run it and follow the setup wizard. By default it installs for your user only and does not ask for administrator rights; you can choose "all users" on the first screen.
3. When it finishes, Portable Chess is in the Start menu (and on the desktop, if you ticked that option).

> **Windows SmartScreen warning.** The executable is not digitally signed yet, so on first launch Windows may show "Windows protected your PC". Click **More info → Run anyway**.

To uninstall: *Settings → Apps → Installed apps → Portable Chess → Uninstall*. Saved games stay in `%LocalAppData%\PortableChess`; delete that folder if you also want to remove your history.

### Portable version (no installation)

1. Download **`PortableChess-Portable.zip`** and extract it anywhere (a USB stick works too).
2. Run `PortableChess.exe`. Keep all the files in the folder together, including the `stockfish` subfolder.

Both versions already include the .NET runtime and the Stockfish engine: nothing else needs to be installed.

**Requirements:** 64-bit Windows 10 or 11.

## How to use it

| What you want to do | How |
| --- | --- |
| Start a game | Pick the mode (**Gioco libero**, free play, or **Contro Stockfish**, against Stockfish) and press **Inizia partita** (start game) |
| Move a piece | Click the piece and then the target square, or drag it |
| Set Stockfish's strength | Use the Elo slider (1320 to 3190) and choose your colour |
| Annotate the board | Right-click a square to highlight it, right-drag to draw an arrow; a left click clears everything |
| Compact mode | Press **Compatta** (compact): only the board and the clocks remain, always on top. **Esc** brings back the full interface |
| Undo / restart | **Annulla mossa** (undo move) and **Nuova partita** (new game) |
| Save | Finished games are saved automatically; **Salva** (save) stores the game in progress |
| Review a game | **Apri PGN** (open PGN) imports a file, **Storico** (history) reopens saved games; step through the moves with the back/forward buttons |
| Theme | **Tema scuro** (dark theme) switches between light and dark |

Useful details:

- Clocks start at 10 minutes per side; promotion is always to a queen.
- The vertical evaluation bar shows Stockfish's assessment from White's point of view.
- Stockfish's Elo is an approximate target (`UCI_LimitStrength`, `UCI_Elo`, `Skill Level`), not a guaranteed rating.
- Data is stored in `%LocalAppData%\PortableChess`: `games.json` (game history), `startup.log` (errors), `review-prompt.json` (when to ask for a review).
- The app makes no network requests. The only external link is the review page, which opens in your browser only if you choose **Lascia una recensione** (leave a review).

## Building from source

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```powershell
git clone https://github.com/Basilelol/PortableChess.git
cd PortableChess
dotnet run
```

Self-contained portable build (does not need .NET on the target PC):

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:SiteUrl=https://your-domain
```

The output is in `bin/Release/net10.0-windows/win-x64/publish/`. `SiteUrl` is the website address used by the review request; if you leave it out, the app opens this GitHub page.

Installer (requires [Inno Setup 6](https://jrsoftware.org/isinfo.php)):

```powershell
iscc installer\PortableChess.iss /DAppVersion=1.0.0
```

The file is written to `dist/PortableChess-Setup.exe`.

## Publishing a new version

The [`.github/workflows/release.yml`](.github/workflows/release.yml) workflow builds everything on GitHub Actions. Just create a tag:

```powershell
git tag v1.0.0
git push origin v1.0.0
```

The workflow creates the release with `PortableChess-Setup.exe` and `PortableChess-Portable.zip`. The file names never change, so the website's "latest" link always points to the newest version. Set the repository variable `SITE_URL` (*Settings → Secrets and variables → Actions → Variables*) to the website address.

## Credits and licences

Portable Chess includes [Stockfish](https://stockfishchess.org/), distributed under the GNU GPL v3: the licence text is in [`stockfish/Copying.txt`](stockfish/Copying.txt) and the source code in [`stockfish/src`](stockfish/src). The app talks to the engine locally over the UCI protocol.
