// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Reflection;
using Carbon.App.Networking.Replication;
using Carbon.App.Networking.Session;
using Carbon.Contracts.Entities.Attacks.S2C;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Contracts.Entities.Skills.S2C;

namespace Carbon.Desktop.Tests.RecordedRun;

/// <summary>Who takes each packet of the recorded run: the one place of it that knows the session's classes.</summary>
internal sealed class RunFeatures(MultiplayerSession session)
{
    public void Take(EntityEnteredViewEvent packet) => session.Feature<RemoteEntitySession>().OnEntityEnteredViewEvent(packet);

    public void Take(EntityLeftViewEvent packet) => session.Feature<RemoteEntitySession>().OnEntityLeftViewEvent(packet);

    public void Take(EntityEquipmentChangedEvent packet) => session.Feature<RemoteEntitySession>().OnEntityEquipmentChangedEvent(packet);

    public void Take(EntityDeltaBatchEvent packet) => session.Feature<RemoteEntitySession>().OnEntityDeltaBatchEvent(packet);

    public void Take(SkillCastEvent packet) => session.Feature<OtherActsSession>().OnSkillCastEvent(packet);

    public void Take(PlayerActedEvent packet) => session.Feature<OtherActsSession>().OnPlayerActedEvent(packet);

    public void Take(EntityAttackPhaseEvent packet) => session.Feature<OtherActsSession>().OnEntityAttackPhaseEvent(packet);

    public void Take(CombatHitEvent packet) => session.Feature<CombatHitSession>().OnCombatHitEvent(packet);

    public void LoseTheConnection() =>
        _ = typeof(MultiplayerSession).GetMethod("OnConnectionLost", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(session, null);
}
