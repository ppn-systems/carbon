// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using Carbon.Abstractions.Persistence.Progression;
using Carbon.Application.World.Players.Activities;

namespace Carbon.Application.World.Codex;

/// <summary>
/// What characters found and killed in visits whose codex was never read (ADR-079). Each record holds those visits alone
/// and is added to the stored codex, never written over it. Shared by every world and thread-safe.
/// </summary>
internal sealed class CodexUnsaved
{
    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, CharacterCodexRecord> _waiting = [];
    private readonly Dictionary<Guid, (int Version, bool Writing)> _claims = [];

    /// <summary>Queues a visit that ended before its codex was read.</summary>
    public void Add(CharacterCodexRecord visit)
    {
        lock (_gate)
        {
            _waiting[visit.CharacterId] = _waiting.TryGetValue(visit.CharacterId, out CharacterCodexRecord? older)
                ? Sum(older, visit)
                : visit;
        }
    }

    /// <summary>Takes a mark before the stored codex is read, for <see cref="TryTake"/>.</summary>
    public int Version(Guid characterId)
    {
        lock (_gate)
        {
            return _claims.GetValueOrDefault(characterId).Version;
        }
    }

    /// <summary>
    /// Hands the waiting visits to a codex just read, which carries them from now on. False when they are being written,
    /// or were since <paramref name="version"/> was taken: the read may predate that write, so read again.
    /// </summary>
    public bool TryTake(Guid characterId, int version, out CharacterCodexRecord? waiting)
    {
        lock (_gate)
        {
            (int current, bool writing) = _claims.GetValueOrDefault(characterId);
            waiting = null;
            if (writing || current != version)
            {
                return false;
            }

            _ = _waiting.Remove(characterId, out waiting);
            return true;
        }
    }

    /// <summary>Takes every waiting visit of <paramref name="wanted"/> to write it; end each with <see cref="EndWrite"/>.</summary>
    public List<CharacterCodexRecord> BeginWrites(Predicate<Guid> wanted)
    {
        lock (_gate)
        {
            List<CharacterCodexRecord> claimed = [];
            foreach (KeyValuePair<Guid, CharacterCodexRecord> pair in _waiting)
            {
                if (wanted(pair.Key) && !_claims.GetValueOrDefault(pair.Key).Writing)
                {
                    claimed.Add(pair.Value);
                }
            }

            foreach (CharacterCodexRecord record in claimed)
            {
                _ = _waiting.Remove(record.CharacterId);
                _claims[record.CharacterId] = (_claims.GetValueOrDefault(record.CharacterId).Version + 1, true);
            }

            return claimed;
        }
    }

    /// <summary>A write finished; a failed one puts the visits back.</summary>
    public void EndWrite(CharacterCodexRecord visit, bool written)
    {
        lock (_gate)
        {
            _claims[visit.CharacterId] = (_claims.GetValueOrDefault(visit.CharacterId).Version, false);
            if (!written)
            {
                _waiting[visit.CharacterId] = _waiting.TryGetValue(visit.CharacterId, out CharacterCodexRecord? newer)
                    ? Sum(visit, newer)
                    : visit;
            }
        }
    }

    /// <summary>Kills add up; discoveries are the union.</summary>
    public static CharacterCodexRecord Sum(CharacterCodexRecord into, CharacterCodexRecord visit)
    {
        PlayerCodexState state = new();
        CodexBinaryCodec.DeserializeInto(into, state);
        CodexBinaryCodec.Add(visit, state);
        return CodexBinaryCodec.Serialize(into.CharacterId, state);
    }
}
