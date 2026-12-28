// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading;

namespace Carbon.Installer.Platform;

/// <summary>Exponential-backoff retry policy for transient Windows file and handle locks.</summary>
internal static class IoRetry
{
    internal static void Run(Action action, int maxAttempts = 5)
    {
        int delayMs = 80;
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                action();
                return;
            }
            catch (Exception ex) when (attempt < maxAttempts && (ex is IOException or UnauthorizedAccessException))
            {
                Thread.Sleep(delayMs);
                delayMs *= 2;
            }
        }
    }
}
