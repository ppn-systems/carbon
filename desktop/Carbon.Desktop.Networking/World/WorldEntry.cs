// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity.Characters;
using Carbon.Contracts.Identity.Characters.S2C;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Networking.Bounties;
using Carbon.Desktop.Networking.Configuration;
using Carbon.Desktop.Networking.Connection;
using Carbon.Desktop.Networking.Identity;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Session;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;

namespace Carbon.Desktop.Networking.World;

/// <summary>
/// The way into a world: a first entry, which waits for the server's config, asks, arrives and fills the bag, and the
/// return over a new link after a lost one.
/// </summary>
/// <param name="connection">The transports and sign-in state.</param>
/// <param name="gameData">The synced catalogs.</param>
/// <param name="partings">Who forgets when.</param>
/// <param name="arrival">Turns the server's yes into a world.</param>
/// <param name="filling">Fills the bag from the server.</param>
/// <param name="bounties">The bounty board.</param>
/// <param name="roster">The names of the account's characters.</param>
internal sealed class WorldEntry(
    ServerConnection connection,
    GameConfigSession gameData,
    SessionPartings partings,
    WorldArrival arrival,
    InventoryFilling filling,
    BountySession bounties,
    CharacterRoster roster)
{
    /// <summary>How long the player waits for the server to let them in before being told and offered another try.</summary>
    private const int AnswerTimeoutMs = 15_000;

    /// <summary>
    /// How long the entry waits for the changes of the chunks around the player. A limit, not a promise: an answer that
    /// takes longer does not turn the player away, who sees that chunk's changes when they come.
    /// </summary>
    private const int SurroundingsTimeoutMs = 5_000;

    private readonly ServerConnection _connection = connection ?? throw new ArgumentNullException(nameof(connection));
    private readonly GameConfigSession _gameData = gameData ?? throw new ArgumentNullException(nameof(gameData));
    private readonly SessionPartings _partings = partings ?? throw new ArgumentNullException(nameof(partings));
    private readonly WorldArrival _arrival = arrival ?? throw new ArgumentNullException(nameof(arrival));
    private readonly InventoryFilling _filling = filling ?? throw new ArgumentNullException(nameof(filling));
    private readonly BountySession _bounties = bounties ?? throw new ArgumentNullException(nameof(bounties));
    private readonly CharacterRoster _roster = roster ?? throw new ArgumentNullException(nameof(roster));

    /// <summary>Selects a character and builds the world the server puts it in.</summary>
    public async Task<(bool Succeeded, string Message)> EnterWorldAsync(Guid characterId, CharacterLook? look = null, CancellationToken ct = default)
    {
        EntryFailure? failure = await this.TryEnterAsync(characterId, look, ct).ConfigureAwait(false);
        return failure is { } why ? (false, why.Text) : (true, GameText.Get("auth.entered"));
    }

    /// <summary>Returns the character to the world it was in, over a link a reconnect signed in on.</summary>
    /// <returns>Whether the server let it in.</returns>
    public async Task<bool> RejoinAsync(TcpSession tcp, RequestOptions reqOpts, CancellationToken ct)
    {
        // Wallet and needs are pushed again on entry, possibly before the reply.
        _partings.Part(new Departure(Partings.Return));

        using SelectCharacterReply enter =
            await WorldQuestion.AskAsync(tcp, _arrival.Hero, look: null, reqOpts, ct).ConfigureAwait(false);
        if (enter.Status != OpStatus.Ok)
        {
            return false;
        }

        _arrival.Return(enter, _partings);
        // Outside the reconnect's deadline and gate: it asks again until the bag is complete.
        _ = _filling.RefillAsync(tcp, reqOpts, _connection.LinkToken);

        _ = _arrival.AskForSurroundingsAsync(enter);
        _ = _bounties.TryQuery();
        return true;
    }

    private async Task<EntryFailure?> TryEnterAsync(Guid characterId, CharacterLook? look, CancellationToken ct)
    {
        if (characterId == Guid.Empty)
        {
            return new EntryFailure(EntryFailureKind.NoCharacter);
        }

        TcpSession tcp = _connection.RequireSignedInTcp();
        if (await this.WaitForConfigAsync(ct).ConfigureAwait(false) is { } unready)
        {
            return unready;
        }

        using CancellationTokenSource answered = CancellationTokenSource.CreateLinkedTokenSource(ct);
        answered.CancelAfter(AnswerTimeoutMs);
        try
        {
            return await this.EnterAsync(tcp, characterId, look, answered.Token, ct).ConfigureAwait(false);
        }
        catch (RequestRejectedException ex)
        {
            return new EntryFailure(EntryFailureKind.Rejected, Cause: ex);
        }
        catch (Exception ex) when (ex is TimeoutException || (ex is OperationCanceledException && !ct.IsCancellationRequested))
        {
            // Trying again is safe when the server admitted the character after all: entering replaces that session.
            return new EntryFailure(EntryFailureKind.NoAnswer);
        }
    }

    // Whoever waits for the entry keeps its loading screen up meanwhile, so the first frame has the changes around the
    // player. The player is in the world already: an answer that does not come is asked again from the frame.
    private static async Task WaitForSurroundingsAsync(Task surroundings, CancellationToken ct)
    {
        try
        {
            await surroundings.WaitAsync(TimeSpan.FromMilliseconds(SurroundingsTimeoutMs), ct).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
        }
    }

    // Gameplay tables come only from the server (ADR-014): never enter the world on stale or missing config.
    private async Task<EntryFailure?> WaitForConfigAsync(CancellationToken ct)
    {
        try
        {
            using CancellationTokenSource configTimeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            configTimeout.CancelAfter(SessionConfigSync.ConfigSyncTimeoutMs);
            _ = await _gameData.Config.WaitForGameConfigAsync(configTimeout.Token).ConfigureAwait(false);
            return null;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return new EntryFailure(EntryFailureKind.ConfigTimeout);
        }
        catch (InvalidOperationException ex)
        {
            return new EntryFailure(EntryFailureKind.ConfigUnusable, Cause: ex);
        }
    }

    // answered ends the whole entry at its deadline; ct is the caller's own, for what follows once the player is in.
    private async Task<EntryFailure?> EnterAsync(
        TcpSession tcp, Guid characterId, CharacterLook? look, CancellationToken answered, CancellationToken ct)
    {
        RequestOptions reqOpts = RequestOptions.Default.WithTimeout(5000).WithEncrypt(tcp.State.EncryptionEnabled).WithFailOnDirective(true);

        // Before the question: what the server pushes on entry may come before its reply.
        _partings.Part(new Departure(Partings.Entry));

        using SelectCharacterReply enter =
            await WorldQuestion.AskAsync(tcp, characterId, look, reqOpts.WithTimeout(AnswerTimeoutMs), answered).ConfigureAwait(false);
        if (enter.Status != OpStatus.Ok)
        {
            // ADR-124 D6: another character of the account is still in the world, or a save is on its way.
            return enter.Status == OpStatus.Conflict
                ? new EntryFailure(EntryFailureKind.Busy)
                : new EntryFailure(EntryFailureKind.Refused, enter.Status);
        }

        _arrival.Arrive(enter, characterId, _roster.NameOf(characterId), _partings);
        await _filling.FetchAsync(tcp, reqOpts, answered).ConfigureAwait(false);
        Task surroundings = _arrival.AskForSurroundingsAsync(enter);
        _ = _bounties.TryQuery();
        await _connection.HeroEnteredAsync(tcp, ct).ConfigureAwait(false);
        await WaitForSurroundingsAsync(surroundings, ct).ConfigureAwait(false);
        return null;
    }
}
