// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Social;
using Carbon.Contracts.Social;

namespace Carbon.Application.Social;

/// <summary>A guild in memory (ADR-060, ADR-066). Only the guild writes itself. Guarded by the service's gate.</summary>
internal sealed class Guild(Guid id, string name, string tag, DateTimeOffset createdUtc, string notice = "", int renown = 0)
{
    private readonly List<GuildMemberRecord> _members = [];

    public Guid Id { get; } = id;

    public string Name { get; } = name;

    public string Tag { get; } = tag;

    public DateTimeOffset CreatedUtc { get; } = createdUtc;

    public string Notice { get; private set; } = notice ?? string.Empty;

    public IReadOnlyList<GuildMemberRecord> Members => _members;

    /// <summary>Renown from guild wars (ADR-097).</summary>
    public int Renown { get; private set; } = renown;

    public void Seat(GuildMemberRecord member) => _members.Add(member);

    public void Remove(Guid characterId) => _members.RemoveAt(this.IndexOf(characterId));

    public void SetRank(Guid characterId, GuildRank rank)
    {
        int i = this.IndexOf(characterId);
        _members[i] = _members[i] with { Rank = rank };
    }

    /// <summary>Makes <paramref name="next"/> the leader and <paramref name="current"/> an officer.</summary>
    public void TransferLead(Guid current, Guid next)
    {
        this.SetRank(next, GuildRank.Leader);
        this.SetRank(current, GuildRank.Officer);
    }

    /// <summary>Copies what an online member shows into their seat; a character without one is ignored.</summary>
    public void Refresh(SocialMember online, long lastOnlineUnixSeconds)
    {
        int i = this.IndexOf(online.CharacterId);
        if (i >= 0)
        {
            _members[i] = _members[i] with
            {
                Name = online.Name,
                Power = online.Power,
                ClassId = online.ClassId,
                LastOnlineUnixSeconds = lastOnlineUnixSeconds,
            };
        }
    }

    public void SetNotice(string notice) => this.Notice = notice;

    public void AddRenown(int renown) => this.Renown += renown;

    public int IndexOf(Guid characterId)
    {
        for (int i = 0; i < _members.Count; i++)
        {
            if (_members[i].CharacterId == characterId)
            {
                return i;
            }
        }

        return -1;
    }

    public int IndexOf(string name)
    {
        for (int i = 0; i < _members.Count; i++)
        {
            if (string.Equals(_members[i].Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    public GuildRank RankOf(Guid characterId)
    {
        int i = this.IndexOf(characterId);
        return i < 0 ? GuildRank.None : _members[i].Rank;
    }

    public GuildRecord ToRecord() => new(this.Id, this.Name, this.Tag, this.CreatedUtc, [.. _members], this.Notice, this.Renown);
}
