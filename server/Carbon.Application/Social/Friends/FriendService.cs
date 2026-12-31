// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Abstractions.Social.Friends;

namespace Carbon.Application.Social.Friends;

/// <summary>Hands what is asked about friends to its use case.</summary>
internal sealed class FriendService(FriendRequesting requesting, FriendRemoving removing) : IFriendService
{
    public ValueTask RequestAsync(ulong connectionId, string targetName) => requesting.RequestAsync(connectionId, targetName);

    public ValueTask RemoveAsync(ulong connectionId, string targetName) => removing.RemoveAsync(connectionId, targetName);
}
