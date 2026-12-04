using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;

/// <summary>Registers the game's navigation hooks and the optional diagnostic hooks.</summary>
[BepInPlugin(PluginId, "Vagrus Dux", "0.5.1")]
public sealed class RouteDiagnostics : BasePlugin
{
    // BepInEx uses the plugin ID as the configuration key. Keep it stable across releases.
    private const string PluginId = "local.vagrus.route-navigator.diagnostics";
    private static readonly Stopwatch Clock = Stopwatch.StartNew();
    private static ManualLogSource logger;
    private static ManualLogSource traceLog;
    private static long nextSample;
    private static string lastTravel;
    private static string lastChart;
    private static bool travelErrorLogged;
    private static bool chartErrorLogged;
    private static bool edgeErrorLogged;
    private static bool clickErrorLogged;
    private static readonly HashSet<string> PreviewEdges = new HashSet<string>();
    private static bool previewObserved;
    private static GraphExport graphExport;
    private static RouteNavigator navigator;
    private static bool navigatorErrorLogged;
    private static CampDiagnostics campDiagnostics;
    private static bool markerErrorLogged;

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
            navigator = new RouteNavigator(traceLog);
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
            TryPatch(harmony, typeof(ChartUI), nameof(ChartUI.ClickPOI), nameof(AfterChartClick));
            TryPatch(harmony, typeof(ChartUI), nameof(ChartUI.OnMarkerClicked), nameof(AfterMarkerClick));
            TryPatch(harmony, typeof(Line), nameof(Line.UpdateDistances), nameof(AfterNavigationChanged));
            TryPatch(harmony, typeof(Line), nameof(Line.RefreshNotCrossableCosts), nameof(AfterNavigationChanged));
            TryPatch(harmony, typeof(Caravan), nameof(Caravan.RefreshMovementPoints), nameof(AfterNavigationChanged));
        }
        logger.LogInfo("Vagrus Dux ready.");
    }

    private static void TryPatch(Harmony harmony, Type type, string original, string postfix, string prefix = null)
    {
        try
        {
            var method = AccessTools.Method(type, original)
                ?? throw new MissingMethodException(type.FullName, original);
            harmony.Patch(method,
                prefix: prefix == null ? null : new HarmonyMethod(typeof(RouteDiagnostics), prefix),
                postfix: postfix == null ? null : new HarmonyMethod(typeof(RouteDiagnostics), postfix));
            traceLog?.LogInfo($"Hook attached: {type.Name}.{original}");
        }
        catch (Exception error)
        {
            logger.LogError($"Hook failed: {type.Name}.{original}: {error}");
        }
    }

    public static void AfterCaravanUpdate(Caravan __instance)
    {
        // LateUpdate runs every frame. Share a 500 ms interval across navigation and diagnostics.
        if (Clock.ElapsedMilliseconds < nextSample) return;
        nextSample = Clock.ElapsedMilliseconds + 500;
        campDiagnostics?.Observe(__instance);

        try
        {
            var map = Map.Instance;
            UpdateNavigator(__instance, map);
            if (graphExport == null && traceLog == null) return;
            if (map == null || !map.IsVisible()) return;

            var origin = __instance.curNode;
            if (origin == null) return;
            graphExport?.TryCapture(__instance, origin, map);
            if (traceLog == null) return;

            var target = __instance.targetNode;
            var selection = __instance.selectedNode;
            var path = __instance.movePathFull;
            var normalRange = map.nodesInMovementRange;
            var marchRange = map.nodesInMarchMovementRange;
            var planningRange = map.nodesInPlanningRange;
            var snapshot = $"origin={Describe(origin)} target={Describe(target)} selected={Describe(selection)} " +
                $"move={__instance.GetMove()} maxMove={__instance.GetMaxMove()} " +
                $"march={__instance.GetMarch()} maxMarch={__instance.GetMaxMarch()} " +
                $"actMarchBase={__instance.GetActMarchBase()} maxMarchBase={__instance.GetMaxMarchBase()} " +
                $"movePlusMarch={__instance.GetMovePlusMarch()} canMarch={__instance.CanMarch()} " +
                $"rangeCounts={normalRange?.Count ?? -1}/{marchRange?.Count ?? -1}/{planningRange?.Count ?? -1} " +
                $"pathNodes={path?.Count ?? -1}";
            var detail = new StringBuilder(snapshot);
            if (target != null)
            {
                detail.Append($" targetRangeCosts={Lookup(normalRange, target)}/{Lookup(marchRange, target)}/{Lookup(planningRange, target)}");
            }
            if (path != null && path.Count > 0)
            {
                var previous = origin;
                for (int index = 0; index < path.Count && index < 24; index++)
                {
                    var node = path[index];
                    if (node == null) break;
                    if (previous.GetUID() == node.GetUID()) continue;
                    var line = Node.FindLineByNodes(previous, node);
                    detail.Append(line == null
                        ? $" edge=missing:{node.GetUID()}"
                        : $" edge={line.GetUID()}:{line.Movepoint}:{line.MovepointFloat:0.##}:{line.Hidden}:{line.visibleForPathFinder}");
                    previous = node;
                }
            }
            var current = detail.ToString();
            if (current == lastTravel) return;
            lastTravel = current;
            logger.LogInfo($"NAV_TRAVEL {current}");
        }
        catch (Exception error)
        {
            if (travelErrorLogged) return;
            travelErrorLogged = true;
            logger.LogWarning($"NAV_TRAVEL_ERROR {error}");
        }
    }

    public static void AfterChartClick(ChartUI __instance, POI __0)
    {
        // Harmony binds __instance to the patched object and __0 to its first argument.
        try
        {
            if (__instance.IsTop() && __0 != null && !__0.unknown) navigator?.Select(__0.node);
        }
        catch (Exception error)
        {
            LogNavigatorError(error);
        }
    }

    public static void AfterMarkerClick(ChartUI __instance, POIAreaMarker __0)
    {
        if (navigator == null) return;
        try
        {
            ChartMarkerTargets.Select(__instance, __0, navigator, logger, traceLog);
        }
        catch (Exception error)
        {
            if (markerErrorLogged) return;
            markerErrorLogged = true;
            logger.LogWarning($"NAV_MARKER_ERROR {error}");
        }
    }

    public static void AfterNavigationChanged() => navigator?.Invalidate();

    public static void BeforeEndDay(CampUI __instance) => campDiagnostics?.Commit(__instance);

    private static void UpdateNavigator(Caravan caravan, Map map)
    {
        try
        {
            if (!navigatorErrorLogged) navigator?.Update(caravan, map);
        }
        catch (Exception error)
        {
            LogNavigatorError(error);
        }
    }

    private static void LogNavigatorError(Exception error)
    {
        // After a navigation failure, clear the overlay and stop subsequent updates for this session.
        if (navigatorErrorLogged) return;
        navigatorErrorLogged = true;
        logger.LogWarning($"NAV_NAVIGATOR_ERROR {error}");
        try { navigator?.Reset(); }
        catch (Exception cleanupError) { logger.LogWarning($"NAV_NAVIGATOR_CLEANUP_ERROR {cleanupError}"); }
    }

    public static void BeforeNodeClick()
    {
        // Start a fresh set of native route-colour observations for each click.
        previewObserved = true;
        PreviewEdges.Clear();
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

    public static void AfterRouteColor(bool __2, bool __3, int __4,
        bool __5, bool __6, bool __7, Node __10, Line __11)
    {
        // Numeric parameter names bind by position in Caravan.UpdateRouteColor.
        if (!previewObserved || (!__2 && !__3) || PreviewEdges.Count >= 48) return;
        try
        {
            if (__11 == null) return;
            string entry = $"line={__11.GetUID()} node={Describe(__10)} " +
                $"cost={__11.Movepoint} pathDistance={__4} active={__2} part={__3} " +
                $"inPlanning={__5} inMarch={__6} inMove={__7}";
            if (PreviewEdges.Add(entry)) logger.LogInfo($"NAV_EDGE {entry}");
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
            var current = node == null
                ? "selection=none"
                : $"selection={Describe(node)} unknown={poi.unknown} seen={node.IsSeen()} chartVisible={node.IsVisibleOnChart()}";
            if (current == lastChart) return;
            lastChart = current;
            logger.LogInfo($"NAV_CHART {current}");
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
