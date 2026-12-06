using System;
using System.Collections.Generic;

/**
    <summary>A directed search step that retains the UID of the original game road.</summary>
*/
internal sealed class RouteEdge
{
    public string Uid { get; }
    public string From { get; }
    public string To { get; }
    public int Cost { get; }
    public bool CanDraw { get; }
    public double MapLength { get; }

    public RouteEdge(string uid, string from, string to, int cost, bool canDraw, double mapLength)
    {
        Uid = uid;
        From = from;
        To = to;
        Cost = cost;
        CanDraw = canDraw;
        MapLength = double.IsFinite(mapLength) && mapLength > 0 ? mapLength : double.PositiveInfinity;
    }
}

/**
    <summary>Route search and movement-budget calculations independent of Unity and the game.</summary>
*/
internal static class RouteSearch
{
    /**
        <summary>Finds the lowest-cost route to a single destination.</summary>
        <param name="edges">Game roads with non-negative movement costs.</param>
        <param name="origin">UID of the starting node.</param>
        <param name="destination">UID of the target node.</param>
        <returns>Steps in travel order, an empty list if already at the destination, or null if unreachable.</returns>
    */
    public static List<RouteEdge> Find(IEnumerable<RouteEdge> edges, string origin, string destination)
    {
        return FindNearest(edges, origin, new HashSet<string>(StringComparer.Ordinal) { destination }, out _);
    }

    /**
        <summary>
        Finds the lowest-cost path to any candidate using Dijkstra's algorithm. Road costs must be non-negative.
        </summary>
        <param name="edges">Game roads. Each road can be traversed in either direction at the same cost.</param>
        <param name="origin">UID of the starting node.</param>
        <param name="destinations">UIDs that can satisfy the selected destination.</param>
        <param name="reached">UID of the candidate reached, or null if none is reachable.</param>
        <returns>An ordered list of steps, an empty list if the origin is a candidate, or null if none is reachable.</returns>
        <exception cref="OverflowException">The accumulated movement cost exceeds the range of an integer.</exception>
    */
    public static List<RouteEdge> FindNearest(IEnumerable<RouteEdge> edges, string origin,
        HashSet<string> destinations, out string reached)
    {
        reached = null;
        if (destinations.Count == 0) return null;
        var outgoingEdgesByNode = new Dictionary<string, List<RouteEdge>>(StringComparer.Ordinal);
        foreach (var edge in edges)
        {
            // Both directions use the same movement cost and refer to the same map renderer.
            AddOutgoingEdge(outgoingEdgesByNode, edge);
            AddOutgoingEdge(outgoingEdgesByNode, new RouteEdge(edge.Uid, edge.To, edge.From, edge.Cost, edge.CanDraw, edge.MapLength));
        }

        var bestByNode = new Dictionary<string, (int Cost, int NegativeVisiblePrefix, double Distance)>(StringComparer.Ordinal)
            { [origin] = (0, -int.MaxValue, 0) };
        var incomingEdgeByNode = new Dictionary<string, RouteEdge>(StringComparer.Ordinal);
        // The sequence preserves discovery order when several queue entries have the same cost.
        var queue = new System.Collections.Generic.PriorityQueue<string,
            ((int Cost, int NegativeVisiblePrefix, double Distance) Score, long Sequence)>();
        long sequence = 0;
        queue.Enqueue(origin, (bestByNode[origin], sequence++));

        while (queue.TryDequeue(out var node, out var priority))
        {
            // A cheaper path may have been queued after this entry.
            if (priority.Score != bestByNode[node]) continue;
            if (destinations.Contains(node))
            {
                reached = node;
                var path = new List<RouteEdge>();
                while (incomingEdgeByNode.TryGetValue(node, out var step))
                {
                    path.Add(step);
                    node = step.From;
                }
                path.Reverse();
                return path;
            }
            if (!outgoingEdgesByNode.TryGetValue(node, out var outgoingEdges)) continue;
            foreach (var edge in outgoingEdges)
            {
                // A fully visible path wins an equal-cost tie; otherwise prefer a later first gap.
                int prefix = priority.Score.NegativeVisiblePrefix;
                if (!edge.CanDraw && prefix == -int.MaxValue) prefix = -priority.Score.Cost;
                double distance = prefix == -int.MaxValue ? priority.Score.Distance + edge.MapLength : 0;
                var candidate = (checked(priority.Score.Cost + edge.Cost), prefix, distance);
                if (bestByNode.TryGetValue(edge.To, out var best) && best.CompareTo(candidate) <= 0) continue;
                bestByNode[edge.To] = candidate;
                incomingEdgeByNode[edge.To] = edge;
                queue.Enqueue(edge.To, (candidate, sequence++));
            }
        }
        return null;
    }

    /**
        <summary>Returns the cumulative cost limits for green, yellow and violet route segments.</summary>
        <param name="normal">Normal movement points still available today.</param>
        <param name="marchRemaining">March points still available today.</param>
        <param name="marchMax">Effective maximum march points for the day.</param>
        <returns>The limits for normal movement, the first march tier and the full remaining budget.</returns>
    */
    public static (int Normal, int Moderate, int Total) Budgets(int normal, int marchRemaining, int marchMax)
    {
        // March already spent today counts against the first tier, which rounds half the maximum up.
        int marchSpent = Math.Max(0, marchMax - marchRemaining);
        int halfRoundedUp = marchMax / 2 + marchMax % 2;
        int moderateRemaining = Math.Min(marchRemaining, Math.Max(0, halfRoundedUp - marchSpent));
        return (normal, normal + moderateRemaining, normal + marchRemaining);
    }

    public static bool IsInsideEllipse(float x, float y, float halfWidth, float halfHeight)
    {
        if (!(halfWidth > 0) || !(halfHeight > 0)) return false;
        x /= halfWidth;
        y /= halfHeight;
        return x * x + y * y <= 1f;
    }

    private static void AddOutgoingEdge(Dictionary<string, List<RouteEdge>> outgoingEdgesByNode, RouteEdge edge)
    {
        if (!outgoingEdgesByNode.TryGetValue(edge.From, out var outgoingEdges))
        {
            outgoingEdges = new List<RouteEdge>();
            outgoingEdgesByNode.Add(edge.From, outgoingEdges);
        }
        outgoingEdges.Add(edge);
    }
}
