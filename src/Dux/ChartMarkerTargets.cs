using System;
using System.Collections.Generic;
using BepInEx.Logging;
using UnityEngine;

/// <summary>Turns a visible Chart marker into a point destination or a set of known area entries.</summary>
internal static class ChartMarkerTargets
{
    /// <summary>Applies a visible marker selection when it provides a usable destination.</summary>
    /// <param name="chart">Chart containing the marker and visible points of interest.</param>
    /// <param name="marker">Point or search area selected by the player.</param>
    /// <param name="navigator">Navigator that receives the resolved destination.</param>
    /// <param name="log">Logger for projection failures.</param>
    /// <param name="traceLog">Optional logger for marker selection details.</param>
    public static void Select(ChartUI chart, POIAreaMarker marker, RouteNavigator navigator,
        ManualLogSource log, ManualLogSource traceLog)
    {
        if (marker == null || !marker.Visible || !chart.IsTop()) return;

        string title = string.IsNullOrWhiteSpace(marker.Title) ? "Chart marker" : marker.Title;
        var candidates = new HashSet<string>(StringComparer.Ordinal);
        float range = marker.Range;
        var shownNode = marker.Node;
        if (!float.IsFinite(range) || range < 0f)
        {
            traceLog?.LogInfo($"NAV_MARKER unavailable title={title} reason=invalid-range");
            return;
        }

        // A zero-radius marker has a single destination, provided the Chart exposes it.
        if (range == 0f)
        {
            if (IsPublicPoint(shownNode, chart))
            {
                traceLog?.LogInfo($"NAV_MARKER point title={title} type={marker.GetMarkerType()}");
                navigator.Select(shownNode, title);
            }
            else traceLog?.LogInfo($"NAV_MARKER unavailable title={title} reason=no-public-point");
            return;
        }

        var circle = GetVisibleCircle(marker.circlePreview, marker.circleNormal);
        bool projectedRoadNodes = false;
        if (circle != null)
        {
            var rect = circle.rect;
            var points = chart.pois;
            if (points != null)
            {
                var anchors = new List<(Node Node, Transform Icon)>();
                for (int i = 0; i < points.Count; i++)
                {
                    var poi = points[i];
                    if (poi == null || !poi.visible || poi.unknown || poi.node == null || !poi.node.IsSeen()) continue;

                    var anchor = poi.iconHolder;
                    if (anchor == null || !anchor.activeInHierarchy) continue;
                    anchors.Add((poi.node, anchor.transform));
                    if (Contains(circle, rect, anchor.transform.position))
                        Add(candidates, poi.node);
                }
                try
                {
                    projectedRoadNodes = AddRoadNodes(chart, circle, rect, anchors, candidates);
                }
                catch (Exception error)
                {
                    log.LogWarning($"NAV_MARKER_PROJECTION unavailable: {error.Message}");
                }
            }
        }

        // If the marker circle is unavailable, fall back to its node when the Chart exposes it.
        if (circle == null && shownNode != null && shownNode.IsSeen() && IsPublicPoint(shownNode, chart))
            Add(candidates, shownNode);

        traceLog?.LogInfo($"NAV_MARKER area title={title} type={marker.GetMarkerType()} range={range} " +
            $"circle={circle != null} projection={projectedRoadNodes} visibleCandidates={candidates.Count}");
        if (candidates.Count != 0) navigator.SelectArea(title, candidates);
        else traceLog?.LogInfo($"NAV_MARKER unavailable title={title} reason=no-known-area-entry");
    }

    private static bool AddRoadNodes(ChartUI chart, RectTransform circle, Rect rect,
        List<(Node Node, Transform Icon)> anchors, HashSet<string> candidates)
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
            bool matches = true;
            bool distinct = false;
            var first = circle.InverseTransformPoint(anchors[0].Icon.position);
            for (int i = 0; i < anchors.Count && i < 8; i++)
            {
                var observed = circle.InverseTransformPoint(anchors[i].Icon.position);
                var projected = circle.InverseTransformPoint(frame.TransformPoint(chart.GetNodePosition(anchors[i].Node)));
                if (!(DistanceSquared(observed, projected) <= tolerance * tolerance))
                {
                    matches = false;
                    break;
                }
                if (DistanceSquared(first, observed) > tolerance * tolerance * 100f) distinct = true;
            }
            if (!matches || !distinct) continue;

            var pool = Node.GetPool(false);
            if (pool == null) return false;
            for (int i = 0; i < pool.Count; i++)
            {
                var node = pool[i];
                if (node != null && node.IsSeen() &&
                    Contains(circle, rect, frame.TransformPoint(chart.GetNodePosition(node))))
                    Add(candidates, node);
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

    private static void Add(HashSet<string> candidates, Node node)
    {
        string uid = node.GetUID();
        if (!string.IsNullOrEmpty(uid)) candidates.Add(uid);
    }
}
