using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

[CreateAssetMenu(
    fileName = "WeaponConfig",
    menuName = "WarSimulation/Combat/Weapon Config")]
public sealed class WeaponConfig : ScriptableObject
{
    [SerializeField] private WeaponKind _kind = WeaponKind.Sword;

    [Header("Combat")]
    [SerializeField, Min(0.1f)] private float _range = 2f;
    [SerializeField, Min(0.01f)] private float _cooldownSeconds = 1f;
    [FormerlySerializedAs("_basePower")]
    [SerializeField, Min(0)] private int _primaryStatBonus = 12;

    [Header("Granted Skills")]
    [SerializeField] private SkillId[] _grantedSkillIds = System.Array.Empty<SkillId>();

    public WeaponKind Kind => _kind;
    public float Range => _range;
    public float CooldownSeconds => _cooldownSeconds;
    public int PrimaryStatBonus => _primaryStatBonus;
    public IReadOnlyList<SkillId> GrantedSkillIds => _grantedSkillIds;

    public WeaponBase CreateWeapon()
    {
        IReadOnlyList<SkillId> grantedSkillIds = _grantedSkillIds;
        return _kind switch
        {
            WeaponKind.Sword => new Sword(
                _range,
                _cooldownSeconds,
                _primaryStatBonus,
                grantedSkillIds),
            WeaponKind.Shield => new Shield(
                _range,
                _cooldownSeconds,
                _primaryStatBonus,
                grantedSkillIds),
            WeaponKind.Wand => new Wand(
                _range,
                _cooldownSeconds,
                _primaryStatBonus,
                grantedSkillIds),
            WeaponKind.Grimoire => new Grimoire(
                _range,
                _cooldownSeconds,
                _primaryStatBonus,
                grantedSkillIds),
            WeaponKind.Bible => new Bible(
                _range,
                _cooldownSeconds,
                _primaryStatBonus,
                grantedSkillIds),
            WeaponKind.Rosary => new Rosary(
                _range,
                _cooldownSeconds,
                _primaryStatBonus,
                grantedSkillIds),
            WeaponKind.Unarmed => WeaponBase.Unarmed,
            _ => WeaponBase.Unarmed,
        };
    }

    private void OnValidate()
    {
        if (_range < 0.1f) _range = 0.1f;
        if (_cooldownSeconds < 0.01f) _cooldownSeconds = 0.01f;
        if (_primaryStatBonus < 0) _primaryStatBonus = 0;
    }

    private void Reset()
    {
        ApplyKindDefaults(_kind);
    }

    public static int DefaultPrimaryBonus(WeaponKind kind) => kind switch
    {
        WeaponKind.Sword => 12, WeaponKind.Shield => 6, WeaponKind.Wand => 10,
        WeaponKind.Grimoire => 14, WeaponKind.Bible => 10, WeaponKind.Rosary => 8, _ => 4
    };

    public static CombatStat ScalingStat(WeaponKind kind) => kind switch
    {
        WeaponKind.Wand or WeaponKind.Grimoire => CombatStat.INT,
        WeaponKind.Bible or WeaponKind.Rosary => CombatStat.FAI,
        _ => CombatStat.STR
    };

    public void ApplyKindDefaults(WeaponKind kind)
    {
        _kind = kind;
        _primaryStatBonus = DefaultPrimaryBonus(kind);
        switch (kind)
        {
            case WeaponKind.Sword:
                _range = 2f;
                _cooldownSeconds = 0.9f;
                break;
            case WeaponKind.Shield:
                _range = 1.8f;
                _cooldownSeconds = 1.3f;
                break;
            case WeaponKind.Wand:
                _range = 20f;
                _cooldownSeconds = 1.4f;
                break;
            case WeaponKind.Grimoire:
                _range = 30f;
                _cooldownSeconds = 2f;
                break;
            case WeaponKind.Bible:
                _range = 30f;
                _cooldownSeconds = 1.6f;
                break;
            case WeaponKind.Rosary:
                _range = 15f;
                _cooldownSeconds = 1.2f;
                break;
            default:
                _range = 1.5f;
                _cooldownSeconds = 1.2f;
                break;
        }
    }
}
