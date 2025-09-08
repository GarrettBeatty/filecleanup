# AtomicFileHandler Test Suite

This console application tests the cleanup behavior of the `AtomicFileHandler` class in various failure scenarios. The `AtomicFileHandler` is designed for the S3 Multipart Download implementation to manage temporary files with automatic cleanup.

## Purpose

The `AtomicFileHandler` provides atomic file operations using temporary files (`.s3tmp.{uniqueId}` pattern) with automatic cleanup in multiple scenarios:

- **Normal completion**: Rename temporary file to final destination
- **IDisposable cleanup**: Clean up temporary files when disposed
- **Process termination**: Clean up temporary files on unexpected process exit
- **Exception handling**: Clean up temporary files when operations fail
- **Cancellation**: Clean up temporary files when operations are cancelled

## Key Question Answered

**Do we need both AppDomain.ProcessExit AND IDisposable?**

**Answer: YES, both are needed for comprehensive cleanup:**

- **IDisposable**: Handles normal cleanup when objects go out of scope or are explicitly disposed
- **AppDomain.ProcessExit**: Handles cleanup when the process terminates unexpectedly (Ctrl+C, task kill, crashes)

This dual approach ensures temporary files are cleaned up regardless of how the operation ends.

## Test Scenarios

### 1. Normal Success Path
- Creates temporary file → Writes data → Completes operation → Verifies rename to final file
- **Tests**: Atomic rename operation and successful completion

### 2. IDisposable Cleanup  
- Creates temporary file → Exits using block without completing → Verifies temp file cleanup
- **Tests**: Automatic cleanup when `using` statement disposes the handler

### 3. CancellationToken Cleanup
- Creates temporary file → Cancels operation → Verifies proper cancellation handling
- **Tests**: CancellationToken integration and cleanup on dispose

### 4. Exception Cleanup
- Creates temporary file → Throws exception → Verifies temp file cleanup after exception
- **Tests**: Exception safety and cleanup in failure scenarios

### 5. Multiple Files Cleanup
- Creates multiple AtomicFileHandler instances → Disposes all → Verifies all temp files cleaned up
- **Tests**: Concurrent handler management and bulk cleanup

### 6. Process Exit Cleanup (Manual Test)
- Creates temporary file → Waits for Ctrl+C → Tests process exit cleanup handlers
- **Tests**: AppDomain.ProcessExit and Console.CancelKeyPress event handling

### 7. Force Cleanup All
- Creates multiple handlers without disposing → Forces cleanup → Verifies all temp files removed
- **Tests**: Emergency cleanup functionality for all active handlers

## Running the Tests

```bash
cd AtomicFileHandlerTestApp
dotnet run
```

### Interactive Menu Options

```
📋 Available Test Scenarios:
  === Cleanup Behavior Tests ===
  1. Normal Success Path (Complete → Rename)
  2. IDisposable Cleanup (using statement)
  3. CancellationToken Cleanup
  4. Exception Cleanup
  5. Multiple Files Cleanup
  6. Process Exit Cleanup (Manual - Ctrl+C test)
  7. Force Cleanup All
  === Utility Functions ===
  8. Show Active Handler Status
  9. Run All Automated Tests
  0. Exit
```

### Quick Test Run

To run all automated tests at once, select option `9`. This will run all tests except the manual process exit test.

## Key Implementation Details

### Temporary File Pattern
- **Pattern**: `.s3tmp.{8-char-unique-id}`
- **Location**: Same directory as final file
- **Cleanup**: Automatic on dispose or process exit

### Process Exit Handlers
```csharp
// Registered once globally
AppDomain.CurrentDomain.ProcessExit += OnProcessExit;
Console.CancelKeyPress += OnCancelKeyPress;
```

### Active Handler Tracking
- All active handlers are tracked in a static list
- Process exit handlers clean up all active handlers
- Status can be queried for debugging

### Thread Safety
- Uses locks for active handler list management
- Safe for concurrent handler creation and cleanup

## Expected Results

All automated tests should pass, demonstrating:

✅ **Successful atomic operations** (temp file → final file)  
✅ **Proper IDisposable cleanup** (temp files removed on dispose)  
✅ **Exception safety** (temp files cleaned up after exceptions)  
✅ **Cancellation handling** (operations can be cancelled safely)  
✅ **Multiple file management** (concurrent handlers work correctly)  
✅ **Force cleanup capability** (emergency cleanup works)  

For the manual process exit test (option 6), press Ctrl+C when prompted to verify that temporary files are automatically cleaned up on process termination.

## File Structure

```
AtomicFileHandlerTestApp/
├── AtomicFileHandler.cs      # Main implementation
├── TestScenarios.cs          # Test scenario implementations  
├── Program.cs                # Interactive test runner
├── AtomicFileHandlerTestApp.csproj
└── README.md                 # This file
```

## Integration with S3 Multipart Download

This `AtomicFileHandler` will be used in the S3 Multipart Download implementation for:

- **File-based downloads**: Managing temporary files during concurrent part downloads
- **Atomic completion**: Ensuring either complete success or complete cleanup
- **Reliability**: Preventing partial files from being left on disk
- **Resource management**: Automatic cleanup in all failure scenarios

The test suite validates that the cleanup behavior works correctly in all the scenarios that could occur during multipart downloads.
