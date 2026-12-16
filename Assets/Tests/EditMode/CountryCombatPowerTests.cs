using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class CountryCombatPowerTests
{
    private CountryRosterData _data;
    private CountryRoster _roster;

    [SetUp]
    public void SetUp()
    {
        _data = ScriptableObject.CreateInstance<CountryRosterData>();
        _data.Skills = CombatSkillCatalog.CreateDefaultRuntimeCatalog();
        _data.Soldiers = Enumerable.Range(0, 4).Select(i => new CountrySoldierDefinition {
            Id = $"s{i}", Name = $"Soldier {i}", MaxCP = 100,
            InitialStats = new CountrySoldierStats { HP = 120, STR = 30, INT = 30, FAI = 30, AGI = 30 },
            InitialWeaponId = i == 3 ? "outsider" : null
        }).ToArray();
        _data.Weapons = new[] {
            Weapon("sword", WeaponKind.Sword, new CountrySoldierStats { STR = 15 }),
            Weapon("wand", WeaponKind.Wand, new CountrySoldierStats { INT = 15 }),
            Weapon("shield", WeaponKind.Shield, new CountrySoldierStats { HP = 60 }),
            Weapon("outsider", WeaponKind.Sword, new CountrySoldierStats { STR = 50 })
        };
        _data.Schools = new CountrySchoolDefinition[0];
        _roster = new CountryRoster(_data, new CountryDate(0, 1, 1));
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var skill in _data.Skills.Definitions) Object.DestroyImmediate(skill);
        Object.DestroyImmediate(_data.Skills); Object.DestroyImmediate(_data);
    }

    private static CountryWeaponDefinition Weapon(string id, WeaponKind kind, CountrySoldierStats bonus) =>
        new() { Id = id, Name = id, Kind = kind, Bonus = bonus };

    [Test]
    public void HpCountsAsOneQuarterOfOtherStatsAndCountsOnlyUsedStats()
    {
        Assert.That(
            CountryCombatPower.Of(new CountrySoldierStats { HP = 40 }, WeaponKind.Sword),
            Is.EqualTo(CountryCombatPower.Of(new CountrySoldierStats { AGI = 10 }, WeaponKind.Sword)));
        var mixed = new CountrySoldierStats { HP = 120, STR = 30, INT = 50, FAI = 70, AGI = 30 };
        Assert.That(CountryCombatPower.Of(mixed, WeaponKind.Sword), Is.EqualTo(90));
        Assert.That(CountryCombatPower.Of(mixed, WeaponKind.Wand), Is.EqualTo(110));
        Assert.That(CountryCombatPower.Of(mixed, WeaponKind.Rosary), Is.EqualTo(130));
        Assert.That(CountryCombatPower.Of(mixed, WeaponKind.Unarmed), Is.Zero);
        Assert.That(CountryCombatPower.Of(_roster, 0, -1), Is.Zero);
    }

    [Test]
    public void EnemyBaseMatchesTheCombatCharacterUsedInBattle()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Combat/CombatCharacter.prefab");
        var health = new SerializedObject(prefab.GetComponentInChildren<CombatHealth>(true));
        var character = new SerializedObject(prefab.GetComponentInChildren<Character>(true));
        var expected = CountryCombatPower.EnemyBase;
        Assert.That(health.FindProperty("_maxHP").intValue, Is.EqualTo(expected.HP));
        Assert.That(character.FindProperty("_baseSTR").intValue, Is.EqualTo(expected.STR));
        Assert.That(character.FindProperty("_baseINT").intValue, Is.EqualTo(expected.INT));
        Assert.That(character.FindProperty("_baseFAI").intValue, Is.EqualTo(expected.FAI));
        Assert.That(character.FindProperty("_baseAGI").intValue, Is.EqualTo(expected.AGI));
    }

    [Test]
    public void WeaponDefaultsMatchTheBattleWeapons()
    {
        foreach (var kind in new[] { WeaponKind.Sword, WeaponKind.Shield, WeaponKind.Wand, WeaponKind.Grimoire, WeaponKind.Bible, WeaponKind.Rosary })
        {
            var config = ScriptableObject.CreateInstance<WeaponConfig>();
            config.ApplyKindDefaults(kind);
            var weapon = config.CreateWeapon();
            Assert.That(weapon.ScalingStat, Is.EqualTo(WeaponConfig.ScalingStat(kind)), kind.ToString());
            Assert.That(weapon.PrimaryStatBonus, Is.EqualTo(WeaponConfig.DefaultPrimaryBonus(kind)), kind.ToString());
            Object.DestroyImmediate(config);
        }
    }

    [Test]
    public void EnemyStatsIncludeWeaponBonusBeforeScalingAndRoundDown()
    {
        var sword = CountryCombatPower.Enemy(0, 150);
        Assert.That(sword.HP, Is.EqualTo(180));
        Assert.That(sword.STR, Is.EqualTo((30 + WeaponConfig.DefaultPrimaryBonus(WeaponKind.Sword)) * 3 / 2));
        Assert.That(CountryCombatPower.Enemy(0, 101).AGI, Is.EqualTo(30));
        int expectedFive = Enumerable.Range(0, CountryBattle.MaxEnemies)
            .Sum(i => CountryCombatPower.Of(CountryCombatPower.Enemy(i, 100), CountryBattle.EnemyWeapon(i)));
        Assert.That(CountryCombatPower.Enemies(100), Is.EqualTo(expectedFive));
    }

    [Test]
    public void AutoEquipUsesOnlyFreeWeaponsAndFollowsLearnedSkills()
    {
        _roster.Soldiers[1].Learn(SkillId.Wand_ArcaneBlast);
        int changes = CountryCombatPower.AutoEquip(_roster, new[] { 0, 1 });

        Assert.That(changes, Is.EqualTo(2));
        Assert.That(_roster.Weapon(_roster.EquippedWeapon(1)).Kind, Is.EqualTo(WeaponKind.Wand));
        Assert.That(_roster.EquippedWeapon(0), Is.Not.EqualTo(-1));
        Assert.That(_roster.WeaponOwner(3), Is.EqualTo(3), "編成外の兵士の武器は使わない");
        Assert.That(CountryCombatPower.AutoEquip(_roster, new[] { 0, 1 }), Is.Zero);
    }
}
