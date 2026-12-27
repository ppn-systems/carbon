// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Contracts.Social.Friends;
using Carbon.Contracts.Social.Notices;

namespace Carbon.Application.Social.Friends;

/// <summary>Chooses the use case of a friend command.</summary>
internal sealed class FriendRouting(SocialState state, FriendRequesting requesting, FriendRemoving removing)
{
    public ValueTask HandleAsync(ulong connectionId, FriendAction action, string? targetName) => action switch
    {
        FriendAction.Request => requesting.RequestAsync(connectionId, targetName),
        FriendAction.Remove => removing.RemoveAsync(connectionId, targetName),
        FriendAction.None => state.RefuseAsync(connectionId, SystemNoticeKind.MessageRejected),
        _ => state.RefuseAsync(connectionId, SystemNoticeKind.MessageRejected),
    };
}
