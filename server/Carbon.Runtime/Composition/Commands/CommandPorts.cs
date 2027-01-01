// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Commands;

namespace Carbon.Runtime.Composition.Commands;

/// <summary>What a command packet reaches.</summary>
internal sealed record CommandPorts(ICommandDispatcher Dispatcher, IOnlinePlayerRoster Roster, ICommandAnswerPort Answers);
