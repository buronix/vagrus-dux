using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using BepInEx;
using BepInEx.Logging;

/**
    <summary>Writes an optional, one-shot JSON snapshot of the game's road network for diagnostics.</summary>
*/
internal sealed class GraphExport
{
    private readonly ManualLogSource log;
    private (int Nodes, int Lines) previousCounts;
    private bool finished;

    public GraphExport(ManualLogSource log)
    {
        this.log = log;
    }

    /**
        <summary>Writes the snapshot once the map's node and road pool counts have stabilized.</summary>
        <param name="caravan">Current caravan, which supplies the movement stats recorded in the snapshot.</param>
        <param name="origin">Current node recorded as the snapshot origin.</param>
        <param name="map">Travel map, used to check whether the movement range has initialized.</param>
    */
    public void TryCapture(Caravan caravan, Node origin, Map map)
    {
        if (finished || map.nodesInMovementRange == null || map.nodesInMovementRange.Count == 0) return;

        try
        {
            var nodes = Node.GetPool(false);
            var lines = Line.GetPool(false);
            if (nodes == null || lines == null || nodes.Count == 0 || lines.Count == 0) return;

            // Wait for two samples with the same pool sizes before snapshotting a newly loaded map.
            var poolCounts = (Nodes: nodes.Count, Lines: lines.Count);
            if (poolCounts != previousCounts)
            {
                previousCounts = poolCounts;
                return;
            }

            var nodeSnapshots = new List<object>(nodes.Count);
            var lineSnapshots = new List<object>(lines.Count);
            var incidentLinesByUid = new Dictionary<string, Line>(StringComparer.Ordinal);
            var linePoolUids = new HashSet<string>(StringComparer.Ordinal);
            int skippedNodes = 0;
            int skippedLines = 0;
            int repeatedLineUids = 0;

            for (int index = 0; index < nodes.Count; index++)
            {
                var node = nodes[index];
                if (node == null || string.IsNullOrEmpty(node.GetUID()))
                {
                    skippedNodes++;
                    continue;
                }

                var incidentLineUids = new List<string>();
                var nodeLines = node.lines;
                if (nodeLines != null)
                {
                    for (int lineIndex = 0; lineIndex < nodeLines.Count; lineIndex++)
                    {
                        var line = nodeLines[lineIndex];
                        if (line == null) continue;
                        var uid = line.GetUID();
                        if (string.IsNullOrEmpty(uid)) continue;
                        incidentLineUids.Add(uid);
                        incidentLinesByUid.TryAdd(uid, line);
                    }
                }
                var position = node.GetLastPosition();
                nodeSnapshots.Add(new {
                    uid = node.GetUID(), internalName = node.GetName(true, true),
                    displayName = node.GetName(false, false),
                    x = position.x, y = position.y, z = position.z,
                    seen = node.IsSeen(), chartVisible = node.IsVisibleOnChart(),
                    travelMapVisible = node.IsVisibleOnCampaignMap(),
                    settlementOrPoi = node.IsSettlementPOIorRealmGate(),
                    incidentLineUids
                });
            }

            for (int index = 0; index < lines.Count; index++)
            {
                var line = lines[index];
                var uid = line == null ? null : line.GetUID();
                if (string.IsNullOrEmpty(uid))
                {
                    skippedLines++;
                    continue;
                }
                if (!linePoolUids.Add(uid)) repeatedLineUids++;
                lineSnapshots.Add(SnapshotLine(line, uid, true));
            }

            // Include roads found through node adjacency and flag them as absent from the line pool.
            foreach (var entry in incidentLinesByUid)
            {
                if (!linePoolUids.Contains(entry.Key)) lineSnapshots.Add(SnapshotLine(entry.Value, entry.Key, false));
            }

            var captured = DateTime.UtcNow;
            var snapshot = new {
                schemaVersion = 1, capturedUtc = captured,
                unityVersion = UnityEngine.Application.unityVersion,
                gameVersion = UnityEngine.Application.version,
                originUid = origin.GetUID(), originName = origin.GetName(false, false),
                movement = new {
                    normal = caravan.GetMove(), march = caravan.GetMarch(),
                    marchMax = caravan.GetMaxMarch(), marchMaxBase = caravan.GetMaxMarchBase()
                },
                counts = new {
                    nodePool = poolCounts.Nodes, linePool = poolCounts.Lines,
                    nodesWritten = nodeSnapshots.Count, linesWritten = lineSnapshots.Count,
                    skippedNodes, skippedLines, repeatedLineUids,
                    activeLines = Line.ActiveLines?.Count
                },
                nodes = nodeSnapshots, lines = lineSnapshots
            };

            var directory = Path.Combine(Paths.ConfigPath, "VagrusRouteNavigator.Diagnostics");
            Directory.CreateDirectory(directory);
            var output = Path.Combine(directory, $"graph-{captured:yyyyMMdd-HHmmss-fff}.json");
            // Give the snapshot its final name only after serialization completes.
            using (var stream = File.Create(output + ".tmp"))
            {
                JsonSerializer.Serialize(stream, snapshot,
                    new JsonSerializerOptions { NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals });
            }
            File.Move(output + ".tmp", output);
            finished = true;
            log.LogInfo($"NAV_GRAPH path={output} nodes={nodeSnapshots.Count} lines={lineSnapshots.Count} " +
                $"activeLines={snapshot.counts.activeLines} origin={snapshot.originName}");
        }
        catch (Exception error)
        {
            finished = true;
            log.LogError($"NAV_GRAPH_ERROR {error}");
        }
    }

    private static object SnapshotLine(Line line, string uid, bool inPool)
    {
        return new {
            uid, inPool, node1 = line.node1?.GetUID(), node2 = line.node2?.GetUID(),
            cost = line.Movepoint, floatCost = line.MovepointFloat,
            road = line.road.ToString(), terrain = line.terrain.ToString(),
            seen = line.IsSeen(), hidden = line.Hidden,
            hiddenForCost = line.IsHiddenForCostPurposes,
            visibleForPathFinder = line.visibleForPathFinder,
            visible = line.IsVisible(), hasRenderer = line.Renderer != null
        };
    }
}
