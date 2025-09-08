using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using AtomicFileHandlerTestApp;
using System.Diagnostics;

Console.WriteLine("🧪 AtomicFileHandler Test Suite");
Console.WriteLine("================================");
Console.WriteLine("Testing cleanup behavior in various failure scenarios");
Console.WriteLine();

// Configure services
var serviceCollection = new ServiceCollection();
serviceCollection.AddLogging(builder =>
{
    builder.AddConsole();
    builder.SetMinimumLevel(LogLevel.Information);
});
serviceCollection.AddTransient<TestScenarios>();

var serviceProvider = serviceCollection.BuildServiceProvider();
var logger = serviceProvider.GetRequiredService<ILogger<Program>>();

try
{
    logger.LogInformation("🚀 Starting AtomicFileHandler Test Suite");
    
    var testScenarios = serviceProvider.GetRequiredService<TestScenarios>();
    var allResults = new List<TestResult>();
    var overallStopwatch = Stopwatch.StartNew();

    // Test Suite Menu
    logger.LogInformation("\n📋 Available Test Scenarios:");
    logger.LogInformation("  === Cleanup Behavior Tests ===");
    logger.LogInformation("  1. Normal Success Path (Complete → Rename)");
    logger.LogInformation("  2. IDisposable Cleanup (using statement)");
    logger.LogInformation("  3. CancellationToken Cleanup");
    logger.LogInformation("  4. Exception Cleanup");
    logger.LogInformation("  5. Multiple Files Cleanup");
    logger.LogInformation("  6. Process Exit Cleanup (Manual - Ctrl+C test)");
    logger.LogInformation("  7. Force Cleanup All");
    logger.LogInformation("  === Utility Functions ===");
    logger.LogInformation("  8. Show Active Handler Status");
    logger.LogInformation("  9. Run All Automated Tests");
    logger.LogInformation("  0. Exit");

    while (true)
    {
        Console.Write("\nSelect test to run (0-9): ");
        var input = Console.ReadLine();

        if (input == "0")
        {
            logger.LogInformation("👋 Exiting test suite");
            break;
        }

        TestResult? result = null;

        try
        {
            switch (input)
            {
                case "1":
                    result = await testScenarios.TestNormalSuccessPath();
                    break;
                case "2":
                    result = await testScenarios.TestIDisposableCleanup();
                    break;
                case "3":
                    result = await testScenarios.TestCancellationTokenCleanup();
                    break;
                case "4":
                    result = await testScenarios.TestExceptionCleanup();
                    break;
                case "5":
                    result = await testScenarios.TestMultipleFilesCleanup();
                    break;
                case "6":
                    result = await testScenarios.TestProcessExitCleanup();
                    break;
                case "7":
                    result = await testScenarios.TestForceCleanupAll();
                    break;
                case "8":
                    ShowActiveHandlerStatus(logger);
                    continue;
                case "9":
                    logger.LogInformation("\n🏃 Running All Automated Tests...");
                    await RunAllAutomatedTests(testScenarios, allResults, logger);
                    continue;
                default:
                    logger.LogWarning("Invalid selection. Please choose 0-9.");
                    continue;
            }

            if (result != null)
            {
                allResults.Add(result);
                LogTestResult(logger, result);
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Test execution failed");
        }
    }

    // Final Summary
    if (allResults.Any())
    {
        overallStopwatch.Stop();
        LogFinalSummary(logger, allResults, overallStopwatch.Elapsed);
    }

    return 0;
}
catch (Exception ex)
{
    logger.LogCritical(ex, "Application crashed");
    return 1;
}
finally
{
    serviceProvider.Dispose();
}

static async Task RunAllAutomatedTests(TestScenarios testScenarios, List<TestResult> allResults, ILogger logger)
{
    var tests = new Func<Task<TestResult>>[]
    {
        testScenarios.TestNormalSuccessPath,
        testScenarios.TestIDisposableCleanup,
        testScenarios.TestCancellationTokenCleanup,
        testScenarios.TestExceptionCleanup,
        testScenarios.TestMultipleFilesCleanup,
        testScenarios.TestForceCleanupAll
        // Note: Skipping TestProcessExitCleanup as it's a manual test
    };

    for (int i = 0; i < tests.Length; i++)
    {
        try
        {
            logger.LogInformation("\n📊 Running automated test {TestNumber}/{TotalTests}", i + 1, tests.Length);
            var result = await tests[i]();
            allResults.Add(result);
            LogTestResult(logger, result);
            
            // Small delay between tests for clarity
            await Task.Delay(500);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Automated test {TestNumber} failed", i + 1);
        }
    }
}

static void ShowActiveHandlerStatus(ILogger logger)
{
    logger.LogInformation("\n📊 Active Handler Status:");
    
    var activeHandlers = AtomicFileHandler.GetActiveHandlerStatus();
    
    if (activeHandlers.Count == 0)
    {
        logger.LogInformation("  No active handlers");
    }
    else
    {
        logger.LogInformation("  Active handlers: {Count}", activeHandlers.Count);
        for (int i = 0; i < activeHandlers.Count; i++)
        {
            logger.LogInformation("  {Index}: {Status}", i + 1, activeHandlers[i]);
        }
    }
}

static void LogTestResult(ILogger logger, TestResult result)
{
    if (result.IsSuccess)
    {
        logger.LogInformation("✅ {TestName}: SUCCESS - {ElapsedTime:F2}s",
            result.TestName, result.ElapsedTime.TotalSeconds);
        
        if (!string.IsNullOrEmpty(result.Message))
        {
            logger.LogInformation("   📝 {Message}", result.Message);
        }
    }
    else
    {
        logger.LogError("❌ {TestName}: FAILED - {ElapsedTime:F2}s - {ErrorMessage}",
            result.TestName, result.ElapsedTime.TotalSeconds, result.ErrorMessage);
    }
}

static void LogFinalSummary(ILogger logger, List<TestResult> results, TimeSpan totalElapsed)
{
    logger.LogInformation("\n" + new string('=', 70));
    logger.LogInformation("📈 FINAL TEST SUMMARY");
    logger.LogInformation(new string('=', 70));

    var successfulTests = results.Where(r => r.IsSuccess).ToList();
    var failedTests = results.Where(r => !r.IsSuccess).ToList();

    logger.LogInformation("📊 Overall Statistics:");
    logger.LogInformation("  • Total Tests: {TotalTests}", results.Count);
    logger.LogInformation("  • Successful: {SuccessfulTests} ✅", successfulTests.Count);
    logger.LogInformation("  • Failed: {FailedTests} ❌", failedTests.Count);
    logger.LogInformation("  • Success Rate: {SuccessRate:F1}%", 
        results.Count > 0 ? (successfulTests.Count * 100.0) / results.Count : 0);
    logger.LogInformation("  • Total Runtime: {TotalElapsed:F2}s", totalElapsed.TotalSeconds);

    if (successfulTests.Any())
    {
        var avgTime = successfulTests.Average(r => r.ElapsedTime.TotalSeconds);
        var maxTime = successfulTests.Max(r => r.ElapsedTime.TotalSeconds);

        logger.LogInformation("⏱️ Performance Statistics:");
        logger.LogInformation("  • Average Test Time: {AvgTime:F2}s", avgTime);
        logger.LogInformation("  • Longest Test Time: {MaxTime:F2}s", maxTime);

        logger.LogInformation("\n🏆 Successful Tests:");
        foreach (var test in successfulTests)
        {
            logger.LogInformation("  ✅ {TestName}: {ElapsedTime:F2}s",
                test.TestName, test.ElapsedTime.TotalSeconds);
        }
    }

    if (failedTests.Any())
    {
        logger.LogInformation("\n⚠️  Failed Tests:");
        foreach (var test in failedTests)
        {
            logger.LogInformation("  ❌ {TestName}: {ErrorMessage}", test.TestName, test.ErrorMessage);
        }
    }

    logger.LogInformation("\n✨ Test suite completed!");
    
    if (results.All(r => r.IsSuccess))
    {
        logger.LogInformation("🎉 All tests passed! AtomicFileHandler cleanup is working correctly.");
    }
    else
    {
        logger.LogWarning("⚠️  Some tests failed. Please review the errors above.");
    }

    // Show final active handler status
    logger.LogInformation("\n📊 Final Active Handler Status:");
    var finalActiveHandlers = AtomicFileHandler.GetActiveHandlerStatus();
    if (finalActiveHandlers.Count == 0)
    {
        logger.LogInformation("  ✅ No active handlers remaining (all cleaned up properly)");
    }
    else
    {
        logger.LogWarning("  ⚠️  {Count} active handlers still remain:", finalActiveHandlers.Count);
        foreach (var handler in finalActiveHandlers)
        {
            logger.LogWarning("    {Handler}", handler);
        }
    }
}
