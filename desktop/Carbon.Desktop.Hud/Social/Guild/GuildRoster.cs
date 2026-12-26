// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Social;

namespace Carbon.Desktop.Hud.Social.Guild;

/// <summary>Who the guild page lists and who is chosen. Reading either changes nothing the player chose.</summary>
internal sealed class GuildRoster
{
    private readonly List<GuildMemberEntry> _listed = new(SocialLimits.MaxGuildMembers);
    private SocialSnapshot? _snapshot;
    private bool _onlineOnly;
    private string _query = string.Empty;

    // Who was chosen while the player had chosen nobody: kept, so a login or a change of rank moves nobody under the pointer.
    private string _default = string.Empty;

    /// <summary>Gets a number that changes when the player changes the filter, so the list starts at its top again.</summary>
    public int FilterStamp { get; private set; }

    /// <summary>Gets the members the filter lets through, in the server's order.</summary>
    public IReadOnlyList<GuildMemberEntry> List(SocialSnapshot snapshot, SocialModalState state)
    {
        string query = state.MemberSearchInput.Text;
        bool sameFilter = _onlineOnly == state.GuildOnlineOnly && string.Equals(_query, query, StringComparison.Ordinal);
        if (ReferenceEquals(_snapshot, snapshot) && sameFilter)
        {
            return _listed;
        }

        if (!sameFilter)
        {
            this.FilterStamp++;
        }

        _snapshot = snapshot;
        _onlineOnly = state.GuildOnlineOnly;
        _query = query;
        _listed.Clear();
        string name = query.Trim();
        for (int i = 0; i < snapshot.Members.Count; i++)
        {
            GuildMemberEntry member = snapshot.Members[i];
            if ((!_onlineOnly || member.Online) && Matches(member, name))
            {
                _listed.Add(member);
            }
        }

        return _listed;
    }

    /// <summary>
    /// The member the player chose; until then the first other one, who stays chosen while in the guild and until
    /// <see cref="Forget"/>, or oneself when there is no other.
    /// </summary>
    public bool TryGetChosen(SocialSnapshot snapshot, SocialModalState state, string self, out GuildMemberEntry member)
    {
        if (TryFind(snapshot, state.SelectedMemberName, out member) || TryFind(snapshot, _default, out member))
        {
            return true;
        }

        for (int i = 0; i < snapshot.Members.Count; i++)
        {
            if (!IsNamed(snapshot.Members[i], self))
            {
                member = snapshot.Members[i];
                _default = member.Name;
                return true;
            }
        }

        member = snapshot.Members.Count > 0 ? snapshot.Members[0] : default;
        return snapshot.Members.Count > 0;
    }

    /// <summary>Forgets the default, for a page that starts over.</summary>
    public void Forget() => _default = string.Empty;

    /// <summary>Whether the search <paramref name="query"/> names <paramref name="member"/>; an empty one names everybody.</summary>
    public static bool Matches(GuildMemberEntry member, string query) =>
        query.Length == 0 || member.Name.Contains(query, StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether anybody in the guild is named by <paramref name="query"/>, listed or not.</summary>
    public static bool AnyMatches(SocialSnapshot snapshot, string query)
    {
        for (int i = 0; i < snapshot.Members.Count; i++)
        {
            if (Matches(snapshot.Members[i], query))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The language key of what the roster says it lacks, or nothing: under an empty list, or under one's own row when the
    /// online chip leaves nobody else (one's own row is always online).
    /// </summary>
    public static string? Missing(SocialSnapshot snapshot, IReadOnlyList<GuildMemberEntry> listed, string query, bool onlineOnly, string self)
    {
        if (listed.Count == 0)
        {
            // A name the chip hides is not a name nobody has.
            return query.Length == 0 ? "social.guild.nobody_online"
                : AnyMatches(snapshot, query) ? "social.empty.search"
                : "social.guild.no_such_member";
        }

        return onlineOnly && query.Length == 0 && snapshot.Members.Count > 1 && listed.Count == 1 && IsNamed(listed[0], self)
            ? "social.guild.nobody_online"
            : null;
    }

    private static bool TryFind(SocialSnapshot snapshot, string name, out GuildMemberEntry member)
    {
        for (int i = 0; name.Length > 0 && i < snapshot.Members.Count; i++)
        {
            if (IsNamed(snapshot.Members[i], name))
            {
                member = snapshot.Members[i];
                return true;
            }
        }

        member = default;
        return false;
    }

    public static bool IsNamed(GuildMemberEntry member, string name) =>
        string.Equals(member.Name, name, StringComparison.OrdinalIgnoreCase);

    public static int CountOnline(SocialSnapshot snapshot)
    {
        int online = 0;
        for (int i = 0; i < snapshot.Members.Count; i++)
        {
            online += snapshot.Members[i].Online ? 1 : 0;
        }

        return online;
    }
}
