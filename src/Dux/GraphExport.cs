using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using BepInEx;
using BepInEx.Logging;

/// <summary>Writes an optional, one-shot JSON snapshot of the game's road network for diagnostics.</summary>
internal sealed class GraphExport
{
    private readonly ManualLogSource log;
    private (int Nodes, int Lines) previousCounts;
    private bool finished;

    public GraphExport(ManualLogSource log)
    {
        this.log = log;
    }

    /// <summary>Writes the snapshot once the map's node and road pool counts have stabilized.</summary>
    /// <param name="caravan">Current caravan, which supplies the movement stats recorded in the snapshot.</param>
    /// <param name="origin">Current node recorded as the snapshot origin.</param>
    /// <param name="map">Travel map, used to check whether the movement range has initialized.</param>
    public void TryCapture(Caravan caravan, Node origin, Map map)
    {
        if (finished || map.nodesInMovementRange == null || map.nodesInMovementRange.Count == 0) return;

        try
        {
            var nodes = Node.GetPool(false);
            var lines = Line.GetPool(false);
            if (nodes == null || lines == null || nodes.Count == 0 || lines.Count == 0) return;

            // Wait for two samples with the same pool sizes before snapshotting a newly loaded map.
            var counts = (nodes.Count, lines.Count);
            if (counts != previousCounts)
            {
                previousCounts = counts;
                return;
            }

            var records = new List<object>(nodes.Count);
            var connections = new List<object>(lines.Count);
            var incidentLines = new Dictionary<string, Line>(StringComparer.Ordinal);
            var seenLines = new HashSet<string>(StringComparer.Ordinal);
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

                var incident = new List<string>();
                var adjacency = node.lines;
                if (adjacency != null)
                {
                    for (int e = 0; e < adjacency.Count; e++)
                    {
                        var line = adjacency[e];
                        if (line == null) continue;
                        var uid = line.GetUID();
                        if (string.IsNullOrEmpty(uid)) continue;
                        incident.Add(uid);
                        incidentLines.TryAdd(uid, line);
                    }
                }
                var position = node.GetLastPosition();
                records.Add(new {
                    uid = node.GetUID(), internalName = node.GetName(true, true),
                    displayName = node.GetName(false, false),
                    x = position.x, y = position.y, z = position.z,
                    seen = node.IsSeen(), chartVisible = node.IsVisibleOnChart(),
                    travelMapVisible = node.IsVisibleOnCampaignMap(),
                    settlementOrPoi = node.IsSettlementPOIorRealmGate(),
                    incidentLineUids = incident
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
                if (!seenLines.Add(uid)) repeatedLineUids++;
                connections.Add(SnapshotLine(line, uid, true));
            }

            // Include roads found through node adjacency and flag them as absent from the line pool.
            foreach (var entry in incidentLines)
            {
                if (!seenLines.Contains(entry.Key)) connections.Add(SnapshotLine(entry.Value, entry.Key, false));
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
                    nodePool = counts.Item1, linePool = counts.Item2,
                    nodesWritten = records.Count, linesWritten = connections.Count,
                    skippedNodes, skippedLines, repeatedLineUids,
                    activeLines = Line.ActiveLines?.Count
                },
                nodes = records, lines = connections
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
            log.LogInfo($"NAV_GRAPH path={output} nodes={records.Count} lines={connections.Count} " +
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
