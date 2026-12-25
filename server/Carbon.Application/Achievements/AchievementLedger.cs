// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Achievements;
using Carbon.Abstractions.World;
using Carbon.Contracts.Social;
using Carbon.Progression.Achievements;

namespace Carbon.Application.Achievements;

/// <summary>
/// Achievements and titles (ADR-108): takes what players do and ask, keeps it in the book, has it loaded and saved, and
/// has it announced. One ledger serves every world, so progress follows a character across zones and survives a leave
/// until it is saved. Counting an event takes only the book's lock and allocates nothing until something is earned.
/// </summary>
public sealed class AchievementLedger : IAchievementRecorder, IAchievementService, IPlayerPresenceObserver
{
    private readonly AchievementBook _book;
    private readonly AchievementStorage _storage;
    private readonly AchievementAnnouncer _announcer;
    private readonly Func<ulong, int> _stageOf;

    /// <summary>Initializes a new instance of the <see cref="AchievementLedger"/> class.</summary>
    /// <param name="book">The characters.</param>
    /// <param name="storage">Loading and saving of the same book.</param>
    /// <param name="announcer">What is sent.</param>
    /// <param name="stageOf">The character stage of a power value.</param>
    public AchievementLedger(AchievementBook book, AchievementStorage storage, AchievementAnnouncer announcer, Func<ulong, int> stageOf)
    {
        _book = book ?? throw new ArgumentNullException(nameof(book));
        _storage = storage ?? throw new ArgumentNullException(nameof(storage));
        _announcer = announcer ?? throw new ArgumentNullException(nameof(announcer));
        _stageOf = stageOf ?? throw new ArgumentNullException(nameof(stageOf));
    }

    /// <inheritdoc/>
    public void Add(Guid characterId, AchievementCounter counter, uint amount = 1U) => this.Record(characterId, counter, amount, sum: true);

    /// <inheritdoc/>
    public void Reach(Guid characterId, AchievementCounter counter, uint value) => this.Record(characterId, counter, value, sum: false);

    /// <inheritdoc/>
    public void Seed(Guid characterId, AchievementCounter counter, uint value)
    {
        if (_book.Hold(characterId, counter, value) is { } view)
        {
            // What was already held is earned without a notice, but the player's tab still learns it.
            _announcer.Tab(view);
        }

        _storage.StartLoad(characterId);
    }

    /// <summary>Stops counting while a character plays in Creative Mode (ADR-108).</summary>
    public void SetCreative(Guid characterId, bool creative) => _book.SetCreative(characterId, creative);

    /// <inheritdoc/>
    public void OnPlayerEntered(ulong connectionId, Guid characterId, string characterName, ulong networkId, ulong power = 100UL, byte classId = 255)
    {
        ArgumentException.ThrowIfNullOrEmpty(characterName);
        if (!_book.TryEnter(connectionId, characterId, characterName, out string[] names, out string[] titleIds, out AchievementView? own))
        {
            return;
        }

        _announcer.Titles(connectionId, names, titleIds);
        if (own is { } view)
        {
            _announcer.Tab(view);
            _announcer.Title(view);
        }

        this.Seed(characterId, AchievementCounter.PowerStage, (uint)Math.Max(0, _stageOf(power)));
    }

    /// <inheritdoc/>
    public void OnPlayerLevelChanged(ulong connectionId, Guid characterId, ulong power) =>
        this.Reach(characterId, AchievementCounter.PowerStage, (uint)Math.Max(0, _stageOf(power)));

    /// <inheritdoc/>
    public void OnPlayerLeft(ulong connectionId) => _book.Leave(connectionId);

    /// <inheritdoc/>
    public void Handle(ulong connectionId, AchievementAction action, string titleId)
    {
        ArgumentNullException.ThrowIfNull(titleId);
        if (!_book.TryAnswer(connectionId, action, titleId, out AchievementResult result, out AchievementView view))
        {
            return;
        }

        _announcer.Tab(view, result, isReply: true);
        _announcer.Title(view);
        _storage.StartLoad(view.CharacterId);
    }

    /// <summary>Waits for every load that has started (tests, shutdown).</summary>
    public Task WaitForLoadsAsync() => _storage.WaitForLoadsAsync();

    /// <summary>Saves every changed character, retries failed loads and forgets saved characters who left.</summary>
    public Task FlushAsync(CancellationToken ct = default) => _storage.FlushAsync(ct);

    private void Record(Guid characterId, AchievementCounter counter, uint amount, bool sum)
    {
        if (!_book.TryCount(characterId, counter, amount, sum, out AchievementView view, out List<AchievementDefinition>? earned))
        {
            return;
        }

        if (earned is not null)
        {
            _announcer.Earned(view, earned);
        }

        _storage.StartLoad(characterId);
    }
}
