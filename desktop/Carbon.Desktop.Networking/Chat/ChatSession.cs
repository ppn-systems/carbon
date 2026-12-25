// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.C2S;
using Carbon.Contracts.Social.S2C;
using Carbon.Desktop.Abstractions.Chat;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Codec.DataFrames;
using Nalix.Codec.Pooling;
using Nalix.SDK.Transport;

namespace Carbon.Desktop.Networking.Chat;

/// <summary>
/// Chat (ADR-058): sends <see cref="ChatSend"/>, <see cref="ChatBlockRequest"/> and <see cref="SystemNoticeAnswer"/>,
/// and queues <see cref="ChatMessage"/> and <see cref="SystemNotice"/> pushes (and keeps the <see cref="ChatSettings"/> fee) (network thread) until the UI drains them.
/// </summary>
/// <param name="tcp">Gets the TCP session while the world session is ready, else <see langword="null"/>.</param>
public sealed class ChatSession(Func<TcpSession?> tcp) : IChatSession
{
    /// <summary>Most lines held between two drains; older ones are dropped (the panel keeps its own scrollback).</summary>
    public const int MaxQueued = 256;

    private readonly Func<TcpSession?> _tcp = tcp ?? throw new ArgumentNullException(nameof(tcp));
    private readonly ConcurrentQueue<ChatLine> _incoming = new();
    private volatile CommandTreeEntry[] _availableCommands = [];
    private int _worldFee;

    /// <inheritdoc/>
    public int WorldFeeDiamonds => Volatile.Read(ref _worldFee);

    /// <inheritdoc/>
    public IReadOnlyList<CommandTreeEntry> AvailableCommands => _availableCommands;

    /// <inheritdoc/>
    public bool TrySendCommand(string rawCommand)
    {
        if (string.IsNullOrWhiteSpace(rawCommand) || this.Connected() is not TcpSession session)
        {
            return false;
        }

        string trimmed = rawCommand.Trim();
        string clipped = trimmed.Length > ChatLimits.MaxCommandLength ? trimmed[..ChatLimits.MaxCommandLength] : trimmed;
        _ = SendAsync<CommandExecute>(session, p => p.Text = clipped);
        return true;
    }

    /// <inheritdoc/>
    public bool TrySend(ChatChannel channel, string targetName, string text)
    {
        // A message that is too long is not cut: the caller keeps what was typed and says why.
        if (string.IsNullOrWhiteSpace(text) || text.Length > ChatLimits.MaxTextLength || this.Connected() is not TcpSession session)
        {
            return false;
        }

        _ = SendAsync<ChatSend>(session, p =>
        {
            p.Channel = channel;
            p.TargetName = targetName ?? string.Empty;
            p.Text = text;
        });
        return true;
    }

    /// <inheritdoc/>
    public bool TrySetBlocked(string targetName, bool block)
    {
        if (string.IsNullOrWhiteSpace(targetName) || this.Connected() is not TcpSession session)
        {
            return false;
        }

        _ = SendAsync<ChatBlockRequest>(session, p =>
        {
            p.TargetName = targetName;
            p.Block = block;
        });
        return true;
    }

    /// <inheritdoc/>
    public bool TryAnswer(uint noticeId, bool accept)
    {
        if (noticeId == 0U || this.Connected() is not TcpSession session)
        {
            return false;
        }

        _ = SendAsync<SystemNoticeAnswer>(session, p =>
        {
            p.NoticeId = noticeId;
            p.Accept = accept;
        });
        return true;
    }

    /// <summary>
    /// Forgets what belongs to the character that left: undrained lines, the World fee and the command list. The next
    /// sign-in and world entry push the fee and the list again.
    /// </summary>
    public void Reset()
    {
        _incoming.Clear();
        _availableCommands = [];
        Volatile.Write(ref _worldFee, 0);
    }

    /// <inheritdoc/>
    public void DrainIncoming(List<ChatLine> output)
    {
        ArgumentNullException.ThrowIfNull(output);
        while (_incoming.TryDequeue(out ChatLine? line))
        {
            output.Add(line);
        }
    }

    /// <summary>Takes the pushed chat settings (network thread).</summary>
    /// <param name="pkt">The packet.</param>
    public void OnChatSettings(ChatSettings pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        Volatile.Write(ref _worldFee, pkt.WorldFeeDiamonds);
    }

    /// <summary>Takes a pushed chat line (network thread).</summary>
    /// <param name="pkt">The packet.</param>
    public void OnChatMessage(ChatMessage pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        this.Enqueue(new ChatLine
        {
            Channel = pkt.Channel,
            SenderId = pkt.SenderId,
            SenderName = pkt.SenderName ?? string.Empty,
            Text = pkt.Text ?? string.Empty,
            IsOutgoing = pkt.IsOutgoing,
        });
    }

    /// <summary>Takes a pushed system line (network thread).</summary>
    /// <param name="pkt">The packet.</param>
    public void OnSystemNotice(SystemNotice pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);

        // The pooled packet is reused after this returns: copy the arguments out.
        string[] args = pkt.Args is { Length: > 0 } a ? [.. a] : [];
        this.Enqueue(new ChatLine
        {
            Channel = ChatChannel.System,
            NoticeKind = pkt.Kind,
            Args = args,
            NoticeId = pkt.NoticeId,
            ReceivedAt = TimeProvider.System.GetUtcNow(),
        });
    }

    /// <summary>Takes the authorized slash-command catalog pushed on sign-in, role updates, or <c>/reload</c> (network thread, ADR-065).</summary>
    public void OnCommandTreeSync(CommandTreeSync pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        if (pkt.Entries is not { Length: > 0 } raw)
        {
            _availableCommands = [];
            return;
        }

        List<CommandTreeEntry> parsed = new(raw.Length);
        for (int i = 0; i < raw.Length; i++)
        {
            if (CommandTreeEntry.TryParse(raw[i], out CommandTreeEntry entry))
            {
                parsed.Add(entry);
            }
        }

        _availableCommands = [.. parsed];
    }

    /// <summary>Takes a structured slash-command feedback packet (network thread, ADR-065).</summary>
    public void OnCommandFeedback(CommandFeedback pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        if (pkt.Code == CommandFeedbackCode.None)
        {
            return;
        }

        string[] args = pkt.Args is { Length: > 0 } a ? [.. a] : [];
        this.Enqueue(new ChatLine
        {
            Channel = ChatChannel.System,
            CommandFeedbackCode = pkt.Code,
            IsCommandError = pkt.IsError,
            Args = args,
        });
    }

    private void Enqueue(ChatLine line)
    {
        _incoming.Enqueue(line);
        while (_incoming.Count > MaxQueued && _incoming.TryDequeue(out _))
        {
        }
    }

    private TcpSession? Connected() => _tcp() is { IsConnected: true } session ? session : null;

    private static async Task SendAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TPacket>(TcpSession session, Action<TPacket> populate)
        where TPacket : PacketBase<TPacket>, IPacketStaticOpcode, new()
    {
        try
        {
            using PacketScope<TPacket> lease = PacketFactory<TPacket>.Acquire();
            populate(lease.Value);
            await session.SendAsync(lease.Value, session.State.EncryptionEnabled, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // A dropped connection is handled by the session's own fault path; the line is simply not sent.
        }
    }
}
