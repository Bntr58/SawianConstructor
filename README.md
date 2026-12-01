![Sawian Constructor](docs/images/InfoStart.png)

**English** | [Русский](README.ru.md)

A custom character mod for Casualties: Unknown. Beginner-friendly, and making a unique character of your own is easy.

Requires [BepInEx 5](https://github.com/BepInEx/BepInEx).

## What it can do
![Easy to edit](docs/images/ETEeng.png)
A new character is built on top of one of the three original characters and takes its skeleton, model and built-in
quirks. Everything else is yours to change:

- Custom skills for whatever you need, each with its own growth. As many skills as you like;
- Lines in any language, including unofficial translations of the game;
- Body sprites and every eye expression, the menu portrait, the loading screen picture and the main menu art;
- Height, blood volume, resistance to heat or cold, and quirks borrowed from other characters
  (Milky's night vision, for example);
- Custom unlock conditions: kill an enemy, craft an item, reach a layer, get an ending;
- Starting equipment: specific items, filled bags or random items from a game category;
- Reactions to food and drinks: chocolate makes you sick, juice cheers you up, and so on.

The selection menu was reworked to fit any number of characters: a scrollable grid on the left, details on the
right. If a pack has a mistake in it, it doesn't silently vanish. It shows up as a red card that tells you what's wrong.

## Installing
![Custom skills](docs/images/CSeng.png)
1. Install the version of the game you want.
2. Download [BepInEx 5](https://github.com/BepInEx/BepInEx) and unpack it into the game folder (next to CasualtiesUnknown.exe).
3. Start the game, wait for the main menu, then quit.
4. Unpack SawianConstructor.zip into CasualtiesUnknown\BepInEx\plugins.
5. Start the game and open character select. If you see Munchkin and Albino, it worked. Congrats!

```
BepInEx/plugins/SawianConstructor/
  SawianConstructor.dll
  guide/         guide and body part diagrams
  Munchkin/      example character
  Albino/        another example
```

## Making your own character
![Like a real one](docs/images/LAROeng.png)
The quickest way:

1. Copy the `Munchkin` or `Albino` folder and give it your own name, like `Lyra`.
2. Open `character.json` and change `"id"` to your own, like `"lyra"`. It has to be unique, since that's how the game recognizes the character in saves.
3. Put the name, description and quirks into `en.json` (and `ru.json` if you want Russian too).
4. Start the game.

The smallest possible `character.json`:

```json
{
  "id": "lyra",
  "base": "Experiment",
  "stats": { "STR": 9, "RES": 8, "INT": 7 }
}
```

Everything else is covered in the [full guide](docs/guide/guide.en.md) ([Russian version](docs/guide/guide.md)): every
field, all the line keys, body parts with their sizes, and reference tables of every item, liquid, stat effect and XP
source.

## Warning

Changing stats for a character that already has saves can break its skills. Changing or editing a character in the
middle of a run is at your own **risk**.
