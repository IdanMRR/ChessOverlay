// Chess.com Board Reader
// Reads the board position from chess.com's DOM and sends to local overlay app

// Browser API compatibility (Chrome vs Firefox)
const browserAPI = (typeof browser !== 'undefined') ? browser : chrome;

const SERVER_URL = 'http://localhost:5555';
let lastFen = '';
let lastGameOver = false;  // Track game over state changes
let isEnabled = true;
const STARTING_FEN_BOARD = 'rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR';

// Piece class mapping (chess.com uses these)
const PIECE_MAP = {
    'wp': 'P', 'wr': 'R', 'wn': 'N', 'wb': 'B', 'wq': 'Q', 'wk': 'K',
    'bp': 'p', 'br': 'r', 'bn': 'n', 'bb': 'b', 'bq': 'q', 'bk': 'k'
};

function getBoardElement() {
    // Chess.com board selectors - try multiple options
    // The main board is wc-chess-board custom element
    const wcBoard = document.querySelector('wc-chess-board');
    if (wcBoard) return wcBoard;

    // Fallback selectors
    const selectors = [
        '#board-layout-chessboard',
        '.board-layout-chessboard',
        '[id*="board-play"]',
        '[id*="board-single"]',
        'chess-board',
        '.board'
    ];

    for (const sel of selectors) {
        const el = document.querySelector(sel);
        if (el) return el;
    }

    return null;
}

function getBoardRect() {
    const board = getBoardElement();
    if (!board) return null;
    return board.getBoundingClientRect();
}

function isFlipped() {
    const board = getBoardElement();
    if (!board) return false;

    // Method 1: Check board classes and attributes
    if (board.classList.contains('flipped')) return true;
    if (board.getAttribute('data-flipped') === 'true') return true;

    // Method 2: Check parent elements
    const parent = board.closest('.board-layout-chessboard, .board-layout-main');
    if (parent && parent.classList.contains('flipped')) return true;

    // Method 3: Check wc-chess-board's flipped attribute (newer chess.com)
    const wcBoard = document.querySelector('wc-chess-board');
    if (wcBoard) {
        if (wcBoard.hasAttribute('flipped')) return true;
        // Check computed style or class
        if (wcBoard.className && wcBoard.className.includes('flipped')) return true;
    }

    // Method 4: Check which color king is on rank 1 (square-X1)
    // If black king is on rank 1, board is flipped (we're playing black)
    const pieces = findPieces();
    let whiteKingOnRank1 = false;
    let blackKingOnRank1 = false;

    for (const piece of pieces) {
        const classList = piece.className.split(' ');
        const isWhiteKing = classList.includes('wk');
        const isBlackKing = classList.includes('bk');

        for (const cls of classList) {
            const match = cls.match(/square-(\d)(\d)/);
            if (match) {
                const rank = parseInt(match[2]);
                if (rank === 1) {
                    if (isWhiteKing) whiteKingOnRank1 = true;
                    if (isBlackKing) blackKingOnRank1 = true;
                }
            }
        }
    }

    // If black king is on rank 1, the board is flipped (playing as black)
    if (blackKingOnRank1 && !whiteKingOnRank1) return true;

    // Method 5: Check coordinate labels
    const coords = document.querySelector('.coordinates-right, .coordinate-light');
    if (coords && coords.textContent === 'h') return true;

    return false;
}

function findPieces() {
    // Find pieces ONLY inside wc-chess-board and with square-XY class (actual board pieces)
    let pieces = [];

    // Method 1: Look inside wc-chess-board for pieces with square positions
    const wcBoard = document.querySelector('wc-chess-board');
    if (wcBoard) {
        // Get all .piece elements inside the board that have a square-XY class
        const allPieces = wcBoard.querySelectorAll('.piece');
        pieces = Array.from(allPieces).filter(p => {
            // Must have a square-XY class to be on the board
            return /square-\d\d/.test(p.className);
        });

        if (pieces.length >= 2) {
            console.log('[Chess Helper] Found board pieces:', pieces.length);
            return pieces;
        }
    }

    // Method 2: Try shadow DOM
    if (wcBoard && wcBoard.shadowRoot) {
        const allPieces = wcBoard.shadowRoot.querySelectorAll('.piece');
        pieces = Array.from(allPieces).filter(p => {
            return /square-\d\d/.test(p.className);
        });

        if (pieces.length >= 2) {
            console.log('[Chess Helper] Found pieces in shadow DOM:', pieces.length);
            return pieces;
        }
    }

    // Method 3: Fallback - all pieces with square class anywhere in document
    const allPieces = document.querySelectorAll('.piece');
    pieces = Array.from(allPieces).filter(p => {
        return /square-\d\d/.test(p.className);
    });

    console.log('[Chess Helper] Found pieces with square class:', pieces.length);
    return pieces;
}

function readPosition() {
    // Initialize empty board
    const board = Array(8).fill(null).map(() => Array(8).fill(''));

    // Find all pieces on the board
    const pieces = findPieces();

    if (pieces.length === 0) {
        console.log('[Chess Helper] No pieces found!');
        return board;
    }

    pieces.forEach(piece => {
        // Get piece type from class (wp, bp, wr, etc.)
        let pieceType = null;
        const classList = piece.className.split(' ');

        for (const cls of classList) {
            if (PIECE_MAP[cls]) {
                pieceType = PIECE_MAP[cls];
                break;
            }
        }

        if (!pieceType) return;

        // Get position from class (square-XY where X=file, Y=rank)
        let file = -1, rank = -1;
        for (const cls of classList) {
            const match = cls.match(/square-(\d)(\d)/);
            if (match) {
                file = parseInt(match[1]) - 1;  // 0-7
                rank = parseInt(match[2]) - 1;  // 0-7
                break;
            }
        }

        if (file >= 0 && rank >= 0 && file < 8 && rank < 8) {
            // Convert to board array index (rank 8 = index 0)
            const row = 7 - rank;
            board[row][file] = pieceType;
        }
    });

    return board;
}

function detectTurn() {
    // Method 1: BEST - Check which clock has the "clock-player-turn" class
    const allClockContainers = document.querySelectorAll('[class*="clock"]');
    for (const container of allClockContainers) {
        if (container.classList.contains('clock-player-turn') ||
            container.querySelector('.clock-player-turn')) {
            // This clock is running - find if it's top or bottom player
            const isInTopArea = container.closest('[class*="player-top"]') !== null ||
                               container.closest('.board-layout-top') !== null;
            const isInBottomArea = container.closest('[class*="player-bottom"]') !== null ||
                                  container.closest('.board-layout-bottom') !== null;

            const boardFlipped = isFlipped();

            if (isInTopArea) {
                // Top player's turn - if not flipped, top is black
                return boardFlipped ? 'w' : 'b';
            } else if (isInBottomArea) {
                // Bottom player's turn - if not flipped, bottom is white
                return boardFlipped ? 'b' : 'w';
            }
        }
    }

    // Method 2: Check game notation - count moves with data-ply attribute
    const movesWithPly = document.querySelectorAll('[data-ply]');
    if (movesWithPly.length > 0) {
        const lastPly = parseInt(movesWithPly[movesWithPly.length - 1].getAttribute('data-ply'));
        if (!isNaN(lastPly)) {
            // ply 1 = after white's first move = black's turn
            // ply 2 = after black's first move = white's turn
            return lastPly % 2 === 1 ? 'b' : 'w';
        }
    }

    // Method 3: Count visible moves in move list
    const moveList = document.querySelector('.move-list-wrapper, .vertical-move-list');
    if (moveList) {
        // Count nodes that look like moves (not move numbers)
        const moveNodes = moveList.querySelectorAll('.node, .move-san');
        if (moveNodes.length > 0) {
            return moveNodes.length % 2 === 1 ? 'b' : 'w';
        }
    }

    // Method 4: Starting position detection
    const pieces = findPieces();
    if (pieces.length === 32) {
        // Likely starting position, white to move
        return 'w';
    }

    // Default to white
    return 'w';
}

function boardToFen(board) {
    let fen = '';
    for (let row = 0; row < 8; row++) {
        let empty = 0;
        for (let col = 0; col < 8; col++) {
            const piece = board[row][col];
            if (piece === '') {
                empty++;
            } else {
                if (empty > 0) {
                    fen += empty;
                    empty = 0;
                }
                fen += piece;
            }
        }
        if (empty > 0) fen += empty;
        if (row < 7) fen += '/';
    }
    // Detect whose turn it is
    const turn = detectTurn();
    console.log('[Chess Helper] Detected turn:', turn);
    return fen + ' ' + turn + ' - - 0 1';
}

function isElementVisible(el) {
    if (!el) return false;

    // Check if element or ancestors are hidden
    const style = window.getComputedStyle(el);
    if (style.display === 'none') return false;
    if (style.visibility === 'hidden') return false;
    if (style.opacity === '0') return false;

    // Check offsetParent (null for hidden elements)
    if (el.offsetParent === null && el.tagName !== 'BODY') return false;

    // Check if element has size
    const rect = el.getBoundingClientRect();
    if (rect.width === 0 || rect.height === 0) return false;

    return true;
}

function isGameOver() {
    // If we have 32 pieces in starting position, definitely not game over
    const pieces = findPieces();
    if (pieces.length === 32) {
        // Quick check - if at starting position, not game over
        const board = readPosition();
        const fenBoard = boardToFenPart(board);
        if (fenBoard === STARTING_FEN_BOARD) {
            return false;
        }
    }

    // Check for game-over dialogs that are actually visible
    const gameOverSelectors = [
        '.game-over-modal',
        '.game-review-modal',
        '.modal-game-over-component',
        '.board-modal-container-container',
        '[data-cy="game-over-modal"]'
    ];

    for (const sel of gameOverSelectors) {
        const el = document.querySelector(sel);
        if (el && isElementVisible(el)) {
            console.log('[Chess Helper] Game over modal found:', sel);
            return true;
        }
    }

    // Check for game over header text in visible modals only
    const modals = document.querySelectorAll('.modal-content, .game-over-header');
    for (const modal of modals) {
        if (!isElementVisible(modal)) continue;

        const text = modal.textContent?.toLowerCase() || '';
        if (text.includes('you won') || text.includes('you lost') ||
            text.includes('checkmate') || text.includes('draw') ||
            text.includes('resigned') || text.includes('timeout') ||
            text.includes('game over') || text.includes('stalemate')) {
            console.log('[Chess Helper] Game over text found:', text.substring(0, 50));
            return true;
        }
    }

    return false;
}

// Helper to get just the board part of FEN
function boardToFenPart(board) {
    let fen = '';
    for (let row = 0; row < 8; row++) {
        let empty = 0;
        for (let col = 0; col < 8; col++) {
            const piece = board[row][col];
            if (piece === '') {
                empty++;
            } else {
                if (empty > 0) {
                    fen += empty;
                    empty = 0;
                }
                fen += piece;
            }
        }
        if (empty > 0) fen += empty;
        if (row < 7) fen += '/';
    }
    return fen;
}

function sendToOverlay(fen, boardRect) {
    if (!isEnabled) return;

    // Calculate browser chrome height (toolbar, address bar, etc.)
    // window.outerHeight - window.innerHeight gives the chrome height
    const chromeHeight = window.outerHeight - window.innerHeight;
    const chromeWidth = window.outerWidth - window.innerWidth;

    const gameOver = isGameOver();

    const data = {
        fen: fen,
        board: boardRect ? {
            // screenX/screenY is window position, add boardRect position within viewport
            // Also add chrome offset for accurate positioning
            x: Math.round(window.screenX + boardRect.x + (chromeWidth / 2)),
            y: Math.round(window.screenY + boardRect.y + chromeHeight),
            width: Math.round(boardRect.width),
            height: Math.round(boardRect.height)
        } : null,
        flipped: isFlipped(),
        url: window.location.href,
        gameOver: gameOver
    };

    console.log('[Chess Helper] Sending position:', data.fen, 'Board:', data.board);

    fetch(SERVER_URL + '/position', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(data)
    }).then(res => {
        console.log('[Chess Helper] Server response:', res.status);
    }).catch(err => {
        console.log('[Chess Helper] Server error (is overlay running?):', err.message);
    });
}

function checkPosition() {
    const boardEl = getBoardElement();
    if (!boardEl) {
        return;
    }

    const board = readPosition();
    const fen = boardToFen(board);
    const boardRect = getBoardRect();
    const gameOver = isGameOver();

    // Send if position changed OR if game over state changed
    const gameOverChanged = gameOver !== lastGameOver;

    if (fen !== lastFen || gameOverChanged) {
        if (gameOverChanged) {
            console.log('[Chess Helper] Game over state changed:', gameOver ? 'GAME OVER' : 'NEW GAME');
        }
        if (fen !== lastFen) {
            console.log('[Chess Helper] Position changed:', fen);
        }

        lastFen = fen;
        lastGameOver = gameOver;
        sendToOverlay(fen, boardRect);
    }
}

// Start monitoring
function startMonitoring() {
    console.log('[Chess Helper] Started monitoring chess.com');

    // Check position every 200ms for faster response
    setInterval(checkPosition, 200);

    // Also check on DOM changes (moves)
    const observer = new MutationObserver(() => {
        setTimeout(checkPosition, 100);
    });

    // Observe the whole document for changes
    observer.observe(document.body, {
        childList: true,
        subtree: true,
        attributes: true,
        attributeFilter: ['class', 'style']
    });

    // Initial check
    checkPosition();
}

// Wait for board to load
function waitForBoard() {
    const board = getBoardElement();
    console.log('[Chess Helper] Checking for board...', board ? 'FOUND' : 'not found');

    if (board) {
        console.log('[Chess Helper] Board found:', board.tagName, board.id, board.className);
        startMonitoring();
    } else {
        setTimeout(waitForBoard, 500);
    }
}

// Listen for messages from popup
browserAPI.runtime?.onMessage?.addListener((msg, _sender, reply) => {
    if (msg.action === 'toggle') {
        isEnabled = msg.enabled;
        console.log('[Chess Helper]', isEnabled ? 'Enabled' : 'Disabled');
    } else if (msg.action === 'getStatus') {
        const board = getBoardElement();
        const pieces = findPieces();
        console.log('[Chess Helper] Status check - Board:', !!board, 'Pieces:', pieces.length);
        reply({ enabled: isEnabled, hasBoard: !!board, pieceCount: pieces.length });
    }
    return true; // Keep channel open for async reply
});

// Start
console.log('[Chess Helper] Content script loaded on', window.location.href);
waitForBoard();
