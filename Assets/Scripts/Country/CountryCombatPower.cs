using System;
using System.Collections.Generic;
using System.Linq;

public static class CountryCombatPower
{
    // 戦闘シーンの敵（CombatCharacter.prefab）の基準値。CountryCombatPowerTestsでPrefabと照合する。
    public static readonly CountrySoldierStats EnemyBase = new() { HP = 120, STR = 30, INT = 30, FAI = 30, AGI = 30 };
    public const int SkillScore = 15;

    public static int Of(CountrySoldierStats stats, WeaponKind kind)
    {
        if (kind == WeaponKind.Unarmed) return 0;
        int scaling = WeaponConfig.ScalingStat(kind) switch {
            CombatStat.INT => stats.INT,
            CombatStat.FAI => stats.FAI,
            _ => stats.STR
        };
        return (int)Math.Round(stats.HP / 4f + scaling + stats.AGI, MidpointRounding.AwayFromZero);
    }

    public static int Of(CountryRoster roster, int soldier, int weapon) =>
        roster.IsUsableWeapon(weapon) ? Of(roster.BattleStats(soldier, weapon), roster.Weapon(weapon).Kind) : 0;

    public static int Allies(CountryRoster roster, IEnumerable<int> members) =>
        members.Sum(id => Of(roster, id, roster.EquippedWeapon(id)));

    public static CountrySoldierStats Enemy(int index, int percent)
    {
        var kind = CountryBattle.EnemyWeapon(index);
        var stats = EnemyBase;
        int bonus = WeaponConfig.DefaultPrimaryBonus(kind);
        switch (WeaponConfig.ScalingStat(kind))
        {
            case CombatStat.INT: stats.INT += bonus; break;
            case CombatStat.FAI: stats.FAI += bonus; break;
            default: stats.STR += bonus; break;
        }
        return new CountrySoldierStats {
            HP = Scale(stats.HP), STR = Scale(stats.STR), INT = Scale(stats.INT), FAI = Scale(stats.FAI), AGI = Scale(stats.AGI)
        };
        int Scale(int value) => (int)((long)value * percent / 100);
    }

    public static int Enemies(int percent) =>
        Enumerable.Range(0, CountryBattle.MaxEnemies).Sum(i => Of(Enemy(i, percent), CountryBattle.EnemyWeapon(i)));

    // 装備の適性。使う能力だけの戦力に、その武器で伸びる能力と習得済みの技を上乗せする。
    public static int Fitness(CountryRoster roster, int soldier, int weapon)
    {
        var stats = roster.BattleStats(soldier, weapon);
        if (!roster.IsUsableWeapon(weapon)) return 0;
        var kind = roster.Weapon(weapon).Kind;
        int scaling = WeaponConfig.ScalingStat(kind) switch {
            CombatStat.INT => stats.INT, CombatStat.FAI => stats.FAI, _ => stats.STR
        };
        var skills = roster.Data.Skills;
        int learned = skills == null ? 0 : roster.Soldiers[soldier].Learned.Count(id =>
            skills.TryGetDefinition(id, out var skill) && skill.RequiredWeaponKind == kind);
        return Of(stats, kind) + scaling + SkillScore * learned;
    }

    public static int Recommended(CountryRoster roster, int soldier) => FreeWeapons(roster)
        .Append(roster.EquippedWeapon(soldier)).Where(roster.IsUsableWeapon)
        .OrderByDescending(weapon => Fitness(roster, soldier, weapon)).DefaultIfEmpty(-1).First();

    // 未装備の武器だけを使い、適性の合計が増える付け替えを大きい順に行う。
    public static int AutoEquip(CountryRoster roster, IReadOnlyList<int> members)
    {
        int changes = 0;
        while (true)
        {
            int bestSoldier = -1, bestWeapon = -1, bestGain = 0;
            foreach (int soldier in members)
            {
                if (roster.Soldiers[soldier].Expedition != null) continue;
                int current = Fitness(roster, soldier, roster.EquippedWeapon(soldier));
                foreach (int weapon in FreeWeapons(roster))
                {
                    int gain = Fitness(roster, soldier, weapon) - current;
                    if (gain > bestGain) (bestSoldier, bestWeapon, bestGain) = (soldier, weapon, gain);
                }
            }
            if (bestSoldier < 0 || !roster.TryEquip(bestSoldier, bestWeapon)) return changes;
            changes++;
        }
    }

    private static IEnumerable<int> FreeWeapons(CountryRoster roster) =>
        Enumerable.Range(0, roster.WeaponCount).Where(id => roster.IsUsableWeapon(id) && roster.WeaponOwner(id) < 0);
}
