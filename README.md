# THROW IT TO ME!!!

A **RimWorld 1.7** mod that lets colonists throw items from their inventory to nearby pawns.

允许 **RimWorld 1.7** 殖民者将背包（物品栏）中携带的物品扔给附近的小人。

![Preview](About/Preview.png)

## Features / 主要特性

- **Weight & Stack Limits / 重量与数量限制**: Configurable maximum throw weight (default `5.0 kg`) and maximum stack count per throw (default `1`).
- **Shooting-Based Range / 射击技能决定射程**: Throw distance scales with the thrower's Shooting skill (`baseRange + shootingLevel * rangePerLevel`, defaults to `4.0` cells at Lv.0 up to `16.0` cells at Lv.20).
- **Over-Wall Throwing (Unroofed Only) / 隔墙扔物品（无屋顶时）**: Optional setting to allow lobbing items over walls and obstacles when the thrower, target, and flight path are completely unroofed. Direct line-of-sight throws indoors are always allowed.
- **Three Trigger Methods / 三种触发方式**:
  1. **Right-click a nearby pawn** while selecting the thrower to pick an item from inventory.
  2. **"Throw Item" Gizmo** on the selected colonist's command bar with live range ring and target feedback.
  3. **Gear / Inventory Tab right-click menu** (`Throw to nearby pawn...`) — supports both the Vanilla Gear tab and **Nice Inventory Tab** (`andromeda.niceinventorytab`).
- **Smooth Arc & Safe Delivery / 抛物线飞行与安全结算**: Items fly along a parabolic arc directly into the target pawn's inventory (or safely drop at their feet if over-encumbered, out of bulk/space, downed, or unable to catch) without interrupting the receiver's current job.
- **Combat Extended & CE - Magazine Fed Soft Compatibility / CE 与弹匣供弹软兼容**: Automatically respects CE `CompInventory` weight + bulk limits, refreshes CE inventory/ammo caches immediately on throw & catch, notifies CE `HoldTracker` for received items, and resets `CE-MagazineFed` magazine `preferredPlanIndex` when thrown to another pawn.

## Requirements / 前置依赖

- RimWorld **1.7**
- [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077) (`brrainz.harmony`)

## Installation / 安装方法

1. Download or clone this repository into your RimWorld `Mods/` directory.
2. Enable **THROW IT TO ME!!!** in the in-game Mods menu (load after `Harmony` and `Nice Inventory Tab` if installed).
3. Configure limits and options in **Options → Mod Settings → THROW IT TO ME!!!**.

## Building from Source / 从源码编译

```bash
dotnet build Source/ThrowItem.csproj -c Release
```

You can override `RimWorldDir` and `WorkshopDir` MSBuild properties if your RimWorld installation is in a custom path:

```bash
dotnet build Source/ThrowItem.csproj -c Release -p:RimWorldDir="C:\Path\To\RimWorld" -p:WorkshopDir="C:\Path\To\Workshop\294100"
```
