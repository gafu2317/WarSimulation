using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class CountryDevEnemyFormationTests
{
    private CountryWorldMapData _world;
    private CountryRosterData _roster;

    [SetUp]
    public void SetUp()
    {
        _world = AssetDatabase.LoadAssetAtPath<CountryWorldMapData>("Assets/Data/Country/CountryWorldMap.asset");
        _roster = AssetDatabase.LoadAssetAtPath<CountryRosterData>("Assets/Data/Country/CountryRosterExample.asset");
        Assert.That(_world, Is.Not.Null);
        Assert.That(_roster, Is.Not.Null);
    }

    [TearDown]
    public void TearDown()
    {
        CountryDevEnemyTestBattle.ClearForTests();
    }

    [Test]
    public void TrainingLevelFollowsDistanceFromHomeAcrossAllTwentyFourRegions()
    {
        var sorted = CountryDevEnemyFormation.SortedRegionIndices(_world);
        Assert.That(sorted.Length, Is.EqualTo(24));
        Assert.That(sorted, Has.No.Member(_world.HomeRegion));
        Assert.That(CountryDevEnemyFormation.TrainingLevel(_world, _world.HomeRegion), Is.Zero);

        int prevDays = -1;
        int prevLevel = -1;
        foreach (int idx in sorted)
        {
            int days = _world.TravelDays(idx);
            int level = CountryDevEnemyFormation.TrainingLevel(_world, idx);
            Assert.That(days, Is.GreaterThanOrEqualTo(prevDays));
            Assert.That(level, Is.InRange(0, 5));
            Assert.That(level, Is.GreaterThanOrEqualTo(prevLevel));
            prevDays = days;
            prevLevel = level;
        }

        int nearest = sorted[0];
        int farthest = sorted[^1];
        Assert.That(CountryDevEnemyFormation.TrainingLevel(_world, nearest), Is.Zero);
        Assert.That(CountryDevEnemyFormation.TrainingLevel(_world, farthest), Is.EqualTo(5));
        Assert.That(_world.Regions[farthest].Name, Is.EqualTo("南端領"));
    }

    [Test]
    public void RegionLabelsShowNationDistanceRankCapitalAndDaysWithoutTerritorySuffix()
    {
        var descriptors = CountryDevEnemyFormation.GetRegionDescriptors(_world);
        Assert.That(descriptors.Count, Is.EqualTo(24));

        var labels = new HashSet<string>();
        int capitalCount = 0;
        foreach (var d in descriptors)
        {
            Assert.That(labels.Add(d.Label), Is.True, $"Duplicate label: {d.Label}");
            Assert.That(d.Label, Does.Not.Contain("領"), d.Label);
            Assert.That(d.Label, Does.StartWith(d.NationShortName + " "), d.Label);
            Assert.That(d.Label, Does.Contain($"{d.DistanceBand}{d.NationDistanceRank}"), d.Label);
            Assert.That(d.Label, Does.EndWith($"（{d.TravelDays}日）"), d.Label);
            if (d.IsCapital)
            {
                capitalCount++;
                Assert.That(d.Label, Does.Contain("・首都"), d.Label);
            }
            Assert.That(CountryDevEnemyFormation.FindRegionIndexByKey(_world, d.RegionId), Is.EqualTo(d.RegionIndex));
            Assert.That(CountryDevEnemyFormation.FindRegionIndexByKey(_world, d.Label), Is.EqualTo(d.RegionIndex));
            Assert.That(CountryDevEnemyFormation.FindRegionIndexByKey(_world, d.OriginalName), Is.EqualTo(d.RegionIndex));
        }

        Assert.That(capitalCount, Is.EqualTo(3));
        var farthest = descriptors[^1];
        Assert.That(farthest.Label, Is.EqualTo("エルム 遠8（30日）"));
        // World map asset names stay untouched.
        Assert.That(_world.Regions[farthest.RegionIndex].Name, Is.EqualTo("南端領"));
    }

    [Test]
    public void WeaponAndPersonalityRichTextColorsPositiveGreenAndNegativeRed()
    {
        string gainHex = ColorUtility.ToHtmlStringRGB(CountryUiKit.Gain);
        string lossHex = ColorUtility.ToHtmlStringRGB(CountryUiKit.Loss);

        string sword1 = CountryDevEnemyFormation.FormatWeaponBonusRichText(_roster, "weapon-1-1");
        Assert.That(sword1, Does.Contain($"<color=#{gainHex}>STR+15</color>"));
        Assert.That(sword1, Does.Not.Contain(lossHex));

        string swordBeta = CountryDevEnemyFormation.FormatWeaponBonusRichText(_roster, "weapon-6-1");
        Assert.That(swordBeta, Does.Contain($"<color=#{gainHex}>STR+50</color>"));
        Assert.That(swordBeta, Does.Contain($"<color=#{lossHex}>AGI-10</color>"));

        string swordZeta = CountryDevEnemyFormation.FormatWeaponBonusRichText(_roster, "weapon-10-1");
        Assert.That(swordZeta, Does.Contain($"<color=#{lossHex}>HP-40</color>"));
        Assert.That(swordZeta, Does.Contain($"<color=#{gainHex}>STR+50</color>"));

        string shieldZeta = CountryDevEnemyFormation.FormatWeaponBonusRichText(_roster, "weapon-10-2");
        Assert.That(shieldZeta, Does.Contain($"<color=#{gainHex}>HP+200</color>"));
        Assert.That(shieldZeta, Does.Contain($"<color=#{lossHex}>STR-10</color>"));

        Assert.That(CountryDevEnemyFormation.FormatWeaponBonusRichText(default), Does.Contain("補正なし"));
        Assert.That(CountryDevEnemyFormation.PersonalitySummaryRichText(CombatAiPersonalityKind.AttentionSeeker),
            Does.Contain($"<color=#{gainHex}>全能力+10%</color>"));
        Assert.That(CountryDevEnemyFormation.PersonalitySummaryRichText(CombatAiPersonalityKind.Gatekeeper),
            Does.Contain($"<color=#{gainHex}>HP+20%</color>"));
        Assert.That(CountryDevEnemyFormation.PersonalitySummaryRichText(CombatAiPersonalityKind.Cunning),
            Does.Contain($"<color=#{gainHex}>AGI+20%</color>"));
        Assert.That(CountryDevEnemyFormation.PersonalitySummaryRichText(CombatAiPersonalityKind.Reckless),
            Does.Contain($"<color=#{lossHex}>AGI-20%</color>"));
    }

    [Test]
    public void UnitRadarSeriesUsesThreeLayersAndMatchesCachedCalculations()
    {
        float scale = CountryDevEnemyFormation.RadarScale(_roster, 5);
        Assert.That(scale, Is.GreaterThanOrEqualTo(100f));

        var series = CountryDevEnemyFormation.BuildUnitRadarSeries(_roster, "weapon-6-1", CombatAiPersonalityKind.Neutral, 5, scale);
        Assert.That(series.Length, Is.EqualTo(3));
        Assert.That(series[0].InnerValues, Is.Null);
        Assert.That(series[1].InnerValues, Is.EqualTo(series[0].Values));
        Assert.That(series[2].InnerValues, Is.EqualTo(series[1].Values));
        // 剣β has STR+50 and AGI-10, so final AGI (index 4) must drop below trained AGI.
        Assert.That(series[2].Values[1], Is.GreaterThan(series[1].Values[1]));
        Assert.That(series[2].Values[4], Is.LessThan(series[1].Values[4]));
        Assert.That(series[2].NegativeFill.r, Is.EqualTo(CountryUiKit.Loss.r).Within(.01f));

        // Verify cached AverageRandomEnemyPower matches explicit average across pool × 12 personalities.
        for (int level = 0; level <= 5; level++)
        {
            var pool = CountryDevEnemyFormation.RandomWeaponPool(_roster, level);
            long total = 0;
            int count = 0;
            foreach (var w in pool)
                foreach (var p in CombatAiPersonalityProfile.BuiltInKinds)
                {
                    total += CountryDevEnemyFormation.BuildComputedUnit(_roster, w.Id, p, level, true).Power;
                    count++;
                }
            int expected = (int)Math.Round(total / (double)count, MidpointRounding.AwayFromZero);
            Assert.That(CountryDevEnemyFormation.AverageRandomEnemyPower(_roster, level), Is.EqualTo(expected), $"Lv.{level}");
        }
    }

    [Test]
    public void ComputedUnitMatchesRosterStatAndSkillCalculation()
    {
        var weapon = _roster.Weapons.First(w => w.Kind == WeaponKind.Sword && w.Tier == 3);
        var school = CountryDevEnemyFormation.FindSchoolForWeapon(_roster, WeaponKind.Sword);
        Assert.That(school, Is.Not.Null);
        Assert.That(school.Name, Is.EqualTo("戦士学校"));

        var unit = CountryDevEnemyFormation.BuildComputedUnit(_roster, weapon.Id, CombatAiPersonalityKind.Gatekeeper, 3);
        var expectedBefore = CountryDevEnemyFormation.BaseStats.Grown(school.BonusAt(3)) + weapon.Bonus;
        Assert.That(unit.StatsBeforePersonality, Is.EqualTo(expectedBefore));
        Assert.That(unit.BattleStats.HP, Is.EqualTo(CombatAiPersonalityProfile.ApplyStatMultiplier(expectedBefore.HP, 1.2f)));
        Assert.That(unit.BattleStats.STR, Is.EqualTo(expectedBefore.STR));
        Assert.That(unit.Power, Is.EqualTo(CountryCombatPower.Of(unit.BattleStats, weapon.Kind)));

        var expectedSkills = CountryRoster.BasicSkills
            .Concat(school.FirstSkills.Take(3))
            .Where(s => s != SkillId.None)
            .Distinct()
            .ToArray();
        Assert.That(unit.Skills, Is.EqualTo(expectedSkills));
    }

    [Test]
    public void RandomEnemyPoolMatchesTrainingLevelAndBattleAlwaysHasFiveEnemies()
    {
        for (int level = 0; level <= 5; level++)
        {
            var pool = CountryDevEnemyFormation.RandomWeaponPool(_roster, level);
            Assert.That(pool, Is.Not.Empty);
            if (level <= 1) Assert.That(pool.All(w => w.Tier == 1), Is.True);
            else if (level <= 4) Assert.That(pool.All(w => w.Tier == level), Is.True);
            else Assert.That(pool.All(w => w.Tier >= 5), Is.True);
        }

        var store = new CountryDevEnemyFormationStore(usePlayerPrefs: false);
        int region = CountryDevEnemyFormation.SortedRegionIndices(_world)[^1];
        var formation = store.GetRegionFormation(_world, _roster, region);
        formation.FixedCount = 3;
        formation.FixedSlots[0] = new CountryDevEnemyFormation.UnitSpec("weapon-10-1", CombatAiPersonalityKind.BattleJunkie);
        formation.FixedSlots[1] = new CountryDevEnemyFormation.UnitSpec("weapon-6-3", CombatAiPersonalityKind.HighGround);
        formation.FixedSlots[2] = new CountryDevEnemyFormation.UnitSpec("weapon-4-6", CombatAiPersonalityKind.Devoted);
        var allies = CountryDevEnemyFormation.CreateAllyPreset(_roster, 5, CountryDevEnemyFormation.AllyPresetKind.Balanced5);

        var battle = CountryDevEnemyTestBattle.Create(_world, _roster, region, formation, allies, new System.Random(42));
        Assert.That(battle.RegionName, Is.EqualTo("エルム 遠8（30日）"));
        Assert.That(battle.TrainingLevel, Is.EqualTo(5));
        Assert.That(battle.Enemies.Count, Is.EqualTo(5));
        Assert.That(battle.Allies.Count, Is.EqualTo(5));
        Assert.That(battle.Enemies.Take(3).All(e => !e.IsRandom), Is.True);
        Assert.That(battle.Enemies.Skip(3).All(e => e.IsRandom), Is.True);
        Assert.That(battle.Enemies[0].WeaponName, Is.EqualTo("剣ζ"));
        Assert.That(battle.Enemies[0].Personality, Is.EqualTo(CombatAiPersonalityKind.BattleJunkie));
        Assert.That(battle.Enemies[2].Personality, Is.EqualTo(CombatAiPersonalityKind.Devoted));

        var tier5Ids = new HashSet<string>(CountryDevEnemyFormation.RandomWeaponPool(_roster, 5).Select(w => w.Name));
        foreach (var randomEnemy in battle.Enemies.Skip(3))
            Assert.That(tier5Ids.Contains(randomEnemy.WeaponName), Is.True, randomEnemy.WeaponName);
    }

    [Test]
    public void AllyPresetsUseTrainingLevelTierWeapons()
    {
        var balanced5 = CountryDevEnemyFormation.CreateAllyPreset(_roster, 2, CountryDevEnemyFormation.AllyPresetKind.Balanced5);
        Assert.That(balanced5.Length, Is.EqualTo(5));
        Assert.That(balanced5.All(u => CountryDevEnemyFormation.ResolveWeapon(_roster, u.WeaponId).Tier == 2), Is.True);
        Assert.That(balanced5.All(u => u.Personality == CombatAiPersonalityKind.Neutral), Is.True);

        var balanced3 = CountryDevEnemyFormation.CreateAllyPreset(_roster, 0, CountryDevEnemyFormation.AllyPresetKind.Balanced3);
        Assert.That(balanced3.Length, Is.EqualTo(3));
        Assert.That(balanced3.All(u => CountryDevEnemyFormation.ResolveWeapon(_roster, u.WeaponId).Tier == 1), Is.True);

        var frontline5 = CountryDevEnemyFormation.CreateAllyPreset(_roster, 4, CountryDevEnemyFormation.AllyPresetKind.Frontline5);
        Assert.That(frontline5.Length, Is.EqualTo(5));
        Assert.That(frontline5.All(u => CountryDevEnemyFormation.ResolveWeapon(_roster, u.WeaponId).Tier == 4), Is.True);
        Assert.That(frontline5[0].Personality, Is.EqualTo(CombatAiPersonalityKind.Gatekeeper));

        var caster5 = CountryDevEnemyFormation.CreateAllyPreset(_roster, 5, CountryDevEnemyFormation.AllyPresetKind.Caster5);
        Assert.That(caster5.Length, Is.EqualTo(5));
        Assert.That(caster5.All(u => CountryDevEnemyFormation.ResolveWeapon(_roster, u.WeaponId).Tier == 5), Is.True);
        Assert.That(caster5[2].Personality, Is.EqualTo(CombatAiPersonalityKind.Cunning));
    }

    [Test]
    public void CsvRoundTripSupportsNewLabelsLegacyNamesIdsAndCrlf()
    {
        var source = new CountryDevEnemyFormationStore(usePlayerPrefs: false);
        var sorted = CountryDevEnemyFormation.SortedRegionIndices(_world);
        int first = sorted[0];
        int last = sorted[^1];

        var firstFormation = source.GetRegionFormation(_world, _roster, first);
        firstFormation.FixedCount = 3;
        firstFormation.FixedSlots[0] = new CountryDevEnemyFormation.UnitSpec("weapon-5-1", CombatAiPersonalityKind.Gatekeeper);
        firstFormation.FixedSlots[1] = new CountryDevEnemyFormation.UnitSpec("weapon-3-3", CombatAiPersonalityKind.Cunning);
        firstFormation.FixedSlots[2] = new CountryDevEnemyFormation.UnitSpec("weapon-2-6", CombatAiPersonalityKind.Devoted);
        source.SetRegionFormation(_world, _roster, first, firstFormation);

        string exported = CountryDevEnemyFormationCsv.Export(_world, _roster, source);
        Assert.That(exported, Does.Contain("エルム 遠8（30日）"));
        Assert.That(exported, Does.Not.Contain("南端領"));

        var imported = new CountryDevEnemyFormationStore(usePlayerPrefs: false);
        bool ok = CountryDevEnemyFormationCsv.TryImport(exported.Replace("\n", "\r\n"), _world, _roster, imported, out int count, out string error);
        Assert.That(ok, Is.True, error);
        Assert.That(count, Is.EqualTo(24));

        var check = imported.GetRegionFormation(_world, _roster, first);
        Assert.That(check.FixedCount, Is.EqualTo(3));
        Assert.That(check.FixedSlots[0].WeaponId, Is.EqualTo("weapon-5-1"));
        Assert.That(check.FixedSlots[0].Personality, Is.EqualTo(CombatAiPersonalityKind.Gatekeeper));
        Assert.That(check.FixedSlots[2].WeaponId, Is.EqualTo("weapon-2-6"));

        // Backward compatible with legacy region name (南端領) and new label lookup without region_id.
        string custom = CountryDevEnemyFormationCsv.Header + "\n" +
            ",\"南端領\",999,99,2,weapon-10-1,BattleJunkie,聖書Ⅱ,寂しがり,,\n" +
            $",\"{CountryDevEnemyFormation.RegionLabel(_world, first)}\",0,0,2,剣α,陽キャ,盾α,門番,,\n";
        Assert.That(CountryDevEnemyFormationCsv.TryImport("\uFEFF" + custom, _world, _roster, imported, out count, out error), Is.True, error);
        Assert.That(count, Is.EqualTo(2));
        Assert.That(CountryDevEnemyFormation.TrainingLevel(_world, last), Is.EqualTo(5));
        var checkLast = imported.GetRegionFormation(_world, _roster, last);
        Assert.That(checkLast.FixedCount, Is.EqualTo(2));
        Assert.That(checkLast.FixedSlots[0].WeaponId, Is.EqualTo("weapon-10-1"));
        Assert.That(checkLast.FixedSlots[0].Personality, Is.EqualTo(CombatAiPersonalityKind.BattleJunkie));
        Assert.That(checkLast.FixedSlots[1].WeaponId, Is.EqualTo("weapon-2-5"));
        Assert.That(checkLast.FixedSlots[1].Personality, Is.EqualTo(CombatAiPersonalityKind.Lonely));
    }

    [Test]
    public void InvalidCsvFailsAtomicallyWithoutMutatingExistingData()
    {
        var store = new CountryDevEnemyFormationStore(usePlayerPrefs: false);
        int region = CountryDevEnemyFormation.SortedRegionIndices(_world)[0];
        var original = store.GetRegionFormation(_world, _roster, region);
        original.FixedCount = 3;
        original.FixedSlots[0] = new CountryDevEnemyFormation.UnitSpec("weapon-2-1", CombatAiPersonalityKind.Cunning);
        store.SetRegionFormation(_world, _roster, region, original);

        string[] badCsvs = {
            CountryDevEnemyFormationCsv.Header + "\nunknown-region,不明,10,0,2,剣Ⅰ,標準,杖Ⅰ,標準,,\n",
            CountryDevEnemyFormationCsv.Header + $"\n{_world.Regions[region].Id},test,10,0,4,剣Ⅰ,標準,杖Ⅰ,標準,盾Ⅰ,門番\n",
            CountryDevEnemyFormationCsv.Header + $"\n{_world.Regions[region].Id},test,10,0,2,剣Ⅰ,標準,存在しない武器,標準,,\n",
            CountryDevEnemyFormationCsv.Header + $"\n{_world.Regions[region].Id},test,10,0,2,剣Ⅰ,標準,,標準,,\n",
            CountryDevEnemyFormationCsv.Header + $"\n{_world.Regions[_world.HomeRegion].Id},王都領,0,0,2,剣Ⅰ,標準,杖Ⅰ,標準,,\n",
            CountryDevEnemyFormationCsv.Header + $"\n{_world.Regions[region].Id},a,10,0,2,剣Ⅰ,標準,杖Ⅰ,標準,,\n{_world.Regions[region].Id},b,10,0,2,剣Ⅰ,標準,杖Ⅰ,標準,,\n",
            CountryDevEnemyFormationCsv.Header + $"\n{_world.Regions[region].Id},\"unclosed,10,0,2,剣Ⅰ,標準,杖Ⅰ,標準,,\n",
        };

        foreach (string csv in badCsvs)
        {
            Assert.That(CountryDevEnemyFormationCsv.TryImport(csv, _world, _roster, store, out _, out string error), Is.False, csv);
            Assert.That(error, Is.Not.Empty);
            var after = store.GetRegionFormation(_world, _roster, region);
            Assert.That(after.FixedCount, Is.EqualTo(3));
            Assert.That(after.FixedSlots[0].WeaponId, Is.EqualTo("weapon-2-1"));
            Assert.That(after.FixedSlots[0].Personality, Is.EqualTo(CombatAiPersonalityKind.Cunning));
        }
    }

    [Test]
    public void DevEnemyFormationDoesNotTouchCampaignOrWorldAsset()
    {
        int[] beforePercents = _world.Regions.Select(r => r.EnemyPercent).ToArray();
        int[] beforeSkills = _world.Regions.Select(r => r.EnemySkillLevel).ToArray();
        var go = new GameObject("DevIsolationTest");
        try
        {
            var manager = go.AddComponent<PlayDataManager>();
            var date = go.AddComponent<DateManager>();
            var today = CountryDate.From(date);
            manager.GetOrCreateExpeditions(_world, _roster, today);
            manager.GetOrCreateDefense(_world, _roster, today);
            int beforeTreasury = manager.Treasury;
            int beforeCp = manager.Roster.Soldiers[0].CP;

            var store = new CountryDevEnemyFormationStore(usePlayerPrefs: false);
            int region = CountryDevEnemyFormation.SortedRegionIndices(_world)[0];
            var f = store.GetRegionFormation(_world, _roster, region);
            f.FixedCount = 3;
            store.SetRegionFormation(_world, _roster, region, f);
            var allies = CountryDevEnemyFormation.CreateAllyPreset(_roster, 0, CountryDevEnemyFormation.AllyPresetKind.Frontline5);
            var battle = CountryDevEnemyTestBattle.Create(_world, _roster, region, f, allies, new System.Random(1));

            Assert.That(battle.Enemies.Count, Is.EqualTo(5));
            Assert.That(manager.Battle, Is.Null);
            Assert.That(manager.Treasury, Is.EqualTo(beforeTreasury));
            Assert.That(manager.Roster.Soldiers[0].CP, Is.EqualTo(beforeCp));
            Assert.That(_world.Regions.Select(r => r.EnemyPercent).ToArray(), Is.EqualTo(beforePercents));
            Assert.That(_world.Regions.Select(r => r.EnemySkillLevel).ToArray(), Is.EqualTo(beforeSkills));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }

    [Test]
    public void SettingsFooterAndDevEnemyFormationViewFitSafeAreaAndPoolCards()
    {
        var size = new Vector2Int(2532, 1170);
        var safe = new Rect(141, 63, 2250, 1107);
        var scene = EditorSceneManager.NewPreviewScene();
        var rt = RenderTexture.GetTemporary(size.x, size.y, 24);
        var camGo = new GameObject("DevUiCam", typeof(Camera));
        SceneManager.MoveGameObjectToScene(camGo, scene);
        var cam = camGo.GetComponent<Camera>();
        cam.scene = scene; cam.targetTexture = rt; cam.aspect = (float)size.x / size.y;
        cam.transform.position = new Vector3(0, 0, -10);
        var stateGo = new GameObject("DevUiState");
        SceneManager.MoveGameObjectToScene(stateGo, scene);
        var date = stateGo.AddComponent<DateManager>();
        var resources = stateGo.AddComponent<PlayDataManager>();
        var prevDate = DateManager.Instance;
        var prevRes = PlayDataManager.Instance;
        bool hadPrefs = PlayerPrefs.HasKey(CountryDevEnemyFormationStore.PrefsKey);
        string savedPrefs = hadPrefs ? PlayerPrefs.GetString(CountryDevEnemyFormationStore.PrefsKey, "") : null;
        try
        {
            PlayerPrefs.DeleteKey(CountryDevEnemyFormationStore.PrefsKey);
            typeof(ManagerBase<DateManager>).GetProperty("Instance").SetValue(null, date);
            typeof(ManagerBase<PlayDataManager>).GetProperty("Instance").SetValue(null, resources);

            var hud = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Country/UI/CountryHud.prefab"));
            SceneManager.MoveGameObjectToScene(hud, scene);
            var canvas = hud.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 5f;
            var safeArea = hud.GetComponent<CountrySafeArea>();
            safeArea.Apply(safe, size);

            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var settings = hud.GetComponentInChildren<CountrySettingsPanel>(true);
            typeof(CountrySettingsPanel).GetMethod("Awake", flags).Invoke(settings, null);
            typeof(CountrySettingsPanel).GetMethod("Start", flags).Invoke(settings, null);
            settings.Open();
            Canvas.ForceUpdateCanvases();

            var corners = new Vector3[4];
            Rect BoundsOf(RectTransform rect)
            {
                rect.GetWorldCorners(corners);
                Vector2 min = RectTransformUtility.WorldToScreenPoint(cam, corners[0]);
                Vector2 max = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
                return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            }
            void AssertInside(Rect rect, string label)
            {
                Assert.That(rect.xMin, Is.GreaterThanOrEqualTo(safe.xMin - 1f), label + " xMin");
                Assert.That(rect.xMax, Is.LessThanOrEqualTo(safe.xMax + 1f), label + " xMax");
                Assert.That(rect.yMin, Is.GreaterThanOrEqualTo(safe.yMin - 1f), label + " yMin");
                Assert.That(rect.yMax, Is.LessThanOrEqualTo(safe.yMax + 1f), label + " yMax");
            }

            var footer = hud.transform.Find("Settings/Window/Panel/Footer");
            string[] buttonNames = { "Cancel", "Combat", "MonthEnd", "EnemyFormation" };
            var buttonRects = buttonNames.Select(n => BoundsOf((RectTransform)footer.Find(n))).ToArray();
            for (int i = 0; i < buttonRects.Length; i++)
            {
                AssertInside(buttonRects[i], buttonNames[i]);
                var tmp = footer.Find(buttonNames[i]).GetComponentInChildren<TextMeshProUGUI>(true);
                tmp.ForceMeshUpdate(true, true);
                Assert.That(tmp.isTextTruncated, Is.False, buttonNames[i] + " truncated");
                if (i > 0) Assert.That(buttonRects[i - 1].Overlaps(buttonRects[i]), Is.False, buttonNames[i - 1] + "/" + buttonNames[i] + " overlap");
            }

            settings.OpenEnemyFormation();
            safeArea.Apply(safe, size);
            Canvas.ForceUpdateCanvases();
            var view = settings.EnemyFormationView;
            Assert.That(view, Is.Not.Null);
            Assert.That(view.IsOpen, Is.True);
            var shell = view.transform.Find("Window/Shell");
            foreach (string child in new[] { "Header/TitleArea", "Header/Gauge", "Body/RegionList/NationTabs", "Body/RegionList", "Body/WorkArea/EnemyPane", "Body/WorkArea/AllyPane", "Footer" })
                AssertInside(BoundsOf((RectTransform)shell.Find(child)), child);
            foreach (string footerBtn in new[] { "Back", "Csv", "ResetRegion", "StartTestBattle" })
            {
                var r = (RectTransform)shell.Find("Footer/" + footerBtn);
                AssertInside(BoundsOf(r), "Footer/" + footerBtn);
                var tmp = r.GetComponentInChildren<TextMeshProUGUI>(true);
                tmp.ForceMeshUpdate(true, true);
                Assert.That(tmp.isTextTruncated, Is.False, footerBtn + " truncated");
            }

            // Nation filter shows only selected nation's 8 regions without destroying rows.
            view.SetNationFilter(3);
            Canvas.ForceUpdateCanvases();
            var regionContent = shell.Find("Body/RegionList/Scroll/Viewport/Content");
            int visibleRegions = Enumerable.Range(0, regionContent.childCount)
                .Count(i => regionContent.GetChild(i).gameObject.activeSelf);
            Assert.That(visibleRegions, Is.EqualTo(8));
            view.SetNationFilter(-1);

            // Pooled weapon sheet: switching tabs and reopening keeps card count strictly constant.
            int initialWeaponPool = view.WeaponCardPoolCount;
            Assert.That(initialWeaponPool, Is.EqualTo(_roster.Weapons.Length));
            view.OpenWeaponPicker(true, 0);
            foreach (WeaponKind kind in Enum.GetValues(typeof(WeaponKind)))
            {
                view.SelectWeaponFilter(kind);
                Canvas.ForceUpdateCanvases();
                Assert.That(view.WeaponCardPoolCount, Is.EqualTo(initialWeaponPool));
            }
            view.CloseModals();
            view.OpenWeaponPicker(false, 0);
            Assert.That(view.WeaponCardPoolCount, Is.EqualTo(initialWeaponPool));
            AssertInside(BoundsOf((RectTransform)shell.Find("WeaponSheet/Compare")), "WeaponSheet/Compare");
            view.CloseModals();

            // Pooled personality modal keeps all 12 cards constant across reopens.
            int initialPersPool = view.PersonalityCardPoolCount;
            Assert.That(initialPersPool, Is.EqualTo(CombatAiPersonalityProfile.BuiltInKinds.Length));
            view.OpenPersonalityPicker(true, 0);
            AssertInside(BoundsOf((RectTransform)shell.Find("PersonalityModal/Panel")), "PersonalityModal/Panel");
            view.CloseModals();
            view.OpenPersonalityPicker(false, 0);
            Assert.That(view.PersonalityCardPoolCount, Is.EqualTo(initialPersPool));
            view.CloseModals();

            // CSV modal fits cleanly inside safe area.
            view.OpenCsvModal();
            AssertInside(BoundsOf((RectTransform)shell.Find("CsvModal/Panel")), "CsvModal/Panel");
            view.CloseModals();

            // Boundary ally counts (1 and 26) do not break layout.
            var store = CountryDevEnemyFormationStore.Shared;
            store.SetAllies(CountryDevEnemyFormation.CreateAllyPreset(_roster, 0, CountryDevEnemyFormation.AllyPresetKind.Balanced3).Take(1).ToArray());
            view.SelectRegionByIndex(CountryDevEnemyFormation.SortedRegionIndices(_world)[0]);
            Canvas.ForceUpdateCanvases();
            var manyAllies = Enumerable.Range(0, 26)
                .Select(i => new CountryDevEnemyFormation.UnitSpec(
                    CountryDevEnemyFormation.DefaultWeaponIdForKind(_roster, (WeaponKind)(i % 6 + 1), 5),
                    CombatAiPersonalityKind.Neutral))
                .ToArray();
            store.SetAllies(manyAllies);
            view.SelectRegionByIndex(CountryDevEnemyFormation.SortedRegionIndices(_world)[^1]);
            Canvas.ForceUpdateCanvases();
            store.ResetAll(_world, _roster);

            settings.Close();
        }
        finally
        {
            if (hadPrefs) PlayerPrefs.SetString(CountryDevEnemyFormationStore.PrefsKey, savedPrefs);
            else PlayerPrefs.DeleteKey(CountryDevEnemyFormationStore.PrefsKey);
            PlayerPrefs.Save();
            typeof(ManagerBase<DateManager>).GetProperty("Instance").SetValue(null, prevDate);
            typeof(ManagerBase<PlayDataManager>).GetProperty("Instance").SetValue(null, prevRes);
            EditorSceneManager.ClosePreviewScene(scene);
            RenderTexture.ReleaseTemporary(rt);
        }
    }

    [Test]
    public void DevEnemyUiStringsHaveNoMissingFontGlyphs()
    {
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Fonts/Noto_Sans_JP/static/NotoSansJP-Regular SDF.asset");
        Assert.That(font, Is.Not.Null);

        var samples = new List<string>
        {
            "敵編成を設定", "敵編成（5人固定）", "固定2人", "固定3人",
            "テスト味方（訓練Lv.0連動）", "ランダム枠（戦闘ごとに自動抽選）",
            "敵4 抽選", "敵1 固定", "標準段階", "装備中", "この武器にする",
            "武器：段階 Ⅰ から抽選　性格：全12種から抽選　訓練Lv.0 適用",
            "日数・訓練Lvは領地ごとの距離で自動決定されるため読込時は無視",
            "CSV 入出力（全24領地）", "ファイル保存 / DL", "ファイル読込", "コピー",
            "入力欄から反映", "保存完了：", "ダウンロード開始：", "書き出し失敗：", "読み込み失敗：",
            "保存済みCSVが見つからないため入力欄へ貼り付けて反映する",
            "CSVテキストをクリップボードへコピーした",
            "コピーできなかった（入力欄から手動でコピーできる）",
            "CSVファイルを読み込めなかった",
            "24領地の敵編成を読み込んだ",
            "必須列", "重複", "引用符", "固定枠", "初期値へ戻した", "テスト戦闘を開始 ›",
            "戦場に入れなかった\n敵編成へ戻り、再試行できる",
            "敵編成へ戻る", "戦闘結果", "優勢", "互角", "劣勢", "戦力合計",
        };
        foreach (var d in CountryDevEnemyFormation.GetRegionDescriptors(_world)) samples.Add(d.Label);
        foreach (var w in _roster.Weapons) if (w != null) samples.Add(w.Name);
        foreach (var k in CombatAiPersonalityProfile.BuiltInKinds)
        {
            samples.Add(CombatAiPersonalityProfile.GetDisplayNameJapanese(k));
            samples.Add(CountryDevEnemyFormation.PersonalitySummaryRichText(k));
        }

        var missing = new SortedSet<char>();
        foreach (string s in samples)
        {
            if (string.IsNullOrEmpty(s)) continue;
            foreach (char c in s)
            {
                if (c < 0x20 || c == 0x7f || c == '\uFEFF') continue;
                if (!font.HasCharacter(c, true, false)) missing.Add(c);
            }
        }
        Assert.That(missing, Is.Empty, $"Missing glyphs: {new string(missing.ToArray())}");
    }

    [Test]
    public void DevEnemyFormationViewFitsPhoneAndWebGlSafeAreasWithoutClippingOrOverflow()
    {
        var cases = new[]
        {
            (Name: "Phone2532x1170", Size: new Vector2Int(2532, 1170), Safe: new Rect(141, 63, 2250, 1107)),
            (Name: "WebGL1920x1080", Size: new Vector2Int(1920, 1080),
                Safe: new Rect(1920f * 141f / 2532f, 1080f * 63f / 1170f, 1920f * 2250f / 2532f, 1080f * 1107f / 1170f)),
        };

        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var prevDate = DateManager.Instance;
        var prevRes = PlayDataManager.Instance;
        bool hadPrefs = PlayerPrefs.HasKey(CountryDevEnemyFormationStore.PrefsKey);
        string savedPrefs = hadPrefs ? PlayerPrefs.GetString(CountryDevEnemyFormationStore.PrefsKey, "") : null;

        try
        {
            foreach (var c in cases)
            {
                PlayerPrefs.DeleteKey(CountryDevEnemyFormationStore.PrefsKey);
                var scene = EditorSceneManager.NewPreviewScene();
                var rt = RenderTexture.GetTemporary(c.Size.x, c.Size.y, 24);
                var camGo = new GameObject("DevAuditCam", typeof(Camera));
                SceneManager.MoveGameObjectToScene(camGo, scene);
                var cam = camGo.GetComponent<Camera>();
                cam.scene = scene; cam.targetTexture = rt; cam.aspect = (float)c.Size.x / c.Size.y;
                cam.transform.position = new Vector3(0, 0, -10);
                var stateGo = new GameObject("DevAuditState");
                SceneManager.MoveGameObjectToScene(stateGo, scene);
                var date = stateGo.AddComponent<DateManager>();
                var resources = stateGo.AddComponent<PlayDataManager>();
                try
                {
                    typeof(ManagerBase<DateManager>).GetProperty("Instance").SetValue(null, date);
                    typeof(ManagerBase<PlayDataManager>).GetProperty("Instance").SetValue(null, resources);

                    var hud = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Country/UI/CountryHud.prefab"));
                    SceneManager.MoveGameObjectToScene(hud, scene);
                    var canvas = hud.GetComponent<Canvas>();
                    canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 5f;
                    var safeArea = hud.GetComponent<CountrySafeArea>();
                    safeArea.Apply(c.Safe, c.Size);

                    var settings = hud.GetComponentInChildren<CountrySettingsPanel>(true);
                    typeof(CountrySettingsPanel).GetMethod("Awake", flags).Invoke(settings, null);
                    typeof(CountrySettingsPanel).GetMethod("Start", flags).Invoke(settings, null);
                    settings.OpenEnemyFormation();
                    safeArea.Apply(c.Safe, c.Size);
                    Canvas.ForceUpdateCanvases();

                    var view = settings.EnemyFormationView;
                    var shell = view.transform.Find("Window/Shell");
                    var corners = new Vector3[4];
                    Rect BoundsOf(RectTransform rect)
                    {
                        rect.GetWorldCorners(corners);
                        Vector2 min = RectTransformUtility.WorldToScreenPoint(cam, corners[0]);
                        Vector2 max = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
                        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
                    }
                    void AssertTextsClean(Transform root, string stage)
                    {
                        foreach (var tmp in root.GetComponentsInChildren<TextMeshProUGUI>(false))
                        {
                            if (!tmp.enabled || string.IsNullOrEmpty(tmp.text)) continue;
                            if (tmp.GetComponentInParent<TMP_InputField>() != null) continue;
                            tmp.ForceMeshUpdate(true, true);
                            Assert.That(tmp.isTextTruncated, Is.False, $"{c.Name}/{stage} truncated: {tmp.name} '{tmp.text}'");
                            if (tmp.overflowMode != TextOverflowModes.Overflow)
                            {
                                float prefH = tmp.preferredHeight;
                                float rectH = tmp.rectTransform.rect.height;
                                Assert.That(prefH, Is.LessThanOrEqualTo(rectH + 2f),
                                    $"{c.Name}/{stage} vertical overflow: {tmp.name} '{tmp.text}' pref={prefH:F1} rect={rectH:F1}");
                            }
                        }
                    }

                    // Nation filter auto-selects a visible region when current selection is filtered out.
                    int firstNation = CountryDevEnemyFormation.GetRegionDescriptor(_world, view.SelectedRegionIndex).NationIndex;
                    int otherNation = CountryDevEnemyFormation.EnemyNationIndices(_world).First(n => n != firstNation);
                    view.SetNationFilter(otherNation);
                    Canvas.ForceUpdateCanvases();
                    var selectedDesc = CountryDevEnemyFormation.GetRegionDescriptor(_world, view.SelectedRegionIndex);
                    Assert.That(selectedDesc.NationIndex, Is.EqualTo(otherNation), $"{c.Name} nation filter auto-select");
                    view.SetNationFilter(-1);
                    Canvas.ForceUpdateCanvases();

                    AssertTextsClean(shell, "Main");

                    // Header VS weapon chips stay strictly on their own sides without overlapping VS.
                    var icons = shell.Find("Header/Gauge/Icons");
                    Rect vsRect = BoundsOf((RectTransform)icons.Find("VS"));
                    var allyIcons = icons.Find("Allies");
                    var enemyIcons = icons.Find("Enemies");
                    Rect allyRootRect = BoundsOf((RectTransform)allyIcons);
                    Rect enemyRootRect = BoundsOf((RectTransform)enemyIcons);
                    for (int i = 0; i < allyIcons.childCount; i++)
                    {
                        var chip = (RectTransform)allyIcons.GetChild(i);
                        if (!chip.gameObject.activeSelf) continue;
                        Rect r = BoundsOf(chip);
                        Assert.That(r.xMax, Is.LessThanOrEqualTo(vsRect.xMin + 1f), $"{c.Name} ally chip {chip.name} crossed VS");
                        Assert.That(r.xMin, Is.GreaterThanOrEqualTo(allyRootRect.xMin - 1f), $"{c.Name} ally chip {chip.name} xMin");
                        Assert.That(r.xMax, Is.LessThanOrEqualTo(allyRootRect.xMax + 1f), $"{c.Name} ally chip {chip.name} xMax");
                    }
                    for (int i = 0; i < enemyIcons.childCount; i++)
                    {
                        var chip = (RectTransform)enemyIcons.GetChild(i);
                        if (!chip.gameObject.activeSelf) continue;
                        Rect r = BoundsOf(chip);
                        Assert.That(r.xMin, Is.GreaterThanOrEqualTo(vsRect.xMax - 1f), $"{c.Name} enemy chip {chip.name} crossed VS");
                        Assert.That(r.xMax, Is.LessThanOrEqualTo(enemyRootRect.xMax + 1f), $"{c.Name} enemy chip {chip.name} xMax");
                    }

                    // Weapon sheet: every visible card fits strictly inside viewport width with no clipping.
                    view.OpenWeaponPicker(true, 0);
                    Canvas.ForceUpdateCanvases();
                    var weaponSheet = shell.Find("WeaponSheet");
                    AssertTextsClean(weaponSheet, "WeaponSheet");
                    var vp = (RectTransform)weaponSheet.Find("Content/Weapons/Viewport");
                    var grid = weaponSheet.Find("Content/Weapons/Viewport/Content/Grid");
                    Rect vpRect = BoundsOf(vp);
                    for (int i = 0; i < grid.childCount; i++)
                    {
                        var card = (RectTransform)grid.GetChild(i);
                        if (!card.gameObject.activeSelf) continue;
                        Rect cardRect = BoundsOf(card);
                        Assert.That(cardRect.xMin, Is.GreaterThanOrEqualTo(vpRect.xMin - 1f), $"{c.Name} weapon card {card.name} xMin");
                        Assert.That(cardRect.xMax, Is.LessThanOrEqualTo(vpRect.xMax + 1f), $"{c.Name} weapon card {card.name} xMax");
                    }
                    view.CloseModals();

                    view.OpenPersonalityPicker(true, 0);
                    Canvas.ForceUpdateCanvases();
                    AssertTextsClean(shell.Find("PersonalityModal"), "PersonalityModal");
                    view.CloseModals();

                    view.OpenCsvModal();
                    Canvas.ForceUpdateCanvases();
                    AssertTextsClean(shell.Find("CsvModal"), "CsvModal");
                    view.CloseModals();

                    settings.Close();
                }
                finally
                {
                    EditorSceneManager.ClosePreviewScene(scene);
                    RenderTexture.ReleaseTemporary(rt);
                }
            }
        }
        finally
        {
            if (hadPrefs) PlayerPrefs.SetString(CountryDevEnemyFormationStore.PrefsKey, savedPrefs);
            else PlayerPrefs.DeleteKey(CountryDevEnemyFormationStore.PrefsKey);
            PlayerPrefs.Save();
            typeof(ManagerBase<DateManager>).GetProperty("Instance").SetValue(null, prevDate);
            typeof(ManagerBase<PlayDataManager>).GetProperty("Instance").SetValue(null, prevRes);
        }
    }
}
