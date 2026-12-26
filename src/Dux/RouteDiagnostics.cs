using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;

/**
    <summary>Registers the game's navigation hooks and the optional diagnostic hooks.</summary>
*/
[BepInPlugin(PluginId, "Vagrus Dux", "0.8.1")]
public sealed class RouteDiagnostics : BasePlugin
{
    // BepInEx uses the plugin ID as the configuration key. Keep it stable across releases.
    private const string PluginId = "local.vagrus.route-navigator.diagnostics";
    private static readonly Stopwatch Clock = Stopwatch.StartNew();
    private static ManualLogSource logger;
    private static ManualLogSource traceLog;
    private static long nextSampleMilliseconds;
    private static string lastTravelSnapshot;
    private static string lastChartSelection;
    private static bool travelErrorLogged;
    private static bool chartErrorLogged;
    private static bool edgeErrorLogged;
    private static bool clickErrorLogged;
    private static readonly HashSet<string> LoggedRouteEdges = new HashSet<string>();
    private static bool hasObservedNodeClick;
    private static GraphExport graphExport;
    private static RouteNavigator navigator;
    private static bool navigatorUpdatesDisabled;
    private static CampDiagnostics campDiagnostics;
    private static bool markerErrorLogged;
    private static (ChartUI Chart, POIAreaMarker Marker, long ExpiresAt) pendingMarkerClick;
    private static SafePassageSettings safePassage;

    public override void Load()
    {
        logger = Log;
        var harmony = new Harmony(PluginId);
        var traceEnabled = Config.Bind("Diagnostics", "Enabled", false,
            "Enable local diagnostic hooks and verbose navigation logs on the next launch.").Value;
        var traceCamp = Config.Bind("Diagnostics", "TraceCamp", true,
            "Include camp traces when Diagnostics.Enabled is true.").Value;
        traceLog = traceEnabled ? logger : null;
        if (Config.Bind("Graph", "ExportOnLoad", false, "Export one native graph snapshot per launch.").Value)
            graphExport = new GraphExport(logger);
        if (Config.Bind("Navigator", "Enabled", true, "Select a destination from the native Chart.").Value)
        {
            safePassage = new SafePassageSettings();
            safePassage.Refresh();
            navigator = new RouteNavigator(traceLog, safePassage);
        }
        if (traceEnabled)
        {
            if (traceCamp)
            {
                campDiagnostics = new CampDiagnostics(logger);
                TryPatch(harmony, typeof(CampUI), nameof(CampUI.ButtonEndDay), null, nameof(BeforeEndDay));
            }
            TryPatch(harmony, typeof(ChartUI), nameof(ChartUI.UpdatePOIBox), nameof(AfterPoiBoxUpdate));
            TryPatch(harmony, typeof(Node), nameof(Node.Click), nameof(AfterNodeClick), nameof(BeforeNodeClick));
            TryPatch(harmony, typeof(Caravan), nameof(Caravan.UpdateRouteColor), nameof(AfterRouteColor));
        }
        if (navigator != null || traceEnabled || graphExport != null)
            TryPatch(harmony, typeof(Caravan), nameof(Caravan.LateUpdate), nameof(AfterCaravanUpdate));
        if (navigator != null)
        {
            TryPatch(harmony, typeof(ChartUI), nameof(ChartUI.ClickPOI), nameof(AfterChartClick), nameof(BeforeChartClick));
            TryPatch(harmony, typeof(ChartUI), nameof(ChartUI.OnMarkerClicked), nameof(AfterMarkerClick), nameof(BeforeMarkerClick));
            TryPatch(harmony, typeof(Line), nameof(Line.UpdateDistances), nameof(AfterNavigationChanged));
            TryPatch(harmony, typeof(Line), nameof(Line.RefreshNotCrossableCosts), nameof(AfterNavigationChanged));
            TryPatch(harmony, typeof(Caravan), nameof(Caravan.RefreshMovementPoints), nameof(AfterNavigationChanged));
        }
        logger.LogInfo($"Vagrus Dux ready. Safe Passage={safePassage?.Enabled}, Spoiler destinations={safePassage?.SpoilerDestinations}");
    }

    /** <summary>Selects a discovered settlement in Dux via its game UID on the game thread.</summary> */
    public bool TrySelectDestination(string nodeUid)
    {
        if (navigator == null || navigatorUpdatesDisabled || string.IsNullOrEmpty(nodeUid) || Map.Instance == null)
            return false;
        var node = Node.FindByUID(nodeUid);
        if (node == null || !node.IsSettlement() || !node.IsSeen() || !node.IsAvailableInOpenWorld)
            return false;
        pendingMarkerClick = default;
        navigator.Select(node);
        traceLog?.LogInfo($"NAV_EXTERNAL_DESTINATION {nodeUid}");
        return true;
    }

    private static void TryPatch(Harmony harmony, Type targetType, string targetMethodName,
        string postfixMethodName, string prefixMethodName = null)
    {
        try
        {
            var targetMethod = AccessTools.Method(targetType, targetMethodName)
                ?? throw new MissingMethodException(targetType.FullName, targetMethodName);
            harmony.Patch(targetMethod,
                prefix: prefixMethodName == null ? null : new HarmonyMethod(typeof(RouteDiagnostics), prefixMethodName),
                postfix: postfixMethodName == null ? null : new HarmonyMethod(typeof(RouteDiagnostics), postfixMethodName));
            traceLog?.LogInfo($"Hook attached: {targetType.Name}.{targetMethodName}");
        }
        catch (Exception error)
        {
            logger.LogError($"Hook failed: {targetType.Name}.{targetMethodName}: {error}");
        }
    }

    public static void AfterCaravanUpdate(Caravan __instance)
    {
        // LateUpdate runs every frame. Share a 500 ms interval across navigation and diagnostics.
        if (Clock.ElapsedMilliseconds < nextSampleMilliseconds) return;
        nextSampleMilliseconds = Clock.ElapsedMilliseconds + 500;
        if (safePassage?.Refresh() == true)
        {
            navigator.Invalidate();
            logger.LogInfo($"Vagrus Dux Safe Passage={safePassage.Enabled}, Spoiler destinations={safePassage.SpoilerDestinations}. Recalculating the active route.");
        }
        campDiagnostics?.Observe(__instance);

        try
        {
            var map = Map.Instance;
            RetryMarkerClick();
            UpdateNavigator(__instance, map);
            if (graphExport == null && traceLog == null) return;
            if (map == null || !map.IsVisible()) return;

            var origin = __instance.curNode;
            if (origin == null) return;
            graphExport?.TryCapture(__instance, origin, map);
            if (traceLog == null) return;

            var target = __instance.targetNode;
            var selectedNode = __instance.selectedNode;
            var travelPath = __instance.movePathFull;
            var normalRange = map.nodesInMovementRange;
            var marchRange = map.nodesInMarchMovementRange;
            var planningRange = map.nodesInPlanningRange;
            var snapshot = $"origin={Describe(origin)} target={Describe(target)} selected={Describe(selectedNode)} " +
                $"moving={__instance.IsMoving()} " +
                $"move={__instance.GetMove()} maxMove={__instance.GetMaxMove()} " +
                $"march={__instance.GetMarch()} maxMarch={__instance.GetMaxMarch()} " +
                $"actMarchBase={__instance.GetActMarchBase()} maxMarchBase={__instance.GetMaxMarchBase()} " +
                $"movePlusMarch={__instance.GetMovePlusMarch()} canMarch={__instance.CanMarch()} " +
                $"rangeCounts={normalRange?.Count ?? -1}/{marchRange?.Count ?? -1}/{planningRange?.Count ?? -1} " +
                $"pathNodes={travelPath?.Count ?? -1}";
            var detail = new StringBuilder(snapshot);
            if (target != null)
            {
                detail.Append($" targetRangeCosts={Lookup(normalRange, target)}/{Lookup(marchRange, target)}/{Lookup(planningRange, target)}");
            }
            if (travelPath != null && travelPath.Count > 0)
            {
                var previousNode = origin;
                for (int index = 0; index < travelPath.Count && index < 24; index++)
                {
                    var node = travelPath[index];
                    if (node == null) break;
                    if (previousNode.GetUID() == node.GetUID()) continue;
                    var line = Node.FindLineByNodes(previousNode, node);
                    detail.Append(line == null
                        ? $" edge=missing:{node.GetUID()}"
                        : $" edge={line.GetUID()}:{line.Movepoint}:{line.MovepointFloat:0.##}:{line.Hidden}:{line.visibleForPathFinder}");
                    previousNode = node;
                }
            }
            var travelSnapshot = detail.ToString();
            if (travelSnapshot == lastTravelSnapshot) return;
            lastTravelSnapshot = travelSnapshot;
            logger.LogInfo($"NAV_TRAVEL {travelSnapshot}");
        }
        catch (Exception error)
        {
            if (travelErrorLogged) return;
            travelErrorLogged = true;
            logger.LogWarning($"NAV_TRAVEL_ERROR {error}");
        }
    }

    // The native click can close the Chart before its postfix, just as with mission markers.
    public static void BeforeChartClick(ChartUI __instance, [HarmonyArgument(0)] POI poi, out Node __state)
    {
        __state = null;
        try
        {
            if (__instance.IsTop() && poi != null && !poi.unknown) __state = poi.node;
        }
        catch (Exception error)
        {
            LogNavigatorError(error);
        }
    }

    public static void AfterChartClick(Node __state)
    {
        if (__state == null) return;
        pendingMarkerClick = default;
        try { navigator?.Select(__state); }
        catch (Exception error) { LogNavigatorError(error); }
    }

    // Keep the entry state because handling the click can reveal the marker or close the Chart.
    public static void BeforeMarkerClick(ChartUI __instance, [HarmonyArgument(0)] POIAreaMarker marker,
        out (bool ChartWasTop, bool MarkerWasVisible) __state)
    {
        __state = default;
        try
        {
            if (marker != null && __instance.IsTop()) __state = (true, marker.Visible);
        }
        catch (Exception error)
        {
            if (markerErrorLogged) return;
            markerErrorLogged = true;
            logger.LogWarning($"NAV_MARKER_ERROR {error}");
        }
    }

    public static void AfterMarkerClick(ChartUI __instance, [HarmonyArgument(0)] POIAreaMarker marker,
        (bool ChartWasTop, bool MarkerWasVisible) __state)
    {
        if (navigator == null || !__state.ChartWasTop || marker == null) return;
        pendingMarkerClick = default;
        try
        {
            if (!__state.MarkerWasVisible && !marker.Visible)
            {
                // The native Chart can reveal a clicked marker on a subsequent frame.
                pendingMarkerClick = (__instance, marker, Clock.ElapsedMilliseconds + 1500);
                traceLog?.LogInfo($"NAV_MARKER deferred title={marker.Title}");
                return;
            }
            ChartMarkerTargets.Select(__instance, marker, navigator, logger, traceLog);
        }
        catch (Exception error)
        {
            LogMarkerError(error);
        }
    }

    private static void RetryMarkerClick()
    {
        var (chart, marker, expiresAt) = pendingMarkerClick;
        if (expiresAt == 0) return;
        try
        {
            if (chart == null || marker == null || Clock.ElapsedMilliseconds >= expiresAt)
            {
                pendingMarkerClick = default;
                traceLog?.LogInfo("NAV_MARKER deferred selection expired");
                return;
            }
            if (!marker.Visible) return;

            pendingMarkerClick = default;
            traceLog?.LogInfo($"NAV_MARKER deferred selection ready title={marker.Title}");
            ChartMarkerTargets.Select(chart, marker, navigator, logger, traceLog);
        }
        catch (Exception error)
        {
            pendingMarkerClick = default;
            LogMarkerError(error);
        }
    }

    private static void LogMarkerError(Exception error)
    {
        if (markerErrorLogged) return;
        markerErrorLogged = true;
        logger.LogWarning($"NAV_MARKER_ERROR {error}");
    }

    public static void AfterNavigationChanged() => navigator?.Invalidate();

    public static void BeforeEndDay(CampUI __instance) => campDiagnostics?.Commit(__instance);

    private static void UpdateNavigator(Caravan caravan, Map map)
    {
        try
        {
            if (!navigatorUpdatesDisabled) navigator?.Update(caravan, map);
        }
        catch (Exception error)
        {
            LogNavigatorError(error);
        }
    }

    private static void LogNavigatorError(Exception error)
    {
        // After a navigation failure, clear the overlay and stop subsequent updates for this session.
        if (navigatorUpdatesDisabled) return;
        navigatorUpdatesDisabled = true;
        logger.LogWarning($"NAV_NAVIGATOR_ERROR {error}");
        try { navigator?.Reset(); }
        catch (Exception cleanupError) { logger.LogWarning($"NAV_NAVIGATOR_CLEANUP_ERROR {cleanupError}"); }
    }

    public static void BeforeNodeClick()
    {
        // Start a fresh set of native route-colour observations for each click.
        hasObservedNodeClick = true;
        LoggedRouteEdges.Clear();
    }

    public static void AfterNodeClick(Node __instance)
    {
        try
        {
            var map = Map.Instance;
            if (map == null || !map.IsVisible()) return;
            logger.LogInfo($"NAV_CLICK node={Describe(__instance)} " +
                $"rangeCosts={Lookup(map.nodesInMovementRange, __instance)}/" +
                $"{Lookup(map.nodesInMarchMovementRange, __instance)}/" +
                $"{Lookup(map.nodesInPlanningRange, __instance)}");
        }
        catch (Exception error)
        {
            if (clickErrorLogged) return;
            clickErrorLogged = true;
            logger.LogWarning($"NAV_CLICK_ERROR {error}");
        }
    }

    public static void AfterRouteColor(
        [HarmonyArgument(2)] bool activePath,
        [HarmonyArgument(3)] bool partOfPath,
        [HarmonyArgument(4)] int movementDistanceOnPath,
        [HarmonyArgument(5)] bool insidePlanningRange,
        [HarmonyArgument(6)] bool insideMarchMovementRange,
        [HarmonyArgument(7)] bool insideMovementRange,
        [HarmonyArgument(10)] Node node,
        [HarmonyArgument(11)] Line line)
    {
        // The indices correspond to the game method's argument positions.
        if (!hasObservedNodeClick || (!activePath && !partOfPath) || LoggedRouteEdges.Count >= 48) return;
        try
        {
            if (line == null) return;
            string entry = $"line={line.GetUID()} node={Describe(node)} " +
                $"cost={line.Movepoint} pathDistance={movementDistanceOnPath} active={activePath} part={partOfPath} " +
                $"inPlanning={insidePlanningRange} inMarch={insideMarchMovementRange} inMove={insideMovementRange}";
            if (LoggedRouteEdges.Add(entry)) logger.LogInfo($"NAV_EDGE {entry}");
        }
        catch (Exception error)
        {
            if (edgeErrorLogged) return;
            edgeErrorLogged = true;
            logger.LogWarning($"NAV_EDGE_ERROR {error}");
        }
    }

    public static void AfterPoiBoxUpdate(ChartUI __instance)
    {
        try
        {
            if (!__instance.IsTop()) return;
            var poi = __instance.GetPickedPOI();
            var node = poi?.node;
            var chartSelection = node == null
                ? "selection=none"
                : $"selection={Describe(node)} unknown={poi.unknown} seen={node.IsSeen()} chartVisible={node.IsVisibleOnChart()}";
            if (chartSelection == lastChartSelection) return;
            lastChartSelection = chartSelection;
            logger.LogInfo($"NAV_CHART {chartSelection}");
        }
        catch (Exception error)
        {
            if (chartErrorLogged) return;
            chartErrorLogged = true;
            logger.LogWarning($"NAV_CHART_ERROR {error}");
        }
    }

    private static string Lookup(Il2CppSystem.Collections.Generic.Dictionary<Node, int> range, Node target)
    {
        return range != null && range.TryGetValue(target, out int cost) ? cost.ToString() : "-";
    }

    private static string Describe(Node node)
    {
        return node == null ? "-" : $"{node.GetUID()}({node.GetName(false, false)})";
    }
}
