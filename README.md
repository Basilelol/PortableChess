# Portable Chess

A small native Windows chess app for local play. Both sides are played by clicking the pieces in turn.

## Run

Requires the .NET 10 SDK on the development machine.

```powershell
dotnet run
```

## Publish a portable Windows build

This creates a self-contained x64 folder that does not require the .NET runtime on the target PC. Keep the entire publish folder together when moving the app:

```powershell
dotnet publish -c Release -r win-x64 --self-contained true
```

The output is under `bin/Release/net10.0-windows/win-x64/publish/`.

## Current scope

- Local two-player play with legal moves, check and game-ending rules.
- Play against the bundled Stockfish 19 engine, starting at its weakest supported settings: UCI Elo 1320 and Skill Level 0. The UCI Elo target is continuously adjustable from 1320 to 3190.
- Live vertical evaluation bar from Stockfish, displayed from White's perspective.
- Compact window preset (about 250 x 300 WPF units) with only the board, both clocks, and a visible restore button; press `Esc` to return to the full interface.
- Move pieces by clicking or dragging. Right-click a square to mark it red, or right-drag between squares to draw/toggle a green arrow (knight arrows show an L-shaped route). Any left-click on the board clears all annotations at once.
- Import PGN files and replay them one move at a time. Imported games are added to the saved-game history.
- Completed games are saved automatically; use `Salva` for an in-progress game. The history is stored in `%LocalAppData%/PortableChess/games.json`.
- Windows system sounds distinguish ordinary moves, captures, check, and checkmate.
- Ten-minute clocks, move history, undo and restart.
- Promotion defaults to a queen.
- Engine difficulty is an approximate target supplied by Stockfish's `UCI_LimitStrength`, `UCI_Elo` and `Skill Level` options. It is not a guaranteed playing rating.
- The match model retains the current FEN and UCI coordinate moves. These will support future post-game review; analysis is not implemented yet.

The Stockfish executable and its `Copying.txt` license are copied beside the app in build and publish output. The app communicates with the engine locally over UCI and makes no network requests.

Startup and unhandled UI errors are logged to `%LocalAppData%/PortableChess/startup.log`.