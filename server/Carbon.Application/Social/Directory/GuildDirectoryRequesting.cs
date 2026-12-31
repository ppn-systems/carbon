// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.Social.Guilds;
using Carbon.Application.Social.State;
using Carbon.Contracts.Social.Guilds;

namespace Carbon.Application.Social.Directory;

/// <summary>A player asks for a page of the guild directory; what they asked for is kept to send it again.</summary>
internal sealed class GuildDirectoryRequesting(SocialState state, GuildDirectoryQueries directory, ISocialOutboundSink sink)
{
    public ValueTask RequestAsync(ulong connectionId, string? searchQuery, GuildDirectorySort sort, ushort page)
    {
        GuildDirectoryView? view = null;
        lock (state.Gate)
        {
            if (state.ByConnection.TryGetValue(connectionId, out SocialMember? member))
            {
                member.LastDirectoryQuery = GuildDirectoryQueries.CleanSearch(searchQuery);
                member.LastDirectorySort = sort;
                member.LastDirectoryPage = page;
                view = directory.BuildDirectoryViewLocked(member, searchQuery, sort, page);
            }
        }

        if (view is not null)
        {
            sink.SendGuildDirectory(connectionId, view);
        }

        return ValueTask.CompletedTask;
    }
}
