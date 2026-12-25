// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Contracts.Social.Commands;

/// <summary>One way a command can be typed after its verb.</summary>
/// <param name="Arguments">The arguments in the order they are typed.</param>
public sealed record CommandForm(IReadOnlyList<CommandArgument> Arguments);
