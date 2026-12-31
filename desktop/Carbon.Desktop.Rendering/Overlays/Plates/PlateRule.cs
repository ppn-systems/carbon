// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World.Views;

namespace Carbon.Desktop.Rendering.Overlays.Plates;

/// <summary>
/// The one table of who says what over their head (docs/art/combat-animation.md §3.9). Nothing else asks an actor's rank or
/// distance to choose what its plate shows; the night (ADR-068) and the arrival (ADR-134) are asked before it.
/// </summary>
internal static class PlateRule
{
    /// <summary>World units within which anyone has a plate.</summary>
    public const float ShownWithin = 380f;

    /// <summary>World units within which villagers, players and pets say more.</summary>
    public const float SaysMoreWithin = 160f;

    /// <summary>Gets whether <paramref name="actor"/> has lost health.</summary>
    public static bool IsHurt(in RemoteEntityView actor) => actor.MaxHealth > 0f && actor.CurrentHealth < actor.MaxHealth - 0.5f;

    /// <summary>Gets what the plate of <paramref name="subject"/> shows.</summary>
    public static PlateContent For(in PlateSubject subject)
    {
        if (!subject.IsTarget && subject.DistanceSq > ShownWithin * ShownWithin)
        {
            return default;
        }

        bool close = subject.IsTarget || subject.DistanceSq <= SaysMoreWithin * SaysMoreWithin;
        return subject.Kind switch
        {
            EntityKind.Monster => Monster(in subject),
            EntityKind.Player => new PlateContent(
                subject.IsHurt || subject.IsTarget ? PlateBar.Named : PlateBar.None, Name: true, TitleRow: close),
            EntityKind.Pet => new PlateContent(
                subject.IsHurt || subject.IsTarget ? PlateBar.Named : PlateBar.None, Name: close, Face: PlateFace.Caption),
            EntityKind.Npc => new PlateContent(Name: close, Goal: subject.IsGoal, Forge: close && subject.IsSmithInReach),
            EntityKind.Projectile or EntityKind.LootDrop or _ => default,
        };
    }

    /// <summary>
    /// Gets whether the hero's own title and name show: at rest they do, in a fight nothing stands over the hero.
    /// </summary>
    public static bool ShowsHero(bool inFight) => !inFight;

    /// <summary>Gets how many diamonds mark a rank.</summary>
    public static int Diamonds(MonsterRank rank) => rank switch
    {
        MonsterRank.Veteran => 1,
        MonsterRank.Elite or MonsterRank.Champion => 2,
        MonsterRank.Mythic or MonsterRank.Boss => 3,
        MonsterRank.Normal or _ => 0,
    };

    private static PlateContent Monster(in PlateSubject subject)
    {
        int diamonds = Diamonds(subject.Rank);
        if (subject.IsTarget)
        {
            PlateFace face = subject.Rank == MonsterRank.Boss ? PlateFace.Display : PlateFace.Ui;
            return new PlateContent(PlateBar.Target, Name: true, Level: true, Diamonds: diamonds, Face: face);
        }

        bool fighting = subject.IsHurt || subject.AttackedLately;
        return subject.Rank switch
        {
            MonsterRank.Normal => subject.AttackedLately ? new PlateContent(PlateBar.Named, Name: true)
                : subject.IsHurt ? new PlateContent(PlateBar.Small)
                : default,
            MonsterRank.Veteran => new PlateContent(fighting ? PlateBar.Named : PlateBar.None, Name: fighting, Diamonds: diamonds),
            MonsterRank.Elite or MonsterRank.Champion or MonsterRank.Mythic or MonsterRank.Boss or _ =>
                new PlateContent(fighting ? PlateBar.Named : PlateBar.None, Name: true, Diamonds: diamonds),
        };
    }
}
