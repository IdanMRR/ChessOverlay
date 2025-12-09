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

---

## Step-by-Step Installation Guide

### STEP 1: Download This Project

1. Click the green **Code** button on this page
2. Click **Download ZIP**
3. Open your **Downloads** folder
4. Right-click `ChessOverlay-main.zip`
5. Click **Extract All**
6. Click **Extract**
7. You now have a folder called `ChessOverlay-main`

---

### STEP 2: Download Stockfish (Chess Engine)

1. Open your browser
2. Go to: **https://stockfishchess.org/download/**
3. Click the **Windows** button
4. A ZIP file will download
5. Open your **Downloads** folder
6. Right-click `stockfish-windows-x86-64-avx2.zip`
7. Click **Extract All**
8. Click **Extract**
9. Open the extracted folder
10. Find the file `stockfish-windows-x86-64-avx2.exe`
11. Right-click it and click **Rename**
12. Change the name to `stockfish.exe`
13. Press **Enter** to save

---

### STEP 3: Download .NET 6.0 (Required to Build)

1. Open your browser
2. Go to: **https://dotnet.microsoft.com/download/dotnet/6.0**
3. Find **SDK 6.0.xxx** (latest version)
4. Click **Windows x64** to download
5. Open the downloaded file
6. Click **Install**
7. Click **Yes** if asked for permission
8. Wait for installation to complete
9. Click **Close**

---

### STEP 4: Build the Overlay

1. Press **Windows Key + R** on your keyboard
2. Type `cmd` and press **Enter**
3. A black window (Command Prompt) opens
4. Type this command and press **Enter**:
```
cd Downloads\ChessOverlay-main
```
5. Type this command and press **Enter**:
```
dotnet publish overlay/ChessOverlay.csproj -c Release -r win-x64 --self-contained
```
6. Wait for it to finish (takes 1-2 minutes)
7. You will see "Build succeeded" when done

---

### STEP 5: Copy Stockfish to the Overlay Folder

1. Open **File Explorer** (Windows Key + E)
2. Go to your **Downloads** folder
3. Find `stockfish.exe` (the file you renamed in Step 2)
4. Right-click it and click **Copy**
5. Now navigate to this folder:
```
Downloads\ChessOverlay-main\overlay\bin\Release\net6.0-windows\win-x64\publish
```
6. Right-click in the empty space
7. Click **Paste**
8. You should now see `ChessOverlay.exe` AND `stockfish.exe` in the same folder

---

### STEP 6: Install the Browser Extension

#### For Google Chrome:

1. Open **Google Chrome**
2. Click the **three dots** in the top right corner (menu)
3. Click **Extensions**
4. Click **Manage Extensions**
5. Find the toggle that says **Developer mode** (top right corner)
6. Click it to turn it **ON** (toggle turns blue)
7. Click **Load unpacked** button (appears after enabling developer mode)
8. A folder selection window opens
9. Navigate to: `Downloads\ChessOverlay-main\extension`
10. Click the **extension** folder to select it
11. Click **Select Folder**
12. You should see "Chess Helper" appear in your extensions list
13. Make sure it's **enabled** (toggle is blue)

#### For Microsoft Edge:

1. Open **Microsoft Edge**
2. Click the **three dots** in the top right corner (menu)
3. Click **Extensions**
4. Click **Manage Extensions**
5. Find the toggle that says **Developer mode** (left side)
6. Click it to turn it **ON**
7. Click **Load unpacked** button
8. Navigate to: `Downloads\ChessOverlay-main\extension`
9. Click the **extension** folder to select it
10. Click **Select Folder**
11. You should see "Chess Helper" appear in your extensions list

#### For Firefox:

1. Open **Firefox**
2. Type `about:debugging` in the address bar
3. Press **Enter**
4. Click **This Firefox** on the left side
5. Click **Load Temporary Add-on**
6. Navigate to: `Downloads\ChessOverlay-main\extension`
7. Click on `manifest-firefox.json`
8. Click **Open**
9. You should see "Chess Helper" appear

---

### STEP 7: Run the Overlay

1. Open **File Explorer** (Windows Key + E)
2. Navigate to:
```
Downloads\ChessOverlay-main\overlay\bin\Release\net6.0-windows\win-x64\publish
```
3. Double-click `ChessOverlay.exe`
4. If Windows asks "Windows protected your PC", click **More info**, then **Run anyway**
5. The overlay is now running (you won't see much until you open chess.com)

---

### STEP 8: Play Chess!

1. Open your browser (with the extension installed)
2. Go to **https://www.chess.com**
3. Log in to your account
4. Start a game (Play > Quick Match or Play > Play Online)
5. The overlay will automatically show:
   - **Green arrow** = Best move
   - **Yellow arrow** = Second best move
   - **Orange arrow** = Third best move
   - **Eval bar** on the left = Who's winning

---

## How to Use

| What You See | What It Means |
|-------------|---------------|
| Green Arrow | This is the BEST move |
| Yellow Arrow | This is the 2nd best move |
| Orange Arrow | This is the 3rd best move |
| White Eval Bar | White is winning |
| Black Eval Bar | Black is winning |
| +1.5 | White is ahead by 1.5 pawns |
| -2.0 | Black is ahead by 2.0 pawns |

---

## Keyboard Shortcuts

| Press This Key | What Happens |
|----------------|--------------|
| INSERT | Opens/closes the settings menu |
| F1 | Show/hide the arrows |
| F2 | Show/hide the eval bar |
| F3 | Show/hide the analysis panel |
| F4 | Show/hide opening trainer |
| HOME | Hide EVERYTHING |
| PAGE UP | Make analysis deeper (slower but better) |
| PAGE DOWN | Make analysis faster (less accurate) |

---

## Troubleshooting

### "I don't see any arrows!"
1. Make sure ChessOverlay.exe is running
2. Make sure the browser extension is installed
3. Press **F1** to turn arrows ON
4. Refresh the chess.com page

### "It says stockfish not found!"
1. Make sure `stockfish.exe` is in the same folder as `ChessOverlay.exe`
2. The folder should be: `overlay\bin\Release\net6.0-windows\win-x64\publish\`

### "The extension doesn't work!"
1. Make sure Developer Mode is ON in your browser
2. Refresh the chess.com page after installing
3. Make sure the extension is enabled (toggle is ON)

### "Nothing happens when I start a game!"
1. The overlay only works on chess.com
2. Make sure you're on www.chess.com
3. Try refreshing the page

---

## License

This project is provided for educational purposes.

## Disclaimer

Use responsibly. This tool is intended for learning and analysis, not for gaining unfair advantages in rated games.
