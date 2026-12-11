using System;
using System.Collections.Generic;
using Vagrus.Data;

/** <summary>Identifies the locations that can trigger the Arenas Negras entry penalty.</summary> */
internal sealed class ArenasNegrasPassage
{
    internal const string BorderRegion = "reg4v2E3LevnU69c6002";
    private readonly HashSet<string> regions = new(StringComparer.Ordinal);
    private readonly HashSet<string> exemptNodes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, bool> deniedNodes = new(StringComparer.Ordinal);

    internal ArenasNegrasPassage()
    {
        var rules = GameEvent.FindByName("Arenas_Negras_Denied")?.dependency;
        var included = rules?.regions;
        for (int i = 0; included != null && i < included.Count; i++)
        {
            var region = included[i];
            if (region != null && region.blockidx == 0 && !region.logic_not && !region.logic_or && !string.IsNullOrEmpty(region.uid))
                regions.Add(region.uid);
        }
        if (regions.Count == 0) regions.Add(BorderRegion);

        var excluded = rules?.nodes;
        for (int i = 0; excluded != null && i < excluded.Count; i++)
        {
            var node = excluded[i];
            if (node != null && node.blockidx == 0 && node.logic_not && !node.logic_or &&
                !node.enter && !node.leave && !node.visit && !node.news && !node.startcamp && !node.endcamp &&
                node.condition == NodeCondition.None && node.unrest == 0 && node.value == 0 &&
                !string.IsNullOrEmpty(node.uid)) exemptNodes.Add(node.uid);
        }
    }

    internal bool Denies(Node node, string uid, string origin)
    {
        // A caravan already stopped by the event can still leave directly for a safe node.
        if (uid == origin || exemptNodes.Contains(uid)) return false;
        if (deniedNodes.TryGetValue(uid, out bool denied)) return denied;
        var memberships = node.Regions;
        denied = regions.Contains(node.Region?.GetUID() ?? "");
        for (int i = 0; !denied && memberships != null && i < memberships.Count; i++)
            denied = regions.Contains(memberships[i]?.GetUID() ?? "");
        deniedNodes.Add(uid, denied);
        return denied;
    }
}
