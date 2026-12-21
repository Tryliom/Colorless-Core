# Colorless Core
Core of the Colorless Odyssey game, providing essential functionality and utilities developing mods (and used in development).

You need to install [MyInspector](https://github.com/Tryliom/MyInspector) with it to work properly.
To publish a mod on the Steam Workshop (Publish button of the ModData), the package installs
[Steamworks.NET](https://github.com/rlabrecque/Steamworks.NET) in the mod project (git must be installed, or use
Tools > Colorless Odyssey > Install Steamworks.NET to retry) and writes the `steam_appid.txt` of the game (2898850) at the
root of the project. Keep Steam running with an account owning the game.

## Localization
- "Create the missing localization entries" on the ModData creates the tables of the mod (en, fr, de) and the keys of its weapons.
- Fill them in Tools > Colorless Core > Localization Table Editor. The keys are the id of the weapon without the namespace of the
  mod, which is added by the export: `THE_ORB_NAME`, `THE_ORB_DESC`, `THE_ORB_DESC_MIN` (short description, optional) and
  `WEAPON_THE_ORB` for the glossary (optional).
- The inspector of a weapon shows its description. A variable only known by the game stays as written, ex: `<MaxDamage>`.
- A text missing in the language of the player is displayed in English.

## Testing a mod
- Export the ModData with "Export to TestMod".
- In the game, open Mods > Test: a game starts with a save dedicated to modding, the mod loaded alone and its weapons
  unlocked in the synthesizer. The admin menu (Ctrl) and the synthesizer (F2) are available, the achievements are disabled.
- After a new export, reload the mod from the Modding tab of the admin menu. Going back to the main menu ends the test.
