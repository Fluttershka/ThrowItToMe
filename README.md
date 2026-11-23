# THROW IT TO ME!!!

A **RimWorld 1.7** mod that lets colonists throw items from their inventory to nearby pawns.

允许 **RimWorld 1.7** 殖民者将背包（物品栏）中携带的物品扔给附近的小人。

![Preview](About/Preview.png)

## Features / 主要特性

- **Weight & Stack Limits / 重量与数量限制**: Configurable maximum throw weight (default `5.0 kg`) and maximum stack count per throw (default `1`).
- **Shooting-Based Range / 射击技能决定射程**: Throw distance scales with the thrower's Shooting skill (`baseRange + shootingLevel * rangePerLevel`, defaults to `4.0` cells at Lv.0 up to `16.0` cells at Lv.20).
- **Over-Wall Throwing / 隔墙扔物品**: Optional setting to allow lobbing items over walls and obstacles. Disallowed only when the thrower's cell or target's cell is roofed, or when overhead mountain (thick roof) blocks the path; thin roofs along the flight path can be thrown over, and direct line-of-sight throws indoors are always allowed.
- **Equipped Weapon Throwing & Auto-Equip / 装备武器投掷与空手自动装备**: Colonists can throw their currently equipped weapon (subject to weight limits). If the receiver is unarmed and eligible to equip it, they automatically catch and equip the weapon!
- **Three Trigger Methods / 三种触发方式**:
  1. **Right-click a nearby pawn** while selecting the thrower to pick an inventory item or equipped weapon.
  2. **"Throw Item" Gizmo** on the selected colonist's command bar with live range ring and target feedback.
  3. **Gear / Inventory Tab right-click menu** (`Throw to nearby pawn...`) for both inventory items and equipped weapons — supports both the Vanilla Gear tab and **Nice Inventory Tab** (`andromeda.niceinventorytab`).
- **Smooth Arc & Safe Delivery / 抛物线飞行与安全结算**: Items fly along a parabolic arc directly into the target pawn's hands or inventory (or safely drop at their feet if over-encumbered, out of bulk/space, downed, or unable to catch) without interrupting the receiver's current job.
- **Combat Extended, CE - Magazine Fed & Simple Sidearms Soft Compatibility / 软兼容**: Automatically respects CE `CompInventory` weight + bulk limits, refreshes CE inventory/ammo caches immediately on throw & catch, notifies CE `HoldTracker`, cleans up `CE-MagazineFed` magazine/weapon plan metadata while preserving loaded magazines/rounds, and syncs Simple Sidearms weapon memory (`InformOfDroppedSidearm`, `InformOfAddedPrimary`, `InformOfAddedSidearm`).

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
