using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class CountryStreetGraphTests
{
    private static CountryStreetGraph.Plan LoadPlan()
    {
        var asset = AssetDatabase.LoadAllAssetsAtPath("Assets/Models/Kingdom/CityV2/TownLayout.townlayout")
            .OfType<TextAsset>().Single(item => item.name == "Town layout plan");
        return JsonUtility.FromJson<CountryStreetGraph.Plan>(asset.text);
    }

    [Test]
    public void EveryEntranceActivitySquareAndGate_IsOnTheWalkableNetwork()
    {
        var plan = LoadPlan();
        var graph = CountryStreetGraph.Build(plan, _ => 0);
        var places = graph.Destinations.GroupBy(item => item.Place).ToDictionary(group => group.Key, group => group.Count());

        Assert.That(places[CountryStreetGraph.Place.House] + places[CountryStreetGraph.Place.Facility],
            Is.EqualTo(plan.accessPaths.Length + plan.secondaryAccessPaths.Length));
        Assert.That(places[CountryStreetGraph.Place.Activity], Is.EqualTo(plan.amenityPaths.Length));
        Assert.That(places[CountryStreetGraph.Place.Square], Is.EqualTo(plan.squares.Length));
        Assert.That(places[CountryStreetGraph.Place.Gate], Is.EqualTo(plan.gates.Length));
    }

    [Test]
    public void RoutesAcrossTheRiver_UseBridges()
    {
        var plan = LoadPlan();
        var graph = CountryStreetGraph.Build(plan, _ => 0);
        var bridges = plan.roads.Where(road => road.points.Min(point => point.z) < plan.riverZ &&
                                               road.points.Max(point => point.z) > plan.riverZ).ToArray();
        var path = new List<int>();
        int from = graph.Destinations[0].Node;
        int crossings = 0;

        foreach (var destination in graph.Destinations)
        {
            Assert.That(graph.TryFindPath(from, destination.Node, path), Is.True);
            for (int i = 1; i < path.Count; i++)
            {
                var a = graph.Position(path[i - 1]); var b = graph.Position(path[i]);
                if (a.z < plan.riverZ == b.z < plan.riverZ) continue;
                crossings++;
                float x = Mathf.Lerp(a.x, b.x, (plan.riverZ - a.z) / (b.z - a.z));
                Assert.That(bridges.Any(bridge => Mathf.Abs(bridge.points[0].x - x) <= bridge.width * .5f), Is.True,
                    $"x={x} で橋の無い場所を渡っている");
            }
        }
        Assert.That(crossings, Is.GreaterThan(0));
    }
}
