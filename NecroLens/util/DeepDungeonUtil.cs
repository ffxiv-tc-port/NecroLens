using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Dalamud.Game.Text;
using Dalamud.Game.Text.SeStringHandling;
using ECommons.DalamudServices;
using ECommons.GameHelpers;
using NecroLens.Data;
using NecroLens.Model;

namespace NecroLens.util;

[SuppressMessage("ReSharper", "PatternIsRedundant")] // RSRP-492231
[SuppressMessage("ReSharper", "InconsistentNaming")]
public static class DeepDungeonUtil
{
    public static uint MapId => ClientState.TerritoryType;

    private const uint DeepDungeonIntendedUse = 31;
    private static uint cachedMapId = uint.MaxValue;
    private static bool cachedInDeepDungeon;

    /// <summary>
    /// 內建四組地圖清單之一，或 TerritoryType 的用途是深層迷宮（31）。台服 7.30 用途 31 恰好是前三組的 40 張，
    /// 巡禮道 10 張仍是用途 0 的佔位列 ⇒ 兩者取聯集。以地圖 ID 快取，只在框架／繪製執行緒呼叫。
    /// </summary>
    public static bool InDeepDungeon
    {
        get
        {
            var map = MapId;
            if (map != cachedMapId)
            {
                cachedInDeepDungeon = InPotD || InHoH || InEO || InPT || IsDeepDungeonTerritory(map);
                cachedMapId = map;
            }

            return cachedInDeepDungeon;
        }
    }

    private static bool IsDeepDungeonTerritory(uint map) =>
        DataManager.GetExcelSheet<Lumina.Excel.Sheets.TerritoryType>().TryGetRow(map, out var row)
        && row.TerritoryIntendedUse.RowId == DeepDungeonIntendedUse;
    public static bool InPotD => DataIds.PalaceOfTheDeadMapIds.Contains(MapId);
    public static bool InHoH => DataIds.HeavenOnHighMapIds.Contains(MapId);
    public static bool InEO => DataIds.EurekaOrthosMapIds.Contains(MapId);
    public static bool InPT => DataIds.PilgrimsTraverseMapIds.Contains(MapId);

    public static bool IsPomanderUsable(Pomander pomander)
    {
        // Only in Deep Dungeon of course :D
        var usable = InDeepDungeon;

        if (!usable)
        {
            PrintChatMessage(Strings.Pomander_NotInDeepDungeon);
            return false;
        }

        // 換層讀取中角色還沒載入，讀不到狀態列。
        var statusList = Player.Status;
        if (statusList == null)
        {
            var displayName = DungeonService.PomanderNames.GetValueOrDefault(pomander, pomander.ToString());
            PrintChatMessage(string.Format(Strings.Pomander_NotUsableNow, displayName));
            return false;
        }

        // checking for item penalty if not serenity
        if (pomander != Pomander.Serenity && pomander != Pomander.SerenityProtomander)
        {
            var itemPenalty = statusList.Where(s => s.StatusId == DataIds.ItemPenaltyStatusId);
            usable = usable && !itemPenalty.Any();
        }

        if (!usable)
        {
            PrintChatMessage(Strings.Pomander_ItemPenalty);
            return false;
        }

        usable = usable && pomander switch
        {
            // Normal Pomander can be used in PotD and HoH
            >= Pomander.Safety and <= Pomander.Serenity or Pomander.Intuition or Pomander.Raising => InPotD || InHoH || InPT,

            // PotD exclusive Pomander
            Pomander.Rage or Pomander.Lust or Pomander.Resolution => InPotD,

            // Eureka exclusive Pomander
            Pomander.Frailty or Pomander.Concealment or Pomander.Petrification => InHoH,

            // Protomander can be used in EO only
            >= Pomander.LethargyProtomander and <= Pomander.RaisingProtomander => InEO,

            >= Pomander.HastePomander and <= Pomander.DevotionPomander => InPT,

            _ => false
        };

        if (!usable)
        {
            var name = DungeonService.PomanderNames.GetValueOrDefault(pomander, pomander.ToString());
            PrintChatMessage(string.Format(Strings.Pomander_NotInThisDungeon, name));
            return false;
        }

        return usable;
    }

    public static bool TryFindPomanderByName(string name, out Pomander pomander)
    {
        pomander = default;
        if (name.IsNullOrEmpty())
        {
            PrintChatMessage(Strings.Pomander_NeedName);
            return false;
        }

        var sheet = DataManager.GetExcelSheet<Lumina.Excel.Sheets.DeepDungeonItem>()!;
        // 台服的 DeepDungeonItem 把名稱放在 Name，Singular 欄位全是空字串；
        // 比對 Singular 在台服永遠找不到任何魔陶器（/pomander <名稱> 整個失效）。其他語系的 Name 也有值。
        // 23～35 是正統優雷卡的魔科學器變體（打基本款的名稱，下面再換算）；36 起是巡禮道專屬。
        var matches = sheet.Where(e => e.RowId is > 0 and < 23 or > 35)
                           .Where(e => e.Name.ToString().Contains(name, StringComparison.OrdinalIgnoreCase))
                           .ToList();

        if (matches.Count > 1)
        {
            PrintChatMessage(string.Format(Strings.Pomander_MultipleMatches, name));
        }
        else if (!matches.Any())
        {
            // Nothing found? Try match with enum
            if (!Enum.TryParse(name, true, out pomander))
            {
                PrintChatMessage(string.Format(Strings.Pomander_NoMatches, name));
            }
        }
        else
        {
            pomander = (Pomander)matches.First().RowId;
        }

        // if we are in EO and use normal names we have to shift them
        if (InEO)
        {
            if (pomander is >= Pomander.Safety and <= Pomander.Serenity)
            {
                pomander += 22;
            }

            if (pomander is Pomander.Intuition or Pomander.Raising)
            {
                pomander += 20;
            }
        }

        return pomander != default;
    }


    public static void PrintChatMessage(string msg)
    {
        var message = new XivChatEntry
        {
            Message = new SeStringBuilder()
                      .AddUiForeground($"[NecroLens] ", 48)
                      .Append(msg).Build()
        };

        Svc.Chat.Print(message);
    }
}
