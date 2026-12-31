# Colorless Core
Core of the Colorless Odyssey game, providing essential functionality and utilities developing mods (and used in development).

You need to install [MyInspector](https://github.com/Tryliom/MyInspector) with it to work properly.
To publish a mod on the Steam Workshop (Publish button of the ModData), the package installs
[Steamworks.NET](https://github.com/rlabrecque/Steamworks.NET) in the mod project (git must be installed, or use
Tools > Colorless Odyssey > Install Steamworks.NET to retry) and writes the `steam_appid.txt` of the game (2898850) at the
root of the project. Keep Steam running with an account owning the game.

## Localization
- "Create the missing localization entries" on the ModData creates the tables of the mod (en, fr, de) and the keys of its weapons,
  relics, enemies and stats.
- Fill them in Tools > Colorless Core > Localization Table Editor. The keys are the id of the weapon without the namespace of the
  mod, which is added by the export: `THE_ORB_NAME`, `THE_ORB_DESC`, `THE_ORB_DESC_MIN` (short description, optional) and
  `WEAPON_THE_ORB` for the glossary (optional).
- The inspector of a weapon shows its description. A variable only known by the game stays as written, ex: `<MaxDamage>`.
- A text missing in the language of the player is displayed in English.

## Logic of the mod (ModdedGameController)
A ScriptableObject can manage what does not belong to a prefab: menus opened with a key, own systems, saved data, settings.
Derive a class from `ModdedGameController` **in the namespace of the mod**, create an asset of it, and put it in the Controller
field of the ModData.

```csharp
namespace MyMod
{
    [Serializable]
    public class MySave
    {
        public int Kills;
    }

    [CreateAssetMenu(menuName = "MyMod/Controller")]
    public class MyController : ModdedGameController
    {
        [SerializeField] private GameObject _ballPrefab;

        private MySave _save;
        private ModMenu _menu;

        protected override void OnLoad()
        {
            PoolingManager.Register<Ball>(_ballPrefab);
        }

        protected override void OnEnterGame()
        {
            _save = LoadData<MySave>();
        }

        protected override void OnUpdate()
        {
            if (IsInGame && IsConfigKeyDown("menu"))
            {
                // Destroyed with the scene
                if (!_menu)
                {
                    _menu = CreateMenu("My menu");
                    _menu.Opened += RefreshMenu;
                }

                _menu.Toggle();
            }
        }

        private void RefreshMenu()
        {
            // Empties the window before filling it again. Clear() also removes its frame, nothing can be added after it
            _menu.Window.Build();
            _menu.Window.AddSection("Kills").AddLabel(_save.Kills.ToString());
        }

        protected override List<ModConfigSection> GetConfigSections()
        {
            return new List<ModConfigSection>
            {
                new ("Controls", ModConfigEntry.CreateKey("menu", "Open the menu", KeyCode.F7))
            };
        }
    }
}
```

- **Saved data**: `SaveData` / `LoadData` keep a [Serializable] class in the save of the player, under the id of the mod (its
  namespace). Only in game (`IsInGame`): no save is loaded in the main menu.
- **Settings**: filled in the inspector of the controller or returned by `GetConfigSections`, read with `GetConfigToggle`,
  `GetConfigNumber`, `GetConfigChoice`, `GetConfigKey`. The player changes them in the Mods menu, or in a menu created with
  `CreateConfigMenu`. They are shared by all the saves.
- **Events**: subscribe in `OnSubscribe`, called for each new instance of `GameEvents`, and unsubscribe in `OnUnsubscribe`.
- The fields of the asset are restored after Awake and OnEnable: use `OnLoad`. To reference a script of the mod put on a
  prefab, reference its GameObject and use GetComponent on the instance.

## Pooling
`PoolingManager.Register<Ball>(prefab)` creates the pool `my_mod:ball`, for a component of the root of the prefab implementing
`IPoolable`. Then `RunData.PoolingManager.Create<Ball>(position)` and `RunData.PoolingManager.Return(ball)`.

## Enemy scenarios
The Enemy Scenarios of the ModData add groups of enemies, of the game or of the mod, to the fight rooms of the fortresses of a color. Their weight
is compared to the ones of the game. A scenario needs at least one enemy with a positive weight, an invalid one is ignored
with an error in the logs.

## Relics
- Create a variant of the base prefab `Relic` and add the `Relic` component to it when the relic only gives stats. Otherwise, add
  your own class deriving from `Relic` (see `OrbShardRelic`): override `OnStart`, `OnRemove`, `OnPickUp`, `OnLevelUpdate` or
  `GetExtraDescriptionForLevel`. A field with `[SaveData]` is saved with the run.
- Choose its id (declared in `ModdedRelicId`), fill its levels, and add it to the Relics of the ModData.
- Its texts are in the Relics table: `ORB_SHARD_NAME`, `ORB_SHARD_LEVEL_0` (used by the next levels too, unless `ORB_SHARD_LEVEL_1` exists) and `ORB_SHARD_LEVEL_0_MIN` (short
  description, optional), and `RELIC_ORB_SHARD` in the Glossary table (optional). `<_killsNeeded>` writes the value of a field of the script,
  `<PoisonDamagePercentage>` the one of a stat of the level.
- The relics are saved by id: do not rename it once the mod is published.
- `RelicIds` lists the relics of the game: `RunData.RelicData.GetRelic(RelicIds.HolyMantle)`,
  `RunData.InventoryManager.GetRelicLevel(RelicIds.HolyMantle)`.

## Enemies
- Create a variant of the base prefab `Enemy`, choose its id (declared in `ModdedEnemyId`) and add it to the Enemies of the ModData.
  Its movements and its attacks are patterns, chosen in the inspector.
- The base prefab has no sprite nor material of the game: the references left empty are filled by the game when the mod is loaded.
- Add a script deriving from `EnemyBehaviour` for what the patterns cannot do. The enemies are reused: reset its values in
  `OnStart`, and unsubscribe from the events in `OnRelease`.
- Its texts are in the Glossary table: `ENTITY_ORB_SENTINEL_NAME` and `ENTITY_ORB_SENTINEL_DESC`.
- An enemy only appears in the rooms through an Enemy Scenario.
- A projectile of an enemy needs `[ProjectileFlags(ProjectileFlags.Enemy)]` on its id.
- The attacks of the enemies are red with a white outline, whatever their color: draw their sprites this way so the players recognize them.
  On the projectile, choose the material type `Enemy` and check `Do Not Apply Color`. An area has its own sprites for the enemies (Appearance For Enemy, Enemy Idle Animation...).
- `Spawn Ray Pattern`: choose the control type `Instant`, or `Grow` with a Grow Speed (without it the ray has no length).
  The sprites of the body of a ray have their pivot on the left.

## Stats and tags
- Add a stat to the Stats of the ModData (id declared in `ModdedStatId`, icon, color). Its name is in the Stats table and its
  description in the Explanations table, with the same key: `RESONANCE`.
- Give it with the levels of a relic, read it with `Owner.FinalStats.GetStatValue(ModdedStatId.Resonance)`.
- In a description, `{MY_MOD:RESONANCE}` displays its icon and its name, `<MY_MOD:RESONANCE>%` its value.
  Right click on the stat in the levels of a relic to copy them.
- Search Icons, in the inspector of a relic and of the LocalizationData, finds the names of the stats and icons, the ones of the
  mod included. Tools > Colorless Core > Stat Texts lists them all, ex: `{FIRE_DAMAGE}`.
- The tooltip of a tag in the inspector shows the tags and stats it includes.
- This data comes with the package: after updating it, use "Sync Mod Stubs" in Tools > Colorless Core > Mod Tools.

## Testing a mod
- Export the ModData with "Export to TestMod".
- In the game, open Mods > Test: a game starts with a save dedicated to modding, the mod loaded alone and its weapons
  unlocked in the synthesizer. The admin menu (Ctrl) and the synthesizer (F2) are available, the achievements are disabled.
- After a new export, reload the mod from the Modding tab of the admin menu. Going back to the main menu ends the test.
