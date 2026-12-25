// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Application.Commands.Binding;

/// <summary>One way of laying words on a form: the arguments that were typed, in order.</summary>
internal sealed record FormMatch(CommandParameter[] Form, List<CommandParameter> Present);
