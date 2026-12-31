// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Social.Guilds;
using Carbon.Application.World.War.Arena;
using Carbon.Combat.War;

namespace Carbon.Application.World.War.Matches;

/// <summary>One guild's half of a war. Only touched under the war world's lock.</summary>
internal sealed class GuildWarSide(GuildWarGuild guild)
{
    /// <summary>Gets the guild, as named when the war was declared.</summary>
    public GuildWarGuild Guild { get; } = guild;

    /// <summary>Gets the fighters on the field; the first <see cref="Count"/> are set.</summary>
    public WarFighter?[] Fighters { get; } = new WarFighter?[GuildWarRules.MaxPerSide];

    /// <summary>Gets how many fighters are on the field.</summary>
    public int Count { get; private set; }

    /// <summary>Gets whether a member is still in the guild of this side.</summary>
    public bool IsOwn(in GuildWarMember member) => member.GuildId == this.Guild.GuildId;

    /// <summary>Puts a fighter on the field.</summary>
    public bool TryAdd(WarFighter fighter)
    {
        if (this.Count >= this.Fighters.Length)
        {
            return false;
        }

        this.Fighters[this.Count++] = fighter;
        return true;
    }

    /// <summary>Takes a fighter off the field.</summary>
    public void Remove(WarFighter fighter)
    {
        for (int i = 0; i < this.Count; i++)
        {
            if (ReferenceEquals(this.Fighters[i], fighter))
            {
                this.Fighters[i] = this.Fighters[--this.Count];
                this.Fighters[this.Count] = null;
                return;
            }
        }
    }
}
