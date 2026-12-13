// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Items;

namespace Carbon.Abstractions.World.Codex;

/// <summary>
/// Role-segregated port for Codex queries and Cosmetic Wardrobe updates (ADR-079, ISP).
/// </summary>
public interface IWorldCodexService
{
    /// <summary>
    /// Queries the character's Codex snapshot or equips/hides a cosmetic armor slot or title.
    /// </summary>
    /// <param name="connectionId">Requesting player connection identifier.</param>
    /// <param name="action">Requested Codex action.</param>
    /// <param name="slotIndex">Cosmetic slot index (<c>0..3</c>) when <paramref name="action"/> is <see cref="CodexActionKind.EquipCosmetic"/>.</param>
    /// <param name="targetId">Target item ID or title ID.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The operation status and current Codex &amp; Wardrobe snapshot.</returns>
    ValueTask<WorldCodexOutcome> SubmitCodexActionAsync(
        ulong connectionId,
        CodexActionKind action,
        byte slotIndex,
        ushort targetId,
        CancellationToken ct = default);
}
