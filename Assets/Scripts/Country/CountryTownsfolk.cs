using System;
using System.Collections.Generic;
using UnityEngine;
using Place = CountryStreetGraph.Place;
using Random = System.Random;

// 国家画面の街を歩く住民・衛兵・旅人。行き先と道順は街の配置表から作る。
public sealed class CountryTownsfolk : MonoBehaviour
{
    [SerializeField] private CountryTownsperson _prefab;
    [SerializeField] private TextAsset _plan;
    [SerializeField] private Transform _town;
    [SerializeField] private CountryFacilityLayer _facilities;
    [SerializeField, Min(0)] private int _count = 80;
    [SerializeField, Range(0, 1)] private float _guardShare = .1f;
    [SerializeField, Range(0, 1)] private float _visitorShare = .2f;
    [SerializeField] private int _seed = 1206;

    private enum Role { Resident, Guard, Visitor }
    private enum State { Walking, Waiting, Inside }

    private sealed class Walker
    {
        public CountryTownsperson Body;
        public Role Role;
        public State State;
        public int Node, Home = -1, Target = -1, Errands;
        public float Speed, Side, Timer, Along;
        public int Leg;
        public readonly List<Vector3> Route = new();
        public readonly Queue<int> Patrol = new();
    }

    private static readonly (Place place, float weight)[] ResidentErrands =
        { (Place.Facility, .35f), (Place.Square, .25f), (Place.Activity, .25f), (Place.House, .15f) };
    private static readonly (Place place, float weight)[] VisitorErrands =
        { (Place.Facility, .55f), (Place.Square, .35f), (Place.Activity, .1f) };

    private readonly List<Walker> _walkers = new();
    private readonly List<int> _path = new();
    private readonly Dictionary<Place, List<int>> _places = new();
    private readonly List<int> _posts = new();
    private CountryStreetGraph _graph;
    private GameObject[] _visibility;
    private Random _random;

    private void Start()
    {
        if (_prefab == null || _plan == null || _town == null) return;
        var plan = JsonUtility.FromJson<CountryStreetGraph.Plan>(_plan.text);
        var bridges = AddBridgeColliders();
        bool backfaces = Physics.queriesHitBackfaces;
        Physics.queriesHitBackfaces = true;
        _graph = CountryStreetGraph.Build(plan, point => Height(bridges, point));
        Physics.queriesHitBackfaces = backfaces;
        foreach (var bridge in bridges) Destroy(bridge);
        _random = new Random(_seed);
        ResolveBuildings(plan);
        foreach (Place place in Enum.GetValues(typeof(Place))) _places[place] = new List<int>();
        for (int i = 0; i < _graph.Destinations.Count; i++)
        {
            var destination = _graph.Destinations[i];
            _places[destination.Place].Add(i);
            if (destination.Building >= 0 && plan.buildings[destination.Building].label is "衛兵所" or "兵舎") _posts.Add(i);
        }
        if (_places[Place.House].Count == 0 || _places[Place.Gate].Count == 0) return;

        int guards = Mathf.Max(2, Mathf.RoundToInt(_count * _guardShare));
        int visitors = Mathf.RoundToInt(_count * _visitorShare);
        for (int i = 0; i < _count; i++)
            Spawn(i < guards ? Role.Guard : i < guards + visitors ? Role.Visitor : Role.Resident);
    }

    private void Spawn(Role role)
    {
        var walker = new Walker
        {
            Body = Instantiate(_prefab, transform),
            Role = role,
            Speed = role == Role.Guard ? 1.1f : Range(1f, 1.4f),
            Side = role == Role.Guard ? 0 : Range(-.4f, .4f)
        };
        walker.Body.name = role.ToString();
        walker.Body.Arm(role == Role.Guard);
        _walkers.Add(walker);

        if (role == Role.Resident)
        {
            walker.Home = Pick(_places[Place.House]);
            walker.Target = walker.Home;
            walker.Node = Node(walker.Home);
        }
        else if (role == Role.Guard)
        {
            walker.Target = Post();
            walker.Node = Node(walker.Target);
        }
        else
        {
            walker.Target = Pick(_places[Place.Gate]);
            walker.Node = Node(walker.Target);
            walker.Errands = _random.Next(1, 3);
        }
        Stand(walker, walker.Node);
        if (role == Role.Resident && _random.NextDouble() < .4) { Hide(walker, Range(0, 40)); return; }
        Next(walker);
        if (walker.State == State.Walking) Advance(walker, Range(0, .9f) * Length(walker.Route));
    }

    private void Update()
    {
        float delta = Time.deltaTime;
        foreach (var walker in _walkers)
        {
            if (walker.State == State.Walking)
            {
                Advance(walker, walker.Speed * delta);
                continue;
            }
            walker.Timer -= delta;
            if (walker.Timer > 0) continue;
            if (walker.State == State.Inside)
            {
                if (walker.Role == Role.Visitor && Is(walker.Target, Place.Gate)) Return(walker);
                walker.Body.gameObject.SetActive(true);
            }
            Next(walker);
        }
    }

    private void Next(Walker walker)
    {
        switch (walker.Role)
        {
            case Role.Resident:
                Go(walker, walker.Target == walker.Home || _random.NextDouble() < .45 ? Errand(walker, ResidentErrands) : walker.Home);
                break;
            case Role.Guard:
                if (walker.Patrol.Count == 0 && walker.Target >= 0)
                    for (int i = _random.Next(3, 6); i > 0; i--) walker.Patrol.Enqueue(Pick(_graph.PatrolNodes));
                if (walker.Patrol.Count > 0) Walk(walker, walker.Patrol.Dequeue(), -1);
                else Go(walker, Post());
                break;
            default:
                if (walker.Errands-- > 0) Go(walker, Errand(walker, VisitorErrands));
                else Go(walker, Pick(_places[Place.Gate]));
                break;
        }
    }

    private void Return(Walker walker)
    {
        walker.Target = Pick(_places[Place.Gate]);
        walker.Node = Node(walker.Target);
        walker.Errands = _random.Next(1, 3);
        Stand(walker, walker.Node);
    }

    private int Errand(Walker walker, (Place place, float weight)[] weights)
    {
        for (int attempt = 0; attempt < 8; attempt++)
        {
            double roll = _random.NextDouble();
            var place = weights[^1].place;
            foreach (var item in weights)
            {
                if (roll < item.weight) { place = item.place; break; }
                roll -= item.weight;
            }
            if (_places[place].Count == 0) continue;
            int candidate = Pick(_places[place]);
            if (Node(candidate) != walker.Node && Open(candidate)) return candidate;
        }
        return walker.Role == Role.Resident ? walker.Home : Pick(_places[Place.Gate]);
    }

    private int Post()
    {
        foreach (int post in _posts) if (Open(post)) return post;
        return Pick(_places[Place.Gate]);
    }

    private void Go(Walker walker, int destination) => Walk(walker, Node(destination), destination);

    private void Walk(Walker walker, int node, int destination)
    {
        walker.Target = destination;
        if (!_graph.TryFindPath(walker.Node, node, _path) || _path.Count < 2)
        {
            walker.State = State.Waiting;
            walker.Timer = Range(2, 5);
            return;
        }
        walker.Route.Clear();
        for (int i = 0; i < _path.Count; i++)
        {
            var point = _graph.Position(_path[i]);
            if (i > 0 && i < _path.Count - 1)
            {
                var previous = _graph.Position(_path[i - 1]); var next = _graph.Position(_path[i + 1]);
                var forward = (Flat(point - previous).normalized + Flat(next - point).normalized).normalized;
                float width = Mathf.Min(_graph.Width(_path[i - 1], _path[i]), _graph.Width(_path[i], _path[i + 1]));
                point += new Vector3(forward.z, 0, -forward.x) * (walker.Side * width * .5f);
            }
            walker.Route.Add(_town.TransformPoint(point));
        }
        walker.Node = node;
        walker.Leg = 0;
        walker.Along = 0;
        walker.State = State.Walking;
    }

    private void Advance(Walker walker, float distance)
    {
        var body = walker.Body.transform;
        while (walker.Leg < walker.Route.Count - 1)
        {
            var from = walker.Route[walker.Leg]; var to = walker.Route[walker.Leg + 1];
            float length = Vector3.Distance(from, to);
            if (walker.Along + distance < length)
            {
                walker.Along += distance;
                body.position = Vector3.Lerp(from, to, walker.Along / length);
                var direction = Flat(to - from);
                if (direction.sqrMagnitude > 1e-6f)
                    body.rotation = Quaternion.RotateTowards(body.rotation, Quaternion.LookRotation(direction), 540 * Time.deltaTime);
                return;
            }
            distance -= length - walker.Along;
            walker.Along = 0;
            walker.Leg++;
        }
        body.position = walker.Route[^1];
        Arrive(walker);
    }

    private void Arrive(Walker walker)
    {
        if (walker.Target < 0) { Wait(walker, Range(1.5f, 3)); return; }
        switch (_graph.Destinations[walker.Target].Place)
        {
            case Place.House:
            case Place.Facility:
                Hide(walker, walker.Target == walker.Home ? Range(20, 60) : Range(8, 40));
                break;
            case Place.Gate:
                if (walker.Role == Role.Visitor) Hide(walker, Range(20, 60));
                else Wait(walker, Range(2, 4));
                break;
            default:
                Wait(walker, Range(4, 12));
                break;
        }
    }

    private void Wait(Walker walker, float seconds)
    {
        walker.State = State.Waiting;
        walker.Timer = seconds;
    }

    private void Hide(Walker walker, float seconds)
    {
        walker.State = State.Inside;
        walker.Timer = seconds;
        walker.Body.gameObject.SetActive(false);
    }

    private void Stand(Walker walker, int node) => walker.Body.transform.position = _town.TransformPoint(_graph.Position(node));

    private bool Open(int destination)
    {
        int building = _graph.Destinations[destination].Building;
        return building < 0 || _visibility[building] == null || _visibility[building].activeInHierarchy;
    }

    private bool Is(int destination, Place place) => destination >= 0 && _graph.Destinations[destination].Place == place;
    private int Node(int destination) => _graph.Destinations[destination].Node;
    private int Pick(IReadOnlyList<int> items) => items[_random.Next(items.Count)];
    private float Range(float min, float max) => min + (float)_random.NextDouble() * (max - min);
    private static Vector3 Flat(Vector3 value) => new(value.x, 0, value.z);

    private static float Length(List<Vector3> route)
    {
        float length = 0;
        for (int i = 1; i < route.Count; i++) length += Vector3.Distance(route[i - 1], route[i]);
        return length;
    }

    // 施設Lvで隠れる建物には入らない。学校のLv別モデルは施設表示の入れ物で判定する。
    private void ResolveBuildings(CountryStreetGraph.Plan plan)
    {
        var placed = new Dictionary<(int, int), Transform>();
        var plots = _town.Find("Buildings and courtyards");
        if (plots != null)
            foreach (Transform zone in plots)
                foreach (Transform building in zone)
                {
                    var local = _town.InverseTransformPoint(building.position);
                    placed[(Mathf.RoundToInt(local.x * 10), Mathf.RoundToInt(local.z * 10))] = building;
                }
        _visibility = new GameObject[plan.buildings.Length];
        for (int i = 0; i < plan.buildings.Length; i++)
        {
            var key = (Mathf.RoundToInt(plan.buildings[i].x * 10), Mathf.RoundToInt(plan.buildings[i].z * 10));
            if (!placed.TryGetValue(key, out var building)) continue;
            _visibility[i] = building.gameObject;
            if (_facilities == null) continue;
            foreach (var target in _facilities.Targets)
                if (target.building == building || Array.IndexOf(target.levels, building.gameObject) >= 0)
                    _visibility[i] = target.building.gameObject;
        }
    }

    // 橋は川の上で持ち上がるため、道の高さを橋のメッシュから取る。他の道は地面の高さ0。
    private List<MeshCollider> AddBridgeColliders()
    {
        var colliders = new List<MeshCollider>();
        foreach (var filter in _town.GetComponentsInChildren<MeshFilter>(true))
            if (filter.name.IndexOf("bridge", StringComparison.OrdinalIgnoreCase) >= 0 && filter.sharedMesh != null)
            {
                var collider = filter.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = filter.sharedMesh;
                colliders.Add(collider);
            }
        Physics.SyncTransforms();
        return colliders;
    }

    private float Height(List<MeshCollider> bridges, Vector2 point)
    {
        float height = 0;
        var ray = new Ray(_town.TransformPoint(new Vector3(point.x, 50, point.y)), Vector3.down);
        foreach (var bridge in bridges)
            if (bridge.Raycast(ray, out var hit, 100)) height = Mathf.Max(height, _town.InverseTransformPoint(hit.point).y);
        return height;
    }
}
