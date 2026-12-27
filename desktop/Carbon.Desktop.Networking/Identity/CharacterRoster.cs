// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Identity.Characters;
using Carbon.Contracts.Identity.Characters.C2S;
using Carbon.Contracts.Identity.Characters.S2C;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Networking.Connection;
using Carbon.Desktop.Networking.Session;
using Carbon.Progression.Races;
using Nalix.Codec.Pooling;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Identity;

/// <summary>The account's characters: the list, their names, a new one, and the look of a starter.</summary>
/// <param name="connection">The session's connection, signed in.</param>
/// <param name="lookChosen">Told the look of a character just created.</param>
/// <param name="fallbackName">The name shown for a character the server has not listed.</param>
internal sealed class CharacterRoster(ServerConnection connection, Action<CharacterLook> lookChosen, string fallbackName)
{
    private readonly ServerConnection _connection = connection ?? throw new ArgumentNullException(nameof(connection));
    private readonly Action<CharacterLook> _lookChosen = lookChosen ?? throw new ArgumentNullException(nameof(lookChosen));
    private readonly ConcurrentDictionary<Guid, string> _characterNames = new();
    private readonly string _fallbackName = fallbackName ?? throw new ArgumentNullException(nameof(fallbackName));

    /// <summary>Gets the name of a character the server listed, or the one the client was started with.</summary>
    public string NameOf(Guid characterId) => _characterNames.TryGetValue(characterId, out string? name) ? name : _fallbackName;

    /// <inheritdoc cref="Abstractions.Identity.IAuthenticationGateway"/>
    public async Task<IReadOnlyList<CharacterRosterEntry>> ListCharactersAsync(CancellationToken ct = default)
    {
        TcpSession tcp = _connection.RequireSignedInTcp();
        RequestOptions reqOpts = RequestOptions.Default.WithTimeout(5000).WithEncrypt(tcp.State.EncryptionEnabled);

        List<CharacterRosterEntry> roster = [];
        using PacketScope<ListCharacters> lease = PacketFactory<ListCharacters>.Acquire();
        await foreach (ListCharactersReply item in tcp.StreamAnsweredAsync<ListCharactersReply>(
            lease.Value,
            reqOpts,
            ct).ConfigureAwait(false))
        {
            if (item.IsTerminator || item.CharacterId == Guid.Empty)
            {
                continue;
            }

            _characterNames[item.CharacterId] = item.Name;
            _ = CharacterLook.TryCreate(item.RaceId, item.BodyType, item.AppearanceOptions, out CharacterLook look);
            roster.Add(new CharacterRosterEntry(
                item.CharacterId,
                item.Name,
                item.Power,
                item.ZoneTier,
                item.PositionX,
                item.PositionY,
                look,
                (HeroArchetypeClass)item.ClassId,
                item.Traits));
        }

        return roster;
    }

    /// <inheritdoc cref="Abstractions.Identity.IAuthenticationGateway"/>
    public async Task<CharacterCreationOutcome> CreateCharacterAsync(
        string characterName,
        CharacterLook look,
        CancellationToken ct = default)
    {
        TcpSession tcp = _connection.RequireSignedInTcp();
        CharacterNameValidationError validationError = CharacterNameRules.Validate(characterName);
        if (validationError == CharacterNameValidationError.Length)
        {
            return new CharacterCreationOutcome(CharacterCreationStatus.NameLength);
        }

        if (validationError == CharacterNameValidationError.InvalidCharacters)
        {
            return new CharacterCreationOutcome(CharacterCreationStatus.InvalidName);
        }

        RequestOptions reqOpts = RequestOptions.Default.WithTimeout(5000).WithEncrypt(tcp.State.EncryptionEnabled).WithFailOnDirective(true);
        using PacketScope<CreateCharacter> lease = PacketFactory<CreateCharacter>.Acquire();
        lease.Value.CharacterName = characterName;
        lease.Value.RaceId = look.RaceId;
        lease.Value.BodyType = look.BodyType;
        lease.Value.AppearanceOptions = look.ToOptionArray();

        MutationResult created;
        try
        {
            created = await tcp.RequestAsync<MutationResult>(
                lease.Value,
                reqOpts,
                MutationReplies.CreateCharacter,
                ct).ConfigureAwait(false);
        }
        catch (RequestRejectedException ex)
        {
            return RequestRejections.IsTooFast(ex)
                ? new CharacterCreationOutcome(CharacterCreationStatus.TooFast)
                : new CharacterCreationOutcome(CharacterCreationStatus.Refused, ex.Reason.ToString());
        }
        catch (TimeoutException)
        {
            return new CharacterCreationOutcome(CharacterCreationStatus.NoAnswer);
        }

        using MutationResult reply = created;
        if (reply.Status == OpStatus.Ok)
        {
            _lookChosen(look);
            return new CharacterCreationOutcome(CharacterCreationStatus.Created);
        }

        if (reply.Status == OpStatus.Invalid)
        {
            return new CharacterCreationOutcome(CharacterCreationStatus.InvalidName);
        }

        if (reply.Status == OpStatus.Conflict)
        {
            return new CharacterCreationOutcome(CharacterCreationStatus.NameTaken);
        }

        return new CharacterCreationOutcome(CharacterCreationStatus.Refused, reply.Status.ToString());
    }

    /// <summary>
    /// The auto-login starter look: the catalog's default, on the first race's body named <paramref name="bodyCode"/>
    /// when it has one (ADR-042).
    /// </summary>
    internal static CharacterLook StarterLook(RaceCatalog? races, string? bodyCode)
    {
        if (races is null)
        {
            return default;
        }

        CharacterLook look = races.DefaultLook();
        BodyTypeDefinition? body = bodyCode is null ? null : FindBody(races.Races[0], bodyCode);
        if (body is null)
        {
            return look;
        }

        Span<byte> options = stackalloc byte[look.OptionCount];
        look.CopyOptionsTo(options);
        return new CharacterLook(look.RaceId, body.Id, options);
    }

    private static BodyTypeDefinition? FindBody(RaceDefinition race, string code)
    {
        foreach (BodyTypeDefinition body in race.Bodies)
        {
            if (string.Equals(body.Code, code, StringComparison.OrdinalIgnoreCase))
            {
                return body;
            }
        }

        return null;
    }
}
