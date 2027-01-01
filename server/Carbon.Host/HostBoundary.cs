// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Host.Launch;
using Carbon.Hosting.Composition;
using Carbon.Hosting.Lifecycle;
using Microsoft.Extensions.Logging;

namespace Carbon.Host;

/// <summary>
/// Turns a start that fails into one line and a code: a refusal is a sentence on standard error without a stack trace,
/// anything else one critical log line.
/// </summary>
internal static class HostBoundary
{
    /// <summary>Reads the settings, opens the log and runs <paramref name="start"/> inside them.</summary>
    public static async Task<HostExitCode> RunAsync(
        string[] args, Func<HostSettings, ILoggerFactory, ILogger, Task<HostExitCode>> start)
    {
        ILoggerFactory loggers = HostLoggerFactory.Create(LogLevel.Information);
        ILogger logger = loggers.CreateLogger("Carbon.Host");
        try
        {
            HostSettings settings = SettingsStep.Read(args);
            loggers.Dispose();
            loggers = HostLoggerFactory.Create(settings.Operations.LogLevel);
            logger = loggers.CreateLogger("Carbon.Host");
            return await start(settings, loggers, logger).ConfigureAwait(false);
        }
        catch (RefusedStartException refused)
        {
            await Console.Error.WriteLineAsync(refused.Message).ConfigureAwait(false);
            return refused.Code;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            logger.LogCritical(ex, "The server could not start.");
            return HostExitCode.Faulted;
        }
        finally
        {
            // Writes what the console logger still holds.
            loggers.Dispose();
        }
    }
}
