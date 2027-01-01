using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace ColorlessOdyssey
{
    /// <summary>
    /// String identifier of a relic. Declared with a local id, the registry turns it into
    /// "namespace_in_snake_case:local_id" at startup, so mods can't collide with the base game.
    /// A default (empty) id is equal to <see cref="RelicIds.None"/>.
    /// </summary>
    [Serializable]
    public struct RelicId : IEquatable<RelicId>
    {
        [SerializeField] private string _value;

        public string Value => string.IsNullOrEmpty(_value) ? RelicIds.None._value : _value;

        public RelicId(string value)
        {
            _value = value;
        }

        /// <summary>
        /// Id of the relic using <paramref name="key"/> as the start of its localization keys and in the saves:
        /// "HOLY_MANTLE" becomes "colorless_odyssey:holy_mantle", "MY_MOD:BALL" becomes "my_mod:ball".
        /// </summary>
        public static RelicId FromLocalizeKey(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return RelicIds.None;
            }

            var id = key.ToLowerInvariant();

            return new RelicId(id.IndexOf(ProjectileIdRegistry.Separator) >= 0 ? id : ProjectileIdRegistry.BaseGameGroup + ProjectileIdRegistry.Separator + id);
        }

        public bool IsNone => this == RelicIds.None;

        public bool Equals(RelicId other) => Value == other.Value;
        public override bool Equals(object obj) => obj is RelicId other && Equals(other);
        public override int GetHashCode() => Value.GetHashCode();
        public override string ToString() => Value;

        public static bool operator ==(RelicId a, RelicId b) => a.Value == b.Value;
        public static bool operator !=(RelicId a, RelicId b) => a.Value != b.Value;
    }

    public static class RelicIdExtensions
    {
        /// <summary>
        /// "colorless_odyssey:holy_mantle" becomes "Holy Mantle", "my_mod:ball" becomes "My Mod - Ball".
        /// </summary>
        public static string ToDisplayName(this RelicId id) => ProjectileIdRegistry.ToDisplayName(id.Value);

        /// <summary>
        /// "colorless_odyssey:holy_mantle" becomes "HOLY_MANTLE" (start of the localization keys of the relic),
        /// "my_mod:ball" becomes "MY_MOD:BALL" (see <see cref="ModLocalization"/>).
        /// </summary>
        /// <param name="id">Id of the relic</param>
        /// <param name="prefix">Start of the key, placed after the namespace of a mod: "MY_MOD:RELIC_BALL"</param>
        public static string ToLocalizeKey(this RelicId id, string prefix = "")
        {
            var value = id.Value;
            var localIndex = value.IndexOf(ProjectileIdRegistry.Separator) + 1;
            var key = prefix + value.Substring(localIndex).ToUpperInvariant();

            return localIndex == 0 || ProjectileIdRegistry.IsBaseGameId(value) ? key : value.Substring(0, localIndex).ToUpperInvariant() + key;
        }
    }

    /// <summary>
    /// Base game Relic ids. Fields are not constants, so use == instead of switch/case.
    /// Fields must stay non-readonly: the registry rewrites them with their namespaced id.
    /// </summary>
    public static class RelicIds
    {
        public static RelicId None = new("none");
        public static RelicId ThirteenthMonth = new("13th_month");
        public static RelicId AccumulatedRage = new("accumulated_rage");
        public static RelicId Aerodynamics = new("aerodynamics");
        public static RelicId AngelProtection = new("angel_protection");
        public static RelicId AoeMaster = new("aoe_master");
        public static RelicId Backlog = new("backlog");
        public static RelicId Bloodlust = new("bloodlust");
        public static RelicId Bloodstone = new("bloodstone");
        public static RelicId BossHunter = new("boss_hunter");
        public static RelicId Bounty = new("bounty");
        public static RelicId BruteHunting = new("brute_hunting");
        public static RelicId BubbleShoot = new("bubble_shoot");
        public static RelicId ChargedAbility = new("charged_ability");
        public static RelicId ChargedDash = new("charged_dash");
        public static RelicId ChargedProjectile = new("charged_projectile");
        public static RelicId ChildOfTheStars = new("child_of_the_stars");
        public static RelicId CollectibleHunter = new("collectible_hunter");
        public static RelicId Combo = new("combo");
        public static RelicId Compression = new("compression");
        public static RelicId Contagious = new("contagious");
        public static RelicId CriticalCurse = new("critical_curse");
        public static RelicId CriticalEnergy = new("critical_energy");
        public static RelicId CriticalLife = new("critical_life");
        public static RelicId CriticalManaConsumption = new("critical_mana_consumption");
        public static RelicId CriticalTime = new("critical_time");
        public static RelicId CursedDrink = new("cursed_drink");
        public static RelicId Cyclic = new("cyclic");
        public static RelicId DangerousSpeed = new("dangerous_speed");
        public static RelicId DashAttack = new("dash_attack");
        public static RelicId DashReflection = new("dash_reflection");
        public static RelicId DeadlyImpulse = new("deadly_impulse");
        public static RelicId DelayedSlash = new("delayed_slash");
        public static RelicId DischargeLoad = new("discharge_load");
        public static RelicId Discount = new("discount");
        public static RelicId DivineRebirth = new("divine_rebirth");
        public static RelicId DivineResurrection = new("divine_resurrection");
        public static RelicId Dopamine = new("dopamine");
        public static RelicId DoubleShots = new("double_shots");
        public static RelicId Drill = new("drill");
        public static RelicId Earth = new("earth");
        public static RelicId Echo = new("echo");
        public static RelicId Electrified = new("electrified");
        public static RelicId ElementarySymbiosis = new("elementary_symbiosis");
        public static RelicId EmotionalDamage = new("emotional_damage");
        public static RelicId EnergyAttacker = new("energy_attacker");
        public static RelicId Enforcement = new("enforcement");
        public static RelicId ExcitedFighter = new("excited_fighter");
        public static RelicId Executioner = new("executioner");
        public static RelicId ExistentialCrisis = new("existential_crisis");
        public static RelicId Experiments = new("experiments");
        public static RelicId Expertise = new("expertise");
        public static RelicId ExplosiveShot = new("explosive_shot");
        public static RelicId ExplosiveThunder = new("explosive_thunder");
        public static RelicId FastHand = new("fast_hand");
        public static RelicId FastReload = new("fast_reload");
        public static RelicId Favoritism = new("favoritism");
        public static RelicId FireHead = new("fire_head");
        public static RelicId FireStorm = new("fire_storm");
        public static RelicId FirstShot = new("first_shot");
        public static RelicId FreeReroll = new("free_reroll");
        public static RelicId FreeSample = new("free_sample");
        public static RelicId GlacialWaves = new("glacial_waves");
        public static RelicId Glue = new("glue");
        public static RelicId GoldMurderer = new("gold_murderer");
        public static RelicId GoldTouch = new("gold_touch");
        public static RelicId GoodStart = new("good_start");
        public static RelicId Grace = new("grace");
        public static RelicId GrowingProjectile = new("growing_projectile");
        public static RelicId HappyFamily = new("happy_family");
        public static RelicId HealingPower = new("healing_power");
        public static RelicId HeartDrinker = new("heart_drinker");
        public static RelicId Heliblade = new("heliblade");
        public static RelicId HermesBoots = new("hermes_boots");
        public static RelicId HolyAura = new("holy_aura");
        public static RelicId HolyAuraHit = new("holy_aura_hit");
        public static RelicId HolyMantle = new("holy_mantle");
        public static RelicId HotReload = new("hot_reload");
        public static RelicId HumanitarianAid = new("humanitarian_aid");
        public static RelicId Hyperactive = new("hyperactive");
        public static RelicId IceTrail = new("ice_trail");
        public static RelicId IllOmen = new("ill_omen");
        public static RelicId ImpactSplitter = new("impact_splitter");
        public static RelicId Ingenuity = new("ingenuity");
        public static RelicId Introduction = new("introduction");
        public static RelicId Jupiter = new("jupiter");
        public static RelicId LastHope = new("last_hope");
        public static RelicId Liberation = new("liberation");
        public static RelicId LightningRod = new("lightning_rod");
        public static RelicId LightningStrike = new("lightning_strike");
        public static RelicId LostBullet = new("lost_bullet");
        public static RelicId LuckyShoot = new("lucky_shoot");
        public static RelicId Luxury = new("luxury");
        public static RelicId MagicalYield = new("magical_yield");
        public static RelicId MagicArsenal = new("magic_arsenal");
        public static RelicId MagicThief = new("magic_thief");
        public static RelicId Magnet = new("magnet");
        public static RelicId MakeFunLast = new("make_fun_last");
        public static RelicId ManaDevourer = new("mana_devourer");
        public static RelicId ManaOptimization = new("mana_optimization");
        public static RelicId Mars = new("mars");
        public static RelicId Mercury = new("mercury");
        public static RelicId Metronome = new("metronome");
        public static RelicId MightyKnight = new("mighty_knight");
        public static RelicId MindEye = new("mind_eye");
        public static RelicId Momentum = new("momentum");
        public static RelicId MoreExperience = new("more_experience");
        public static RelicId Motivation = new("motivation");
        public static RelicId Neptune = new("neptune");
        public static RelicId Oberon = new("oberon");
        public static RelicId OdinHelmet = new("odin_helmet");
        public static RelicId Outburst = new("outburst");
        public static RelicId Overgrown = new("overgrown");
        public static RelicId Pain = new("pain");
        public static RelicId Patience = new("patience");
        public static RelicId PiercingMissile = new("piercing_missile");
        public static RelicId PsionicCharge = new("psionic_charge");
        public static RelicId PsychicProtection = new("psychic_protection");
        public static RelicId PublicEnemy = new("public_enemy");
        public static RelicId Pyro = new("pyro");
        public static RelicId Randomizer = new("randomizer");
        public static RelicId RangePlus = new("range_plus");
        public static RelicId Recovery = new("recovery");
        public static RelicId Redirection = new("redirection");
        public static RelicId Relocation = new("relocation");
        public static RelicId Repair = new("repair");
        public static RelicId Repeater = new("repeater");
        public static RelicId Resistance = new("resistance");
        public static RelicId Revitaliser = new("revitaliser");
        public static RelicId RingOfLightning = new("ring_of_lightning");
        public static RelicId RisingToTheTop = new("rising_to_the_top");
        public static RelicId Rubber = new("rubber");
        public static RelicId RuneExtractor = new("rune_extractor");
        public static RelicId Sapphire = new("sapphire");
        public static RelicId Saturn = new("saturn");
        public static RelicId ScorchingPleasure = new("scorching_pleasure");
        public static RelicId ShadowDash = new("shadow_dash");
        public static RelicId ShadowRevenge = new("shadow_revenge");
        public static RelicId Shootception = new("shootception");
        public static RelicId Smoke = new("smoke");
        public static RelicId SniperMark = new("sniper_mark");
        public static RelicId SnowballEffect = new("snowball_effect");
        public static RelicId SoulCycle = new("soul_cycle");
        public static RelicId SoulForger = new("soul_forger");
        public static RelicId SoulSaber = new("soul_saber");
        public static RelicId SpatialUpgrade = new("spatial_upgrade");
        public static RelicId Splitter = new("splitter");
        public static RelicId StarryDash = new("starry_dash");
        public static RelicId StarryTrail = new("starry_trail");
        public static RelicId StarDance = new("star_dance");
        public static RelicId StrategicRestoring = new("strategic_restoring");
        public static RelicId Stream = new("stream");
        public static RelicId Sun = new("sun");
        public static RelicId SwordOfDamocles = new("sword_of_damocles");
        public static RelicId TargetAcquired = new("target_acquired");
        public static RelicId ThunderCurse = new("thunder_curse");
        public static RelicId ThunderDash = new("thunder_dash");
        public static RelicId ThunderLifeCreator = new("thunder_life_creator");
        public static RelicId ThunderProtection = new("thunder_protection");
        public static RelicId TimeToDamage = new("time_to_damage");
        public static RelicId Toxic = new("toxic");
        public static RelicId Transmutation = new("transmutation");
        public static RelicId UnstableProjectile = new("unstable_projectile");
        public static RelicId Uranus = new("uranus");
        public static RelicId VeilOfDarkness = new("veil_of_darkness");
        public static RelicId VengefulBlood = new("vengeful_blood");
        public static RelicId VengefulSwords = new("vengeful_swords");
        public static RelicId Venus = new("venus");
        public static RelicId YellowT1C1 = new("yellow_t1_c1");
        public static RelicId YellowT1C2 = new("yellow_t1_c2");
        public static RelicId YellowT1C3 = new("yellow_t1_c3");
        public static RelicId YellowT2C1 = new("yellow_t2_c1");
        public static RelicId YellowT2C2 = new("yellow_t2_c2");
        public static RelicId YellowT2C3 = new("yellow_t2_c3");
        public static RelicId YellowT3C1 = new("yellow_t3_c1");
        public static RelicId YellowT3C2 = new("yellow_t3_c2");
        public static RelicId YellowT3C3 = new("yellow_t3_c3");
        public static RelicId Zephyr = new("zephyr");
        public static RelicId ZeusHelp = new("zeus_help");
        public static RelicId ZeusTribute = new("zeus_tribute");
    }

    /// <summary>
    /// Discovers every Relic id declared in <see cref="RelicIds"/> and in any type named
    /// <c>ModdedRelicId</c> (whatever its namespace), and rewrites them as "namespace:id".
    /// </summary>
    public static class RelicIdRegistry
    {
        private const string ModTypeName = "ModdedRelicId";

        private static List<Entry> _entries;
        private static HashSet<string> _ids;

        public readonly struct Entry
        {
            public readonly RelicId Id;
            public readonly bool IsModded;

            public Entry(RelicId id, bool isModded)
            {
                Id = id;
                IsModded = isModded;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void Initialize()
        {
            _entries = new List<Entry>();
            _ids = new HashSet<string>();

            Collect(typeof(RelicIds), false);

            foreach (var type in IdRegistries.FindModTypes(ModTypeName))
            {
                Collect(type, true);
            }
        }

        public static IReadOnlyList<Entry> GetAll()
        {
            if (_entries == null)
            {
                Initialize();
            }

            return _entries;
        }

        /// <summary>True when the id is declared by the game or a mod.</summary>
        public static bool Exists(RelicId id)
        {
            if (_ids == null)
            {
                Initialize();
            }

            return id.Value != null && _ids.Contains(id.Value);
        }

        private static void Collect(Type type, bool isModded)
        {
            var prefix = ProjectileIdRegistry.NamespaceToSnakeCase(type.Namespace) + ProjectileIdRegistry.Separator;
            var fields = type.GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(f => f.FieldType == typeof(RelicId) && !f.IsInitOnly);

            foreach (var field in fields)
            {
                var id = (RelicId)field.GetValue(null);

                // Already namespaced when initialization ran before (ex: domain reload disabled)
                if (!id.Value.StartsWith(prefix, StringComparison.Ordinal))
                {
                    id = new RelicId(prefix + id.Value);
                    field.SetValue(null, id);
                }

                if (!_ids.Add(id.Value))
                {
                    Debug.LogWarning($"Relic id '{id.Value}' is declared twice, the duplicate '{type.FullName}.{field.Name}' is skipped.");
                    continue;
                }

                _entries.Add(new Entry(id, isModded));
            }
        }
    }
}
