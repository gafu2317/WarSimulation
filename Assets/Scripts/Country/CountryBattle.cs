using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed class CountryBattle
{
    public readonly struct Soldier
    {
        public readonly string Name;
        public readonly string WeaponName;
        public readonly WeaponKind Weapon;
        public readonly CountrySoldierStats Stats;
        public readonly CombatAiPersonalityKind Personality;
        public readonly IReadOnlyList<SkillId> Skills;
        public readonly Sprite Icon, WeaponImage;

        internal Soldier(CountrySoldierDefinition soldier, CountryWeaponDefinition weapon, CountrySoldierStats stats,
            CombatAiPersonalityKind personality, IReadOnlyList<SkillId> skills)
        {
            Name = soldier.Name; Icon = soldier.Icon; WeaponName = weapon.Name; Weapon = weapon.Kind; WeaponImage = weapon.Image;
            Stats = stats; Personality = personality; Skills = skills;
        }
    }

    public readonly struct Aftermath
    {
        public readonly int CPBefore, CP, MaxCP, DurabilityBefore, Durability, MaxDurability;
        public readonly CountryDate? RevivalDue;
        public readonly bool LosesTraining, LostReservation;

        internal Aftermath(int cpBefore, int cp, int maxCP, int durabilityBefore, int durability, int maxDurability,
            CountryDate? revivalDue, bool losesTraining, bool lostReservation)
        {
            CPBefore = cpBefore; CP = cp; MaxCP = maxCP;
            DurabilityBefore = durabilityBefore; Durability = durability; MaxDurability = maxDurability;
            RevivalDue = revivalDue; LosesTraining = losesTraining; LostReservation = lostReservation;
        }
    }

    public const int MaxEnemies = 5;
    public static WeaponKind EnemyWeapon(int index) => (WeaponKind)(index + 1);

    private readonly Func<bool, bool> _resolve;
    private readonly CountryRoster _roster;
    private readonly int[] _members, _weapons;
    public string Region { get; }
    public bool IsDefense { get; }
    public bool Resolved { get; private set; }
    public bool Won { get; private set; }
    public CountryDate? ReturnDate { get; }
    public IReadOnlyList<Aftermath> Aftermaths { get; private set; } = Array.Empty<Aftermath>();
    public IReadOnlyList<Soldier> Soldiers { get; }
    public int EnemyStatPercent { get; }
    private readonly int _reward;
    public int Reward => Won ? _reward : 0;
    public Sprite RewardIcon { get; }
    internal int TimeLimitSeconds { get; }
    public IReadOnlyList<SkillId> EnemySkills { get; }

    internal CountryBattle(CountryRoster roster, CountryWorldMapData world, int region,
        IReadOnlyList<int> members, IReadOnlyList<int> weapons, Func<bool, bool> resolve, int? defensePower = null,
        CountryDate? returnDate = null)
    {
        _roster = roster; _members = members.ToArray(); _weapons = weapons.ToArray(); ReturnDate = returnDate;
        Region = world.Regions[region].Name;
        IsDefense = defensePower.HasValue;
        TimeLimitSeconds = world.BattleTimeLimitSeconds;
        _resolve = resolve;
        EnemyStatPercent = IsDefense ? world.DefensePercent(defensePower.Value) : world.Regions[region].EnemyPercent;
        _reward = IsDefense ? 0 : world.Reward(region);
        RewardIcon = world.TreasuryIcon;
        int skillLevel = IsDefense ? world.DefenseSkillLevel : world.Regions[region].EnemySkillLevel;
        EnemySkills = Array.AsReadOnly(CountryRoster.BasicSkills.Concat(roster.Data.Schools.SelectMany(school =>
            school.FirstSkills.Take(skillLevel).Concat(school.SecondSkills.Take(skillLevel))))
            .Where(skill => skill != SkillId.None).Distinct().ToArray());
        Soldiers = Array.AsReadOnly(members.Select((id, i) => new Soldier(roster.Data.Soldiers[id],
            roster.Weapon(weapons[i]), roster.Stats(id, weapons[i]), roster.Soldiers[id].Personality,
            Array.AsReadOnly(roster.Soldiers[id].Learned.ToArray()))).ToArray());
    }

    internal int ScaleEnemyStat(int value) => (int)((long)value * EnemyStatPercent / 100);

    internal void Resolve(bool won)
    {
        if (Resolved) return;
        var before = _members.Select((id, i) => (CP: _roster.Soldiers[id].CP, Durability: Durability(i), Reserved: _roster.Soldiers[id].Training != null)).ToArray();
        Resolved = _resolve(won);
        if (!Resolved) return;
        Won = won;
        Aftermaths = Array.AsReadOnly(_members.Select((id, i) =>
        {
            var soldier = _roster.Soldiers[id];
            bool down = soldier.CP == 0 && before[i].CP > 0;
            bool trained = Enumerable.Range(0, _roster.Data.Schools.Length).Any(school => soldier.BestSchoolLevel(school) > 0)
                || soldier.Learned.Except(CountryRoster.BasicSkills).Any();
            return new Aftermath(before[i].CP, soldier.CP, _roster.MaxCP(id), before[i].Durability, Durability(i),
                _weapons[i] < 0 ? 0 : _roster.Weapon(_weapons[i]).MaxDurability,
                down ? soldier.RevivalDue : null, down && trained, down && before[i].Reserved);
        }).ToArray());
    }

    private int Durability(int member) => _weapons[member] < 0 ? 0 : _roster.Durability(_weapons[member]);
}
