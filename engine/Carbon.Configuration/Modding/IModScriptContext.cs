// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Configuration.Modding;

/// <summary>
/// Composite server execution port allowing sandboxed <see cref="ModScriptRuntime"/> actions to safely interact with
/// messaging, player rewards, and world controls without dynamic reflection (ADR-069).
/// </summary>
public interface IModScriptContext : IModScriptMessagingPort, IModScriptPlayerRewardPort, IModScriptWorldControlPort;
