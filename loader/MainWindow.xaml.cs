using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace ChessLoader
{
    public partial class MainWindow : Window
    {
        // Fixed folder - enables caching
        private static readonly string AppFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ChessOverlay");

        private static readonly string LogFile = Path.Combine(AppFolder, "loader.log");

        private string _overlayPath = "";
        private string _stockfishPath = "";
        private Process? _overlayProcess;

        public MainWindow()
        {
            InitializeComponent();
            Loaded += MainWindow_Loaded;
        }

        private static void Log(string message)
        {
            try
            {
                var timestamp = DateTime.Now.ToString("HH:mm:ss.fff");
                var logLine = $"[{timestamp}] {message}{Environment.NewLine}";

                // Ensure directory exists
                var dir = Path.GetDirectoryName(LogFile);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                File.AppendAllText(LogFile, logLine);
            }
            catch { /* Ignore logging errors */ }
        }

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            var sw = Stopwatch.StartNew();
            Log("=== LOADER STARTED ===");

            try
            {
                await StartLoading();
                Log($"=== LOADER COMPLETE in {sw.ElapsedMilliseconds}ms ===");
            }
            catch (Exception ex)
            {
                Log($"FATAL ERROR: {ex}");
                ShowError($"Failed to start: {ex.Message}");
            }
        }

        private async Task StartLoading()
        {
            var sw = Stopwatch.StartNew();

            UpdateStatus("Starting...", 20);

            // Step 2: Create app folder (instant)
            Log($"App folder: {AppFolder}");
            if (!Directory.Exists(AppFolder))
            {
                Directory.CreateDirectory(AppFolder);
                Log("Created app folder");
            }

            _stockfishPath = Path.Combine(AppFolder, "stockfish.exe");
            _overlayPath = Path.Combine(AppFolder, "ChessOverlay.exe");

            // Step 3: Extract resources in PARALLEL with caching
            UpdateStatus("Loading resources...", 30);

            var extractSw = Stopwatch.StartNew();

            // Run both extractions in parallel
            var stockfishTask = ExtractResourceIfNeeded("ChessLoader.Resources.stockfish.exe", _stockfishPath);
            var overlayTask = ExtractResourceIfNeeded("ChessLoader.Resources.ChessOverlay.exe", _overlayPath);

            await Task.WhenAll(stockfishTask, overlayTask);

            Log($"Resources extracted/verified in {extractSw.ElapsedMilliseconds}ms");
            UpdateStatus("Resources ready", 80);

            // Launch overlay
            UpdateStatus("Launching...", 95);
            Log("Launching overlay...");

            if (!LaunchOverlay())
            {
                Log("Failed to launch overlay");
                ShowError("Failed to launch Chess Overlay");
                return;
            }

            UpdateStatus("Started!", 100);
            Log($"Total startup time: {sw.ElapsedMilliseconds}ms");

            // Brief moment to show success, then hide
            await Task.Delay(150);

            // Hide loader and wait
            this.Hide();
            Log("Loader hidden, waiting for overlay to close...");

            await WaitForOverlayToClose();

            Log("Overlay closed, cleaning up...");
            Application.Current.Shutdown();
        }

        private async Task ExtractResourceIfNeeded(string resourceName, string outputPath)
        {
            var assembly = Assembly.GetExecutingAssembly();

            using var stream = assembly.GetManifestResourceStream(resourceName);
            if (stream == null)
            {
                Log($"ERROR: Resource not found: {resourceName}");
                throw new Exception($"Resource not found: {resourceName}");
            }

            var resourceSize = stream.Length;
            var fileName = Path.GetFileName(outputPath);

            // Check if file exists and has correct size (fast cache check)
            if (File.Exists(outputPath))
            {
                var existingSize = new FileInfo(outputPath).Length;
                if (existingSize == resourceSize)
                {
                    Log($"CACHED: {fileName} ({resourceSize:N0} bytes) - skipping extraction");
                    return;
                }
                Log($"SIZE MISMATCH: {fileName} (existing: {existingSize}, expected: {resourceSize}) - re-extracting");
            }
            else
            {
                Log($"EXTRACTING: {fileName} ({resourceSize:N0} bytes)");
            }

            // Extract resource
            var extractSw = Stopwatch.StartNew();

            // Write to temp file first, then rename (atomic operation)
            var tempPath = outputPath + ".tmp";

            try
            {
                using (var fileStream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920))
                {
                    await stream.CopyToAsync(fileStream);
                }

                // Delete old file if exists
                if (File.Exists(outputPath))
                    File.Delete(outputPath);

                // Rename temp to final
                File.Move(tempPath, outputPath);

                Log($"EXTRACTED: {fileName} in {extractSw.ElapsedMilliseconds}ms");
            }
            catch (Exception ex)
            {
                Log($"EXTRACTION ERROR for {fileName}: {ex.Message}");

                // Cleanup temp file
                try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }

                throw;
            }
        }

        private bool LaunchOverlay()
        {
            try
            {
                // Verify files exist
                if (!File.Exists(_overlayPath))
                {
                    Log($"ERROR: Overlay not found at {_overlayPath}");
                    return false;
                }

                if (!File.Exists(_stockfishPath))
                {
                    Log($"ERROR: Stockfish not found at {_stockfishPath}");
                    return false;
                }

                var startInfo = new ProcessStartInfo
                {
                    FileName = _overlayPath,
                    WorkingDirectory = AppFolder,
                    UseShellExecute = false,
                    CreateNoWindow = false
                };

                Log($"Starting: {_overlayPath}");
                Log($"Working dir: {AppFolder}");

                _overlayProcess = Process.Start(startInfo);

                if (_overlayProcess == null)
                {
                    Log("ERROR: Process.Start returned null");
                    return false;
                }

                Log($"Overlay started with PID: {_overlayProcess.Id}");
                return true;
            }
            catch (Exception ex)
            {
                Log($"LAUNCH ERROR: {ex}");
                ShowError($"Failed to launch: {ex.Message}");
                return false;
            }
        }

        private async Task WaitForOverlayToClose()
        {
            if (_overlayProcess != null && !_overlayProcess.HasExited)
            {
                Log($"Waiting for overlay process (PID: {_overlayProcess.Id}) to exit...");
                await Task.Run(() => _overlayProcess.WaitForExit());
                Log($"Overlay exited with code: {_overlayProcess.ExitCode}");
            }
        }

        private void Cleanup()
        {
            Log("Cleanup started");
            try
            {
                if (_overlayProcess != null && !_overlayProcess.HasExited)
                {
                    Log("Killing overlay process...");
                    _overlayProcess.Kill();
                    _overlayProcess.WaitForExit(2000);
                }
            }
            catch (Exception ex)
            {
                Log($"Cleanup error: {ex.Message}");
            }

            // Note: We DON'T delete the extracted files anymore - they're cached for next time!
            Log("Cleanup complete (files cached for next launch)");
        }

        private void UpdateStatus(string message, int progress)
        {
            Dispatcher.Invoke(() =>
            {
                StatusText.Text = message;
                LoadingProgress.Value = progress;
            });
        }

        private void ShowError(string message)
        {
            Log($"SHOWING ERROR: {message}");
            Dispatcher.Invoke(() =>
            {
                StatusText.Text = message;
                StatusText.Foreground = new System.Windows.Media.SolidColorBrush(
                    System.Windows.Media.Color.FromRgb(239, 68, 68));
            });
        }

        private void Window_DragMove(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed)
            {
                DragMove();
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Log("User clicked close button");
            Cleanup();
            Application.Current.Shutdown();
        }

        protected override void OnClosed(EventArgs e)
        {
            Log("Window closing");
            Cleanup();
            base.OnClosed(e);
        }
    }
}
