// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Social;
using Carbon.Contracts.Social;

namespace Carbon.Application.Social;

/// <summary>A guild in memory (ADR-060, ADR-066). Guarded by the service's gate.</summary>
internal sealed class Guild(Guid id, string name, string tag, DateTimeOffset createdUtc, string notice = "")
{
    public Guid Id { get; } = id;

    public string Name { get; } = name;

    public string Tag { get; } = tag;

    public DateTimeOffset CreatedUtc { get; } = createdUtc;

    public string Notice { get; set; } = notice ?? string.Empty;

    public List<GuildMemberRecord> Members { get; } = [];

    /// <summary>Renown from guild wars (ADR-097).</summary>
    public int Renown { get; set; }

    public int IndexOf(Guid characterId)
    {
        for (int i = 0; i < this.Members.Count; i++)
        {
            if (this.Members[i].CharacterId == characterId)
            {
                return i;
            }
        }

        return -1;
    }

    public int IndexOf(string name)
    {
        for (int i = 0; i < this.Members.Count; i++)
        {
            if (string.Equals(this.Members[i].Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    public GuildRank RankOf(Guid characterId)
    {
        int i = this.IndexOf(characterId);
        return i < 0 ? GuildRank.None : this.Members[i].Rank;
    }

    public GuildRecord ToRecord() => new(this.Id, this.Name, this.Tag, this.CreatedUtc, [.. this.Members], this.Notice, this.Renown);
}
