using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Controls;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Input;
using System.Windows.Media.Effects;

namespace ChessOverlay
{
    public partial class MainWindow : Window
    {
        private const int WS_EX_TRANSPARENT = 0x00000020;
        private const int GWL_EXSTYLE = -20;
        private const int WH_KEYBOARD_LL = 13;
        private const int WM_KEYDOWN = 0x0100;
        private const int VK_INSERT = 0x2D;
        private const int VK_F1 = 0x70;
        private const int VK_F2 = 0x71;
        private const int VK_F3 = 0x72;
        private const int VK_F4 = 0x73;
        private const int VK_HOME = 0x24;
        private const int VK_PAGEUP = 0x21;
        private const int VK_PAGEDOWN = 0x22;

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hwnd, int index);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hwnd, int index, int newStyle);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);

        private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);
        private LowLevelKeyboardProc _keyboardProc = null!;
        private IntPtr _keyboardHookID = IntPtr.Zero;

        private HttpListener? _httpListener;
        private CancellationTokenSource? _cts;

        private Process? _stockfish;
        private StreamWriter? _stockfishIn;
        private StreamReader? _stockfishOut;
        private bool _stockfishReady = false;
        private object _stockfishLock = new object();


        private string _currentFen = "";
        private string _lastGameFen = "";
        private double _boardX, _boardY, _boardWidth, _boardHeight;
        private bool _isFlipped = false;
        private bool _isWhiteTurn = true;
        private bool _playerIsWhite = true;
        private bool _wasGameOver = false;  // Track game over state transitions
        private const string STARTING_FEN = "rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR";

        // Settings
        private bool _showArrows = true;
        private bool _showEvalBar = true;
        private bool _showAnalysis = true;
        private int _analysisDepth = 16;  // Default to deeper analysis
        private int _analysisTime = 500;
        private bool _settingsOpen = false;
        private bool _uiHidden = false;  // Toggle all UI visibility with Home key

        // UI Position settings
        private bool _editMode = false;
        private bool _isDragging = false;
        private FrameworkElement? _draggedElement = null;
        private Point _dragStartPos;
        private double _elementStartX, _elementStartY;

        // Custom positions (null means use auto-positioning)
        private double? _evalBarX = null, _evalBarY = null;
        private double? _statusX = null, _statusY = null;
        private double? _analysisX = null, _analysisY = null;
        private double? _openingTrainerX = null, _openingTrainerY = null;
        private double? _historyPanelX = null, _historyPanelY = null;
        private double? _replayPanelX = null, _replayPanelY = null;
        private double? _settingsMenuX = null, _settingsMenuY = null;
        private double? _liveGamePanelX = null, _liveGamePanelY = null;

        // Live game tracking
        private bool _showLiveGame = true;
        private bool _isDraggingLiveGame = false;
        private Point _liveGameDragStart;
        private double _liveGameStartX, _liveGameStartY;

        // Panel sizes
        private double _analysisPanelWidth = 220;
        private double _analysisPanelHeight = 200;
        private double _liveGamePanelWidth = 200;
        private double _liveGamePanelHeight = 200;
        private double _replayPanelWidth = 230;
        private double _replayPanelHeight = 350;
        private double _historyPanelWidth = 280;
        private double _historyPanelHeight = 500;
        private double _settingsWidth = 280;
        private double _settingsHeight = 600;
        private double _evalBarWidth = 36;
        private double _evalBarHeight = 320;
        private double _openingPanelWidth = 250;
        private double _openingPanelHeight = 120;
        private const double MIN_PANEL_WIDTH = 150;
        private const double MAX_PANEL_WIDTH = 400;
        private const double PANEL_SIZE_STEP = 20;

        // Keybind settings
        private int _menuOpenKey = 0x2D; // INSERT by default
        private bool _isCapturingKeybind = false;

        // Resize state
        private bool _isResizingSettings = false;
        private bool _isResizingAnalysis = false;
        private bool _isResizingLiveGame = false;
        private bool _isResizingHistory = false;
        private bool _isResizingReplay = false;
        private bool _isResizingEval = false;
        private string _resizeEdge = "";  // Left, Right, Top, Bottom, TopLeft, TopRight, BottomLeft, BottomRight
        private Point _resizeStartPoint;
        private double _resizeStartWidth;
        private double _resizeStartHeight;
        private double _resizeStartLeft;
        private double _resizeStartTop;

        // Drag state for History and Replay panels
        private bool _isDraggingHistory = false;
        private Point _historyDragStart;
        private double _historyStartX, _historyStartY;
        private bool _isDraggingReplay = false;
        private Point _replayDragStart;
        private double _replayStartX, _replayStartY;
        private bool _isDraggingOpening = false;
        private Point _openingDragStart;
        private double _openingStartX, _openingStartY;
        private bool _isResizingOpening = false;

        private List<MoveInfo> _lastMoves = new List<MoveInfo>();
        private Stopwatch _analysisTimer = new Stopwatch();
        private CancellationTokenSource? _analysisCts;
        private const int DEBOUNCE_DELAY_MS = 50;
        private long _analysisSequence = 0;

        // Pondering
        private string _ponderFen = "";
        private List<MoveInfo> _ponderMoves = new List<MoveInfo>();
        private bool _hasPonderResult = false;

        // Opening Trainer
        private bool _openingTrainerEnabled = false;
        private ChessOpening? _selectedOpening = null;
        private int _openingMoveIndex = 0;
        private bool _openingDeviated = false;  // Track if player/opponent deviated from opening
        private List<string> _gameMoves = new List<string>();  // Track moves played in current game
        private string _previousFen = "";  // To detect moves

        // Brilliant Move Detection
        private bool _brilliantMoveEnabled = true;
        private List<MoveInfo> _preMoveMoves = new List<MoveInfo>();  // Analysis before player's move
        private string _preMoveScore = "";  // Eval before player's move
        private DateTime _lastBrilliantTime = DateTime.MinValue;
        private string _lastBrilliantMove = "";

        // Game History Database
        private GameDatabase? _gameDb;
        private DateTime _gameStartTime;
        private List<MoveRecord> _currentGameMoves = new List<MoveRecord>();
        private int _currentMoveNumber = 0;
        private int _currentGameBrilliantCount = 0;
        private int _currentGameBlunderCount = 0;
        private string? _currentBrilliantType = null;  // Track type for saving

        // History Replay Mode
        private bool _isReplayMode = false;
        private GameRecord? _replayGame = null;
        private List<MoveRecord> _replayMoves = new List<MoveRecord>();
        private int _replayMoveIndex = 0;

        // Config file path
        private string ConfigPath => System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "config.json");

        public MainWindow()
        {
            InitializeComponent();
            Loaded += OnLoaded;
            Closed += OnClosed;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            Width = SystemParameters.PrimaryScreenWidth;
            Height = SystemParameters.PrimaryScreenHeight;
            Left = 0;
            Top = 0;

            LoadConfig();
            UpdateKeybindDisplay(); // Ensure keybind UI is updated even if no config exists
            MakeClickThrough();
            StartHttpServer();
            StartStockfish();
            SetupKeyboardHook();
            InitializeDatabase();

            string keyName = GetKeyName(_menuOpenKey);
            Log($"Overlay started - Press {keyName} to open settings");
        }

        private void SetupKeyboardHook()
        {
            _keyboardProc = HookCallback;
            using (Process curProcess = Process.GetCurrentProcess())
            using (ProcessModule curModule = curProcess.MainModule!)
            {
                _keyboardHookID = SetWindowsHookEx(WH_KEYBOARD_LL, _keyboardProc,
                    GetModuleHandle(curModule.ModuleName), 0);
            }
        }

        private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && wParam == (IntPtr)WM_KEYDOWN)
            {
                int vkCode = Marshal.ReadInt32(lParam);

                // Check if we're capturing a new keybind
                if (_isCapturingKeybind)
                {
                    Dispatcher.Invoke(() => SetNewKeybind(vkCode));
                    return (IntPtr)1; // Consume the key
                }

                // Menu open key (configurable, default INSERT)
                if (vkCode == _menuOpenKey)
                {
                    Dispatcher.Invoke(() => ToggleSettings());
                }
                // F1 - Toggle arrows
                else if (vkCode == VK_F1)
                {
                    Dispatcher.Invoke(() =>
                    {
                        _showArrows = !_showArrows;
                        ChkShowArrows.IsChecked = _showArrows;
                        if (!_showArrows) ArrowCanvas.Children.Clear();
                        Log($"Arrows toggled: {(_showArrows ? "ON" : "OFF")} (F1)");
                        ShowQuickNotification(_showArrows ? "Arrows ON" : "Arrows OFF");
                    });
                }
                // F2 - Toggle eval bar
                else if (vkCode == VK_F2)
                {
                    Dispatcher.Invoke(() =>
                    {
                        _showEvalBar = !_showEvalBar;
                        ChkShowEvalBar.IsChecked = _showEvalBar;
                        EvalBarBorder.Visibility = _showEvalBar ? Visibility.Visible : Visibility.Collapsed;
                        Log($"Eval bar toggled: {(_showEvalBar ? "ON" : "OFF")} (F2)");
                        ShowQuickNotification(_showEvalBar ? "Eval Bar ON" : "Eval Bar OFF");
                    });
                }
                // F3 - Toggle analysis panel
                else if (vkCode == VK_F3)
                {
                    Dispatcher.Invoke(() =>
                    {
                        _showAnalysis = !_showAnalysis;
                        ChkShowAnalysis.IsChecked = _showAnalysis;
                        AnalysisPanel.Visibility = _showAnalysis ? Visibility.Visible : Visibility.Collapsed;
                        Log($"Analysis panel toggled: {(_showAnalysis ? "ON" : "OFF")} (F3)");
                        ShowQuickNotification(_showAnalysis ? "Analysis ON" : "Analysis OFF");
                    });
                }
                // F4 - Toggle opening trainer
                else if (vkCode == VK_F4)
                {
                    Dispatcher.Invoke(() =>
                    {
                        _openingTrainerEnabled = !_openingTrainerEnabled;
                        ChkOpeningTrainer.IsChecked = _openingTrainerEnabled;
                        OpeningTrainerPanel.Visibility = _openingTrainerEnabled && _selectedOpening != null
                            ? Visibility.Visible : Visibility.Collapsed;
                        Log($"Opening trainer toggled: {(_openingTrainerEnabled ? "ON" : "OFF")} (F4)");
                        ShowQuickNotification(_openingTrainerEnabled ? "Opening Trainer ON" : "Opening Trainer OFF");
                    });
                }
                // HOME - Hide/show all UI
                else if (vkCode == VK_HOME)
                {
                    Dispatcher.Invoke(() =>
                    {
                        _uiHidden = !_uiHidden;
                        var visibility = _uiHidden ? Visibility.Collapsed : Visibility.Visible;
                        ArrowCanvas.Visibility = visibility;
                        EvalBarBorder.Visibility = _uiHidden ? Visibility.Collapsed : (_showEvalBar ? Visibility.Visible : Visibility.Collapsed);
                        AnalysisPanel.Visibility = _uiHidden ? Visibility.Collapsed : (_showAnalysis ? Visibility.Visible : Visibility.Collapsed);
                        StatusBorder.Visibility = visibility;
                        OpeningTrainerPanel.Visibility = _uiHidden ? Visibility.Collapsed :
                            (_openingTrainerEnabled && _selectedOpening != null ? Visibility.Visible : Visibility.Collapsed);
                        Log($"UI visibility toggled: {(_uiHidden ? "HIDDEN" : "VISIBLE")} (HOME)");
                    });
                }
                // PAGE UP - Increase analysis depth
                else if (vkCode == VK_PAGEUP)
                {
                    Dispatcher.Invoke(() =>
                    {
                        int currentIndex = CmbDepth.SelectedIndex;
                        if (currentIndex < CmbDepth.Items.Count - 1)
                        {
                            CmbDepth.SelectedIndex = currentIndex + 1;
                            ShowQuickNotification($"Depth: {_analysisDepth}");
                        }
                    });
                }
                // PAGE DOWN - Decrease analysis depth
                else if (vkCode == VK_PAGEDOWN)
                {
                    Dispatcher.Invoke(() =>
                    {
                        int currentIndex = CmbDepth.SelectedIndex;
                        if (currentIndex > 0)
                        {
                            CmbDepth.SelectedIndex = currentIndex - 1;
                            ShowQuickNotification($"Depth: {_analysisDepth}");
                        }
                    });
                }
            }
            return CallNextHookEx(_keyboardHookID, nCode, wParam, lParam);
        }

        private void ShowQuickNotification(string message)
        {
            // Quick toast notification for keyboard shortcuts
            var notification = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(220, 30, 30, 30)),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(16, 10, 16, 10),
                Effect = new System.Windows.Media.Effects.DropShadowEffect
                {
                    Color = Colors.Black,
                    BlurRadius = 10,
                    ShadowDepth = 2,
                    Opacity = 0.5
                }
            };

            var text = new TextBlock
            {
                Text = message,
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White
            };
            notification.Child = text;

            // Position at top-center of screen
            double screenWidth = SystemParameters.PrimaryScreenWidth;
            Canvas.SetLeft(notification, screenWidth / 2 - 60);
            Canvas.SetTop(notification, 50);

            ArrowCanvas.Children.Add(notification);

            // Auto-dismiss after 1 second
            var timer = new System.Windows.Threading.DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(1)
            };
            timer.Tick += (s, e) =>
            {
                timer.Stop();
                ArrowCanvas.Children.Remove(notification);
            };
            timer.Start();
        }

        private void ToggleSettings()
        {
            _settingsOpen = !_settingsOpen;
            if (_settingsOpen)
            {
                MakeClickable();
                SettingsMenu.Visibility = Visibility.Visible;

                // Use saved position if available, otherwise center on screen
                if (_settingsMenuX.HasValue && _settingsMenuY.HasValue)
                {
                    Canvas.SetLeft(SettingsMenu, _settingsMenuX.Value);
                    Canvas.SetTop(SettingsMenu, _settingsMenuY.Value);
                }
                else
                {
                    double screenWidth = SystemParameters.PrimaryScreenWidth;
                    double screenHeight = SystemParameters.PrimaryScreenHeight;
                    Canvas.SetLeft(SettingsMenu, (screenWidth - 280) / 2);
                    Canvas.SetTop(SettingsMenu, (screenHeight - 500) / 2);
                }
                Log("Settings opened");
            }
            else
            {
                // Save position before closing
                double settingsX = Canvas.GetLeft(SettingsMenu);
                double settingsY = Canvas.GetTop(SettingsMenu);
                if (!double.IsNaN(settingsX) && !double.IsNaN(settingsY))
                {
                    _settingsMenuX = settingsX;
                    _settingsMenuY = settingsY;
                }

                // Disable drag mode when closing settings
                if (_editMode)
                {
                    _editMode = false;
                    ChkEditMode.IsChecked = false;
                    UpdateEditModeVisuals();
                    Log("Drag mode disabled (settings closed)");
                }

                MakeClickThrough();
                SettingsMenu.Visibility = Visibility.Collapsed;
                SaveConfig();  // Auto-save when closing settings
                Log("Settings closed");
            }
        }

        private void Log(string msg)
        {
            Debug.WriteLine($"[ChessOverlay] {msg}");
            try
            {
                File.AppendAllText(
                    System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "overlay.log"),
                    $"{DateTime.Now:HH:mm:ss} {msg}\n"
                );
            }
            catch { }
        }

        private void InitializeDatabase()
        {
            try
            {
                _gameDb = new GameDatabase(null, Log);
                _gameDb.Initialize();
                int gameCount = _gameDb.GetTotalGamesCount();
                Log($"Database initialized with {gameCount} games");

                // Update UI with game count
                HistoryStatsText.Text = $"{gameCount} games recorded";
            }
            catch (Exception ex)
            {
                Log($"Failed to initialize database: {ex.Message}");
            }
        }

        private void MakeClickThrough()
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            int extendedStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
            SetWindowLong(hwnd, GWL_EXSTYLE, extendedStyle | WS_EX_TRANSPARENT);
        }

        private void MakeClickable()
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            int extendedStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
            SetWindowLong(hwnd, GWL_EXSTYLE, extendedStyle & ~WS_EX_TRANSPARENT);
        }

        private void OnClosed(object? sender, EventArgs e)
        {
            SaveConfig();
            if (_keyboardHookID != IntPtr.Zero)
                UnhookWindowsHookEx(_keyboardHookID);
            _cts?.Cancel();
            _httpListener?.Stop();
            KillStockfish();
        }

        private void KillStockfish()
        {
            try
            {
                _stockfish?.Kill();
                _stockfish?.Dispose();
            }
            catch { }
            _stockfish = null;
            _stockfishIn = null;
            _stockfishOut = null;
            _stockfishReady = false;
        }

        #region Config Save/Load

        private void LoadConfig()
        {
            try
            {
                if (File.Exists(ConfigPath))
                {
                    var json = File.ReadAllText(ConfigPath);
                    var config = JsonSerializer.Deserialize<OverlayConfig>(json);
                    if (config != null)
                    {
                        // Load display settings
                        _showArrows = config.ShowArrows;
                        _showEvalBar = config.ShowEvalBar;
                        _showAnalysis = config.ShowAnalysis;
                        _analysisDepth = config.AnalysisDepth;
                        _brilliantMoveEnabled = config.BrilliantMoveEnabled;

                        // Load all positions
                        _evalBarX = config.EvalBarX;
                        _evalBarY = config.EvalBarY;
                        _statusX = config.StatusX;
                        _statusY = config.StatusY;
                        _analysisX = config.AnalysisX;
                        _analysisY = config.AnalysisY;
                        _openingTrainerX = config.OpeningTrainerX;
                        _openingTrainerY = config.OpeningTrainerY;
                        _historyPanelX = config.HistoryPanelX;
                        _historyPanelY = config.HistoryPanelY;
                        _replayPanelX = config.ReplayPanelX;
                        _replayPanelY = config.ReplayPanelY;
                        _settingsMenuX = config.SettingsMenuX;
                        _settingsMenuY = config.SettingsMenuY;
                        _liveGamePanelX = config.LiveGamePanelX;
                        _liveGamePanelY = config.LiveGamePanelY;
                        _showLiveGame = config.ShowLiveGame;
                        // Panel widths
                        _analysisPanelWidth = config.AnalysisPanelWidth;
                        _liveGamePanelWidth = config.LiveGamePanelWidth;
                        _replayPanelWidth = config.ReplayPanelWidth;
                        _historyPanelWidth = config.HistoryPanelWidth;
                        // Panel heights
                        _analysisPanelHeight = config.AnalysisPanelHeight;
                        _liveGamePanelHeight = config.LiveGamePanelHeight;
                        _replayPanelHeight = config.ReplayPanelHeight;
                        _historyPanelHeight = config.HistoryPanelHeight;
                        // Eval bar size
                        _evalBarWidth = config.EvalBarWidth;
                        _evalBarHeight = config.EvalBarHeight;
                        // Settings size
                        _settingsWidth = config.SettingsWidth;
                        _settingsHeight = config.SettingsHeight;
                        // Opening panel size
                        _openingPanelWidth = config.OpeningPanelWidth;
                        _openingPanelHeight = config.OpeningPanelHeight;
                        // Keybind
                        _menuOpenKey = config.MenuOpenKey;

                        // Apply panel sizes
                        UpdatePanelSizes();

                        // Update keybind UI
                        UpdateKeybindDisplay();

                        // Update UI checkboxes
                        ChkShowArrows.IsChecked = _showArrows;
                        ChkShowEvalBar.IsChecked = _showEvalBar;
                        ChkShowAnalysis.IsChecked = _showAnalysis;
                        ChkShowLiveGame.IsChecked = _showLiveGame;

                        // Update depth combo
                        CmbDepth.SelectedIndex = _analysisDepth switch { 8 => 0, 12 => 1, 16 => 2, 20 => 3, _ => 2 };

                        // Load opening trainer settings
                        _openingTrainerEnabled = config.OpeningTrainerEnabled;
                        if (!string.IsNullOrEmpty(config.SelectedOpening))
                        {
                            _selectedOpening = OpeningsDatabase.Openings.Find(o => o.Name == config.SelectedOpening);
                        }
                        ChkOpeningTrainer.IsChecked = _openingTrainerEnabled;
                        CmbOpening.IsEnabled = _openingTrainerEnabled;
                        PopulateOpeningsCombo();
                        if (_selectedOpening != null)
                        {
                            CmbOpening.SelectedItem = _selectedOpening.Name;
                        }

                        Log("Config loaded successfully");
                    }
                }
            }
            catch (Exception ex)
            {
                Log($"Config load error: {ex.Message}");
            }
        }

        private void SaveConfig()
        {
            try
            {
                // Capture current positions of settings menu if visible
                if (SettingsMenu.Visibility == Visibility.Visible)
                {
                    double settingsX = Canvas.GetLeft(SettingsMenu);
                    double settingsY = Canvas.GetTop(SettingsMenu);
                    if (!double.IsNaN(settingsX) && !double.IsNaN(settingsY))
                    {
                        _settingsMenuX = settingsX;
                        _settingsMenuY = settingsY;
                    }
                }

                // Capture current panel sizes from UI
                _analysisPanelWidth = AnalysisPanel.ActualWidth > 0 ? AnalysisPanel.ActualWidth : _analysisPanelWidth;
                _analysisPanelHeight = AnalysisPanel.ActualHeight > 0 ? AnalysisPanel.ActualHeight : _analysisPanelHeight;
                _liveGamePanelWidth = LiveGamePanel.ActualWidth > 0 ? LiveGamePanel.ActualWidth : _liveGamePanelWidth;
                _liveGamePanelHeight = LiveGamePanel.ActualHeight > 0 ? LiveGamePanel.ActualHeight : _liveGamePanelHeight;
                _replayPanelWidth = ReplayPanel.ActualWidth > 0 ? ReplayPanel.ActualWidth : _replayPanelWidth;
                _replayPanelHeight = ReplayPanel.ActualHeight > 0 ? ReplayPanel.ActualHeight : _replayPanelHeight;
                _historyPanelWidth = HistoryPanel.ActualWidth > 0 ? HistoryPanel.ActualWidth : _historyPanelWidth;
                _historyPanelHeight = HistoryPanel.ActualHeight > 0 ? HistoryPanel.ActualHeight : _historyPanelHeight;
                _evalBarWidth = EvalBarBorder.ActualWidth > 0 ? EvalBarBorder.ActualWidth : _evalBarWidth;
                _evalBarHeight = EvalBarBorder.ActualHeight > 0 ? EvalBarBorder.ActualHeight : _evalBarHeight;
                _settingsWidth = SettingsMenu.ActualWidth > 0 ? SettingsMenu.ActualWidth : _settingsWidth;
                _settingsHeight = SettingsMenu.ActualHeight > 0 ? SettingsMenu.ActualHeight : _settingsHeight;
                _openingPanelWidth = OpeningTrainerPanel.ActualWidth > 0 ? OpeningTrainerPanel.ActualWidth : _openingPanelWidth;
                _openingPanelHeight = OpeningTrainerPanel.ActualHeight > 0 ? OpeningTrainerPanel.ActualHeight : _openingPanelHeight;

                var config = new OverlayConfig
                {
                    ShowArrows = _showArrows,
                    ShowEvalBar = _showEvalBar,
                    ShowAnalysis = _showAnalysis,
                    AnalysisDepth = _analysisDepth,
                    EvalBarX = _evalBarX,
                    EvalBarY = _evalBarY,
                    StatusX = _statusX,
                    StatusY = _statusY,
                    AnalysisX = _analysisX,
                    AnalysisY = _analysisY,
                    OpeningTrainerX = _openingTrainerX,
                    OpeningTrainerY = _openingTrainerY,
                    HistoryPanelX = _historyPanelX,
                    HistoryPanelY = _historyPanelY,
                    ReplayPanelX = _replayPanelX,
                    ReplayPanelY = _replayPanelY,
                    SettingsMenuX = _settingsMenuX,
                    SettingsMenuY = _settingsMenuY,
                    LiveGamePanelX = _liveGamePanelX,
                    LiveGamePanelY = _liveGamePanelY,
                    ShowLiveGame = _showLiveGame,
                    // Panel widths
                    AnalysisPanelWidth = _analysisPanelWidth,
                    LiveGamePanelWidth = _liveGamePanelWidth,
                    ReplayPanelWidth = _replayPanelWidth,
                    HistoryPanelWidth = _historyPanelWidth,
                    // Panel heights
                    AnalysisPanelHeight = _analysisPanelHeight,
                    LiveGamePanelHeight = _liveGamePanelHeight,
                    ReplayPanelHeight = _replayPanelHeight,
                    HistoryPanelHeight = _historyPanelHeight,
                    // Eval bar size
                    EvalBarWidth = _evalBarWidth,
                    EvalBarHeight = _evalBarHeight,
                    // Settings size
                    SettingsWidth = _settingsWidth,
                    SettingsHeight = _settingsHeight,
                    // Opening panel size
                    OpeningPanelWidth = _openingPanelWidth,
                    OpeningPanelHeight = _openingPanelHeight,
                    // Keybind
                    MenuOpenKey = _menuOpenKey,
                    OpeningTrainerEnabled = _openingTrainerEnabled,
                    SelectedOpening = _selectedOpening?.Name,
                    BrilliantMoveEnabled = _brilliantMoveEnabled
                };

                var options = new JsonSerializerOptions { WriteIndented = true };
                var json = JsonSerializer.Serialize(config, options);
                File.WriteAllText(ConfigPath, json);
                Log("Config saved successfully");
            }
            catch (Exception ex)
            {
                Log($"Config save error: {ex.Message}");
            }
        }

        private void SaveConfig_Click(object sender, RoutedEventArgs e)
        {
            SaveConfig();
            // Brief visual feedback
            var btn = sender as Button;
            if (btn != null)
            {
                var original = btn.Content;
                btn.Content = "Saved!";
                Task.Delay(1000).ContinueWith(_ => Dispatcher.Invoke(() => btn.Content = original));
            }
        }

        #endregion

        #region Settings Event Handlers

        private void SettingsButton_Click(object sender, MouseButtonEventArgs e)
        {
            ToggleSettings();
        }

        private void Setting_Changed(object sender, RoutedEventArgs e)
        {
            _showArrows = ChkShowArrows.IsChecked ?? true;
            _showEvalBar = ChkShowEvalBar.IsChecked ?? true;
            _showAnalysis = ChkShowAnalysis.IsChecked ?? true;

            EvalBarBorder.Visibility = _showEvalBar ? Visibility.Visible : Visibility.Collapsed;
            AnalysisPanel.Visibility = _showAnalysis ? Visibility.Visible : Visibility.Collapsed;

            if (!_showArrows)
                ArrowCanvas.Children.Clear();

            SaveConfig(); // Auto-save
        }

        private void LiveGame_Changed(object sender, RoutedEventArgs e)
        {
            _showLiveGame = ChkShowLiveGame.IsChecked ?? true;
            if (!_showLiveGame)
            {
                LiveGamePanel.Visibility = Visibility.Collapsed;
            }
            // Panel will show automatically when game starts if _showLiveGame is true
            SaveConfig(); // Auto-save
        }

        private void Depth_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (CmbDepth.SelectedItem is ComboBoxItem item && item.Tag != null)
            {
                _analysisDepth = int.Parse(item.Tag.ToString() ?? "16");
                string timeStr = _analysisDepth switch { 8 => "0.8s", 12 => "2s", 16 => "4s", 20 => "7s", _ => "2s" };
                DepthText.Text = $" ({timeStr})";
                SaveConfig(); // Auto-save
            }
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            Application.Current.Shutdown();
        }

        private void ExitButton_Click(object sender, RoutedEventArgs e)
        {
            Application.Current.Shutdown();
        }

        #region Keybind Settings

        private void ChangeKeybind_Click(object sender, RoutedEventArgs e)
        {
            _isCapturingKeybind = true;
            BtnChangeKeybind.Content = "Press...";
            BtnChangeKeybind.IsEnabled = false;
            TxtKeybindHint.Visibility = Visibility.Visible;
            TxtMenuKeybind.Text = "...";
            TxtMenuKeybind.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#f59e0b"));
        }

        private void SetNewKeybind(int vkCode)
        {
            _isCapturingKeybind = false;
            _menuOpenKey = vkCode;

            // Update UI
            BtnChangeKeybind.Content = "Change";
            BtnChangeKeybind.IsEnabled = true;
            TxtKeybindHint.Visibility = Visibility.Collapsed;
            UpdateKeybindDisplay();

            Log($"Menu keybind changed to: {GetKeyName(vkCode)}");
            ShowQuickNotification($"Keybind: {GetKeyName(vkCode)}");
            SaveConfig(); // Auto-save
        }

        private void UpdateKeybindDisplay()
        {
            string keyName = GetKeyName(_menuOpenKey);
            TxtMenuKeybind.Text = keyName;
            TxtMenuKeybind.Foreground = new SolidColorBrush(Colors.White);
            TxtSettingsHint.Text = $"Drag header to move • {keyName} to close";
        }

        private string GetKeyName(int vkCode)
        {
            return vkCode switch
            {
                0x2D => "INSERT",
                0x2E => "DELETE",
                0x24 => "HOME",
                0x23 => "END",
                0x21 => "PAGE UP",
                0x22 => "PAGE DOWN",
                0x70 => "F1",
                0x71 => "F2",
                0x72 => "F3",
                0x73 => "F4",
                0x74 => "F5",
                0x75 => "F6",
                0x76 => "F7",
                0x77 => "F8",
                0x78 => "F9",
                0x79 => "F10",
                0x7A => "F11",
                0x7B => "F12",
                0x14 => "CAPS LOCK",
                0x90 => "NUM LOCK",
                0x91 => "SCROLL LOCK",
                0x13 => "PAUSE",
                0xC0 => "` (GRAVE)",
                0xBD => "- (MINUS)",
                0xBB => "= (EQUALS)",
                0xDB => "[ (BRACKET)",
                0xDD => "] (BRACKET)",
                0xDC => "\\ (BACKSLASH)",
                0xBA => "; (SEMICOLON)",
                0xDE => "' (QUOTE)",
                0xBC => ", (COMMA)",
                0xBE => ". (PERIOD)",
                0xBF => "/ (SLASH)",
                >= 0x30 and <= 0x39 => ((char)vkCode).ToString(), // 0-9
                >= 0x41 and <= 0x5A => ((char)vkCode).ToString(), // A-Z
                >= 0x60 and <= 0x69 => $"NUMPAD {vkCode - 0x60}", // Numpad 0-9
                0x6A => "NUMPAD *",
                0x6B => "NUMPAD +",
                0x6D => "NUMPAD -",
                0x6E => "NUMPAD .",
                0x6F => "NUMPAD /",
                _ => $"KEY {vkCode:X2}"
            };
        }

        #endregion

        #region Game History UI

        private void ShowHistory_Click(object sender, RoutedEventArgs e)
        {
            LoadGameHistoryList();
            HistoryPanel.Visibility = Visibility.Visible;

            // Use saved position or center on screen
            if (_historyPanelX.HasValue && _historyPanelY.HasValue)
            {
                Canvas.SetLeft(HistoryPanel, _historyPanelX.Value);
                Canvas.SetTop(HistoryPanel, _historyPanelY.Value);
            }
            else
            {
                double screenWidth = SystemParameters.PrimaryScreenWidth;
                double screenHeight = SystemParameters.PrimaryScreenHeight;
                Canvas.SetLeft(HistoryPanel, (screenWidth - 400) / 2);
                Canvas.SetTop(HistoryPanel, (screenHeight - 500) / 2);
            }
        }

        private void CloseHistory_Click(object sender, RoutedEventArgs e)
        {
            // Save position before closing
            double x = Canvas.GetLeft(HistoryPanel);
            double y = Canvas.GetTop(HistoryPanel);
            if (!double.IsNaN(x) && !double.IsNaN(y))
            {
                _historyPanelX = x;
                _historyPanelY = y;
            }
            HistoryPanel.Visibility = Visibility.Collapsed;
        }

        private void HistoryPanel_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (!_editMode) return;
            _isDraggingHistory = true;
            _historyDragStart = e.GetPosition(this);
            _historyStartX = Canvas.GetLeft(HistoryPanel);
            _historyStartY = Canvas.GetTop(HistoryPanel);
            if (double.IsNaN(_historyStartX)) _historyStartX = 0;
            if (double.IsNaN(_historyStartY)) _historyStartY = 0;
            ((Border)sender).CaptureMouse();
            e.Handled = true;
        }

        private void HistoryPanel_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (_isDraggingHistory)
            {
                _isDraggingHistory = false;
                ((Border)sender).ReleaseMouseCapture();
                // Save new position
                double x = Canvas.GetLeft(HistoryPanel);
                double y = Canvas.GetTop(HistoryPanel);
                if (!double.IsNaN(x) && !double.IsNaN(y))
                {
                    _historyPanelX = x;
                    _historyPanelY = y;
                }
                SaveConfig(); // Auto-save
            }
        }

        private void HistoryPanel_MouseMove(object sender, MouseEventArgs e)
        {
            if (_isDraggingHistory && e.LeftButton == MouseButtonState.Pressed)
            {
                Point currentPos = e.GetPosition(this);
                double deltaX = currentPos.X - _historyDragStart.X;
                double deltaY = currentPos.Y - _historyDragStart.Y;
                double newX = _historyStartX + deltaX;
                double newY = _historyStartY + deltaY;
                Canvas.SetLeft(HistoryPanel, newX);
                Canvas.SetTop(HistoryPanel, newY);
            }
        }

        private void ReplayPanel_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (!_editMode) return;
            _isDraggingReplay = true;
            _replayDragStart = e.GetPosition(this);
            _replayStartX = Canvas.GetLeft(ReplayPanel);
            _replayStartY = Canvas.GetTop(ReplayPanel);
            if (double.IsNaN(_replayStartX)) _replayStartX = 0;
            if (double.IsNaN(_replayStartY)) _replayStartY = 0;
            ((Border)sender).CaptureMouse();
            e.Handled = true;
        }

        private void ReplayPanel_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (_isDraggingReplay)
            {
                _isDraggingReplay = false;
                ((Border)sender).ReleaseMouseCapture();
                // Save new position
                double x = Canvas.GetLeft(ReplayPanel);
                double y = Canvas.GetTop(ReplayPanel);
                if (!double.IsNaN(x) && !double.IsNaN(y))
                {
                    _replayPanelX = x;
                    _replayPanelY = y;
                }
                SaveConfig(); // Auto-save
            }
        }

        private void ReplayPanel_MouseMove(object sender, MouseEventArgs e)
        {
            if (_isDraggingReplay && e.LeftButton == MouseButtonState.Pressed)
            {
                Point currentPos = e.GetPosition(this);
                double deltaX = currentPos.X - _replayDragStart.X;
                double deltaY = currentPos.Y - _replayDragStart.Y;
                double newX = _replayStartX + deltaX;
                double newY = _replayStartY + deltaY;
                Canvas.SetLeft(ReplayPanel, newX);
                Canvas.SetTop(ReplayPanel, newY);
            }
        }

        #region Opening Panel

        private void OpeningPanel_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (!_editMode) return;
            _isDraggingOpening = true;
            _openingDragStart = e.GetPosition(this);
            _openingStartX = Canvas.GetLeft(OpeningTrainerPanel);
            _openingStartY = Canvas.GetTop(OpeningTrainerPanel);
            if (double.IsNaN(_openingStartX)) _openingStartX = 0;
            if (double.IsNaN(_openingStartY)) _openingStartY = 0;
            ((Border)sender).CaptureMouse();
            e.Handled = true;
        }

        private void OpeningPanel_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (_isDraggingOpening)
            {
                _isDraggingOpening = false;
                ((Border)sender).ReleaseMouseCapture();
                double x = Canvas.GetLeft(OpeningTrainerPanel);
                double y = Canvas.GetTop(OpeningTrainerPanel);
                if (!double.IsNaN(x) && !double.IsNaN(y))
                {
                    _openingTrainerX = x;
                    _openingTrainerY = y;
                }
                SaveConfig(); // Auto-save
            }
        }

        private void OpeningPanel_MouseMove(object sender, MouseEventArgs e)
        {
            if (_isDraggingOpening && e.LeftButton == MouseButtonState.Pressed)
            {
                Point currentPos = e.GetPosition(this);
                double deltaX = currentPos.X - _openingDragStart.X;
                double deltaY = currentPos.Y - _openingDragStart.Y;
                double newX = _openingStartX + deltaX;
                double newY = _openingStartY + deltaY;
                Canvas.SetLeft(OpeningTrainerPanel, newX);
                Canvas.SetTop(OpeningTrainerPanel, newY);
            }
        }

        private void OpeningResize_MouseDown(object sender, MouseButtonEventArgs e)
        {
            _isResizingOpening = true;
            _resizeStartPoint = e.GetPosition(this);
            _resizeStartWidth = OpeningTrainerPanel.ActualWidth;
            _resizeStartHeight = OpeningTrainerPanel.ActualHeight;
            ((Border)sender).CaptureMouse();
            e.Handled = true;
        }

        private void OpeningResize_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (_isResizingOpening)
            {
                _isResizingOpening = false;
                ((Border)sender).ReleaseMouseCapture();
                _openingPanelWidth = OpeningTrainerPanel.Width;
                _openingPanelHeight = OpeningTrainerPanel.Height;
                SaveConfig(); // Auto-save
            }
        }

        private void OpeningResize_MouseMove(object sender, MouseEventArgs e)
        {
            if (_isResizingOpening && e.LeftButton == MouseButtonState.Pressed)
            {
                Point currentPos = e.GetPosition(this);
                double deltaX = currentPos.X - _resizeStartPoint.X;
                double deltaY = currentPos.Y - _resizeStartPoint.Y;

                double newWidth = Math.Max(180, Math.Min(350, _resizeStartWidth + deltaX));
                double newHeight = Math.Max(120, Math.Min(300, _resizeStartHeight + deltaY));

                OpeningTrainerPanel.Width = newWidth;
                OpeningTrainerPanel.Height = newHeight;
                e.Handled = true;
            }
        }

        private void CloseOpening_Click(object sender, RoutedEventArgs e)
        {
            _openingTrainerEnabled = false;
            ChkOpeningTrainer.IsChecked = false;
            OpeningTrainerPanel.Visibility = Visibility.Collapsed;
        }

        #endregion

        #region Live Game Panel

        private void LiveGamePanel_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (!_editMode) return;
            _isDraggingLiveGame = true;
            _liveGameDragStart = e.GetPosition(this);
            _liveGameStartX = Canvas.GetLeft(LiveGamePanel);
            _liveGameStartY = Canvas.GetTop(LiveGamePanel);
            if (double.IsNaN(_liveGameStartX)) _liveGameStartX = 0;
            if (double.IsNaN(_liveGameStartY)) _liveGameStartY = 0;
            ((Border)sender).CaptureMouse();
            e.Handled = true;
        }

        private void LiveGamePanel_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (_isDraggingLiveGame)
            {
                _isDraggingLiveGame = false;
                ((Border)sender).ReleaseMouseCapture();
                double x = Canvas.GetLeft(LiveGamePanel);
                double y = Canvas.GetTop(LiveGamePanel);
                if (!double.IsNaN(x) && !double.IsNaN(y))
                {
                    _liveGamePanelX = x;
                    _liveGamePanelY = y;
                }
                SaveConfig(); // Auto-save
            }
        }

        private void LiveGamePanel_MouseMove(object sender, MouseEventArgs e)
        {
            if (_isDraggingLiveGame && e.LeftButton == MouseButtonState.Pressed)
            {
                Point currentPos = e.GetPosition(this);
                double deltaX = currentPos.X - _liveGameDragStart.X;
                double deltaY = currentPos.Y - _liveGameDragStart.Y;
                double newX = _liveGameStartX + deltaX;
                double newY = _liveGameStartY + deltaY;
                Canvas.SetLeft(LiveGamePanel, newX);
                Canvas.SetTop(LiveGamePanel, newY);
            }
        }

        private void CloseLiveGame_Click(object sender, RoutedEventArgs e)
        {
            LiveGamePanel.Visibility = Visibility.Collapsed;
        }

        private void ShowLiveGamePanel()
        {
            if (!_showLiveGame) return;

            LiveGamePanel.Visibility = Visibility.Visible;

            if (_liveGamePanelX.HasValue && _liveGamePanelY.HasValue)
            {
                Canvas.SetLeft(LiveGamePanel, _liveGamePanelX.Value);
                Canvas.SetTop(LiveGamePanel, _liveGamePanelY.Value);
            }
            else
            {
                // Default position - right side, below analysis panel
                double screenWidth = SystemParameters.PrimaryScreenWidth;
                Canvas.SetLeft(LiveGamePanel, screenWidth - 220);
                Canvas.SetTop(LiveGamePanel, 300);
            }
        }

        private void UpdateLiveMoveList()
        {
            LiveMoveList.Children.Clear();

            foreach (var move in _currentGameMoves)
            {
                var moveItem = CreateLiveMoveItem(move);
                LiveMoveList.Children.Add(moveItem);
            }

            // Update stats
            LiveMoveCount.Text = $"{_currentGameMoves.Count} moves";
            LiveBrilliantCount.Text = $"\U0001F48E {_currentGameBrilliantCount}";
            LiveBlunderCount.Text = $"?? {_currentGameBlunderCount}";

            // Auto-scroll to bottom
            LiveMoveScroller.ScrollToEnd();
        }

        private Border CreateLiveMoveItem(MoveRecord move)
        {
            var item = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(25, 255, 255, 255)),
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(6, 2, 6, 2),
                Margin = new Thickness(0, 0, 0, 1)
            };

            var stack = new StackPanel { Orientation = Orientation.Horizontal };

            // Move number
            var moveNum = new TextBlock
            {
                Text = $"{move.MoveNumber}.",
                Foreground = new SolidColorBrush(Color.FromRgb(100, 100, 100)),
                FontSize = 10,
                Width = 22
            };
            stack.Children.Add(moveNum);

            // Move notation
            var moveText = new TextBlock
            {
                Text = move.MoveNotation ?? move.MovePlayed ?? "?",
                Foreground = new SolidColorBrush(move.IsPlayerMove ? Colors.White : Color.FromRgb(170, 170, 170)),
                FontSize = 10,
                FontWeight = move.IsPlayerMove ? FontWeights.SemiBold : FontWeights.Normal
            };
            stack.Children.Add(moveText);

            // Move quality indicator
            string qualityIcon = "";
            Color qualityColor = Colors.White;
            switch (move.MoveQuality)
            {
                case "brilliant":
                    qualityIcon = " \U0001F48E";
                    qualityColor = Color.FromRgb(0, 206, 209);
                    break;
                case "best":
                    qualityIcon = " \u2713";
                    qualityColor = Color.FromRgb(34, 197, 94);
                    break;
                case "blunder":
                    qualityIcon = " ??";
                    qualityColor = Color.FromRgb(239, 68, 68);
                    break;
                case "mistake":
                    qualityIcon = " ?";
                    qualityColor = Color.FromRgb(249, 115, 22);
                    break;
                case "inaccuracy":
                    qualityIcon = " ?!";
                    qualityColor = Color.FromRgb(234, 179, 8);
                    break;
            }

            if (!string.IsNullOrEmpty(qualityIcon))
            {
                var qualityText = new TextBlock
                {
                    Text = qualityIcon,
                    Foreground = new SolidColorBrush(qualityColor),
                    FontSize = 10,
                    FontWeight = FontWeights.Bold
                };
                stack.Children.Add(qualityText);
            }

            item.Child = stack;
            return item;
        }

        #endregion

        #region Panel Size Controls

        private void AnalysisSizeMinus_Click(object sender, RoutedEventArgs e)
        {
            _analysisPanelWidth = Math.Max(MIN_PANEL_WIDTH, _analysisPanelWidth - PANEL_SIZE_STEP);
            UpdatePanelSizes();
        }

        private void AnalysisSizePlus_Click(object sender, RoutedEventArgs e)
        {
            _analysisPanelWidth = Math.Min(MAX_PANEL_WIDTH, _analysisPanelWidth + PANEL_SIZE_STEP);
            UpdatePanelSizes();
        }

        private void LiveGameSizeMinus_Click(object sender, RoutedEventArgs e)
        {
            _liveGamePanelWidth = Math.Max(MIN_PANEL_WIDTH, _liveGamePanelWidth - PANEL_SIZE_STEP);
            UpdatePanelSizes();
        }

        private void LiveGameSizePlus_Click(object sender, RoutedEventArgs e)
        {
            _liveGamePanelWidth = Math.Min(MAX_PANEL_WIDTH, _liveGamePanelWidth + PANEL_SIZE_STEP);
            UpdatePanelSizes();
        }

        private void ReplaySizeMinus_Click(object sender, RoutedEventArgs e)
        {
            _replayPanelWidth = Math.Max(MIN_PANEL_WIDTH, _replayPanelWidth - PANEL_SIZE_STEP);
            UpdatePanelSizes();
        }

        private void ReplaySizePlus_Click(object sender, RoutedEventArgs e)
        {
            _replayPanelWidth = Math.Min(MAX_PANEL_WIDTH, _replayPanelWidth + PANEL_SIZE_STEP);
            UpdatePanelSizes();
        }

        private void HistorySizeMinus_Click(object sender, RoutedEventArgs e)
        {
            _historyPanelWidth = Math.Max(MIN_PANEL_WIDTH, _historyPanelWidth - PANEL_SIZE_STEP);
            UpdatePanelSizes();
        }

        private void HistorySizePlus_Click(object sender, RoutedEventArgs e)
        {
            _historyPanelWidth = Math.Min(MAX_PANEL_WIDTH, _historyPanelWidth + PANEL_SIZE_STEP);
            UpdatePanelSizes();
        }

        private void UpdatePanelSizes()
        {
            // Apply widths
            AnalysisPanel.Width = _analysisPanelWidth;
            LiveGamePanel.Width = _liveGamePanelWidth;
            ReplayPanel.Width = _replayPanelWidth;
            HistoryPanel.Width = _historyPanelWidth;
            // Apply heights
            AnalysisPanel.Height = _analysisPanelHeight;
            LiveGamePanel.Height = _liveGamePanelHeight;
            ReplayPanel.Height = _replayPanelHeight;
            HistoryPanel.Height = _historyPanelHeight;
            // Eval bar
            EvalBarBorder.Width = _evalBarWidth;
            EvalBarBorder.Height = _evalBarHeight;
            // Settings
            SettingsMenu.Width = _settingsWidth;
            SettingsMenu.Height = _settingsHeight;
            // Opening panel
            OpeningTrainerPanel.Width = _openingPanelWidth;
            OpeningTrainerPanel.Height = _openingPanelHeight;
        }

        #endregion

        #region Panel Resize Handlers

        // Settings Panel Resize
        private void SettingsResize_MouseDown(object sender, MouseButtonEventArgs e)
        {
            _isResizingSettings = true;
            _resizeStartPoint = e.GetPosition(this);
            _resizeStartWidth = SettingsMenu.ActualWidth;
            _resizeStartHeight = SettingsMenu.ActualHeight;
            ((Border)sender).CaptureMouse();
            e.Handled = true;
        }

        private void SettingsResize_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (_isResizingSettings)
            {
                _isResizingSettings = false;
                ((Border)sender).ReleaseMouseCapture();
                _settingsWidth = SettingsMenu.Width;
                _settingsHeight = SettingsMenu.Height;
                SaveConfig(); // Auto-save
            }
        }

        private void SettingsResize_MouseMove(object sender, MouseEventArgs e)
        {
            if (_isResizingSettings && e.LeftButton == MouseButtonState.Pressed)
            {
                Point currentPos = e.GetPosition(this);
                double deltaX = currentPos.X - _resizeStartPoint.X;
                double deltaY = currentPos.Y - _resizeStartPoint.Y;

                double newWidth = Math.Max(200, Math.Min(400, _resizeStartWidth + deltaX));
                double newHeight = Math.Max(200, Math.Min(800, _resizeStartHeight + deltaY));

                SettingsMenu.Width = newWidth;
                SettingsMenu.Height = newHeight;
                e.Handled = true;
            }
        }

        // Settings Panel Edge Resize (Windows-style)
        private void SettingsEdgeResize_MouseDown(object sender, MouseButtonEventArgs e)
        {
            var border = sender as Border;
            if (border == null) return;

            _isResizingSettings = true;
            _resizeEdge = border.Tag?.ToString() ?? "BottomRight";
            _resizeStartPoint = e.GetPosition(this);
            _resizeStartWidth = SettingsMenu.ActualWidth;
            _resizeStartHeight = SettingsMenu.ActualHeight;
            _resizeStartLeft = Canvas.GetLeft(SettingsMenu);
            _resizeStartTop = Canvas.GetTop(SettingsMenu);
            if (double.IsNaN(_resizeStartLeft)) _resizeStartLeft = 0;
            if (double.IsNaN(_resizeStartTop)) _resizeStartTop = 0;
            border.CaptureMouse();
            e.Handled = true;
        }

        private void SettingsEdgeResize_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (_isResizingSettings)
            {
                _isResizingSettings = false;
                _resizeEdge = "";
                ((Border)sender).ReleaseMouseCapture();
                _settingsWidth = SettingsMenu.Width;
                _settingsHeight = SettingsMenu.Height;
                SaveConfig(); // Auto-save
            }
        }

        private void SettingsEdgeResize_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_isResizingSettings || e.LeftButton != MouseButtonState.Pressed) return;

            Point currentPos = e.GetPosition(this);
            double deltaX = currentPos.X - _resizeStartPoint.X;
            double deltaY = currentPos.Y - _resizeStartPoint.Y;

            double newWidth = _resizeStartWidth;
            double newHeight = _resizeStartHeight;
            double newLeft = _resizeStartLeft;
            double newTop = _resizeStartTop;

            // Handle horizontal resize
            if (_resizeEdge.Contains("Left"))
            {
                newWidth = Math.Max(200, Math.Min(400, _resizeStartWidth - deltaX));
                newLeft = _resizeStartLeft + (_resizeStartWidth - newWidth);
            }
            else if (_resizeEdge.Contains("Right"))
            {
                newWidth = Math.Max(200, Math.Min(400, _resizeStartWidth + deltaX));
            }

            // Handle vertical resize
            if (_resizeEdge.Contains("Top"))
            {
                newHeight = Math.Max(200, Math.Min(800, _resizeStartHeight - deltaY));
                newTop = _resizeStartTop + (_resizeStartHeight - newHeight);
            }
            else if (_resizeEdge.Contains("Bottom"))
            {
                newHeight = Math.Max(200, Math.Min(800, _resizeStartHeight + deltaY));
            }

            SettingsMenu.Width = newWidth;
            SettingsMenu.Height = newHeight;
            Canvas.SetLeft(SettingsMenu, newLeft);
            Canvas.SetTop(SettingsMenu, newTop);
            e.Handled = true;
        }

        // Eval Bar Resize (horizontal + vertical)
        private void EvalResize_MouseDown(object sender, MouseButtonEventArgs e)
        {
            _isResizingEval = true;
            _resizeStartPoint = e.GetPosition(this);
            _resizeStartWidth = EvalBarBorder.ActualWidth;
            _resizeStartHeight = EvalBarBorder.ActualHeight;
            ((Border)sender).CaptureMouse();
            e.Handled = true;
        }

        private void EvalResize_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (_isResizingEval)
            {
                _isResizingEval = false;
                ((Border)sender).ReleaseMouseCapture();
                _evalBarWidth = EvalBarBorder.Width;
                _evalBarHeight = EvalBarBorder.Height;
                SaveConfig(); // Auto-save
            }
        }

        private void EvalResize_MouseMove(object sender, MouseEventArgs e)
        {
            if (_isResizingEval && e.LeftButton == MouseButtonState.Pressed)
            {
                Point currentPos = e.GetPosition(this);
                double deltaX = currentPos.X - _resizeStartPoint.X;
                double deltaY = currentPos.Y - _resizeStartPoint.Y;

                double newWidth = Math.Max(28, Math.Min(50, _resizeStartWidth + deltaX));
                double newHeight = Math.Max(200, Math.Min(800, _resizeStartHeight + deltaY));

                EvalBarBorder.Width = newWidth;
                EvalBarBorder.Height = newHeight;
                e.Handled = true;
            }
        }

        // Analysis Panel Resize (horizontal + vertical)
        private void AnalysisResize_MouseDown(object sender, MouseButtonEventArgs e)
        {
            _isResizingAnalysis = true;
            _resizeStartPoint = e.GetPosition(this);
            _resizeStartWidth = AnalysisPanel.ActualWidth;
            _resizeStartHeight = AnalysisPanel.ActualHeight;
            ((Border)sender).CaptureMouse();
            e.Handled = true;
        }

        private void AnalysisResize_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (_isResizingAnalysis)
            {
                _isResizingAnalysis = false;
                ((Border)sender).ReleaseMouseCapture();
                _analysisPanelWidth = AnalysisPanel.Width;
                _analysisPanelHeight = AnalysisPanel.Height;
                SaveConfig(); // Auto-save
            }
        }

        private void AnalysisResize_MouseMove(object sender, MouseEventArgs e)
        {
            if (_isResizingAnalysis && e.LeftButton == MouseButtonState.Pressed)
            {
                Point currentPos = e.GetPosition(this);
                double deltaX = currentPos.X - _resizeStartPoint.X;
                double deltaY = currentPos.Y - _resizeStartPoint.Y;

                double newWidth = Math.Max(150, Math.Min(400, _resizeStartWidth + deltaX));
                double newHeight = Math.Max(150, Math.Min(500, _resizeStartHeight + deltaY));

                AnalysisPanel.Width = newWidth;
                AnalysisPanel.Height = newHeight;
                e.Handled = true;
            }
        }

        // Live Game Panel Resize (horizontal + vertical)
        private void LiveGameResize_MouseDown(object sender, MouseButtonEventArgs e)
        {
            _isResizingLiveGame = true;
            _resizeStartPoint = e.GetPosition(this);
            _resizeStartWidth = LiveGamePanel.ActualWidth;
            _resizeStartHeight = LiveGamePanel.ActualHeight;
            ((Border)sender).CaptureMouse();
            e.Handled = true;
        }

        private void LiveGameResize_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (_isResizingLiveGame)
            {
                _isResizingLiveGame = false;
                ((Border)sender).ReleaseMouseCapture();
                _liveGamePanelWidth = LiveGamePanel.Width;
                _liveGamePanelHeight = LiveGamePanel.Height;
                SaveConfig(); // Auto-save
            }
        }

        private void LiveGameResize_MouseMove(object sender, MouseEventArgs e)
        {
            if (_isResizingLiveGame && e.LeftButton == MouseButtonState.Pressed)
            {
                Point currentPos = e.GetPosition(this);
                double deltaX = currentPos.X - _resizeStartPoint.X;
                double deltaY = currentPos.Y - _resizeStartPoint.Y;

                double newWidth = Math.Max(140, Math.Min(350, _resizeStartWidth + deltaX));
                double newHeight = Math.Max(100, Math.Min(400, _resizeStartHeight + deltaY));

                LiveGamePanel.Width = newWidth;
                LiveGamePanel.Height = newHeight;
                e.Handled = true;
            }
        }

        // History Panel Resize
        private void HistoryResize_MouseDown(object sender, MouseButtonEventArgs e)
        {
            _isResizingHistory = true;
            _resizeStartPoint = e.GetPosition(this);
            _resizeStartWidth = HistoryPanel.ActualWidth;
            _resizeStartHeight = HistoryPanel.ActualHeight;
            ((Border)sender).CaptureMouse();
            e.Handled = true;
        }

        private void HistoryResize_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (_isResizingHistory)
            {
                _isResizingHistory = false;
                ((Border)sender).ReleaseMouseCapture();
                _historyPanelWidth = HistoryPanel.Width;
                _historyPanelHeight = HistoryPanel.Height;
                SaveConfig(); // Auto-save
            }
        }

        private void HistoryResize_MouseMove(object sender, MouseEventArgs e)
        {
            if (_isResizingHistory && e.LeftButton == MouseButtonState.Pressed)
            {
                Point currentPos = e.GetPosition(this);
                double deltaX = currentPos.X - _resizeStartPoint.X;
                double deltaY = currentPos.Y - _resizeStartPoint.Y;

                double newWidth = Math.Max(280, Math.Min(600, _resizeStartWidth + deltaX));
                double newHeight = Math.Max(300, Math.Min(700, _resizeStartHeight + deltaY));

                HistoryPanel.Width = newWidth;
                HistoryPanel.Height = newHeight;
                e.Handled = true;
            }
        }

        // Replay Panel Resize (horizontal + vertical)
        private void ReplayResize_MouseDown(object sender, MouseButtonEventArgs e)
        {
            _isResizingReplay = true;
            _resizeStartPoint = e.GetPosition(this);
            _resizeStartWidth = ReplayPanel.ActualWidth;
            _resizeStartHeight = ReplayPanel.ActualHeight;
            ((Border)sender).CaptureMouse();
            e.Handled = true;
        }

        private void ReplayResize_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (_isResizingReplay)
            {
                _isResizingReplay = false;
                ((Border)sender).ReleaseMouseCapture();
                _replayPanelWidth = ReplayPanel.Width;
                _replayPanelHeight = ReplayPanel.Height;
                SaveConfig(); // Auto-save
            }
        }

        private void ReplayResize_MouseMove(object sender, MouseEventArgs e)
        {
            if (_isResizingReplay && e.LeftButton == MouseButtonState.Pressed)
            {
                Point currentPos = e.GetPosition(this);
                double deltaX = currentPos.X - _resizeStartPoint.X;
                double deltaY = currentPos.Y - _resizeStartPoint.Y;

                double newWidth = Math.Max(180, Math.Min(400, _resizeStartWidth + deltaX));
                double newHeight = Math.Max(150, Math.Min(450, _resizeStartHeight + deltaY));

                ReplayPanel.Width = newWidth;
                ReplayPanel.Height = newHeight;
                e.Handled = true;
            }
        }

        #endregion

        private void LoadGameHistoryList()
        {
            if (_gameDb == null) return;

            var games = _gameDb.GetAllGames();
            GameListPanel.Children.Clear();

            if (games.Count == 0)
            {
                GameListPanel.Children.Add(new TextBlock
                {
                    Text = "No games recorded yet.\nPlay a game to start tracking!",
                    Foreground = new SolidColorBrush(Color.FromRgb(85, 85, 85)),
                    FontSize = 12,
                    TextAlignment = TextAlignment.Center,
                    Margin = new Thickness(0, 50, 0, 0)
                });
            }
            else
            {
                int totalBrilliants = 0, totalBlunders = 0;

                foreach (var game in games.Take(50))  // Show last 50 games
                {
                    var gameItem = CreateGameListItem(game);
                    GameListPanel.Children.Add(gameItem);
                    totalBrilliants += game.BrilliantCount;
                    totalBlunders += game.BlunderCount;
                }

                TotalGamesText.Text = games.Count.ToString();
                TotalBrilliantsText.Text = totalBrilliants.ToString();
                TotalBlundersText.Text = totalBlunders.ToString();
                HistorySubtitle.Text = $"{games.Count} games recorded";
            }

            // Update the stats text in settings
            HistoryStatsText.Text = $"{games.Count} games recorded";
        }

        private Border CreateGameListItem(GameRecord game)
        {
            var item = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12, 10, 12, 10),
                Margin = new Thickness(0, 0, 0, 6),
                Cursor = Cursors.Hand,
                Tag = game.Id
            };

            item.MouseEnter += (s, e) => item.Background = new SolidColorBrush(Color.FromArgb(60, 255, 255, 255));
            item.MouseLeave += (s, e) => item.Background = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255));
            item.MouseLeftButtonDown += GameItem_Click;

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // Left side - game info
            var leftStack = new StackPanel();

            var dateText = new TextBlock
            {
                Text = game.GameDate.ToString("MMM dd, yyyy HH:mm"),
                Foreground = Brushes.White,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold
            };
            leftStack.Children.Add(dateText);

            var infoStack = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 0) };

            // Color indicator
            var colorDot = new Ellipse
            {
                Width = 10,
                Height = 10,
                Fill = game.PlayerColor == "white" ? Brushes.White : new SolidColorBrush(Color.FromRgb(40, 40, 40)),
                Stroke = new SolidColorBrush(Color.FromRgb(100, 100, 100)),
                StrokeThickness = 1,
                Margin = new Thickness(0, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            infoStack.Children.Add(colorDot);

            var movesText = new TextBlock
            {
                Text = $"{game.TotalMoves} moves",
                Foreground = new SolidColorBrush(Color.FromRgb(150, 150, 150)),
                FontSize = 11
            };
            infoStack.Children.Add(movesText);

            if (!string.IsNullOrEmpty(game.OpeningName))
            {
                infoStack.Children.Add(new TextBlock
                {
                    Text = $" • {game.OpeningName}",
                    Foreground = new SolidColorBrush(Color.FromRgb(168, 85, 247)),
                    FontSize = 11
                });
            }

            leftStack.Children.Add(infoStack);
            Grid.SetColumn(leftStack, 0);
            grid.Children.Add(leftStack);

            // Right side - stats
            var rightStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            if (game.BrilliantCount > 0)
            {
                rightStack.Children.Add(new Border
                {
                    Background = new SolidColorBrush(Color.FromArgb(80, 0, 206, 209)),
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(6, 2, 6, 2),
                    Margin = new Thickness(0, 0, 4, 0),
                    Child = new TextBlock
                    {
                        Text = $"💎 {game.BrilliantCount}",
                        Foreground = new SolidColorBrush(Color.FromRgb(0, 206, 209)),
                        FontSize = 10,
                        FontWeight = FontWeights.Bold
                    }
                });
            }

            if (game.BlunderCount > 0)
            {
                rightStack.Children.Add(new Border
                {
                    Background = new SolidColorBrush(Color.FromArgb(80, 239, 68, 68)),
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(6, 2, 6, 2),
                    Child = new TextBlock
                    {
                        Text = $"❌ {game.BlunderCount}",
                        Foreground = new SolidColorBrush(Color.FromRgb(239, 68, 68)),
                        FontSize = 10,
                        FontWeight = FontWeights.Bold
                    }
                });
            }

            Grid.SetColumn(rightStack, 1);
            grid.Children.Add(rightStack);

            item.Child = grid;
            return item;
        }

        private void GameItem_Click(object sender, MouseButtonEventArgs e)
        {
            if (sender is Border border && border.Tag is int gameId)
            {
                LoadGameReplay(gameId);
            }
        }

        private void LoadGameReplay(int gameId)
        {
            if (_gameDb == null) return;

            var game = _gameDb.GetGameById(gameId);
            if (game == null) return;

            _replayGame = game;
            _replayMoves = _gameDb.GetMovesForGame(gameId);
            _replayMoveIndex = 0;
            _isReplayMode = true;

            // Update replay panel header
            ReplayGameTitle.Text = $"Game #{game.Id}";
            ReplayGameDate.Text = game.GameDate.ToString("MMMM dd, yyyy HH:mm");

            // Build move list
            ReplayMoveList.Children.Clear();
            for (int i = 0; i < _replayMoves.Count; i++)
            {
                var move = _replayMoves[i];
                var moveItem = CreateMoveListItem(move, i);
                ReplayMoveList.Children.Add(moveItem);
            }

            // Show replay panel, hide history panel
            HistoryPanel.Visibility = Visibility.Collapsed;
            ReplayPanel.Visibility = Visibility.Visible;

            // Use saved position or default
            if (_replayPanelX.HasValue && _replayPanelY.HasValue)
            {
                Canvas.SetLeft(ReplayPanel, _replayPanelX.Value);
                Canvas.SetTop(ReplayPanel, _replayPanelY.Value);
            }
            else
            {
                double screenWidth = SystemParameters.PrimaryScreenWidth;
                Canvas.SetLeft(ReplayPanel, screenWidth - 320);
                Canvas.SetTop(ReplayPanel, 50);
            }

            // Show first position
            UpdateReplayPosition();
        }

        private Border CreateMoveListItem(MoveRecord move, int index)
        {
            var item = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(30, 255, 255, 255)),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(8, 4, 8, 4),
                Margin = new Thickness(0, 0, 0, 2),
                Cursor = Cursors.Hand,
                Tag = index
            };

            item.MouseLeftButtonDown += (s, e) =>
            {
                _replayMoveIndex = index;
                UpdateReplayPosition();
            };

            var stack = new StackPanel { Orientation = Orientation.Horizontal };

            // Move number
            var moveNumText = new TextBlock
            {
                Text = $"{move.MoveNumber}.",
                Foreground = new SolidColorBrush(Color.FromRgb(120, 120, 120)),
                FontSize = 11,
                Width = 25
            };
            stack.Children.Add(moveNumText);

            // Move notation
            var moveText = new TextBlock
            {
                Text = move.MoveNotation ?? move.MovePlayed ?? "",
                Foreground = Brushes.White,
                FontSize = 11,
                FontWeight = move.IsPlayerMove ? FontWeights.Bold : FontWeights.Normal,
                Width = 60
            };
            stack.Children.Add(moveText);

            // Quality badge
            if (!string.IsNullOrEmpty(move.MoveQuality))
            {
                string badgeText = move.MoveQuality switch
                {
                    "brilliant" => "💎",
                    "best" => "✓",
                    "good" => "",
                    "inaccuracy" => "?!",
                    "mistake" => "?",
                    "blunder" => "??",
                    _ => ""
                };

                Color badgeColor = move.MoveQuality switch
                {
                    "brilliant" => Color.FromRgb(0, 206, 209),
                    "best" => Color.FromRgb(34, 197, 94),
                    "inaccuracy" => Color.FromRgb(234, 179, 8),
                    "mistake" => Color.FromRgb(249, 115, 22),
                    "blunder" => Color.FromRgb(239, 68, 68),
                    _ => Colors.Gray
                };

                if (!string.IsNullOrEmpty(badgeText))
                {
                    stack.Children.Add(new TextBlock
                    {
                        Text = badgeText,
                        Foreground = new SolidColorBrush(badgeColor),
                        FontSize = 11,
                        Margin = new Thickness(4, 0, 0, 0)
                    });
                }
            }

            // Eval
            if (move.IsMate)
            {
                stack.Children.Add(new TextBlock
                {
                    Text = $"M{Math.Abs(move.MateIn)}",
                    Foreground = new SolidColorBrush(Color.FromRgb(239, 68, 68)),
                    FontSize = 10,
                    Margin = new Thickness(8, 0, 0, 0)
                });
            }
            else if (move.EngineScore != 0)
            {
                double eval = move.EngineScore / 100.0;
                stack.Children.Add(new TextBlock
                {
                    Text = eval > 0 ? $"+{eval:F1}" : $"{eval:F1}",
                    Foreground = new SolidColorBrush(eval >= 0 ? Color.FromRgb(34, 197, 94) : Color.FromRgb(239, 68, 68)),
                    FontSize = 10,
                    Margin = new Thickness(8, 0, 0, 0)
                });
            }

            item.Child = stack;
            return item;
        }

        private void UpdateReplayPosition()
        {
            if (_replayMoves.Count == 0) return;

            // Update move counter
            ReplayMoveNumber.Text = $"Move {_replayMoveIndex + 1}/{_replayMoves.Count}";

            // Highlight current move in list
            for (int i = 0; i < ReplayMoveList.Children.Count; i++)
            {
                if (ReplayMoveList.Children[i] is Border border)
                {
                    border.Background = new SolidColorBrush(i == _replayMoveIndex
                        ? Color.FromArgb(80, 74, 144, 217)
                        : Color.FromArgb(30, 255, 255, 255));
                }
            }

            // Get current move and draw arrows
            var currentMove = _replayMoves[_replayMoveIndex];
            DrawReplayArrows(currentMove);
        }

        private void DrawReplayArrows(MoveRecord move)
        {
            ArrowCanvas.Children.Clear();

            if (string.IsNullOrEmpty(move.TopMovesJson))
            {
                // Just draw the played move as an arrow
                if (!string.IsNullOrEmpty(move.MovePlayed) && move.MovePlayed.Length >= 4)
                {
                    DrawSingleArrow(move.MovePlayed, 0);
                }
                return;
            }

            try
            {
                var topMoves = System.Text.Json.JsonSerializer.Deserialize<List<TopMoveInfo>>(move.TopMovesJson);
                if (topMoves != null)
                {
                    for (int i = 0; i < Math.Min(topMoves.Count, 3); i++)
                    {
                        DrawSingleArrow(topMoves[i].Move, i);
                    }
                }
            }
            catch
            {
                // If deserialization fails, draw the best move only
                if (!string.IsNullOrEmpty(move.BestMove))
                {
                    DrawSingleArrow(move.BestMove, 0);
                }
            }
        }

        private class TopMoveInfo
        {
            public string Move { get; set; } = "";
            public int Score { get; set; }
            public bool IsMate { get; set; }
            public int MateIn { get; set; }
        }

        private void DrawSingleArrow(string move, int colorIndex)
        {
            if (move.Length < 4 || _boardWidth <= 0) return;

            double squareSize = _boardWidth / 8;
            int fromCol = move[0] - 'a';
            int fromRow = move[1] - '1';
            int toCol = move[2] - 'a';
            int toRow = move[3] - '1';

            if (_isFlipped)
            {
                fromCol = 7 - fromCol;
                fromRow = 7 - fromRow;
                toCol = 7 - toCol;
                toRow = 7 - toRow;
            }

            double x1 = _boardX + (fromCol + 0.5) * squareSize;
            double y1 = _boardY + (7 - fromRow + 0.5) * squareSize;
            double x2 = _boardX + (toCol + 0.5) * squareSize;
            double y2 = _boardY + (7 - toRow + 0.5) * squareSize;

            double thickness = squareSize * 0.25;
            DrawModernArrow(x1, y1, x2, y2, colorIndex, thickness);
        }

        private void CloseReplay_Click(object sender, RoutedEventArgs e)
        {
            // Save position before closing
            double x = Canvas.GetLeft(ReplayPanel);
            double y = Canvas.GetTop(ReplayPanel);
            if (!double.IsNaN(x) && !double.IsNaN(y))
            {
                _replayPanelX = x;
                _replayPanelY = y;
            }

            _isReplayMode = false;
            _replayGame = null;
            _replayMoves.Clear();
            _replayMoveIndex = 0;
            ReplayPanel.Visibility = Visibility.Collapsed;
            ArrowCanvas.Children.Clear();
        }

        private void PrevMove_Click(object sender, RoutedEventArgs e)
        {
            if (_replayMoveIndex > 0)
            {
                _replayMoveIndex--;
                UpdateReplayPosition();
            }
        }

        private void NextMove_Click(object sender, RoutedEventArgs e)
        {
            if (_replayMoveIndex < _replayMoves.Count - 1)
            {
                _replayMoveIndex++;
                UpdateReplayPosition();
            }
        }

        private void FirstMove_Click(object sender, RoutedEventArgs e)
        {
            _replayMoveIndex = 0;
            UpdateReplayPosition();
        }

        private void LastMove_Click(object sender, RoutedEventArgs e)
        {
            if (_replayMoves.Count > 0)
            {
                _replayMoveIndex = _replayMoves.Count - 1;
                UpdateReplayPosition();
            }
        }

        #endregion

        private void EditMode_Changed(object sender, RoutedEventArgs e)
        {
            _editMode = ChkEditMode.IsChecked ?? false;
            UpdateEditModeVisuals();
            Log($"Edit mode: {(_editMode ? "ON" : "OFF")}");

            // Hide settings menu when entering drag mode
            if (_editMode && _settingsOpen)
            {
                // Save settings position before hiding
                double settingsX = Canvas.GetLeft(SettingsMenu);
                double settingsY = Canvas.GetTop(SettingsMenu);
                if (!double.IsNaN(settingsX) && !double.IsNaN(settingsY))
                {
                    _settingsMenuX = settingsX;
                    _settingsMenuY = settingsY;
                }
                SettingsMenu.Visibility = Visibility.Collapsed;
                _settingsOpen = false;
                Log("Settings hidden for drag mode");
            }
        }

        private void UpdateEditModeVisuals()
        {
            var visibility = _editMode ? Visibility.Visible : Visibility.Collapsed;
            EvalBarDragIndicator.Visibility = visibility;
            StatusDragIndicator.Visibility = visibility;
            AnalysisDragIndicator.Visibility = visibility;
            EditModeBanner.Visibility = visibility;

            if (_editMode)
            {
                double screenWidth = SystemParameters.PrimaryScreenWidth;
                Canvas.SetLeft(EditModeBanner, (screenWidth - 350) / 2);
                Canvas.SetTop(EditModeBanner, 10);
            }

            EvalBarBorder.Cursor = _editMode ? Cursors.SizeAll : Cursors.Arrow;
            StatusBorder.Cursor = _editMode ? Cursors.SizeAll : Cursors.Arrow;
            AnalysisPanel.Cursor = _editMode ? Cursors.SizeAll : Cursors.Arrow;

            // Update cursors for panels with custom drag handlers
            LiveGameHeader.Cursor = _editMode ? Cursors.SizeAll : Cursors.Arrow;
            HistoryHeader.Cursor = _editMode ? Cursors.SizeAll : Cursors.Arrow;
            ReplayHeader.Cursor = _editMode ? Cursors.SizeAll : Cursors.Arrow;
            OpeningHeader.Cursor = _editMode ? Cursors.SizeAll : Cursors.Arrow;
        }

        private void DoneEditing_Click(object sender, RoutedEventArgs e)
        {
            _editMode = false;
            ChkEditMode.IsChecked = false;
            UpdateEditModeVisuals();
            SaveConfig(); // Auto-save positions
            Log("Edit mode: OFF (done button)");

            // Reopen settings menu
            if (!_settingsOpen)
            {
                _settingsOpen = true;
                MakeClickable();
                SettingsMenu.Visibility = Visibility.Visible;

                if (_settingsMenuX.HasValue && _settingsMenuY.HasValue)
                {
                    Canvas.SetLeft(SettingsMenu, _settingsMenuX.Value);
                    Canvas.SetTop(SettingsMenu, _settingsMenuY.Value);
                }
                else
                {
                    double screenWidth = SystemParameters.PrimaryScreenWidth;
                    double screenHeight = SystemParameters.PrimaryScreenHeight;
                    Canvas.SetLeft(SettingsMenu, (screenWidth - 280) / 2);
                    Canvas.SetTop(SettingsMenu, (screenHeight - 500) / 2);
                }
                Log("Settings reopened after drag mode");
            }
        }

        private void ResetPositions_Click(object sender, RoutedEventArgs e)
        {
            _evalBarX = null;
            _evalBarY = null;
            _statusX = null;
            _statusY = null;
            _analysisX = null;
            _analysisY = null;
            _openingTrainerX = null;
            _openingTrainerY = null;
            PositionUI();
            SaveConfig();
            Log("UI positions reset to default");
        }

        private void Draggable_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (!_editMode) return;

            var element = sender as FrameworkElement;
            if (element == null) return;

            _isDragging = true;
            _draggedElement = element;
            _dragStartPos = e.GetPosition(this);
            _elementStartX = Canvas.GetLeft(element);
            _elementStartY = Canvas.GetTop(element);

            if (double.IsNaN(_elementStartX)) _elementStartX = 0;
            if (double.IsNaN(_elementStartY)) _elementStartY = 0;

            element.CaptureMouse();
            e.Handled = true;
        }

        private void Draggable_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_isDragging || _draggedElement == null) return;

            var currentPos = e.GetPosition(this);
            double deltaX = currentPos.X - _dragStartPos.X;
            double deltaY = currentPos.Y - _dragStartPos.Y;

            double newX = _elementStartX + deltaX;
            double newY = _elementStartY + deltaY;

            double screenWidth = SystemParameters.PrimaryScreenWidth;
            double screenHeight = SystemParameters.PrimaryScreenHeight;
            newX = Math.Max(0, Math.Min(newX, screenWidth - _draggedElement.ActualWidth));
            newY = Math.Max(0, Math.Min(newY, screenHeight - _draggedElement.ActualHeight));

            Canvas.SetLeft(_draggedElement, newX);
            Canvas.SetTop(_draggedElement, newY);
        }

        private void Draggable_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (!_isDragging || _draggedElement == null) return;

            double x = Canvas.GetLeft(_draggedElement);
            double y = Canvas.GetTop(_draggedElement);

            string tag = _draggedElement.Tag?.ToString() ?? "";
            switch (tag)
            {
                case "EvalBar":
                    _evalBarX = x;
                    _evalBarY = y;
                    break;
                case "Status":
                    _statusX = x;
                    _statusY = y;
                    break;
                case "Analysis":
                    _analysisX = x;
                    _analysisY = y;
                    break;
                case "OpeningTrainer":
                    _openingTrainerX = x;
                    _openingTrainerY = y;
                    break;
            }

            _draggedElement.ReleaseMouseCapture();
            _isDragging = false;
            _draggedElement = null;
        }

        // Settings menu drag - always enabled (doesn't require edit mode)
        private bool _isDraggingSettings = false;
        private Point _settingsDragStart;
        private double _settingsStartX, _settingsStartY;

        private void SettingsMenu_MouseDown(object sender, MouseButtonEventArgs e)
        {
            _isDraggingSettings = true;
            _settingsDragStart = e.GetPosition(this);
            _settingsStartX = Canvas.GetLeft(SettingsMenu);
            _settingsStartY = Canvas.GetTop(SettingsMenu);

            if (double.IsNaN(_settingsStartX)) _settingsStartX = 0;
            if (double.IsNaN(_settingsStartY)) _settingsStartY = 0;

            SettingsMenu.CaptureMouse();
            e.Handled = true;
        }

        private void SettingsMenu_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_isDraggingSettings) return;

            var currentPos = e.GetPosition(this);
            double deltaX = currentPos.X - _settingsDragStart.X;
            double deltaY = currentPos.Y - _settingsDragStart.Y;

            double newX = _settingsStartX + deltaX;
            double newY = _settingsStartY + deltaY;

            double screenWidth = SystemParameters.PrimaryScreenWidth;
            double screenHeight = SystemParameters.PrimaryScreenHeight;
            newX = Math.Max(0, Math.Min(newX, screenWidth - SettingsMenu.ActualWidth));
            newY = Math.Max(0, Math.Min(newY, screenHeight - SettingsMenu.ActualHeight));

            Canvas.SetLeft(SettingsMenu, newX);
            Canvas.SetTop(SettingsMenu, newY);
        }

        private void SettingsMenu_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (!_isDraggingSettings) return;

            SettingsMenu.ReleaseMouseCapture();
            _isDraggingSettings = false;

            // Save the new position
            double settingsX = Canvas.GetLeft(SettingsMenu);
            double settingsY = Canvas.GetTop(SettingsMenu);
            if (!double.IsNaN(settingsX) && !double.IsNaN(settingsY))
            {
                _settingsMenuX = settingsX;
                _settingsMenuY = settingsY;
            }
            SaveConfig(); // Auto-save
        }

        private void PopulateOpeningsCombo()
        {
            CmbOpening.Items.Clear();
            CmbOpening.Items.Add("-- Select Opening --");

            // Add white openings
            CmbOpening.Items.Add("═══ WHITE OPENINGS ═══");
            foreach (var opening in OpeningsDatabase.Openings.Where(o => o.ForWhite))
            {
                CmbOpening.Items.Add(opening.Name);
            }

            // Add black openings
            CmbOpening.Items.Add("═══ BLACK OPENINGS ═══");
            foreach (var opening in OpeningsDatabase.Openings.Where(o => !o.ForWhite))
            {
                CmbOpening.Items.Add(opening.Name);
            }

            CmbOpening.SelectedIndex = 0;
        }

        private void OpeningTrainer_Changed(object sender, RoutedEventArgs e)
        {
            _openingTrainerEnabled = ChkOpeningTrainer.IsChecked ?? false;
            CmbOpening.IsEnabled = _openingTrainerEnabled;

            if (!_openingTrainerEnabled)
            {
                _selectedOpening = null;
                _openingMoveIndex = 0;
            }

            UpdateOpeningTrainerDisplay();
            Log($"Opening trainer: {(_openingTrainerEnabled ? "ON" : "OFF")}");
            SaveConfig(); // Auto-save
        }

        private void Opening_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (CmbOpening.SelectedItem == null) return;

            string selectedName = CmbOpening.SelectedItem.ToString() ?? "";

            // Ignore header items
            if (selectedName.StartsWith("═") || selectedName.StartsWith("--"))
            {
                _selectedOpening = null;
                UpdateOpeningTrainerDisplay();
                return;
            }

            _selectedOpening = OpeningsDatabase.Openings.Find(o => o.Name == selectedName);
            _openingMoveIndex = 0;  // Reset progress when changing opening
            _openingDeviated = false;  // Reset deviation flag

            if (_selectedOpening != null)
            {
                Log($"Selected opening: {_selectedOpening.Name} ({_selectedOpening.Eco})");

                // If it's a black opening and it's currently black's turn,
                // skip white's first move since it already happened
                if (!_selectedOpening.ForWhite && !_isWhiteTurn && _openingMoveIndex == 0)
                {
                    _openingMoveIndex = 1;  // Skip to black's first response
                    Log("Auto-advanced to move 1 (black opening, white already moved)");
                }

                // Similarly for white opening when it's white's turn after black moved
                if (_selectedOpening.ForWhite && _isWhiteTurn && !string.IsNullOrEmpty(_currentFen))
                {
                    // Check if we're past the starting position (a game is in progress)
                    string fenBoard = _currentFen.Split(' ')[0];
                    if (fenBoard != "rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR")
                    {
                        // Game has started, try to match current position with opening
                        Log("White opening selected mid-game, checking position match");
                    }
                }
            }

            UpdateOpeningTrainerDisplay();
            SaveConfig(); // Auto-save
        }

        #endregion

        #region HTTP Server

        private void StartHttpServer()
        {
            _cts = new CancellationTokenSource();
            _httpListener = new HttpListener();
            _httpListener.Prefixes.Add("http://localhost:5555/");

            try
            {
                _httpListener.Start();
                Task.Run(() => ListenLoop(_cts.Token));
                UpdateStatus("Ready");
                Log("HTTP server started");
            }
            catch (HttpListenerException ex) when (ex.ErrorCode == 183)
            {
                Log("Port 5555 in use - killing existing overlay...");
                KillExistingOverlay();

                try
                {
                    Thread.Sleep(500);
                    _httpListener = new HttpListener();
                    _httpListener.Prefixes.Add("http://localhost:5555/");
                    _httpListener.Start();
                    Task.Run(() => ListenLoop(_cts.Token));
                    UpdateStatus("Ready");
                    Log("HTTP server started (after kill)");
                }
                catch (Exception retryEx)
                {
                    UpdateStatus("Port error!");
                    Log($"HTTP retry error: {retryEx.Message}");
                }
            }
            catch (Exception ex)
            {
                UpdateStatus($"Error: {ex.Message}");
                Log($"HTTP error: {ex.Message}");
            }
        }

        private void KillExistingOverlay()
        {
            try
            {
                var currentPid = Process.GetCurrentProcess().Id;
                var overlays = Process.GetProcessesByName("ChessOverlay");
                foreach (var p in overlays)
                {
                    if (p.Id != currentPid)
                    {
                        Log($"Killing existing overlay PID {p.Id}");
                        p.Kill();
                    }
                }
            }
            catch (Exception ex)
            {
                Log($"Kill existing error: {ex.Message}");
            }
        }

        private async Task ListenLoop(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested && _httpListener != null)
            {
                try
                {
                    var context = await _httpListener.GetContextAsync();
                    await HandleRequest(context);
                }
                catch (Exception) when (ct.IsCancellationRequested) { break; }
                catch (Exception ex) { Log($"HTTP Error: {ex.Message}"); }
            }
        }

        private async Task HandleRequest(HttpListenerContext context)
        {
            var request = context.Request;
            var response = context.Response;

            response.Headers.Add("Access-Control-Allow-Origin", "*");
            response.Headers.Add("Access-Control-Allow-Methods", "POST, OPTIONS");
            response.Headers.Add("Access-Control-Allow-Headers", "Content-Type");

            if (request.HttpMethod == "OPTIONS")
            {
                response.StatusCode = 200;
                response.Close();
                return;
            }

            if (request.HttpMethod == "POST" && request.Url?.AbsolutePath == "/position")
            {
                using var reader = new StreamReader(request.InputStream, Encoding.UTF8);
                var body = await reader.ReadToEndAsync();

                try
                {
                    var data = JsonSerializer.Deserialize<PositionData>(body);
                    if (data != null)
                    {
                        Dispatcher.Invoke(() => ProcessPosition(data));
                    }
                }
                catch (Exception ex) { Log($"JSON Error: {ex.Message}"); }

                response.StatusCode = 200;
                var responseBytes = Encoding.UTF8.GetBytes("{\"ok\":true}");
                await response.OutputStream.WriteAsync(responseBytes);
            }
            else
            {
                response.StatusCode = 404;
            }

            response.Close();
        }

        #endregion

        #region Stockfish

        private void StartStockfish()
        {
            lock (_stockfishLock)
            {
                KillStockfish();
                StartStockfishSync();
            }
        }

        private void StartStockfishSync()
        {
            var stockfishPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "stockfish.exe");
            if (!File.Exists(stockfishPath))
            {
                Log("Stockfish not found!");
                UpdateStatus("No engine!");
                return;
            }

            try
            {
                _stockfish = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = stockfishPath,
                        UseShellExecute = false,
                        RedirectStandardInput = true,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        CreateNoWindow = true
                    }
                };

                _stockfish.Start();
                _stockfishIn = _stockfish.StandardInput;
                _stockfishOut = _stockfish.StandardOutput;

                _stockfishIn.WriteLine("uci");
                _stockfishIn.Flush();

                while (true)
                {
                    var line = _stockfishOut.ReadLine();
                    if (line == null || line == "uciok") break;
                }

                _stockfishIn.WriteLine("setoption name MultiPV value 3");
                _stockfishIn.WriteLine("setoption name Threads value 6");
                _stockfishIn.WriteLine("setoption name Hash value 512");
                _stockfishIn.WriteLine("setoption name UCI_ShowWDL value true");
                _stockfishIn.WriteLine("isready");
                _stockfishIn.Flush();

                while (true)
                {
                    var line = _stockfishOut.ReadLine();
                    if (line == null || line == "readyok") break;
                }

                _stockfishReady = true;
                Log("Stockfish ready");
            }
            catch (Exception ex)
            {
                Log($"Stockfish start error: {ex.Message}");
                _stockfishReady = false;
            }
        }

        private List<MoveInfo> AnalyzePosition(string fen)
        {
            _analysisTimer.Restart();
            return AnalyzePositionLocal(fen);
        }

        private List<MoveInfo> AnalyzePositionLocal(string fen)
        {
            var moves = new List<MoveInfo>();

            lock (_stockfishLock)
            {
                try
                {
                    if (!_stockfishReady || _stockfish == null || _stockfish.HasExited || _stockfishIn == null || _stockfishOut == null)
                    {
                        Log("Stockfish not ready, restarting...");
                        KillStockfish();
                        StartStockfishSync();
                        if (!_stockfishReady) return moves;
                    }

                    int analysisTimeMs = _analysisDepth switch
                    {
                        8 => 800,      // Increased from 500
                        12 => 2000,    // Increased from 1500
                        16 => 4000,    // Increased from 3000
                        20 => 7000,    // Increased from 5000
                        _ => 2000
                    };

                    // Set MultiPV for multiple best moves
                    _stockfishIn.WriteLine("setoption name MultiPV value 3");
                    _stockfishIn.WriteLine($"position fen {fen}");
                    _stockfishIn.WriteLine($"go movetime {analysisTimeMs}");
                    _stockfishIn.Flush();

                    var pvMoves = new Dictionary<int, MoveInfo>();
                    string bestMove = "";
                    int bestScore = 0;
                    int depth = 0;

                    var deadline = DateTime.Now.AddMilliseconds(analysisTimeMs + 1500);

                    while (DateTime.Now < deadline)
                    {
                        var line = _stockfishOut.ReadLine();
                        if (line == null) break;

                        if (line.StartsWith("bestmove"))
                        {
                            var parts = line.Split(' ');
                            if (parts.Length >= 2 && parts[1] != "(none)")
                                bestMove = parts[1];
                            break;
                        }

                        if (line.Contains(" pv ") && line.Contains(" depth "))
                        {
                            var pv = ParsePvLine(line, out int d);
                            if (pv != null)
                            {
                                pvMoves[pv.Rank] = pv;
                                if (pv.Rank == 1)
                                {
                                    bestScore = pv.Score;
                                    depth = d;
                                }
                            }
                        }
                    }

                    _analysisTimer.Stop();

                    for (int i = 1; i <= 3; i++)
                    {
                        if (pvMoves.TryGetValue(i, out var move))
                            moves.Add(move);
                    }

                    if (moves.Count == 0 && !string.IsNullOrEmpty(bestMove))
                    {
                        moves.Add(new MoveInfo { Rank = 1, Move = bestMove, Score = bestScore });
                    }

                    Dispatcher.Invoke(() => DepthText.Text = $" (d{depth})");
                }
                catch (Exception ex)
                {
                    Log($"Analysis error: {ex.Message}");
                    _stockfishReady = false;
                }
            }

            return moves;
        }

        private MoveInfo? ParsePvLine(string line, out int depth)
        {
            depth = 0;
            try
            {
                var parts = line.Split(' ');
                int multipv = 1, cp = 0;
                string move = "";
                string pvLine = "";
                bool isMate = false;
                int mateIn = 0;
                bool inPv = false;
                int wdlWin = 0, wdlDraw = 0, wdlLoss = 0;

                for (int i = 0; i < parts.Length; i++)
                {
                    if (inPv)
                    {
                        pvLine += parts[i] + " ";
                        continue;
                    }

                    switch (parts[i])
                    {
                        case "depth":
                            if (i + 1 < parts.Length) int.TryParse(parts[i + 1], out depth);
                            break;
                        case "multipv":
                            if (i + 1 < parts.Length) int.TryParse(parts[i + 1], out multipv);
                            break;
                        case "cp":
                            if (i + 1 < parts.Length) int.TryParse(parts[i + 1], out cp);
                            break;
                        case "mate":
                            isMate = true;
                            if (i + 1 < parts.Length) int.TryParse(parts[i + 1], out mateIn);
                            break;
                        case "wdl":
                            if (i + 3 < parts.Length)
                            {
                                int.TryParse(parts[i + 1], out wdlWin);
                                int.TryParse(parts[i + 2], out wdlDraw);
                                int.TryParse(parts[i + 3], out wdlLoss);
                            }
                            break;
                        case "pv":
                            if (i + 1 < parts.Length)
                            {
                                move = parts[i + 1];
                                inPv = true;
                            }
                            break;
                    }
                }

                if (string.IsNullOrEmpty(move)) return null;

                return new MoveInfo
                {
                    Rank = multipv,
                    Move = move,
                    Score = isMate ? (mateIn > 0 ? 10000 : -10000) : cp,
                    IsMate = isMate,
                    MateIn = mateIn,
                    PvLine = pvLine.Trim(),
                    WdlWin = wdlWin,
                    WdlDraw = wdlDraw,
                    WdlLoss = wdlLoss
                };
            }
            catch { return null; }
        }

        #endregion

        #region Position Processing

        private void ProcessPosition(PositionData data)
        {
            if (string.IsNullOrEmpty(data.fen)) return;

            var fenParts = data.fen.Split(' ');
            string boardPart = fenParts[0];

            if (boardPart == "8/8/8/8/8/8/8/8")
            {
                return;
            }

            if (data.gameOver)
            {
                ArrowCanvas.Children.Clear();
                EvalBarBorder.Visibility = Visibility.Collapsed;
                AnalysisPanel.Visibility = Visibility.Collapsed;
                UpdateStatus("Game Over");

                // Save the completed game to database
                if (_currentGameMoves.Count > 0)
                {
                    SaveCurrentGame(boardPart);
                }

                _currentFen = "";
                _lastGameFen = "";  // Reset so new game is properly detected
                _wasGameOver = true;
                return;
            }

            // Detect new game: either transitioning from game over, or starting position after different position
            bool isNewGame = false;
            if (_wasGameOver)
            {
                // Coming out of game over state - this is a new game
                Log("NEW GAME detected - transition from game over");
                isNewGame = true;
                _wasGameOver = false;
            }
            else if (boardPart == STARTING_FEN && _lastGameFen != STARTING_FEN && _lastGameFen != "")
            {
                // Starting position after a different position (rematch/new game)
                Log("NEW GAME detected - starting position");
                isNewGame = true;
            }
            else if (_lastGameFen == "" && _currentGameMoves.Count == 0)
            {
                // First game after app start - initialize tracking
                Log("NEW GAME detected - first game after start");
                isNewGame = true;
            }

            if (isNewGame)
            {
                ResetForNewGame();
            }
            _lastGameFen = boardPart;

            if (data.fen == _currentFen) return;

            // Store pre-move analysis for brilliant move detection
            if (_lastMoves.Count > 0)
            {
                _preMoveMoves = new List<MoveInfo>(_lastMoves);
            }

            // Check opening move and brilliant move before updating current FEN
            if (!string.IsNullOrEmpty(_previousFen) && !string.IsNullOrEmpty(data.fen))
            {
                CheckOpeningMove(_previousFen, data.fen);
                CheckBrilliantMove(_previousFen, data.fen);

                // Track this move for game history
                TrackMove(_previousFen, data.fen);
            }
            _previousFen = data.fen;
            _currentFen = data.fen;

            _isWhiteTurn = fenParts.Length > 1 && fenParts[1] == "w";
            _playerIsWhite = !data.flipped;
            _isFlipped = data.flipped;

            if (data.board != null)
            {
                _boardX = data.board.x;
                _boardY = data.board.y;
                _boardWidth = data.board.width;
                _boardHeight = data.board.height;
                Log($"Board received: ({_boardX},{_boardY}) {_boardWidth}x{_boardHeight}, Flipped:{data.flipped}");
            }
            else
            {
                Log("WARNING: No board data received from extension");
            }

            bool isPlayerTurn = (_playerIsWhite && _isWhiteTurn) || (!_playerIsWhite && !_isWhiteTurn);

            _analysisCts?.Cancel();
            long currentSequence = Interlocked.Increment(ref _analysisSequence);

            PositionUI();

            _analysisCts = new CancellationTokenSource();
            var cts = _analysisCts;
            var fenToAnalyze = _currentFen;

            if (!isPlayerTurn)
            {
                ArrowCanvas.Children.Clear();
                UpdateStatus("Analyzing...");

                Task.Run(async () =>
                {
                    try
                    {
                        await Task.Delay(DEBOUNCE_DELAY_MS, cts.Token);
                        if (cts.Token.IsCancellationRequested) return;

                        var moves = AnalyzePosition(fenToAnalyze);

                        if (!cts.Token.IsCancellationRequested)
                        {
                            _ponderFen = fenToAnalyze;
                            _ponderMoves = moves;
                            _hasPonderResult = true;

                            Dispatcher.Invoke(() => UpdateStatus("Ready"));
                        }
                    }
                    catch (TaskCanceledException) { }
                });
                return;
            }

            if (_hasPonderResult && _ponderFen == fenToAnalyze && _ponderMoves.Count > 0)
            {
                _lastMoves = _ponderMoves;
                DrawMoves(_ponderMoves);
                _hasPonderResult = false;
                _ponderFen = "";
                _ponderMoves.Clear();
                return;
            }

            ArrowCanvas.Children.Clear();
            UpdateStatus("Thinking...");
            _hasPonderResult = false;

            Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(DEBOUNCE_DELAY_MS, cts.Token);

                    if (cts.Token.IsCancellationRequested || currentSequence != Interlocked.Read(ref _analysisSequence))
                        return;

                    var moves = AnalyzePosition(fenToAnalyze);

                    if (cts.Token.IsCancellationRequested || currentSequence != Interlocked.Read(ref _analysisSequence))
                        return;

                    _lastMoves = moves;
                    Dispatcher.Invoke(() =>
                    {
                        if (currentSequence == Interlocked.Read(ref _analysisSequence))
                        {
                            DrawMoves(moves);
                        }
                    });
                }
                catch (TaskCanceledException) { }
            });
        }

        private void ResetForNewGame()
        {
            _currentFen = "";
            _lastMoves.Clear();
            ArrowCanvas.Children.Clear();
            MoveListPanel.Children.Clear();

            _hasPonderResult = false;
            _ponderFen = "";
            _ponderMoves.Clear();

            // Reset opening trainer
            _openingMoveIndex = 0;
            _openingDeviated = false;
            _gameMoves.Clear();
            _previousFen = "";

            // Reset brilliant move detection
            _preMoveMoves.Clear();
            _lastBrilliantMove = "";

            // Reset game history tracking
            _gameStartTime = DateTime.Now;
            _currentGameMoves.Clear();
            _currentMoveNumber = 0;
            _currentGameBrilliantCount = 0;
            _currentGameBlunderCount = 0;
            _currentBrilliantType = null;
            Log("Game tracking reset for new game");

            // Clear and show live game panel
            LiveMoveList.Children.Clear();
            LiveMoveCount.Text = "0 moves";
            LiveBrilliantCount.Text = "\U0001F48E 0";
            LiveBlunderCount.Text = "?? 0";
            ShowLiveGamePanel();

            // Exit replay mode if active
            if (_isReplayMode)
            {
                _isReplayMode = false;
                _replayGame = null;
                _replayMoves.Clear();
                _replayMoveIndex = 0;
            }

            UpdateEvalBar(0);
            EvalText.Text = "+0.0";
            EvalText.Foreground = Brushes.White;

            EvalSummary.Text = "Eval: +0.0";
            WdlText.Text = "";
            TimeText.Text = "0ms";

            UpdateStatus("New Game!");
            UpdateOpeningTrainerDisplay();
        }

        private void TrackMove(string previousFen, string currentFen)
        {
            if (_isReplayMode) return;

            try
            {
                string? playedMove = DetectMoveFromFen(previousFen, currentFen);
                if (playedMove == null) return;

                _currentMoveNumber++;

                // Determine whose move it was based on the previous FEN
                string[] fenParts = previousFen.Split(' ');
                bool wasWhiteToMove = fenParts.Length > 1 && fenParts[1] == "w";
                bool wasPlayerMove = wasWhiteToMove == _playerIsWhite;

                var moveRecord = new MoveRecord
                {
                    MoveNumber = _currentMoveNumber,
                    Fen = previousFen,
                    MovePlayed = playedMove,
                    MoveNotation = FormatMove(playedMove),
                    IsPlayerMove = wasPlayerMove
                };

                // If we have analysis from before the move, use it
                if (_preMoveMoves.Count > 0)
                {
                    var bestMove = _preMoveMoves[0];
                    moveRecord.BestMove = bestMove.Move;
                    moveRecord.BestMoveScore = bestMove.Score;
                    moveRecord.EngineScore = bestMove.Score;
                    moveRecord.IsMate = bestMove.IsMate;
                    moveRecord.MateIn = bestMove.MateIn;
                    moveRecord.WdlWin = bestMove.WdlWin;
                    moveRecord.WdlDraw = bestMove.WdlDraw;
                    moveRecord.WdlLoss = bestMove.WdlLoss;

                    // Serialize top moves to JSON
                    if (_preMoveMoves.Count > 0)
                    {
                        var topMoves = _preMoveMoves.Take(3).Select(m => new { m.Move, m.Score, m.IsMate, m.MateIn }).ToList();
                        moveRecord.TopMovesJson = System.Text.Json.JsonSerializer.Serialize(topMoves);
                    }

                    // Determine move quality
                    bool playedBest = playedMove.ToLower() == bestMove.Move.ToLower();
                    if (_currentBrilliantType != null)
                    {
                        moveRecord.MoveQuality = "brilliant";
                        _currentGameBrilliantCount++;
                        _currentBrilliantType = null;  // Reset
                    }
                    else if (playedBest)
                    {
                        moveRecord.MoveQuality = "best";
                    }
                    else if (_preMoveMoves.Count >= 2)
                    {
                        int bestScore = _playerIsWhite ? bestMove.Score : -bestMove.Score;
                        int playedScore = 0;
                        // Find the score of the played move
                        var playedMoveInfo = _preMoveMoves.FirstOrDefault(m => m.Move.ToLower() == playedMove.ToLower());
                        if (playedMoveInfo != null)
                        {
                            playedScore = _playerIsWhite ? playedMoveInfo.Score : -playedMoveInfo.Score;
                        }

                        int scoreLoss = bestScore - playedScore;
                        if (scoreLoss >= 300)
                        {
                            moveRecord.MoveQuality = "blunder";
                            _currentGameBlunderCount++;
                        }
                        else if (scoreLoss >= 100)
                        {
                            moveRecord.MoveQuality = "mistake";
                        }
                        else if (scoreLoss >= 50)
                        {
                            moveRecord.MoveQuality = "inaccuracy";
                        }
                        else
                        {
                            moveRecord.MoveQuality = "good";
                        }
                    }
                }

                _currentGameMoves.Add(moveRecord);

                // Update live game display in real-time
                Dispatcher.Invoke(() => UpdateLiveMoveList());
            }
            catch (Exception ex)
            {
                Log($"Error tracking move: {ex.Message}");
            }
        }

        private void SaveCurrentGame(string finalBoardPart)
        {
            if (_gameDb == null || _currentGameMoves.Count == 0) return;

            try
            {
                // Determine the opening if detected
                string? openingName = null;
                string? openingEco = null;
                if (_selectedOpening != null && _openingMoveIndex > 0)
                {
                    openingName = _selectedOpening.Name;
                    openingEco = _selectedOpening.Eco;
                }

                var gameRecord = new GameRecord
                {
                    GameDate = _gameStartTime,
                    PlayerColor = _playerIsWhite ? "white" : "black",
                    TotalMoves = _currentGameMoves.Count,
                    BrilliantCount = _currentGameBrilliantCount,
                    BlunderCount = _currentGameBlunderCount,
                    OpeningName = openingName,
                    OpeningEco = openingEco,
                    FinalFen = finalBoardPart
                };

                int gameId = _gameDb.SaveGame(gameRecord);
                _gameDb.SaveMoves(gameId, _currentGameMoves);

                // Save brilliant moves separately for quick lookup
                for (int i = 0; i < _currentGameMoves.Count; i++)
                {
                    var move = _currentGameMoves[i];
                    if (move.MoveQuality == "brilliant")
                    {
                        _gameDb.SaveBrilliantMove(gameId, move.Id, move.MoveNumber, move.MovePlayed ?? "", "sacrifice", move.Fen);
                    }
                }

                Log($"Game saved! ID={gameId}, Moves={_currentGameMoves.Count}, Brilliant={_currentGameBrilliantCount}, Blunders={_currentGameBlunderCount}");

                // Update the stats in UI
                Dispatcher.Invoke(() =>
                {
                    int gameCount = _gameDb.GetTotalGamesCount();
                    HistoryStatsText.Text = $"{gameCount} games recorded";
                });
            }
            catch (Exception ex)
            {
                Log($"Error saving game: {ex.Message}");
            }
        }

        #endregion

        #region UI Positioning

        private void PositionUI()
        {
            if (_boardWidth <= 0 || _boardHeight <= 0) return;
            if (_isDragging) return;

            double screenWidth = SystemParameters.PrimaryScreenWidth;

            if (_statusX.HasValue && _statusY.HasValue)
            {
                Canvas.SetLeft(StatusBorder, _statusX.Value);
                Canvas.SetTop(StatusBorder, _statusY.Value);
            }
            else
            {
                Canvas.SetLeft(StatusBorder, _boardX + _boardWidth - 130);
                Canvas.SetTop(StatusBorder, _boardY - 35);
            }

            Canvas.SetLeft(SettingsButton, _boardX + _boardWidth + 10);
            Canvas.SetTop(SettingsButton, _boardY - 35);

            if (_showAnalysis)
            {
                AnalysisPanel.Visibility = Visibility.Visible;
                AnalysisPanel.Height = _boardHeight;

                if (_analysisX.HasValue && _analysisY.HasValue)
                {
                    Canvas.SetLeft(AnalysisPanel, _analysisX.Value);
                    Canvas.SetTop(AnalysisPanel, _analysisY.Value);
                }
                else
                {
                    Canvas.SetLeft(AnalysisPanel, screenWidth - 240);
                    Canvas.SetTop(AnalysisPanel, _boardY);
                }
            }

            if (_showEvalBar)
            {
                EvalBarBorder.Visibility = Visibility.Visible;
                EvalBarBorder.Height = _boardHeight;

                if (_evalBarX.HasValue && _evalBarY.HasValue)
                {
                    Canvas.SetLeft(EvalBarBorder, _evalBarX.Value);
                    Canvas.SetTop(EvalBarBorder, _evalBarY.Value);
                }
                else
                {
                    double barX = _boardX - 28;
                    if (barX < 5) barX = 5;
                    Canvas.SetLeft(EvalBarBorder, barX);
                    Canvas.SetTop(EvalBarBorder, _boardY);
                }
            }

            // Position opening trainer panel above the board
            if (_openingTrainerEnabled && _selectedOpening != null)
            {
                if (_openingTrainerX.HasValue && _openingTrainerY.HasValue)
                {
                    Canvas.SetLeft(OpeningTrainerPanel, _openingTrainerX.Value);
                    Canvas.SetTop(OpeningTrainerPanel, _openingTrainerY.Value);
                }
                else
                {
                    Canvas.SetLeft(OpeningTrainerPanel, _boardX);
                    Canvas.SetTop(OpeningTrainerPanel, _boardY - 80);
                }
            }
        }

        #endregion

        #region Drawing

        private void DrawMoves(List<MoveInfo> moves)
        {
            ArrowCanvas.Children.Clear();

            if (_boardWidth <= 0 || _boardHeight <= 0)
            {
                Log($"DrawMoves: No board dimensions - Width:{_boardWidth}, Height:{_boardHeight}");
                UpdateStatus("No board");
                return;
            }

            Log($"DrawMoves: Board at ({_boardX},{_boardY}) size {_boardWidth}x{_boardHeight}, Flipped:{_isFlipped}, PlayerWhite:{_playerIsWhite}");

            if (moves.Count == 0)
            {
                UpdateStatus("No moves");
                MoveListPanel.Children.Clear();
                return;
            }

            int score = moves[0].Score;
            if (!_playerIsWhite) score = -score;
            UpdateEvalBar(score);

            UpdateAnalysisPanel(moves);

            if (_showArrows)
            {
                double squareWidth = _boardWidth / 8;
                double squareHeight = _boardHeight / 8;

                for (int i = 0; i < moves.Count && i < 3; i++)
                {
                    var move = moves[i];
                    if (move.Move.Length < 4) continue;

                    int fromFile = move.Move[0] - 'a';
                    int fromRank = move.Move[1] - '1';
                    int toFile = move.Move[2] - 'a';
                    int toRank = move.Move[3] - '1';

                    if (_isFlipped)
                    {
                        fromFile = 7 - fromFile;
                        fromRank = 7 - fromRank;
                        toFile = 7 - toFile;
                        toRank = 7 - toRank;
                    }

                    double fromX = _boardX + (fromFile + 0.5) * squareWidth;
                    double fromY = _boardY + (7 - fromRank + 0.5) * squareHeight;
                    double toX = _boardX + (toFile + 0.5) * squareWidth;
                    double toY = _boardY + (7 - toRank + 0.5) * squareHeight;

                    DrawModernArrow(fromX, fromY, toX, toY, i, squareWidth * 0.18);
                }

                // Draw opening trainer arrow if active
                DrawOpeningArrow();
            }

            var best = moves[0];
            // Adjust score for player perspective (Stockfish always reports from white's view)
            int displayScore = _playerIsWhite ? best.Score : -best.Score;
            int displayMateIn = _playerIsWhite ? best.MateIn : -best.MateIn;

            string evalStr = best.IsMate
                ? (displayMateIn > 0 ? $"M{displayMateIn}" : $"-M{Math.Abs(displayMateIn)}")
                : $"{(displayScore >= 0 ? "+" : "")}{displayScore / 100.0:F1}";
            UpdateStatus($"{FormatMove(moves[0].Move)} ({evalStr})");

            EvalSummary.Text = $"Eval: {evalStr}";
            TimeText.Text = $"{_analysisTimer.ElapsedMilliseconds}ms";

            // Update WDL display (swap Win/Loss for black player)
            if (best.WdlWin + best.WdlDraw + best.WdlLoss > 0)
            {
                double total = best.WdlWin + best.WdlDraw + best.WdlLoss;
                int winPct, lossPct;
                if (_playerIsWhite)
                {
                    winPct = (int)Math.Round(best.WdlWin / total * 100);
                    lossPct = (int)Math.Round(best.WdlLoss / total * 100);
                }
                else
                {
                    // Swap for black - black's win is white's loss
                    winPct = (int)Math.Round(best.WdlLoss / total * 100);
                    lossPct = (int)Math.Round(best.WdlWin / total * 100);
                }
                int drawPct = (int)Math.Round(best.WdlDraw / total * 100);
                WdlText.Text = $"W:{winPct}% D:{drawPct}% L:{lossPct}%";
            }
        }

        private void UpdateAnalysisPanel(List<MoveInfo> moves)
        {
            MoveListPanel.Children.Clear();

            for (int i = 0; i < moves.Count; i++)
            {
                var move = moves[i];

                // Move card with gradient background for best move
                var panel = new Border
                {
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(10, 8, 10, 8),
                    Margin = new Thickness(0, 3, 0, 3)
                };

                if (i == 0)
                {
                    panel.Background = new LinearGradientBrush(
                        Color.FromArgb(60, 34, 197, 94),
                        Color.FromArgb(30, 34, 197, 94),
                        new Point(0, 0), new Point(1, 0));
                    panel.BorderBrush = new SolidColorBrush(Color.FromArgb(80, 34, 197, 94));
                    panel.BorderThickness = new Thickness(1);
                }
                else
                {
                    panel.Background = new SolidColorBrush(Color.FromArgb(20, 255, 255, 255));
                }

                var mainStack = new StackPanel();

                // Top row: move + eval
                var topRow = new Grid();
                topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Auto) });
                topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Auto) });

                // Rank badge
                var rankBadge = new Border
                {
                    Background = i == 0 ? new SolidColorBrush(Color.FromRgb(34, 197, 94)) :
                                 i == 1 ? new SolidColorBrush(Color.FromRgb(250, 204, 21)) :
                                          new SolidColorBrush(Color.FromRgb(249, 115, 22)),
                    CornerRadius = new CornerRadius(3),
                    Padding = new Thickness(5, 2, 5, 2),
                    Margin = new Thickness(0, 0, 8, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                rankBadge.Child = new TextBlock
                {
                    Text = $"{i + 1}",
                    Foreground = Brushes.White,
                    FontSize = 10,
                    FontWeight = FontWeights.Bold
                };
                Grid.SetColumn(rankBadge, 0);
                topRow.Children.Add(rankBadge);

                // Move text
                var moveText = new TextBlock
                {
                    Text = FormatMove(move.Move),
                    Foreground = Brushes.White,
                    FontWeight = i == 0 ? FontWeights.Bold : FontWeights.SemiBold,
                    FontSize = 14,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(moveText, 1);
                topRow.Children.Add(moveText);

                // Eval badge - adjust for player perspective
                int moveDisplayScore = _playerIsWhite ? move.Score : -move.Score;
                int moveDisplayMateIn = _playerIsWhite ? move.MateIn : -move.MateIn;

                string evalStr = move.IsMate
                    ? (moveDisplayMateIn > 0 ? $"M{moveDisplayMateIn}" : $"-M{Math.Abs(moveDisplayMateIn)}")
                    : $"{(moveDisplayScore >= 0 ? "+" : "")}{moveDisplayScore / 100.0:F1}";

                var evalBadge = new Border
                {
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(6, 3, 6, 3),
                    VerticalAlignment = VerticalAlignment.Center
                };

                if (moveDisplayScore > 100 || (move.IsMate && moveDisplayMateIn > 0))
                    evalBadge.Background = new SolidColorBrush(Color.FromArgb(60, 34, 197, 94));
                else if (moveDisplayScore < -100 || (move.IsMate && moveDisplayMateIn < 0))
                    evalBadge.Background = new SolidColorBrush(Color.FromArgb(60, 239, 68, 68));
                else
                    evalBadge.Background = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255));

                var evalText = new TextBlock
                {
                    Text = evalStr,
                    FontSize = 12,
                    FontWeight = FontWeights.Bold
                };

                if (moveDisplayScore > 50)
                    evalText.Foreground = new SolidColorBrush(Color.FromRgb(134, 239, 172));
                else if (moveDisplayScore < -50)
                    evalText.Foreground = new SolidColorBrush(Color.FromRgb(252, 165, 165));
                else
                    evalText.Foreground = Brushes.White;

                evalBadge.Child = evalText;
                Grid.SetColumn(evalBadge, 2);
                topRow.Children.Add(evalBadge);

                mainStack.Children.Add(topRow);

                // Best response (from PV line)
                if (!string.IsNullOrEmpty(move.PvLine))
                {
                    var pvParts = move.PvLine.Split(' ');
                    if (pvParts.Length >= 2)
                    {
                        var responsePanel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
                        responsePanel.Children.Add(new TextBlock
                        {
                            Text = "Reply: ",
                            Foreground = new SolidColorBrush(Color.FromRgb(120, 120, 120)),
                            FontSize = 10
                        });
                        responsePanel.Children.Add(new TextBlock
                        {
                            Text = FormatMove(pvParts[1]),
                            Foreground = new SolidColorBrush(Color.FromRgb(180, 180, 180)),
                            FontSize = 10,
                            FontWeight = FontWeights.SemiBold
                        });
                        mainStack.Children.Add(responsePanel);
                    }
                }

                // PV line for best move
                if (!string.IsNullOrEmpty(move.PvLine) && i == 0)
                {
                    var pvText = new TextBlock
                    {
                        Text = FormatPvLine(move.PvLine),
                        Foreground = new SolidColorBrush(Color.FromRgb(100, 100, 100)),
                        FontSize = 9,
                        TextWrapping = TextWrapping.Wrap,
                        Margin = new Thickness(0, 4, 0, 0)
                    };
                    mainStack.Children.Add(pvText);
                }

                panel.Child = mainStack;
                MoveListPanel.Children.Add(panel);
            }
        }

        private string FormatMove(string uciMove)
        {
            if (uciMove.Length < 4) return uciMove;
            string from = uciMove.Substring(0, 2).ToUpper();
            string to = uciMove.Substring(2, 2).ToUpper();
            string promo = uciMove.Length > 4 ? "=" + uciMove[4].ToString().ToUpper() : "";
            return $"{from}-{to}{promo}";
        }

        private string FormatPvLine(string pv)
        {
            var moves = pv.Split(' ');
            var formatted = new List<string>();
            for (int i = 0; i < Math.Min(6, moves.Length); i++)
            {
                if (!string.IsNullOrEmpty(moves[i]))
                    formatted.Add(FormatMove(moves[i]));
            }
            return string.Join(" ", formatted);
        }

        private void DrawModernArrow(double x1, double y1, double x2, double y2, int colorIndex, double baseThickness)
        {
            // Professional chess.com-style arrow design
            // Reduced thickness reduction for better visibility of all arrows (8% instead of 15%)
            double thickness = baseThickness * (1.0 - colorIndex * 0.08);
            double angle = Math.Atan2(y2 - y1, x2 - x1);
            double length = Math.Sqrt(Math.Pow(x2 - x1, 2) + Math.Pow(y2 - y1, 2));

            // Proportional head size - scales better with different arrow lengths
            double headLength = Math.Max(thickness * 2.2, length * 0.15);
            double headWidth = thickness * 1.6;

            // Premium color palette - high contrast, visible on all board colors
            Color[] mainColors = new Color[]
            {
                Color.FromArgb(245, 96, 211, 148),   // Emerald green (best move)
                Color.FromArgb(235, 250, 189, 47),   // Golden yellow (2nd best)
                Color.FromArgb(225, 255, 138, 101)   // Coral orange (3rd best)
            };

            Color[] glowColors = new Color[]
            {
                Color.FromArgb(120, 96, 211, 148),   // Green glow
                Color.FromArgb(100, 250, 189, 47),   // Yellow glow
                Color.FromArgb(80, 255, 138, 101)    // Orange glow
            };

            Color[] darkOutlineColors = new Color[]
            {
                Color.FromArgb(180, 30, 120, 70),    // Dark green outline
                Color.FromArgb(160, 150, 110, 0),   // Dark gold outline
                Color.FromArgb(140, 160, 70, 40)    // Dark orange outline
            };

            var mainColor = mainColors[colorIndex];
            var glowColor = glowColors[colorIndex];
            var darkOutline = darkOutlineColors[colorIndex];

            // Draw outer glow for ALL arrows (bigger glow for best move)
            double glowMultiplier = colorIndex == 0 ? 1.8 : 1.4;
            byte glowAlpha = colorIndex == 0 ? (byte)50 : (byte)35;
            DrawArrowPath(x1, y1, x2, y2, angle, headLength * 1.3, headWidth * 1.3, thickness * glowMultiplier,
                new SolidColorBrush(Color.FromArgb(glowAlpha, glowColor.R, glowColor.G, glowColor.B)));

            // Draw dark outline for contrast (helps visibility on light squares)
            DrawArrowPath(x1, y1, x2, y2, angle, headLength * 1.08, headWidth * 1.08, thickness * 1.15,
                new SolidColorBrush(darkOutline));

            // Draw main arrow with premium gradient
            var gradientBrush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 1),
                GradientStops = new GradientStopCollection
                {
                    new GradientStop(Color.FromArgb((byte)(mainColor.A * 0.85),
                        (byte)Math.Min(255, mainColor.R + 30),
                        (byte)Math.Min(255, mainColor.G + 30),
                        (byte)Math.Min(255, mainColor.B + 30)), 0.0),  // Lighter start
                    new GradientStop(mainColor, 0.4),
                    new GradientStop(Color.FromArgb(mainColor.A,
                        (byte)(mainColor.R * 0.85),
                        (byte)(mainColor.G * 0.85),
                        (byte)(mainColor.B * 0.85)), 1.0)  // Darker end for depth
                }
            };

            DrawArrowPath(x1, y1, x2, y2, angle, headLength, headWidth, thickness, gradientBrush);

            // Add inner highlight for 3D effect
            var highlightColor = Color.FromArgb(100, 255, 255, 255);
            DrawArrowOutline(x1, y1, x2, y2, angle, headLength * 0.9, headWidth * 0.9, thickness * 0.85,
                new SolidColorBrush(highlightColor), 1.0);

            // Add subtle white edge highlight
            var edgeHighlight = Color.FromArgb(60, 255, 255, 255);
            DrawArrowOutline(x1, y1, x2, y2, angle, headLength, headWidth, thickness,
                new SolidColorBrush(edgeHighlight), 1.5);
        }

        private void DrawArrowPath(double x1, double y1, double x2, double y2, double angle,
            double headLength, double headWidth, double thickness, Brush brush)
        {
            double perpAngle = angle + Math.PI / 2;
            double halfThickness = thickness / 2;

            double shaftEndX = x2 - headLength * Math.Cos(angle);
            double shaftEndY = y2 - headLength * Math.Sin(angle);

            // Tapered shaft - wider at start
            double startWidth = halfThickness * 0.8;
            double endWidth = halfThickness * 0.6;

            var arrow = new Polygon
            {
                Fill = brush,
                Points = new PointCollection
                {
                    // Start (slightly rounded via taper)
                    new Point(x1 + startWidth * Math.Cos(perpAngle), y1 + startWidth * Math.Sin(perpAngle)),
                    new Point(x1 - startWidth * Math.Cos(perpAngle), y1 - startWidth * Math.Sin(perpAngle)),
                    // Shaft to head junction
                    new Point(shaftEndX - endWidth * Math.Cos(perpAngle), shaftEndY - endWidth * Math.Sin(perpAngle)),
                    // Arrow head base left
                    new Point(shaftEndX - headWidth * Math.Cos(perpAngle), shaftEndY - headWidth * Math.Sin(perpAngle)),
                    // Arrow tip
                    new Point(x2, y2),
                    // Arrow head base right
                    new Point(shaftEndX + headWidth * Math.Cos(perpAngle), shaftEndY + headWidth * Math.Sin(perpAngle)),
                    // Back to shaft
                    new Point(shaftEndX + endWidth * Math.Cos(perpAngle), shaftEndY + endWidth * Math.Sin(perpAngle))
                }
            };

            ArrowCanvas.Children.Add(arrow);
        }

        private void DrawArrowOutline(double x1, double y1, double x2, double y2, double angle,
            double headLength, double headWidth, double thickness, Brush brush, double strokeWidth)
        {
            double perpAngle = angle + Math.PI / 2;
            double halfThickness = thickness / 2;

            double shaftEndX = x2 - headLength * Math.Cos(angle);
            double shaftEndY = y2 - headLength * Math.Sin(angle);

            double startWidth = halfThickness * 0.8;
            double endWidth = halfThickness * 0.6;

            var arrow = new Polygon
            {
                Stroke = brush,
                StrokeThickness = strokeWidth,
                Fill = Brushes.Transparent,
                Points = new PointCollection
                {
                    new Point(x1 + startWidth * Math.Cos(perpAngle), y1 + startWidth * Math.Sin(perpAngle)),
                    new Point(x1 - startWidth * Math.Cos(perpAngle), y1 - startWidth * Math.Sin(perpAngle)),
                    new Point(shaftEndX - endWidth * Math.Cos(perpAngle), shaftEndY - endWidth * Math.Sin(perpAngle)),
                    new Point(shaftEndX - headWidth * Math.Cos(perpAngle), shaftEndY - headWidth * Math.Sin(perpAngle)),
                    new Point(x2, y2),
                    new Point(shaftEndX + headWidth * Math.Cos(perpAngle), shaftEndY + headWidth * Math.Sin(perpAngle)),
                    new Point(shaftEndX + endWidth * Math.Cos(perpAngle), shaftEndY + endWidth * Math.Sin(perpAngle))
                }
            };

            ArrowCanvas.Children.Add(arrow);
        }

        private void UpdateEvalBar(int centipawns)
        {
            double eval = centipawns / 100.0;
            double whitePercent = 50 + (eval * 5);
            whitePercent = Math.Max(5, Math.Min(95, whitePercent));

            // Use actual eval bar height minus header/footer (~60px for margins)
            double actualBarHeight = EvalBarBorder.ActualHeight > 0 ? EvalBarBorder.ActualHeight : _evalBarHeight;
            double barHeight = Math.Max(100, actualBarHeight - 60);
            double whiteHeight = barHeight * (whitePercent / 100.0);
            double blackHeight = barHeight - whiteHeight;

            // When playing as black, flip the bar (black on bottom, white on top)
            if (_playerIsWhite)
            {
                // White player: white on bottom (normal)
                WhitePart.VerticalAlignment = VerticalAlignment.Bottom;
                BlackPart.VerticalAlignment = VerticalAlignment.Top;
                WhitePart.Height = whiteHeight;
                BlackPart.Height = blackHeight;
            }
            else
            {
                // Black player: black on bottom (flipped visual)
                WhitePart.VerticalAlignment = VerticalAlignment.Top;
                BlackPart.VerticalAlignment = VerticalAlignment.Bottom;
                WhitePart.Height = whiteHeight;
                BlackPart.Height = blackHeight;
            }

            // Format eval text
            string evalText;
            if (Math.Abs(centipawns) >= 10000)
                evalText = centipawns > 0 ? "M" : "-M";
            else
                evalText = $"{(eval >= 0 ? "+" : "")}{eval:F1}";
            EvalText.Text = evalText;

            // Update text color based on advantage
            if (centipawns > 50)
                EvalText.Foreground = new SolidColorBrush(Color.FromRgb(134, 239, 172)); // Green for white
            else if (centipawns < -50)
                EvalText.Foreground = new SolidColorBrush(Color.FromRgb(252, 165, 165)); // Red for black
            else
                EvalText.Foreground = Brushes.White;

            // Update side indicator
            if (centipawns > 100)
                EvalSideText.Text = "▲";
            else if (centipawns < -100)
                EvalSideText.Text = "▼";
            else
                EvalSideText.Text = "=";
        }

        private void UpdateStatus(string text)
        {
            Dispatcher.Invoke(() =>
            {
                StatusText.Text = text;

                if (text.Contains("Think"))
                    StatusDot.Fill = new SolidColorBrush(Color.FromRgb(250, 204, 21));
                else if (text.Contains("Analyz"))
                    StatusDot.Fill = new SolidColorBrush(Color.FromRgb(96, 165, 250));
                else if (text.Contains("No") || text.Contains("Error"))
                    StatusDot.Fill = new SolidColorBrush(Color.FromRgb(248, 113, 113));
                else
                    StatusDot.Fill = new SolidColorBrush(Color.FromRgb(74, 222, 128));
            });
        }

        #endregion

        #region Opening Trainer

        private void UpdateOpeningTrainerDisplay()
        {
            if (!_openingTrainerEnabled || _selectedOpening == null)
            {
                OpeningTrainerPanel.Visibility = Visibility.Collapsed;
                return;
            }

            OpeningTrainerPanel.Visibility = Visibility.Visible;
            OpeningNameText.Text = _selectedOpening.Name;
            OpeningDescText.Text = _selectedOpening.Description;

            // Check if deviated from opening
            if (_openingDeviated)
            {
                OpeningMoveText.Text = "Deviated from opening";
                OpeningMoveText.Foreground = new SolidColorBrush(Color.FromRgb(239, 68, 68));  // Red
                OpeningProgressText.Text = $"{_openingMoveIndex}/{_selectedOpening.Moves.Length} moves";
                return;
            }

            // Check if we're still in the opening
            if (_openingMoveIndex >= _selectedOpening.Moves.Length)
            {
                OpeningMoveText.Text = "Opening complete!";
                OpeningMoveText.Foreground = new SolidColorBrush(Color.FromRgb(74, 222, 128));
                OpeningProgressText.Text = $"{_selectedOpening.Moves.Length}/{_selectedOpening.Moves.Length} moves";
                return;
            }

            // Check if it's the player's turn in the opening
            bool isWhiteTurn = _openingMoveIndex % 2 == 0;
            bool isPlayerMove = (_selectedOpening.ForWhite && isWhiteTurn) || (!_selectedOpening.ForWhite && !isWhiteTurn);

            string expectedMove = _selectedOpening.Moves[_openingMoveIndex];
            string formattedMove = FormatMove(expectedMove);

            if (isPlayerMove)
            {
                OpeningMoveText.Text = $"Play: {formattedMove}";
                OpeningMoveText.Foreground = new SolidColorBrush(Color.FromRgb(74, 222, 128));
            }
            else
            {
                OpeningMoveText.Text = $"Expect: {formattedMove}";
                OpeningMoveText.Foreground = new SolidColorBrush(Color.FromRgb(250, 204, 21));
            }

            OpeningProgressText.Text = $"{_openingMoveIndex}/{_selectedOpening.Moves.Length} moves";
        }

        private void DrawOpeningArrow()
        {
            if (!_openingTrainerEnabled || _selectedOpening == null) return;
            if (_openingDeviated) return;  // Don't draw arrow if deviated from opening
            if (_boardWidth <= 0 || _boardHeight <= 0) return;
            if (_openingMoveIndex >= _selectedOpening.Moves.Length) return;

            // Only draw arrow for player's moves
            bool isWhiteTurn = _openingMoveIndex % 2 == 0;
            bool isPlayerMove = (_selectedOpening.ForWhite && isWhiteTurn) || (!_selectedOpening.ForWhite && !isWhiteTurn);

            if (!isPlayerMove) return;

            string move = _selectedOpening.Moves[_openingMoveIndex];
            if (move.Length < 4) return;

            int fromFile = move[0] - 'a';
            int fromRank = move[1] - '1';
            int toFile = move[2] - 'a';
            int toRank = move[3] - '1';

            if (_isFlipped)
            {
                fromFile = 7 - fromFile;
                fromRank = 7 - fromRank;
                toFile = 7 - toFile;
                toRank = 7 - toRank;
            }

            double squareWidth = _boardWidth / 8;
            double squareHeight = _boardHeight / 8;

            double fromX = _boardX + (fromFile + 0.5) * squareWidth;
            double fromY = _boardY + (7 - fromRank + 0.5) * squareHeight;
            double toX = _boardX + (toFile + 0.5) * squareWidth;
            double toY = _boardY + (7 - toRank + 0.5) * squareHeight;

            // Draw a purple/magenta arrow for opening moves
            DrawOpeningMoveArrow(fromX, fromY, toX, toY, squareWidth * 0.2);
        }

        private void DrawOpeningMoveArrow(double x1, double y1, double x2, double y2, double thickness)
        {
            double angle = Math.Atan2(y2 - y1, x2 - x1);

            // Golden/Amber color scheme - elegant and distinct from analysis arrows
            var primaryColor = Color.FromArgb(245, 255, 193, 7);    // Bright gold
            var secondaryColor = Color.FromArgb(245, 255, 152, 0);  // Deep amber
            var glowColor = Color.FromArgb(80, 255, 193, 7);
            var accentColor = Color.FromArgb(200, 255, 235, 59);    // Light yellow accent

            // Circle radius for position markers
            double circleRadius = thickness * 1.2;

            // Draw outer glow effect
            var glowEllipse1 = new Ellipse
            {
                Width = circleRadius * 5,
                Height = circleRadius * 5,
                Fill = new RadialGradientBrush
                {
                    GradientStops = new GradientStopCollection
                    {
                        new GradientStop(Color.FromArgb(60, 255, 193, 7), 0),
                        new GradientStop(Color.FromArgb(0, 255, 193, 7), 1)
                    }
                }
            };
            Canvas.SetLeft(glowEllipse1, x1 - circleRadius * 2.5);
            Canvas.SetTop(glowEllipse1, y1 - circleRadius * 2.5);
            ArrowCanvas.Children.Add(glowEllipse1);

            var glowEllipse2 = new Ellipse
            {
                Width = circleRadius * 5,
                Height = circleRadius * 5,
                Fill = new RadialGradientBrush
                {
                    GradientStops = new GradientStopCollection
                    {
                        new GradientStop(Color.FromArgb(60, 255, 193, 7), 0),
                        new GradientStop(Color.FromArgb(0, 255, 193, 7), 1)
                    }
                }
            };
            Canvas.SetLeft(glowEllipse2, x2 - circleRadius * 2.5);
            Canvas.SetTop(glowEllipse2, y2 - circleRadius * 2.5);
            ArrowCanvas.Children.Add(glowEllipse2);

            // Draw FROM position circle (hollow ring with glow)
            var fromOuterRing = new Ellipse
            {
                Width = circleRadius * 2.4,
                Height = circleRadius * 2.4,
                Stroke = new SolidColorBrush(glowColor),
                StrokeThickness = thickness * 0.6,
                Fill = Brushes.Transparent
            };
            Canvas.SetLeft(fromOuterRing, x1 - circleRadius * 1.2);
            Canvas.SetTop(fromOuterRing, y1 - circleRadius * 1.2);
            ArrowCanvas.Children.Add(fromOuterRing);

            var fromRing = new Ellipse
            {
                Width = circleRadius * 2,
                Height = circleRadius * 2,
                Stroke = new LinearGradientBrush
                {
                    StartPoint = new Point(0, 0),
                    EndPoint = new Point(1, 1),
                    GradientStops = new GradientStopCollection
                    {
                        new GradientStop(accentColor, 0),
                        new GradientStop(primaryColor, 0.5),
                        new GradientStop(secondaryColor, 1)
                    }
                },
                StrokeThickness = thickness * 0.35,
                Fill = Brushes.Transparent
            };
            Canvas.SetLeft(fromRing, x1 - circleRadius);
            Canvas.SetTop(fromRing, y1 - circleRadius);
            ArrowCanvas.Children.Add(fromRing);

            // Draw connecting line with gradient (sleek curved style)
            double lineThickness = thickness * 0.7;
            double offsetDistance = circleRadius * 0.8;

            // Calculate offset points to start/end at circle edges
            double startX = x1 + offsetDistance * Math.Cos(angle);
            double startY = y1 + offsetDistance * Math.Sin(angle);
            double endX = x2 - offsetDistance * Math.Cos(angle);
            double endY = y2 - offsetDistance * Math.Sin(angle);

            // Draw glow line
            var glowLine = new Line
            {
                X1 = startX,
                Y1 = startY,
                X2 = endX,
                Y2 = endY,
                Stroke = new SolidColorBrush(glowColor),
                StrokeThickness = lineThickness * 2.5,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            };
            ArrowCanvas.Children.Add(glowLine);

            // Draw main connecting line
            var mainLine = new Line
            {
                X1 = startX,
                Y1 = startY,
                X2 = endX,
                Y2 = endY,
                Stroke = new LinearGradientBrush
                {
                    StartPoint = new Point(0, 0),
                    EndPoint = new Point(1, 1),
                    GradientStops = new GradientStopCollection
                    {
                        new GradientStop(primaryColor, 0),
                        new GradientStop(secondaryColor, 1)
                    }
                },
                StrokeThickness = lineThickness,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeDashArray = new DoubleCollection { 4, 2 }  // Dashed for elegance
            };
            ArrowCanvas.Children.Add(mainLine);

            // Draw TO position circle (filled with gradient - destination marker)
            var toOuterGlow = new Ellipse
            {
                Width = circleRadius * 2.8,
                Height = circleRadius * 2.8,
                Fill = new RadialGradientBrush
                {
                    GradientStops = new GradientStopCollection
                    {
                        new GradientStop(Color.FromArgb(100, 255, 193, 7), 0),
                        new GradientStop(Color.FromArgb(40, 255, 193, 7), 0.6),
                        new GradientStop(Color.FromArgb(0, 255, 193, 7), 1)
                    }
                }
            };
            Canvas.SetLeft(toOuterGlow, x2 - circleRadius * 1.4);
            Canvas.SetTop(toOuterGlow, y2 - circleRadius * 1.4);
            ArrowCanvas.Children.Add(toOuterGlow);

            var toCircle = new Ellipse
            {
                Width = circleRadius * 2,
                Height = circleRadius * 2,
                Fill = new RadialGradientBrush
                {
                    GradientStops = new GradientStopCollection
                    {
                        new GradientStop(accentColor, 0),
                        new GradientStop(primaryColor, 0.4),
                        new GradientStop(secondaryColor, 1)
                    }
                },
                Stroke = new SolidColorBrush(Color.FromArgb(180, 255, 255, 255)),
                StrokeThickness = 1.5
            };
            Canvas.SetLeft(toCircle, x2 - circleRadius);
            Canvas.SetTop(toCircle, y2 - circleRadius);
            ArrowCanvas.Children.Add(toCircle);

            // Draw directional chevron arrow inside TO circle
            double chevronSize = circleRadius * 0.6;
            double chevronX = x2;
            double chevronY = y2;

            var chevron = new Polyline
            {
                Points = new PointCollection
                {
                    new Point(chevronX - chevronSize * 0.4, chevronY - chevronSize * 0.5),
                    new Point(chevronX + chevronSize * 0.4, chevronY),
                    new Point(chevronX - chevronSize * 0.4, chevronY + chevronSize * 0.5)
                },
                Stroke = new SolidColorBrush(Color.FromArgb(220, 0, 0, 0)),
                StrokeThickness = 2.5,
                StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            };

            // Rotate chevron to point in arrow direction
            chevron.RenderTransform = new RotateTransform(angle * 180 / Math.PI, chevronX, chevronY);
            ArrowCanvas.Children.Add(chevron);
        }

        private void CheckOpeningMove(string previousFen, string currentFen)
        {
            if (!_openingTrainerEnabled || _selectedOpening == null) return;
            if (_openingDeviated) return;  // Already deviated, stop checking
            if (_openingMoveIndex >= _selectedOpening.Moves.Length) return;

            // Detect what move was made by comparing FENs
            string? detectedMove = DetectMoveFromFen(previousFen, currentFen);
            if (detectedMove == null) return;

            string expectedMove = _selectedOpening.Moves[_openingMoveIndex];

            // Check if the move matches (handle promotions)
            bool matches = detectedMove.Equals(expectedMove, StringComparison.OrdinalIgnoreCase) ||
                          (detectedMove.Length >= 4 && expectedMove.Length >= 4 &&
                           detectedMove.Substring(0, 4).Equals(expectedMove.Substring(0, 4), StringComparison.OrdinalIgnoreCase));

            if (matches)
            {
                _openingMoveIndex++;
                Log($"Opening move {_openingMoveIndex} correct: {detectedMove}");
            }
            else
            {
                // Player or opponent deviated from the opening
                _openingDeviated = true;
                Log($"Opening deviation: expected {expectedMove}, got {detectedMove}");
            }

            UpdateOpeningTrainerDisplay();
        }

        private string? DetectMoveFromFen(string prevFen, string currFen)
        {
            if (string.IsNullOrEmpty(prevFen) || string.IsNullOrEmpty(currFen)) return null;

            // Parse the board positions from FEN
            var prevBoard = ParseFenBoard(prevFen.Split(' ')[0]);
            var currBoard = ParseFenBoard(currFen.Split(' ')[0]);

            if (prevBoard == null || currBoard == null) return null;

            // Two-pass approach: First find where pieces left, then where they arrived
            // This fixes the bug where we might encounter the destination before the source

            // Pass 1: Find all squares where pieces LEFT (became empty)
            string fromSquare = "";
            char movedPiece = ' ';

            for (int rank = 0; rank < 8; rank++)
            {
                for (int file = 0; file < 8; file++)
                {
                    char prev = prevBoard[rank, file];
                    char curr = currBoard[rank, file];

                    if (prev != ' ' && curr == ' ')
                    {
                        // A piece left this square
                        fromSquare = $"{(char)('a' + file)}{8 - rank}";
                        movedPiece = prev;
                    }
                }
            }

            if (string.IsNullOrEmpty(fromSquare)) return null;

            // Pass 2: Find where the piece arrived
            string toSquare = "";

            for (int rank = 0; rank < 8; rank++)
            {
                for (int file = 0; file < 8; file++)
                {
                    char prev = prevBoard[rank, file];
                    char curr = currBoard[rank, file];

                    if (prev != curr && curr != ' ')
                    {
                        // A piece is now here that wasn't before (or different piece due to capture)
                        // Check: empty before, OR different piece type, OR same type but different color (capture)
                        bool isPieceArrival = prev == ' ' ||
                                              char.ToLower(prev) != char.ToLower(curr) ||
                                              (prev != curr && char.IsUpper(prev) != char.IsUpper(curr));  // Same type, different color (pawn takes pawn)

                        if (isPieceArrival)
                        {
                            // Check if this matches the moved piece (or is a promotion)
                            if (char.ToLower(curr) == char.ToLower(movedPiece) ||
                                (char.ToLower(movedPiece) == 'p' && char.ToLower(curr) != 'p'))  // Promotion
                            {
                                toSquare = $"{(char)('a' + file)}{8 - rank}";
                            }
                        }
                    }
                }
            }

            // Handle castling (rook also moves)
            if (movedPiece == 'K' || movedPiece == 'k')
            {
                if (fromSquare == "e1" && toSquare == "g1") return "e1g1";
                if (fromSquare == "e1" && toSquare == "c1") return "e1c1";
                if (fromSquare == "e8" && toSquare == "g8") return "e8g8";
                if (fromSquare == "e8" && toSquare == "c8") return "e8c8";
            }

            if (!string.IsNullOrEmpty(fromSquare) && !string.IsNullOrEmpty(toSquare))
            {
                Log($"Detected move: {fromSquare}{toSquare} (piece: {movedPiece})");
                return fromSquare + toSquare;
            }

            return null;
        }

        private void CheckBrilliantMove(string previousFen, string currentFen)
        {
            if (!_brilliantMoveEnabled) return;
            if (_preMoveMoves.Count == 0)
            {
                Log("Brilliant check skipped: no pre-move analysis available");
                return;
            }

            // Detect what move was played
            string? playedMove = DetectMoveFromFen(previousFen, currentFen);
            if (playedMove == null || playedMove.Length < 4)
            {
                Log($"Brilliant check skipped: could not detect move");
                return;
            }

            // Normalize move to lowercase for consistency
            playedMove = playedMove.ToLower();

            // Parse FEN to determine whose turn it was (more robust than Contains)
            string[] fenParts = previousFen.Split(' ');
            if (fenParts.Length < 2)
            {
                Log("Brilliant check skipped: invalid FEN format");
                return;
            }
            bool wasWhiteToMove = fenParts[1] == "w";
            bool wasPlayerTurn = wasWhiteToMove == _playerIsWhite;

            if (!wasPlayerTurn)
            {
                Log($"Brilliant check skipped: was opponent's move");
                return;
            }

            // Get the pre-move board to detect sacrifice
            var prevBoard = ParseFenBoard(fenParts[0]);
            if (prevBoard == null)
            {
                Log("Brilliant check skipped: could not parse board");
                return;
            }

            // Parse move coordinates with validation
            int fromFile = playedMove[0] - 'a';
            int fromRank = playedMove[1] - '1';
            int toFile = playedMove[2] - 'a';
            int toRank = playedMove[3] - '1';

            // Bounds check to prevent crashes
            if (fromFile < 0 || fromFile > 7 || fromRank < 0 || fromRank > 7 ||
                toFile < 0 || toFile > 7 || toRank < 0 || toRank > 7)
            {
                Log($"Brilliant check skipped: invalid move coordinates {playedMove}");
                return;
            }

            // Get the piece that moved and the captured piece (if any)
            char movedPiece = prevBoard[7 - fromRank, fromFile];
            char capturedPiece = prevBoard[7 - toRank, toFile];

            // Check if the played move was among the top engine recommendations
            bool isBestMove = false;
            bool isTopChoice = false;
            int moveRank = -1;

            for (int i = 0; i < _preMoveMoves.Count; i++)
            {
                string engineMove = _preMoveMoves[i].Move?.ToLower() ?? "";
                if (engineMove.Length >= 4)
                {
                    // Compare moves - for promotions, compare full move if available
                    bool movesMatch = playedMove.Length >= 5 && engineMove.Length >= 5
                        ? playedMove.Equals(engineMove, StringComparison.OrdinalIgnoreCase)
                        : playedMove.Substring(0, 4).Equals(engineMove.Substring(0, 4), StringComparison.OrdinalIgnoreCase);

                    if (movesMatch)
                    {
                        moveRank = i;
                        if (i == 0) isBestMove = true;
                        if (i < 2) isTopChoice = true;
                        break;
                    }
                }
            }

            // Log for debugging
            Log($"Brilliant check: move={playedMove}, rank={moveRank}, isBest={isBestMove}, isTop={isTopChoice}");

            // Must be among top 2 moves to be considered
            if (!isTopChoice)
            {
                _preMoveMoves.Clear();
                return;
            }

            bool isSacrifice = false;
            bool isGoodSacrifice = false;
            bool isQuietBrilliant = false;

            if (capturedPiece != ' ')
            {
                // It's a capture - check if it's a sacrifice
                int movedValue = GetPieceValue(char.ToLower(movedPiece));
                int capturedValue = GetPieceValue(char.ToLower(capturedPiece));

                // It's a sacrifice if we're trading down (giving more than taking)
                isSacrifice = movedValue > capturedValue + 100;  // 1+ pawn sacrifice

                if (isSacrifice && _preMoveMoves.Count > 0)
                {
                    // Check if position is still good after the sacrifice
                    // Engine score is always from white's perspective
                    int rawScore = _preMoveMoves[0].Score;
                    int evalForPlayer = _playerIsWhite ? rawScore : -rawScore;
                    isGoodSacrifice = evalForPlayer > -200;  // Not losing more than 2 pawns from player's view
                    Log($"Sacrifice detected: movedValue={movedValue}, capturedValue={capturedValue}, evalForPlayer={evalForPlayer}");
                }
            }
            else
            {
                // Non-capture (quiet) move - can be brilliant if it leads to forced mate
                if (_preMoveMoves.Count > 0)
                {
                    var bestMove = _preMoveMoves[0];
                    // Brilliant if it leads to mate in 5 or fewer moves
                    if (bestMove.IsMate && bestMove.MateIn > 0 && bestMove.MateIn <= 5)
                    {
                        isQuietBrilliant = true;
                        Log($"Quiet brilliant: mate in {bestMove.MateIn}");
                    }
                }
            }

            // Additional brilliant move criteria
            bool isSurprisingMove = false;
            bool isDefensiveSave = false;

            if (_preMoveMoves.Count >= 2)
            {
                var bestMove = _preMoveMoves[0];
                var secondBest = _preMoveMoves[1];

                // 1. "Only move" - the best move is MUCH better than alternatives
                if (bestMove.IsMate && !secondBest.IsMate)
                {
                    // Best move is mate, second best isn't - definitely surprising
                    isSurprisingMove = true;
                    Log("Surprising move: only move that gives mate");
                }
                else if (!bestMove.IsMate && !secondBest.IsMate)
                {
                    // Both are regular scores - check if 200+ cp difference
                    int scoreDiff = Math.Abs(bestMove.Score - secondBest.Score);
                    if (scoreDiff >= 200)
                    {
                        isSurprisingMove = true;
                        Log($"Surprising move: {scoreDiff}cp better than second best");
                    }
                }

                // 2. Defensive save - this move holds a difficult position
                if (!bestMove.IsMate && !secondBest.IsMate)
                {
                    int evalBest = _playerIsWhite ? bestMove.Score : -bestMove.Score;
                    int evalSecond = _playerIsWhite ? secondBest.Score : -secondBest.Score;

                    // Position after best move is holdable (-50 to +200 for player)
                    // But second best is losing badly (< -300 for player)
                    if (evalBest >= -50 && evalBest <= 200 && evalSecond < -300)
                    {
                        isDefensiveSave = true;
                        Log($"Defensive save: best={evalBest}, second={evalSecond}");
                    }
                }
            }

            // Determine if move is brilliant
            bool isBrilliant = isBestMove && (
                (isSacrifice && isGoodSacrifice) ||  // Classic brilliant sacrifice
                isQuietBrilliant ||                   // Quiet move leading to forced mate
                isSurprisingMove ||                   // "Only move" that's much better than alternatives
                isDefensiveSave                       // Defensive resource saving a bad position
            );

            if (isBrilliant)
            {
                _lastBrilliantMove = FormatMove(playedMove);
                _lastBrilliantTime = DateTime.Now;

                // Track brilliant type for game history
                if (isSacrifice && isGoodSacrifice) _currentBrilliantType = "sacrifice";
                else if (isQuietBrilliant) _currentBrilliantType = "quiet_mate";
                else if (isSurprisingMove) _currentBrilliantType = "surprising";
                else if (isDefensiveSave) _currentBrilliantType = "defensive";
                else _currentBrilliantType = "unknown";

                Log($"BRILLIANT MOVE: {playedMove}! Sacrifice={isSacrifice && isGoodSacrifice}, Quiet={isQuietBrilliant}, Surprising={isSurprisingMove}, Defense={isDefensiveSave}");
                ShowBrilliantNotification(playedMove);
            }
            else if (isBestMove)
            {
                Log($"Best move: {playedMove}");
            }

            // Clear pre-move analysis
            _preMoveMoves.Clear();
        }

        private int GetPieceValue(char piece)
        {
            return piece switch
            {
                'p' => 100,   // Pawn
                'n' => 320,   // Knight
                'b' => 330,   // Bishop
                'r' => 500,   // Rook
                'q' => 900,   // Queen
                'k' => 20000, // King
                _ => 0
            };
        }

        private void ShowBrilliantNotification(string move)
        {
            // Chess.com-style brilliant move notification with animations
            var notification = new Border
            {
                Background = new LinearGradientBrush
                {
                    StartPoint = new Point(0, 0),
                    EndPoint = new Point(1, 1),
                    GradientStops = new GradientStopCollection
                    {
                        new GradientStop(Color.FromArgb(250, 26, 188, 156), 0),    // Teal
                        new GradientStop(Color.FromArgb(250, 52, 152, 219), 0.5),  // Blue
                        new GradientStop(Color.FromArgb(250, 155, 89, 182), 1)     // Purple
                    }
                },
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(24, 16, 24, 16),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                BorderBrush = new SolidColorBrush(Color.FromArgb(150, 255, 255, 255)),
                BorderThickness = new Thickness(2),
                Effect = new System.Windows.Media.Effects.DropShadowEffect
                {
                    Color = Color.FromRgb(26, 188, 156),
                    BlurRadius = 40,
                    ShadowDepth = 0,
                    Opacity = 0.9
                },
                RenderTransform = new ScaleTransform(0.8, 0.8),
                RenderTransformOrigin = new Point(0.5, 0.5),
                Opacity = 0
            };

            var stack = new StackPanel { Orientation = Orientation.Horizontal };

            // Diamond icon container (chess.com style)
            var iconBorder = new Border
            {
                Width = 44,
                Height = 44,
                Background = new LinearGradientBrush
                {
                    StartPoint = new Point(0, 0),
                    EndPoint = new Point(1, 1),
                    GradientStops = new GradientStopCollection
                    {
                        new GradientStop(Color.FromArgb(255, 0, 255, 255), 0),     // Cyan
                        new GradientStop(Color.FromArgb(255, 100, 200, 255), 1)    // Light blue
                    }
                },
                CornerRadius = new CornerRadius(8),
                Margin = new Thickness(0, 0, 14, 0),
                Effect = new System.Windows.Media.Effects.DropShadowEffect
                {
                    Color = Color.FromRgb(0, 255, 255),
                    BlurRadius = 15,
                    ShadowDepth = 0,
                    Opacity = 0.6
                }
            };

            // Diamond shape rotated 45 degrees
            var diamond = new Border
            {
                Width = 22,
                Height = 22,
                Background = new SolidColorBrush(Colors.White),
                RenderTransform = new RotateTransform(45),
                RenderTransformOrigin = new Point(0.5, 0.5),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                CornerRadius = new CornerRadius(3)
            };
            iconBorder.Child = diamond;
            stack.Children.Add(iconBorder);

            var textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };

            var titleText = new TextBlock
            {
                Text = "BRILLIANT!",
                FontSize = 22,
                FontWeight = FontWeights.ExtraBold,
                Foreground = Brushes.White,
                Effect = new System.Windows.Media.Effects.DropShadowEffect
                {
                    Color = Colors.Black,
                    BlurRadius = 3,
                    ShadowDepth = 1,
                    Opacity = 0.5
                }
            };
            textStack.Children.Add(titleText);

            var moveText = new TextBlock
            {
                Text = FormatMove(move),
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(200, 255, 255)),
                Margin = new Thickness(0, 2, 0, 0)
            };
            textStack.Children.Add(moveText);

            stack.Children.Add(textStack);
            notification.Child = stack;

            // Position at center of board
            double centerX = _boardWidth > 0 ? _boardX + _boardWidth / 2 - 100 : 200;
            double centerY = _boardHeight > 0 ? _boardY + _boardHeight / 2 - 40 : 200;
            Canvas.SetLeft(notification, centerX);
            Canvas.SetTop(notification, centerY);

            ArrowCanvas.Children.Add(notification);

            // Animate in: scale up and fade in
            var scaleTransform = notification.RenderTransform as ScaleTransform;
            var scaleXAnim = new System.Windows.Media.Animation.DoubleAnimation(0.8, 1.0, TimeSpan.FromMilliseconds(300))
            {
                EasingFunction = new System.Windows.Media.Animation.ElasticEase { Oscillations = 1, Springiness = 8 }
            };
            var scaleYAnim = new System.Windows.Media.Animation.DoubleAnimation(0.8, 1.0, TimeSpan.FromMilliseconds(300))
            {
                EasingFunction = new System.Windows.Media.Animation.ElasticEase { Oscillations = 1, Springiness = 8 }
            };
            var fadeInAnim = new System.Windows.Media.Animation.DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200));

            scaleTransform?.BeginAnimation(ScaleTransform.ScaleXProperty, scaleXAnim);
            scaleTransform?.BeginAnimation(ScaleTransform.ScaleYProperty, scaleYAnim);
            notification.BeginAnimation(OpacityProperty, fadeInAnim);

            // Auto-dismiss after 3 seconds with fade out
            var dismissTimer = new System.Windows.Threading.DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(3)
            };
            dismissTimer.Tick += (s, e) =>
            {
                dismissTimer.Stop();

                // Fade out animation
                var fadeOutAnim = new System.Windows.Media.Animation.DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(400));
                fadeOutAnim.Completed += (s2, e2) =>
                {
                    ArrowCanvas.Children.Remove(notification);
                };
                notification.BeginAnimation(OpacityProperty, fadeOutAnim);
            };
            dismissTimer.Start();
        }

        private char[,]? ParseFenBoard(string fenBoard)
        {
            var board = new char[8, 8];
            for (int i = 0; i < 8; i++)
                for (int j = 0; j < 8; j++)
                    board[i, j] = ' ';

            var ranks = fenBoard.Split('/');
            if (ranks.Length != 8) return null;

            for (int rank = 0; rank < 8; rank++)
            {
                int file = 0;
                foreach (char c in ranks[rank])
                {
                    if (char.IsDigit(c))
                    {
                        file += c - '0';
                    }
                    else
                    {
                        if (file < 8)
                            board[rank, file] = c;
                        file++;
                    }
                }
            }

            return board;
        }

        #endregion
    }

    #region Data Classes

    public class PositionData
    {
        public string? fen { get; set; }
        public BoardRect? board { get; set; }
        public bool flipped { get; set; }
        public string? url { get; set; }
        public bool gameOver { get; set; }
    }

    public class BoardRect
    {
        public double x { get; set; }
        public double y { get; set; }
        public double width { get; set; }
        public double height { get; set; }
    }

    public class MoveInfo
    {
        public int Rank { get; set; }
        public string Move { get; set; } = "";
        public int Score { get; set; }
        public bool IsMate { get; set; }
        public int MateIn { get; set; }
        public string PvLine { get; set; } = "";
        public int WdlWin { get; set; }
        public int WdlDraw { get; set; }
        public int WdlLoss { get; set; }
    }

    public class OverlayConfig
    {
        public bool ShowArrows { get; set; } = true;
        public bool ShowEvalBar { get; set; } = true;
        public bool ShowAnalysis { get; set; } = true;
        public int AnalysisDepth { get; set; } = 12;
        public double? EvalBarX { get; set; }
        public double? EvalBarY { get; set; }
        public double? StatusX { get; set; }
        public double? StatusY { get; set; }
        public double? AnalysisX { get; set; }
        public double? AnalysisY { get; set; }
        public double? OpeningTrainerX { get; set; }
        public double? OpeningTrainerY { get; set; }
        public double? HistoryPanelX { get; set; }
        public double? HistoryPanelY { get; set; }
        public double? ReplayPanelX { get; set; }
        public double? ReplayPanelY { get; set; }
        public double? SettingsMenuX { get; set; }
        public double? SettingsMenuY { get; set; }
        public double? LiveGamePanelX { get; set; }
        public double? LiveGamePanelY { get; set; }
        public bool ShowLiveGame { get; set; } = true;
        // Panel widths
        public double AnalysisPanelWidth { get; set; } = 220;
        public double LiveGamePanelWidth { get; set; } = 200;
        public double ReplayPanelWidth { get; set; } = 230;
        public double HistoryPanelWidth { get; set; } = 280;
        // Panel heights
        public double AnalysisPanelHeight { get; set; } = 200;
        public double LiveGamePanelHeight { get; set; } = 200;
        public double ReplayPanelHeight { get; set; } = 350;
        public double HistoryPanelHeight { get; set; } = 500;
        // Eval bar size
        public double EvalBarWidth { get; set; } = 36;
        public double EvalBarHeight { get; set; } = 320;
        // Settings panel size
        public double SettingsWidth { get; set; } = 280;
        public double SettingsHeight { get; set; } = 600;
        // Opening panel size
        public double OpeningPanelWidth { get; set; } = 250;
        public double OpeningPanelHeight { get; set; } = 120;
        // Keybind
        public int MenuOpenKey { get; set; } = 0x2D; // INSERT
        public string? SelectedOpening { get; set; }
        public bool OpeningTrainerEnabled { get; set; } = false;
        public bool BrilliantMoveEnabled { get; set; } = true;
    }

    public class ChessOpening
    {
        public string Name { get; set; } = "";
        public string Eco { get; set; } = "";
        public bool ForWhite { get; set; } = true;  // true = opening for white, false = for black
        public string[] Moves { get; set; } = Array.Empty<string>();  // UCI moves
        public string Description { get; set; } = "";
    }

    public static class OpeningsDatabase
    {
        public static List<ChessOpening> Openings = new List<ChessOpening>
        {
            // ============= WHITE OPENINGS =============

            // Italian Game - Giuoco Piano main line
            new ChessOpening
            {
                Name = "Italian Game",
                Eco = "C54",
                ForWhite = true,
                Moves = new[] { "e2e4", "e7e5", "g1f3", "b8c6", "f1c4", "f8c5", "c2c3", "g8f6", "d2d4", "e5d4", "c3d4", "c5b4" },
                Description = "Italian Game main line - rapid piece development with central control"
            },

            // Ruy Lopez - Morphy Defense main line
            new ChessOpening
            {
                Name = "Ruy Lopez",
                Eco = "C78",
                ForWhite = true,
                Moves = new[] { "e2e4", "e7e5", "g1f3", "b8c6", "f1b5", "a7a6", "b5a4", "g8f6", "e1g1", "f8e7", "f1e1", "b7b5", "a4b3", "d7d6", "c2c3", "e8g8" },
                Description = "Ruy Lopez Morphy Defense - classic positional pressure"
            },

            // King's Gambit Accepted
            new ChessOpening
            {
                Name = "King's Gambit",
                Eco = "C36",
                ForWhite = true,
                Moves = new[] { "e2e4", "e7e5", "f2f4", "e5f4", "g1f3", "d7d5", "e4d5", "g8f6", "f1c4", "f6d5", "e1g1" },
                Description = "King's Gambit Accepted - aggressive attack with piece activity"
            },

            // Queen's Gambit Declined main line
            new ChessOpening
            {
                Name = "Queen's Gambit Declined",
                Eco = "D35",
                ForWhite = true,
                Moves = new[] { "d2d4", "d7d5", "c2c4", "e7e6", "b1c3", "g8f6", "c1g5", "f8e7", "e2e3", "e8g8", "g1f3", "h7h6", "g5h4", "b7b6" },
                Description = "Opponent plays e6 to decline - strategic pressure on d5"
            },

            // Queen's Gambit Accepted - opponent takes the pawn
            new ChessOpening
            {
                Name = "Queen's Gambit Accepted",
                Eco = "D20",
                ForWhite = true,
                Moves = new[] { "d2d4", "d7d5", "c2c4", "d5c4", "e2e4", "e7e5", "g1f3", "e5d4", "f1c4", "b8c6", "e1g1", "f8e7" },
                Description = "Opponent takes c4 - play e4 to dominate center"
            },

            // London System full setup
            new ChessOpening
            {
                Name = "London System",
                Eco = "D02",
                ForWhite = true,
                Moves = new[] { "d2d4", "d7d5", "c1f4", "g8f6", "e2e3", "c7c5", "c2c3", "b8c6", "b1d2", "e7e6", "g1f3", "f8d6", "f4g3" },
                Description = "London System - solid pyramid structure with Bf4"
            },

            // Vienna Game main line
            new ChessOpening
            {
                Name = "Vienna Game",
                Eco = "C28",
                ForWhite = true,
                Moves = new[] { "e2e4", "e7e5", "b1c3", "g8f6", "f1c4", "b8c6", "d2d3", "f8b4", "c1g5", "h7h6", "g5f6", "d8f6", "c3d5" },
                Description = "Vienna Game - flexible development with attacking chances"
            },

            // Scotch Game main line
            new ChessOpening
            {
                Name = "Scotch Game",
                Eco = "C45",
                ForWhite = true,
                Moves = new[] { "e2e4", "e7e5", "g1f3", "b8c6", "d2d4", "e5d4", "f3d4", "f8c5", "c2c3", "d8f6", "d4b3", "c5b6", "b1a3" },
                Description = "Scotch Game - open game with central space advantage"
            },

            // English Opening main line
            new ChessOpening
            {
                Name = "English Opening",
                Eco = "A20",
                ForWhite = true,
                Moves = new[] { "c2c4", "e7e5", "b1c3", "g8f6", "g1f3", "b8c6", "g2g3", "d7d5", "c4d5", "f6d5", "f1g2", "d5b6", "e1g1", "f8e7" },
                Description = "English Opening - flexible flank control into center"
            },

            // Catalan Opening main line
            new ChessOpening
            {
                Name = "Catalan Opening",
                Eco = "E05",
                ForWhite = true,
                Moves = new[] { "d2d4", "d7d5", "c2c4", "e7e6", "g2g3", "g8f6", "f1g2", "f8e7", "g1f3", "e8g8", "e1g1", "d5c4", "d1c2", "a7a6", "c2c4" },
                Description = "Catalan Opening - powerful fianchetto bishop pressure"
            },

            // ============= BLACK OPENINGS =============

            // Sicilian Dragon main line
            new ChessOpening
            {
                Name = "Sicilian Defense",
                Eco = "B72",
                ForWhite = false,
                Moves = new[] { "e2e4", "c7c5", "g1f3", "d7d6", "d2d4", "c5d4", "f3d4", "g8f6", "b1c3", "g7g6", "c1e3", "f8g7", "f2f3", "e8g8" },
                Description = "Sicilian Dragon - fianchetto with kingside attack potential"
            },

            // Sicilian Najdorf
            new ChessOpening
            {
                Name = "Sicilian Najdorf",
                Eco = "B90",
                ForWhite = false,
                Moves = new[] { "e2e4", "c7c5", "g1f3", "d7d6", "d2d4", "c5d4", "f3d4", "g8f6", "b1c3", "a7a6", "c1e3", "e7e5", "d4b3", "c8e6", "f2f3", "f8e7" },
                Description = "Sicilian Najdorf - most aggressive and popular Sicilian"
            },

            // French Defense Winawer
            new ChessOpening
            {
                Name = "French Defense",
                Eco = "C17",
                ForWhite = false,
                Moves = new[] { "e2e4", "e7e6", "d2d4", "d7d5", "b1c3", "f8b4", "e4e5", "c7c5", "a2a3", "b4c3", "b2c3", "g8e7", "d1g4", "e8g8" },
                Description = "French Winawer - counterattacking the center"
            },

            // Caro-Kann Classical
            new ChessOpening
            {
                Name = "Caro-Kann Defense",
                Eco = "B18",
                ForWhite = false,
                Moves = new[] { "e2e4", "c7c6", "d2d4", "d7d5", "b1c3", "d5e4", "c3e4", "c8f5", "e4g3", "f5g6", "h2h4", "h7h6", "g1f3", "b8d7", "h4h5", "g6h7" },
                Description = "Caro-Kann Classical - solid structure with active bishop"
            },

            // King's Indian main line
            new ChessOpening
            {
                Name = "King's Indian Defense",
                Eco = "E92",
                ForWhite = false,
                Moves = new[] { "d2d4", "g8f6", "c2c4", "g7g6", "b1c3", "f8g7", "e2e4", "d7d6", "g1f3", "e8g8", "f1e2", "e7e5", "e1g1", "b8c6", "d4d5", "c6e7" },
                Description = "King's Indian Classical - powerful kingside attack setup"
            },

            // Nimzo-Indian main line
            new ChessOpening
            {
                Name = "Nimzo-Indian Defense",
                Eco = "E32",
                ForWhite = false,
                Moves = new[] { "d2d4", "g8f6", "c2c4", "e7e6", "b1c3", "f8b4", "d1c2", "e8g8", "a2a3", "b4c3", "c2c3", "b7b6", "c1g5", "c8b7", "g1f3" },
                Description = "Nimzo-Indian Classical - flexible piece play with doubled pawns"
            },

            // Scandinavian main line
            new ChessOpening
            {
                Name = "Scandinavian Defense",
                Eco = "B01",
                ForWhite = false,
                Moves = new[] { "e2e4", "d7d5", "e4d5", "d8d5", "b1c3", "d5a5", "d2d4", "g8f6", "g1f3", "c8f5", "f1c4", "e7e6", "c1d2", "c7c6", "d1e2" },
                Description = "Scandinavian Defense - early queen activity with solid structure"
            },

            // Pirc Defense Austrian Attack setup
            new ChessOpening
            {
                Name = "Pirc Defense",
                Eco = "B09",
                ForWhite = false,
                Moves = new[] { "e2e4", "d7d6", "d2d4", "g8f6", "b1c3", "g7g6", "f2f4", "f8g7", "g1f3", "e8g8", "f1d3", "b8a6", "e1g1", "c7c5" },
                Description = "Pirc Defense - flexible hypermodern counterattacking"
            },

            // Slav main line
            new ChessOpening
            {
                Name = "Slav Defense",
                Eco = "D17",
                ForWhite = false,
                Moves = new[] { "d2d4", "d7d5", "c2c4", "c7c6", "g1f3", "g8f6", "b1c3", "d5c4", "a2a4", "c8f5", "f3e5", "b8d7", "e5c4", "d8c7", "g2g3", "e7e5" },
                Description = "Slav Defense - solid pawn structure with active pieces"
            },

            // Dutch Defense Leningrad
            new ChessOpening
            {
                Name = "Dutch Defense",
                Eco = "A87",
                ForWhite = false,
                Moves = new[] { "d2d4", "f7f5", "c2c4", "g8f6", "g2g3", "g7g6", "f1g2", "f8g7", "g1f3", "e8g8", "e1g1", "d7d6", "b1c3", "b8c6" },
                Description = "Dutch Leningrad - kingside fianchetto with f5 thrust"
            },

            // Grunfeld Exchange
            new ChessOpening
            {
                Name = "Grunfeld Defense",
                Eco = "D85",
                ForWhite = false,
                Moves = new[] { "d2d4", "g8f6", "c2c4", "g7g6", "b1c3", "d7d5", "c4d5", "f6d5", "e2e4", "d5c3", "b2c3", "f8g7", "g1f3", "c7c5", "f1e2", "b8c6" },
                Description = "Grunfeld Exchange - attacking white's center with piece pressure"
            },

            // ============= ADDITIONAL WHITE OPENINGS =============

            // Evans Gambit
            new ChessOpening
            {
                Name = "Evans Gambit",
                Eco = "C51",
                ForWhite = true,
                Moves = new[] { "e2e4", "e7e5", "g1f3", "b8c6", "f1c4", "f8c5", "b2b4", "c5b4", "c2c3", "b4a5", "d2d4", "e5d4", "e1g1", "d7d6" },
                Description = "Evans Gambit - pawn sacrifice for rapid development and attack"
            },

            // Smith-Morra Gambit
            new ChessOpening
            {
                Name = "Smith-Morra Gambit",
                Eco = "B21",
                ForWhite = true,
                Moves = new[] { "e2e4", "c7c5", "d2d4", "c5d4", "c2c3", "d4c3", "b1c3", "b8c6", "g1f3", "d7d6", "f1c4", "e7e6", "e1g1", "g8f6" },
                Description = "Smith-Morra Gambit - aggressive anti-Sicilian with piece activity"
            },

            // Fried Liver Attack
            new ChessOpening
            {
                Name = "Fried Liver Attack",
                Eco = "C57",
                ForWhite = true,
                Moves = new[] { "e2e4", "e7e5", "g1f3", "b8c6", "f1c4", "g8f6", "f3g5", "d7d5", "e4d5", "f6d5", "g5f7" },
                Description = "Fried Liver Attack - knight sacrifice for devastating attack"
            },

            // Trompowsky Attack
            new ChessOpening
            {
                Name = "Trompowsky Attack",
                Eco = "A45",
                ForWhite = true,
                Moves = new[] { "d2d4", "g8f6", "c1g5", "f6e4", "g5f4", "d7d5", "f2f3", "e4f6", "b1c3", "e7e6", "e2e4", "f8b4" },
                Description = "Trompowsky Attack - aggressive bishop sortie disrupting development"
            },

            // Bird's Opening
            new ChessOpening
            {
                Name = "Bird's Opening",
                Eco = "A02",
                ForWhite = true,
                Moves = new[] { "f2f4", "d7d5", "g1f3", "g8f6", "e2e3", "g7g6", "b2b3", "f8g7", "c1b2", "e8g8", "f1e2", "c7c5" },
                Description = "Bird's Opening - kingside attack with f4"
            },

            // Colle System
            new ChessOpening
            {
                Name = "Colle System",
                Eco = "D05",
                ForWhite = true,
                Moves = new[] { "d2d4", "d7d5", "g1f3", "g8f6", "e2e3", "e7e6", "f1d3", "c7c5", "c2c3", "b8c6", "b1d2", "f8d6", "e1g1" },
                Description = "Colle System - solid setup aiming for e4 breakthrough"
            },

            // Four Knights Game
            new ChessOpening
            {
                Name = "Four Knights Game",
                Eco = "C47",
                ForWhite = true,
                Moves = new[] { "e2e4", "e7e5", "g1f3", "b8c6", "b1c3", "g8f6", "d2d4", "e5d4", "f3d4", "f8b4", "d4c6", "b7c6", "f1d3" },
                Description = "Four Knights Game - classical symmetric development"
            },

            // Alapin Sicilian
            new ChessOpening
            {
                Name = "Alapin Sicilian",
                Eco = "B22",
                ForWhite = true,
                Moves = new[] { "e2e4", "c7c5", "c2c3", "d7d5", "e4d5", "d8d5", "d2d4", "g8f6", "g1f3", "c8g4", "f1e2", "e7e6", "e1g1" },
                Description = "Alapin Sicilian - solid anti-Sicilian with d4"
            },

            // Grand Prix Attack
            new ChessOpening
            {
                Name = "Grand Prix Attack",
                Eco = "B23",
                ForWhite = true,
                Moves = new[] { "e2e4", "c7c5", "b1c3", "b8c6", "f2f4", "g7g6", "g1f3", "f8g7", "f1c4", "e7e6", "f4f5" },
                Description = "Grand Prix Attack - aggressive f4 attack against Sicilian"
            },

            // ============= ADDITIONAL BLACK OPENINGS =============

            // Sicilian Sveshnikov
            new ChessOpening
            {
                Name = "Sicilian Sveshnikov",
                Eco = "B33",
                ForWhite = false,
                Moves = new[] { "e2e4", "c7c5", "g1f3", "b8c6", "d2d4", "c5d4", "f3d4", "g8f6", "b1c3", "e7e5", "d4b5", "d7d6", "c1g5", "a7a6", "b5a3", "b7b5" },
                Description = "Sicilian Sveshnikov - dynamic pawn structure with active pieces"
            },

            // Alekhine Defense
            new ChessOpening
            {
                Name = "Alekhine Defense",
                Eco = "B03",
                ForWhite = false,
                Moves = new[] { "e2e4", "g8f6", "e4e5", "f6d5", "d2d4", "d7d6", "g1f3", "c8g4", "f1e2", "e7e6", "e1g1", "f8e7", "c2c4", "d5b6" },
                Description = "Alekhine Defense - provocative knight luring pawns forward"
            },

            // Modern Defense
            new ChessOpening
            {
                Name = "Modern Defense",
                Eco = "B06",
                ForWhite = false,
                Moves = new[] { "e2e4", "g7g6", "d2d4", "f8g7", "b1c3", "d7d6", "f2f4", "g8f6", "g1f3", "e8g8", "f1d3", "b8a6", "e1g1", "c7c5" },
                Description = "Modern Defense - flexible hypermodern approach"
            },

            // Budapest Gambit
            new ChessOpening
            {
                Name = "Budapest Gambit",
                Eco = "A52",
                ForWhite = false,
                Moves = new[] { "d2d4", "g8f6", "c2c4", "e7e5", "d4e5", "f6g4", "g1f3", "f8c5", "e2e3", "b8c6", "f1e2", "g4e5", "f3e5", "c6e5" },
                Description = "Budapest Gambit - aggressive counter-gambit against 1.d4"
            },

            // Benko Gambit
            new ChessOpening
            {
                Name = "Benko Gambit",
                Eco = "A57",
                ForWhite = false,
                Moves = new[] { "d2d4", "g8f6", "c2c4", "c7c5", "d4d5", "b7b5", "c4b5", "a7a6", "b5a6", "g7g6", "b1c3", "c8a6", "e2e4", "a6f1", "e1f1", "d7d6" },
                Description = "Benko Gambit - long-term queenside pressure for pawn"
            },

            // Philidor Defense
            new ChessOpening
            {
                Name = "Philidor Defense",
                Eco = "C41",
                ForWhite = false,
                Moves = new[] { "e2e4", "e7e5", "g1f3", "d7d6", "d2d4", "g8f6", "b1c3", "b8d7", "f1c4", "f8e7", "e1g1", "e8g8", "a2a4", "c7c6" },
                Description = "Philidor Defense - solid but passive with d6"
            },

            // Petrov Defense
            new ChessOpening
            {
                Name = "Petrov Defense",
                Eco = "C42",
                ForWhite = false,
                Moves = new[] { "e2e4", "e7e5", "g1f3", "g8f6", "f3e5", "d7d6", "e5f3", "f6e4", "d2d4", "d6d5", "f1d3", "f8e7", "e1g1", "b8c6", "f1e1" },
                Description = "Petrov Defense - symmetrical and solid response to 1.e4"
            },

            // Semi-Slav Defense
            new ChessOpening
            {
                Name = "Semi-Slav Defense",
                Eco = "D43",
                ForWhite = false,
                Moves = new[] { "d2d4", "d7d5", "c2c4", "c7c6", "g1f3", "g8f6", "b1c3", "e7e6", "c1g5", "b8d7", "e2e3", "d8a5", "g5f6", "d7f6" },
                Description = "Semi-Slav Defense - solid with e6 and c6"
            },

            // Queen's Indian Defense
            new ChessOpening
            {
                Name = "Queen's Indian Defense",
                Eco = "E15",
                ForWhite = false,
                Moves = new[] { "d2d4", "g8f6", "c2c4", "e7e6", "g1f3", "b7b6", "g2g3", "c8a6", "b2b3", "f8b4", "c1d2", "b4e7", "f1g2", "c7c6" },
                Description = "Queen's Indian Defense - flexible with b6 fianchetto"
            },

            // Benoni Defense
            new ChessOpening
            {
                Name = "Benoni Defense",
                Eco = "A60",
                ForWhite = false,
                Moves = new[] { "d2d4", "g8f6", "c2c4", "c7c5", "d4d5", "e7e6", "b1c3", "e6d5", "c4d5", "d7d6", "e2e4", "g7g6", "g1f3", "f8g7" },
                Description = "Modern Benoni - dynamic with queenside play"
            },

            // Tarrasch Defense
            new ChessOpening
            {
                Name = "Tarrasch Defense",
                Eco = "D34",
                ForWhite = false,
                Moves = new[] { "d2d4", "d7d5", "c2c4", "e7e6", "b1c3", "c7c5", "c4d5", "e6d5", "g1f3", "b8c6", "g2g3", "g8f6", "f1g2", "f8e7" },
                Description = "Tarrasch Defense - isolated queen pawn with piece activity"
            },

            // Owen's Defense
            new ChessOpening
            {
                Name = "Owen's Defense",
                Eco = "B00",
                ForWhite = false,
                Moves = new[] { "e2e4", "b7b6", "d2d4", "c8b7", "b1c3", "e7e6", "g1f3", "f8b4", "f1d3", "g8f6", "d1e2", "d7d5" },
                Description = "Owen's Defense - hypermodern with early b6"
            }
        };
    }

    #endregion
}
