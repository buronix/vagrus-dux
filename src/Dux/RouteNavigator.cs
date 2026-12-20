using System;
using System.Collections.Generic;
using System.Text;
using BepInEx.Logging;
using UnityEngine;

/**
    <summary>Tracks the selected destination, computes routes from the current map and owns the overlay sprites.</summary>
*/
internal sealed class RouteNavigator
{
    private static readonly Color Green = new Color32(53, 219, 120, 255);
    private static readonly Color Gold = new Color32(245, 213, 71, 255);
    private static readonly Color Violet = new Color32(193, 92, 240, 255);
    private readonly ManualLogSource traceLog;
    private readonly SafePassageSettings safePassage;
    private readonly Dictionary<string, SpriteRenderer> overlayByLineUid = new Dictionary<string, SpriteRenderer>(StringComparer.Ordinal);
    private readonly Dictionary<string, Line> liveLinesByUid = new Dictionary<string, Line>(StringComparer.Ordinal);
    private string destinationUid;
    private HashSet<string> areaCandidateUids;
    private string destinationName;
    private string lastOriginUid;
    private (int Move, int March, int MarchMax) lastMovement;
    private List<RouteEdge> route;
    private bool routeNeedsRebuild;
    private IntPtr mapPointer;
    private bool wasMoving;
    private string lastOverlaySnapshot;
    private ArenasNegrasPassage passage;
    private float nextPassageCheck;
    private string passageEvidence;

    private HashSet<string> ActiveAreaCandidates => safePassage.SpoilerDestinations && destinationUid != null
        ? null : areaCandidateUids;

    public RouteNavigator(ManualLogSource traceLog, SafePassageSettings safePassage)
    {
        this.traceLog = traceLog;
        this.safePassage = safePassage;
    }

    /**
        <summary>Selects a single destination and schedules recalculation.</summary>
        <param name="node">Game node representing the destination.</param>
        <param name="title">Optional label for diagnostics. Defaults to the node's display name.</param>
    */
    public void Select(Node node, string title = null)
    {
        if (node == null) return;
        string uid = node.GetUID();
        if (string.IsNullOrEmpty(uid)) return;
        var map = Map.Instance;
        if (map == null) return;
        // Clear any previous route immediately. The next update may be delayed by movement or range recalculation.
        ClearOverlay();
        mapPointer = map.Pointer;
        destinationName = title ?? node.GetName(false, false);
        destinationUid = uid;
        areaCandidateUids = null;
        routeNeedsRebuild = true;
        traceLog?.LogInfo($"NAV_DESTINATION {destinationName} ({uid})");
    }

    /**
        <summary>Selects an area whose reachable entry will be chosen by movement cost.</summary>
        <param name="title">Chart marker title used in diagnostics.</param>
        <param name="candidateNodeUids">Known node UIDs that can satisfy the destination.</param>
        <param name="exactNodeUid">Original objective node used only when spoiler destinations are enabled.</param>
    */
    public void SelectArea(string title, HashSet<string> candidateNodeUids, string exactNodeUid = null)
    {
        // Keep a valid selection when the newly selected area has no usable entry.
        var map = Map.Instance;
        if (map == null || candidateNodeUids.Count == 0) return;
        ClearOverlay();
        mapPointer = map.Pointer;
        destinationName = $"Area: {title}";
        destinationUid = exactNodeUid;
        areaCandidateUids = candidateNodeUids;
        routeNeedsRebuild = true;
        traceLog?.LogInfo($"NAV_DESTINATION_AREA {title} candidates={candidateNodeUids.Count}");
    }

    /**
        <summary>Marks the route for recalculation on the next eligible update.</summary>
    */
    public void Invalidate() => routeNeedsRebuild = true;

    /**
        <summary>Updates the active route when needed and draws its eligible segments on the travel map.</summary>
        <param name="caravan">Current caravan, which supplies the origin and movement budget.</param>
        <param name="map">Current game map, or null when the travel map is unavailable.</param>
    */
    public void Update(Caravan caravan, Map map)
    {
        // A map replacement can invalidate the saved node IDs and native line references.
        if (map == null || (mapPointer != IntPtr.Zero && mapPointer != map.Pointer))
        {
            Reset();
            return;
        }
        if ((destinationUid == null && areaCandidateUids == null) || !map.IsVisible() ||
            (ChartUI.Instance != null && ChartUI.Instance.IsTop()))
        {
            // Hiding the travel map clears its sprites while keeping the selected destination.
            ClearOverlay();
            return;
        }

        // The game can charge a road before curNode advances to the end of that road.
        // Keep the last overlay until the native movement action finishes.
        bool moving = caravan.IsMoving();
        if (moving != wasMoving)
        {
            wasMoving = moving;
            traceLog?.LogInfo($"NAV_OVERLAY_MOTION moving={moving} origin={caravan.curNode?.GetUID()} " +
                $"move={caravan.GetMove()} march={caravan.GetMarch()}/{caravan.GetMaxMarch()}");
        }
        if (moving) return;

        // The native movement range becomes available once the travel map is initialized.
        var origin = caravan.curNode;
        if (origin == null || map.nodesInMovementRange == null || map.nodesInMovementRange.Count == 0) return;
        string originUid = origin.GetUID();
        var activeArea = ActiveAreaCandidates;
        if (activeArea == null ? originUid == destinationUid : activeArea.Contains(originUid))
        {
            traceLog?.LogInfo($"NAV_ARRIVED {destinationName}");
            Reset();
            return;
        }

        // Narrative requirements can change even while the caravan remains on the same node.
        // Check the journal gate periodically and immediately when a destination is selected.
        RefreshSafePassage();
        var movement = (Move: Math.Max(0, caravan.GetMove()), March: Math.Max(0, caravan.GetMarch()),
            MarchMax: Math.Max(0, caravan.GetMaxMarch()));
        if (routeNeedsRebuild || lastOriginUid != originUid || lastMovement != movement || RouteWeightsChanged())
        {
            if (!Rebuild(originUid)) return;
            lastOriginUid = originUid;
            lastMovement = movement;
            routeNeedsRebuild = false;
        }
        Draw(movement);
    }

    private bool RouteWeightsChanged()
    {
        if (route == null) return false;
        foreach (var edge in route)
        {
            if (!liveLinesByUid.TryGetValue(edge.Uid, out var line) || line == null ||
                line.Movepoint != edge.Cost || line.IsHiddenForCostPurposes) return true;
        }
        return false;
    }

    private bool Rebuild(string originUid)
    {
        var pool = Line.GetPool(false);
        if (pool == null || pool.Count == 0) return false;
        var edges = new List<RouteEdge>(pool.Count);
        var excludedByPassage = traceLog != null && passage?.DenialPossible == true ? new List<RouteEdge>() : null;
        // Avoid locations where the denial may trigger on future travel, regardless of today's event cooldown.
        var build = Game.build;
        var allowedAccess = new Dictionary<BuildAccess, bool>();
        bool Allows(BuildAccess access)
        {
            if (build == null) return true;
            if (!allowedAccess.TryGetValue(access, out bool allowed))
                allowedAccess[access] = allowed = build.TestAccess(access);
            return allowed;
        }
        // RouteSearch works with IDs and costs. Keep the matching game lines for drawing.
        liveLinesByUid.Clear();
        for (int i = 0; i < pool.Count; i++)
        {
            var line = pool[i];
            if (line == null || line.IsHiddenForCostPurposes) continue;
            var from = line.node1;
            var to = line.node2;
            int cost = line.Movepoint;
            if (from == null || to == null || cost < 0 || !Allows(from.access) || !Allows(to.access)) continue;
            string uid = line.GetUID();
            string fromUid = from.GetUID();
            string toUid = to.GetUID();
            if (string.IsNullOrEmpty(uid) || string.IsNullOrEmpty(fromUid) || string.IsNullOrEmpty(toUid)) continue;
            if (passage != null && (passage.Denies(from, fromUid, originUid) || passage.Denies(to, toUid, originUid)))
            {
                excludedByPassage?.Add(new RouteEdge(uid, fromUid, toUid, cost,
                    TryGetRoadRenderer(line, out _, out _), line.normalizedLength));
                continue;
            }
            if (!liveLinesByUid.TryAdd(uid, line)) continue;
            edges.Add(new RouteEdge(uid, fromUid, toUid, cost, TryGetRoadRenderer(line, out _, out _), line.normalizedLength));
        }
        string areaEntryUid = null;
        var activeArea = ActiveAreaCandidates;
        route = activeArea == null
            ? RouteSearch.Find(edges, originUid, destinationUid)
            : RouteSearch.FindNearest(edges, originUid, activeArea, out areaEntryUid);
        if (traceLog == null) return true;
        if (route == null)
        {
            traceLog.LogInfo($"NAV_ROUTE unavailable destination={destinationName} origin={originUid} " +
                $"target={(activeArea == null ? destinationUid : string.Join(",", activeArea))} " +
                $"safePassage={safePassage.Enabled} denialPossible={passage?.DenialPossible}");
            if (excludedByPassage is { Count: > 0 })
            {
                edges.AddRange(excludedByPassage);
                var unfiltered = activeArea == null
                    ? RouteSearch.Find(edges, originUid, destinationUid)
                    : RouteSearch.FindNearest(edges, originUid, activeArea, out _);
                int cost = 0;
                if (unfiltered != null)
                    foreach (var edge in unfiltered) cost += edge.Cost;
                // This comparison is diagnostic only; the excluded roads are never added to the overlay.
                traceLog.LogInfo($"NAV_SAFE_PASSAGE_COMPARISON excludedEdges={excludedByPassage.Count} " +
                    $"routeWithoutFilter={unfiltered != null} cost={(unfiltered != null ? cost : -1)}");
            }
        }
        else
        {
            int cost = 0;
            foreach (var edge in route) cost += edge.Cost;
            string entry = areaEntryUid == null ? "" : $" entry={areaEntryUid}";
            string mode = areaCandidateUids == null ? "point" : activeArea == null ? "spoiler" : "area";
            traceLog.LogInfo($"NAV_ROUTE destination={destinationName} cost={cost} segments={route.Count}{entry} " +
                $"mode={mode} target={areaEntryUid ?? destinationUid}");
        }
        return true;
    }

    /**
        <summary>Invalidates the selected route whenever the native journal gate changes.</summary>
    */
    private void RefreshSafePassage()
    {
        if (!safePassage.Enabled)
        {
            if (passage != null) routeNeedsRebuild = true;
            passage = null;
            nextPassageCheck = 0;
            passageEvidence = null;
            return;
        }
        if (!routeNeedsRebuild && Time.unscaledTime < nextPassageCheck) return;
        nextPassageCheck = Time.unscaledTime + 1;
        var current = new ArenasNegrasPassage();
        if (passage == null || passage.DenialPossible != current.DenialPossible)
            routeNeedsRebuild = true;
        passage = current;
        if (traceLog != null && passageEvidence != current.JournalEvidence)
        {
            passageEvidence = current.JournalEvidence;
            traceLog.LogInfo($"NAV_SAFE_PASSAGE denialPossible={current.DenialPossible} {passageEvidence}");
        }
    }

    private static bool TryGetRoadRenderer(Line line, out SpriteRenderer renderer, out string reason)
    {
        renderer = null;
        if (line == null)
            reason = "missing-line";
        else if (!line.IsSeen())
            reason = "unseen";
        else if (!line.IsVisible())
            reason = "not-visible";
        else
        {
            renderer = line.Renderer;
            if (renderer != null && renderer.sprite != null && renderer.enabled && renderer.gameObject.activeInHierarchy)
            {
                reason = null;
                return true;
            }
            reason = "renderer";
        }
        return false;
    }

    private void Draw((int Move, int March, int MarchMax) movement)
    {
        var drawableLineUids = new HashSet<string>(StringComparer.Ordinal);
        var movementLimits = RouteSearch.Budgets(movement.Move, movement.March, movement.MarchMax);
        var drawnSegments = traceLog == null ? null : new StringBuilder();
        string firstSkipped = route == null ? "no-route" : null;
        int cumulativeCost = 0;
        if (route != null)
        {
            foreach (var edge in route)
            {
                // Paint the continuous prefix within today's budget.
                cumulativeCost += edge.Cost;
                if (cumulativeCost > movementLimits.Total)
                {
                    if (drawnSegments != null) firstSkipped ??= $"budget:{edge.Uid}:{cumulativeCost}";
                    break;
                }
                liveLinesByUid.TryGetValue(edge.Uid, out var line);
                if (!TryGetRoadRenderer(line, out var native, out string reason))
                {
                    if (drawnSegments != null) firstSkipped = $"{reason}:{edge.Uid}";
                    break;
                }
                drawableLineUids.Add(edge.Uid);
                if (!overlayByLineUid.TryGetValue(edge.Uid, out var layer) || layer == null)
                {
                    var holder = new GameObject("VagrusRouteNavigator.Halo");
                    try
                    {
                        holder.transform.SetParent(native.transform, false);
                        layer = holder.AddComponent<SpriteRenderer>();
                        overlayByLineUid[edge.Uid] = layer;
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
                var (tint, color) = cumulativeCost <= movementLimits.Normal ? (Green, "green") :
                    cumulativeCost <= movementLimits.Moderate ? (Gold, "yellow") : (Violet, "violet");
                layer.color = tint;
                drawnSegments?.Append($" {edge.Uid}:{edge.Cost}:{cumulativeCost}:{color}");
            }
        }
        var expiredLineUids = new List<string>();
        foreach (var entry in overlayByLineUid)
        {
            if (drawableLineUids.Contains(entry.Key)) continue;
            if (entry.Value != null) UnityEngine.Object.Destroy(entry.Value.gameObject);
            expiredLineUids.Add(entry.Key);
        }
        foreach (var uid in expiredLineUids) overlayByLineUid.Remove(uid);
        if (drawnSegments != null)
        {
            string snapshot = $"destination={destinationName} origin={lastOriginUid} lines={drawableLineUids.Count} " +
                $"budgets={movementLimits.Normal}/{movementLimits.Moderate}/{movementLimits.Total} " +
                $"firstSkipped={firstSkipped ?? "-"} segments={drawnSegments}";
            if (snapshot != lastOverlaySnapshot)
            {
                lastOverlaySnapshot = snapshot;
                traceLog.LogInfo($"NAV_OVERLAY {snapshot}");
            }
        }
    }

    public void Reset()
    {
        ClearOverlay();
        destinationUid = null;
        areaCandidateUids = null;
        destinationName = null;
        lastOriginUid = null;
        route = null;
        wasMoving = false;
        liveLinesByUid.Clear();
        mapPointer = IntPtr.Zero;
    }

    private void ClearOverlay()
    {
        foreach (var layer in overlayByLineUid.Values)
        {
            if (layer != null) UnityEngine.Object.Destroy(layer.gameObject);
        }
        overlayByLineUid.Clear();
        lastOverlaySnapshot = null;
    }
}
