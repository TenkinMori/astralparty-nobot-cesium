# 补人机开关（CesiumLoader 版）

<p align="left">
  <img src="icon.png" width="96" alt="icon">
</p>

> **游戏：吉星派对（Astral Party）**
> **插件名：缺人时不补人机** ｜ **作者：TenkinMori**
>
> 这是一个 CesiumLoader 托管模组：把 `NoBotMod.dll` 放进
> `AstralParty_ModLoader/mods/NoBotMod/` 就生效。

## 作用

**在房间界面左侧决定「是否补全人机」。**

游戏原本的行为是：人不满就弹一个提示，确认后发 `StartGameC2S { IsAddBot = true }`，
服务端据此补齐人机。本模组在左侧设置面板加一行

```text
补全人机        是 / 否
```

点一下就在「是 / 否」之间切换，**立刻写进 `mods/NoBotMod/config.json`，下次进房间沿用上次的选择**：

- **否**：人不够也直接开局，不补人机（模组原本的行为）
- **是**：什么都不改，恢复游戏原本的「补人机」逻辑

默认是 **否**。

- 只改本机发出去的那一个字段，不改服务端、不改热更包
- 纯托管实现，不用改游戏文件、不用 Harmony

## 特点

| | 说明 |
|---|---|
| 载体 | `NoBotMod.dll`（CesiumLoader 托管模组） |
| 依赖 | CesiumLoader 4.x（清单声明 3.1.1+，实测 4.1.11） |
| 安装位置 | `AstralParty_ModLoader/mods/NoBotMod/` |
| 配置文件 | `AstralParty_ModLoader/mods/NoBotMod/config.json`（`fillBots`） |
| 开关位置 | 房间等待界面左侧设置面板，「房间ID / 密码」下方 |
| 游戏更新后 | 只要 `StartGameC2SCall` 签名不变就继续有效 |
| 原理 | 运行时替换 RPC 实例 + 往房间面板挂一行可点击设置，不发额外包 |

## 安装

前提：游戏已安装 CesiumLoader（根目录有 `version.dll` 和 `AstralParty_ModLoader/`）。

1. 关闭游戏
2. 把 `dist/NoBotMod/` 整个文件夹复制到：

   ```text
   游戏目录/AstralParty_ModLoader/mods/NoBotMod/
   ├─ NoBotMod.dll
   ├─ NoBotMod.json
   └─ icon.png
   ```

3. 重启游戏

看 `AstralParty_ModLoader/logs/activity-mod-*.log`，出现下面几行即生效：

```text
[NoBotMod] 已接管 StartGameC2S：按房间界面「补全人机」设置决定是否补人机
[NoBotMod] 已加载，补全人机=否
[NoBotMod] 已在房间设置左侧加入「补全人机」选项（面板出现后 0 ms）
```

进房间后点一下那一行，日志会多一条 `补全人机 = 是（已保存）` 或 `补全人机 = 否（已保存）`。

卸载：删除 `mods/NoBotMod/` 文件夹，重启游戏。

## 配置

`mods/NoBotMod/config.json` 里只有一个键，也可以在游戏里点 UI 改：

| 键 | 默认 | 说明 |
|---|---|---|
| `fillBots` | `false` | 是否补全人机。`false` = 人不够也直接开局；`true` = 恢复游戏原本行为 |

改完保存后加载器会自动热重载，房间界面那一行文字会跟着变。

## 原理

### 发包前改写 IsAddBot

`Core.Net.StartGameC2SRPC` 是 public、非 sealed，`StartGameC2SCall` 是 public virtual，
`Core.Net.RPCMsgManager.StartGameC2S` 是 public 字段，所以可以直接换实例：

```csharp
internal sealed class NoBotStartGameRPC : StartGameC2SRPC
{
    public override RPCAsyncResult StartGameC2SCall(StartGameC2S req)
    {
        if (req != null && !_owner.FillBots) req.IsAddBot = false;
        return base.StartGameC2SCall(req);
    }
}
```

重连后 RPC 管理器可能重建，`OnUpdate` 每秒巡检一次，发现不是我们的子类就重新挂上。

### 房间界面的那一行

`RoomWaitPanel` 左侧就是 `UICom_RoomSetting`（`com_SetRoom`）。官方那个列表每次刷新都会
`numItems = 0` 重建，所以不往里塞，而是把自建的一行 `UIRoomSetting_Com_SetItem` 直接挂到面板上，
放在「房间ID / 密码」下方：

```csharp
row.txt_Type.text = "补全人机";
row.txt_Content.text = owner.FillBots ? "是" : "否";
row.btn_Click.onClick.Set(...);   // 点击 = 取反 + 写盘
panel.AddChild(row);
```

挂行目标是 `UIManager.inst.currentPanel`：只有当前正在显示的房间面板才是目标
（`(RoomWaitPanel)currentPanel` → `UIObject.com_SetRoom`），不会挂到界面树里已隐藏的旧面板上。
时机是事件驱动的：订阅 `UIManager.signal.showPanel`（`UIManager.OpenPanel` 里
`signal.showPanel.Dispatch(panelType)`），房间界面一显示就在同一帧把行加上；
另有 0.1 秒一次的兜底巡检，处理面板被重建或漏信号的情况。实测日志里是「面板出现后 0 ms」。

全程纯托管：不碰 `AstralParty.Runtime.dll` 补丁、不用 Harmony。

## 构建

需要 .NET SDK 8+：

```powershell
pwsh -File build.ps1
```

产物在 `dist/NoBotMod/`。

- `lib/CesiumLoader.SDK.dll`：CesiumLoader SDK 4.1.11（MIT，随仓库提供以便直接构建）
- `refs/game/*.dll`：游戏热更程序集（2026-11-12 国服版本），只用于编译引用；
  游戏更新后可用 CesiumLoader 仓库的 `tools/fetch-game-refs.ps1` 重新提取，或替换本目录

## 版本

- `1.2.4`：房间界面左侧新增「补全人机 是/否」开关，切换即保存到 `config.json`，下次沿用；
  挂行改成 `currentPanel` + `showPanel` 事件驱动（面板出现后 0 ms 挂上），并保证面板复用时只有一行；
  适配 CesiumLoader 4.x 配置体系（`mods/NoBotMod/config.json`）
- `1.1.0`：插件名 **缺人时不补人机**、作者 TenkinMori、新图标

## 兼容性

- CesiumLoader SDK 3.1.1+（模组清单声明的下限；实测 4.1.11）
- 游戏版本 3.3.0（2026-11-12 更新后）
- 仅 Windows x64

## 许可

- 本模组代码：MIT（见 `LICENSE`）
- `lib/CesiumLoader.SDK.dll`：CesiumLoader SDK，MIT，版权归其作者
- `refs/game/` 下的游戏程序集版权归游戏官方，仅用于编译，不随本模组运行
