using System;
using UnityEngine;

// 街を歩く1人の見た目。戦闘キャラの見た目を使い、持ち物だけを切り替える。
public sealed class CountryTownsperson : MonoBehaviour
{
    [SerializeField] private GameObject[] _swords = Array.Empty<GameObject>();

    public void Arm(bool sword)
    {
        foreach (var item in _swords) item.SetActive(sword);
    }
}
