# Sawian Constructor — character creation guide

[Русский](guide.md) | **English**

Sawian Constructor is a character constructor for Casualties: Unknown. It adds your own characters to the game. A
character is a **folder of files** (JSON and PNG): copy the example, change the stats, lines and pictures, and it's in
the game. No code needed.

## Contents

1. [Installation](#1-installation)
2. [Quick start](#2-quick-start)
3. [What a pack is made of](#3-what-a-pack-is-made-of)
4. [character.json — the main file](#4-characterjson--the-main-file)
5. [Languages and texts](#5-languages-and-texts)
6. [Lines](#6-lines)
7. [Look: body parts](#7-look-body-parts)
8. [Interface pictures](#8-interface-pictures)
9. [Stats](#9-stats)
10. [Body traits (traits)](#10-body-traits-traits)
11. [Item reactions (itemEffects)](#11-item-reactions-itemeffects)
12. [Errors and warnings](#12-errors-and-warnings)
13. [Mod settings](#13-mod-settings)
14. [Compatibility and limitations](#14-compatibility-and-limitations)
15. [Keys: items, liquids, stat effects and XP](#15-keys)

---

## 1. Installation

You need BepInEx 5 for Casualties: Unknown. The mod and packs go into `BepInEx/plugins`:

```
BepInEx/plugins/
  SawianConstructor/
    SawianConstructor.dll  ← the mod itself, one for all packs
    guide/                 ← this guide
    Munchkin/              ← example pack
    Albino/                ← example pack
  AnotherPack/             ← packs can also live separately, the mod finds them anywhere in plugins
```

A pack is recognized by its `character.json` file. The mod looks for it all over `BepInEx/plugins` (up to 3 levels
deep) and skips folders whose name starts with `_`.

## 2. Quick start

1. Copy the `Munchkin` folder and rename it, for example, to `Lyra`.
2. In `character.json` change `"id"` to your own (Latin letters, for example `"lyra"`). **The id must be unique**:
   two packs with the same id both turn into red cards.
3. In `ru.json` and `en.json` change `name`, `desc`, `quirks`.
4. Start the game — the character shows up in the selection grid.

Then go through the sections below: stats, lines, pictures, traits.

## 3. What a pack is made of

```
Lyra/
  character.json            ← id, base, stats, start items, traits, item reactions
  LocalizationLinks.json    ← which language file goes with which game language
  ru.json                   ← name, description, quirks, lines (Russian)
  en.json                   ← the same in English
  sprites/
    character/              ← body and eye sprites (PNGs named after the game's sprites)
    ui/                     ← menu portrait, loading screen, main menu art
```

Only `character.json` is required. Anything else can be missing — then the base character's version is used.

**String lists** in all pack files can be written in either `[ ]` or `{ }`:
`"items": { "chocolatebar", "chocolatemilk" }`. `//` comments are allowed, and so is a trailing comma.

## 4. character.json — the main file

```json
{
  "id": "lyra",
  "base": "Experiment",
  "alwaysUnlocked": true,

  "stats": {
    "STR": { "level": 9 },
    "RES": { "level": 8 },
    "INT": { "level": 7 }
  },

  "startItems": { "flashlight", "bandage" },
  "traits": { },
  "itemEffects": [ ],

  "overrides": {
    "Body": { "voicePitch": 1.15 }
  }
}
```

| Field | Meaning |
|---|---|
| `id` | Unique pack name in Latin letters. Runs are saved by it — **don't change it after releasing the pack**, or old saves won't recognize the character. |
| `base` | The base character: `Experiment` (Expi), `Milky` or `Dune`. From the base come the skeleton, model, voice, default lines and all built-in features (Milky has narcolepsy, night vision etc.; Dune has gills, chitin etc.). |
| `alwaysUnlocked` | `true` — available right away; `false` — like in the game: you have to beat the game as the base. |
| `unlock` | Your own unlock conditions: kill, craft, find, reach a layer… — [below](#unlocking-the-character-unlock). If it's set, `alwaysUnlocked` isn't needed. |
| `stats` | All the character's stats: the game's STR, RES, INT and your own. Level, growth speed, what to show and in which order — [section 9](#9-stats). For comparison: Expi 9/8/7, Milky 4/6/12, Dune 17/18/0. |
| `startItems` | Starting equipment — [below](#starting-equipment-startitems). |
| `traits` | Height, blood, traits — [section 10](#10-body-traits-traits). |
| `itemEffects` | Reactions to food and liquids — [section 11](#11-item-reactions-itemeffects). |
| `overrides` | Any fields of the body components after spawning: `{ "Body": { "field": value }, "Talker": { … } }`. For example `voicePitch` — voice pitch. An unknown field gives a warning in the log. |

### Unlocking the character (`unlock`)

The character stays locked until the player meets the conditions. While it's locked, hovering over the card shows the
list of conditions with progress. When everything is done, "New character unlocked" pops up right in the run, and the
character stays unlocked for good.

```json
"unlock": {
  "kill":  { "thornbackelder": 2, "guard": 1 },
  "craft": { "splint": 1 },
  "depth": 5
}
```

| Condition | Meaning |
|---|---|
| `kill` | Kill creatures: `{ "id": how many }`. `"any"` — any creatures. Deaths near the player count. |
| `craft` | Craft items: `{ "id": how many }`. `"any"` — anything. |
| `pickup` | Pick up items: `{ "id": how many }`. Each item instance counts once. |
| `depth` | Reach layer N. |
| `deaths` | Die N times (the game's total counter). |
| `win` | Beat the game: `true` — as anyone, or a list `{ "Experiment", "bebe" }` — as these characters (a base or a pack id). |
| `ending` | Get one of the endings: `{ "biopod", "escape", "merc" }`. |
| `achievement` | Get Steam achievements: `{ "PACIFIST" }`. Ones earned earlier count too. |
| `mode` | `"all"` (default) — everything is needed; `"any"` — one is enough. |

- Progress counts in runs as **any** character, except the tutorial.
- Wins as a base character, the depth record and the death count come from the game's saves, so the player's earlier
  achievements count right away. Kills, crafting and pickups are counted from the moment the mod is installed.
- Common creature ids: `cavetick`, `thornbackyoung`, `thornbackelder`, `shadecrawler`, `wallbiter`, `frigiant`,
  `snowstrider`, `scrapeater`, `guard`, `trader`.
- Don't know an id? Turn on `LogUnlockEvents` ([section 13](#13-mod-settings)) and do the thing in the game: a line like
  `[разблокировки] kill:cavetick = 1` will show up in the log.
- To check the conditions again from scratch — `ResetUnlocks`.

### Starting equipment (`startItems`)

What the character starts the run with. The items are given only **in a new run**, on the first layer, right after
the supplies from the run settings. Loading a save doesn't give anything again.

```json
"startItems": [
  "bikehelmet",
  { "id": "duffelbag", "contents": { "waterbottle", "chocolatebar" } },
  "flashlight",
  { "id": "bandage", "count": 2 },
  { "pool": "food", "count": 2 }
]
```

| Entry | Meaning |
|---|---|
| `"flashlight"` | one item by id |
| `{ "id": "bandage", "count": 2 }` | several of them, `count` from 1 to 50 |
| `{ "id": "duffelbag", "contents": { … } }` | a container with items inside. `contents` is written the same way as `startItems` itself |
| `{ "pool": "food", "count": 2 }` | random items from a game category: `food`, `water`, `drug`, `medical`, `tool`, `utility`, `container`… |

If you only need ids and amounts, there's a shorter form: `"startItems": { "bandage": 2, "flashlight": 1 }`.
A list without amounts — `"startItems": { "flashlight", "bandage" }`.

Where the items go:
- **Clothing and bags** are put on right away. If the slot is already taken, the previous item drops nearby.
- **Everything else** goes into free slots, then into worn bags. Whatever doesn't fit lies at the character's feet.
- So it's better to list bags **first**: then the following items fit into them.
- Magazines and ammo boxes (`smallmagazine`, `riflemagazine`, `boxof12gauge`) are given **full**, and guns come loaded: a full magazine and a round in the chamber.
- An item that doesn't exist in the game isn't given, and the character is highlighted yellow.

The ids of all items and categories are in [section 15](#15-keys).

## 5. Languages and texts

### LocalizationLinks.json

Which pack file to use for which game language. It's matched against both the file name of the game's translation
(`CasualtiesUnknown_Data/Lang`: `EN`, `ru-RU`, `Kazuali`…) and its title (`English`, `Русский`).

```json
{
  "ru.json": { "ru-RU", "RU", "ru", "Русский", "Kazuali" },
  "en.json": { "EN", "en", "English" },
  "default": "en.json"
}
```

`default` — used if the game language isn't in any list. Without `LocalizationLinks.json` the mod tries the file named
after the language (`EN.json`, `ru-RU.json`).

### ru.json / en.json

```json
{
  "name": "[SAW-33] \"Munchkin\"",
  "desc": "[FAMILY] \"Felidae\"\n[SUMMON_PHRASE] \"Munchkin ready!\"",
  "quirks": "[SHORT] - You're smaller than the others.\n[FRAGILE_BONES] - ...",

  "skills": {
    "MRES.name": "<color=#77bdf7>Mental res.</color>",
    "MRES.desc": "Strength of mind.",
    "MRES.short": "MRES",
    "RES.name": "Physical res.",
    "menuStats": "[STR] {STR}\n[RES] {RES} | {MRES}\n[INT] {INT}"   // optional
  },

  "lines": {
    "seeGravel": { "Okay, I'm here.", "So dark down here." },
    "eatGood":   { "Tasty!" },
    "chocolate": { "Chocolate... shouldn't have." }
  }
}
```

| Field | Meaning |
|---|---|
| `name` | Name in the selection menu. |
| `desc` | Description (family, phrase, forecast, notes). Line break — `\n`. |
| `quirks` | The quirks text in the selection menu. **Text only** — the actual traits are set in `character.json`. |
| `skills` | Stat names: `<id>.name`, `<id>.desc`, `<id>.short` (label on the panel). `STR/RES/INT.name` and `.desc` rename the game's stats for this character. `menuStats` — your own stats line in the selection menu, if the automatic one doesn't suit you: `{STR}` `{RES}` `{INT}` and `{id}` of your own stats are filled in. An unknown `{id}` is an error. |
| `lines` | Lines — [section 6](#6-lines). |

Colour in texts — with `<color=#77bdf7>…</color>` tags. Anything missing from the pack file is taken from the base.

## 6. Lines

Lines live in `lines` of the language file: key → list of variants (a random one is said).
**Whatever the pack doesn't have, the character says with the base's line**, so you don't have to fill in everything.

You can add **your own keys** (for example `"chocolate"`) and use them in `itemEffects → say`.
Keys are case-sensitive: `chocolate` and `Chocolate` are different. Add your own keys to every language file.

The game's keys that the player character says:

**Start and general**

| Key | When it's said |
|---|---|
| `seeGravel` | start of the game, first words after landing |
| `wakeup` | woke up |
| `confused` | came to / doesn't understand what's going on |
| `refuse` | refuses to do something |
| `encumbered` | over-encumbered, carrying too much |
| `watchlike` | likes the watch (put on a watch) |
| `drillend` | the drill finished |
| `loud` | stunned by a loud sound |

**Food and water**

| Key | When it's said |
|---|---|
| `eatGood` | ate well |
| `eatMediocre` | ate okay |
| `eatBad` | ate something awful |
| `refuseEat` | refused to eat this |
| `full` | full, can't eat more |
| `hungry` | a bit hungry |
| `starving` | very hungry |
| `thirsty` | thirsty |
| `dehydrated` | severely dehydrated |
| `emaciated` | emaciated, lost a lot of weight |
| `obese` | gained a lot of weight |

**Sleep and fatigue**

| Key | When it's said |
|---|---|
| `tired` | tired, wants to sleep |
| `verytired` | really wants to sleep |
| `exerted` | out of breath |
| `exhausted` | exhausted |

**Sickness and nausea**

| Key | When it's said |
|---|---|
| `sick` | nauseous / stomach ache |
| `verysick` | very nauseous |
| `vomit` | vomiting |
| `vomitblood` | vomiting blood |
| `braindamaged` | brain damage |

**Wounds and pain**

| Key | When it's said |
|---|---|
| `pain` | it hurts |
| `bigpain` | it hurts a lot |
| `hitgroundhard` | hit the ground hard |
| `fallscream` | scream while falling |
| `hitbycreature` | attacked by a creature |
| `steponglass` | stepped on glass |
| `bleeding` | bleeding |
| `bleedingheavy` | heavy bleeding |
| `cantBreathe` | can't breathe |
| `limbmuscle` | can't move a limb (<limb> — the limb's name) |
| `limbinfected` | a limb got inflamed (<limb>) |
| `limbskin` | a limb is torn up (<limb>) |
| `lastmoments` | last moments before death |
| `magicheal` | miraculously healed |

**Temperature and dirt**

| Key | When it's said |
|---|---|
| `cold` | cold |
| `freezing` | freezing |
| `warm` | a bit hot |
| `hot` | overheating |
| `wet` | soaked |
| `dirty` | dirty |

**Mood**

| Key | When it's said |
|---|---|
| `sad` | mood is so-so |
| `gloomy` | gloomy mood |
| `depressed` | depression |
| `miserable` | really bad, thoughts of death |
| `selfharm` | self-harm |
| `angeronitem` | anger at an item |
| `suicide` | suicide |
| `selfdestruct` | self-destruct (quitting to the menu during a run) |
| `murderregret` | regrets killing |

**Corpses**

| Key | When it's said |
|---|---|
| `seecorpse` | saw a corpse |
| `seecorpsedesensitized` | saw a corpse, already used to it |
| `seecorpsesuicidal` | saw a corpse while wanting to die |
| `breakcorpse` | broke a corpse apart |

**Drugs**

| Key | When it's said |
|---|---|
| `opiated` | on opiates |
| `opiatedsad` | opiates lifted a bad mood |
| `opiatewithdrawal` | withdrawal |

**Story: cargo and descent**

| Key | When it's said |
|---|---|
| `wwmr` | reached the depth where the goal is |
| `wwmrwrongway` | going the wrong way |
| `cargo1` | found the cargo |
| `cargo2` | the cargo is doing something |
| `cargoimpale` | the cargo impaled the character |
| `cargoimpale2` | after the impaling, 2nd line |
| `cargoimpale3` | after the impaling, 3rd line |
| `endpodexamine` | examines the pod at the end |
| `ascententer` | only up from here |

**Story: endless loop**

| Key | When it's said |
|---|---|
| `endlessloop0` | loop, 1st time |
| `endlessloop1` | loop, 2nd time |
| `endlessloop2` | loop, 3rd time |
| `endlessloop3` | loop, 4th time |
| `endlessloopdefault` | loop, after that |

**Story: the lab**

| Key | When it's said |
|---|---|
| `labenter` | entered the lab (thoughts in brackets) |
| `labresponse` | answer to the scientists (thoughts) |
| `labthink1` | the decisive moment, 1st thought |
| `labthink2` | could kill them |
| `labthink2chip` | could, but the chip is in the way |
| `labshoot` | starts shooting |
| `labcommentcalm` | lines in the lab, calm |
| `labcommentcombat` | lines in the lab, in combat |

The mod deliberately doesn't replace traders' lines (`trader…`, `…response`) — traders say them, not the player.

## 7. Look: body parts

Body sprites go into `sprites/character/`. **The file name = the name of the game sprite** it replaces:
`experimentHead.png` replaces Expi's head. Sprites used in scripts (eyes, injuries) are replaced too, not just the ones
on the body.

![Expi's body parts: assembled and spread out](expi_body_map.png)

![All of Expi's parts, enlarged](expi_parts_map.png)

Expi's body parts (base `Experiment`), size in pixels:

| File | Part | Size |
|---|---|---|
| `experimentHeadBack.png` | head — main layer (the eyes are drawn on it) | 26×12 |
| `experimentHead.png` | head with the eye socket | 26×12 |
| `experimentHeadBackMouth.png` | head, mouth open | 26×18 |
| `experimentHeadBackMouthMini.png` | head, mouth half-open | 26×18 |
| `experimentHeadDisfigured1/2/3.png` | head injuries, three degrees | 26×12 |
| `experimentHeadDisfigured1/2/3Healed.png` | the same injuries, healed | 26×12 |
| `experimentNosebleed.png` | nosebleed | 14×12 |
| `experimentUpTorso.png` | chest | 8×10 |
| `experimentDownTorso.png` | belly / pelvis | 8×10 |
| `experimentTail.png` | tail (drawing in the left half, the right half is transparent — it "grows" from behind the back) | 48×20 |
| `experimentUpArm.png` | upper arm | 4×12 |
| `experimentDownArm.png` | forearm | 4×14 |
| `experimentHandF.png` / `experimentHandB.png` | front / back hand | 6×4 / 5×4 |
| `experimentThigh.png` | thigh | 6×11 |
| `experimentCrus.png` | shin | 4×8 |
| `experimentFoot.png` | foot (rotated 30° in the game) | 6×11 |

**Eyes** are a separate layer on top of the head, each frame 26×12 (the eye sits on the same pixels as on the head):
`experimentEyeOpen`, `EyeHalfClosed`, `EyeHalfClosedBack`, `EyeClosed`, `EyeHappy`, `EyeSad`, `EyeSadBack`,
`EyeScared`, `EyeScaredBack`, `EyePanic`, `EyeLookBack`, `EyeLockedIn`, `EyeLockedInBack`, `EyeGone`, `EyeGoneHealed`
(all with the `experiment` prefix and the `.png` extension).

How Expi's skeleton works: the character stands sideways and faces **right**; the head doesn't turn; the tail is tilted
by 23.6°, the feet by 30°; arms and legs come in pairs (the front ones over the body, the back ones behind it) with the
same sprites, only the hands differ (`HandF` / `HandB`). Layer order: tail → belly → chest → head → eyes → foot → shin →
thigh → upper arm → forearm → hand.

**Rules:**
- Each part is attached to the skeleton **by the centre of the picture**. So a picture can be **wider or taller** than
  the game's — it extends both ways from the same centre (that's how Munchkin is made chubby: belly 12×11 instead of 8×10).
- To shift the drawing relative to the joint, add transparent rows/columns on one side:
  6 transparent rows on top lower the drawing by 3 px (that's how Munchkin's head is lowered — a shorter "neck").
  Shift the eyes, mouth and injuries the same way — they're drawn as separate layers on the same joint.
- It's better not to draw an outline along the edges of parts: parts overlap, and you'll get dark seams. Show volume
  with light and shadow.
- Parts missing from the pack stay as the base's.
- For the `Milky` or `Dune` base the sprite names and sizes are their own.

## 8. Interface pictures

They go into `sprites/ui/`. All optional — whatever is missing stays as the base's.

| File | Where it's seen | Game's size |
|---|---|---|
| `portrait.png` | the character on the card in the selection menu | Expi 109×162, Milky 92×151, Dune 97×170 |
| `portrait_outer.png` | the card's white outline (highlight of the selected one) | 2 px larger than the portrait. **No file — it's built from `portrait.png` automatically**, like in the game |
| `loading_pod.png` | loading screen: the character in the pod, first descent | 320×180 |
| `loading_layer.png` | loading screen: descent between layers (the game tints it with the depth colour) | 320×180 |
| `menu_idle.png` | art in the main menu (the last character played) | 1920×1080 |
| `menu_blink_half.png` / `menu_blink.png` | blink frames in the main menu | 1920×1080 |
| `menu_outline.png` / `menu_shine.png` | outline and shine of the main menu art | 1920×1080 |

**A portrait of a different size** — the card frame adjusts, the pixels stay the same size.

**The main menu art** in the game is a full-screen layer: the character is drawn where they sit by the campfire, the
rest is transparent. You can draw:
- **full screen 1920×1080** — the character lands exactly where drawn;
- **any other size** (just the character on a transparent background) — the mod puts them in place of the base
  character: matches the height and puts the feet in the same spot. The blink frames are placed the same way.

Without blink frames the character doesn't blink; without `menu_outline` the outline is built from `menu_idle`; without
`menu_shine` the base's shine is hidden. The pictures' background must be transparent.

## 9. Stats

All the character's stats are described in one `stats` block: the game's STR, RES, INT and your own. **The order in the
block is the order on the skills panel and in the selection menu.**

```json
"stats": {
  "STR":  { "level": 4, "gain": 0.75 },
  "RES":  { "level": 4, "gain": 0.75 },
  "MRES": {
    "level": 16,
    "gain": 1.5,
    "color": "#77bdf7",
    "autoDescription": false,
    "effects": { "painTolerance", "handShake" },
    "xpFrom":  { "pain": 1.0, "traderDeath": 1.0 }
  },
  "INT":  { "level": 4, "gain": 0.75 }
}
```

This is Munchkin: their "mental resilience" MRES takes pain and hand shake from RES, and the rest stays with RES.

### The game's stats: STR, RES, INT

| Field | Meaning |
|---|---|
| `level` | Starting level. Not set — same as the base. |
| `gain` | Levelling speed: 1 — normal, 0.5 — half as fast. Not set — same as the base. |
| `hidden` | `true` — don't show it on the panel or in the selection menu, no "skill increased" messages. |

- **STR and RES can be left out** — then they're hidden, with the base's level and growth.
- **INT is required.** Crafting and prostheses are always calculated from it, they can't be detached. If INT isn't set,
  the mod adds it hidden with the base's level and growth, and the character is highlighted yellow with the note
  "The INT stat is required".
- A hidden stat **keeps working** in the game. To make it affect nothing, give everything it does to your own stats
  (`replaces` or `effects`, see below). If a hidden STR or RES still affects something, the character is highlighted
  yellow and says what exactly.

### Your own stats

Any key other than STR, RES and INT is your own stat. The name: Latin letters, digits and `_`, starting with a letter.

| Field | Meaning |
|---|---|
| `level` | Starting level. 10 is neutral: effects are calculated from `level − 10`, like in the game. |
| `gain` | Levelling speed. |
| `color` | The stat's colour in the menu and on the panel. |
| `replaces` | `"STR"`, `"RES"` or `"INT"` — take **everything** from a game stat: all effects and all XP. |
| `effects` | Individual effects the stat takes over ([list](#stat-effects-effects)). |
| `xpFrom` | XP sources the stat **takes over** ([list](#xp-sources-xpfrom--xpalso)). The number is a multiplier. |
| `xpAlso` | XP sources the stat **shares** with others. |
| `hidden` | `true` — the stat works but isn't shown anywhere. |
| `autoDescription` | `true` (default) — "Affects: … / XP for: …" is added to the tooltip. |

The short form `"HLT": 5` is your own level 5 stat with no effects.

**Rules to avoid surprises:**
- an effect can belong to one stat only; two stats taking the same effect is an error;
- `xpFrom` of one source can also belong to one stat only; to share XP, put it into `xpAlso` for the second one;
- `replaces` only takes what hasn't been taken explicitly. This lets you split a stat: `replaces` on one, the needed
  `effects` and `xpFrom` on the other;
- two stats with `replaces` on the same game stat is an error.

A character with no game stats at all, whose RES is replaced by "Health" and STR by "Power":

```json
"stats": {
  "HLT": { "level": 5,  "color": "#ff85a1", "replaces": "RES" },
  "POW": { "level": 12, "color": "#ffb385", "replaces": "STR" },
  "INT": { "level": 10, "hidden": true }
}
```

Your stats' names go in the language files (`skills` → `HLT.name`, `HLT.desc`, [section 5](#5-languages-and-texts)).
No name — the stat is shown by its id, and the character is highlighted yellow.

The old format (`stats` with numbers only, `gainMultipliers`, `skills`, `skillPanelRows`) still works.

### Effects and XP sources

All the hooks for `effects`, `xpFrom` and `xpAlso`, as well as what can't be taken from the game's stats, are collected
in the tables of [section 15](#stat-effects-effects).

### Skills panel

If the character has their own stats or hidden game ones, the skills panel in the medical menu (top right) becomes a
scrolling list: 3 rows are visible, the rest — with the mouse wheel over the panel. Rows follow the order of the
`stats` block, the label is text in the stat's colour.

## 10. Body traits (traits)

```json
"traits": {
  "scale": 0.85,
  "blood": 1.5,
  "quirks": { "milky.marksman", "milky.nightVision", "milky.ironPsyche" },
  "heatResistance": 0.5,
  "coldResistance": 0.5,
  "neuralBoosterUsed": true,
  "braingrowHollow": true,
  "narcolepsy": false
}
```

| Field | What it does |
|---|---|
| `scale` | Height, 0.5–1.5. The skeleton and body get shorter/longer (through the game's skeleton growth), sprites keep their size, without blur. |
| `blood` | Blood volume, 0.25–4. Relative to the base's blood (Expi has 5 l, Milky 4 l). Blood loss, transfusion and recovery go proportionally slower/faster; litres in the medical menu are recalculated. |
| `quirks` | Other characters' features without changing the base: `milky.marksman` — firearm keys and the ammo counter; `milky.nightVision` — night vision; `milky.ironPsyche` — iron psyche (vomiting instead of self-harm, breakdown only at rock bottom, no hugging unless needed). |
| `heatResistance` | 0–1: how much slower the body heats up above 37°. |
| `coldResistance` | 0–1: how much slower the body cools down below 37°. |
| `neuralBoosterUsed` | The neural booster has already been taken: speed ×1.25, jump ×1.2 from the start; a second dose has severe consequences, like in the game. |
| `braingrowHollow` | Any sip of braingrow knocks you down at once and causes "Hollow". |
| `narcolepsy` | Milky's narcolepsy: a short sleep cycle and no penalty for sleeping on rough surfaces. `false` removes it from the `Milky` base, `true` gives it to any base. Not set — as the base. |

## 11. Item reactions (itemEffects)

They trigger **on top of** the item's normal action and only for the player playing this character.

```json
"itemEffects": [
  {
    "items": { "chocolatebar" },
    "effects": { "sicknessAmount": 40, "happiness": -8 },
    "over": 0,
    "chance": 0.5,
    "vomit": true, "ragdoll": false, "hollow": false,
    "say": { "chocolate" }
  }
]
```

| Field | What it does |
|---|---|
| `items` | Ids of the game's items or liquids ([items](#items), [liquids](#liquids)). |
| `effects` | Numeric body fields that get added (minus is allowed): `sicknessAmount` (nausea), `happiness` (mood), `hunger`, `thirst`, `temperature`, `energy`, `caffeinated`… For **items** — per use, for **liquids** — per litre drunk (a glass ≈ 0.25 l). |
| `over` | Seconds: 0 — at once, otherwise the effect builds up evenly over this time. |
| `chance` | Chance to trigger, 0–1 (default 1). |
| `vomit` / `ragdoll` / `hollow` | Vomit / knock down / "Hollow". |
| `say` | **Line keys** (a random one from the list): looked up first in `lines` of the pack's language file, then among the base's lines in the game's translation. If the key is nowhere, the character stays silent and there's a warning in the log. |

A liquid or any item with a "use" action works (food, `neuralbooster`, `bandage`…): they're marked "usable" in the
items table.

If the id is a liquid, the effect triggers on drinking (from a bottle, a can, a puddle); a bottle with that liquid
isn't counted separately — the effect won't trigger twice.

## 12. Errors and warnings

If something is wrong with a pack, it **doesn't silently disappear**.

**Red card — error.** The card turns red with the word "ERROR" and the text (the full text — on hover and on the right
when clicked), and you can't start a run. The three game characters are always available.

**Yellow highlight — warning.** You can play, but something probably doesn't work as intended. The text is at the
bottom of the card, on hover and at the end of the traits on the right. Warnings:
- INT isn't set (added hidden);
- a hidden STR or RES still affects something;
- your own stat has no name in the language file;
- there's no language file at all;
- `unlock` has no conditions, or `unlock.win` names a character that doesn't exist;
- `startItems` has an item that isn't in the game, or `contents` on an item that isn't a container.

What counts as an error:
- a broken `character.json` (with the line number);
- `base` isn't Experiment / Milky / Dune;
- the same `id` in two packs — **both** are blocked;
- `LocalizationLinks.json` names a file that doesn't exist; an error in `ru.json` / `en.json`;
- an unknown hook or stat field, two stats with the same id, one effect or `xpFrom` on two stats,
  two `replaces` on one game stat, an unknown `{id}` in `menuStats`, a row in `skillPanelRows` without such a skill;
- `traits.scale` outside 0.5–1.5, `traits.blood` outside 0.25–4, an unknown trait in `quirks`;
- an unknown body field in `itemEffects → effects`;
- an unknown condition in `unlock`, an ending other than biopod / escape / merc, an amount that isn't a whole number from 1;
- in `startItems`: an unknown field, neither `id` nor `pool`, no such category, `count` not from 1 to 50.

Details are always in `BepInEx/LogOutput.log` (lines with `SawianConstructor`). An unknown item id, line key or field in
`overrides` is only a warning in the log, the pack works.

## 13. Mod settings

Settings file: `BepInEx/config/customcharacters.casualtiesunknown.cfg`.

| Setting | Default | What it does |
|---|---|---|
| `NewSelectScreen` | `true` | The new selection screen (grid on the left, description on the right). `false` — the game's layout. |
| `LogMenuLayout` | `true` | Write the selection menu layout to the log (for debugging). |
| `LogUnlockEvents` | `false` | **For pack authors.** Write every event for `unlock` with its id to the log: kill, craft, pickup, ending, achievement. |
| `ResetUnlocks` | `false` | **For pack authors.** On startup, lock all pack characters again and reset the `unlock` counters. Turns itself off. |

## 14. Compatibility and limitations

- **Saves** are tied to the pack's `id`: a run as a pack loads with that same character.
- **Other character mods**: their slots stay in the menu, your packs go after them.
- **DressMyScav**: the base's skin may also apply to a pack with the same base — check it if you use it.
- **Clothing** on the character looks the same as on its base (clothing has its own sprites for each base).
- **INT**: your own skills can take trading, lockpicking, reading and recognition, but not crafting and medicine.
- **Height** (`scale`) changes the skeleton; a very small height (around 0.5) can get in the way in narrow spots and on
  ladders — test it.

## 15. Keys

A reference of the ids you write in pack files. Item names are as in the English version of the game.

- [Items](#items) — for `startItems`, `itemEffects`, `unlock` (`craft`, `pickup`)
- [Item categories](#item-categories) — for `startItems` → `pool`
- [Liquids](#liquids) — for `itemEffects`
- [Stat effects](#stat-effects-effects) — for `stats` → `effects`
- [XP sources](#xp-sources-xpfrom--xpalso) — for `stats` → `xpFrom` / `xpAlso`
- [What can't be taken over](#what-cant-be-taken-over)

### Items

Grouped by the game's categories. "Worn" means clothing or a bag, with its slot in brackets: two items can't be worn in the same slot. "Usable" means the item has a "use" action (food, drugs, devices); those work with `itemEffects`.

**food** — food (25)

| id | Name | Notes |
|---|---|---|
| `animalflesh` | Animal flesh | usable |
| `banana` | Banana | usable |
| `bread` | Bread | usable |
| `bucketofchicken` | Bucket of chicken | usable |
| `burger` | Burger | usable |
| `cake` | Cake | usable |
| `candybar` | Candy bar | usable |
| `cereal` | Cereal | usable |
| `chips` | Chips | usable |
| `chocolatebar` | Chocolate bar | usable |
| `cookies` | Box of cookies | usable |
| `dogfood` | Dog food | usable |
| `experimentflesh` | Yellow flesh | usable |
| `fleshchunk` | Big flesh chunk | usable |
| `foliagemeal` | Foliage meal | usable |
| `hardcandy` | Candy | usable |
| `ketchup` | Ketchup bottle | usable |
| `nondescriptcan` | Nondescript can | usable |
| `nutrientbar` | Nutrient bar | usable |
| `pancake` | Pancakes | usable |
| `paprikash` | Paprikash | usable |
| `pemmican` | Pemmican | usable |
| `pizzaslice` | Pizza slice | usable |
| `popcorn` | Popcorn | usable |
| `steak` | Steak | usable |

**water** — drinks and water containers (13)

| id | Name | Notes |
|---|---|---|
| `alcohol` | Bottle of alcohol | usable |
| `applejuice` | Apple juice carton | usable |
| `chocolatemilk` | Chocolate milk bottle | usable |
| `coffee` | Coffee cup | usable |
| `energydrink` | Energy drink can | usable |
| `icetea` | Iced tea bottle | usable |
| `lemonade` | Lemonade jar | usable |
| `milk` | Milk carton | usable |
| `sodabottle` | Soda bottle | usable |
| `sodacan` | Soda can | usable |
| `soup` | Soup bowl | usable |
| `waterbottle` | Water bottle | usable |
| `waterjug` | Water jug | usable |

**drug** — drugs: syringes, pills (22)

| id | Name | Notes |
|---|---|---|
| `amiodarone` | Amiodarone bottle | usable |
| `antibiotics` | Antibiotics bottle | usable |
| `antidepressants` | Antidepressant bottle | usable |
| `antirad` | Anti-rad bottle | usable |
| `antiserum` | Antiserum syringe |  |
| `bloodcoagulant` | Procoagulant syringe |  |
| `ceftriaxone` | Ceftriaxone syringe |  |
| `clottingmush` | Clotting mush |  |
| `combatpen` | Combat pen |  |
| `fentanyl` | Fentanyl syringe |  |
| `heroin` | Heroin syringe |  |
| `keratinbooster` | Keratin booster | usable |
| `mindwipe` | Mindwipe | usable |
| `morphine` | Morphine syringe |  |
| `naloxone` | Naloxone syringe |  |
| `naltrexone` | Naltrexone bottle | usable |
| `opium` | Opium syringe |  |
| `painkillers` | Painkiller bottle | usable |
| `sleepingpills` | Sleeping pills packet | usable |
| `sodiumnitroprusside` | Sodium nitroprusside bottle | usable |
| `streptokinase` | Streptokinase syringe |  |
| `vasopressin` | Vasopressin bottle | usable |

**medical** — medical: dressings, splints, blood, kits (28)

| id | Name | Notes |
|---|---|---|
| `adhesivebandage` | Adhesive bandages |  |
| `alginate` | Alginate dressing |  |
| `analgesicgauze` | Medical gauze |  |
| `autopump` | Auto-pump | worn (outertorso) |
| `bandage` | Dressing |  |
| `bleach` | Bleach bottle | usable |
| `bloodbag` | Blood bag | usable |
| `bloodbaghuman` | Red blood bag | usable |
| `boneweldingtool` | Bone welding tool |  |
| `braingrow` | Braingrow bottle | usable |
| `bruisekit` | Bruise kit |  |
| `chestdrain` | Chest drain |  |
| `disinfectant` | Antiseptic bottle |  |
| `icepack` | Ice pack |  |
| `lrd` | L.R.D. |  |
| `makeshiftlrd` | Makeshift L.R.D. |  |
| `medicalsuture` | Medical suture |  |
| `paincream` | Relief cream bottle |  |
| `plasticbandage` | Plastic dressing |  |
| `rag` | Old rag | usable |
| `ringersolution` | Small IV bag | usable |
| `rippeddressing` | Ripped dressing |  |
| `saline` | IV bag | usable |
| `splint` | Splint |  |
| `sterilizedbandage` | Sterilized dressing |  |
| `tourniquet` | Tourniquet |  |
| `tweezers` | Tweezers |  |
| `woundglue` | Wound glue |  |

**tool** — tools: digging, cutting, repairing (22)

| id | Name | Notes |
|---|---|---|
| `claws` | Claw pack | usable |
| `crudecleaver` | Crude cleaver | usable |
| `heavydrill` | Heavy drill | usable |
| `machete` | Machete | usable |
| `makeshiftwrench` | Makeshift wrench | usable |
| `minilaserdrill` | Mini laser drill | usable |
| `pickaxe` | Pickaxe | usable |
| `pitchfork` | Metal pitchfork | usable |
| `plasmacutter` | Plasma cutter | usable |
| `primitivediggingtool` | Metal digging tool | usable |
| `rake` | Rake | usable |
| `shovel` | Metal shovel | usable |
| `sickle` | Metal sickle | usable |
| `sledgehammer` | Sledgehammer | usable |
| `trowel` | Trowel | usable |
| `wooddiggingtool` | Wooden digging tool | usable |
| `woodpickaxe` | Wooden pickaxe | usable |
| `woodpitchfork` | Wooden pitchfork | usable |
| `woodshovel` | Wooden shovel | usable |
| `woodsickle` | Wooden sickle | usable |
| `woodtrowel` | Wooden trowel | usable |
| `wrench` | Wrench | usable |

**utility** — gear: lights, weapons, clothing, devices, batteries (57)

| id | Name | Notes |
|---|---|---|
| `aed` | Automated external defibrillator |  |
| `armwarmers` | Arm warmers | worn (arms) |
| `autozoomgoggles` | Auto-zoom goggles | worn (eyes) |
| `balaclava` | Balaclava | worn (balaclava) |
| `bellyarmor` | Belly armor | worn (torsofront) |
| `bikehelmet` | Bicycle helmet | worn (hat) |
| `blindfold` | Blindfold | worn (blindfold) |
| `blueprint` | Blueprint | usable |
| `carapace` | Carapace | worn (outertorso) |
| `climbingclaws` | Climbing claws | worn (hands) |
| `climbingrope` | Climbing rope | usable |
| `dustmask` | Dust mask | worn (mouth) |
| `dynamite` | Dynamite | usable |
| `earmuffs` | Earmuffs | worn (hat) |
| `emergencylight` | Emergency light | usable |
| `filterstraw` | Filter straw |  |
| `flashlight` | Flashlight | usable |
| `geigercounter` | Geiger counter | usable |
| `grapplinghook` | Grappling hook | usable |
| `handcrank` | Hand crank charger | usable |
| `headlamp` | Headlamp | worn (hat) |
| `holidayhat` | Holiday hat | worn (hat) |
| `hoodie` | Hoodie | worn (outertorso) |
| `jetpack` | Jetpack | worn (back) |
| `kneepads` | Kneepads | worn (knees) |
| `lantern` | Lantern |  |
| `largebattery` | Large battery |  |
| `latexgloves` | Latex gloves | worn (hands) |
| `lightbulb` | Lightbulb |  |
| `lighter` | Lighter |  |
| `limbwraps` | Limb wraps | worn (wraps) |
| `liquidcentrifuge` | Liquid centrifuge | usable |
| `liquidpouch` | Liquid pouch | worn (torsofront) |
| `lockpickingkit` | Lock-picking kit |  |
| `manualdefibrillator` | Manual defibrillator |  |
| `mediumbattery` | Medium battery |  |
| `minifleshrebuilder` | Mini flesh rebuilder |  |
| `mp3player` | MP3 player | usable |
| `peo` | P.E.O. limb |  |
| `pistol` | Pistol | usable |
| `plushie` | Plushie | usable |
| `rangefinder` | Rangefinder | usable |
| `rifle` | Rifle | usable |
| `safetyglasses` | Safety glasses | worn (eyes) |
| `scaffoldingpack` | Scaffolding pack | usable |
| `scarf` | Scarf | worn (neck) |
| `scubadivinggear` | Advanced scuba diving gear | worn (back) |
| `shotgun` | Pump-action shotgun | usable |
| `sleepingbag` | Sleeping bag | usable |
| `smallbattery` | Small battery |  |
| `sneakers` | Sneakers | worn (feet) |
| `spacedrain` | Space-drain | usable |
| `steelprosthesis` | Steel prosthesis |  |
| `terrainscanner` | Terrain scanner | usable |
| `torch` | Torch |  |
| `tornshirt` | Torn shirt | worn (torso) |
| `watch` | Electronic watch | usable |

**container** — bags and containers (17)

| id | Name | Notes |
|---|---|---|
| `bandolier` | Bandolier | worn (bandolier) |
| `belt` | Belt | worn (belt) |
| `bigpack` | Backpack | worn (back) |
| `box` | Cardboard box |  |
| `brokenbag` | Ripped bag |  |
| `duffelbag` | Duffel bag | worn (back) |
| `fannypack` | Fanny pack | worn (torsofront) |
| `gravbag` | Grav-Bag |  |
| `legpouch` | Leg pouch | worn (thigh) |
| `materialpouch` | Material pouch | worn (thighback) |
| `medkit` | Med-kit |  |
| `plasticbag` | Plastic bag |  |
| `pouch` | Pouch |  |
| `purse` | Purse |  |
| `smallpack` | Small backpack | worn (back) |
| `toolbox` | Toolbox |  |
| `trashbag` | Trash bag |  |

**custom** — never in random loot: crafted items, plants, creature parts, materials (104)

| id | Name | Notes |
|---|---|---|
| `12gauge` | 12-Gauge buckshot |  |
| `556round` | 5.56 round |  |
| `9mmround` | 9mm round |  |
| `antisepticmush` | Antiseptic mush |  |
| `aquapple` | Aquapple | usable |
| `autoinjector` | Auto-injector |  |
| `blobflesh` | Blobflesh | usable |
| `bloodcrystalshard` | Blood crystal shard |  |
| `bloodsac` | Blood sac | usable |
| `bowlofcereal` | Bowl of cereal | usable |
| `boxof12gauge` | Box of 12-Gauge | usable |
| `browncap` | Browncap | usable |
| `bucketofnochicken` | Bucket of no chicken |  |
| `bulbskin` | Popskin | usable |
| `bunchunk` | Bunchunk | usable |
| `bundleofwires` | Bundle of wires |  |
| `cactusflesh` | Cactus flesh | usable |
| `campfire` | Campfire |  |
| `canteen` | Canteen | usable |
| `canvas` | Canvas |  |
| `carcass` | Stiff carcass |  |
| `carcasssplint` | Carcass splint |  |
| `casing` | Casing |  |
| `charcoal` | Charcoal |  |
| `cryogeniccore` | Cryogenic core |  |
| `digestioncrystalshard` | Digestion crystal shard |  |
| `drillrepairkit` | Drill repair kit |  |
| `droppings` | Droppings | usable |
| `dryfoliage` | Dried foliage | usable |
| `emissivecrystalshard` | Emissive crystal shard |  |
| `epda` | E-PDA | usable |
| `exposedcore` | Exposed core | usable |
| `firestarter` | Firestarter |  |
| `flammablepowder` | Flammable powder |  |
| `flexiglass` | Flexiglass |  |
| `flimsyknife` | Flimsy knife | usable |
| `foliage` | Foliage | usable |
| `foliagebag` | Foliage bag |  |
| `frigiantfruit` | Frigiant fruit | usable |
| `funguschunk` | Fungus chunk | usable |
| `geofruit` | Geofruit | usable |
| `glowplantfruit` | Glowplant fruit |  |
| `heatfernsponge` | Heatfern sponge | usable |
| `helluce` | Helluce | usable |
| `ilmenitechunk` | Ilmenite chunk |  |
| `internalorgans` | Internal organs | usable |
| `largecarcass` | Large carcass |  |
| `lcdscreen` | LCD screen |  |
| `magazinebase` | Magazine base |  |
| `makeshiftdiggingtool` | Makeshift digging tool | usable |
| `makeshiftheadlamp` | Makeshift headlamp | worn (hat) |
| `makeshifthelmet` | Makeshift helmet | worn (hat) |
| `makeshiftrifle` | Makeshift rifle | usable |
| `minibarrel` | Mini-barrel | usable |
| `musharm` | Wrapvine |  |
| `mushpear` | Numberry | usable |
| `mushtail` | Naptail | usable |
| `nails` | Nails |  |
| `neuralbooster` | Neural booster | usable |
| `nopopcorn` | No popcorn |  |
| `oxygencrystalshard` | Oxygen crystal shard |  |
| `peglimb` | Peg limb |  |
| `plasticchunk` | Chunk of plastic |  |
| `popfruit` | Popfruit | usable |
| `present` | Present | usable |
| `processedcopper` | Processed copper |  |
| `rawcopper` | Raw copper |  |
| `reliefcrystalshard` | Relief crystal shard |  |
| `riflemagazine` | Rifle magazine | usable |
| `riothelmet` | Riot helmet | worn (hat) |
| `rope` | Rope |  |
| `roselight` | Rose light |  |
| `rosepod` | Rose pod | usable |
| `ryebulb` | Rye bulb |  |
| `ryeflour` | Rye flour |  |
| `scrapcube` | Scrap cube |  |
| `scrappanel` | Scrap panel |  |
| `scraptube` | Scrap tube |  |
| `slingbag` | Sling bag | worn (back) |
| `smallmagazine` | Small magazine | usable |
| `soothingcrystalshard` | Soothing crystal shard |  |
| `spicevineleaf` | Spiceleaf | usable |
| `spraybottle` | Spray bottle |  |
| `stick` | Stick |  |
| `stonefruitclosed` | Stuck stone fruit | usable |
| `stonefruitopen` | Stone fruit | usable |
| `striderpelt` | Strider pelt | worn (outertorso) |
| `string` | String |  |
| `syringe` | Syringe |  |
| `tacticalboots` | Tactical boots | worn (feet) |
| `tacticalgloves` | Tactical gloves | worn (hands) |
| `titaniummachete` | Titanium machete | usable |
| `titaniummultitool` | Titanium multitool | usable |
| `titaniumpickaxe` | Titanium pickaxe | usable |
| `titaniumrod` | Titanium rod |  |
| `titaniumsheet` | Titanium sheet |  |
| `titaniumslab` | Titanium slab |  |
| `traumarig` | Trauma rig | worn (torsofront) |
| `turbulentcrystalshard` | Turbulent crystal shard |  |
| `venomgland` | Venom gland | usable |
| `woodcube` | Wood cube |  |
| `woodpanel` | Wood panel |  |
| `woodsandals` | Wood sandals | worn (feet) |
| `woodscraps` | Wood scraps |  |

**trash** — junk (2)

| id | Name | Notes |
|---|---|---|
| `circuitboard` | Circuit board |  |
| `scrapmetal` | Scrap metal | usable |

**unobtainable** — normally unobtainable: chips and special items (10)

| id | Name | Notes |
|---|---|---|
| `aichip` | MINI-AI chip |  |
| `capacitorchip` | Micro-SINGLEBTR 1CHRG capacitor |  |
| `craftingbottle` | Temporary bottle | usable |
| `kineticchip` | Kinetic Transmitter chip |  |
| `mercscarf` | M.E.R.C. scarf | worn (neck) |
| `nanotechscanner` | Nano-tech scanner | usable |
| `redfoliage` | Red foliage | usable |
| `regenerationchip` | REL-Hyper-Regeneration Booster chip |  |
| `rejuvenationchip` | 0.0.7-Emergency Rejuvenation chip |  |
| `swapchip` | 0.2.9-Mind-Swap chip |  |

### Item categories

For `{ "pool": "…" }` in `startItems`: a random item of that category is given, the same way the game rolls loot.

| Category | What's inside | Items |
|---|---|---|
| `food` | food | 25 |
| `water` | drinks and water containers | 13 |
| `drug` | drugs: syringes, pills | 22 |
| `medical` | medical: dressings, splints, blood, kits | 28 |
| `tool` | tools: digging, cutting, repairing | 22 |
| `utility` | gear: lights, weapons, clothing, devices, batteries | 57 |
| `container` | bags and containers | 17 |
| `custom` | never in random loot: crafted items, plants, creature parts, materials | 104 |
| `trash` | junk | 2 |
| `unobtainable` | normally unobtainable: chips and special items | 10 |

### Liquids

For `itemEffects`: the effect triggers when this liquid is drunk — from a bottle, a can, a puddle. `effects` values are per litre drunk (a glass ≈ 0.25 l).

| id | Name |
|---|---|
| `alcohol` | Alcohol |
| `alienblood` | Alien blood |
| `amiodarone` | Amiodarone |
| `antibiotics` | Antibiotics |
| `antidepressants` | Antidepressants |
| `antirad` | Anti-rad |
| `antiserum` | Antiserum |
| `antivenom` | Antivenom |
| `applejuice` | Apple juice |
| `biochem` | Bio-chem fluid |
| `bleach` | Bleach |
| `blood` | Blood |
| `braingrow` | Braingrow |
| `carbonatedwater` | Carbonated water |
| `ceftriaxone` | Ceftriaxone |
| `cereal` | Cereal mix |
| `chloroform` | Chloroform |
| `chocolatemilk` | Chocolate milk |
| `coffee` | Coffee |
| `dirtywater` | Dirty water |
| `disinfectant` | Antiseptic |
| `energydrink` | Energy drink |
| `epinephrine` | Epinephrine |
| `fat` | Fat |
| `fentanyl` | Fentanyl |
| `groundwater` | Groundwater |
| `heroin` | Heroin |
| `highgradestimulant` | Medical-grade stimulant |
| `hotsauce` | Hot sauce |
| `icecream` | Ice cream |
| `icetea` | Iced tea |
| `keratinbooster` | Keratin-booster |
| `ketchup` | Ketchup |
| `lemonade` | Lemonade |
| `localanesthetic` | Local anesthetic |
| `lowgradestimulant` | Off-brand stimulant |
| `lrdserum` | L.R.D. Serum |
| `lumalgae` | Lumalgae |
| `mercury` | Mercury |
| `midgradestimulant` | Hard stimulant |
| `milk` | Milk |
| `mindwipe` | Mindwipe |
| `mold` | Mold |
| `morphine` | Morphine |
| `naloxone` | Naloxone |
| `naltrexone` | Naltrexone |
| `oil` | Oil |
| `oliveoil` | Olive oil |
| `opium` | Opium |
| `orangejuice` | Orange juice |
| `oxyline` | Oxyline |
| `painkillers` | Painkillers |
| `powderedmilk` | Powdered milk |
| `procoagulant` | Procoagulant |
| `producejuice` | Produce juice |
| `radwater` | Clean water (actually radioactive) |
| `redblood` | Red blood |
| `redsludge` | Red sludge |
| `refinedjuice` | Refined juice |
| `reliefcream` | Relief cream |
| `ringersolution` | Ringer's solution |
| `saline` | Saline |
| `sap` | Tree sap |
| `sleepingpills` | Sleeping pills |
| `soap` | Soap |
| `soda` | Soda |
| `sodiumnitroprusside` | Sodium nitroprusside |
| `soup` | Soup |
| `sportsdrink` | Sports drink |
| `streptokinase` | Streptokinase |
| `urine` | Lemonade (actually urine) |
| `vasopressin` | Vasopressin |
| `water` | Clean water |
| `woundglue` | Wound glue |
| `yogurt` | Yogurt |

### Stat effects (`effects`)

What stats affect. Your own stat takes an effect via `effects`, or all of them via `replaces` ([section 9](#9-stats)).

| Hook | Normally | What it does |
|---|---|---|
| `attackDamage` | STR | melee damage (+3.34% per level from 10) |
| `throwStrength` | STR | throw strength (+10% per level) |
| `carryCapacitySTR` | STR | carrying capacity, STR part (the lower of STR and RES counts) |
| `minigameHandStrength` | STR | hand strength in minigames |
| `pushupSpeed` | STR | push-up speed |
| `painTolerance` | RES | pain tolerance (−2.5% pain per level) |
| `staminaRegen` | RES | stamina regeneration (+2% per level) |
| `carryCapacityRES` | RES | carrying capacity, RES part |
| `handShake` | RES | hand shake in minigames (−6% per level above 10) |
| `squatSpeed` | RES | squat speed |
| `traderReputation` | INT | starting reputation with traders (+4 per level from 10). It affects prices, asking them to move, hugs |
| `defibEstimate` | INT | manual defibrillation accuracy (−5 spread per level) |
| `lockpicking` | INT | lockpicking level in the minigame |
| `lockpickingRequirement` | INT | whether you can pick locks at all (needs 10+) |
| `reading` | INT | being able to read (needs 5+) |
| `itemRecognition` | INT | recognizing items |

### XP sources (`xpFrom` / `xpAlso`)

What stats gain experience for. `xpFrom` takes a source over, `xpAlso` shares it. The number in `xpFrom` / `xpAlso` is an XP multiplier.

| Hook | Normally | For |
|---|---|---|
| `pushups` | STR | push-ups |
| `plankSTR` | STR | plank (STR part) |
| `attack` | STR | hitting enemies |
| `overEncumberedSTR` | STR | moving while over-encumbered (STR part) |
| `squats` | RES | squats |
| `plankRES` | RES | plank (RES part) |
| `landing` | RES | hard landing from a height |
| `jump` | RES | jumping |
| `wallJump` | RES | wall jumping |
| `pain` | RES | being in pain while conscious |
| `overEncumberedRES` | RES | moving while over-encumbered (RES part) |
| `creatureKill` | RES | killing creatures |
| `traderDeath` | RES | seeing a trader die |
| `haggle` | INT | successful haggling (+2.5) |
| `traderBuy` | INT | buying from a trader (+1) |
| `readPda` | INT | reading a PDA for the first time (+35) |
| `firstCraft` | INT | crafting a recipe for the first time (+10) |
| `depth` | INT | descending to a new layer (+80) |

### What can't be taken over

These always stay with the game's stats, whatever the settings:

| Stat | What |
|---|---|
| INT | crafting: which recipes are visible, their difficulty and the quality of the result |
| INT | medicine: the chance of doing harm when fitting a prosthesis and similar actions |
| INT | XP for blueprints (+25), nanotech (+200) and the tutorial at the start |
| STR, RES, INT | the achievement for 16 in all three stats |
| STR, RES, INT | XP from the developer console |
