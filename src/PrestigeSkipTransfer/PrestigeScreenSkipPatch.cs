using System;
using System.Reflection;
using System.Threading.Tasks;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Il2Cpp;

using Il2CppTask = Il2CppSystem.Threading.Tasks.Task;

namespace PrestigeRework.SkipTransfer
{
    /// <summary>
    /// ObtainPrestigeScreen runs three states: 0 = confirmation page, 1 = "send items to yourself" transfer page,
    /// 2 = obtain animation.
    ///   - opening the screen asks for state 0 (ShowFirstState -> ShowAnotherState(0));
    ///   - "next" on the confirmation state asks for state 1.
    /// With direct inheritance both pages are pointless, so the prefix turns either request into the original
    /// prestige request (PrestigeTransferItemsState.SendItemsAccept) followed by the animation state.
    ///
    /// It deliberately does NOT check _currentSelectedStateIndex: EFT keeps the last state index when the screen is
    /// closed and reopened, so the old "current &lt; 0" test only matched the very first open and later prestiges
    /// fell back to the vanilla screens (including the "send items to yourself" page).
    ///
    /// SPT 5.0 notes:
    ///   - _currentSelectedStateIndex lives on the StatedEftScreen base class, _transferItemsState is still on
    ///     ObtainPrestigeScreen and SendItemsAccept still returns Task&lt;bool&gt;.
    ///   - IL2CPP tasks are converted with SPTushonka.Reflection's AsManaged()/ToIl2Cpp() helpers; the plugin's Load
    ///     installs the main-thread SynchronizationContext so awaits resume on the Unity main thread.
    /// </summary>
    internal static class PrestigeScreenSkipPatch
    {
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const string ScreenTypeName = "EFT.UI.ObtainPrestigeScreen";
        private const int ConfirmationState = 0;
        private const int TransferItemsState = 1;
        private const int ObtainAnimationState = 2;

        private static MethodInfo _showAnotherState;
        private static bool _running;

        internal static void Install()
        {
            try
            {
                _showAnotherState = AccessTools.Method(typeof(ObtainPrestigeScreen), "ShowAnotherState", new[] { typeof(int) });
                if (_showAnotherState == null)
                {
                    Error("could not resolve " + ScreenTypeName + ".ShowAnotherState(int)");
                    return;
                }

                var prefix = typeof(PrestigeScreenSkipPatch).GetMethod(nameof(Prefix), BindingFlags.Static | BindingFlags.NonPublic);
                var harmony = new Harmony(PrestigeSkipTransferPlugin.PluginGuid);
                harmony.Patch(_showAnotherState, prefix: new HarmonyMethod(prefix));

                Info("patched " + ScreenTypeName + ".ShowAnotherState -> confirmation / item transfer states are skipped.");
            }
            catch (Exception e)
            {
                Error("patch failed: " + e);
            }
        }

        private static bool Prefix(ObtainPrestigeScreen __instance, int stateIndex, ref Il2CppTask __result)
        {
            if (__instance == null || _running)
            {
                return true;
            }

            bool skipConfirmation = PrestigeSkipTransferPlugin.SkipConfirmation?.Value ?? false;
            bool skipTransfer = PrestigeSkipTransferPlugin.SkipItemTransfer?.Value ?? false;
            if (!skipConfirmation && !skipTransfer)
            {
                return true;
            }

            // state 0 = screen just opened, state 1 = "next" pressed on the confirmation page
            bool skip = (stateIndex == ConfirmationState && skipConfirmation)
                        || (stateIndex == TransferItemsState && skipTransfer);
            if (!skip)
            {
                return true;
            }

            Info("skipping the " + (stateIndex == ConfirmationState ? "confirmation" : "item transfer") + " page for " + __instance.GetType().Name + ".");
            _running = true;
            try
            {
                __result = RunAsync(__instance, stateIndex).ToIl2Cpp();
            }
            catch (Exception e)
            {
                _running = false;
                Error("could not start the prestige request: " + e);
                return true;
            }

            return false;
        }

        private static async Task RunAsync(ObtainPrestigeScreen screen, int fallbackState)
        {
            try
            {
                var transfer = screen._transferItemsState;
                if (transfer == null)
                {
                    Error("_transferItemsState is null, falling back to the vanilla screen");
                    await ShowAsync(screen, fallbackState);
                    return;
                }

                bool accepted;
                try
                {
                    accepted = await transfer.SendItemsAccept().AsManaged();
                }
                catch (Exception e)
                {
                    Error("prestige request failed: " + e);
                    await ShowAsync(screen, fallbackState);
                    return;
                }

                if (!accepted)
                {
                    // the server (or the session) rejected it; let the player see the normal screen
                    Warning("the server did not accept the prestige request, showing the vanilla screen");
                    await ShowAsync(screen, fallbackState);
                    return;
                }

                Info("prestige request accepted, showing the prestige animation.");
                await ShowAsync(screen, ObtainAnimationState);
            }
            catch (Exception e)
            {
                Error("unexpected error: " + e);
            }
            finally
            {
                _running = false;
            }
        }

        private static async Task ShowAsync(ObtainPrestigeScreen screen, int stateIndex)
        {
            try
            {
                var task = screen.ShowAnotherState(stateIndex);
                if (task != null)
                {
                    await task.AsManaged();
                }
            }
            catch (Exception e)
            {
                Error("ShowAnotherState(" + stateIndex + ") failed: " + e);
            }
        }

        private static void Info(string message) => PrestigeSkipTransferPlugin.Logger?.LogInfo(message);
        private static void Warning(string message) => PrestigeSkipTransferPlugin.Logger?.LogWarning(message);
        private static void Error(string message) => PrestigeSkipTransferPlugin.Logger?.LogError(message);
    }
}
