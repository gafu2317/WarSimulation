using System;
using System.Collections.Generic;
using UnityEngine;

// 街の配置表の街路・入口経路・活動場所への経路をつないだ網。座標は街のローカル座標。
public sealed class CountryStreetGraph
{
    [Serializable] public sealed class Plan
    {
        public float riverZ, riverWidth;
        public Line[] roads, accessPaths, amenityPaths, secondaryAccessPaths;
        public Building[] buildings;
        public Area[] squares, activityAreas;
        public Point[] gates;
    }
    [Serializable] public sealed class Point { public float x, z; }
    [Serializable] public sealed class Line { public string name, kind; public float width; public Point[] points; }
    [Serializable] public sealed class Building { public string name, label; public float x, z; }
    [Serializable] public sealed class Area { public string name, use; public float x, z; }

    public enum Place { House, Facility, Square, Activity, Gate }

    public readonly struct Destination
    {
        public readonly int Node, Building;
        public readonly Place Place;
        public readonly string Use;
        public Destination(int node, Place place, int building, string use) { Node = node; Place = place; Building = building; Use = use; }
    }

    private const float Merge = .05f, Reach = 1f, BridgeStep = .5f;

    private readonly List<Vector2> _points = new();
    private readonly List<List<(int to, float width)>> _edges = new();
    private readonly Dictionary<(int, int), int> _lookup = new();
    private readonly List<Destination> _destinations = new();
    private readonly List<int> _patrol = new();
    private float[] _heights;
    private bool[] _reachable;

    public int NodeCount => _points.Count;
    public IReadOnlyList<Destination> Destinations => _destinations;
    public IReadOnlyList<int> PatrolNodes => _patrol;
    public Vector3 Position(int node) => new(_points[node].x, _heights[node], _points[node].y);
    public bool IsReachable(int node) => _reachable[node];

    public float Width(int a, int b)
    {
        foreach (var edge in _edges[a]) if (edge.to == b) return edge.width;
        return 0;
    }

    private sealed class Segment
    {
        public Vector2 A, B;
        public float Width;
        public int Line;
        public bool Bridge, Patrol;
        public readonly List<float> Cuts = new();
    }

    // height は街のローカル座標(x,z)の地表の高さを返す。
    public static CountryStreetGraph Build(Plan plan, Func<Vector2, float> height)
    {
        var graph = new CountryStreetGraph();
        var lines = new List<(Line line, bool start, bool end, bool road)>();
        foreach (var road in plan.roads) lines.Add((road, true, true, true));
        foreach (var path in plan.accessPaths) lines.Add((path, false, true, false));
        foreach (var path in plan.secondaryAccessPaths ?? Array.Empty<Line>()) lines.Add((path, false, true, false));
        foreach (var path in plan.amenityPaths) lines.Add((path, true, false, false));

        float riverLow = plan.riverZ - plan.riverWidth * .5f, riverHigh = plan.riverZ + plan.riverWidth * .5f;
        var segments = new List<Segment>();
        for (int i = 0; i < lines.Count; i++)
        {
            var points = lines[i].line.points;
            for (int j = 1; j < points.Length; j++)
            {
                var a = Vector(points[j - 1]); var b = Vector(points[j]);
                segments.Add(new Segment
                {
                    A = a, B = b, Width = lines[i].line.width, Line = i,
                    Bridge = lines[i].road && Mathf.Min(a.y, b.y) < riverLow && Mathf.Max(a.y, b.y) > riverHigh,
                    Patrol = lines[i].road && lines[i].line.kind is "avenue" or "district"
                });
            }
        }

        for (int i = 0; i < segments.Count; i++)
            for (int j = i + 1; j < segments.Count; j++)
            {
                var s = segments[i]; var u = segments[j];
                if (s.Line == u.Line || !lines[s.Line].road || !lines[u.Line].road) continue;
                if (!Intersect(s.A, s.B, u.A, u.B, out float t, out float v)) continue;
                s.Cuts.Add(t); u.Cuts.Add(v);
            }

        var links = new List<(Vector2 from, Vector2 to, float width)>();
        for (int i = 0; i < lines.Count; i++)
        {
            var points = lines[i].line.points;
            if (lines[i].start) Connect(Vector(points[0]), i);
            if (lines[i].end) Connect(Vector(points[^1]), i);
        }

        void Connect(Vector2 end, int line)
        {
            Segment best = null; float bestT = 0, bestDistance = float.MaxValue;
            foreach (var segment in segments)
            {
                if (segment.Line == line) continue;
                float t = Project(end, segment.A, segment.B);
                float distance = Vector2.Distance(end, Vector2.Lerp(segment.A, segment.B, t));
                if (distance > segment.Width * .5f + Reach || distance >= bestDistance) continue;
                best = segment; bestT = t; bestDistance = distance;
            }
            if (best == null) return;
            best.Cuts.Add(bestT);
            links.Add((end, Vector2.Lerp(best.A, best.B, bestT), Mathf.Min(best.Width, lines[line].line.width)));
        }

        foreach (var segment in segments)
        {
            if (segment.Bridge)
            {
                int steps = Mathf.CeilToInt(Vector2.Distance(segment.A, segment.B) / BridgeStep);
                for (int k = 1; k < steps; k++) segment.Cuts.Add((float)k / steps);
            }
            segment.Cuts.Sort();
            int previous = graph.Node(segment.A);
            if (segment.Patrol) graph._patrol.Add(previous);
            foreach (float t in segment.Cuts)
            {
                int next = graph.Node(Vector2.Lerp(segment.A, segment.B, t));
                graph.Link(previous, next, segment.Width);
                previous = next;
            }
            int last = graph.Node(segment.B);
            graph.Link(previous, last, segment.Width);
            if (segment.Patrol) graph._patrol.Add(last);
        }
        foreach (var link in links) graph.Link(graph.Node(link.from), graph.Node(link.to), link.width);

        graph._heights = new float[graph._points.Count];
        for (int i = 0; i < graph._heights.Length; i++) graph._heights[i] = height(graph._points[i]);
        graph.FindMainNetwork();
        graph.AddDestinations(plan);
        graph._patrol.RemoveAll(node => !graph._reachable[node]);
        var unique = new HashSet<int>(graph._patrol);
        graph._patrol.Clear(); graph._patrol.AddRange(unique);
        return graph;
    }

    private void AddDestinations(Plan plan)
    {
        for (int i = 0; i < plan.accessPaths.Length; i++)
        {
            var place = string.IsNullOrEmpty(plan.buildings[i].label) ? Place.House : Place.Facility;
            Add(Vector(plan.accessPaths[i].points[0]), place, i, null);
        }
        foreach (var path in plan.secondaryAccessPaths ?? Array.Empty<Line>())
        {
            int building = Array.FindIndex(plan.buildings, item => path.name.StartsWith(item.name + " "));
            if (building >= 0) Add(Vector(path.points[0]), Place.Facility, building, null);
        }
        foreach (var path in plan.amenityPaths)
        {
            var end = Vector(path.points[^1]);
            Area area = null; float best = float.MaxValue;
            foreach (var candidate in plan.activityAreas)
            {
                float distance = Vector2.Distance(end, new Vector2(candidate.x, candidate.z));
                if (candidate.name == path.name && distance < best) { area = candidate; best = distance; }
            }
            Add(end, Place.Activity, -1, area?.use);
        }
        foreach (var square in plan.squares) AddNearest(new Vector2(square.x, square.z), Place.Square);
        foreach (var gate in plan.gates) AddNearest(new Vector2(gate.x, gate.z), Place.Gate);

        void Add(Vector2 point, Place place, int building, string use)
        {
            int node = Find(point);
            if (node >= 0 && _reachable[node]) _destinations.Add(new Destination(node, place, building, use));
        }

        void AddNearest(Vector2 point, Place place)
        {
            int node = -1; float best = float.MaxValue;
            for (int i = 0; i < _points.Count; i++)
            {
                float distance = Vector2.Distance(point, _points[i]);
                if (_reachable[i] && distance < best) { node = i; best = distance; }
            }
            if (node >= 0) _destinations.Add(new Destination(node, place, -1, null));
        }
    }

    private void FindMainNetwork()
    {
        var component = new int[_points.Count];
        Array.Fill(component, -1);
        int largest = -1, largestSize = 0, count = 0;
        var queue = new Queue<int>();
        for (int start = 0; start < _points.Count; start++)
        {
            if (component[start] >= 0) continue;
            int size = 0;
            component[start] = count; queue.Enqueue(start);
            while (queue.Count > 0)
            {
                int node = queue.Dequeue(); size++;
                foreach (var edge in _edges[node])
                    if (component[edge.to] < 0) { component[edge.to] = count; queue.Enqueue(edge.to); }
            }
            if (size > largestSize) { largest = count; largestSize = size; }
            count++;
        }
        _reachable = new bool[_points.Count];
        for (int i = 0; i < _points.Count; i++) _reachable[i] = component[i] == largest;
    }

    public bool TryFindPath(int from, int to, List<int> path)
    {
        path.Clear();
        if (!_reachable[from] || !_reachable[to]) return false;
        var cost = new float[_points.Count];
        var previous = new int[_points.Count];
        Array.Fill(cost, float.MaxValue);
        Array.Fill(previous, -1);
        var open = new Heap();
        cost[from] = 0;
        open.Push(from, Vector2.Distance(_points[from], _points[to]));
        while (open.Count > 0)
        {
            int node = open.Pop();
            if (node == to) break;
            foreach (var edge in _edges[node])
            {
                float next = cost[node] + Vector2.Distance(_points[node], _points[edge.to]);
                if (next >= cost[edge.to]) continue;
                cost[edge.to] = next; previous[edge.to] = node;
                open.Push(edge.to, next + Vector2.Distance(_points[edge.to], _points[to]));
            }
        }
        if (from != to && previous[to] < 0) return false;
        for (int node = to; node >= 0; node = previous[node]) path.Add(node);
        path.Reverse();
        return true;
    }

    private int Node(Vector2 point)
    {
        int node = Find(point);
        if (node >= 0) return node;
        var key = (Mathf.RoundToInt(point.x / Merge), Mathf.RoundToInt(point.y / Merge));
        node = _points.Count;
        _points.Add(point);
        _edges.Add(new List<(int, float)>());
        _lookup.Add(key, node);
        return node;
    }

    private int Find(Vector2 point)
    {
        int x = Mathf.RoundToInt(point.x / Merge), z = Mathf.RoundToInt(point.y / Merge);
        for (int dx = -1; dx <= 1; dx++)
            for (int dz = -1; dz <= 1; dz++)
                if (_lookup.TryGetValue((x + dx, z + dz), out int node) && Vector2.Distance(_points[node], point) <= Merge)
                    return node;
        return -1;
    }

    private void Link(int a, int b, float width)
    {
        if (a == b) return;
        foreach (var edge in _edges[a]) if (edge.to == b) return;
        _edges[a].Add((b, width));
        _edges[b].Add((a, width));
    }

    private static Vector2 Vector(Point point) => new(point.x, point.z);

    private static float Project(Vector2 point, Vector2 a, Vector2 b)
    {
        var direction = b - a;
        float length = direction.sqrMagnitude;
        return length <= 0 ? 0 : Mathf.Clamp01(Vector2.Dot(point - a, direction) / length);
    }

    private static bool Intersect(Vector2 a, Vector2 b, Vector2 c, Vector2 d, out float t, out float u)
    {
        var r = b - a; var s = d - c;
        float denominator = r.x * s.y - r.y * s.x;
        t = u = 0;
        if (Mathf.Abs(denominator) < 1e-6f) return false;
        var q = c - a;
        t = (q.x * s.y - q.y * s.x) / denominator;
        u = (q.x * r.y - q.y * r.x) / denominator;
        return t > 1e-4f && t < 1 - 1e-4f && u > 1e-4f && u < 1 - 1e-4f;
    }

    private sealed class Heap
    {
        private readonly List<(int node, float priority)> _items = new();
        public int Count => _items.Count;

        public void Push(int node, float priority)
        {
            _items.Add((node, priority));
            for (int i = _items.Count - 1; i > 0;)
            {
                int parent = (i - 1) / 2;
                if (_items[parent].priority <= _items[i].priority) break;
                (_items[parent], _items[i]) = (_items[i], _items[parent]);
                i = parent;
            }
        }

        public int Pop()
        {
            int top = _items[0].node;
            _items[0] = _items[^1];
            _items.RemoveAt(_items.Count - 1);
            for (int i = 0; ;)
            {
                int left = i * 2 + 1, right = left + 1, smallest = i;
                if (left < _items.Count && _items[left].priority < _items[smallest].priority) smallest = left;
                if (right < _items.Count && _items[right].priority < _items[smallest].priority) smallest = right;
                if (smallest == i) break;
                (_items[smallest], _items[i]) = (_items[i], _items[smallest]);
                i = smallest;
            }
            return top;
        }
    }
}
