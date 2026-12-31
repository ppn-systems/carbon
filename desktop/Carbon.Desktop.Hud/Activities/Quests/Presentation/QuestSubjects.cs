// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Progression.Quests;

namespace Carbon.Desktop.Hud.Activities.Quests.Presentation;

/// <summary>
/// The subject of the letter that is read, found once and kept while it is read. The catalogs arrive with the config, so a
/// subject found before them is looked for again.
/// </summary>
internal sealed class QuestSubjects
{
    private (string Quest, int Items, int Monsters) _key;
    private QuestSubject _subject;

    public QuestSubject Of(IWorldCombatView combat, IWorldInventoryView inventory, QuestDefinition quest)
    {
        (string, int, int) key = (quest.Id, inventory.Items.Rules.ItemCatalog.Count, combat.Monsters.Current.Count);
        if (_key != key)
        {
            _key = key;
            _subject = QuestSubject.Find(combat, inventory, QuestPicture.Of(quest));
        }

        return _subject;
    }
}
