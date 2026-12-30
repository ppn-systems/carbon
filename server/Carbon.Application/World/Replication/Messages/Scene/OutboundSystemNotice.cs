// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Notices;

namespace Carbon.Application.World.Replication.Messages.Scene;

/// <summary>A system line the tick produced (level up, boss nearby, ADR-058), sent to a recipient slice after the lock.</summary>
/// <param name="RecipientsOffset">Offset into <see cref="OutboundBatch.Recipients"/>.</param>
/// <param name="RecipientsCount">Number of recipients.</param>
/// <param name="Kind">What the line says.</param>
/// <param name="Args">The arguments (shared, cached arrays: never mutated).</param>
internal readonly record struct OutboundSystemNotice(int RecipientsOffset, int RecipientsCount, SystemNoticeKind Kind, string[] Args);
