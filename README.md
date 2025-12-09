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

## Quick Start Guide

### Step 1: Download Stockfish

1. Go to https://stockfishchess.org/download/
2. Click **Windows** to download
3. Extract the ZIP file
4. Rename the exe to `stockfish.exe`

### Step 2: Clone and Build

```bash
# Clone the repository
git clone https://github.com/IdanMRR/ChessOverlay.git
cd ChessOverlay

# Build the overlay
dotnet publish overlay/ChessOverlay.csproj -c Release -r win-x64 --self-contained
```

### Step 3: Setup Files

1. Copy `stockfish.exe` to: `overlay\bin\Release\net6.0-windows\win-x64\publish\`
2. Your folder should now have both `ChessOverlay.exe` and `stockfish.exe`

### Step 4: Install Browser Extension

**For Chrome / Edge:**
1. Open your browser
2. Go to `chrome://extensions` (Chrome) or `edge://extensions` (Edge)
3. Enable **Developer mode** (toggle in top right)
4. Click **Load unpacked**
5. Select the `extension` folder from the cloned repo

**For Firefox:**
1. Open Firefox
2. Go to `about:debugging`
3. Click **This Firefox**
4. Click **Load Temporary Add-on**
5. Select `manifest-firefox.json` from the `extension` folder

### Step 5: Run

1. **Start the overlay**: Run `ChessOverlay.exe`
2. **Open chess.com** in your browser
3. **Start a game** - the overlay will automatically detect the board and show analysis

## How to Use

1. **Start a game** on chess.com
2. **Arrows** appear showing the best moves (green = best, yellow = 2nd, orange = 3rd)
3. **Eval bar** on the left shows who's winning
4. **Analysis panel** on the right shows move details
5. Press **INSERT** to open settings menu
6. Press **INSERT** again and click **Edit Mode** to drag/resize panels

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

## Requirements

- Windows 10/11
- .NET 6.0 SDK or Runtime
- Chrome, Edge, or Firefox browser

## Troubleshooting

**Arrows not showing?**
- Make sure the browser extension is installed and enabled
- Check that ChessOverlay.exe is running
- Press F1 to toggle arrows on

**No analysis?**
- Make sure `stockfish.exe` is in the same folder as `ChessOverlay.exe`
- Check the overlay.log file for errors

**Extension not working?**
- Refresh the chess.com page after installing the extension
- Make sure you're on chess.com (not lichess or other sites)

## Project Structure

```
ChessOverlay/
├── overlay/           # Main WPF overlay application
├── loader/            # Single-EXE loader (optional)
├── extension/         # Browser extension (required)
│   ├── content.js     # Reads chess.com board
│   ├── manifest.json  # Chrome/Edge
│   └── manifest-firefox.json  # Firefox
└── README.md
```

## License

This project is provided for educational purposes.

## Disclaimer

Use responsibly. This tool is intended for learning and analysis, not for gaining unfair advantages in rated games.
