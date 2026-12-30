// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Presence;

namespace Carbon.Application.World.Commands;

/// <summary>What a command is seen as; <see cref="PlayerAct.None"/> for a command nobody sees.</summary>
internal readonly record struct CommandAct(PlayerAct Act, ActPlace Place);
