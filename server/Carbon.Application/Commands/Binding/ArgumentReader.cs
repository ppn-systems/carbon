// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Application.Commands.Binding;

/// <summary>How the server reads the word of one argument (ADR-132 D4).</summary>
/// <param name="Looks">Whether the word is this kind of value at all; decides which form was typed.</param>
/// <param name="Read">
/// The value, or <see langword="null"/> when the word is refused; told whether the line names the player the command
/// acts on.
/// </param>
/// <param name="Expected">What the refusal says was expected.</param>
/// <param name="RefusesAsSyntax">Whether a refused word is answered with the usage of the form instead.</param>
internal sealed record ArgumentReader(
    Func<string, bool> Looks,
    Func<string, bool, object?> Read,
    Func<CommandInvocation, string> Expected,
    bool RefusesAsSyntax = false);
