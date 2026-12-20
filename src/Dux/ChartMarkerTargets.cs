using System;
using System.Collections.Generic;
using BepInEx.Logging;
using UnityEngine;

/**
    <summary>Turns a visible Chart marker into a point destination or a set of known area entries.</summary>
*/
internal static class ChartMarkerTargets
{
    /**
        <summary>Applies a visible marker selection when it provides a usable destination.</summary>
        <param name="chart">Chart containing the marker and visible points of interest.</param>
        <param name="marker">Point or search area selected by the player.</param>
        <param name="navigator">Navigator that receives the resolved destination.</param>
        <param name="log">Logger for projection failures.</param>
        <param name="traceLog">Optional logger for marker selection details.</param>
    */
    public static void Select(ChartUI chart, POIAreaMarker marker, RouteNavigator navigator,
        ManualLogSource log, ManualLogSource traceLog)
    {
        // The hook captured visibility before invoking the native click handler.
        if (marker == null) return;

        string title = string.IsNullOrWhiteSpace(marker.Title) ? "Chart marker" : marker.Title;
        var candidateNodeUids = new HashSet<string>(StringComparer.Ordinal);
        float markerRadius = marker.Range;
        var markerNode = marker.Node;
        if (!float.IsFinite(markerRadius) || markerRadius < 0f)
        {
            traceLog?.LogInfo($"NAV_MARKER unavailable title={title} reason=invalid-range");
            navigator.Reset();
            return;
        }

        // A zero-radius marker has a single destination, provided the Chart exposes it.
        if (markerRadius == 0f)
        {
            // A visible exact quest marker is itself a public destination, even without a separate POI.
            if (markerNode != null && !string.IsNullOrEmpty(markerNode.GetUID()))
            {
                traceLog?.LogInfo($"NAV_MARKER point title={title} type={marker.GetMarkerType()}");
                navigator.Select(markerNode, title);
            }
            else
            {
                traceLog?.LogInfo($"NAV_MARKER unavailable title={title} reason=no-public-point");
                navigator.Reset();
            }
            return;
        }

        var circle = GetVisibleCircle(marker.circlePreview, marker.circleNormal);
        bool projectedRoadNodes = false;
        if (circle != null)
        {
            var rect = circle.rect;
            var chartPois = chart.pois;
            if (chartPois != null)
            {
                var anchors = new List<(Node Node, Transform Icon)>();
                for (int i = 0; i < chartPois.Count; i++)
                {
                    var poi = chartPois[i];
                    if (poi == null || !poi.visible || poi.unknown || poi.node == null || !poi.node.IsSeen()) continue;

                    var iconHolder = poi.iconHolder;
                    if (iconHolder == null || !iconHolder.activeInHierarchy) continue;
                    anchors.Add((poi.node, iconHolder.transform));
                    if (Contains(circle, rect, iconHolder.transform.position))
                        AddCandidate(candidateNodeUids, poi.node);
                }
                try
                {
                    projectedRoadNodes = AddRoadNodes(chart, circle, rect, anchors, candidateNodeUids);
                }
                catch (Exception error)
                {
                    log.LogWarning($"NAV_MARKER_PROJECTION unavailable: {error.Message}");
                }
            }
        }

        // If the marker circle is unavailable, fall back to its node when the Chart exposes it.
        if (circle == null && markerNode != null && markerNode.IsSeen() && IsPublicPoint(markerNode, chart))
            AddCandidate(candidateNodeUids, markerNode);

        traceLog?.LogInfo($"NAV_MARKER area title={title} type={marker.GetMarkerType()} range={markerRadius} " +
            $"circle={circle != null} projection={projectedRoadNodes} visibleCandidates={candidateNodeUids.Count}");
        string exactNodeUid = null;
        try { exactNodeUid = ReadOriginalDestination(marker, traceLog); }
        catch (Exception error) { traceLog?.LogWarning($"NAV_MARKER_TARGET unavailable: {error.Message}"); }
        if (candidateNodeUids.Count != 0)
        {
            navigator.SelectArea(title, candidateNodeUids, exactNodeUid);
        }
        else if (markerNode != null && !string.IsNullOrEmpty(markerNode.GetUID()))
        {
            // A visible area can be planned towards before its enclosing roads have been discovered.
            // Use the Chart marker's anchor and leave road discovery to the travel overlay.
            traceLog?.LogInfo($"NAV_MARKER anchor title={title} node={markerNode.GetUID()} seen={markerNode.IsSeen()} " +
                "reason=no-known-area-entry");
            candidateNodeUids.Add(markerNode.GetUID());
            navigator.SelectArea(title, candidateNodeUids, exactNodeUid);
        }
        else
        {
            traceLog?.LogInfo($"NAV_MARKER unavailable title={title} reason=no-area-entry-or-anchor");
            navigator.Reset();
        }
    }

    /**
        <summary>Reads the original native objective node before the chart's search-area displacement.</summary>
    */
    private static string ReadOriginalDestination(POIAreaMarker marker, ManualLogSource traceLog)
    {
        var journalMarker = marker.JournalMarker;
        var task = marker.TaskInstance;
        var passenger = marker.Passenger ?? task?.passenger;
        var original = journalMarker?.GetMarkerNode(false) ?? marker.NodeOriginal;
        Node exact = original;
        if (passenger?.destNode != null)
            exact = passenger.destNode;
        else if (task != null)
        {
            var targets = task.targetNodes;
            // A task can have several actual targets. Only resolve a unique target or one explicitly bound to this marker.
            if (targets != null && targets.Count > 0)
            {
                exact = targets.Count == 1 ? targets[0] : null;
                for (int i = 0; exact == null && i < targets.Count; i++)
                    if (targets[i]?.GetUID() == original?.GetUID()) exact = targets[i];
            }
            else if (task.destNode != null) exact = task.destNode;
        }
        traceLog?.LogInfo($"NAV_MARKER_TARGET title={marker.Title} markerType={journalMarker?.type} " +
            $"display={marker.Node?.GetUID()} original={marker.NodeOriginal?.GetUID()} configured={journalMarker?.node?.GetUID()} " +
            $"random={journalMarker?.randomNode?.GetUID()} taskDestination={task?.destNode?.GetUID()} " +
            $"taskTargets={task?.targetNodes?.Count} passenger={passenger?.destNode?.GetUID()} resolved={exact?.GetUID()}");
        return exact?.GetUID();
    }

    private static bool AddRoadNodes(ChartUI chart, RectTransform circle, Rect rect,
        List<(Node Node, Transform Icon)> anchors, HashSet<string> candidateNodeUids)
    {
        if (anchors.Count < 3) return false;
        var frames = new[] { chart.poiHolder, chart.tileHolder, chart.childHolder?.transform,
            anchors[0].Icon.parent, chart.transform };
        // Use the visible icons to validate a projection frame before testing unlabelled road nodes.
        // Require separated anchors so overlapping icons cannot validate an incorrect frame.
        float tolerance = Math.Min(rect.width, rect.height) * 0.025f;
        foreach (var frame in frames)
        {
            if (frame == null) continue;
            bool matchesObservedIcons = true;
            bool hasSeparatedAnchors = false;
            var firstIconPosition = circle.InverseTransformPoint(anchors[0].Icon.position);
            for (int i = 0; i < anchors.Count && i < 8; i++)
            {
                var observed = circle.InverseTransformPoint(anchors[i].Icon.position);
                var projected = circle.InverseTransformPoint(frame.TransformPoint(chart.GetNodePosition(anchors[i].Node)));
                if (!(DistanceSquared(observed, projected) <= tolerance * tolerance))
                {
                    matchesObservedIcons = false;
                    break;
                }
                if (DistanceSquared(firstIconPosition, observed) > tolerance * tolerance * 100f)
                    hasSeparatedAnchors = true;
            }
            if (!matchesObservedIcons || !hasSeparatedAnchors) continue;

            var pool = Node.GetPool(false);
            if (pool == null) return false;
            for (int i = 0; i < pool.Count; i++)
            {
                var node = pool[i];
                if (node != null && node.IsSeen() &&
                    Contains(circle, rect, frame.TransformPoint(chart.GetNodePosition(node))))
                    AddCandidate(candidateNodeUids, node);
            }
            return true;
        }
        return false;
    }

    private static bool Contains(RectTransform circle, Rect rect, Vector3 world)
    {
        // Test in the circle's local coordinates to account for the Chart's transforms.
        var position = circle.InverseTransformPoint(world);
        return RouteSearch.IsInsideEllipse(position.x - rect.center.x, position.y - rect.center.y,
            rect.width / 2f, rect.height / 2f);
    }

    private static float DistanceSquared(Vector3 left, Vector3 right)
    {
        float x = left.x - right.x;
        float y = left.y - right.y;
        return x * x + y * y;
    }

    private static bool IsPublicPoint(Node node, ChartUI chart)
    {
        if (node == null) return false;
        var poi = chart.FindPOI(node);
        return poi != null && poi.visible && !poi.unknown;
    }

    private static RectTransform GetVisibleCircle(GameObject preview, GameObject normal)
    {
        if (preview != null && preview.activeInHierarchy)
        {
            var rect = preview.GetComponent<RectTransform>();
            if (rect != null && rect.rect.width > 0f && rect.rect.height > 0f) return rect;
        }
        if (normal == null || !normal.activeInHierarchy) return null;
        var normalRect = normal.GetComponent<RectTransform>();
        return normalRect != null && normalRect.rect.width > 0f && normalRect.rect.height > 0f
            ? normalRect : null;
    }

    private static void AddCandidate(HashSet<string> candidateNodeUids, Node node)
    {
        string uid = node.GetUID();
        if (!string.IsNullOrEmpty(uid)) candidateNodeUids.Add(uid);
    }
}
