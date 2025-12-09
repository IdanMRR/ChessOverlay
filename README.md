# Chess Overlay

A Windows overlay application for chess.com that displays real-time move analysis using Stockfish engine.

## Features

- **Real-time Analysis**: Automatically analyzes positions as you play on chess.com
- **Move Arrows**: Visual arrows showing best moves directly on the board
- **Evaluation Bar**: Shows position evaluation with Win/Draw/Loss percentages
- **Multi-line Analysis**: Displays top 3 candidate moves with evaluations
- **Opening Trainer**: Practice popular chess openings with guided moves
- **Brilliant Move Detection**: Highlights exceptional moves during gameplay
- **Game History**: Stores and replays past games with full analysis
- **Customizable UI**: Drag and resize all panels, configurable hotkeys
- **Click-through Overlay**: Doesn't interfere with gameplay

## Requirements

- Windows 10/11
- .NET 6.0 SDK (for building) or Runtime
- Stockfish chess engine
- Browser extension (Chrome, Edge, or Firefox)

## Installation

### Step 1: Download Stockfish

1. Go to https://stockfishchess.org/download/
2. Download the Windows version
3. Extract `stockfish.exe`

### Step 2: Build & Run

```bash
# Clone the repo
git clone https://github.com/IdanMRR/ChessOverlay.git
cd ChessOverlay

# Build the overlay
dotnet publish overlay/ChessOverlay.csproj -c Release -r win-x64 --self-contained

# Copy stockfish.exe to output folder
copy stockfish.exe overlay\bin\Release\net6.0-windows\win-x64\publish\

# Run
overlay\bin\Release\net6.0-windows\win-x64\publish\ChessOverlay.exe
```

### Step 3: Install Browser Extension

See Browser Extension section below.

## Browser Extension

The extension reads the board position from chess.com and sends it to the overlay.

### Chrome/Edge
1. Open `chrome://extensions` or `edge://extensions`
2. Enable "Developer mode"
3. Click "Load unpacked"
4. Select the `extension` folder

### Firefox
1. Open `about:debugging`
2. Click "This Firefox"
3. Click "Load Temporary Add-on"
4. Select `manifest-firefox.json` from the `extension` folder

## Hotkeys

| Key | Action |
|-----|--------|
| INSERT | Toggle settings menu |
| F1 | Toggle move arrows |
| F2 | Toggle evaluation bar |
| F3 | Toggle analysis panel |
| F4 | Toggle opening trainer |
| HOME | Hide/show all UI |
| PAGE UP | Increase analysis depth |
| PAGE DOWN | Decrease analysis depth |

## Building from Source

```bash
# Build overlay
dotnet build overlay/ChessOverlay.csproj -c Release

# Build loader (bundles overlay + stockfish)
dotnet publish loader/ChessLoader.csproj -c Release -r win-x64 --self-contained
```

## Project Structure

```
ChessOverlay/
├── overlay/           # Main WPF overlay application
│   ├── MainWindow.xaml(.cs)  # UI and core logic
│   └── GameDatabase.cs       # Game history storage
├── loader/            # Single-EXE loader/launcher
├── extension/         # Browser extension
│   ├── content.js     # Chess.com board reader
│   ├── popup.html/js  # Extension popup
│   └── manifest.json  # Chrome/Edge manifest
└── stockfish/         # Stockfish chess engine
```

## How It Works

1. Browser extension monitors chess.com for board changes
2. Extension sends board position (FEN) to local HTTP server (port 5555)
3. Overlay receives position and runs Stockfish analysis
4. Results are displayed as arrows and evaluation on screen

## Configuration

Settings are saved to `config.json` in the application directory:
- Panel positions and sizes
- Display preferences
- Analysis depth
- Hotkey bindings

## License

This project is provided for educational purposes.

## Disclaimer

Use responsibly. This tool is intended for learning and analysis, not for gaining unfair advantages in rated games.
