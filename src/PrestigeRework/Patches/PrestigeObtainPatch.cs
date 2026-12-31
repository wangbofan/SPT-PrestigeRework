using HarmonyLib;
using PrestigeRework.Services;
using SPTarkov.Reflection.Patching;
using SPTarkov.Server.Core.Controllers;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Prestige;

namespace PrestigeRework.Patches;

/// <summary>
/// Replaces the vanilla prestige flow (queue pending prestige, flag the profile as wiped, wait for a character
/// recreation) with an immediate grant of the next prestige level to the current character. Everything the player
/// owns stays on the character: it is inherited directly, no wipe / character recreation happens.
/// </summary>
public class PrestigeObtainPatch : AbstractPatch
{
    public PrestigeObtainPatch() : base("com.wangbofan.prestigerework.obtain")
    {
    }

    protected override System.Reflection.MethodBase? GetTargetMethod()
    {
        return AccessTools.Method(typeof(PrestigeController), nameof(PrestigeController.ObtainPrestige), [typeof(MongoId), typeof(ObtainPrestigeRequestList)]);
    }

    [PatchPrefix]
    public static bool Prefix(MongoId sessionId, ObtainPrestigeRequestList request, ref Task __result)
    {
        var service = PrestigeGrantService.Instance;
        if (service == null || !service.IsEnabled)
        {
            // Nothing initialized yet (or disabled): fall back to the vanilla wipe flow.
            return true;
        }

        __result = service.ObtainAsync(sessionId, request);
        return false;
    }
}
