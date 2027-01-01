// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Commands;
using Carbon.Application.Chat;
using Carbon.Application.World;
using Carbon.Runtime.Composition.Parts;
using Carbon.Runtime.Configuration;

namespace Carbon.Runtime.Composition.Commands;

/// <summary>What the commands read and change of the game.</summary>
internal sealed record CommandWorld(
    WorldDirectory World,
    ChatParts Chat,
    ICommandOutboundSink Outbound,
    ServerModding Modding,
    GameConfigStore Config,
    IChatEvidence Evidence);
