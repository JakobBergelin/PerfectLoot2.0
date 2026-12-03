# PerfectLoot project rules

## Plan before changing anything

Before creating, editing, moving or deleting any file, show a short plan: what will change, which files are affected, and any open questions. Wait for approval before making the changes.

- Reading files and investigating is fine without asking.
- For trivial one-line fixes, state what you will do and do it.
- Don't test trivial changes in play mode. If you think a change needs a play-mode test, say so in the plan and ask first.

## Items

Any item rarity can be the best choice to equip. For some builds, these should be more interesting than Legendaries or Uniques.

- Normal: the player wants or needs the highest base affix for this slot.
- Magic: one of the rolls is interesting for the build.
- Rare: the player wants this specific item but doesn't want to maximize a single affix.

Balancing:

- Standard items in a slot are sidegrades, never strict upgrades. Each has positive outliers that fit its theme.
- Legendary and Unique items never share outliers with a standard item of the same slot. Their outliers could be tied to their legendary power's theme. Their generic rollable ranges are narrower or lower, because the power carries them.
- Legendary and Unique items may have affixes that help their own power, but never as outliers: those affixes roll only in narrow, low ranges. A standard item is what enables a legendary power best. If a character picks a second item to complement a power, a standard item with the right outlier should be a better pick than another Legendary or Unique. For example, an item whose power casts Area skills can roll a little Area of Effect, but the standard item with an Area of Effect outlier gives much more.
- Legendary and Unique generic rolls come from the normal rolls that standard items in the same slot have, at those normal ranges.
- Uniques may push affixes that help their power higher than Legendaries can, but never above the best standard item in the same slot.
- Legendaries roll 2 of their rollable affixes. Uniques roll every one, so a Unique's list is the item.
- Uniques have 1-3 signature affixes, 0-3 helpers (affixes that help their power, by the rules above) and any number of other rolls. Vary the shape: one Unique can have many weak rolls, another none and a striking signature.
- A signature is a base affix that no other item has at that strength or sign, in its slot or anywhere: an extreme value (Salaz Locket's poison resistance) or a drawback the right build turns into an upside (Band of Echoes' negative cooldown reduction). It must never make another item pointless, so it is never a bigger copy of a standard item's outlier in the same slot, and a helper is never a signature.
- An affix is never both always-on (base affix or slot stat) and rollable.
- Player and enemy stats are placeholders, so don't balance items against them.

## Programming

- Use Unity ECS/DOTS as much as possible for gameplay code.
- Keep systems simple and easy to read at a glance, and don't add too many exceptions.

## Art

Read [Docs/ArtStyleGuide.md](Docs/ArtStyleGuide.md) before creating any art in the project (models, sprites, textures, materials, shaders, VFX, UI art or AI image prompts).

## Multiplayer

The end goal is a multiplayer game: online co-op, and local couch co-op on one shared camera (no split-screen). Make systems work for multiple players.
