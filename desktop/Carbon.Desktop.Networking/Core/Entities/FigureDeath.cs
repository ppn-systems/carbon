// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Networking.Core.Entities;

/// <summary>
/// Whether a figure was killed, and when: a snapshot that is still on its way from before the death does not give the
/// health back, and a newer one that shows health ends the death.
/// </summary>
internal sealed class FigureDeath
{
    private double _diedAt;

    /// <summary>Gets whether a lethal hit has arrived and nothing newer has shown the figure alive.</summary>
    public bool IsKilled { get; private set; }

    /// <summary>Takes a lethal hit, which carries no tick of its own.</summary>
    /// <param name="serverTime">The newest server time known when the hit arrived.</param>
    public void At(double serverTime)
    {
        this.IsKilled = true;
        _diedAt = serverTime;
    }

    /// <summary>Gets whether the health a snapshot shows counts, and ends the death if it shows the figure alive since.</summary>
    public bool Hears(float health, double snapshotTime)
    {
        if (!this.IsKilled)
        {
            return true;
        }

        if (snapshotTime <= _diedAt || health <= 0f)
        {
            return false;
        }

        this.IsKilled = false;
        return true;
    }
}
