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
            if ((!_onlineOnly || member.Online) && (name.Length == 0 || member.Name.Contains(name, StringComparison.OrdinalIgnoreCase)))
            {
                _listed.Add(member);
            }
        }

        return _listed;
    }

    /// <summary>The member the player chose; until then the first other one listed, or oneself when there is no other.</summary>
    public bool TryGetChosen(SocialSnapshot snapshot, SocialModalState state, string self, out GuildMemberEntry member)
    {
        if (state.SelectedMemberName.Length > 0)
        {
            for (int i = 0; i < snapshot.Members.Count; i++)
            {
                if (IsNamed(snapshot.Members[i], state.SelectedMemberName))
                {
                    member = snapshot.Members[i];
                    return true;
                }
            }
        }

        IReadOnlyList<GuildMemberEntry> listed = this.List(snapshot, state);
        for (int i = 0; i < listed.Count; i++)
        {
            if (!IsNamed(listed[i], self))
            {
                member = listed[i];
                return true;
            }
        }

        member = listed.Count > 0 ? listed[0] : default;
        return listed.Count > 0;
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
