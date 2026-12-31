using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using SPTushonka.Reflection.Il2Cpp;

namespace PrestigeRework.SkipTransfer
{
    /// <summary>
    /// SPT 5.0 client plugin (BepInEx 6 / IL2CPP): skips the confirmation and item-transfer pages of the prestige
    /// screen. With the server-side PrestigeRework mod the character is inherited directly, so those two pages
    /// have nothing to do.
    /// </summary>
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public sealed class PrestigeSkipTransferPlugin : BasePlugin
    {
        public const string PluginGuid = "com.wangbofan.prestigerework.skiptransfer";
        public const string PluginName = "PrestigeSkipTransfer";
        public const string PluginVersion = "2.0.1";

        internal static ManualLogSource Logger;
        internal static ConfigEntry<bool> SkipConfirmation;
        internal static ConfigEntry<bool> SkipItemTransfer;

        public override void Load()
        {
            Logger = base.Log;

            // Gives us a main-thread SynchronizationContext (idempotent if SPTushonka Core already installed it)
            // so the async patch resumes on the Unity main thread after awaiting IL2CPP tasks.
            MainThread.Install(this);

            SkipConfirmation = Config.Bind(
                "General",
                "SkipConfirmation",
                true,
                "跳过转生的确认页：打开转生界面后直接发送转生请求并播放转生动画。设为 false 恢复确认页。");

            SkipItemTransfer = Config.Bind(
                "General",
                "SkipItemTransfer",
                true,
                "跳过转生的物品转移界面。SkipConfirmation 为 true 时它基本不会出现，仅在请求失败回退时起作用。");

            Logger.LogInfo(PluginName + " " + PluginVersion + " loaded (SkipConfirmation = " + SkipConfirmation.Value + ", SkipItemTransfer = " + SkipItemTransfer.Value + ").");
            PrestigeScreenSkipPatch.Install();
        }
    }
}
