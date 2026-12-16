using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class CountryBattleTests
{
    private CountryWorldMapData _world;
    private CountryRosterData _data;
    private CountryRoster _roster;

    [SetUp]
    public void SetUp()
    {
        _world = ScriptableObject.CreateInstance<CountryWorldMapData>();
        _world.Regions = new[] { new CountryWorldRegion { Name = "領地" }, new CountryWorldRegion { Name = "遠方" } };
        _data = ScriptableObject.CreateInstance<CountryRosterData>();
        _data.Soldiers = new[] { new CountrySoldierDefinition { Id = "soldier", Name = "兵士" } };
        _data.Weapons = new[] { new CountryWeaponDefinition { Id = "sword", Kind = WeaponKind.Sword } };
        _data.Schools = new[] { new CountrySchoolDefinition {
            FirstSkills = new[] { SkillId.Sword_QuickSlash, SkillId.None, SkillId.Sword_StrongSlash },
            SecondSkills = new[] { SkillId.Shield_ShoulderGuard, SkillId.Sword_QuickSlash, SkillId.Shield_Taunt }
        } };
        _roster = new CountryRoster(_data, new CountryDate(0, 1, 1));
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(_data);
        Object.DestroyImmediate(_world);
    }

    [Test]
    public void ExpeditionEnemyIsFixedPerRegionAndUnlocksSchoolSkillsWithoutEmptyOrRepeatedSkills()
    {
        Assert.That(Battle(0).EnemyStatPercent, Is.EqualTo(100));
        Assert.That(Battle(0).EnemySkills, Is.EquivalentTo(CountryRoster.BasicSkills));
        _world.Regions[1].EnemyPercent = 140;
        _world.Regions[1].EnemySkillLevel = 1;
        var near = Battle(1);
        Assert.That(near.EnemyStatPercent, Is.EqualTo(140));
        Assert.That(near.EnemySkills, Has.Member(SkillId.Sword_QuickSlash));
        Assert.That(near.EnemySkills, Has.Member(SkillId.Shield_ShoulderGuard));
        Assert.That(near.EnemySkills, Has.No.Member(SkillId.Sword_StrongSlash));
        _world.Regions[1].EnemySkillLevel = 3;
        var later = Battle(1).EnemySkills;
        Assert.That(later, Has.Member(SkillId.Sword_StrongSlash));
        Assert.That(later, Has.No.Member(SkillId.None));
        Assert.That(later, Is.Unique);
    }

    [Test]
    public void DefenseEnemyFollowsNationalPowerWithinTheConfiguredRange()
    {
        int basePower = _world.DefenseBasePower;
        Assert.That(Battle(0, basePower).EnemyStatPercent, Is.EqualTo(100));
        Assert.That(Battle(0, basePower * 3 / 2).EnemyStatPercent, Is.EqualTo(150));
        Assert.That(Battle(0, 0).EnemyStatPercent, Is.EqualTo(_world.DefenseMinPercent));
        Assert.That(Battle(0, int.MaxValue).EnemyStatPercent, Is.EqualTo(_world.DefenseMaxPercent));
        Assert.That(Battle(0, basePower).ScaleEnemyStat(7), Is.EqualTo(7));
        Assert.That(Battle(0, basePower).EnemySkills, Has.Count.GreaterThan(CountryRoster.BasicSkills.Count));
    }

    [Test]
    public void BattleKeepsItsEnemyStrengthWhenSettingsOrSchoolSkillsChange()
    {
        _world.Regions[0].EnemySkillLevel = 1;
        var battle = Battle(0);
        int statPercent = battle.EnemyStatPercent;
        var skills = battle.EnemySkills.ToArray();
        _world.Regions[0].EnemyPercent = 300;
        _world.Regions[0].EnemySkillLevel = 0;
        _data.Schools[0].FirstSkills[0] = SkillId.None;
        Assert.That(battle.EnemyStatPercent, Is.EqualTo(statPercent));
        Assert.That(battle.EnemySkills, Is.EqualTo(skills));
    }

    [Test]
    public void ResolvedBattleReportsCpAndDurabilityLossAndTheRevivalOfAKnockedOutSoldier()
    {
        _roster.TryEquip(0, 0);
        var day = new CountryDate(0, 1, 10);
        var first = Battle(0, consume: day);
        Assert.That(first.Aftermaths, Is.Empty);
        first.Resolve(true);
        var report = first.Aftermaths.Single();
        Assert.That((report.CPBefore, report.CP, report.DurabilityBefore, report.Durability), Is.EqualTo((100, 40, 5, 4)));
        Assert.That(report.RevivalDue, Is.Null);
        first.Resolve(true);
        Assert.That(first.Aftermaths.Single().CP, Is.EqualTo(40));

        var second = Battle(0, consume: day);
        second.Resolve(false);
        report = second.Aftermaths.Single();
        Assert.That((report.CPBefore, report.CP), Is.EqualTo((40, 0)));
        Assert.That(report.RevivalDue, Is.EqualTo(day.AddMonths(1)));
        Assert.That(report.LosesTraining, Is.False);
    }

    [Test]
    public void ResultPanelLabelsWeaponDurabilityOnSingleLineWithoutOverlappingBar()
    {
        _roster.TryEquip(0, 0);
        var battle = Battle(0, consume: new CountryDate(0, 1, 10));
        battle.Resolve(true);

        var font = UnityEditor.AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>("Assets/Fonts/Noto_Sans_JP/static/NotoSansJP-Regular SDF.asset");
        var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
        var rt = RenderTexture.GetTemporary(2532, 1170, 24);
        var camGo = new GameObject("Result test cam", typeof(Camera));
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(camGo, scene);
        var cam = camGo.GetComponent<Camera>(); cam.scene = scene; cam.targetTexture = rt;
        var host = new GameObject("ResultCanvas", typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler));
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(host, scene);
        var canvas = host.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam;
        var scaler = host.GetComponent<UnityEngine.UI.CanvasScaler>();
        scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        try
        {
            var panel = new CombatCountryResultPanel(host.transform, font, font.material);
            panel.Show(null, battle, true);
            Canvas.ForceUpdateCanvases();
            cam.Render();

            var captions = host.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true)
                .Where(label => label.name == "Caption").ToArray();
            Assert.That(captions.Select(label => label.text), Has.No.Member("耐久"));
            var durability = captions.Single(label => label.text == "武器耐久");
            Assert.That(durability.textInfo.lineCount, Is.EqualTo(1));

            var pip = host.GetComponentsInChildren<UnityEngine.UI.Image>(true)
                .First(image => image.name == "Pip").rectTransform;
            Assert.That(durability.rectTransform.offsetMax.x, Is.LessThan(pip.offsetMin.x));
        }
        finally
        {
            UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
            RenderTexture.ReleaseTemporary(rt);
        }
    }

    [Test]
    public void ResultPanelShowsCharacterDamageEvenWhenMagicStoneOrHealingIsHigher()
    {
        _roster.TryEquip(0, 0);
        var battle = Battle(0, consume: new CountryDate(0, 1, 10));
        battle.Resolve(true);

        var font = UnityEditor.AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>("Assets/Fonts/Noto_Sans_JP/static/NotoSansJP-Regular SDF.asset");
        var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
        var rt = RenderTexture.GetTemporary(2532, 1170, 24);
        var camGo = new GameObject("Result feat cam", typeof(Camera));
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(camGo, scene);
        var cam = camGo.GetComponent<Camera>(); cam.scene = scene; cam.targetTexture = rt;
        var host = new GameObject("ResultFeatCanvas", typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler));
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(host, scene);
        var canvas = host.GetComponent<Canvas>(); canvas.renderMode = UnityEngine.RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam;
        var scaler = host.GetComponent<UnityEngine.UI.CanvasScaler>();
        scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        try
        {
            var panel = new CombatCountryResultPanel(host.transform, font, font.material);
            var allies = new CombatBattleTeamResult(CombatTeam.Ally, 1, 1, 120, 0, 0, 0, 500, 100, 100, new[] {
                new CombatBattleCharacterResult("兵士", "標準", "剣Ⅰ", true, 120, 500, 0, 0, 1, 0)
            });
            var enemies = new CombatBattleTeamResult(CombatTeam.Enemy, 0, 0, 0, 0, 0, 0, 0, 0, 100, System.Array.Empty<CombatBattleCharacterResult>());
            panel.Show(new CombatBattleResult(CombatBattleState.Victory, 12f, allies, enemies), battle, true);
            Canvas.ForceUpdateCanvases();
            cam.Render();

            var feat = host.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true)
                .Single(label => label.name == "Feat");
            Assert.That(feat.text, Does.Contain("撃破").And.Contain("キャラ与ダメ").And.Contain("120").And.Contain("魔石へ").And.Contain("500"));
            Assert.That(feat.textInfo.lineCount, Is.EqualTo(1));

            Object.DestroyImmediate(host.transform.Find("CountryResult").gameObject);
            panel = new CombatCountryResultPanel(host.transform, font, font.material);
            var healAllies = new CombatBattleTeamResult(CombatTeam.Ally, 1, 1, 80, 0, 240, 0, 0, 100, 100, new[] {
                new CombatBattleCharacterResult("兵士", "標準", "剣Ⅰ", true, 80, 0, 0, 240, 0, 0)
            });
            panel.Show(new CombatBattleResult(CombatBattleState.Victory, 12f, healAllies, enemies), battle, true);
            Canvas.ForceUpdateCanvases();
            cam.Render();
            feat = host.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true).Single(label => label.name == "Feat");
            Assert.That(feat.text, Does.Contain("キャラ与ダメ").And.Contain("80").And.Contain("回復").And.Contain("240"));
            Assert.That(feat.textInfo.lineCount, Is.EqualTo(1));
        }
        finally
        {
            UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
            RenderTexture.ReleaseTemporary(rt);
        }
    }

    [Test]
    public void ResultPanel_RendersStandaloneBattleUsingCountryCardLayout()
    {
        var font = UnityEditor.AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>("Assets/Fonts/Noto_Sans_JP/static/NotoSansJP-Regular SDF.asset");
        var tex = new Texture2D(16, 16);
        var weaponSprite = Sprite.Create(tex, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f));
        var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
        var rt = RenderTexture.GetTemporary(2532, 1170, 24);
        var camGo = new GameObject("Standalone result cam", typeof(Camera));
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(camGo, scene);
        var cam = camGo.GetComponent<Camera>(); cam.scene = scene; cam.targetTexture = rt;
        var host = new GameObject("StandaloneResultCanvas", typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler));
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(host, scene);
        var canvas = host.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam;
        var scaler = host.GetComponent<UnityEngine.UI.CanvasScaler>();
        scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        try
        {
            var panel = new CombatCountryResultPanel(host.transform, font, font.material);
            var allies = new CombatBattleTeamResult(CombatTeam.Ally, 1, 1, 90, 40, 25, 0, 150, 300, 500, new[] {
                new CombatBattleCharacterResult(
                    "テスト兵", "標準", "ロザリオ", true, 90, 150, 40, 25, 1, 0,
                    CombatBattleSupportSummary.Empty, System.Array.Empty<CombatBattleStatusEffectResult>(), WeaponKind.Rosary)
            });
            var enemies = new CombatBattleTeamResult(CombatTeam.Enemy, 1, 0, 40, 90, 0, 0, 200, 0, 500, System.Array.Empty<CombatBattleCharacterResult>());
            panel.Show(new CombatBattleResult(CombatBattleState.Victory, 32f, allies, enemies), null, true,
                kind => kind == WeaponKind.Rosary ? weaponSprite : null);
            Canvas.ForceUpdateCanvases();
            cam.Render();

            var weapon = host.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true).Single(label => label.name == "Weapon");
            Assert.That(weapon.text, Is.EqualTo("ロザリオ"));
            var meta = host.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true).Single(label => label.name == "Meta");
            Assert.That(meta.text, Does.Contain("標準").And.Contain("40"));
            Assert.That(meta.textInfo.lineCount, Is.EqualTo(1));
            var portrait = host.transform.Find("CountryResult/Cards/Viewport/Content/Soldier/Body/Portrait/Clip/Icon")
                .GetComponent<UnityEngine.UI.Image>();
            Assert.That(portrait.sprite, Is.SameAs(weaponSprite));
        }
        finally
        {
            UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
            RenderTexture.ReleaseTemporary(rt);
            Object.DestroyImmediate(weaponSprite);
            Object.DestroyImmediate(tex);
        }
    }

    [Test]
    public void ResultPanel_SixCharMvpNameDoesNotOverlapMvpBadge()
    {
        var font = UnityEditor.AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>("Assets/Fonts/Noto_Sans_JP/static/NotoSansJP-Regular SDF.asset");
        var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
        var rt = RenderTexture.GetTemporary(2532, 1170, 24);
        var camGo = new GameObject("MVP name cam", typeof(Camera));
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(camGo, scene);
        var cam = camGo.GetComponent<Camera>(); cam.scene = scene; cam.targetTexture = rt;
        var host = new GameObject("MvpNameCanvas", typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler));
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(host, scene);
        var canvas = host.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam;
        var scaler = host.GetComponent<UnityEngine.UI.CanvasScaler>();
        scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        try
        {
            var panel = new CombatCountryResultPanel(host.transform, font, font.material);
            var allies = new CombatBattleTeamResult(CombatTeam.Ally, 1, 1, 300, 0, 0, 0, 100, 200, 500, new[] {
                new CombatBattleCharacterResult(
                    "イングリッド", "標準", "剣Ⅰ", true, 300, 100, 0, 0, 1, 0,
                    CombatBattleSupportSummary.Empty, System.Array.Empty<CombatBattleStatusEffectResult>(), WeaponKind.Sword)
            });
            var enemies = new CombatBattleTeamResult(CombatTeam.Enemy, 0, 0, 0, 0, 0, 0, 0, 0, 500, System.Array.Empty<CombatBattleCharacterResult>());
            panel.Show(new CombatBattleResult(CombatBattleState.Victory, 15f, allies, enemies), null, true);
            Canvas.ForceUpdateCanvases();
            cam.Render();

            var body = host.transform.Find("CountryResult/Cards/Viewport/Content/Soldier/Body");
            var nameText = body.Find("Name").GetComponent<TMPro.TextMeshProUGUI>();
            var mvpRect = (RectTransform)body.Find("Mvp");
            nameText.ForceMeshUpdate(true);
            var nameCorners = new Vector3[4];
            var mvpCorners = new Vector3[4];
            nameText.rectTransform.GetWorldCorners(nameCorners);
            mvpRect.GetWorldCorners(mvpCorners);
            Assert.That(nameCorners[2].x, Is.LessThanOrEqualTo(mvpCorners[0].x + 0.01f));
            Assert.That(nameText.isTextTruncated, Is.False);
        }
        finally
        {
            UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
            RenderTexture.ReleaseTemporary(rt);
        }
    }

    [Test]
    public void ResultPanel_SupportsAndGuardReflectInMvpAndFeatSingleLine()
    {
        var blank = new CombatBattleCharacterResult("兵A", "標準", "剣Ⅰ", true, 0, 0, 0, 0, 0, 0);
        var guard = new CombatBattleCharacterResult(
            "兵B", "標準", "盾Ⅰ", true, 0, 0, 10, 0, 0, 0,
            CombatBattleSupportSummary.Empty, System.Array.Empty<CombatBattleStatusEffectResult>(), WeaponKind.Shield, damagePrevented: 300);
        var support = new CombatBattleCharacterResult(
            "兵C", "標準", "杖Ⅰ", true, 0, 0, 0, 0, 0, 0,
            new CombatBattleSupportSummary(2, 2, 10f, 1, 1, 5f), System.Array.Empty<CombatBattleStatusEffectResult>(), WeaponKind.Wand);

        Assert.That(CombatBattleResultView.MvpIndex(new[] { blank, guard, support }), Is.EqualTo(1));
        Assert.That(CombatBattleResultView.MvpIndex(new[] { blank, support }), Is.EqualTo(1));

        var font = UnityEditor.AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>("Assets/Fonts/Noto_Sans_JP/static/NotoSansJP-Regular SDF.asset");
        var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
        var rt = RenderTexture.GetTemporary(2532, 1170, 24);
        var camGo = new GameObject("Feat support cam", typeof(Camera));
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(camGo, scene);
        var cam = camGo.GetComponent<Camera>(); cam.scene = scene; cam.targetTexture = rt;
        var host = new GameObject("FeatSupportCanvas", typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler));
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(host, scene);
        var canvas = host.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam;
        var scaler = host.GetComponent<UnityEngine.UI.CanvasScaler>();
        scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        try
        {
            var panel = new CombatCountryResultPanel(host.transform, font, font.material);
            var allies = new CombatBattleTeamResult(CombatTeam.Ally, 2, 2, 0, 10, 0, 300, 0, 500, 500, new[] { guard, support });
            var enemies = new CombatBattleTeamResult(CombatTeam.Enemy, 0, 0, 0, 0, 0, 0, 0, 0, 500, System.Array.Empty<CombatBattleCharacterResult>());
            panel.Show(new CombatBattleResult(CombatBattleState.Victory, 15f, allies, enemies), null, true);
            Canvas.ForceUpdateCanvases();
            cam.Render();

            var feats = host.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true)
                .Where(label => label.name == "Feat").ToArray();
            Assert.That(feats.Length, Is.EqualTo(2));
            Assert.That(feats[0].text, Does.Contain("防御").And.Contain("300"));
            Assert.That(feats[0].textInfo.lineCount, Is.EqualTo(1));
            Assert.That(feats[1].text, Does.Contain("支援").And.Contain("3"));
            Assert.That(feats[1].textInfo.lineCount, Is.EqualTo(1));
        }
        finally
        {
            UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
            RenderTexture.ReleaseTemporary(rt);
        }
    }

    private CountryBattle Battle(int region, int? defensePower = null, CountryDate? consume = null) => new(_roster, _world, region,
        new[] { 0 }, new[] { 0 }, _ =>
        {
            if (consume is { } day) _roster.ConsumeBattleCP(new[] { 0 }, 60, day);
            return true;
        }, defensePower);
}
