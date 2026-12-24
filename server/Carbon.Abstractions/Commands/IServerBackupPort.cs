// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Abstractions.Commands;

/// <summary>Writes the database backup <c>/backup</c> asks for.</summary>
public interface IServerBackupPort
{
    /// <summary>Saves the world and writes a backup, or says why none was written.</summary>
    /// <returns>Whether a backup was written, and the text that answers the operator.</returns>
    Task<(bool Ok, string Message)> BackupAsync(CancellationToken ct = default);
}
