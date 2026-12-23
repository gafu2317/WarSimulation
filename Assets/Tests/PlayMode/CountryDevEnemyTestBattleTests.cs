using System.Collections;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using WarSimulation.Combat.Map;

public sealed class CountryDevEnemyTestBattleTests
{
    private CountryTestCheckpoint _checkpoint;
    private bool _hadDevPrefs;
    private string _savedDevPrefs;

    [SetUp]
    public void SetUp()
    {
        _checkpoint = new CountryTestCheckpoint();
        _hadDevPrefs = PlayerPrefs.HasKey(CountryDevEnemyFormationStore.PrefsKey);
        _savedDevPrefs = _hadDevPrefs ? PlayerPrefs.GetString(CountryDevEnemyFormationStore.PrefsKey, "") : null;
        CountryDevEnemyTestBattle.ClearForTests();
        PlayerPrefs.DeleteKey(CountryDevEnemyFormationStore.PrefsKey);
    }

    [TearDown]
    public void TearDown()
    {
        CountryDevEnemyTestBattle.ClearForTests();
        if (_hadDevPrefs) PlayerPrefs.SetString(CountryDevEnemyFormationStore.PrefsKey, _savedDevPrefs);
        else PlayerPrefs.DeleteKey(CountryDevEnemyFormationStore.PrefsKey);
        PlayerPrefs.Save();
        _checkpoint?.Dispose();
    }

    [UnityTest, Timeout(180000)]
    public IEnumerator DevEnemyTestBattleRunsWithoutAffectingCampaignAndReopensEditor()
    {
        yield return SceneManager.LoadSceneAsync(PlaytestSceneNavigation.CountryScene);
        yield return null;

        var resources = PlayDataManager.Instance;
        var date = DateManager.Instance;
        resources.SetResources(10500, 1234, 567, 890);
        int beforePop = resources.Population;
        int beforeMoney = resources.Treasury;
        int beforeWood = resources.Wood;
        int beforeOre = resources.Ore;
        var beforeDate = CountryDate.From(date);
        int[] beforeCps = resources.Roster.Soldiers.Select(s => s.CP).ToArray();
        int[] beforeDurability = Enumerable.Range(0, resources.Roster.WeaponCount).Select(resources.Roster.Durability).ToArray();
        int beforeExpeditions = resources.Expeditions.Active.Count;

        var settings = Object.FindAnyObjectByType<CountrySettingsPanel>();
        settings.Open();
        yield return null;

        var openBtn = settings.GetComponentsInChildren<Button>(true).Single(b => b.name == "EnemyFormation");
        openBtn.onClick.Invoke();
        yield return null;
        Assert.That(settings.IsEnemyFormationOpen, Is.True);

        var view = settings.EnemyFormationView;
        var world = Object.FindAnyObjectByType<CountryExpeditionPanel>().WorldData;
        var roster = Object.FindAnyObjectByType<CountryExpeditionPanel>().RosterData;
        int farthest = CountryDevEnemyFormation.SortedRegionIndices(world)[^1];
        string farthestId = world.Regions[farthest].Id;
        view.SelectRegionByIndex(farthest);
        view.SetFixedCount(3);
        view.ApplyPreset(CountryDevEnemyFormation.AllyPresetKind.Frontline5);
        yield return null;

        var expectedAlly0 = CountryDevEnemyFormation.BuildComputedUnit(
            roster,
            CountryDevEnemyFormation.DefaultWeaponIdForKind(roster, WeaponKind.Shield, 5),
            CombatAiPersonalityKind.Gatekeeper,
            5);
        var expectedEnemy0 = CountryDevEnemyFormation.BuildComputedUnit(
            roster,
            CountryDevEnemyFormationStore.Shared.GetRegionFormation(world, roster, farthest).FixedSlots[0].WeaponId,
            CombatAiPersonalityKind.Neutral,
            5);

        var startBtn = view.GetComponentsInChildren<Button>(true).Single(b => b.name == "StartTestBattle");
        startBtn.onClick.Invoke();
        yield return WaitForScene("GafuTest");

        Assert.That(PlayDataManager.Instance.Battle, Is.Null);
        Assert.That(CountryDevEnemyTestBattle.Active, Is.Not.Null);
        Assert.That(CountryDevEnemyTestBattle.Active.RegionId, Is.EqualTo(farthestId));
        Assert.That(CountryDevEnemyTestBattle.Active.RegionName, Is.EqualTo("エルム 遠8（30日）"));
        Assert.That(CountryDevEnemyTestBattle.Active.TrainingLevel, Is.EqualTo(5));

        var battleFlow = Object.FindAnyObjectByType<CombatBattleFlow>();
        float deadline = Time.realtimeSinceStartup + 60f;
        while (battleFlow.State != CombatBattleState.Running && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.That(battleFlow.State, Is.EqualTo(CombatBattleState.Running));

        var charSystem = Object.FindAnyObjectByType<CombatCharacterSystem>();
        Assert.That(charSystem.AllyCharacters.Count, Is.EqualTo(5));
        Assert.That(charSystem.EnemyCharacters.Count, Is.EqualTo(5));
        Assert.That(charSystem.EnemyCharacters[0].DisplayName, Is.EqualTo("敵1 固定"));
        Assert.That(charSystem.EnemyCharacters[3].DisplayName, Is.EqualTo("敵4 抽選"));
        Assert.That(charSystem.AllyCharacters[0].DisplayName, Is.EqualTo("味方1"));
        Assert.That(charSystem.AllyCharacters[0].MaxHP, Is.EqualTo(expectedAlly0.BattleStats.HP));
        Assert.That(charSystem.AllyCharacters[0].PersonalityProfile?.Kind, Is.EqualTo(CombatAiPersonalityKind.Gatekeeper));
        Assert.That(charSystem.EnemyCharacters[0].MaxHP, Is.EqualTo(expectedEnemy0.BattleStats.HP));
        Assert.That(Mathf.RoundToInt(charSystem.EnemyCharacters[0].GetEffectiveStat(CombatStat.STR)), Is.EqualTo(expectedEnemy0.BattleStats.STR));
        Assert.That(Mathf.RoundToInt(charSystem.EnemyCharacters[0].GetEffectiveStat(CombatStat.AGI)), Is.EqualTo(expectedEnemy0.BattleStats.AGI));

        battleFlow.EndBattle(CombatBattleState.Victory);
        yield return null;

        var back = Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
            .Single(b => b.name == "BackToSelectionButton");
        Assert.That(back.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("敵編成へ戻る"));
        back.onClick.Invoke();
        yield return WaitForScene("Country");
        yield return null;

        var settingsAfter = Object.FindAnyObjectByType<CountrySettingsPanel>();
        Assert.That(settingsAfter.IsEnemyFormationOpen, Is.True);
        Assert.That(settingsAfter.EnemyFormationView.SelectedRegionIndex, Is.EqualTo(farthest));

        var resAfter = PlayDataManager.Instance;
        Assert.That(resAfter.Battle, Is.Null);
        Assert.That(resAfter.Population, Is.EqualTo(beforePop));
        Assert.That(resAfter.Treasury, Is.EqualTo(beforeMoney));
        Assert.That(resAfter.Wood, Is.EqualTo(beforeWood));
        Assert.That(resAfter.Ore, Is.EqualTo(beforeOre));
        Assert.That(CountryDate.From(DateManager.Instance), Is.EqualTo(beforeDate));
        Assert.That(resAfter.Roster.Soldiers.Select(s => s.CP).ToArray(), Is.EqualTo(beforeCps));
        Assert.That(Enumerable.Range(0, resAfter.Roster.WeaponCount).Select(resAfter.Roster.Durability).ToArray(), Is.EqualTo(beforeDurability));
        Assert.That(resAfter.Expeditions.Active.Count, Is.EqualTo(beforeExpeditions));
    }

    [UnityTest, Timeout(180000)]
    public IEnumerator DevEnemyTestBattleSupportsEightAlliesTagalongAndPauseRetreatWithoutMutatingCampaign()
    {
        yield return SceneManager.LoadSceneAsync(PlaytestSceneNavigation.CountryScene);
        yield return null;

        var resources = PlayDataManager.Instance;
        int beforeMoney = resources.Treasury;
        int[] beforeCps = resources.Roster.Soldiers.Select(s => s.CP).ToArray();

        var exp = Object.FindAnyObjectByType<CountryExpeditionPanel>();
        var world = exp.WorldData;
        var roster = exp.RosterData;
        int region = CountryDevEnemyFormation.SortedRegionIndices(world)[0];
        var formation = CountryDevEnemyFormation.DefaultRegionFormation(world, roster, region);
        var allies = new[]
        {
            new CountryDevEnemyFormation.UnitSpec("weapon-1-1", CombatAiPersonalityKind.Cunning),
            new CountryDevEnemyFormation.UnitSpec("weapon-1-2", CombatAiPersonalityKind.Reckless),
            new CountryDevEnemyFormation.UnitSpec("weapon-1-3", CombatAiPersonalityKind.Tagalong),
            new CountryDevEnemyFormation.UnitSpec("weapon-1-4", CombatAiPersonalityKind.Neutral),
            new CountryDevEnemyFormation.UnitSpec("weapon-1-5", CombatAiPersonalityKind.Devoted),
            new CountryDevEnemyFormation.UnitSpec("weapon-1-6", CombatAiPersonalityKind.Neutral),
            new CountryDevEnemyFormation.UnitSpec("weapon-1-1", CombatAiPersonalityKind.HighGround),
            new CountryDevEnemyFormation.UnitSpec("weapon-1-3", CombatAiPersonalityKind.BattleJunkie),
        };
        var expected0 = CountryDevEnemyFormation.BuildComputedUnit(roster, "weapon-1-1", CombatAiPersonalityKind.Cunning, 0);
        var expected1 = CountryDevEnemyFormation.BuildComputedUnit(roster, "weapon-1-2", CombatAiPersonalityKind.Reckless, 0);

        var battle = CountryDevEnemyTestBattle.Create(world, roster, region, formation, allies, new System.Random(7));
        Assert.That(CountryDevEnemyTestBattle.TryStart(battle), Is.True);
        yield return WaitForScene("GafuTest");

        var battleFlow = Object.FindAnyObjectByType<CombatBattleFlow>();
        float deadline = Time.realtimeSinceStartup + 60f;
        while (battleFlow.State != CombatBattleState.Running && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.That(battleFlow.State, Is.EqualTo(CombatBattleState.Running));

        var charSystem = Object.FindAnyObjectByType<CombatCharacterSystem>();
        Assert.That(charSystem.AllyCharacters.Count, Is.EqualTo(8));
        Assert.That(charSystem.EnemyCharacters.Count, Is.EqualTo(5));
        Assert.That(Mathf.RoundToInt(charSystem.AllyCharacters[0].GetEffectiveStat(CombatStat.AGI)), Is.EqualTo(expected0.BattleStats.AGI));
        Assert.That(Mathf.RoundToInt(charSystem.AllyCharacters[1].GetEffectiveStat(CombatStat.AGI)), Is.EqualTo(expected1.BattleStats.AGI));
        Assert.That(charSystem.AllyCharacters[2].PersonalityProfile?.Kind, Is.EqualTo(CombatAiPersonalityKind.Tagalong));
        Assert.That(charSystem.AllyCharacters[2].TagalongTarget, Is.SameAs(charSystem.AllyCharacters[1]));

        // Verify pause retreat path via ReturnToSelection.
        var flow = Object.FindAnyObjectByType<CombatFlow>();
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        typeof(CombatFlow).GetMethod("ReturnToSelection", flags).Invoke(flow, null);
        yield return null;
        Assert.That(battleFlow.State, Is.EqualTo(CombatBattleState.Defeat));

        var back = Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
            .Single(b => b.name == "BackToSelectionButton");
        back.onClick.Invoke();
        yield return WaitForScene("Country");
        yield return null;

        var settingsAfter = Object.FindAnyObjectByType<CountrySettingsPanel>();
        Assert.That(settingsAfter.IsEnemyFormationOpen, Is.True);
        Assert.That(PlayDataManager.Instance.Battle, Is.Null);
        Assert.That(PlayDataManager.Instance.Treasury, Is.EqualTo(beforeMoney));
        Assert.That(PlayDataManager.Instance.Roster.Soldiers.Select(s => s.CP).ToArray(), Is.EqualTo(beforeCps));
    }

    private static IEnumerator WaitForScene(string sceneName)
    {
        float deadline = Time.realtimeSinceStartup + 60f;
        while ((SceneManager.GetActiveScene().name != sceneName || PlaytestSceneNavigation.IsLoading) &&
               Time.realtimeSinceStartup < deadline)
            yield return null;
        Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(sceneName));
    }
}
