using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;
using WarSimulation.Combat.Map;
using Object = UnityEngine.Object;

[Category("CombatProximity")]
public sealed class CombatCharacterProximityPlayModeTests
{
    private GameObject _root;
    private TerrainData _terrainData;
    private CombatNavMeshBuilder _builder;

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        Time.timeScale = 1f;
        if (_builder != null) _builder.Clear();
        if (_root != null) Object.Destroy(_root);
        yield return null;
        if (_terrainData != null) Object.Destroy(_terrainData);
        yield return null;
    }

    [UnityTest]
    public IEnumerator OpposingMovingCharacters_SeparateAndEngageInsteadOfPassingThrough()
    {
        (Character ally, Character enemy, CombatAiBrain allyBrain, CombatAiBrain enemyBrain) =
            SetupArenaWithFighters(new Vector3(13f, 0f, 20.3f), Vector3.right, new Vector3(21f, 0f, 19.7f), Vector3.left);

        float minHorizontalDistance = float.MaxValue;
        bool allyEngaged = false;
        bool enemyEngaged = false;
        bool passedThrough = false;

        float startTime = Time.time;
        while (Time.time - startTime < 3.5f)
        {
            yield return null;

            float dist = HorizontalDistance(ally.transform.position, enemy.transform.position);
            if (dist < minHorizontalDistance) minHorizontalDistance = dist;
            if (ally.transform.position.x > enemy.transform.position.x + 0.5f) passedThrough = true;

            if (allyBrain.LastPlan.Objective == CombatObjective.AttackEnemy) allyEngaged = true;
            if (enemyBrain.LastPlan.Objective == CombatObjective.AttackEnemy) enemyEngaged = true;
        }

        string diag =
            $"minDist={minHorizontalDistance:F2}, allyPos={ally.transform.position}, enemyPos={enemy.transform.position}, " +
            $"allyObj={allyBrain.LastPlan.Objective}/{allyBrain.LastPlan.ActionCode}, " +
            $"enemyObj={enemyBrain.LastPlan.Objective}/{enemyBrain.LastPlan.ActionCode}";

        Assert.That(minHorizontalDistance, Is.GreaterThanOrEqualTo(0.85f), $"Characters overlapped too closely: {diag}");
        Assert.That(passedThrough, Is.False, $"Characters passed through each other: {diag}");
        Assert.That(allyEngaged, Is.True, $"Ally never switched to AttackEnemy: {diag}");
        Assert.That(enemyEngaged, Is.True, $"Enemy never switched to AttackEnemy: {diag}");
    }

    [UnityTest]
    public IEnumerator BrushedPastCharacters_DetectAndEngageInsteadOfWalkingAway()
    {
        // 従来の ±80° FOV では見落とす斜め後ろ約 1.5m のすれ違い状態から開始する。
        (Character ally, Character enemy, CombatAiBrain allyBrain, CombatAiBrain enemyBrain) =
            SetupArenaWithFighters(new Vector3(19.2f, 0f, 20.7f), Vector3.right, new Vector3(18.8f, 0f, 19.3f), Vector3.left);

        bool allyEngaged = false;
        bool enemyEngaged = false;
        float maxHorizontalDistance = 0f;

        float startTime = Time.time;
        while (Time.time - startTime < 2.5f)
        {
            yield return null;

            float dist = HorizontalDistance(ally.transform.position, enemy.transform.position);
            if (dist > maxHorizontalDistance) maxHorizontalDistance = dist;

            if (allyBrain.LastPlan.Objective == CombatObjective.AttackEnemy) allyEngaged = true;
            if (enemyBrain.LastPlan.Objective == CombatObjective.AttackEnemy) enemyEngaged = true;
        }

        Assert.That(allyEngaged, Is.True, $"Ally walked away: last={allyBrain.LastPlan.Objective}");
        Assert.That(enemyEngaged, Is.True, $"Enemy walked away: last={enemyBrain.LastPlan.Objective}");
        Assert.That(maxHorizontalDistance, Is.LessThan(3.5f),
            $"Brushed characters drifted too far apart: maxDist={maxHorizontalDistance:F2}");
    }

    private (Character ally, Character enemy, CombatAiBrain allyBrain, CombatAiBrain enemyBrain)
        SetupArenaWithFighters(Vector3 allyPos, Vector3 allyForward, Vector3 enemyPos, Vector3 enemyForward)
    {
        _root = new GameObject("ProximityTestRoot");
        var mapSystem = _root.AddComponent<CombatMapSystem>();
        SetPrivateField(mapSystem, "_buildMapOnStart", false);
        _builder = _root.AddComponent<CombatNavMeshBuilder>();

        var map = new MapData(new HeightMap(40, 40, 1), new GroundStateGrid(40, 40, 1), 1);
        map.Features.Add(new PlacedFeature(FeatureType.OwnMainStone, new Vector3(4f, 0f, 20f), Quaternion.identity, Vector3.one));
        map.Features.Add(new PlacedFeature(FeatureType.EnemyMainStone, new Vector3(36f, 0f, 20f), Quaternion.identity, Vector3.one));
        mapSystem.SetCurrentMap(map);

        _terrainData = new TerrainData { heightmapResolution = 65, size = new Vector3(40f, 8f, 40f) };
        GameObject terrain = Terrain.CreateTerrainGameObject(_terrainData);
        terrain.transform.SetParent(_root.transform, false);
        Physics.SyncTransforms();

        Assert.That(_builder.Build(map), Is.True);

        var characterSystem = _root.AddComponent<CombatCharacterSystem>();
        SetPrivateField(characterSystem, "_mapSystem", mapSystem);

        Character ally = CreateFighter("AllySword", allyPos, allyForward);
        Character enemy = CreateFighter("EnemySword", enemyPos, enemyForward);
        characterSystem.SetParticipants(new[] { ally }, new[] { enemy });
        characterSystem.ResetCharactersForBattle();

        return (ally, enemy, ally.GetComponent<CombatAiBrain>(), enemy.GetComponent<CombatAiBrain>());
    }

    private Character CreateFighter(string name, Vector3 position, Vector3 forward)
    {
        var go = new GameObject(name);
        go.transform.SetParent(_root.transform, false);
        go.transform.position = position;
        go.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);

        var capsule = go.AddComponent<CapsuleCollider>();
        capsule.center = new Vector3(0f, 1f, 0f);
        capsule.radius = 0.5f;
        capsule.height = 2f;

        Character character = go.AddComponent<Character>();
        var agent = go.GetComponent<NavMeshAgent>();
        agent.radius = 0.5f;
        agent.height = 2f;
        agent.baseOffset = 0f;
        agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
        agent.avoidancePriority = 50;

        character.SetRuntimeStatAdjustments(new Dictionary<CombatStat, int>
        {
            { CombatStat.AGI, 40 },
            { CombatStat.STR, 40 },
        });
        character.Health.Initialize(100, 100);
        character.EquipWeapon(new Sword());
        go.AddComponent<CombatAiBrain>();

        if (agent.isOnNavMesh)
        {
            agent.Warp(position);
        }

        return character;
    }

    private static float HorizontalDistance(Vector3 left, Vector3 right)
    {
        Vector3 delta = right - left;
        delta.y = 0f;
        return delta.magnitude;
    }

    private static void SetPrivateField(object target, string fieldName, object value)
    {
        target.GetType()
            .GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(target, value);
    }
}
