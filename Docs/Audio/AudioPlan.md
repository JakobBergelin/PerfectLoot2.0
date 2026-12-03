# Audio plan

## First version (built 2026-12-02)

Scripts are in `Assets/Scripts/Audio/`. Assets are in `Assets/Audio/`.

| Piece | What it does |
|---|---|
| `AudioManager` | Plays every sound. It sits on the GameServices prefab, so it lives all session. |
| `SoundDefinition` | One sound: its clips (one is picked at random, never the same twice in a row), channel, volume and pitch variation, range, loop, voice limits and priority. |
| `SoundLibrary` (`Assets/Audio/SoundLibrary.asset`) | Maps each `SoundId` to a definition, each visual effect (`VfxType`) to a definition, and each scene to a music track. Also holds the crossfade time. |
| `SoundId` | The sounds the code plays by name. Add new ones at the end of the enum. |
| `AudioOptions` | The five volume sliders and the background mute, saved in PlayerPrefs. |

### How it plays

- **Voices.** 48 pooled audio sources shared by all sounds. Each definition caps:
  - how many copies play at once (`MaxInstances`);
  - how soon it can start again (`MinInterval`).
  When every voice is busy, a new sound takes the voice of the lowest-priority, oldest sound. If nothing is lower, the new sound is skipped.
- **Range.** A spatial sound further than its `MaxDistance` from the listener isn't played at all.
- **Listener.** The game's only AudioListener belongs to AudioManager. Each frame it moves to where the camera looks at the ground, turned like the camera. On the shared couch co-op camera, sounds are heard around the players, not from high above them. The camera no longer has its own listener.
- **Time scale.** Effect and ambience sounds follow `Time.timeScale` in pitch. Menu sounds and music don't.
- **Music.** Two sources crossfade (1.5 s) when a scene with its own track loads. A scene without a track keeps the one playing, and the same track carries on across scene loads.
- **Background mute.** On by default: silent while the game window isn't focused.

### Where sounds come from

- **Visual effects** (`VfxManager`):
  - A one-shot effect (`Burst`) plays its sound once where it happens.
  - An effect that follows something (`Spawn`) starts its sound when it starts, follows it, and stops on `Release`. The sound loops if its definition has Loop on.
  - Effects already reach every machine in multiplayer, so their sounds do too.
- **Menus** (`UiNav`):
  - Hover and click on buttons and on elements made clickable with `UiNav.Clickable`.
  - A controller moving focus plays hover; A plays click.
- **Panels** (`PlayerMenus.OpenChanged`, both players): open and close.
- **Loot** (`GroundLootVfx`): a drop sound by rarity when an item lands. Loot already on the ground when a scene loads stays quiet.

### Options

The Options window has an Audio tab:
- Master, Music, Effects, Interface and Ambience, as bars to click or drag, with –/+ in 10 % steps for a controller.
- Mute in background.

"Reset all" resets the tab that is shown.

### Editor tools

- **Play and Stop** buttons on a SoundDefinition's inspector.
- **`Tools/Audio/Create missing sound definitions`** makes a definition in `Assets/Audio/Sounds/` for each `SoundId` that has none and adds it to the library. Run it after adding a `SoundId`.
- **Import settings** for new clips in `Assets/Audio/`:
  - `Music/` streams from disk (Vorbis 70 %).
  - Everything else is Vorbis 60 % and decompressed when loaded.
  - These are set only on a clip's first import, so changes made by hand stay.

### Adding a sound

1. Put the clip(s) in `Assets/Audio/Clips/` (music in `Assets/Audio/Music/`).
2. Pick the target:
   - **Named sound:** open its definition in `Assets/Audio/Sounds/` and drag the clips into Clips.
   - **Effect sound:** create a definition (Create → Audio → Sound Definition), add the clips, and add a row under the library's Effect Sounds.
   - **Music:** add a row under the library's Music with the scene's name and the clip.
3. Press Play on the definition to hear it, then try it in game.

## Sounds to find

None exist yet. The ✱ marks a good first batch: sounds the game already triggers, so each one is heard as soon as it's dropped in.

### Menus (`Assets/Audio/Sounds/Ui*`)

Chosen 2026-12-03 from Kenney's Interface Sounds and RPG Audio (CC0, see `Docs/Credits.md`). The clips are in `Assets/Audio/Clips/Menu/`. The other options are still in the packs, in case a sound needs changing.

| Sound | Clip |
|---|---|
| UiHover (volume 0.3) | click_001 |
| UiClick | click_002 |
| UiOpen | bookOpen |
| UiClose | bookOpen |
| UiBack | select_001 (not played yet) |
| UiError | error_006 (not played yet) |

| Sound | Notes |
|---|---|
| ✱ UiHover | Very short, soft tick. It plays a lot, so keep it quiet and dry. |
| ✱ UiClick | Short click or tap. |
| ✱ UiOpen | A panel opening: a soft whoosh, paper or leather. |
| ✱ UiClose | Its mirror: shorter or lower. |
| UiBack | Back or cancel. Not hooked up yet. |
| UiError | Can't do that. Not hooked up yet (see the todo). |

### Loot drops (`Assets/Audio/Sounds/Loot*`)

The sound rises with rarity, so players can hear what dropped without looking.

| Sound | Notes |
|---|---|
| ✱ LootNormal | Dull thud or clink on stone. |
| ✱ LootMagic | Clink with a little shimmer. |
| ✱ LootRare | Brighter chime. |
| ✱ LootLegendary | Big, unmistakable: a deep impact plus a rising chime. |
| ✱ LootUnique | Like Legendary, with its own colour, for example choir or bells. |

### Music (one track per scene)

| Scene | Mood |
|---|---|
| ✱ MainMenu | Theme: calm, inviting, loops cleanly. |
| ✱ Hub | Town, safe, relaxed. It plays for a long time, so avoid a short loop. |
| ✱ BrightwaterHollow | First dungeon: watery caves, curious more than scary. |
| HauntedCathedral | Darker: choir, organ, slow. |

Test scenes don't need music.

### Effect sounds

Each row is one definition, which can hold several clips for variety. They're grouped by how often players hear them.

**Heard constantly (most important):**
- ✱ UnitHit: a hit landing. 3–5 variants; it plays most of all.
- ✱ UnitDeath, UndeadDeath: an enemy dying (flesh / bones).
- ✱ StrikeSlash, StrikeThrust, StrikeShock, SwipeArc: melee swings.
- ✱ Arrow, ProjectileStreak: shots leaving the bow or weapon.
- ✱ CritPop: a crit (a sharp accent on top of the hit).
- ✱ DodgeFlash, BlockFlash, ShieldHit: dodged, blocked, shield struck.
- ✱ LootPickup: picking up an item or gold (coins).
- ✱ HealOrb / HealBurst, SoulOrb / SoulPop: picking up orbs.
- FootstepDust: footsteps (later by surface, see the todo).

**Skills:**
- Fire: FireballOrb (loop), FireballImpact, Flame (loop), FlameEmbers, MeteorWarning, MeteorRock, MeteorImpact, BurningGround (loop), ImmolationAura (loop).
- Cold: FrozenOrb (loop), FrozenOrbEnd, IceShard, IceShardImpact, ColdNova, IceBlock.
- Lightning: LightningHit, LightningArc, TeslaField (loop), BallLightningBody (loop).
- Poison: PoisonDart, PlagueArrow, PoisonMark, PoisonPuddle (loop).
- Wind and sound: Tornado (loop), TornadoEnd, GaleWardBand, SonicBallBody (loop).
- Physical and warrior: WhirlwindArc, DashTrail, DashBurst, UpheavalWarning, UpheavalSlam, UpheavalQuake, PhantomSlash, PhantomAfterimage, HookHead, HookChain, RiposteFlash, DeflectSpark, ShieldWallArc, StanceAura, EmpoweredAura, BloodBurst, CursedHammer, EarthWall, EarthWallBreak.
- Bow: BarrageBolt, BarrageImpact, BarrageAura, ArrowVolley, ArrowRainFall, SlingshotSpark, QuarryMark.
- Holy and support: Consecration (loop), DarkHealOrb, DarkHealBurst, ShieldDisc, BulwarkShimmer, InvulnerableBubble, LifelineBeam (loop), StasisShell, StasisRelease, PurifyWave.
- Trickery and summons: MirrorShimmer, MirrorPop, VanishPuff, AppearPuff, SummonCircle, CompanionSpawn, ElementalHydra, TimezoneField (loop), UndertowRipple, CastFlash.

**Status effects** (loops while the status lasts): StatusBurn, StatusPoison, StatusChill, StatusBleed, StatusCharged.

**Deaths by style:** DeathEmbers, DeathAshPuff, DeathIceBurst.

**World:** PortalSwirl (loop), PlayerSpawn, LootBeam. LootBeam is a loop per item on the ground, so leave it silent or make it very quiet.

## Todo for later versions

1. **Mixer** with snapshots: muffled sound behind open menus, a low-pass at low health, and music ducking under big moments.
2. **Music:**
   - boss music;
   - intro then loop;
   - shuffled playlists without repeats;
   - combat layers that fade in during fights;
   - short stingers (level up, legendary drop, dungeon cleared).
3. **Ambience:** a loop per area that crossfades between areas, plus random one-off sounds (drips, wind, distant creatures).
4. **Networked sound message** for host-only events that have no visual effect, so clients hear them too.
5. **Error sounds** where actions fail: can't afford, on cooldown, requirements not met, inventory full (UiError).
6. **Death sounds** layered by element and material (see the death styles).
7. **Footsteps** by surface, and creature sounds per enemy type (idle, attack, hurt, death).
8. **Couch co-op menu sounds** that differ per player (now everyone hears every player's menu sounds).
9. **A sound section in the TestArena test panel:** play any SoundId or effect sound, and show voice counts.
10. **Accessibility:** a mono option, and visual cues for important sounds (off-screen attacks, boss wind-ups).
11. **`Docs/Audio/Credits.md`:** licence and source for every clip (CC0 libraries, AI-generated, own recordings).
12. **Loudness target**, for example −16 LUFS for music and peaks under −1 dB, so clips from different sources sit together.
13. **Performance:** voice counts and memory in big fights, and the Steam build size with music included.
