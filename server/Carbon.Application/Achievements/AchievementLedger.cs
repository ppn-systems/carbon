// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Achievements;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Contracts.Social;
using Carbon.Progression.Achievements;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.Achievements;

/// <summary>
/// Achievements and titles (ADR-108): takes what players do and ask, keeps it in the book, has it loaded and saved, and
/// has it announced. One ledger serves every world, so progress follows a character across zones and survives a leave
/// until it is saved. Counting an event takes only the book's lock and allocates nothing until something is earned.
/// </summary>
public sealed class AchievementLedger : IAchievementRecorder, IAchievementService, IPlayerPresenceObserver
{
    private readonly Lock _loadsGate = new();
    private readonly List<Task> _loads = [];
    private readonly AchievementCatalog _catalog;
    private readonly AchievementBook _book;
    private readonly IAchievementStore? _store;
    private readonly IAchievementHistory? _history;
    private readonly ILogger? _logger;
    private readonly AchievementAnnouncer _announcer;
    private readonly Func<ulong, int> _stageOf;

    /// <summary>Initializes a new instance of the <see cref="AchievementLedger"/> class.</summary>
    /// <param name="catalog">The achievements.</param>
    /// <param name="book">The characters.</param>
    /// <param name="store">Saved progress, or <see langword="null"/> to keep it in memory only.</param>
    /// <param name="announcer">What is sent.</param>
    /// <param name="stageOf">The character stage of a power value.</param>
    /// <param name="history">What existing characters had before achievements (ADR-108 D2).</param>
    /// <param name="logger">Store failures.</param>
    public AchievementLedger(
        AchievementCatalog catalog,
        AchievementBook book,
        IAchievementStore? store,
        AchievementAnnouncer announcer,
        Func<ulong, int> stageOf,
        IAchievementHistory? history = null,
        ILogger? logger = null)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _book = book ?? throw new ArgumentNullException(nameof(book));
        _store = store;
        _announcer = announcer ?? throw new ArgumentNullException(nameof(announcer));
        _stageOf = stageOf ?? throw new ArgumentNullException(nameof(stageOf));
        _history = history;
        _logger = logger;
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

        this.StartLoad(characterId);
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
        this.StartLoad(view.CharacterId);
    }

    /// <summary>Starts the load of a character unless it is loaded or loading.</summary>
    private void StartLoad(Guid characterId)
    {
        if (!_book.TryBeginLoad(characterId))
        {
            return;
        }

        Task load = this.LoadAsync(characterId);
        lock (_loadsGate)
        {
            if (!load.IsCompleted)
            {
                _loads.Add(load);
            }
        }
    }

    /// <summary>Waits for every load that has started (tests, shutdown).</summary>
    public Task WaitForLoadsAsync()
    {
        lock (_loadsGate)
        {
            return Task.WhenAll(_loads);
        }
    }

    /// <summary>Saves every changed character, retries failed loads and forgets saved characters who left.</summary>
    public async Task FlushAsync(CancellationToken ct = default)
    {
        foreach (Guid characterId in _book.Unloaded())
        {
            this.StartLoad(characterId);
        }

        await this.WaitForLoadsAsync().ConfigureAwait(false);
        lock (_loadsGate)
        {
            _ = _loads.RemoveAll(static t => t.IsCompleted);
        }

        // Without a store the book holds the only copy: nothing is saved and nobody is forgotten.
        List<CharacterAchievementRecord> records = _book.TakeUnsaved();
        if (_store is null)
        {
            return;
        }

        foreach (CharacterAchievementRecord record in records)
        {
            try
            {
                await _store.UpsertAsync(record, ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                _book.KeepUnsaved(record.CharacterId);
                _logger?.LogWarning(ex, "Failed to persist achievements for character {CharacterId}", record.CharacterId);
            }
        }

        _book.ForgetSaved();
    }

    private async Task LoadAsync(Guid characterId)
    {
        try
        {
            CharacterAchievementRecord? record = _store is null
                ? null
                : await _store.LoadAsync(characterId).ConfigureAwait(false);
            uint[]? history = record is null && _history is not null
                ? await _history.ReadAsync(characterId).ConfigureAwait(false)
                : null;
            AchievementProgress? saved = record is null ? null : AchievementRecordText.Read(_catalog, record);
            AchievementView view = _book.CompleteLoad(characterId, saved, history, out List<AchievementDefinition>? earned);
            if (earned is not null)
            {
                _announcer.Earned(view, earned);
            }
            else
            {
                _announcer.Tab(view);
            }

            _announcer.Title(view);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Nothing is saved for an unloaded character, so the stored progress is never overwritten.
            _book.FailLoad(characterId);
            _logger?.LogWarning(ex, "Failed to load achievements for character {CharacterId}", characterId);
        }
    }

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

        this.StartLoad(characterId);
    }
}
