using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed class CountryDevEnemyTestBattle
{
    public readonly struct Participant
    {
        public readonly string Name;
        public readonly string WeaponName;
        public readonly WeaponKind Weapon;
        public readonly CountrySoldierStats Stats;
        public readonly CombatAiPersonalityKind Personality;
        public readonly IReadOnlyList<SkillId> Skills;
        public readonly bool IsRandom;

        internal Participant(string name, CountryDevEnemyFormation.ComputedUnit unit)
        {
            Name = name;
            WeaponName = unit.Weapon.Name;
            Weapon = unit.Weapon.Kind;
            Stats = unit.StatsBeforePersonality;
            Personality = unit.Personality;
            Skills = unit.Skills;
            IsRandom = unit.IsRandom;
        }
    }

    public static CountryDevEnemyTestBattle Active { get; private set; }
    public static bool PendingReopenEditor { get; private set; }
    public static string LastRegionId { get; private set; }

    public string RegionId { get; }
    public string RegionName { get; }
    public int TrainingLevel { get; }
    public int TimeLimitSeconds { get; }
    public IReadOnlyList<Participant> Allies { get; }
    public IReadOnlyList<Participant> Enemies { get; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic() => ClearForTests();

    private CountryDevEnemyTestBattle(
        string regionId,
        string regionName,
        int trainingLevel,
        int timeLimitSeconds,
        IReadOnlyList<Participant> allies,
        IReadOnlyList<Participant> enemies)
    {
        RegionId = regionId;
        RegionName = regionName;
        TrainingLevel = trainingLevel;
        TimeLimitSeconds = timeLimitSeconds;
        Allies = allies;
        Enemies = enemies;
    }

    public static CountryDevEnemyTestBattle Create(
        CountryWorldMapData world,
        CountryRosterData roster,
        int regionIndex,
        CountryDevEnemyFormation.RegionFormation formation,
        IReadOnlyList<CountryDevEnemyFormation.UnitSpec> allies,
        System.Random random = null)
    {
        if (world == null) throw new ArgumentNullException(nameof(world));
        if (roster == null) throw new ArgumentNullException(nameof(roster));
        if (regionIndex < 0 || regionIndex >= world.Regions.Length || regionIndex == world.HomeRegion)
            throw new ArgumentOutOfRangeException(nameof(regionIndex));
        if (allies == null || allies.Count < CountryDevEnemyFormation.MinAllyCount)
            throw new ArgumentException("At least one ally is required.", nameof(allies));

        var rng = random ?? new System.Random();
        var region = world.Regions[regionIndex];
        int level = CountryDevEnemyFormation.TrainingLevel(world, regionIndex);
        int fixedCount = Math.Clamp(formation.FixedCount, CountryDevEnemyFormation.MinFixedSlots, CountryDevEnemyFormation.MaxFixedSlots);
        var randomPool = CountryDevEnemyFormation.RandomWeaponPool(roster, level);
        var personalities = CombatAiPersonalityProfile.BuiltInKinds;

        var enemyList = new List<Participant>(CountryDevEnemyFormation.PartySize);
        for (int i = 0; i < CountryDevEnemyFormation.PartySize; i++)
        {
            if (i < fixedCount)
            {
                var spec = formation.FixedSlots[i];
                var unit = CountryDevEnemyFormation.BuildComputedUnit(roster, spec.WeaponId, spec.Personality, level, isRandom: false);
                enemyList.Add(new Participant($"敵{i + 1} 固定", unit));
            }
            else
            {
                var weapon = randomPool[rng.Next(randomPool.Length)];
                var personality = personalities[rng.Next(personalities.Length)];
                var unit = CountryDevEnemyFormation.BuildComputedUnit(roster, weapon.Id, personality, level, isRandom: true);
                enemyList.Add(new Participant($"敵{i + 1} 抽選", unit));
            }
        }

        var allyList = new List<Participant>(allies.Count);
        int allyCount = Math.Min(allies.Count, CountryDevEnemyFormation.MaxAllyCount);
        for (int i = 0; i < allyCount; i++)
        {
            var spec = allies[i];
            var unit = CountryDevEnemyFormation.BuildComputedUnit(roster, spec.WeaponId, spec.Personality, level, isRandom: false);
            allyList.Add(new Participant($"味方{i + 1}", unit));
        }

        return new CountryDevEnemyTestBattle(
            region.Id,
            CountryDevEnemyFormation.RegionLabel(world, regionIndex),
            level,
            Math.Max(1, world.BattleTimeLimitSeconds),
            Array.AsReadOnly(allyList.ToArray()),
            Array.AsReadOnly(enemyList.ToArray()));
    }

    public static bool TryStart(CountryDevEnemyTestBattle battle)
    {
        if (battle == null || PlayDataManager.Instance?.Battle != null || PlaytestSceneNavigation.IsLoading)
            return false;
        if (!PlaytestSceneNavigation.TryOpenCountryBattle())
            return false;
        Active = battle;
        LastRegionId = battle.RegionId;
        PendingReopenEditor = false;
        return true;
    }

    public static void MarkReturnToEditor()
    {
        if (Active != null) LastRegionId = Active.RegionId;
        Active = null;
        PendingReopenEditor = true;
    }

    public static bool ConsumeReopenEditor(out string regionId)
    {
        regionId = LastRegionId;
        if (!PendingReopenEditor) return false;
        PendingReopenEditor = false;
        return true;
    }

    public static void ClearForTests()
    {
        Active = null;
        PendingReopenEditor = false;
        LastRegionId = null;
    }
}
