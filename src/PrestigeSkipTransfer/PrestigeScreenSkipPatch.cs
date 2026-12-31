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
    /// ObtainPrestigeScreen runs three states: 0 = confirmation, 1 = item transfer, 2 = obtain animation.
    ///   - opening the screen asks for state 0 (the confirmation page);
    ///   - "next" on the confirmation state asks for state 1 (the pointless transfer screen);
    /// We intercept those two transitions, send the prestige request through the original client code
    /// (PrestigeTransferItemsState.SendItemsAccept) and jump straight to the animation state.
    ///
    /// SPT 5.0 notes:
    ///   - _currentSelectedStateIndex moved to the StatedEftScreen base class (still accessible as a public field in
    ///     the interop assembly), _transferItemsState is still on ObtainPrestigeScreen and SendItemsAccept still
    ///     returns Task&lt;bool&gt;.
    ///   - IL2CPP tasks are converted with SPTushonka.Reflection's AsManaged()/ToIl2Cpp() helpers; the plugin's Load
    ///     installs the main-thread SynchronizationContext so awaits resume on the Unity main thread.
    /// </summary>
    internal static class PrestigeScreenSkipPatch
    {
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const string ScreenTypeName = "EFT.UI.ObtainPrestigeScreen";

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

            int current;
            try
            {
                current = __instance._currentSelectedStateIndex;
            }
            catch (Exception e)
            {
                Error("could not read _currentSelectedStateIndex: " + e);
                return true;
            }

            // the screen was just opened: state 0 with no state selected yet
            if (skipConfirmation && stateIndex == 0 && current < 0)
            {
                Info("skipping the confirmation screen for " + __instance.GetType().Name + ".");
                _running = true;
                try
                {
                    __result = RunAsync(__instance, 0, 1).ToIl2Cpp();
                }
                catch (Exception e)
                {
                    _running = false;
                    Error("could not start the prestige request: " + e);
                    return true;
                }

                return false;
            }

            // "next" on the confirmation state: the original code would show the transfer screen
            if (skipTransfer && stateIndex == 1 && current == 0)
            {
                Info("skipping the item transfer screen for " + __instance.GetType().Name + ".");
                _running = true;
                try
                {
                    __result = RunAsync(__instance, 1, 1).ToIl2Cpp();
                }
                catch (Exception e)
                {
                    _running = false;
                    Error("could not start the prestige request: " + e);
                    return true;
                }

                return false;
            }

            return true;
        }

        private static async Task RunAsync(ObtainPrestigeScreen screen, int fallbackState, int animationState)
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

                await ShowAsync(screen, animationState);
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
