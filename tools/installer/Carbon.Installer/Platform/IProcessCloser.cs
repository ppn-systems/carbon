// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Installer.Platform;

/// <summary>Gracefully closes and terminates running processes inside the target installation directory.</summary>
public interface IProcessCloser
{
    /// <summary>Stops processes whose main module resides inside <paramref name="installDir"/>.</summary>
    void StopRunningIn(string installDir);

    /// <summary>Waits briefly for <paramref name="processId"/> to exit before applying a staged update.</summary>
    Task WaitForExitAsync(int processId, CancellationToken cancellationToken);
}
