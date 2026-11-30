using System;
using System.Collections.Generic;
using System.Linq;
using AssemblyCSharp.Mod.Xmap;
using UnityEngine;
using static AssemblyCSharp.Mod.LoadData;

namespace AssemblyCSharp.Mod
{
    // Gom snapshot đồ rơi và đẩy Telemetry NDJSON về Go Manager.
    public static partial class GameEvents
    {
        // --- Telemetry NDJSON đẩy về Go Manager ---

        private static long _lastTelemetryEvalAt = 0;

        public static void ResetTelemetryCache()
        {
            _lastTelemetrySig = "";
            _lastTelemetryAt = 0;
            _lastTelemetryEvalAt = 0;
        }

        private static bool IsInventoryTemplatesReady(global::Char c)
        {
            return c != null &&
                   c.arrItemBag != null &&
                   c.arrItemBox != null &&
                   ItemTemplates.itemTemplates != null &&
                   ItemTemplates.itemTemplates.size() > 0 &&
                   GameScr.gI() != null &&
                   GameScr.gI().iOptionTemplates != null &&
                   GameScr.gI().iOptionTemplates.Length > 0;
        }

        internal static void HealPlaceholderTemplates(Item[] arr)
        {
            if (arr == null) return;
            ItemOptionTemplate[] optArr = (GameScr.gI() != null) ? GameScr.gI().iOptionTemplates : null;
            for (int i = 0; i < arr.Length; i++)
            {
                Item it = arr[i];
                if (it == null) continue;
                if (it.template != null && it.template.type == 99 && ItemTemplates.itemTemplates != null && ItemTemplates.itemTemplates.size() > 0)
                {
                    ItemTemplate real = (ItemTemplate)ItemTemplates.itemTemplates.get(it.template.id);
                    if (real != null) it.template = real;
                }
                if (it.itemOption != null && optArr != null)
                {
                    for (int j = 0; j < it.itemOption.Length; j++)
                    {
                        ItemOption io = it.itemOption[j];
                        if (io != null && io.optionTemplate != null && io.optionTemplate.type == -1)
                        {
                            int oid = io.optionTemplate.id;
                            if (oid >= 0 && oid < optArr.Length && optArr[oid] != null)
                            {
                                io.optionTemplate = optArr[oid];
                            }
                        }
                    }
                }
            }
        }

        private static List<object> CollectLootSnapshot(out bool lootReady)
        {
            var list = new List<object>();
            var c = global::Char.myCharz();
            lootReady = IsInventoryTemplatesReady(c);
            if (lootReady)
            {
                HealPlaceholderTemplates(c.arrItemBody);
                HealPlaceholderTemplates(c.arrItemBox);
                HealPlaceholderTemplates(c.arrItemBag);
            }
            if (c != null)
            {
                CollectFromArray(c.arrItemBox, "box", list);
                CollectFromArray(c.arrItemBag, "bag", list);
            }
            return list;
        }

        private static void CollectFromArray(Item[] arr, string loc, List<object> dst)
        {
            if (arr == null) return;
            for (int i = 0; i < arr.Length; i++)
            {
                Item it = arr[i];
                if (it == null || it.template == null || it.template.type > 4) continue;
                bool skh = IsSKH(it);
                int stars = GetStars(it);
                if (!skh && stars <= 0) continue;
                dst.Add(new
                {
                    template_id = it.template.id,
                    name = it.template.name,
                    type = it.template.type,
                    is_skh = skh,
                    set_name = skh ? ExtractSKHSetName(it) : "",
                    stars = stars,
                    location = loc
                });
            }
        }

        private static void PushTelemetryIfNeeded()
        {
            if (!SocketClient.IsConnected) return;
            long now = mSystem.currentTimeMillis();
            if (now - _lastTelemetryEvalAt < 800L) return;
            _lastTelemetryEvalAt = now;

            var c = global::Char.myCharz();
            if (c == null) return;
            int bagUsed = GetBagUsed();
            int boxUsed = GetBoxUsed();
            string mapName = (TileMap.mapNames != null && TileMap.mapID >= 0 && TileMap.mapID < TileMap.mapNames.Length)
                ? TileMap.mapNames[TileMap.mapID] : ("Map " + TileMap.mapID);

            string mamRemain = GetMamRemain();
            RefreshPrivateTicketCache(c.arrItemBag);
            int pkLuck, dhLuck, gohanLuck, coLuck;
            string tName, tRem;
            ComputeLuckAndTitle(out pkLuck, out dhLuck, out gohanLuck, out coLuck, out tName, out tRem);
            int luckPct = pkLuck + dhLuck + gohanLuck + coLuck;
            string luckDet = BuildLuckDetailString(pkLuck, dhLuck, gohanLuck, coLuck);
            bool lootReady;
            var lootSnap = CollectLootSnapshot(out lootReady);
            bool inPrivMap = AutoGame.IsInPrivateMap();
            int lastExpSec = AutoGame.GetLastExpIdleSec(now);
            int hitsPerMin = AutoGame.GetExpHitsLastMinute(now);
            int totalHits = AutoGame.GetTotalExpHits();
            string targetMob = "";
            if (c.mobFocus != null && c.mobFocus.hp > 0 && c.mobFocus.status != 0 && c.mobFocus.status != 1)
            {
                string mName = (c.mobFocus.getTemplate() != null && !string.IsNullOrEmpty(c.mobFocus.getTemplate().name))
                    ? c.mobFocus.getTemplate().name : ("Mob#" + c.mobFocus.mobId);
                targetMob = mName + " (" + c.mobFocus.hp + "/" + c.mobFocus.maxHp + ")";
            }

            string activeSkill = PickMobController.GetActiveSkillLabel(c);
            string sig = string.Concat(TileMap.mapID, "|", TileMap.zoneID, "|", inPrivMap ? "1" : "0", "|", AutoGame.fsmState, "|",
                AutoGame.isStatus, "|", activeSkill, "|", bagUsed, "|", boxUsed, "|", c.luong, "|", c.luongKhoa, "|",
                IsConMam() ? "1" : "0", "|", mamRemain, "|", _cachedTicketText, "|", luckPct, "|", tName, "|", tRem, "|",
                lootReady ? "1" : "0", "|", lootSnap.Count, "|",
                AutoGame.isPaused ? "1" : "0", "|", Profile.BlackScreenVPS ? "1" : "0");

            if (sig == _lastTelemetrySig && now - _lastTelemetryAt < 3000) return;

            _lastTelemetrySig = sig;
            _lastTelemetryAt = now;

            SocketClient.SendTelemetry(new
            {
                char_name = c.cName,
                gender = c.cgender,
                map_id = TileMap.mapID,
                map_name = mapName,
                zone_id = TileMap.zoneID,
                zone_players = GetCurrentZonePlayers(),
                zone_max = GetCurrentZoneMax(),
                cx = c.cx,
                cy = c.cy,
                in_private_map = inPrivMap,
                ticket_remain = _cachedTicketText,
                last_exp_sec = lastExpSec,
                hits_per_min = hitsPerMin,
                total_hits = totalHits,
                target_mob = targetMob,
                active_skill = activeSkill,
                hp = c.cHP,
                hp_max = c.cHPFull,
                mp = c.cMP,
                mp_max = c.cMPFull,
                power = c.cPower,
                gold = c.xu,
                gem = c.luong,
                gem_lock = c.luongKhoa,
                tdlt_minutes = GetTimeTDLT(),
                has_tdlt_active = ItemTime.isExistItem(ID_ICON_ITEM_TDLT),
                has_lucky_grass = ItemTime.isExistItem(ID_ICON_ITEM_COBONLA),
                is_new_member = IsConMam(),
                mam_remain = mamRemain,
                luck_percent = luckPct,
                luck_detail = luckDet,
                title_name = tName,
                title_remain = tRem,
                title_expiry_ms = _titleExpiryMs,
                bag_used = bagUsed,
                bag_max = c.arrItemBag != null ? c.arrItemBag.Length : 20,
                box_used = boxUsed,
                box_max = GetBoxMax(),
                fsm_state = AutoGame.fsmState,
                status_text = AutoGame.isStatus,
                paused = AutoGame.isPaused,
                black_screen = Profile.BlackScreenVPS,
                active_proxy = Account.proxy == "home" ? "Home" : IpConnect,
                loot_ready = lootReady,
                loot = lootSnap
            });
        }

        // --- Paint Siêu Nhẹ (Cached + Màn Đen VPS + Bảng SKH 0-0-0-0-0 chuẩn Áo-Quần-Găng-Giày-Rd) ---

    }
}
