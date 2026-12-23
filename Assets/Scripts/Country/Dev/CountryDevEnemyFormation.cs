using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using UnityEngine;

public static class CountryDevEnemyFormation
{
    public const int PartySize = CountryBattle.MaxEnemies;
    public const int MinFixedSlots = 2;
    public const int MaxFixedSlots = 3;
    public const int MinAllyCount = 1;
    public const int MaxAllyCount = 26;

    public static readonly CountrySoldierStats BaseStats = CountryCombatPower.EnemyBase;

    private static readonly string GainHex = ColorUtility.ToHtmlStringRGB(CountryUiKit.Gain);
    private static readonly string LossHex = ColorUtility.ToHtmlStringRGB(CountryUiKit.Loss);
    private static readonly string FaintHex = ColorUtility.ToHtmlStringRGB(CountryUiKit.Faint);

    private static readonly ConditionalWeakTable<CountryWorldMapData, WorldCatalog> s_worldCache = new();
    private static readonly ConditionalWeakTable<CountryRosterData, RosterCache> s_rosterCache = new();

    public enum AllyPresetKind
    {
        Balanced5,
        Balanced3,
        Frontline5,
        Caster5,
    }

    public sealed class RegionDescriptor
    {
        public readonly int RegionIndex;
        public readonly string RegionId;
        public readonly string OriginalName;
        public readonly int NationIndex;
        public readonly string NationName;
        public readonly string NationShortName;
        public readonly Color NationColor;
        public readonly bool IsCapital;
        public readonly int TravelDays;
        public readonly int TrainingLevel;
        public readonly int NationDistanceRank;
        public readonly string DistanceBand;
        public readonly string Label;

        internal RegionDescriptor(
            int regionIndex,
            string regionId,
            string originalName,
            int nationIndex,
            string nationName,
            string nationShortName,
            Color nationColor,
            bool isCapital,
            int travelDays,
            int trainingLevel,
            int nationDistanceRank,
            string distanceBand,
            string label)
        {
            RegionIndex = regionIndex;
            RegionId = regionId;
            OriginalName = originalName;
            NationIndex = nationIndex;
            NationName = nationName;
            NationShortName = nationShortName;
            NationColor = nationColor;
            IsCapital = isCapital;
            TravelDays = travelDays;
            TrainingLevel = trainingLevel;
            NationDistanceRank = nationDistanceRank;
            DistanceBand = distanceBand;
            Label = label;
        }
    }

    private sealed class WorldCatalog
    {
        public readonly int RegionCount;
        public readonly int HomeRegion;
        public readonly RegionDescriptor[] Descriptors;
        public readonly RegionDescriptor[] ByIndex;
        public readonly int[] SortedIndices;
        public readonly int[] EnemyNationIndices;
        public readonly Dictionary<string, int> KeyToIndex;

        public WorldCatalog(CountryWorldMapData world)
        {
            RegionCount = world.Regions.Length;
            HomeRegion = world.HomeRegion;
            ByIndex = new RegionDescriptor[RegionCount];
            KeyToIndex = new Dictionary<string, int>(StringComparer.Ordinal);

            var travelDays = new int[RegionCount];
            var rawIndices = new List<int>(Math.Max(0, RegionCount - 1));
            for (int i = 0; i < RegionCount; i++)
            {
                if (i == HomeRegion) continue;
                travelDays[i] = world.TravelDays(i);
                rawIndices.Add(i);
            }

            var orderedByNation = new Dictionary<int, int>();
            var nationSet = new List<int>();
            foreach (int i in rawIndices.OrderBy(idx => travelDays[idx]).ThenBy(idx => idx))
            {
                int owner = world.Regions[i].InitialOwner;
                if (!orderedByNation.TryGetValue(owner, out int rank))
                {
                    rank = 0;
                    nationSet.Add(owner);
                }
                rank++;
                orderedByNation[owner] = rank;

                var region = world.Regions[i];
                var nation = owner >= 0 && owner < world.Nations.Length ? world.Nations[owner] : null;
                string nationName = nation != null ? nation.Name : "";
                string shortName = TrimNationSuffix(nationName);
                Color nationColor = nation != null ? nation.Color : CountryGovernmentTheme.Border;
                bool isCapital = owner >= 0 && owner < world.Nations.Length && world.Capital(owner) == i;
                int days = travelDays[i];
                int level = Math.Clamp((days - 10) / 4, 0, 5);
                string band = days <= 14 ? "近" : days <= 21 ? "中" : "遠";
                string capSuffix = isCapital ? "・首都" : "";
                string label = $"{shortName} {band}{rank}{capSuffix}（{days}日）";

                var desc = new RegionDescriptor(
                    i, region.Id, region.Name, owner, nationName, shortName, nationColor,
                    isCapital, days, level, rank, band, label);
                ByIndex[i] = desc;

                if (!string.IsNullOrEmpty(region.Id) && !KeyToIndex.ContainsKey(region.Id))
                    KeyToIndex[region.Id] = i;
                if (!string.IsNullOrEmpty(label) && !KeyToIndex.ContainsKey(label))
                    KeyToIndex[label] = i;
                if (!string.IsNullOrEmpty(region.Name) && !KeyToIndex.ContainsKey(region.Name))
                    KeyToIndex[region.Name] = i;
            }

            if (HomeRegion >= 0 && HomeRegion < RegionCount)
            {
                var home = world.Regions[HomeRegion];
                if (!string.IsNullOrEmpty(home.Id) && !KeyToIndex.ContainsKey(home.Id))
                    KeyToIndex[home.Id] = HomeRegion;
                if (!string.IsNullOrEmpty(home.Name) && !KeyToIndex.ContainsKey(home.Name))
                    KeyToIndex[home.Name] = HomeRegion;
            }

            SortedIndices = rawIndices.OrderBy(idx => travelDays[idx]).ThenBy(idx => idx).ToArray();
            Descriptors = SortedIndices.Select(idx => ByIndex[idx]).ToArray();
            EnemyNationIndices = nationSet.OrderBy(n => n).ToArray();
        }
    }

    private sealed class RosterCache
    {
        public readonly int WeaponCount;
        public readonly CountryWeaponDefinition FirstWeapon;
        public readonly Dictionary<string, CountryWeaponDefinition> WeaponById = new(StringComparer.Ordinal);
        public readonly Dictionary<string, CountryWeaponDefinition> WeaponByName = new(StringComparer.Ordinal);
        public readonly Dictionary<WeaponKind, CountrySchoolDefinition> SchoolByKind = new();
        public readonly Dictionary<(WeaponKind, int), IReadOnlyList<SkillId>> Skills = new();
        public readonly Dictionary<string, string> RichBonusById = new(StringComparer.Ordinal);
        public readonly CountryWeaponDefinition[][] Pools = new CountryWeaponDefinition[6][];
        public readonly CountryWeaponDefinition[][] DefaultByKindAndLevel = new CountryWeaponDefinition[6][];
        public readonly int[] AvgRandomPower = new int[6];
        public readonly float[] RadarScale = new float[6];

        public RosterCache(CountryRosterData roster)
        {
            var weapons = roster.Weapons ?? Array.Empty<CountryWeaponDefinition>();
            WeaponCount = weapons.Length;
            for (int i = 0; i < weapons.Length; i++)
            {
                var w = weapons[i];
                if (w == null) continue;
                FirstWeapon ??= w;
                if (!string.IsNullOrEmpty(w.Id) && !WeaponById.ContainsKey(w.Id)) WeaponById[w.Id] = w;
                if (!string.IsNullOrEmpty(w.Name) && !WeaponByName.ContainsKey(w.Name)) WeaponByName[w.Name] = w;
                if (!string.IsNullOrEmpty(w.Id)) RichBonusById[w.Id] = FormatWeaponBonusRichText(w.Bonus);
            }

            if (roster.Schools != null)
            {
                foreach (var s in roster.Schools)
                {
                    if (s == null) continue;
                    if (s.FirstWeapon != WeaponKind.Unarmed && !SchoolByKind.ContainsKey(s.FirstWeapon)) SchoolByKind[s.FirstWeapon] = s;
                    if (s.SecondWeapon != WeaponKind.Unarmed && !SchoolByKind.ContainsKey(s.SecondWeapon)) SchoolByKind[s.SecondWeapon] = s;
                }
            }

            for (int level = 0; level <= 5; level++)
            {
                int target = RandomTierTarget(level);
                var pool = weapons
                    .Where(w => w != null && (target < 5 ? w.Tier == target : w.Tier >= 5))
                    .ToArray();
                Pools[level] = pool.Length > 0 ? pool : weapons.Where(w => w != null).ToArray();

                var kindDefaults = new CountryWeaponDefinition[7];
                for (int k = 1; k <= 6; k++)
                {
                    var kind = (WeaponKind)k;
                    kindDefaults[k] = weapons.FirstOrDefault(w => w != null && w.Kind == kind && w.Tier == target)
                        ?? weapons.FirstOrDefault(w => w != null && w.Kind == kind)
                        ?? FirstWeapon;
                }
                DefaultByKindAndLevel[level] = kindDefaults;

                long total = 0;
                int count = 0;
                foreach (var w in Pools[level])
                {
                    foreach (var p in CombatAiPersonalityProfile.BuiltInKinds)
                    {
                        total += BuildComputedUnitUncached(this, w, p, level, isRandom: true).Power;
                        count++;
                    }
                }
                AvgRandomPower[level] = count > 0 ? (int)Math.Round(total / (double)count, MidpointRounding.AwayFromZero) : 0;

                float maxAxis = 50f;
                for (int i = 0; i < weapons.Length; i++)
                {
                    var w = weapons[i];
                    if (w == null) continue;
                    var stats = BuildComputedUnitUncached(this, w, CombatAiPersonalityKind.AttentionSeeker, level, isRandom: false).BattleStats;
                    maxAxis = Mathf.Max(maxAxis, stats.HP / 4f, stats.STR, stats.INT, stats.FAI, stats.AGI);
                }
                RadarScale[level] = Mathf.Ceil(maxAxis / 10f) * 10f;
            }
        }

        public IReadOnlyList<SkillId> GetSkills(WeaponKind kind, int level)
        {
            var key = (kind, level);
            if (Skills.TryGetValue(key, out var cached)) return cached;
            var list = new List<SkillId>(CountryRoster.BasicSkills);
            if (level > 0 && SchoolByKind.TryGetValue(kind, out var school))
            {
                SkillId[] branch = school.FirstWeapon == kind ? school.FirstSkills : school.SecondSkills;
                if (branch != null)
                {
                    int take = Math.Min(level, branch.Length);
                    for (int i = 0; i < take; i++)
                    {
                        if (branch[i] != SkillId.None && !list.Contains(branch[i]))
                            list.Add(branch[i]);
                    }
                }
            }
            var result = Array.AsReadOnly(list.ToArray());
            Skills[key] = result;
            return result;
        }
    }

    [Serializable]
    public sealed class UnitSpec
    {
        public string WeaponId;
        public CombatAiPersonalityKind Personality;

        public UnitSpec() { }

        public UnitSpec(string weaponId, CombatAiPersonalityKind personality)
        {
            WeaponId = weaponId;
            Personality = personality;
        }

        public UnitSpec Clone() => new(WeaponId, Personality);
    }

    [Serializable]
    public sealed class RegionFormation
    {
        public string RegionId;
        public int FixedCount = MinFixedSlots;
        public UnitSpec[] FixedSlots = new UnitSpec[MaxFixedSlots];

        public RegionFormation Clone()
        {
            var copy = new RegionFormation
            {
                RegionId = RegionId,
                FixedCount = Math.Clamp(FixedCount, MinFixedSlots, MaxFixedSlots),
                FixedSlots = new UnitSpec[MaxFixedSlots],
            };
            for (int i = 0; i < MaxFixedSlots; i++)
                copy.FixedSlots[i] = FixedSlots != null && i < FixedSlots.Length && FixedSlots[i] != null
                    ? FixedSlots[i].Clone()
                    : new UnitSpec();
            return copy;
        }
    }

    public readonly struct ComputedUnit
    {
        public readonly CountryWeaponDefinition Weapon;
        public readonly CombatAiPersonalityKind Personality;
        public readonly CountrySoldierStats StatsBeforePersonality;
        public readonly CountrySoldierStats BattleStats;
        public readonly IReadOnlyList<SkillId> Skills;
        public readonly int Power;
        public readonly bool IsRandom;

        public ComputedUnit(
            CountryWeaponDefinition weapon,
            CombatAiPersonalityKind personality,
            CountrySoldierStats statsBeforePersonality,
            CountrySoldierStats battleStats,
            IReadOnlyList<SkillId> skills,
            int power,
            bool isRandom)
        {
            Weapon = weapon;
            Personality = personality;
            StatsBeforePersonality = statsBeforePersonality;
            BattleStats = battleStats;
            Skills = skills;
            Power = power;
            IsRandom = isRandom;
        }
    }

    private static WorldCatalog GetWorldCatalog(CountryWorldMapData world)
    {
        if (world == null) return null;
        if (s_worldCache.TryGetValue(world, out var cached) &&
            cached.RegionCount == world.Regions.Length &&
            cached.HomeRegion == world.HomeRegion)
            return cached;
        s_worldCache.Remove(world);
        var built = new WorldCatalog(world);
        s_worldCache.Add(world, built);
        return built;
    }

    private static RosterCache GetRosterCache(CountryRosterData roster)
    {
        if (roster == null) return null;
        int len = roster.Weapons?.Length ?? 0;
        if (s_rosterCache.TryGetValue(roster, out var cached) && cached.WeaponCount == len)
            return cached;
        s_rosterCache.Remove(roster);
        var built = new RosterCache(roster);
        s_rosterCache.Add(roster, built);
        return built;
    }

    private static string TrimNationSuffix(string nationName)
    {
        if (string.IsNullOrEmpty(nationName)) return "";
        if (nationName.EndsWith("王国", StringComparison.Ordinal) ||
            nationName.EndsWith("公国", StringComparison.Ordinal) ||
            nationName.EndsWith("連邦", StringComparison.Ordinal))
            return nationName.Substring(0, nationName.Length - 2);
        return nationName;
    }

    public static string GetNationShortName(CountryWorldMapData world, int nationIndex)
    {
        if (world == null || nationIndex < 0 || nationIndex >= world.Nations.Length) return "";
        return TrimNationSuffix(world.Nations[nationIndex].Name);
    }

    public static int[] EnemyNationIndices(CountryWorldMapData world) =>
        GetWorldCatalog(world)?.EnemyNationIndices ?? Array.Empty<int>();

    public static IReadOnlyList<RegionDescriptor> GetRegionDescriptors(CountryWorldMapData world) =>
        GetWorldCatalog(world)?.Descriptors ?? Array.Empty<RegionDescriptor>();

    public static RegionDescriptor GetRegionDescriptor(CountryWorldMapData world, int regionIndex)
    {
        var catalog = GetWorldCatalog(world);
        if (catalog == null || regionIndex < 0 || regionIndex >= catalog.ByIndex.Length) return null;
        return catalog.ByIndex[regionIndex];
    }

    public static string RegionLabel(CountryWorldMapData world, int regionIndex)
    {
        var desc = GetRegionDescriptor(world, regionIndex);
        if (desc != null) return desc.Label;
        if (world != null && regionIndex >= 0 && regionIndex < world.Regions.Length)
            return world.Regions[regionIndex].Name;
        return "";
    }

    public static int FindRegionIndexByKey(CountryWorldMapData world, string key)
    {
        var catalog = GetWorldCatalog(world);
        if (catalog == null || string.IsNullOrWhiteSpace(key)) return -1;
        return catalog.KeyToIndex.TryGetValue(key.Trim(), out int idx) ? idx : -1;
    }

    public static int TravelDays(CountryWorldMapData world, int regionIndex)
    {
        var desc = GetRegionDescriptor(world, regionIndex);
        return desc != null ? desc.TravelDays : 0;
    }

    public static int TrainingLevel(CountryWorldMapData world, int regionIndex)
    {
        var desc = GetRegionDescriptor(world, regionIndex);
        return desc != null ? desc.TrainingLevel : 0;
    }

    public static int[] SortedRegionIndices(CountryWorldMapData world) =>
        GetWorldCatalog(world)?.SortedIndices.ToArray() ?? Array.Empty<int>();

    public static int RandomTierTarget(int trainingLevel) => trainingLevel switch
    {
        <= 1 => 1,
        2 => 2,
        3 => 3,
        4 => 4,
        _ => 5,
    };

    public static string RandomTierLabel(int trainingLevel) => trainingLevel switch
    {
        <= 1 => "Ⅰ",
        2 => "Ⅱ",
        3 => "Ⅲ",
        4 => "Ⅳ",
        _ => "α〜ζ",
    };

    public static CountryWeaponDefinition[] RandomWeaponPool(CountryRosterData roster, int trainingLevel)
    {
        var cache = GetRosterCache(roster);
        if (cache == null) return Array.Empty<CountryWeaponDefinition>();
        int level = Math.Clamp(trainingLevel, 0, 5);
        return cache.Pools[level];
    }

    public static string DefaultWeaponIdForKind(CountryRosterData roster, WeaponKind kind, int trainingLevel)
    {
        var cache = GetRosterCache(roster);
        if (cache == null) return "";
        int level = Math.Clamp(trainingLevel, 0, 5);
        int k = Math.Clamp((int)kind, 0, 6);
        return (cache.DefaultByKindAndLevel[level][k] ?? cache.FirstWeapon)?.Id ?? "";
    }

    public static CountryWeaponDefinition ResolveWeapon(CountryRosterData roster, string weaponId)
    {
        var cache = GetRosterCache(roster);
        if (cache == null) return null;
        if (!string.IsNullOrEmpty(weaponId) && cache.WeaponById.TryGetValue(weaponId, out var found))
            return found;
        return cache.FirstWeapon;
    }

    public static CountryWeaponDefinition FindWeaponByIdOrName(CountryRosterData roster, string key)
    {
        var cache = GetRosterCache(roster);
        if (cache == null || string.IsNullOrWhiteSpace(key)) return null;
        string trimmed = key.Trim();
        if (cache.WeaponById.TryGetValue(trimmed, out var byId)) return byId;
        if (cache.WeaponByName.TryGetValue(trimmed, out var byName)) return byName;
        return null;
    }

    public static bool TryParsePersonality(string value, out CombatAiPersonalityKind kind)
    {
        kind = CombatAiPersonalityKind.Neutral;
        if (string.IsNullOrWhiteSpace(value)) return false;
        string trimmed = value.Trim();
        foreach (var candidate in CombatAiPersonalityProfile.BuiltInKinds)
        {
            if (string.Equals(candidate.ToString(), trimmed, StringComparison.OrdinalIgnoreCase) ||
                CombatAiPersonalityProfile.GetDisplayNameJapanese(candidate) == trimmed)
            {
                kind = candidate;
                return true;
            }
        }
        return false;
    }

    public static CountrySchoolDefinition FindSchoolForWeapon(CountryRosterData roster, WeaponKind kind)
    {
        var cache = GetRosterCache(roster);
        if (cache == null || kind == WeaponKind.Unarmed) return null;
        return cache.SchoolByKind.TryGetValue(kind, out var school) ? school : null;
    }

    public static ComputedUnit BuildComputedUnit(
        CountryRosterData roster,
        string weaponId,
        CombatAiPersonalityKind personality,
        int trainingLevel,
        bool isRandom = false)
    {
        var cache = GetRosterCache(roster);
        if (cache == null || cache.FirstWeapon == null)
            throw new InvalidOperationException("No weapon definitions available in CountryRosterData.");
        var weapon = (!string.IsNullOrEmpty(weaponId) && cache.WeaponById.TryGetValue(weaponId, out var found))
            ? found
            : cache.FirstWeapon;
        return BuildComputedUnitUncached(cache, weapon, personality, trainingLevel, isRandom);
    }

    private static ComputedUnit BuildComputedUnitUncached(
        RosterCache cache,
        CountryWeaponDefinition weapon,
        CombatAiPersonalityKind personality,
        int trainingLevel,
        bool isRandom)
    {
        int level = Math.Clamp(trainingLevel, 0, 5);
        var safePersonality = CombatAiPersonalityProfile.IsSelectable(personality)
            ? personality
            : CombatAiPersonalityKind.Neutral;
        CountrySchoolDefinition school = null;
        if (weapon.Kind != WeaponKind.Unarmed) cache.SchoolByKind.TryGetValue(weapon.Kind, out school);
        var grown = BaseStats.Grown(school != null ? school.BonusAt(level) : default);
        var beforePersonality = grown + weapon.Bonus;
        var battleStats = ApplyPersonality(beforePersonality, safePersonality);
        var skills = cache.GetSkills(weapon.Kind, level);
        int power = CountryCombatPower.Of(battleStats, weapon.Kind);
        return new ComputedUnit(weapon, safePersonality, beforePersonality, battleStats, skills, power, isRandom);
    }

    public static float RadarScale(CountryRosterData roster, int trainingLevel)
    {
        var cache = GetRosterCache(roster);
        if (cache == null) return 100f;
        return cache.RadarScale[Math.Clamp(trainingLevel, 0, 5)];
    }

    public static CountryRadarGraphic.Series[] BuildUnitRadarSeries(
        CountryRosterData roster,
        string weaponId,
        CombatAiPersonalityKind personality,
        int trainingLevel,
        float scale)
    {
        var cache = GetRosterCache(roster);
        if (cache == null || cache.FirstWeapon == null) return Array.Empty<CountryRadarGraphic.Series>();
        var weapon = (!string.IsNullOrEmpty(weaponId) && cache.WeaponById.TryGetValue(weaponId, out var found))
            ? found
            : cache.FirstWeapon;
        int level = Math.Clamp(trainingLevel, 0, 5);
        var safePersonality = CombatAiPersonalityProfile.IsSelectable(personality)
            ? personality
            : CombatAiPersonalityKind.Neutral;
        CountrySchoolDefinition school = null;
        if (weapon.Kind != WeaponKind.Unarmed) cache.SchoolByKind.TryGetValue(weapon.Kind, out school);
        var grown = BaseStats.Grown(school != null ? school.BonusAt(level) : default);
        var final = grown + weapon.Bonus;

        float safeScale = Mathf.Max(1f, scale);
        float[] baseValues = NormalizeStats(ApplyPersonality(BaseStats, safePersonality), safeScale);
        float[] trainedValues = NormalizeStats(ApplyPersonality(grown, safePersonality), safeScale);
        float[] finalValues = NormalizeStats(ApplyPersonality(final, safePersonality), safeScale);

        return new[]
        {
            new CountryRadarGraphic.Series(baseValues, Color.clear, new Color(CountryUiKit.Ally.r, CountryUiKit.Ally.g, CountryUiKit.Ally.b, .78f)),
            new CountryRadarGraphic.Series(trainedValues, Color.clear, new Color(CountryUiKit.Gain.r, CountryUiKit.Gain.g, CountryUiKit.Gain.b, .82f), false, baseValues),
            new CountryRadarGraphic.Series(finalValues, Color.clear, new Color(CountryGovernmentTheme.Accent.r, CountryGovernmentTheme.Accent.g, CountryGovernmentTheme.Accent.b, .86f), false, trainedValues,
                new Color(CountryUiKit.Loss.r, CountryUiKit.Loss.g, CountryUiKit.Loss.b, .82f)),
        };
    }

    private static float[] NormalizeStats(CountrySoldierStats stats, float scale) => new[]
    {
        stats.HP / 4f / scale,
        stats.STR / scale,
        stats.INT / scale,
        stats.FAI / scale,
        stats.AGI / scale,
    };

    private static CountrySoldierStats ApplyPersonality(CountrySoldierStats stats, CombatAiPersonalityKind personality)
    {
        return new CountrySoldierStats
        {
            HP = CombatAiPersonalityProfile.ApplyStatMultiplier(stats.HP, CombatAiPersonalityProfile.GetStatMultiplier(personality, CombatStat.HP)),
            STR = CombatAiPersonalityProfile.ApplyStatMultiplier(stats.STR, CombatAiPersonalityProfile.GetStatMultiplier(personality, CombatStat.STR)),
            INT = CombatAiPersonalityProfile.ApplyStatMultiplier(stats.INT, CombatAiPersonalityProfile.GetStatMultiplier(personality, CombatStat.INT)),
            FAI = CombatAiPersonalityProfile.ApplyStatMultiplier(stats.FAI, CombatAiPersonalityProfile.GetStatMultiplier(personality, CombatStat.FAI)),
            AGI = CombatAiPersonalityProfile.ApplyStatMultiplier(stats.AGI, CombatAiPersonalityProfile.GetStatMultiplier(personality, CombatStat.AGI)),
        };
    }

    public static RegionFormation DefaultRegionFormation(CountryWorldMapData world, CountryRosterData roster, int regionIndex)
    {
        int level = TrainingLevel(world, regionIndex);
        return new RegionFormation
        {
            RegionId = world.Regions[regionIndex].Id,
            FixedCount = MinFixedSlots,
            FixedSlots = new[]
            {
                new UnitSpec(DefaultWeaponIdForKind(roster, WeaponKind.Sword, level), CombatAiPersonalityKind.Neutral),
                new UnitSpec(DefaultWeaponIdForKind(roster, WeaponKind.Wand, level), CombatAiPersonalityKind.Neutral),
                new UnitSpec(DefaultWeaponIdForKind(roster, WeaponKind.Rosary, level), CombatAiPersonalityKind.Devoted),
            },
        };
    }

    public static UnitSpec[] CreateAllyPreset(CountryRosterData roster, int trainingLevel, AllyPresetKind preset)
    {
        (WeaponKind Kind, CombatAiPersonalityKind Personality)[] recipe = preset switch
        {
            AllyPresetKind.Balanced3 => new[]
            {
                (WeaponKind.Sword, CombatAiPersonalityKind.Neutral),
                (WeaponKind.Wand, CombatAiPersonalityKind.Neutral),
                (WeaponKind.Rosary, CombatAiPersonalityKind.Neutral),
            },
            AllyPresetKind.Frontline5 => new[]
            {
                (WeaponKind.Shield, CombatAiPersonalityKind.Gatekeeper),
                (WeaponKind.Sword, CombatAiPersonalityKind.BattleJunkie),
                (WeaponKind.Sword, CombatAiPersonalityKind.Neutral),
                (WeaponKind.Wand, CombatAiPersonalityKind.Neutral),
                (WeaponKind.Rosary, CombatAiPersonalityKind.Devoted),
            },
            AllyPresetKind.Caster5 => new[]
            {
                (WeaponKind.Shield, CombatAiPersonalityKind.Gatekeeper),
                (WeaponKind.Wand, CombatAiPersonalityKind.HighGround),
                (WeaponKind.Grimoire, CombatAiPersonalityKind.Cunning),
                (WeaponKind.Bible, CombatAiPersonalityKind.Neutral),
                (WeaponKind.Rosary, CombatAiPersonalityKind.Devoted),
            },
            _ => new[]
            {
                (WeaponKind.Sword, CombatAiPersonalityKind.Neutral),
                (WeaponKind.Shield, CombatAiPersonalityKind.Neutral),
                (WeaponKind.Wand, CombatAiPersonalityKind.Neutral),
                (WeaponKind.Grimoire, CombatAiPersonalityKind.Neutral),
                (WeaponKind.Rosary, CombatAiPersonalityKind.Neutral),
            },
        };

        return recipe.Select(item => new UnitSpec(DefaultWeaponIdForKind(roster, item.Kind, trainingLevel), item.Personality)).ToArray();
    }

    public static string PresetLabel(AllyPresetKind preset) => preset switch
    {
        AllyPresetKind.Balanced3 => "平均3人",
        AllyPresetKind.Frontline5 => "前衛型5人",
        AllyPresetKind.Caster5 => "魔法型5人",
        _ => "平均5人",
    };

    public static string PersonalitySummary(CombatAiPersonalityKind kind) => kind switch
    {
        CombatAiPersonalityKind.AttentionSeeker => "集まる場所へ寄り 全能力+10%",
        CombatAiPersonalityKind.BattleJunkie => "戦える敵を優先して追跡",
        CombatAiPersonalityKind.Cunning => "安全な経路を選択 AGI+20%",
        CombatAiPersonalityKind.Devoted => "低HPの味方へ駆けつけ支援",
        CombatAiPersonalityKind.Lonely => "孤立時は技を控え合流優先",
        CombatAiPersonalityKind.Reckless => "敵魔石へ直行 AGI-20%",
        CombatAiPersonalityKind.Gatekeeper => "自軍魔石を防衛 HP+20%",
        CombatAiPersonalityKind.Tagalong => "前の味方に追従して行動",
        CombatAiPersonalityKind.Avenger => "直近で攻撃した敵を追い続ける",
        CombatAiPersonalityKind.HighGround => "高所を維持して戦況に対応",
        CombatAiPersonalityKind.LowPresence => "敵の単体攻撃対象から後回し",
        _ => "補正なし・役割通りに行動",
    };

    public static string PersonalitySummaryRichText(CombatAiPersonalityKind kind) => kind switch
    {
        CombatAiPersonalityKind.AttentionSeeker => $"集まる場所へ寄り <color=#{GainHex}>全能力+10%</color>",
        CombatAiPersonalityKind.Cunning => $"安全な経路を選択 <color=#{GainHex}>AGI+20%</color>",
        CombatAiPersonalityKind.Reckless => $"敵魔石へ直行 <color=#{LossHex}>AGI-20%</color>",
        CombatAiPersonalityKind.Gatekeeper => $"自軍魔石を防衛 <color=#{GainHex}>HP+20%</color>",
        _ => PersonalitySummary(kind),
    };

    public static int AverageRandomEnemyPower(CountryRosterData roster, int trainingLevel)
    {
        var cache = GetRosterCache(roster);
        if (cache == null) return 0;
        return cache.AvgRandomPower[Math.Clamp(trainingLevel, 0, 5)];
    }

    public static int EstimatedRegionEnemyPower(CountryWorldMapData world, CountryRosterData roster, int regionIndex, RegionFormation formation)
    {
        int level = TrainingLevel(world, regionIndex);
        int fixedCount = Math.Clamp(formation.FixedCount, MinFixedSlots, MaxFixedSlots);
        int sum = 0;
        for (int i = 0; i < fixedCount; i++)
        {
            var slot = formation.FixedSlots[i];
            sum += BuildComputedUnit(roster, slot.WeaponId, slot.Personality, level).Power;
        }
        return sum + AverageRandomEnemyPower(roster, level) * (PartySize - fixedCount);
    }

    public static string FormatWeaponBonus(CountrySoldierStats bonus)
    {
        var parts = new List<string>(5);
        if (bonus.HP != 0) parts.Add($"HP{Signed(bonus.HP)}");
        if (bonus.STR != 0) parts.Add($"STR{Signed(bonus.STR)}");
        if (bonus.INT != 0) parts.Add($"INT{Signed(bonus.INT)}");
        if (bonus.FAI != 0) parts.Add($"FAI{Signed(bonus.FAI)}");
        if (bonus.AGI != 0) parts.Add($"AGI{Signed(bonus.AGI)}");
        return parts.Count > 0 ? string.Join(" ", parts) : "補正なし";

        static string Signed(int value) => value > 0 ? "+" + value : value.ToString(CultureInfo.InvariantCulture);
    }

    public static string FormatWeaponBonusRichText(CountryRosterData roster, string weaponId)
    {
        var cache = GetRosterCache(roster);
        if (cache != null && !string.IsNullOrEmpty(weaponId) && cache.RichBonusById.TryGetValue(weaponId, out var cached))
            return cached;
        var weapon = ResolveWeapon(roster, weaponId);
        return weapon != null ? FormatWeaponBonusRichText(weapon.Bonus) : $"<color=#{FaintHex}>補正なし</color>";
    }

    public static string FormatWeaponBonusRichText(CountrySoldierStats bonus)
    {
        var parts = new List<string>(5);
        AppendColored(parts, "HP", bonus.HP);
        AppendColored(parts, "STR", bonus.STR);
        AppendColored(parts, "INT", bonus.INT);
        AppendColored(parts, "FAI", bonus.FAI);
        AppendColored(parts, "AGI", bonus.AGI);
        return parts.Count > 0 ? string.Join(" ", parts) : $"<color=#{FaintHex}>補正なし</color>";
    }

    private static void AppendColored(List<string> parts, string stat, int value)
    {
        if (value == 0) return;
        if (value > 0) parts.Add($"<color=#{GainHex}>{stat}+{value.ToString(CultureInfo.InvariantCulture)}</color>");
        else parts.Add($"<color=#{LossHex}>{stat}{value.ToString(CultureInfo.InvariantCulture)}</color>");
    }
}

public sealed class CountryDevEnemyFormationStore
{
    public const string PrefsKey = "WarSimulation.Dev.EnemyFormations.v1";

    private static CountryDevEnemyFormationStore s_shared;
    public static CountryDevEnemyFormationStore Shared => s_shared ??= new CountryDevEnemyFormationStore(usePlayerPrefs: true);

    private readonly bool _usePlayerPrefs;
    private readonly Dictionary<string, CountryDevEnemyFormation.RegionFormation> _regions = new();
    private List<CountryDevEnemyFormation.UnitSpec> _allies;
    private bool _loaded;

    public string SelectedRegionId { get; set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic() => s_shared = null;

    public CountryDevEnemyFormationStore(bool usePlayerPrefs = false)
    {
        _usePlayerPrefs = usePlayerPrefs;
    }

    public void EnsureLoaded(CountryWorldMapData world, CountryRosterData roster)
    {
        if (_loaded) return;
        _loaded = true;
        if (!_usePlayerPrefs || !PlayerPrefs.HasKey(PrefsKey)) return;
        string csv = PlayerPrefs.GetString(PrefsKey, "");
        if (string.IsNullOrWhiteSpace(csv)) return;
        if (!CountryDevEnemyFormationCsv.TryImport(csv, world, roster, this, out _, out string error))
            Debug.LogWarning($"[CountryDevEnemyFormationStore] Failed to load saved CSV: {error}");
    }

    internal CountryDevEnemyFormation.RegionFormation GetRegionFormationReadOnly(
        CountryWorldMapData world,
        CountryRosterData roster,
        int regionIndex)
    {
        EnsureLoaded(world, roster);
        string regionId = world.Regions[regionIndex].Id;
        if (!_regions.TryGetValue(regionId, out var formation))
        {
            formation = CountryDevEnemyFormation.DefaultRegionFormation(world, roster, regionIndex);
            _regions[regionId] = formation;
        }
        return formation;
    }

    public CountryDevEnemyFormation.RegionFormation GetRegionFormation(CountryWorldMapData world, CountryRosterData roster, int regionIndex)
        => GetRegionFormationReadOnly(world, roster, regionIndex).Clone();

    public void SetRegionFormation(CountryWorldMapData world, CountryRosterData roster, int regionIndex, CountryDevEnemyFormation.RegionFormation formation)
    {
        EnsureLoaded(world, roster);
        var normalized = NormalizeFormation(world, roster, regionIndex, formation);
        _regions[world.Regions[regionIndex].Id] = normalized;
        SaveIfEnabled(world, roster);
    }

    public void ResetRegion(CountryWorldMapData world, CountryRosterData roster, int regionIndex)
    {
        EnsureLoaded(world, roster);
        _regions[world.Regions[regionIndex].Id] = CountryDevEnemyFormation.DefaultRegionFormation(world, roster, regionIndex);
        SaveIfEnabled(world, roster);
    }

    public void ResetAll(CountryWorldMapData world, CountryRosterData roster)
    {
        _regions.Clear();
        _allies = null;
        _loaded = true;
        if (_usePlayerPrefs)
        {
            PlayerPrefs.DeleteKey(PrefsKey);
            PlayerPrefs.Save();
        }
    }

    internal IReadOnlyList<CountryDevEnemyFormation.UnitSpec> GetAlliesReadOnly(CountryRosterData roster, int trainingLevel)
    {
        if (_allies == null || _allies.Count == 0)
            _allies = CountryDevEnemyFormation.CreateAllyPreset(roster, trainingLevel, CountryDevEnemyFormation.AllyPresetKind.Balanced5).ToList();
        return _allies;
    }

    public IReadOnlyList<CountryDevEnemyFormation.UnitSpec> GetAllies(CountryRosterData roster, int trainingLevel)
        => GetAlliesReadOnly(roster, trainingLevel).Select(a => a.Clone()).ToArray();

    public void SetAllies(IReadOnlyList<CountryDevEnemyFormation.UnitSpec> allies)
    {
        if (allies == null || allies.Count == 0) return;
        int count = Math.Clamp(allies.Count, CountryDevEnemyFormation.MinAllyCount, CountryDevEnemyFormation.MaxAllyCount);
        _allies = allies.Take(count).Select(a => a.Clone()).ToList();
    }

    public void Save(CountryWorldMapData world, CountryRosterData roster)
    {
        if (!_usePlayerPrefs) return;
        string csv = CountryDevEnemyFormationCsv.Export(world, roster, this);
        PlayerPrefs.SetString(PrefsKey, csv);
        PlayerPrefs.Save();
    }

    public void Load(CountryWorldMapData world, CountryRosterData roster)
    {
        _regions.Clear();
        _loaded = false;
        EnsureLoaded(world, roster);
    }

    internal void ApplyBatch(
        CountryWorldMapData world,
        CountryRosterData roster,
        IEnumerable<(int RegionIndex, CountryDevEnemyFormation.RegionFormation Formation)> entries)
    {
        _loaded = true;
        foreach (var entry in entries)
            _regions[world.Regions[entry.RegionIndex].Id] = NormalizeFormation(world, roster, entry.RegionIndex, entry.Formation);
        SaveIfEnabled(world, roster);
    }

    private void SaveIfEnabled(CountryWorldMapData world, CountryRosterData roster)
    {
        if (_usePlayerPrefs) Save(world, roster);
    }

    private static CountryDevEnemyFormation.RegionFormation NormalizeFormation(
        CountryWorldMapData world,
        CountryRosterData roster,
        int regionIndex,
        CountryDevEnemyFormation.RegionFormation formation)
    {
        var fallback = CountryDevEnemyFormation.DefaultRegionFormation(world, roster, regionIndex);
        if (formation == null) return fallback;
        var copy = formation.Clone();
        copy.RegionId = world.Regions[regionIndex].Id;
        copy.FixedCount = Math.Clamp(copy.FixedCount, CountryDevEnemyFormation.MinFixedSlots, CountryDevEnemyFormation.MaxFixedSlots);
        for (int i = 0; i < CountryDevEnemyFormation.MaxFixedSlots; i++)
        {
            var weapon = CountryDevEnemyFormation.ResolveWeapon(roster, copy.FixedSlots[i].WeaponId);
            copy.FixedSlots[i].WeaponId = weapon != null ? weapon.Id : fallback.FixedSlots[i].WeaponId;
            if (!CombatAiPersonalityProfile.IsSelectable(copy.FixedSlots[i].Personality))
                copy.FixedSlots[i].Personality = CombatAiPersonalityKind.Neutral;
        }
        return copy;
    }
}

public static class CountryDevEnemyFormationCsv
{
    public const string Header =
        "region_id,region_name,travel_days,training_level,fixed_count,slot1_weapon,slot1_personality,slot2_weapon,slot2_personality,slot3_weapon,slot3_personality";

    private static readonly string[] ExpectedColumns = Header.Split(',');

    public static string Export(CountryWorldMapData world, CountryRosterData roster, CountryDevEnemyFormationStore store)
    {
        var sb = new StringBuilder();
        sb.Append(Header).Append('\n');
        foreach (var desc in CountryDevEnemyFormation.GetRegionDescriptors(world))
        {
            var formation = store.GetRegionFormationReadOnly(world, roster, desc.RegionIndex);
            int fixedCount = Math.Clamp(formation.FixedCount, CountryDevEnemyFormation.MinFixedSlots, CountryDevEnemyFormation.MaxFixedSlots);

            string w1 = WeaponName(roster, formation.FixedSlots[0].WeaponId);
            string p1 = CombatAiPersonalityProfile.GetDisplayNameJapanese(formation.FixedSlots[0].Personality);
            string w2 = WeaponName(roster, formation.FixedSlots[1].WeaponId);
            string p2 = CombatAiPersonalityProfile.GetDisplayNameJapanese(formation.FixedSlots[1].Personality);
            string w3 = fixedCount >= 3 ? WeaponName(roster, formation.FixedSlots[2].WeaponId) : "";
            string p3 = fixedCount >= 3 ? CombatAiPersonalityProfile.GetDisplayNameJapanese(formation.FixedSlots[2].Personality) : "";

            AppendRow(sb,
                desc.RegionId,
                desc.Label,
                desc.TravelDays.ToString(CultureInfo.InvariantCulture),
                desc.TrainingLevel.ToString(CultureInfo.InvariantCulture),
                fixedCount.ToString(CultureInfo.InvariantCulture),
                w1, p1, w2, p2, w3, p3);
        }
        return sb.ToString();
    }

    public static bool TryImport(
        string csv,
        CountryWorldMapData world,
        CountryRosterData roster,
        CountryDevEnemyFormationStore store,
        out int updatedCount,
        out string error)
    {
        updatedCount = 0;
        error = "";
        if (world == null || roster == null || store == null)
        {
            error = "必要なデータが未設定";
            return false;
        }
        if (string.IsNullOrWhiteSpace(csv))
        {
            error = "CSVが空";
            return false;
        }

        string cleaned = csv[0] == '\uFEFF' ? csv.Substring(1) : csv;
        List<List<string>> rows;
        try
        {
            rows = ParseRows(cleaned);
        }
        catch (FormatException ex)
        {
            error = ex.Message;
            return false;
        }

        if (rows.Count < 2)
        {
            error = "データ行がない";
            return false;
        }

        var headerMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < rows[0].Count; i++)
        {
            string col = rows[0][i].Trim();
            if (!string.IsNullOrEmpty(col) && !headerMap.ContainsKey(col))
                headerMap[col] = i;
        }
        foreach (string required in ExpectedColumns)
        {
            if (!headerMap.ContainsKey(required))
            {
                error = $"必須列「{required}」が不足";
                return false;
            }
        }

        var pending = new List<(int RegionIndex, CountryDevEnemyFormation.RegionFormation Formation)>();
        var seen = new HashSet<int>();
        for (int r = 1; r < rows.Count; r++)
        {
            var row = rows[r];
            int lineNumber = r + 1;
            string Cell(string name)
            {
                int idx = headerMap[name];
                return idx < row.Count ? row[idx].Trim() : "";
            }

            string regionKey = Cell("region_id");
            if (string.IsNullOrEmpty(regionKey)) regionKey = Cell("region_name");
            int regionIndex = CountryDevEnemyFormation.FindRegionIndexByKey(world, regionKey);
            if (regionIndex < 0)
            {
                error = $"{lineNumber}行目: 不明な領地「{regionKey}」";
                return false;
            }
            if (regionIndex == world.HomeRegion)
            {
                error = $"{lineNumber}行目: 自国領地「{world.Regions[regionIndex].Name}」は設定対象外";
                return false;
            }
            if (!seen.Add(regionIndex))
            {
                error = $"{lineNumber}行目: 領地「{CountryDevEnemyFormation.RegionLabel(world, regionIndex)}」が重複";
                return false;
            }

            if (!int.TryParse(Cell("fixed_count"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int fixedCount) ||
                fixedCount < CountryDevEnemyFormation.MinFixedSlots || fixedCount > CountryDevEnemyFormation.MaxFixedSlots)
            {
                error = $"{lineNumber}行目: fixed_count は 2 または 3 を指定";
                return false;
            }

            var formation = CountryDevEnemyFormation.DefaultRegionFormation(world, roster, regionIndex);
            formation.FixedCount = fixedCount;
            for (int slot = 0; slot < CountryDevEnemyFormation.MaxFixedSlots; slot++)
            {
                string wCell = Cell($"slot{slot + 1}_weapon");
                string pCell = Cell($"slot{slot + 1}_personality");
                bool required = slot < fixedCount;
                if (!required && string.IsNullOrEmpty(wCell) && string.IsNullOrEmpty(pCell))
                    continue;
                if (string.IsNullOrEmpty(wCell))
                {
                    error = $"{lineNumber}行目: 固定枠{slot + 1}の武器が空";
                    return false;
                }
                var weapon = CountryDevEnemyFormation.FindWeaponByIdOrName(roster, wCell);
                if (weapon == null)
                {
                    error = $"{lineNumber}行目: 不明な武器「{wCell}」";
                    return false;
                }
                if (string.IsNullOrEmpty(pCell) || !CountryDevEnemyFormation.TryParsePersonality(pCell, out var personality))
                {
                    error = $"{lineNumber}行目: 不明な性格「{pCell}」";
                    return false;
                }
                formation.FixedSlots[slot] = new CountryDevEnemyFormation.UnitSpec(weapon.Id, personality);
            }
            pending.Add((regionIndex, formation));
        }

        store.ApplyBatch(world, roster, pending);
        updatedCount = pending.Count;
        return true;
    }

    private static string WeaponName(CountryRosterData roster, string weaponId)
    {
        var weapon = CountryDevEnemyFormation.ResolveWeapon(roster, weaponId);
        return weapon != null ? weapon.Name : weaponId ?? "";
    }

    private static void AppendRow(StringBuilder sb, params string[] fields)
    {
        for (int i = 0; i < fields.Length; i++)
        {
            if (i > 0) sb.Append(',');
            string value = fields[i] ?? "";
            if (value.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0)
                sb.Append('"').Append(value.Replace("\"", "\"\"")).Append('"');
            else
                sb.Append(value);
        }
        sb.Append('\n');
    }

    private static List<List<string>> ParseRows(string text)
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var cell = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"')
                    {
                        cell.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    cell.Append(c);
                }
            }
            else if (c == '"')
            {
                if (cell.Length > 0) throw new FormatException("CSVの引用符位置が不正");
                inQuotes = true;
            }
            else if (c == ',')
            {
                row.Add(cell.ToString());
                cell.Clear();
            }
            else if (c == '\r' || c == '\n')
            {
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                row.Add(cell.ToString());
                cell.Clear();
                if (row.Any(v => !string.IsNullOrWhiteSpace(v))) rows.Add(row);
                row = new List<string>();
            }
            else
            {
                cell.Append(c);
            }
        }

        if (inQuotes) throw new FormatException("CSVの引用符が閉じられていない");
        if (cell.Length > 0 || row.Count > 0)
        {
            row.Add(cell.ToString());
            if (row.Any(v => !string.IsNullOrWhiteSpace(v))) rows.Add(row);
        }
        return rows;
    }
}
