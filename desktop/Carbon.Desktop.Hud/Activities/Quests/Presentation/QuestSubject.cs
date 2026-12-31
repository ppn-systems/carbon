// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Items.Definitions;
using Carbon.Maps.Props;
using Carbon.Progression.Actors;

namespace Carbon.Desktop.Hud.Activities.Quests.Presentation;

/// <summary>
/// A quest's picture as the ids the art is asked for, by the world's synced catalogs; 0 while the catalog that names it
/// has not arrived.
/// </summary>
internal readonly record struct QuestSubject(QuestPictureKind Kind, uint Id)
{
    public static QuestSubject Find(IWorldReadModel world, QuestPicture picture)
    {
        ArgumentNullException.ThrowIfNull(world);
        return new QuestSubject(picture.Kind, picture.Kind switch
        {
            QuestPictureKind.Item => world.Items.Rules.ItemCatalog.TryGetByCode(picture.Code, out ItemCatalogEntry? item) ? item.Id : 0U,
            QuestPictureKind.Monster => world.Monsters.Current.TryGetIndex(picture.Code, out ushort index) ? world.Monsters.Current.GetDefinition(index).ArchetypeId : 0U,
            QuestPictureKind.Npc => NpcCatalog.Embedded.TryGetByCode(picture.Code, out NpcArchetypeSpec npc) ? npc.ArchetypeId : 0U,
            QuestPictureKind.Structure => Enum.TryParse(picture.Code, out StructureKind structure) ? (uint)structure : 0U,
            QuestPictureKind.Prop or _ => Enum.TryParse(picture.Code, out MapPropKind prop) ? (uint)prop : 0U,
        });
    }
}
