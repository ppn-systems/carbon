// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Networking.Core.Transport;

/// <summary>
/// The server's last answer to a window's command, kept until the window reads it, once. Not thread-safe: the network
/// thread puts and the frame takes, both under the owning session's lock.
/// </summary>
internal struct ReplySlot<T>
    where T : struct
{
    private T? _reply;

    /// <summary>Keeps <paramref name="reply"/>, replacing an unread one.</summary>
    internal void Put(T reply) => _reply = reply;

    /// <summary>Drops an unread reply.</summary>
    internal void Clear() => _reply = null;

    /// <summary>Takes the unread reply, if there is one.</summary>
    internal bool TryTake(out T reply)
    {
        reply = _reply ?? default;
        bool any = _reply.HasValue;
        _reply = null;
        return any;
    }
}
