using System;
using System.Collections.Generic;
using BepInEx.Logging;
using UnityEngine;

/// <summary>Tracks the selected destination, computes routes from the current map and owns the overlay sprites.</summary>
internal sealed class RouteNavigator
{
    private static readonly Color Green = new Color32(53, 219, 120, 255);
    private static readonly Color Gold = new Color32(245, 213, 71, 255);
    private static readonly Color Violet = new Color32(193, 92, 240, 255);
    private readonly ManualLogSource traceLog;
    private readonly Dictionary<string, SpriteRenderer> overlay = new Dictionary<string, SpriteRenderer>(StringComparer.Ordinal);
    private readonly Dictionary<string, Line> liveLines = new Dictionary<string, Line>(StringComparer.Ordinal);
    private string destinationUid;
    private HashSet<string> areaCandidates;
    private string destinationName;
    private string lastOrigin;
    private (int Move, int March, int MarchMax) lastMovement;
    private List<RouteEdge> route;
    private bool dirty;
    private IntPtr mapPointer;
    private int lastDrawCount = -1;

    public RouteNavigator(ManualLogSource traceLog)
    {
        this.traceLog = traceLog;
    }

    /// <summary>Selects a single destination and schedules recalculation.</summary>
    /// <param name="node">Game node representing the destination.</param>
    /// <param name="title">Optional label for diagnostics. Defaults to the node's display name.</param>
    public void Select(Node node, string title = null)
    {
        if (node == null) return;
        string uid = node.GetUID();
        if (string.IsNullOrEmpty(uid)) return;
        var map = Map.Instance;
        if (map == null) return;
        mapPointer = map.Pointer;
        destinationName = title ?? node.GetName(false, false);
        destinationUid = uid;
        areaCandidates = null;
        dirty = true;
        traceLog?.LogInfo($"NAV_DESTINATION {destinationName} ({uid})");
    }

    /// <summary>Selects an area whose reachable entry will be chosen by movement cost.</summary>
    /// <param name="title">Chart marker title used in diagnostics.</param>
    /// <param name="candidates">Known node UIDs that can satisfy the destination.</param>
    public void SelectArea(string title, HashSet<string> candidates)
    {
        // Keep a valid selection when the newly selected area has no usable entry.
        var map = Map.Instance;
        if (map == null || candidates.Count == 0) return;
        mapPointer = map.Pointer;
        destinationName = $"Area: {title}";
        destinationUid = null;
        areaCandidates = candidates;
        dirty = true;
        traceLog?.LogInfo($"NAV_DESTINATION_AREA {title} candidates={candidates.Count}");
    }

    /// <summary>Marks the route for recalculation on the next eligible update.</summary>
    public void Invalidate() => dirty = true;

    /// <summary>Updates the active route when needed and draws its eligible segments on the travel map.</summary>
    /// <param name="caravan">Current caravan, which supplies the origin and movement budget.</param>
    /// <param name="map">Current game map, or null when the travel map is unavailable.</param>
    public void Update(Caravan caravan, Map map)
    {
        // A map replacement can invalidate the saved node IDs and native line references.
        if (map == null || (mapPointer != IntPtr.Zero && mapPointer != map.Pointer))
        {
            Reset();
            return;
        }
        if ((destinationUid == null && areaCandidates == null) || !map.IsVisible() ||
            (ChartUI.Instance != null && ChartUI.Instance.IsTop()))
        {
            // Hiding the travel map clears its sprites while keeping the selected destination.
            ClearOverlay();
            return;
        }

        // The native movement range becomes available once the travel map is initialized.
        var origin = caravan.curNode;
        if (origin == null || map.nodesInMovementRange == null || map.nodesInMovementRange.Count == 0) return;
        string uid = origin.GetUID();
        if (uid == destinationUid || (areaCandidates != null && areaCandidates.Contains(uid)))
        {
            traceLog?.LogInfo($"NAV_ARRIVED {destinationName}");
            Reset();
            return;
        }

        var movement = (Move: Math.Max(0, caravan.GetMove()), March: Math.Max(0, caravan.GetMarch()),
            MarchMax: Math.Max(0, caravan.GetMaxMarch()));
        if (dirty || lastOrigin != uid || lastMovement != movement || RouteWeightsChanged())
        {
            if (!Rebuild(uid)) return;
            lastOrigin = uid;
            lastMovement = movement;
            dirty = false;
        }
        Draw(movement);
    }

    private bool RouteWeightsChanged()
    {
        if (route == null) return false;
        foreach (var edge in route)
        {
            if (!liveLines.TryGetValue(edge.Uid, out var line) || line == null ||
                line.Movepoint != edge.Cost || line.IsHiddenForCostPurposes) return true;
        }
        return false;
    }

    private bool Rebuild(string origin)
    {
        var pool = Line.GetPool(false);
        if (pool == null || pool.Count == 0) return false;
        var edges = new List<RouteEdge>(pool.Count);
        // RouteSearch works with IDs and costs. Keep the matching game lines for drawing.
        liveLines.Clear();
        for (int i = 0; i < pool.Count; i++)
        {
            var line = pool[i];
            if (line == null || line.IsHiddenForCostPurposes) continue;
            var from = line.node1;
            var to = line.node2;
            int cost = line.Movepoint;
            if (from == null || to == null || cost < 0) continue;
            string uid = line.GetUID();
            string fromUid = from.GetUID();
            string toUid = to.GetUID();
            if (string.IsNullOrEmpty(uid) || string.IsNullOrEmpty(fromUid) || string.IsNullOrEmpty(toUid) ||
                !liveLines.TryAdd(uid, line)) continue;
            edges.Add(new RouteEdge(uid, fromUid, toUid, cost));
        }
        string areaEntry = null;
        route = areaCandidates == null
            ? RouteSearch.Find(edges, origin, destinationUid)
            : RouteSearch.FindNearest(edges, origin, areaCandidates, out areaEntry);
        lastDrawCount = -1;
        if (traceLog == null) return true;
        if (route == null)
        {
            traceLog.LogInfo($"NAV_ROUTE unavailable destination={destinationName}");
        }
        else
        {
            int cost = 0;
            foreach (var edge in route) cost += edge.Cost;
            string entry = areaEntry == null ? "" : $" entry={areaEntry}";
            traceLog.LogInfo($"NAV_ROUTE destination={destinationName} cost={cost} segments={route.Count}{entry}");
        }
        return true;
    }

    private void Draw((int Move, int March, int MarchMax) movement)
    {
        var wanted = new HashSet<string>(StringComparer.Ordinal);
        var limits = RouteSearch.Budgets(movement.Move, movement.March, movement.MarchMax);
        int spent = 0;
        if (route != null)
        {
            foreach (var edge in route)
            {
                // Every step counts toward the day's budget, even when its road cannot be drawn yet.
                spent += edge.Cost;
                if (spent > limits.Total) break;
                if (!liveLines.TryGetValue(edge.Uid, out var line) || line == null ||
                    !line.IsSeen() || !line.IsVisible()) continue;
                var native = line.Renderer;
                if (native == null || native.sprite == null || !native.enabled || !native.gameObject.activeInHierarchy) continue;
                wanted.Add(edge.Uid);
                if (!overlay.TryGetValue(edge.Uid, out var layer) || layer == null)
                {
                    var holder = new GameObject("VagrusRouteNavigator.Halo");
                    try
                    {
                        holder.transform.SetParent(native.transform, false);
                        layer = holder.AddComponent<SpriteRenderer>();
                        overlay[edge.Uid] = layer;
                    }
                    catch
                    {
                        UnityEngine.Object.Destroy(holder);
                        throw;
                    }
                }
                layer.sprite = native.sprite;
                layer.flipX = native.flipX;
                layer.flipY = native.flipY;
                layer.drawMode = native.drawMode;
                if (native.drawMode != SpriteDrawMode.Simple) layer.size = native.size;
                layer.sortingLayerID = native.sortingLayerID;
                // Draw behind the original sprite and widen the short axis to make a halo.
                layer.sortingOrder = native.sortingOrder - 1;
                var size = native.sprite.bounds.size;
                layer.transform.localScale = size.x >= size.y
                    ? new Vector3(1f, 1.65f, 1f)
                    : new Vector3(1.65f, 1f, 1f);
                layer.color = spent <= limits.Normal ? Green : spent <= limits.Moderate ? Gold : Violet;
            }
        }
        var expired = new List<string>();
        foreach (var entry in overlay)
        {
            if (wanted.Contains(entry.Key)) continue;
            if (entry.Value != null) UnityEngine.Object.Destroy(entry.Value.gameObject);
            expired.Add(entry.Key);
        }
        foreach (var uid in expired) overlay.Remove(uid);
        if (traceLog != null && wanted.Count != lastDrawCount)
        {
            lastDrawCount = wanted.Count;
            traceLog.LogInfo($"NAV_OVERLAY destination={destinationName} lines={wanted.Count} budgets={limits.Normal}/{limits.Moderate}/{limits.Total}");
        }
    }

    public void Reset()
    {
        ClearOverlay();
        destinationUid = null;
        areaCandidates = null;
        destinationName = null;
        lastOrigin = null;
        route = null;
        liveLines.Clear();
        mapPointer = IntPtr.Zero;
    }

    private void ClearOverlay()
    {
        foreach (var layer in overlay.Values)
        {
            if (layer != null) UnityEngine.Object.Destroy(layer.gameObject);
        }
        overlay.Clear();
    }
}
