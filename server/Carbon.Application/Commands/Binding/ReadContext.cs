// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.Commands.Binding;

/// <summary>What a reader may know about the line it reads a word of.</summary>
/// <param name="Invocation">Who typed the line.</param>
/// <param name="NamesTarget">Whether the line names the player the command acts on.</param>
internal readonly record struct ReadContext(CommandInvocation Invocation, bool NamesTarget);
