using PrestigeRework.Config;
using PrestigeRework.Patches;
using PrestigeRework.Services;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace PrestigeRework;

/// <summary>
/// Runs after the database has been loaded (and before the web server starts):
/// 1. enables the patch that turns "obtain prestige" into an immediate, inherited prestige on the current character,
/// 2. optionally empties the item-transfer filters (the character is not reset, so there is nothing to transfer).
///
/// The prestige template itself is NOT modified: every prestige level keeps the exact conditions and rewards
/// SPT 5.0 ships (conditions are checked by the game client, exactly like in vanilla).
/// </summary>
[Injectable(InjectionType.Singleton, 200001)]
public class PrestigeReworkMod : IOnLoad
{
    private readonly TemplateTable _templateTable;
    private readonly PrestigeGrantService _grantService;
    private readonly ISptLogger<PrestigeReworkMod> _logger;

    private PrestigeObtainPatch? _patch;

    public PrestigeReworkMod(TemplateTable templateTable, PrestigeGrantService grantService, ISptLogger<PrestigeReworkMod> logger)
    {
        _templateTable = templateTable;
        _grantService = grantService;
        _logger = logger;
    }

    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        var config = PrestigeReworkConfig.Load(_logger);
        _grantService.Initialize(config);

        if (!config.Enabled)
        {
            _logger.Warning("[PrestigeRework] Disabled in config, the vanilla prestige flow (character wipe) stays active.");
            return Task.CompletedTask;
        }

        // Enable the patch FIRST: on an SPT version whose PrestigeController.ObtainPrestige looks different
        // the patch cannot be applied, and leaving the profile on the vanilla flow is safer than anything else.
        try
        {
            _patch = new PrestigeObtainPatch();
            _patch.Enable();
        }
        catch (Exception ex)
        {
            _logger.Error($"[PrestigeRework] This SPT version is not supported (PrestigeController.ObtainPrestige could not be patched), the mod stays disabled and nothing was changed: {ex}");
            return Task.CompletedTask;
        }

        // The mod never edits TemplateTable.Prestige.Elements[i].Conditions (nor its rewards).
        var elements = _templateTable.Prestige?.Elements ?? [];

        if (config.DisableItemTransfer)
        {
            DisableItemTransfers();
        }

        _logger.Success(
            $"[PrestigeRework] Loaded: {elements.Count} vanilla prestige level(s), conditions and rewards left untouched; " +
            $"every prestige is inherited directly by the current character (no wipe). Item transfer filter cleared: {config.DisableItemTransfer}.");

        return Task.CompletedTask;
    }

    /// <summary>
    /// With direct inheritance the player keeps every item anyway, so the item transfer page of the prestige screen
    /// has nothing useful to select. Emptying the included-item filters leaves it empty (vanilla transfer settings
    /// are otherwise unchanged; this is not a prestige condition).
    /// </summary>
    private void DisableItemTransfers()
    {
        var elements = _templateTable.Prestige?.Elements;
        if (elements == null)
        {
            return;
        }

        var cleared = 0;
        foreach (var element in elements)
        {
            var filters = element.TransferConfigs?.StashConfig?.Filters;
            if (filters?.IncludedItems is { Count: > 0 })
            {
                filters.IncludedItems = new List<MongoId>();
                cleared++;
            }
        }

        if (cleared > 0)
        {
            _logger.Info($"[PrestigeRework] Emptied the item transfer filter of {cleared} prestige level(s) (DisableItemTransfer = true).");
        }
    }
}
