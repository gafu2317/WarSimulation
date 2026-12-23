using System;
using UnityEngine;

// 街を歩く1人の見た目。戦闘キャラの見た目を使い、持ち物だけを切り替える。
public sealed class CountryTownsperson : MonoBehaviour
{
    private const float MaxStretch = 2.5f;

    [SerializeField] private GameObject[] _swords = Array.Empty<GameObject>();
    private Transform _camera;

    private void Start() => _camera = Camera.main.transform;

    // 絵をカメラへ倒すと頭が後ろの壁に刺さるため、立てたまま見下ろしで縮む分だけ縦に伸ばす。
    private void LateUpdate()
    {
        var toCamera = _camera.position - transform.position;
        float across = new Vector2(toCamera.x, toCamera.z).magnitude;
        transform.localScale = new Vector3(1, Mathf.Min(MaxStretch, toCamera.magnitude / across), 1);
    }

    public void Arm(bool sword)
    {
        foreach (var item in _swords) item.SetActive(sword);
    }
}
