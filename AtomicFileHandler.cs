using Microsoft.Extensions.Logging;

namespace AtomicFileHandlerTestApp;

/// <summary>
/// Handles atomic file operations using temporary files with automatic cleanup.
/// Based on the S3 Multipart Download Design Document requirements.
/// </summary>
public class AtomicFileHandler : IDisposable
{
    private readonly string _finalFilePath;
    private readonly ILogger<AtomicFileHandler>? _logger;
    private bool _isCompleted = false;
    private bool _isDisposed = false;
    private static readonly List<AtomicFileHandler> _activeHandlers = new();
    private static bool _processExitHandlerRegistered = false;
    private static readonly object _lockObject = new object();

    public string TempFilePath { get; }
    public string FinalFilePath => _finalFilePath;
    public bool IsCompleted => _isCompleted;
    public bool IsDisposed => _isDisposed;

    public AtomicFileHandler(string finalPath, ILogger<AtomicFileHandler>? logger = null)
    {
        _finalFilePath = finalPath ?? throw new ArgumentNullException(nameof(finalPath));
        _logger = logger;
        
        // Generate unique temporary file name
        var directory = Path.GetDirectoryName(finalPath) ?? ".";
        var uniqueId = Path.GetRandomFileName()[..8];
        TempFilePath = Path.Combine(directory, $".s3tmp.{uniqueId}");
        
        // Ensure directory exists
        Directory.CreateDirectory(directory);
        
        // Register this handler for process exit cleanup
        RegisterForProcessExitCleanup();
        
        _logger?.LogInformation("AtomicFileHandler created - Final: {FinalPath}, Temp: {TempPath}", 
            _finalFilePath, TempFilePath);
    }

    /// <summary>
    /// Creates the temporary file for writing. Call this before starting to write data.
    /// </summary>
    public FileStream CreateTempFile()
    {
        if (_isDisposed)
            throw new ObjectDisposedException(nameof(AtomicFileHandler));
            
        _logger?.LogInformation("Creating temporary file: {TempPath}", TempFilePath);
        return new FileStream(TempFilePath, FileMode.Create, FileAccess.Write, FileShare.None);
    }

    /// <summary>
    /// Completes the atomic operation by renaming the temporary file to the final destination.
    /// </summary>
    public Task CompleteAsync()
    {
        if (_isDisposed)
            throw new ObjectDisposedException(nameof(AtomicFileHandler));
            
        if (_isCompleted)
        {
            _logger?.LogWarning("CompleteAsync called multiple times for {FinalPath}", _finalFilePath);
            return Task.CompletedTask;
        }

        try
        {
            _logger?.LogInformation("Completing atomic operation - Temp: {TempPath} -> Final: {FinalPath}", 
                TempFilePath, _finalFilePath);

            // Ensure temp file exists
            if (!File.Exists(TempFilePath))
            {
                throw new InvalidOperationException($"Temporary file does not exist: {TempFilePath}");
            }

            // Remove final file if it exists (atomic replace)
            if (File.Exists(_finalFilePath))
            {
                _logger?.LogInformation("Removing existing final file: {FinalPath}", _finalFilePath);
                File.Delete(_finalFilePath);
            }

            // Atomic rename operation
            File.Move(TempFilePath, _finalFilePath);
            _isCompleted = true;
            
            _logger?.LogInformation("✅ Atomic operation completed successfully: {FinalPath}", _finalFilePath);
            
            return Task.CompletedTask;
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "❌ Failed to complete atomic operation for {FinalPath}", _finalFilePath);
            throw;
        }
    }

    /// <summary>
    /// Simulates an async completion (for testing purposes)
    /// </summary>
    public Task CompleteAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return CompleteAsync();
    }

    private void RegisterForProcessExitCleanup()
    {
        lock (_lockObject)
        {
            // Add this handler to the active list
            _activeHandlers.Add(this);
            
            // Register process exit handler only once
            if (!_processExitHandlerRegistered)
            {
                _logger?.LogInformation("Registering process exit cleanup handlers");
                
                // Handle normal process exit
                AppDomain.CurrentDomain.ProcessExit += OnProcessExit;
                
                // Handle Ctrl+C and other console signals
                Console.CancelKeyPress += OnCancelKeyPress;
                
                _processExitHandlerRegistered = true;
            }
        }
    }

    private static void OnProcessExit(object? sender, EventArgs e)
    {
        Console.WriteLine("🔄 Process exit detected - cleaning up temporary files...");
        CleanupAllActiveHandlers("ProcessExit");
    }

    private static void OnCancelKeyPress(object? sender, ConsoleCancelEventArgs e)
    {
        Console.WriteLine("🔄 Cancel key press detected - cleaning up temporary files...");
        CleanupAllActiveHandlers("CancelKeyPress");
        
        // Allow the process to exit after cleanup
        e.Cancel = false;
    }

    private static void CleanupAllActiveHandlers(string reason)
    {
        lock (_lockObject)
        {
            Console.WriteLine($"Cleaning up {_activeHandlers.Count} active file handlers (Reason: {reason})");
            
            foreach (var handler in _activeHandlers.ToList())
            {
                try
                {
                    handler.CleanupTempFile();
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error cleaning up {handler.TempFilePath}: {ex.Message}");
                }
            }
            
            _activeHandlers.Clear();
        }
    }

    private void CleanupTempFile()
    {
        if (_isCompleted)
        {
            _logger?.LogDebug("Skipping cleanup - operation already completed for {FinalPath}", _finalFilePath);
            return;
        }

        if (File.Exists(TempFilePath))
        {
            try
            {
                _logger?.LogInformation("🧹 Cleaning up temporary file: {TempPath}", TempFilePath);
                File.Delete(TempFilePath);
                _logger?.LogInformation("✅ Temporary file cleaned up successfully: {TempPath}", TempFilePath);
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "⚠️ Failed to cleanup temporary file: {TempPath}", TempFilePath);
                // Best effort cleanup - don't throw
            }
        }
        else
        {
            _logger?.LogDebug("Temporary file already removed: {TempPath}", TempFilePath);
        }
    }

    public void Dispose()
    {
        if (_isDisposed)
            return;

        _logger?.LogInformation("Disposing AtomicFileHandler for {FinalPath}", _finalFilePath);
        
        // Remove from active handlers list
        lock (_lockObject)
        {
            _activeHandlers.Remove(this);
        }
        
        // Clean up temp file if operation wasn't completed
        CleanupTempFile();
        
        _isDisposed = true;
        _logger?.LogInformation("AtomicFileHandler disposed for {FinalPath}", _finalFilePath);
    }

    /// <summary>
    /// Gets the current status of all active handlers (for testing/debugging)
    /// </summary>
    public static List<string> GetActiveHandlerStatus()
    {
        lock (_lockObject)
        {
            return _activeHandlers.Select(h => 
                $"TempFile: {h.TempFilePath}, Completed: {h.IsCompleted}, Disposed: {h.IsDisposed}")
                .ToList();
        }
    }

    /// <summary>
    /// Forces cleanup of all active handlers (for testing purposes)
    /// </summary>
    public static void ForceCleanupAll()
    {
        CleanupAllActiveHandlers("ForceCleanup");
    }
}
