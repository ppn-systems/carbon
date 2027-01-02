# The one that follows

One creature under the mines, the gloam stalker, follows a player who is alone and far from the way up. Decided by [ADR-231](../adr/ADR-231-the-one-that-follows.md). Its numbers are the `underworld.stalker` block of `resources/config/spawning.json`; who it is as a monster is in `monsters.json`.

## Who it follows

The land under the mines only. A player alone, far from every shaft and fighting nothing, for the configured time. Never more than one for a player, whatever they do to their connection, and after it is gone there is a long pause. It is born out of sight on open, unlit ground.

## What it does

It keeps just outside the light the player carries, and never steps into the light of a building, a fire or lava. It gives up when the player comes near a way up, gets company, dies or leaves, or when it loses them behind walls. After following for a while it either goes away or makes the carried light sink (the `sinking_light` status). Only then may it leap, and the leap always shows its sign first. A step aside, a blow at it or a standing light in that time foils it.

Struck, it fights like any creature, and flees when little of it is left.

![One hunt in four moments: following beyond the light, the light sinking, the sign, the leap](../screenshots/479-the-one-that-follows/gloam_stalker_hunt.png)

## What it looks like

Almost as dark as the ground: thin limbs, a bent back with spikes, a long smooth skull without a face. Until it is struck, beyond the hero's light the body is only a shade over the ground and the two narrow eyes are what is seen; they close slowly now and then and open a little elsewhere. Standing, it does not breathe; only its head jerks. Before the leap it stands up to about twice the hero's height, arms to its knees, tilts its head and holds still, and its mouth opens only as it leaps. Killed, it folds, lies flat and sinks into the ground, its eyes going out last. Once struck it is seen whole.

![The gloam stalker in the four regions, unstruck and struck, beside a hero](../screenshots/479-the-one-that-follows/gloam_stalker.png)

Its poses: walk, stand, rise, leap, struck, flee and death.

![The poses of the gloam stalker](../screenshots/479-the-one-that-follows/gloam_stalker_poses.png)

## Code

`server/Carbon.Application/World/Monsters/Stalking/` decides who and when; `AiState.Stalk` walks it; `CarriedLight` is the one rule for the carried light on both sides; `NightEyes` draws it in the dark.
