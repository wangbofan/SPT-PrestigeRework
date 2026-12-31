using PrestigeRework.Config;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Extensions;
using SPTarkov.Server.Core.Helpers.Commerce;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Prestige;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Services.Commerce;
using SPTarkov.Server.Core.Servers;
using SPTarkov.Server.Core.Utils;

namespace PrestigeRework.Services;

/// <summary>
/// Grants the next prestige level to the live profile instead of queueing a wipe + character recreation.
/// Nothing on the character is reset: level, stash, skills, traders, quests, hideout, achievements and stats are all
/// kept (inherited directly). Only the rewards of the newly reached prestige level are granted, mirroring SPT 5.0's
/// PrestigeHelper.AddPrestigeRewardsToProfile plus the extra pieces ProcessPendingPrestige handles in 5.0
/// (Tarcoin rewards, per-level achievements, per-mode prestige level info).
/// </summary>
[Injectable(InjectionType.Singleton, 200001)]
public class PrestigeGrantService
{
    /// <summary>Set in the constructor so the Harmony prefix can reach the DI built instance.</summary>
    public static PrestigeGrantService? Instance { get; private set; }

    private readonly TemplateTable _templateTable;
    private readonly ProfileHelper _profileHelper;
    private readonly RewardHelper _rewardHelper;
    private readonly MailSendService _mailSendService;
    private readonly SaveServer _saveServer;
    private readonly TimeUtil _timeUtil;
    private readonly ISptLogger<PrestigeGrantService> _logger;

    private PrestigeReworkConfig _config = new();

    public PrestigeGrantService(
        TemplateTable templateTable,
        ProfileHelper profileHelper,
        RewardHelper rewardHelper,
        MailSendService mailSendService,
        SaveServer saveServer,
        TimeUtil timeUtil,
        ISptLogger<PrestigeGrantService> logger)
    {
        _templateTable = templateTable;
        _profileHelper = profileHelper;
        _rewardHelper = rewardHelper;
        _mailSendService = mailSendService;
        _saveServer = saveServer;
        _timeUtil = timeUtil;
        _logger = logger;
        Instance = this;
    }

    public bool IsEnabled => _config.Enabled;

    public void Initialize(PrestigeReworkConfig config)
    {
        _config = config;
    }

    /// <summary>
    /// Replaces PrestigeController.ObtainPrestige: grants the next prestige level to the current character.
    /// </summary>
    public async Task ObtainAsync(MongoId sessionId, ObtainPrestigeRequestList? request)
    {
        try
        {
            await ObtainInternalAsync(sessionId, request);
        }
        catch (Exception ex)
        {
            _logger.Error($"[PrestigeRework] Failed to grant prestige to session {sessionId}: {ex}");
        }
    }

    private async Task ObtainInternalAsync(MongoId sessionId, ObtainPrestigeRequestList? request)
    {
        var fullProfile = _profileHelper.GetFullProfile(sessionId);
        var pmc = fullProfile?.CharacterData?.PmcData;
        if (fullProfile == null || pmc == null)
        {
            _logger.Error($"[PrestigeRework] No PMC profile found for session {sessionId}, prestige aborted.");
            return;
        }

        var elements = _templateTable.Prestige?.Elements;
        if (elements == null || elements.Count == 0)
        {
            _logger.Error("[PrestigeRework] The prestige template table is empty, prestige aborted.");
            return;
        }

        pmc.Prestige ??= new Dictionary<string, long>();

        // Same rule the vanilla controller uses: the next level is the first one not claimed yet
        // (claimed levels are stored by prestige element id in PmcData.Prestige).
        var levelIndex = 0;
        while (levelIndex < elements.Count && pmc.Prestige.ContainsKey(elements[levelIndex].Id))
        {
            levelIndex++;
        }

        if (levelIndex >= elements.Count)
        {
            _logger.Warning($"[PrestigeRework] Profile {fullProfile.ProfileInfo?.ProfileId} already has every prestige level, nothing to grant.");
            return;
        }

        var element = elements[levelIndex];
        var targetPrestigeLevel = levelIndex + 1;

        // SPT 5.0 keeps one prestige level per game mode. Every prestige this server grants is earned in PvE,
        // exactly like the vanilla ProcessPendingPrestige records it.
        var alreadyRecordedLevel = pmc.Info?.GetPrestigeLevel(PrestigeGameModes.Pve) ?? 0;
        if (alreadyRecordedLevel >= targetPrestigeLevel)
        {
            _logger.Warning($"[PrestigeRework] Profile {fullProfile.ProfileInfo?.ProfileId} is already prestige {alreadyRecordedLevel} (PvE), next level ({targetPrestigeLevel}) was already reached. Nothing to grant.");
            return;
        }

        var playerLevel = pmc.Info?.Level ?? 0;
        var transferredItems = request?.Count ?? 0;
        var rewardItems = new List<Item>();
        var customisationRewards = 0;
        var skillRewards = 0;
        var extraRepeatableRewards = 0;
        var tarcoinRewards = 0;

        // Only the rewards of the newly reached level: earlier levels were already paid out when they were claimed,
        // and the current character keeps everything anyway (no wipe, so no re-grant of older tiers).
        foreach (var reward in element.Rewards ?? new List<Reward>())
        {
            switch (reward.Type)
            {
                case RewardType.CustomizationDirect:
                    _profileHelper.AddHideoutCustomisationUnlock(fullProfile, reward, "prestige");
                    customisationRewards++;
                    break;

                case RewardType.Skill:
                    if (Enum.TryParse<SkillTypes>(reward.Target, true, out var skill))
                    {
                        _profileHelper.AddSkillPointsToPlayer(pmc, skill, reward.Value ?? 0.0, useSkillProgressRateMultiplier: false, adjustSkillExpForLowLevels: false);
                        skillRewards++;
                    }
                    else
                    {
                        _logger.Error($"[PrestigeRework] Unable to parse skill reward target to SkillTypes: {reward.Target}");
                    }

                    break;

                case RewardType.Item:
                    if (reward.Items is { Count: > 0 })
                    {
                        rewardItems.AddRange(reward.Items);
                    }
                    else
                    {
                        _logger.Warning($"[PrestigeRework] Item reward {reward.Id} has no items, skipping.");
                    }

                    break;

                case RewardType.ExtraDailyQuest:
                    if (!string.IsNullOrEmpty(reward.Target))
                    {
                        // AddExtraRepeatableQuest adds to the existing value, so an existing bonus is kept.
                        fullProfile.AddExtraRepeatableQuest(new MongoId(reward.Target), reward.Value ?? 1);
                        extraRepeatableRewards++;
                    }
                    else
                    {
                        _logger.Warning($"[PrestigeRework] ExtraDailyQuest reward {reward.Id} has no target, skipping.");
                    }

                    break;

                case RewardType.Tarcoin:
                    // SPT 5.0 ProcessPendingPrestige credits Tarcoin separately from AddPrestigeRewardsToProfile.
                    tarcoinRewards += Convert.ToInt32(reward.Value.GetValueOrDefault());
                    break;

                case RewardType.Stub:
                    // Placeholder reward in the live data (no target, no value) - nothing to grant.
                    break;

                default:
                    _logger.Warning($"[PrestigeRework] Unhandled prestige reward type: {reward.Type} Id: {reward.Id}");
                    break;
            }
        }

        if (tarcoinRewards > 0)
        {
            pmc.TarCoinBalance = pmc.TarCoinBalance.GetValueOrDefault() + tarcoinRewards;
        }

        // SPT 5.0 keys the prestige achievements by level instead of the prestige element id.
        var achievementGranted = false;
        if (_config.GrantAchievements && levelIndex < PrestigeHelper.PrestigeLevelAchievements.Count)
        {
            var achievementId = PrestigeHelper.PrestigeLevelAchievements[levelIndex];
            pmc.Achievements ??= new Dictionary<MongoId, long>();
            if (!pmc.Achievements.ContainsKey(achievementId))
            {
                _rewardHelper.AddAchievementToProfile(fullProfile, achievementId);
                achievementGranted = true;
            }
        }

        if (rewardItems.Count > 0)
        {
            _mailSendService.SendSystemMessageToPlayer(sessionId, string.Empty, rewardItems, _config.RewardMailStorageSeconds);
        }

        pmc.Prestige[element.Id] = _timeUtil.GetTimeStamp();

        if (pmc.Info != null)
        {
            // Mirror PrestigeHelper.ProcessPendingPrestige: SPT stores prestige progress in the PvE counter.
            if (pmc.Info.GetPrestigeLevel(pmc.Info.SelectedPrestigeGameMode ?? PrestigeGameModes.Regular) == 0)
            {
                pmc.Info.SelectedPrestigeGameMode = PrestigeGameModes.Pve;
            }

            pmc.Info.SetPrestigeLevel(PrestigeGameModes.Pve, targetPrestigeLevel);
            pmc.Info.UpdateShownPrestige();
        }

        // The vanilla flow queues a wipe; make sure no stale wipe request survives on an inherited profile.
        if (fullProfile.SptData != null)
        {
            fullProfile.SptData.PendingPrestige = null;
        }

        if (fullProfile.ProfileInfo != null)
        {
            fullProfile.ProfileInfo.IsWiped = false;
        }

        await _saveServer.SaveProfileAsync(sessionId);

        _logger.Success(
            $"[PrestigeRework] Profile {fullProfile.ProfileInfo?.ProfileId} claimed prestige {targetPrestigeLevel} at level {playerLevel}: " +
            $"{customisationRewards} customisation unlock(s), {skillRewards} skill reward(s), {rewardItems.Count} item(s) mailed, " +
            $"{extraRepeatableRewards} extra repeatable quest(s), {tarcoinRewards} tarcoin(s), achievement granted: {achievementGranted}; " +
            $"{transferredItems} transferred item(s) ignored (character is inherited, nothing was reset).");
    }
}
