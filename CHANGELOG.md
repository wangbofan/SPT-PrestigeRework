# Changelog

## 2.0.1

- 客户端插件 PrestigeSkipTransfer 修复：**每次转生都跳过确认页和「向自己发送物品」（物品转移）页**。
  - 不再用 `_currentSelectedStateIndex` 判断界面状态（EFT 5.0 关闭界面后不重置它，导致 2.0.0 只有第一次转生生效，后续转生仍弹原版页面）。
  - 改为按 `ShowAnotherState` 请求的状态序号拦截：0（打开界面/确认页）或 1（物品转移页）→ 直接调 `SendItemsAccept()` 发原版请求，成功后显示状态 2（转生动画）；失败自动回退原版页面。
- 服务端与客户端版本升到 2.0.1；服务端行为不变（条件保持原版，每次转生直接继承）。
## 2.0.0（SPT 5.0 移植）

- 需求调整：**转生条件保持 SPT 5.0 原版不变**（移除 4.1 版的 `RequiredLevels` / `KeepOnlyLevelCondition` 及条件改写逻辑），**每次转生直接继承**（不重置角色、不清档，当前角色保留全部进度）。
- 服务端适配 SPT 5.0.1：`Info.PrestigeLevels`（`pve` / `regular` 分模式）、按等级映射的 `PrestigeLevelAchievements`、`RewardType.Tarcoin` / `TarCoinBalance`、5.0 的 6 档转生模板与奖励；只发放刚达到的这一档奖励（外观解锁、技能点、物品邮件、额外每日任务、Tarcoin、成就）。
- 仅按 `DisableItemTransfer` 清空每档的物品转移筛选（不属于转生条件，可关闭）。
- 客户端插件 PrestigeSkipTransfer 2.0.0 移植到 BepInEx 6 / IL2CPP / .NET 10：改用 `BasePlugin`，访问 `StatedEftScreen._currentSelectedStateIndex`、`PrestigeTransferItemsState.SendItemsAccept()`，通过 SPT 自带的 `SPTushonka.Reflection` 做 IL2CPP Task 转换与主线程调度；删除旧的 4.1 NuGet 构建脚本。
- `SptVersion` 改为 `~5.0.1`；SPT 4.1.x 请使用 1.0.2。

## 1.0.2

**修的是 1.0.0 / 1.0.1 在 4.1.5 上装不上的问题。** 1.0.1 只是把 `SptVersion` 从 `~4.1.6` 放宽到 `~4.1.5`，方向是错的：
真正拦住 4.1.5 用户的不是元数据里的版本范围，而是 CLR 的程序集绑定失败——

```
Could not load file or assembly 'SPTarkov.Server.Core, Version=4.1.6.0, ...'
```

因为 1.0.1 的 DLL 是拿本地 4.1.6 服务端编的，AssemblyRef 里钉死 4.1.6.0，而 4.1.5 服务端只有 4.1.5.0 的程序集，
请求的版本比装的高就必然失败。更麻烦的是 SPT 的模组校验是「一个失败就全都不加载」，
所以这一个 DLL 会连带把同服所有服务端模组一起弄挂。

修法：

- 服务端模组改为引用 **NuGet 上的 SPT 官方 4.1.2 公开引用程序集**（`SPTarkov.Server.Core` / `SPTarkov.Reflection` 4.1.2 包，
  其 AssemblyVersion 是 4.1.0.0），DLL 里的 AssemblyRef 现在是 **4.1.0.0**。
  请求版本低于等于安装版本就能正常绑定，于是 4.1.2 / 4.1.5 / 4.1.6 全都能加载。
- `SptVersion` 相应改为 `~4.1.2`（>= 4.1.2 < 4.2.0）。
- 全量源码对着 4.1.2 的公开 API 重新编译通过，确认用到的每个 SPT 成员（`PrestigeController.ObtainPrestige`、
  `PrestigeHelper.PrestigeAchievements`、`ProfileHelper.AddHideoutCustomisationUnlock`、`RewardHelper.AddAchievementToProfile`、
  `MailSendService.SendSystemMessageToPlayer`、`TemplateTable.Prestige`、`SptData.PendingPrestige` 等）在 4.1.2 就存在，
  功能与奖励内容不变。
- `scripts/build.ps1` 的 `-SptServerDir` 改为可选：不传就用 NuGet 引用程序集，编出来的是通用包；
  传了就用本地服务端（只适合自己调试，产物只能在该版本及以上加载）。
- 4.1.6 已实测；4.1.5 手上没有服务端，仍未实测（但绑定层面的拦路石已经拆掉）。

## 1.0.1

- 支持的 SPT 版本范围从 `~4.1.6` 放宽到 `~4.1.5`（>= 4.1.5 < 4.2.0）。
  SPT 的模组版本检查是「一个不匹配就全部不加载」，范围太窄会把同服的其它模组一起拖下水。
- 加载顺序调整：先打 `ObtainPrestige` 补丁，成功后才改写转生条件。
  补丁打不上（版本接口不一致）时模组自我禁用并报错，不会出现「界面显示可直接领取、实际仍会重置角色」的危险状态。

## 1.0.0

首个公开版本。

### 服务端 PrestigeRework

- 转生 1/2/3/4 的解锁条件改为角色等级 15 / 25 / 35 / 45（可配置）。
- 领取转生后**不再重置角色**：直接给当前角色发奖、写入转生等级并保存存档。
- 奖励内容与原版一致：外观解锁、技能点、物品邮件、额外每日任务、成就。
- 仅发放新达到阶段的奖励，同一阶段重复领取会被忽略。

### 客户端 PrestigeSkipTransfer

- 跳过转生的确认页与物品转移页，点「转生」直接播放动画。
- 请求失败时自动回退到原版界面。
