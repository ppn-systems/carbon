// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Contracts.Social.Commands;

namespace Carbon.Application.Commands.Binding;

/// <summary>
/// The permission a first word needs beyond the command's own, asked before the line is read, so a caller without it is
/// told so whatever follows.
/// </summary>
internal sealed class SubcommandPermission
{
    private readonly ICommandAuthorization _authorization;
    private readonly Func<string, (string Node, string Label)?> _needs;

    /// <param name="authorization">Who may do what.</param>
    /// <param name="needs">The permission and the label of its refusal, or <see langword="null"/> when a word needs none.</param>
    public SubcommandPermission(ICommandAuthorization authorization, Func<string, (string Node, string Label)?> needs)
    {
        _authorization = authorization ?? throw new ArgumentNullException(nameof(authorization));
        _needs = needs ?? throw new ArgumentNullException(nameof(needs));
    }

    /// <summary>Gets the refusal of the line, or <see langword="null"/> when the caller may go on.</summary>
    public CommandOutcome? Refuse(CommandInvocation invocation) =>
        invocation.Args.Length > 0 && _needs(invocation.Args[0]) is { } needed &&
        !_authorization.CanExecute(invocation.Caller, needed.Node)
            ? CommandOutcome.Fail(CommandFeedbackCode.PermissionDenied, needed.Label)
            : null;
}
