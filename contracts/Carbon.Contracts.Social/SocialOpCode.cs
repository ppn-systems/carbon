// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Social;

/// <summary>
/// Carbon social opcodes: chat and system notices (ADR-058).
/// <para>Range <c>0x5000–0x50FF</c> (Social band) is reserved for the Social module.</para>
/// </summary>
/// <remarks>
/// Opcode layout within the Social range:
/// <list type="table">
///   <item><term>0x5001–0x500F</term><description>C2S — chat send, block list, notice answers</description></item>
///   <item><term>0x5010–0x501F</term><description>S2C — chat lines and system notices</description></item>
/// </list>
/// </remarks>
public static class SocialOpCode
{
    // ── C2S: Client → Server (0x5001–0x500F) ────────────────────────────────

    /// <summary>The player sends one chat line on a channel.</summary>
    public const ushort ChatSend = 0x5001;

    /// <summary>The player blocks or unblocks another player by name.</summary>
    public const ushort ChatBlock = 0x5002;

    /// <summary>The player accepts or declines a system notice that offers a choice (trade, friend or guild invite).</summary>
    public const ushort SystemNoticeAnswer = 0x5003;

    // ── S2C: Server → Client (0x5010–0x501F) ────────────────────────────────

    /// <summary>One chat line delivered to a recipient.</summary>
    public const ushort ChatMessage = 0x5010;

    /// <summary>One system line, localized on the client from its kind and arguments.</summary>
    public const ushort SystemNotice = 0x5011;

    /// <summary>Chat settings the client shows before sending (the World line's diamond fee).</summary>
    public const ushort ChatSettings = 0x5012;
}
