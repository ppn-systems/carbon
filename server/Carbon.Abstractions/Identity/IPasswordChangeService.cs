// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Identity.Passwords;

namespace Carbon.Abstractions.Identity;

/// <summary>Changes a password and signs the account's other devices out (ADR-127).</summary>
public interface IPasswordChangeService
{
    /// <summary>
    /// Changes the account's password, or with an empty <paramref name="newPassword"/> only signs its devices out. On
    /// <see cref="PasswordChangeCode.Ok"/> no remembered sign-in is left and every session but
    /// <paramref name="keptConnectionId"/> has been told to close.
    /// </summary>
    Task<PasswordChangeCode> ChangeAsync(
        Guid accountId,
        ulong keptConnectionId,
        string currentPassword,
        string newPassword,
        string? clientAddress,
        CancellationToken ct = default);
}
