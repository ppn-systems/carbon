// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Pets;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Activities;

namespace Carbon.Desktop.Networking.Core.Companions;

/// <summary>
/// Says when a pet is glad (prompt 340 D10): the player's own when it has been fed or has risen a level, and any pet when
/// a fight it took part in is over and it stands. Once in <see cref="RestSeconds"/> at most, and a step ends it.
/// </summary>
internal sealed class PetGladness
{
    /// <summary>Seconds between two times a pet is glad, at least.</summary>
    internal const float RestSeconds = 20f;

    /// <summary>Seconds without a swing after which a fight is over: a little more than lies between two bites.</summary>
    internal const float FightOverSeconds = PetSettling.ShakeAfterSwingSeconds;

    /// <summary>Seconds after a fight is over within which the gladness can still come.</summary>
    internal const float AfterFightSeconds = 3f;

    /// <summary>Seconds a fed or risen pet's gladness waits for its body to stand.</summary>
    internal const float WaitSeconds = 5f;

    private uint _serial;
    private float _owed;
    private float _sinceOwn = float.PositiveInfinity;
    private ulong _own;

    /// <summary>Takes what the server last told of the player's pet, once a frame.</summary>
    public void Hear(float seconds, PetView pets)
    {
        _owed -= seconds;
        _sinceOwn += seconds;
        _own = pets.ActiveNetworkId;
        if (pets.Serial == _serial)
        {
            return;
        }

        _serial = pets.Serial;
        if (pets.Result is PetResult.Fed or PetResult.LevelUp)
        {
            _owed = WaitSeconds;
        }
    }

    /// <summary>Advances one pet's gladness by a frame.</summary>
    /// <param name="seconds">Frame time.</param>
    /// <param name="id">Its network id.</param>
    /// <param name="repose">How it has been standing.</param>
    /// <param name="swings">Whether it attacks.</param>
    /// <param name="stands">Whether it stands dry, neither walking, attacking nor shaking.</param>
    public void Advance(float seconds, ulong id, PetRepose repose, bool swings, bool stands)
    {
        repose.SinceGlad += seconds;
        repose.Fought |= swings;
        if (repose.GladSeconds >= 0f)
        {
            repose.GladSeconds += seconds;
            if (!stands || repose.GladSeconds >= PetPosture.GladSeconds)
            {
                repose.GladSeconds = -1f;
            }

            return;
        }

        bool own = id == _own && id != 0UL;
        bool fought = repose.Fought && repose.SinceSwing >= FightOverSeconds;
        if (fought && repose.SinceSwing > FightOverSeconds + AfterFightSeconds)
        {
            repose.Fought = false;
            fought = false;
        }

        if (!stands || !(fought || (own && _owed > 0f)))
        {
            return;
        }

        repose.Fought &= !fought;
        if (own)
        {
            _owed = 0f;
        }

        if (repose.SinceGlad < RestSeconds || (own && _sinceOwn < RestSeconds))
        {
            return;
        }

        repose.GladSeconds = 0f;
        repose.SinceGlad = 0f;
        repose.StillSeconds = 0f;
        if (own)
        {
            _sinceOwn = 0f;
        }
    }
}
