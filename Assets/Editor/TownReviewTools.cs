// 一時的な確認用メニュー。確認後に削除する。
using System.Linq;
using UnityEditor;
using UnityEngine;

static class TownReviewTools
{
    [MenuItem("Tools/Town Review/Reimport Town")]
    static void Reimport()
    {
        AssetDatabase.ImportAsset("Assets/Models/Kingdom/CityV2/TownLayout.townlayout", ImportAssetOptions.ForceUpdate);
        var ground = AssetDatabase.LoadAllAssetsAtPath("Assets/Models/Kingdom/CityV2/TownLayout.townlayout").OfType<Material>()
            .FirstOrDefault(m => m.HasProperty("_Splat"));
        Debug.Log("Town ground splat " + (ground == null ? "missing" : ground.GetTexture("_Splat")?.name + " / " + ground.GetTexture("_EarthMap")?.name));
    }

    static void Shot(float x, float z, float distance)
    {
        var view = Object.FindAnyObjectByType<CountryComparisonView>();
        var cam = view.viewCamera.transform;
        cam.position = view.centers[1] + new Vector3(x, 0, z) - cam.forward * distance;
        cam.GetComponent<CountryCameraController>()?.SyncStateFromTransform();
    }

    [MenuItem("Tools/Town Review/1 Initial")] static void Initial() => Object.FindAnyObjectByType<CountryComparisonView>().ShowInitialView();
    [MenuItem("Tools/Town Review/2 Overview")] static void Overview() => Shot(5, 62, 105);
    [MenuItem("Tools/Town Review/3 ChurchYard")] static void ChurchYard() => Shot(-12, 36, 24);
    [MenuItem("Tools/Town Review/4 Fountain")] static void Fountain() => Shot(20, 58, 24);
    [MenuItem("Tools/Town Review/5 CobbleClose")] static void CobbleClose() => Shot(-2, -18, 9);
    [MenuItem("Tools/Town Review/6 CobbleMid")] static void CobbleMid() => Shot(0, 30, 40);
    [MenuItem("Tools/Town Review/B Lot")] static void Lot() => Shot(0, -40, 10);
    [MenuItem("Tools/Town Review/7 GrassClose")] static void GrassClose() => Shot(-75, 90.5f, 9);
    [MenuItem("Tools/Town Review/8 GrassClose2")] static void GrassClose2() => Shot(38, 30.5f, 9);
    [MenuItem("Tools/Town Review/9 GrassMid")] static void GrassMid() => Shot(-60, 70, 30);
    [MenuItem("Tools/Town Review/C ChurchFront")] static void ChurchFront() => Shot(-30, 27, 16);
    [MenuItem("Tools/Town Review/A Castle")] static void Castle() => Shot(0, 104, 30);
}
