// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Identity.Characters;
using Carbon.Contracts.Identity.Characters.C2S;
using Carbon.Contracts.Identity.Characters.S2C;
using Nalix.Codec.Pooling;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.World;

/// <summary>The question a way in asks: may this hero be in the world, and where. An entry and a return ask the same.</summary>
internal static class WorldQuestion
{
    /// <summary>Asks, and waits for the answer.</summary>
    /// <param name="tcp">The signed-in link.</param>
    /// <param name="characterId">The hero.</param>
    /// <param name="look">The look to take on entering, or none to keep the one the server has.</param>
    /// <param name="options">The wait and the protection of the question.</param>
    /// <param name="ct">Ends the wait.</param>
    /// <returns>The answer, a pooled packet the caller disposes.</returns>
    public static async Task<SelectCharacterReply> AskAsync(
        TcpSession tcp, Guid characterId, CharacterLook? look, RequestOptions options, CancellationToken ct)
    {
        using PacketScope<SelectCharacter> lease = PacketFactory<SelectCharacter>.Acquire();
        SelectCharacter select = lease.Value;
        select.CharacterId = characterId;
        select.HasLook = look is not null;
        select.RaceId = look?.RaceId ?? 0;
        select.BodyType = look?.BodyType ?? 0;
        select.AppearanceOptions = look?.ToOptionArray() ?? [];

        return await tcp.RequestAsync<SelectCharacterReply>(select, options, predicate: null, ct).ConfigureAwait(false);
    }
}
