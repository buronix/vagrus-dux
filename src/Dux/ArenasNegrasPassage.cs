using System;
using System.Collections.Generic;
using System.Text;
using Vagrus.Data;

/** <summary>Identifies the locations that can trigger the Arenas Negras entry penalty.</summary> */
internal sealed class ArenasNegrasPassage
{
    internal const string BorderRegion = "reg4v2E3LevnU69c6002";
    private readonly HashSet<string> regions = new(StringComparer.Ordinal);
    private readonly HashSet<string> exemptNodes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, bool> deniedNodes = new(StringComparer.Ordinal);
    internal bool DenialPossible { get; }
    internal string JournalEvidence { get; }

    internal ArenasNegrasPassage()
    {
        var denial = GameEvent.FindByName("Arenas_Negras_Denied");
        var rules = denial?.dependency;
        DenialPossible = ReadJournalGate(denial, rules, out string evidence);
        JournalEvidence = evidence;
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
        if (!DenialPossible) return false;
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

    /**
        <summary>Uses the game's own journal predicate to establish whether narrative progress disables the denial.</summary>
    */
    private static bool ReadJournalGate(GameEvent denial, DependencyBlock rules, out string evidence)
    {
        evidence = "journal conditions unavailable";
        if (rules?.journals == null || rules.journals.Count == 0) return true;
        // Only relax protection for the observed dependency layout. Unknown additional
        // alternatives must not be mistaken for a permanent exemption.
        var details = new StringBuilder();
        int orCount = 0;
        bool orResult = false;
        bool andResult = true;
        bool journalFailure = false;
        bool unknownJournal = false;
        try
        {
            bool supported = IsSupportedDenialLayout(rules);
            for (int i = 0; i < rules.journals.Count; i++)
            {
                var condition = rules.journals[i];
                if (condition == null)
                {
                    unknownJournal = true;
                    continue;
                }
                Journal journal = null;
                if (!string.IsNullOrEmpty(condition.journalID) && Journal.pool != null)
                    Journal.pool.TryGetValue(condition.journalID, out journal);
                if (journal == null && !string.IsNullOrEmpty(condition.journalID))
                    journal = Journal.FindByName(condition.journalID);
                if (journal == null)
                {
                    details.Append($"id={condition.journalID} definition unavailable; ");
                    unknownJournal = true;
                    continue;
                }
                details.Append($"id={condition.journalID} block={condition.blockidx} need={condition.objective} ")
                    .Append($"value={condition.value} not={condition.logic_not} or={condition.logic_or} ")
                    .Append($"actual={journal.Objective} quality={journal.Quality}");
                if (!supported)
                {
                    details.Append("; ");
                    continue;
                }
                // Local result variables only: this calls the native dependency check, not event dispatch.
                var result = denial.JournalDependencyLogic(condition, ref orCount, ref orResult, ref andResult, false);
                details.Append($" result={result}; ");
                if (result != FailReason.Success)
                {
                    if (result is not (FailReason.JournalAny or FailReason.JournalObjective or FailReason.JournalQuality))
                    {
                        evidence = details + "unrecognised result";
                        return true;
                    }
                    if (!condition.logic_or) journalFailure = true;
                }
            }
            bool possible = !supported || unknownJournal || (!journalFailure && andResult && (orCount == 0 || orResult));
            evidence = details + $"supported={supported} and={andResult} orCount={orCount} orResult={orResult}";
            return possible;
        }
        catch (Exception error)
        {
            evidence = $"journal evaluation unavailable: {error.GetType().Name}";
            return true;
        }
    }

    private static bool IsSupportedDenialLayout(DependencyBlock rules)
    {
        // The observed event has region, node, build and journal conditions only.
        if ((rules.achievements?.Count ?? 0) != 0 || (rules.events?.Count ?? 0) != 0 ||
            (rules.codexes?.Count ?? 0) != 0 || (rules.factions?.Count ?? 0) != 0 ||
            (rules.rumors?.Count ?? 0) != 0 || (rules.properties?.Count ?? 0) != 0 ||
            (rules.tasks?.Count ?? 0) != 0 || (rules.generaltasks?.Count ?? 0) != 0 ||
            (rules.perks?.Count ?? 0) != 0 || (rules.goods?.Count ?? 0) != 0 ||
            (rules.gears?.Count ?? 0) != 0 || (rules.passengers?.Count ?? 0) != 0 ||
            (rules.items?.Count ?? 0) != 0 || (rules.equipments?.Count ?? 0) != 0 ||
            (rules.characters?.Count ?? 0) != 0 || (rules.callingtypes?.Count ?? 0) != 0 ||
            (rules.racetypes?.Count ?? 0) != 0 || (rules.ambitiontypes?.Count ?? 0) != 0 ||
            (rules.backgroundtypes?.Count ?? 0) != 0 || (rules.settlements?.Count ?? 0) != 0 ||
            (rules.vars?.Count ?? 0) != 0 || (rules.dates?.Count ?? 0) != 0 ||
            (rules.recurringDates?.Count ?? 0) != 0 ||
            (rules.contraband && rules.contraband_logic_or) || (rules.camp && rules.camp_logic_or) ||
            (rules.daytime && rules.daytime_logic_or) || (rules.poi && rules.poi_logic_or) ||
            (rules.settlement && rules.settlement_logic_or)) return false;
        // In the native Arenas Negras event, the spatial and build rules are in block 0
        // and the mandatory narrative exclusions are in block 1. Older data may put
        // all rules in block 0. Require one consistent journal block in either layout.
        var firstJournal = rules.journals[0];
        if (firstJournal == null || firstJournal.blockidx is not (0 or 1)) return false;
        int journalBlock = firstJournal.blockidx;
        for (int i = 0; i < rules.journals.Count; i++)
            if (rules.journals[i] == null || rules.journals[i].blockidx != journalBlock ||
                (journalBlock == 1 && rules.journals[i].logic_or)) return false;
        for (int i = 0; rules.nodes != null && i < rules.nodes.Count; i++)
            if (rules.nodes[i] == null || rules.nodes[i].blockidx != 0 || rules.nodes[i].logic_or) return false;
        for (int i = 0; rules.regions != null && i < rules.regions.Count; i++)
            if (rules.regions[i] == null || rules.regions[i].blockidx != 0 || rules.regions[i].logic_or) return false;
        for (int i = 0; rules.builds != null && i < rules.builds.Count; i++)
            if (rules.builds[i] == null || rules.builds[i].blockidx != 0 || rules.builds[i].logic_or) return false;
        return true;
    }
}
