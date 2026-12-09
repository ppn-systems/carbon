// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Configuration.Modding.Scripting.Ports;

/// <summary>
/// Composite server execution port allowing sandboxed <see cref="ScriptRuntime"/> actions to safely interact with
/// messaging, player rewards, and world controls without dynamic reflection (ADR-069).
/// </summary>
public interface IScriptContext : IScriptMessagingPort, IScriptRewardPort, IScriptWorldControlPort;
