using System;
using System.Text.RegularExpressions;
using BepInEx.Logging;

/// <summary>Logs the camp preview, the committed settings and the next observed movement refill.</summary>
internal sealed class CampDiagnostics
{
    private readonly ManualLogSource log;
    private Caravan caravan;
    private string lastPreview;
    private (int Move, int March)? beforeEnd;
    private bool failed;

    public CampDiagnostics(ManualLogSource log)
    {
        this.log = log;
    }

    /// <summary>Samples the camp preview or detects the next observed movement refill.</summary>
    /// <param name="current">Caravan currently being sampled by the update hook.</param>
    public void Observe(Caravan current)
    {
        if (failed) return;
        try
        {
            caravan = current;
            if (current.curNode == null) return;
            var camp = current.campUI;
            if (camp != null && current.IsOpenCampUI() && camp.IsTop())
            {
                string preview = Describe(current, camp);
                if (preview != lastPreview)
                {
                    lastPreview = preview;
                    log.LogInfo($"NAV_CAMP_PREVIEW {preview}");
                }
                return;
            }

            lastPreview = null;
            // The daily refill is observable after the camp UI closes and either counter increases.
            if (beforeEnd is { } before && (current.GetMove() > before.Move || current.GetMarch() > before.March))
            {
                beforeEnd = null;
                log.LogInfo($"NAV_CAMP_RESULT {Describe(current, null)}");
            }
        }
        catch (Exception error)
        {
            Fail(error);
        }
    }

    /// <summary>Captures the preview and current movement points before the game's End Day handler runs.</summary>
    /// <param name="camp">Camp screen whose settings are about to be committed.</param>
    public void Commit(CampUI camp)
    {
        if (failed || caravan == null) return;
        try
        {
            var before = (caravan.GetMove(), caravan.GetMarch());
            string data = Describe(caravan, camp);
            beforeEnd = before;
            log.LogInfo($"NAV_CAMP_COMMIT {data}");
            var tooltip = Regex.Replace(caravan.GetMarchTooltip() ?? "", @"\s+", " ").Trim();
            log.LogInfo($"NAV_CAMP_MARCH_TOOLTIP {tooltip}");
        }
        catch (Exception error)
        {
            Fail(error);
        }
    }

    private static string Describe(Caravan current, CampUI camp)
    {
        var stats = $"node={current.curNode?.GetUID()} move={current.GetMove()}/{current.GetMaxMove()} " +
            $"march={current.GetMarch()}/{current.GetMaxMarch()} " +
            $"marchBase={current.GetActMarchBase()}/{current.GetMaxMarchBase()} " +
            $"vigor={current.GetProperty(Prop.Vigor, true)} morale={current.GetProperty(Prop.Morale, true)} " +
            $"nutrition={current.GetProperty(Prop.Nutrition, true)} obedience={current.GetProperty(Prop.Obedience, true)}";
        if (camp == null) return stats;
        return stats + $" previewVigor={camp.virtualVigor} previewMorale={camp.virtualMorale}" +
            $" previewNutrition={camp.virtualNutrition} previewObedience={camp.virtualObedience} ration={camp.consumptionRation}";
    }

    private void Fail(Exception error)
    {
        failed = true;
        log.LogWarning($"NAV_CAMP_ERROR {error}");
    }
}
