// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Chat.C2S;
using Carbon.Contracts.Social.Chat.S2C;
using Carbon.Contracts.Social.Commands;
using Carbon.Contracts.Social.Commands.C2S;
using Carbon.Contracts.Social.Commands.S2C;
using Carbon.Contracts.Social.Notices.C2S;
using Carbon.Contracts.Social.Notices.S2C;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Core.Transport;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Social;

/// <summary>
/// Chat (ADR-058): sends <see cref="SendChatLine"/>, <see cref="SetPlayerBlocked"/> and <see cref="AnswerSystemNotice"/>,
/// and queues <see cref="ChatMessageEvent"/> and <see cref="SystemNoticeEvent"/> pushes (and keeps the <see cref="ChatSettingsChangedEvent"/> fee) (network thread) until the UI drains them.
/// </summary>
/// <param name="outbox">Where it sends from.</param>
internal sealed class ChatSession(PacketOutbox outbox) : SessionFeature, IChatSession
{
    /// <summary>Most lines held between two drains; older ones are dropped (the panel keeps its own scrollback).</summary>
    public const int MaxQueued = 256;

    private readonly PacketOutbox _outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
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
        _ = PacketOutbox.SendAsync<RunCommandLine>(session, p => p.Text = clipped);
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

        _ = PacketOutbox.SendAsync<SendChatLine>(session, p =>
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

        _ = PacketOutbox.SendAsync<SetPlayerBlocked>(session, p =>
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

        _ = PacketOutbox.SendAsync<AnswerSystemNotice>(session, p =>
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
    public void OnChatSettingsChangedEvent(ChatSettingsChangedEvent pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        Volatile.Write(ref _worldFee, pkt.WorldFeeDiamonds);
    }

    /// <summary>Takes a pushed chat line (network thread).</summary>
    /// <param name="pkt">The packet.</param>
    public void OnChatMessageEvent(ChatMessageEvent pkt)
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
    public void OnSystemNoticeEvent(SystemNoticeEvent pkt)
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
    public void OnCommandTreeChangedEvent(CommandTreeChangedEvent pkt)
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
    public void OnCommandFeedbackEvent(CommandFeedbackEvent pkt)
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

    private TcpSession? Connected() => _outbox.Ready is { IsConnected: true } session ? session : null;

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions)
    {
        subscriptions.Add(tcp.On<ChatMessageEvent>(this.OnChatMessageEvent));
        subscriptions.Add(tcp.On<SystemNoticeEvent>(this.OnSystemNoticeEvent));
        subscriptions.Add(tcp.On<ChatSettingsChangedEvent>(this.OnChatSettingsChangedEvent));
        subscriptions.Add(tcp.On<CommandTreeChangedEvent>(this.OnCommandTreeChangedEvent));
        subscriptions.Add(tcp.On<CommandFeedbackEvent>(this.OnCommandFeedbackEvent));
    }
}
