# PrestigeRework · 转生直接继承（SPT 5.0 移植版）

把 SPT 5.0 的 **转生（Prestige）** 从「清空角色、只带走一点东西从头再来」改成 **每次转生直接继承**：
**转生条件保持原版不变**，条件满足后点转生，当前角色**不会重置**，身上的一切（等级、仓库物品、技能、任务进度、商人好感、藏身处、成就等）直接保留；
当前角色直接领取这一档的原版转生奖励并升到下一转生等级。

另附客户端插件 **PrestigeSkipTransfer 2.0.1**（BepInEx 6 / IL2CPP），跳过转生界面里已经没意义的「确认页 / 物品转移页（向自己发送物品）」。

---

## 和你原来的 4.1 版有什么区别

| | 4.1 原版 (1.0.2) | 本版 2.0.1 (SPT 5.0) |
| --- | --- | --- |
| 转生条件 | 改写成仅等级 15/25/35/45，其它条件全删 | **不动**：完全保留 SPT 5.0 原版条件 |
| 配置项 | `RequiredLevels` / `KeepOnlyLevelCondition` | 已移除（不再改条件） |
| 角色重置 | 不重置，直接给当前角色发奖 | 不重置，直接继承（同样不产生任何清档/角色重建） |
| 转生档数 | 4 档 | **6 档**（SPT 5.0 / EFT 1.3.5.1 原版就有 6 个 `elements`） |
| 奖励内容 | 外观解锁 / 技能点 / 物品邮件 / 额外每日任务 / 成就 | 同上，另加 5.0 新增的 **Tarcoin** 奖励；成就改为按等级映射；转生等级写入 `Info.PrestigeLevels.pve` |

> 也就是说：**条件一个字不改**（15 / 25 / 35 / 40 / 47 / 47 级，以及各自的任务、技能、藏身处区域、卢布等要求全部保留，
> 由客户端按原版规则判断能不能点转生），点下去之后 **直接继承**，不再清档。

---

## 特性

- **转生条件原样保留**：`TemplateTable.Prestige` 的 `conditions`、`rewards` 都不改；`/client/prestige/list` 返回的就是 SPT 5.0 原版条件。
- **每次转生直接继承**：拦截 `/client/prestige/obtain` 后，不写 `PendingPrestige`、不设 `IsWiped`，直接在当前角色上发这一档奖励：
  - `CustomizationDirect`：外观/涂装解锁（按原版 `AddHideoutCustomisationUnlock` 处理）；
  - `Skill`：技能点（按原版 `AddSkillPointsToPlayer` 规则）；
  - `Item`：物品奖励通过系统邮件发放（默认保留 1 年，可配置）；
  - `ExtraDailyQuest`：额外每日/每周任务（累加到 `spt.extraRepeatableQuests`）；
  - `Tarcoin`：直接加到 `TarCoinBalance`（5.0 新增奖励类型）；
  - 成就：按等级从 `PrestigeHelper.PrestigeLevelAchievements` 取（第 N 转对应第 N 个成就）；
  - `Stub`：占位奖励，跳过。
- **只发刚达到的这一档**：前几档的奖励在之前转生时已经领过，不会重复补发；必须按 1 → 2 → 3 → 4 → 5 → 6 顺序领取，全部领完后再次请求会被忽略。
- 写入 `PmcData.Prestige[当前档元素 id] = 时间戳`，并按 5.0 原版 `ProcessPendingPrestige` 的规则更新 `Info`：
  `PrestigeLevels.pve = N`、`SelectedPrestigeGameMode = "pve"`、`PrestigeLevel = N`、`PrestigeGameMode = "pve"`。
- **不产生清档**：不修改 `ProfileInfo.IsWiped`（并清理残留的 `PendingPrestige`，防止旧请求触发清档），存档里其它字段一个不动。
- 配置 `DisableItemTransfer`（默认 `true`）：清空每一档 `transferConfigs.stashConfig.filters.includedItems`，
  让物品转移页无物可选（角色不重置，转移没有意义；这不是转生条件，可关掉）。
- 客户端插件 **PrestigeSkipTransfer**：每次打开转生界面都直接跳过确认页和物品转移页（"向自己发送物品"），直接发原版请求并播放转生动画；请求失败自动退回原版界面。

---

## 安装（解压即用，直接拖进游戏目录）

把压缩包里的 **`SPT_Runtime`** 和 **`BepInEx`** 两个文件夹解压/拖到**游戏根目录**
（同时包含 `EscapeFromTarkov.exe`、`SPT_Runtime`、`BepInEx` 的那一层，本机是 `E:\TKF`），提示合并时选「是」。
装好后的路径：

```
E:\TKF\
├── SPT_Runtime\
│   └── user\
│       └── mods\
│           └── PrestigeRework\
│               ├── PrestigeRework.dll
│               ├── README.md
│               └── config\
│                   └── config.json
└── BepInEx\
    ├── plugins\
    │   └── PrestigeSkipTransfer\
    │       ├── PrestigeSkipTransfer.dll
    │       └── README.md
    └── config\
        └── com.wangbofan.prestigerework.skiptransfer.cfg   （首次进游戏后自动生成）
```

> 服务端目录本机已装好：`E:\TKF\SPT_Runtime\user\mods\PrestigeRework`；客户端插件已装好：`E:\TKF\BepInEx\plugins\PrestigeSkipTransfer`。
> 只装服务端也能用（转生界面还是原版三页：确认页 → 物品转移页 → 动画；转移页因筛选被清空，直接点「下一步」即可）。
> 客户端插件依赖 SPT 5.0 客户端自带的 `BepInEx\plugins\sptushonka\SPTushonka.Reflection.dll`（主线程同步上下文 + IL2CPP Task 转换），无需额外安装。

启动服务端后日志应出现：

```
模组：Prestige Rework 版本2.0.1 (GUID: com.wangbofan.prestigerework | targets SPT: ~5.0.1) 作者：wangbofan 已加载
[PrestigeRework] Emptied the item transfer filter of 6 prestige level(s) (DisableItemTransfer = true).
[PrestigeRework] Loaded: 6 vanilla prestige level(s), conditions and rewards left untouched; every prestige is inherited directly by the current character (no wipe). Item transfer filter cleared: True.
```

进游戏后 `BepInEx\LogOutput.log` 应出现：

```
[Info   :  BepInXDX] Loading [PrestigeSkipTransfer 2.0.1]
[Info   :PrestigeSkipTransfer] PrestigeSkipTransfer 2.0.1 loaded (SkipConfirmation = True, SkipItemTransfer = True).
[Info   :PrestigeSkipTransfer] patched EFT.UI.ObtainPrestigeScreen.ShowAnotherState -> confirmation / item transfer states are skipped.
```

---

## 配置

### 服务端 `SPT_Runtime\user\mods\PrestigeRework\config\config.json`

```json
{
  "Enabled": true,
  "DisableItemTransfer": true,
  "GrantAchievements": true,
  "RewardMailStorageSeconds": 31536000
}
```

| 字段 | 默认值 | 说明 |
| --- | --- | --- |
| `Enabled` | `true` | 总开关。`false` 时完全不拦截，恢复原版转生（会清档重建角色） |
| `DisableItemTransfer` | `true` | 清空每一档的物品转移筛选（让转移页无物可选）。不影响转生条件/奖励；想要原版转移页就设 `false` |
| `GrantAchievements` | `true` | 是否发放这一档的转生成就（5.0 按等级映射的成就 id） |
| `RewardMailStorageSeconds` | `31536000` | 奖励物品邮件保留时间（秒，默认 1 年） |

> 转生条件没有配置项：永远用 SPT 5.0 原版模板。改完配置重启服务端生效。

### 客户端 `BepInEx\config\com.wangbofan.prestigerework.skiptransfer.cfg`

首次运行后生成：

| 字段 | 默认值 | 说明 |
| --- | --- | --- |
| `SkipConfirmation` | `true` | 跳过确认页：每次打开转生界面都直接发请求并播放动画 |
| `SkipItemTransfer` | `true` | 跳过物品转移页（"向自己发送物品"）；`SkipConfirmation` 为 true 时基本不会出现，只在确认页被关掉或请求失败回退时起作用 |

两个都设成 `false` 就是完全原版的转生界面。

---

## 原理（给想改的人）

### 服务端

1. `PrestigeReworkMod`（`IOnLoad`，优先级 200001，数据库加载完后、Web 服务器启动前）：
   先打补丁，补丁失败就整个模组禁用（避免改了一半）；**不碰** `TemplateTable.Prestige.Elements[i].Conditions` 和 `Rewards`；
   仅按 `DisableItemTransfer` 清空每档的 `transferConfigs.stashConfig.filters.includedItems`。
2. `PrestigeObtainPatch` 用 Harmony **Prefix** 拦截
   `PrestigeController.ObtainPrestige(MongoId, ObtainPrestigeRequestList)`（5.0.1 方法签名未变）。
   原版这里只是写 `SptData.PendingPrestige` + `ProfileInfo.IsWiped = true`，等下次重建角色（`CreateProfileService` → `PrestigeHelper.ProcessPendingPrestige`）才发奖；
   本模组直接返回 `service.ObtainAsync(...)` 并阻止原方法。
3. `PrestigeGrantService` 对齐 5.0 的 `PrestigeHelper` 逻辑，但只处理**刚达到的这一档**：
   - 下一个档位 = `elements` 里从头开始第一个未被 `PmcData.Prestige` 记录的档（与原版 `TakeWhile` 规则一致）；
   - 逐条处理这一档的 `Rewards`（见上方「特性」列表）；
   - 成就取 `PrestigeHelper.PrestigeLevelAchievements[levelIndex]`（5.0 改为按等级映射，不再按档位 id 映射）；
   - `PmcData.Prestige[element.Id] = TimeUtil.GetTimeStamp()`；
   - `Info` 更新照抄 `ProcessPendingPrestige`：`SelectedPrestigeGameMode` 为 `regular` 且当前计数为 0 时先切到 `pve`，然后 `SetPrestigeLevel("pve", N)` + `UpdateShownPrestige()`；
   - 清掉 `SptData.PendingPrestige`、确保 `IsWiped = false`，保存存档。
4. 5.0 把转生等级拆成了按模式的 `Info.PrestigeLevels`（`regular` / `pve`），并把奖励 `Tarcoin` 从 `AddPrestigeRewardsToProfile` 挪到了 `ProcessPendingPrestige` 里单独结算——这两处本模组都已按 5.0 的实现补齐。

> 转生条件是否满足由**游戏客户端**判断（界面显示的条件就是服务端 `/client/prestige/list` 返回的原版模板，和原版 SPT 完全一样）；
> 原版服务端本来也不校验条件，本模组保持同样的信任模型。

### 客户端插件

`EFT.UI.ObtainPrestigeScreen` 仍是三个状态（0 确认页 / 1 物品转移 / 2 转生动画）。5.0 的变化：

- `_currentSelectedStateIndex` 挪到了基类 `EFT.UI.Screens.StatedEftScreen<TController, TScreen>`（interop 程序集里仍是 public 字段，可直接访问）；
- `_transferItemsState` 和 `PrestigeTransferItemsState.SendItemsAccept()`（返回 `Il2CppSystem.Threading.Tasks.Task<bool>`）仍在；
- 插件用 BepInEx 6（IL2CPP / .NET 10）的 `BasePlugin`，通过 Harmony 对 `ShowAnotherState(int)` 打 Prefix（BepInEx 的 `Il2CppInterop.HarmonySupport` 会自动把它转成原生方法 detour）；
- IL2CPP 的 `Task` 用 SPT 自带 `SPTushonka.Reflection` 的 `AsManaged()` / `ToIl2Cpp()` 和 `MainThread.Install(this)` 在主线程上 await / 回调。

拦截逻辑：界面每次打开都会请求状态 0（`ShowFirstState` → `ShowAnotherState(0)`），确认页点「下一步」请求状态 1。
Prefix 只要看到 `stateIndex == 0`（`SkipConfirmation`）或 `stateIndex == 1`（`SkipItemTransfer`）且当前没有正在发请求，
就改为调用 `SendItemsAccept()` 发原版请求，成功后跳到状态 2；失败/被拒则退回原版对应页面，`_running` 防重入。

> 2.0.1 修掉了 2.0.0 的一个判断错误：2.0.0 还要求 `_currentSelectedStateIndex` 为 `-1`（刚打开）或 `0`（在确认页），
> 但 EFT 5.0 在界面关闭后**不会重置**这个字段，所以只有第一次转生会跳过页面，后面的转生会重新弹出确认页和
> 「向自己发送物品」页。现在不再依赖它。

---

## 兼容性

- 服务端：SPT **5.0.1 – 5.0.x**（`SptVersion ~5.0.1`，.NET 10）。按本机 5.0.1 服务端程序集编译并实测。
  SPT 4.1.x 请使用上游 1.0.2。
- 客户端：SPT 5.0.x 客户端（BepInEx 6.0.0-be / IL2CPP / .NET 10），针对 EFT 1.3.5.1 的 interop 程序集编译。
- 服务端模组不依赖其它 mod；客户端插件依赖 SPT 5.0 自带的 `SPTushonka.Reflection.dll`。

---

## 已验证（SPT 5.0.1 / EFT 1.3.5.1 实测）

- 服务端加载：`[PrestigeRework] Loaded: 6 vanilla prestige level(s), conditions and rewards left untouched; ...`，并清空了 6 档的转移筛选。
- `/client/prestige/list`：6 个 `elements` 的 `id`、`conditions`、`rewards` 与 `SPT_Data/database/templates/prestige.json` 一致
  （仅 SPT 自己加载时本来就会剔除指向已不存在任务的 Quest 条件，与本模组无关）；`includedItems` 全部为 0。
- 用测试档（3 级、`Prestige = {}`）调用 `/client/prestige/obtain`：
  - 第 1 次：日志 `claimed prestige 1 at level 3: 6 customisation unlock(s), 1 skill reward(s), 2 item(s) mailed, 0 extra repeatable quest(s), 50 tarcoin(s), achievement granted: True`；
    `Prestige` 写入第 1 档 id，`PrestigeLevels = {regular:0, pve:1}`，`PrestigeLevel = 1`；Charisma +100；`TarCoinBalance = 50`；成就表新增 `676091c0f457869a94017a23`；外观解锁 8 → 14；
    系统邮件收到 2 件物品；**角色未清档**：等级仍 3、仓库 434 件物品不变、16 个任务、商人好感、藏身处等级全部保留，`wipe=false`、`pendingPrestige=null`。
  - 第 2 次：只发第 2 档奖励（5 个外观解锁、1 个技能奖励、3 件物品邮件、2 个额外每日任务、50 Tarcoin、第 2 个成就），`PrestigeLevels.pve = 2`，仓库/任务/等级仍不变，第 1 档奖励没有重复发。
- 客户端插件：在真实 5.0 客户端启动后，`BepInEx\LogOutput.log` 记录 `Loading [PrestigeSkipTransfer 2.0.1]` 与
  `patched EFT.UI.ObtainPrestigeScreen.ShowAnotherState -> confirmation / item transfer states are skipped.`，无报错。
  每次打开转生界面（无论第几档）预期记录 `skipping the confirmation page ...` → `prestige request accepted, showing the prestige animation.`，
  不再出现原版确认页 /「向自己发送物品」页。
- 测试完成后已把测试存档恢复为测试前状态，服务端/客户端进程均已关闭。

---

## 已知限制与说明

- 转生条件由客户端按原版判断，服务端不重复校验（与原版 SPT 相同）；用修改过的客户端直接发请求可以提前领取。
- 物品转移页选择的物品会被忽略（角色直接继承全部物品，不存在"转移"）；`DisableItemTransfer: false` 时转移页还是原版样子，选了也不影响结果。
- 客户端插件的「跳过页面 → 直接播放动画」只做了真实客户端日志验证，没有做自动化 UI 测试；若你的客户端界面有异常，可先删掉 `BepInEx\plugins\PrestigeSkipTransfer`（服务端功能不受影响）。
- 转生奖励物品通过系统邮件发放，注意邮箱别塞满。
- 第 1 档之后的档位条件较严（任务/技能/藏身处/资金），本模组不改这些条件；达不到条件时客户端不会允许转生。

---

## 卸载

- 服务端：删掉 `SPT_Runtime\user\mods\PrestigeRework` 文件夹并重启服务端。
- 客户端：删掉 `BepInEx\plugins\PrestigeSkipTransfer` 文件夹并重启客户端（`BepInEx\config` 下的 cfg 可留可删）。
- 已经转生过的存档会保留转生等级、奖励和物品（和正常转生一样，没有副作用）。

---

## 从源码构建

需要 .NET 10 SDK。本机 SDK 在 `C:\Users\22437\.dotnet-sdk\dotnet\dotnet.exe`。

```bat
:: 服务端模组（默认读 E:\TKF\SPT_Runtime，可 -p:SptServerDir=... 指定）
dotnet build src\PrestigeRework\PrestigeRework.csproj -c Release -p:SptServerDir="E:\TKF\SPT_Runtime"

:: 客户端插件（默认 GameDir=E:\TKF，可 -p:GameDir=... 指定）
dotnet build src\PrestigeSkipTransfer\PrestigeSkipTransfer.csproj -c Release -p:GameDir="E:\TKF"
```

- 服务端编译只引用 `SPTarkov.Server.Core` / `SPTarkov.Common` / `SPTarkov.DI` / `SPTarkov.Reflection` / `0Harmony` / `SemanticVersioning`，不打包进 mod。
- 客户端插件引用 `BepInEx\core`（BepInEx.Core、BepInEx.Unity.IL2CPP、0Harmony、Il2CppInterop.Runtime）、
  `BepInEx\plugins\sptushonka\SPTushonka.Reflection.dll` 以及 `BepInEx\interop` 下的 `Assembly-CSharp`、`Il2Cppmscorlib`、`Il2CppSystem`、`UnityEngine.CoreModule`、`Sirenix.Serialization`、`Diz.Jobs`。
- 打包：把 `SPT_Runtime\user\mods\PrestigeRework` 与 `BepInEx\plugins\PrestigeSkipTransfer` 两个文件夹按上述相对路径一起压缩，解压到游戏根目录即可。

---

## 更新日志

### 2.0.1

- 客户端插件 PrestigeSkipTransfer 修复：**每次转生都跳过确认页和"向自己发送物品"（物品转移）页**，不再只在第一次打开界面时生效。
  去掉了对 `_currentSelectedStateIndex` 的判断（5.0 关闭界面后它保留旧值，导致后续转生回退到原版页面）。
- 服务端同步升到 2.0.1（行为与 2.0.0 相同：条件保持原版，每次转生直接继承）。

### 2.0.0（SPT 5.0 移植 + 需求调整）

- **不再修改转生条件**：移除了 4.1 版的 `RequiredLevels`、`KeepOnlyLevelCondition` 及条件重写逻辑，完全保留 SPT 5.0 的 6 档原版条件与奖励。
- **每次转生直接继承**：拦截 `PrestigeController.ObtainPrestige`，在当前角色上直接发这一档奖励，不清档、不重建角色、不写 `PendingPrestige`。
- 适配 SPT 5.0 转生数据结构：`Info.PrestigeLevels`（按 `pve`/`regular` 分模式）、`PrestigeGameModes`、按等级映射的 `PrestigeLevelAchievements`、`RewardType.Tarcoin`、`TarCoinBalance`。
- 适配 5.0 奖励内容：外观解锁、技能点、物品邮件、额外每日任务（按值累加）、Tarcoin、成就；每档只发一次。
- 客户端插件移植到 BepInEx 6 / IL2CPP / .NET 10：改用 `BasePlugin`，访问 `StatedEftScreen._currentSelectedStateIndex`、`PrestigeTransferItemsState.SendItemsAccept()`，通过 `SPTushonka.Reflection` 转换 IL2CPP Task 与主线程调度。
- 版本门控 `SptVersion ~5.0.1`；`DisableItemTransfer`、`GrantAchievements`、`RewardMailStorageSeconds` 配置保留。

### 1.0.2（SPT 4.1.x，上游）

- 改为引用 NuGet 上 4.1.2 公开引用程序集编译，4.1.2 – 4.1.6 通用；`SptVersion ~4.1.2`。

### 1.0.1

- `SptVersion` 放宽到 `~4.1.5`；先打补丁再改条件，补丁失败自动禁用。

### 1.0.0

- 首个版本：转生条件改为等级 15/25/35/45，领取不重置角色，奖励同原版。

---

[MIT](LICENSE) © wangbofan（上游 4.1 版）；SPT 5.0 移植版按同一许可发布。
