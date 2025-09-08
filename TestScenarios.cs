using Microsoft.Extensions.Logging;
using System.Diagnostics;

namespace AtomicFileHandlerTestApp;

public class TestScenarios
{
    private readonly ILogger<TestScenarios> _logger;
    private readonly string _testDirectory;

    public TestScenarios(ILogger<TestScenarios> logger)
    {
        _logger = logger;
        _testDirectory = Path.Combine(Directory.GetCurrentDirectory(), "TestFiles");
        Directory.CreateDirectory(_testDirectory);
    }

    public async Task<TestResult> TestNormalSuccessPath()
    {
        _logger.LogInformation("=== Testing Normal Success Path ===");
        
        var stopwatch = Stopwatch.StartNew();
        var finalPath = Path.Combine(_testDirectory, "success-test.txt");
        
        try
        {
            // Clean up any existing files
            CleanupTestFile(finalPath);
            
            using var handler = new AtomicFileHandler(finalPath, LoggerFactory.Create(b => b.AddConsole()).CreateLogger<AtomicFileHandler>());
            
            _logger.LogInformation("Creating and writing to temporary file...");
            
            // Write some test data to the temp file
            using (var fileStream = handler.CreateTempFile())
            using (var writer = new StreamWriter(fileStream))
            {
                await writer.WriteLineAsync("This is test data for success path");
                await writer.WriteLineAsync($"Created at: {DateTime.Now}");
            }
            
            // Verify temp file exists
            if (!File.Exists(handler.TempFilePath))
            {
                throw new InvalidOperationException("Temporary file was not created");
            }
            
            _logger.LogInformation("Temporary file created: {TempPath}", handler.TempFilePath);
            
            // Complete the operation
            await handler.CompleteAsync();
            
            stopwatch.Stop();
            
            // Verify final file exists and temp file is gone
            var finalExists = File.Exists(finalPath);
            var tempExists = File.Exists(handler.TempFilePath);
            
            if (!finalExists)
            {
                throw new InvalidOperationException("Final file was not created");
            }
            
            if (tempExists)
            {
                throw new InvalidOperationException("Temporary file was not cleaned up after completion");
            }
            
            // Verify content
            var content = await File.ReadAllTextAsync(finalPath);
            if (!content.Contains("This is test data for success path"))
            {
                throw new InvalidOperationException("File content is incorrect");
            }
            
            _logger.LogInformation("✅ Success path test completed - Final file exists, temp file cleaned up");
            
            return new TestResult
            {
                TestName = "NormalSuccessPath",
                IsSuccess = true,
                ElapsedTime = stopwatch.Elapsed,
                Message = $"Final file created: {finalPath}, Temp file cleaned up: {handler.TempFilePath}"
            };
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogError(ex, "❌ Normal success path test failed");
            
            return new TestResult
            {
                TestName = "NormalSuccessPath",
                IsSuccess = false,
                ElapsedTime = stopwatch.Elapsed,
                ErrorMessage = ex.Message
            };
        }
        finally
        {
            CleanupTestFile(finalPath);
        }
    }

    public async Task<TestResult> TestIDisposableCleanup()
    {
        _logger.LogInformation("=== Testing IDisposable Cleanup ===");
        
        var stopwatch = Stopwatch.StartNew();
        var finalPath = Path.Combine(_testDirectory, "dispose-test.txt");
        string tempPath;
        
        try
        {
            CleanupTestFile(finalPath);
            
            // Create handler in a scope that will dispose it
            {
                using var handler = new AtomicFileHandler(finalPath, LoggerFactory.Create(b => b.AddConsole()).CreateLogger<AtomicFileHandler>());
                tempPath = handler.TempFilePath;
                
                _logger.LogInformation("Creating temporary file for dispose test...");
                
                // Write some test data
                using (var fileStream = handler.CreateTempFile())
                using (var writer = new StreamWriter(fileStream))
                {
                    await writer.WriteLineAsync("This file should be cleaned up on dispose");
                }
                
                // Verify temp file exists
                if (!File.Exists(tempPath))
                {
                    throw new InvalidOperationException("Temporary file was not created");
                }
                
                _logger.LogInformation("Temporary file created: {TempPath}", tempPath);
                
                // Don't call CompleteAsync - let Dispose handle cleanup
            } // Dispose called here
            
            stopwatch.Stop();
            
            // Give a moment for cleanup to complete
            await Task.Delay(100);
            
            // Verify temp file was cleaned up
            var tempExists = File.Exists(tempPath);
            var finalExists = File.Exists(finalPath);
            
            if (tempExists)
            {
                throw new InvalidOperationException("Temporary file was not cleaned up by Dispose");
            }
            
            if (finalExists)
            {
                throw new InvalidOperationException("Final file should not exist when operation was not completed");
            }
            
            _logger.LogInformation("✅ IDisposable cleanup test completed - Temp file cleaned up, no final file created");
            
            return new TestResult
            {
                TestName = "IDisposableCleanup",
                IsSuccess = true,
                ElapsedTime = stopwatch.Elapsed,
                Message = $"Temp file cleaned up on dispose: {tempPath}"
            };
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogError(ex, "❌ IDisposable cleanup test failed");
            
            return new TestResult
            {
                TestName = "IDisposableCleanup",
                IsSuccess = false,
                ElapsedTime = stopwatch.Elapsed,
                ErrorMessage = ex.Message
            };
        }
    }

    public async Task<TestResult> TestCancellationTokenCleanup()
    {
        _logger.LogInformation("=== Testing CancellationToken Cleanup ===");
        
        var stopwatch = Stopwatch.StartNew();
        var finalPath = Path.Combine(_testDirectory, "cancellation-test.txt");
        
        try
        {
            CleanupTestFile(finalPath);
            
            using var cts = new CancellationTokenSource();
            using var handler = new AtomicFileHandler(finalPath, LoggerFactory.Create(b => b.AddConsole()).CreateLogger<AtomicFileHandler>());
            
            _logger.LogInformation("Creating temporary file for cancellation test...");
            
            // Write some test data
            using (var fileStream = handler.CreateTempFile())
            using (var writer = new StreamWriter(fileStream))
            {
                await writer.WriteLineAsync("This file should be cleaned up on cancellation");
            }
            
            var tempPath = handler.TempFilePath;
            
            // Verify temp file exists
            if (!File.Exists(tempPath))
            {
                throw new InvalidOperationException("Temporary file was not created");
            }
            
            _logger.LogInformation("Temporary file created: {TempPath}", tempPath);
            
            // Cancel the operation
            cts.Cancel();
            
            try
            {
                await handler.CompleteAsync(cts.Token);
                throw new InvalidOperationException("CompleteAsync should have thrown OperationCanceledException");
            }
            catch (OperationCanceledException)
            {
                _logger.LogInformation("Operation was cancelled as expected");
            }
            
            stopwatch.Stop();
            
            // Verify temp file still exists (cleanup happens on dispose, not on cancellation)
            var tempExists = File.Exists(tempPath);
            if (!tempExists)
            {
                throw new InvalidOperationException("Temporary file should still exist after cancellation (cleanup on dispose)");
            }
            
            _logger.LogInformation("✅ Cancellation test completed - Operation cancelled, temp file will be cleaned up on dispose");
            
            return new TestResult
            {
                TestName = "CancellationTokenCleanup",
                IsSuccess = true,
                ElapsedTime = stopwatch.Elapsed,
                Message = $"Operation cancelled successfully, temp file: {tempPath}"
            };
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogError(ex, "❌ Cancellation cleanup test failed");
            
            return new TestResult
            {
                TestName = "CancellationTokenCleanup",
                IsSuccess = false,
                ElapsedTime = stopwatch.Elapsed,
                ErrorMessage = ex.Message
            };
        }
    }

    public async Task<TestResult> TestExceptionCleanup()
    {
        _logger.LogInformation("=== Testing Exception Cleanup ===");
        
        var stopwatch = Stopwatch.StartNew();
        var finalPath = Path.Combine(_testDirectory, "exception-test.txt");
        string tempPath = "";
        
        try
        {
            CleanupTestFile(finalPath);
            
            try
            {
                using var handler = new AtomicFileHandler(finalPath, LoggerFactory.Create(b => b.AddConsole()).CreateLogger<AtomicFileHandler>());
                tempPath = handler.TempFilePath;
                
                _logger.LogInformation("Creating temporary file for exception test...");
                
                // Write some test data
                using (var fileStream = handler.CreateTempFile())
                using (var writer = new StreamWriter(fileStream))
                {
                    await writer.WriteLineAsync("This file should be cleaned up after exception");
                }
                
                // Verify temp file exists
                if (!File.Exists(tempPath))
                {
                    throw new InvalidOperationException("Temporary file was not created");
                }
                
                _logger.LogInformation("Temporary file created: {TempPath}", tempPath);
                
                // Simulate an exception during processing
                throw new InvalidOperationException("Simulated exception during file processing");
            }
            catch (InvalidOperationException ex) when (ex.Message.Contains("Simulated exception"))
            {
                _logger.LogInformation("Simulated exception caught as expected: {Message}", ex.Message);
            }
            
            stopwatch.Stop();
            
            // Give a moment for cleanup to complete
            await Task.Delay(100);
            
            // Verify temp file was cleaned up by dispose
            var tempExists = File.Exists(tempPath);
            var finalExists = File.Exists(finalPath);
            
            if (tempExists)
            {
                throw new InvalidOperationException("Temporary file was not cleaned up after exception");
            }
            
            if (finalExists)
            {
                throw new InvalidOperationException("Final file should not exist when operation failed");
            }
            
            _logger.LogInformation("✅ Exception cleanup test completed - Temp file cleaned up after exception");
            
            return new TestResult
            {
                TestName = "ExceptionCleanup",
                IsSuccess = true,
                ElapsedTime = stopwatch.Elapsed,
                Message = $"Exception handled correctly, temp file cleaned up: {tempPath}"
            };
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogError(ex, "❌ Exception cleanup test failed");
            
            return new TestResult
            {
                TestName = "ExceptionCleanup",
                IsSuccess = false,
                ElapsedTime = stopwatch.Elapsed,
                ErrorMessage = ex.Message
            };
        }
    }

    public async Task<TestResult> TestMultipleFilesCleanup()
    {
        _logger.LogInformation("=== Testing Multiple Files Cleanup ===");
        
        var stopwatch = Stopwatch.StartNew();
        var handlers = new List<AtomicFileHandler>();
        var tempPaths = new List<string>();
        
        try
        {
            _logger.LogInformation("Creating multiple AtomicFileHandler instances...");
            
            // Create multiple handlers
            for (int i = 0; i < 5; i++)
            {
                var finalPath = Path.Combine(_testDirectory, $"multi-test-{i}.txt");
                CleanupTestFile(finalPath);
                
                var handler = new AtomicFileHandler(finalPath, LoggerFactory.Create(b => b.AddConsole()).CreateLogger<AtomicFileHandler>());
                handlers.Add(handler);
                tempPaths.Add(handler.TempFilePath);
                
                // Create temp files
                using (var fileStream = handler.CreateTempFile())
                using (var writer = new StreamWriter(fileStream))
                {
                    await writer.WriteLineAsync($"Test data for file {i}");
                }
                
                _logger.LogInformation("Created temp file {Index}: {TempPath}", i, handler.TempFilePath);
            }
            
            // Verify all temp files exist
            foreach (var tempPath in tempPaths)
            {
                if (!File.Exists(tempPath))
                {
                    throw new InvalidOperationException($"Temporary file was not created: {tempPath}");
                }
            }
            
            _logger.LogInformation("All {Count} temporary files created successfully", tempPaths.Count);
            
            // Dispose all handlers (simulating cleanup)
            foreach (var handler in handlers)
            {
                handler.Dispose();
            }
            
            stopwatch.Stop();
            
            // Give a moment for cleanup to complete
            await Task.Delay(100);
            
            // Verify all temp files were cleaned up
            var remainingFiles = tempPaths.Where(File.Exists).ToList();
            
            if (remainingFiles.Any())
            {
                throw new InvalidOperationException($"Some temporary files were not cleaned up: {string.Join(", ", remainingFiles)}");
            }
            
            _logger.LogInformation("✅ Multiple files cleanup test completed - All {Count} temp files cleaned up", tempPaths.Count);
            
            return new TestResult
            {
                TestName = "MultipleFilesCleanup",
                IsSuccess = true,
                ElapsedTime = stopwatch.Elapsed,
                Message = $"Successfully cleaned up {tempPaths.Count} temporary files"
            };
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogError(ex, "❌ Multiple files cleanup test failed");
            
            // Cleanup any remaining handlers
            foreach (var handler in handlers)
            {
                try { handler.Dispose(); } catch { }
            }
            
            return new TestResult
            {
                TestName = "MultipleFilesCleanup",
                IsSuccess = false,
                ElapsedTime = stopwatch.Elapsed,
                ErrorMessage = ex.Message
            };
        }
    }

    public async Task<TestResult> TestProcessExitCleanup()
    {
        _logger.LogInformation("=== Testing Process Exit Cleanup (Manual Test) ===");
        
        var stopwatch = Stopwatch.StartNew();
        var finalPath = Path.Combine(_testDirectory, "process-exit-test.txt");
        
        try
        {
            CleanupTestFile(finalPath);
            
            var handler = new AtomicFileHandler(finalPath, LoggerFactory.Create(b => b.AddConsole()).CreateLogger<AtomicFileHandler>());
            
            _logger.LogInformation("Creating temporary file for process exit test...");
            
            // Write some test data
            using (var fileStream = handler.CreateTempFile())
            using (var writer = new StreamWriter(fileStream))
            {
                await writer.WriteLineAsync("This file should be cleaned up on process exit");
                await writer.WriteLineAsync("Press Ctrl+C to test process exit cleanup");
            }
            
            var tempPath = handler.TempFilePath;
            
            _logger.LogInformation("Temporary file created: {TempPath}", tempPath);
            _logger.LogInformation("🔥 MANUAL TEST: Press Ctrl+C to test process exit cleanup");
            _logger.LogInformation("The temporary file should be automatically cleaned up when you press Ctrl+C");
            _logger.LogInformation("Temp file to watch: {TempPath}", tempPath);
            
            // Wait for user to press Ctrl+C or timeout after 30 seconds
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            
            try
            {
                await Task.Delay(Timeout.Infinite, cts.Token);
            }
            catch (OperationCanceledException)
            {
                _logger.LogInformation("Timeout reached - cleaning up manually");
                handler.Dispose();
            }
            
            stopwatch.Stop();
            
            return new TestResult
            {
                TestName = "ProcessExitCleanup",
                IsSuccess = true,
                ElapsedTime = stopwatch.Elapsed,
                Message = $"Manual test setup completed. Temp file: {tempPath}. Press Ctrl+C to test cleanup."
            };
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogError(ex, "❌ Process exit cleanup test failed");
            
            return new TestResult
            {
                TestName = "ProcessExitCleanup",
                IsSuccess = false,
                ElapsedTime = stopwatch.Elapsed,
                ErrorMessage = ex.Message
            };
        }
    }

    public async Task<TestResult> TestForceCleanupAll()
    {
        _logger.LogInformation("=== Testing Force Cleanup All ===");
        
        var stopwatch = Stopwatch.StartNew();
        var handlers = new List<AtomicFileHandler>();
        var tempPaths = new List<string>();
        
        try
        {
            _logger.LogInformation("Creating multiple handlers without disposing them...");
            
            // Create multiple handlers but don't dispose them
            for (int i = 0; i < 3; i++)
            {
                var finalPath = Path.Combine(_testDirectory, $"force-cleanup-{i}.txt");
                CleanupTestFile(finalPath);
                
                var handler = new AtomicFileHandler(finalPath, LoggerFactory.Create(b => b.AddConsole()).CreateLogger<AtomicFileHandler>());
                handlers.Add(handler);
                tempPaths.Add(handler.TempFilePath);
                
                // Create temp files
                using (var fileStream = handler.CreateTempFile())
                using (var writer = new StreamWriter(fileStream))
                {
                    await writer.WriteLineAsync($"Force cleanup test data {i}");
                }
            }
            
            // Verify all temp files exist
            foreach (var tempPath in tempPaths)
            {
                if (!File.Exists(tempPath))
                {
                    throw new InvalidOperationException($"Temporary file was not created: {tempPath}");
                }
            }
            
            _logger.LogInformation("Created {Count} temp files, now testing force cleanup...", tempPaths.Count);
            
            // Get status before cleanup
            var statusBefore = AtomicFileHandler.GetActiveHandlerStatus();
            _logger.LogInformation("Active handlers before cleanup: {Count}", statusBefore.Count);
            
            // Force cleanup all
            AtomicFileHandler.ForceCleanupAll();
            
            stopwatch.Stop();
            
            // Give a moment for cleanup to complete
            await Task.Delay(100);
            
            // Verify all temp files were cleaned up
            var remainingFiles = tempPaths.Where(File.Exists).ToList();
            
            if (remainingFiles.Any())
            {
                throw new InvalidOperationException($"Some temporary files were not cleaned up: {string.Join(", ", remainingFiles)}");
            }
            
            // Get status after cleanup
            var statusAfter = AtomicFileHandler.GetActiveHandlerStatus();
            _logger.LogInformation("Active handlers after cleanup: {Count}", statusAfter.Count);
            
            _logger.LogInformation("✅ Force cleanup all test completed - All temp files cleaned up");
            
            return new TestResult
            {
                TestName = "ForceCleanupAll",
                IsSuccess = true,
                ElapsedTime = stopwatch.Elapsed,
                Message = $"Force cleanup removed {tempPaths.Count} temp files. Active handlers: {statusBefore.Count} -> {statusAfter.Count}"
            };
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogError(ex, "❌ Force cleanup all test failed");
            
            return new TestResult
            {
                TestName = "ForceCleanupAll",
                IsSuccess = false,
                ElapsedTime = stopwatch.Elapsed,
                ErrorMessage = ex.Message
            };
        }
        finally
        {
            // Cleanup any remaining handlers
            foreach (var handler in handlers)
            {
                try { handler.Dispose(); } catch { }
            }
        }
    }

    private void CleanupTestFile(string filePath)
    {
        try
        {
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to cleanup test file: {FilePath}", filePath);
        }
    }
}

public record TestResult
{
    public string TestName { get; init; } = "";
    public bool IsSuccess { get; init; }
    public TimeSpan ElapsedTime { get; init; }
    public string? Message { get; init; }
    public string? ErrorMessage { get; init; }
}
