using System;
using System.Collections.Generic;

internal sealed class RouteEdge
{
    public string Uid { get; }
    public string From { get; }
    public string To { get; }
    public int Cost { get; }

    public RouteEdge(string uid, string from, string to, int cost)
    {
        Uid = uid;
        From = from;
        To = to;
        Cost = cost;
    }
}

internal static class RouteSearch
{
    public static List<RouteEdge> Find(IEnumerable<RouteEdge> edges, string origin, string destination)
    {
        return FindNearest(edges, origin, new HashSet<string>(StringComparer.Ordinal) { destination }, out _);
    }

    public static List<RouteEdge> FindNearest(IEnumerable<RouteEdge> edges, string origin,
        HashSet<string> destinations, out string reached)
    {
        reached = null;
        if (destinations.Count == 0) return null;
        var adjacent = new Dictionary<string, List<RouteEdge>>(StringComparer.Ordinal);
        foreach (var edge in edges)
        {
            Add(adjacent, edge);
            Add(adjacent, new RouteEdge(edge.Uid, edge.To, edge.From, edge.Cost));
        }

        var distance = new Dictionary<string, int>(StringComparer.Ordinal) { [origin] = 0 };
        var previous = new Dictionary<string, RouteEdge>(StringComparer.Ordinal);
        var queue = new System.Collections.Generic.PriorityQueue<string, (int Cost, long Tie)>();
        long sequence = 0;
        queue.Enqueue(origin, (0, sequence++));

        while (queue.TryDequeue(out var node, out var priority))
        {
            if (priority.Cost != distance[node]) continue;
            if (destinations.Contains(node))
            {
                reached = node;
                var path = new List<RouteEdge>();
                while (previous.TryGetValue(node, out var step))
                {
                    path.Add(step);
                    node = step.From;
                }
                path.Reverse();
                return path;
            }
            if (!adjacent.TryGetValue(node, out var neighbours)) continue;
            foreach (var edge in neighbours)
            {
                int candidate = checked(priority.Cost + edge.Cost);
                if (distance.TryGetValue(edge.To, out int known) && known <= candidate) continue;
                distance[edge.To] = candidate;
                previous[edge.To] = edge;
                queue.Enqueue(edge.To, (candidate, sequence++));
            }
        }
        return null;
    }

    public static (int Normal, int Moderate, int Total) Budgets(int normal, int marchRemaining, int marchMax)
    {
        int spent = Math.Max(0, marchMax - marchRemaining);
        int halfRoundedUp = marchMax / 2 + marchMax % 2;
        int moderateRemaining = Math.Min(marchRemaining, Math.Max(0, halfRoundedUp - spent));
        return (normal, normal + moderateRemaining, normal + marchRemaining);
    }

    public static bool IsInsideEllipse(float x, float y, float halfWidth, float halfHeight)
    {
        if (!(halfWidth > 0) || !(halfHeight > 0)) return false;
        x /= halfWidth;
        y /= halfHeight;
        return x * x + y * y <= 1f;
    }

    private static void Add(Dictionary<string, List<RouteEdge>> adjacent, RouteEdge edge)
    {
        if (!adjacent.TryGetValue(edge.From, out var list))
        {
            list = new List<RouteEdge>();
            adjacent.Add(edge.From, list);
        }
        list.Add(edge);
    }
}
