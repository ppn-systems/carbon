// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Commands;
using Carbon.Application.Commands;

namespace Carbon.Hosting.Composition.Commands;

/// <summary>What the operator's commands reach.</summary>
internal sealed record CommandOperations(StopCountdown Countdown, IServerStatusPort Status, IServerBackupPort Backup);
