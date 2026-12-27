// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Reflection;
using Carbon.Contracts.Entities.Attacks.S2C;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Contracts.Entities.Skills.S2C;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.Session;

namespace Carbon.Desktop.Tests.RecordedRun;

/// <summary>Who takes each packet of the recorded run: the one place of it that knows the session's classes.</summary>
internal sealed class RunFeatures(MultiplayerSession session)
{
    public void Take(EntitySpawn packet) => session.Feature<RemoteEntitySession>().OnEntitySpawn(packet);

    public void Take(EntityDespawn packet) => session.Feature<RemoteEntitySession>().OnEntityDespawn(packet);

    public void Take(EntityEquipmentChanged packet) => session.Feature<RemoteEntitySession>().OnEntityEquipmentChanged(packet);

    public void Take(EntityDeltaBatch packet) => session.Feature<RemoteEntitySession>().OnEntityDeltaBatch(packet);

    public void Take(SkillCastBroadcast packet) => session.Feature<OtherActsSession>().OnSkillCastBroadcast(packet);

    public void Take(PlayerActed packet) => session.Feature<OtherActsSession>().OnPlayerActed(packet);

    public void Take(EntityAttackPhase packet) => session.Feature<OtherActsSession>().OnEntityAttackPhase(packet);

    public void Take(CombatHit packet) => session.Feature<CombatHitSession>().OnCombatHit(packet);

    public void LoseTheConnection() =>
        _ = typeof(MultiplayerSession).GetMethod("OnConnectionLost", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(session, null);
}
