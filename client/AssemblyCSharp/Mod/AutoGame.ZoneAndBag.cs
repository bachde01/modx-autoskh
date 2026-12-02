using System;
using System.Collections.Generic;
using System.Linq;
using AssemblyCSharp.Mod.Xmap;
using Assets.src.g;
using static AssemblyCSharp.Mod.LoadData;

namespace AssemblyCSharp.Mod
{
    // Chuyển khu, chống kẹt không EXP, bật/tắt đánh quái, về nhà cất đồ SKH và bán rác.
    public static partial class AutoGame
    {
        private static readonly Dictionary<int, long> _recentZones = new Dictionary<int, long>();

        public static void RecordCurrentZoneVisited(long now)
        {
            if (TileMap.zoneID >= 0)
            {
                _recentZones[TileMap.zoneID] = now;
            }
        }

        public static void ClearRecentZones()
        {
            _recentZones.Clear();
        }

        private static bool CanChangeZone(long now)
        {
            return now - mapEnteredAt >= 8000L && now - lastZoneReqAt >= 12000L;
        }

        private static void AskZoneListAndSwitch(long now, bool excludeCurrent, string status)
        {
            if (now - lastZoneAskAt < 15000L) return;
            RecordCurrentZoneVisited(now);
            lastZoneAskAt = now;
            waitingZoneCallback = true;
            zoneExcludeCurrent = excludeCurrent;
            SetState("ZONE", status);
            Service.gI().openUIZone();
        }

        private static bool HandleZoneSelection(long now)
        {
            var prof = GameEvents.Profile;

            // Lệnh đổi khu thủ công từ QLTK
            if (manualZonePending)
            {
                StopCombat();
                if (manualZoneId >= 0)
                {
                    if (TileMap.zoneID == manualZoneId)
                    {
                        manualZonePending = false;
                        return false;
                    }
                    if (now - lastZoneReqAt > 4000L)
                    {
                        lastZoneReqAt = now;
                        Service.gI().requestChangeZone(manualZoneId, -1);
                        manualZonePending = false;
                        ResetNoExpTimer();
                    }
                    SetState("ZONE", "Đổi sang khu " + manualZoneId);
                    return true;
                }
                manualZonePending = false;
                AskZoneListAndSwitch(now, true, "Quét danh sách khu vắng...");
                return true;
            }

            bool isFixed = Account.zoneMode == "fixed" || (Account.zoneMode == "profile" && prof.ZoneStrategy == "fixed");
            if (isFixed)
            {
                int fixedZ = Account.zoneMode == "fixed" ? Account.zoneID : prof.FixedZoneID;
                if (TileMap.zoneID != fixedZ && CanChangeZone(now))
                {
                    StopCombat();
                    lastZoneReqAt = now;
                    Service.gI().requestChangeZone(fixedZ, -1);
                    ResetNoExpTimer();
                    SetState("ZONE", "Vào khu cố định K" + fixedZ);
                    return true;
                }
                return false;
            }

            // Đếm người thật trong khu (chuẩn ModZone.players()) -> nếu đông quá MaxPlayersInZone tự hỏi list khu vắng!
            int otherPlayers = GameEvents.CountOtherPlayersInZone();
            if (prof.MaxPlayersInZone > 0 && otherPlayers >= prof.MaxPlayersInZone && CanChangeZone(now))
            {
                AskZoneListAndSwitch(now, true, "Khu đông (" + (otherPlayers + 1) + " ng) -> tìm khu vắng");
            }
            return false;
        }

        private static int FindBestEmptyZone(bool excludeCurrent)
        {
            var scr = GameScr.gI();
            if (scr == null || scr.zones == null || scr.numPlayer == null) return -1;

            long now = mSystem.currentTimeMillis();
            int bestFreshZone = -1;
            int minFreshPlayers = int.MaxValue;
            int bestAnyZone = -1;
            int minAnyPlayers = int.MaxValue;
            int len = System.Math.Min(scr.zones.Length, scr.numPlayer.Length);
            for (int i = 0; i < len; i++)
            {
                if (excludeCurrent && i == TileMap.zoneID) continue;
                int np = scr.numPlayer[i];
                int mp = (scr.maxPlayer != null && i < scr.maxPlayer.Length) ? scr.maxPlayer[i] : 15;
                if (mp > 0 && np >= mp) continue; // Bỏ qua khu đã đầy!

                if (np < minAnyPlayers)
                {
                    minAnyPlayers = np;
                    bestAnyZone = i;
                }

                long visitedAt;
                bool recentlyVisited = _recentZones.TryGetValue(i, out visitedAt) && (now - visitedAt < 90000L);
                if (!recentlyVisited)
                {
                    if (np == 0) return i;
                    if (np < minFreshPlayers)
                    {
                        minFreshPlayers = np;
                        bestFreshZone = i;
                    }
                }
            }
            if (bestFreshZone >= 0 && minFreshPlayers <= minAnyPlayers + 1)
            {
                return bestFreshZone;
            }
            return bestAnyZone;
        }

        // --- Watchdog chống kẹt 2 tầng ---

        private static void CheckNoExpWatchdog(bool allowZoneSwitch)
        {
            var prof = GameEvents.Profile;
            long now = mSystem.currentTimeMillis();
            if (farmStartAt == 0) farmStartAt = now;
            if (lastTimeHitTn == 0) lastTimeHitTn = now;

            long idleSec = (now - lastTimeHitTn) / 1000L;
            int switchSec = prof.NoExpSwitchSec;
            if (allowZoneSwitch && switchSec <= 0 && prof.IsPrivateTicketMode && !IsInPrivateMap())
            {
                // Khi hết vé phải ra map công cộng đánh thường tạm -> tự bật chống KS 40s!
                switchSec = 40;
            }

            if (allowZoneSwitch && switchSec > 0 && !hasSwitchedForNoExp && idleSec >= switchSec)
            {
                hasSwitchedForNoExp = true;
                AskZoneListAndSwitch(now, true, idleSec + "s không nhảy TN -> đổi khu vắng");
                SocketClient.SendEvent("stuck", idleSec + "s không nhảy TN -> tự đổi khu vắng");
                return;
            }

            int restartSec = prof.NoExpRestartSec >= 40 ? prof.NoExpRestartSec : 95;
            if (idleSec >= restartSec)
            {
                SocketClient.SendEvent("stuck", idleSec + "s không nhảy TN -> thoát tab mở lại");
                Main.exit();
            }
        }

        private static void StartCombat(string status)
        {
            if (!PickMob.IsTanSat) ResetNoExpTimer();
            PickMob.IsTanSat = true;
            PickMob.IsAutoPickItems = true;
            SetState("FARM", status);
        }

        private static void StopCombat()
        {
            PickMob.IsTanSat = false;
            PickMob.IsAutoPickItems = false;
            farmStartAt = 0;
        }

        public static void ResetOnDisconnect()
        {
            StopCombat();
            PickMobController.ResetTransientState();
            lastTimeHitTn = 0;
            farmStartAt = 0;
            noMobSince = 0;
            hasSwitchedForNoExp = false;
            lastTrackedMap = -1;
            mapEnteredAt = 0;
            waitingZoneCallback = false;
            manualZonePending = false;
            targetZone = -1;
            deadSinceAt = 0;
            xmapTripStartAt = 0;
            xmapTargetMap = -1;
            xmapFailCount = 0;
            isPetProtect = false;
            isStoreMode = false;
            isSellMode = false;
            storeTripStartAt = 0;
            sellTripStartAt = 0;
            homeEnteredAt = 0;
            activeBuyKind = "";
            buyTripStartAt = 0;
            buyNpcArrivedAt = 0;
            shopPanelOpenedAt = 0;
            isBuyTDLT = false;
            isBuyLucky = false;
            isBuyTicket = false;
            isBuyGoldBar = false;
            isBuyCharm = false;
            isGetTitle = false;
            pendingClientInput = null;
        }

        public static void OnEnterGameReset()
        {
            StopCombat();
            PickMobController.ResetTransientState();
            ResetNoExpTimer();
            lastTrackedMap = -1;
            mapEnteredAt = mSystem.currentTimeMillis();
            waitingZoneCallback = false;
            deadSinceAt = 0;
            xmapTripStartAt = 0;
            xmapTargetMap = -1;
            xmapFailCount = 0;
        }

        // --- ModItemShop: Cất rương nhà & Bán rác duyệt ngược từ cuối túi về đầu ---

        public static void OnServerBoxFullNotice()
        {
            isStoreMode = false;
            storeTripStartAt = 0;
            if (GameEvents.Profile.OnBoxFull == "stop_at_home")
            {
                SocketClient.SendEvent("box_full", "Rương nhà đã đầy (" + GameEvents.GetBoxUsed() + "/" + GameEvents.GetBoxMax() + ")");
                isBoxDoneStop = true;
                SetState("DONE", "Full rương — đứng nhà chờ");
            }
            else if (GameEvents.Profile.OnBoxFull == "mark_done_rotate")
            {
                SocketClient.SendEvent("box_full", "Rương nhà đã đầy (" + GameEvents.GetBoxUsed() + "/" + GameEvents.GetBoxMax() + ")");
                SetState("DONE", "Full rương — thoát xoay acc");
                Main.exit();
            }
            else
            {
                storeCooldownUntil = mSystem.currentTimeMillis() + 300000L;
                if (!notifiedBoxFullContinue)
                {
                    notifiedBoxFullContinue = true;
                    SocketClient.SendEvent("info", "Rương nhà đã đầy (" + GameEvents.GetBoxUsed() + "/" + GameEvents.GetBoxMax() + ") — tiếp tục đánh (hành trang ẩn)");
                }
                SetState("TRAVEL", "Rương đầy — kệ, quay lại farm (hành trang ẩn)");
            }
        }

        private static void RunStoreAtHome(long now)
        {
            if (storeTripStartAt == 0) storeTripStartAt = now;
            if (now - storeTripStartAt > 45000L)
            {
                isStoreMode = false;
                storeTripStartAt = 0;
                storeCooldownUntil = now + 120000L;
                CloseNpcUi();
                SocketClient.SendEvent("stuck", "Cất rương quá 45s -> hủy tạm 2p quay lại farm");
                SetState("TRAVEL", "Cất rương quá hạn -> quay lại farm");
                return;
            }
            if (IsInPrivateMap())
            {
                SetState("STORE", "Rời map riêng bằng vé 1825");
                if (now - lastTicketUseAt > 3000L)
                {
                    lastTicketUseAt = now;
                    GameEvents.UseItem(1825);
                }
                return;
            }
            if (TileMap.mapID != GameEvents.MyHome())
            {
                SetState("STORE", "Đang về nhà cất đồ SKH/Sao");
                GameEvents.GoHome();
                return;
            }

            if (GameEvents.IsBoxFull())
            {
                OnServerBoxFullNotice();
                return;
            }

            if (now - lastBagOpAt < 650L) return;

            GameEvents.PruneBagAttemptCache();
            // Duyệt ngược từ cuối túi về 0 tránh lệch ô khi server dồn túi
            var bag = global::Char.myCharz().arrItemBag;
            if (bag != null)
            {
                for (int i = bag.Length - 1; i >= 0; i--)
                {
                    Item item = bag[i];
                    if (item != null && GameEvents.ShouldStoreItem(item, i))
                    {
                        lastBagOpAt = now;
                        sbyte bagIdx = (sbyte)(item.indexUI >= 0 ? item.indexUI : i);
                        GameEvents.RecordStoreAttempt(item, i);
                        SetState("STORE", "Cất rương: " + item.template.name);
                        Service.gI().getItem(1, bagIdx);
                        return;
                    }
                }
            }
            isStoreMode = false;
            SetState("TRAVEL", "Cất rương xong — quay lại farm");
        }

        private static void ExitHomeSafe(long now)
        {
            if (homeEnteredAt == 0) homeEnteredAt = now;
            if (now - homeEnteredAt > 15000L)
            {
                SocketClient.SendEvent("stuck", "Kẹt trong nhà > 15s -> thoát tab");
                Main.exit();
                return;
            }

            SetState("TRAVEL", "Thu đậu & ra khỏi nhà");
            bool hasPeas = GameScr.gI() != null && GameScr.gI().magicTree != null &&
                           GameScr.gI().magicTree.currPeas > 0 && !GameScr.gI().magicTree.isUpdateTree;
            bool hasFloorItems = GameScr.vItemMap != null && GameScr.vItemMap.size() > 0;
            if (GameEvents.GetBagFree() > 0 && (hasPeas || hasFloorItems))
            {
                if (now - lastHomeHarvestAt >= 800L)
                {
                    lastHomeHarvestAt = now;
                    if (hasPeas)
                    {
                        Service.gI().openMenu(4);
                        Service.gI().confirmMenu(4, 0);
                    }
                    if (hasFloorItems)
                    {
                        for (int i = 0; i < GameScr.vItemMap.size(); i++)
                        {
                            ItemMap im = (ItemMap)GameScr.vItemMap.elementAt(i);
                            if (im != null) Service.gI().pickItem(im.itemMapID);
                        }
                    }
                }
                if (now - homeEnteredAt < 1800L) return;
            }
            if (TileMap.vGo != null && TileMap.vGo.size() > 0)
            {
                Waypoint wp = (Waypoint)TileMap.vGo.elementAt(0);
                if (wp != null)
                {
                    int tx = wp.maxX - 20;
                    if (global::Char.abs(global::Char.myCharz().cx - tx) > 8)
                    {
                        GameEvents.TeleChar(tx, wp.maxY);
                    }
                }
            }
            if (now - lastHomeExitReqAt >= 700L)
            {
                lastHomeExitReqAt = now;
                Service.gI().getMapOffline();
            }
        }

        private static void RunSellTrash(long now)
        {
            int sellMap = GameEvents.MySpaceStation();
            if (sellTripStartAt == 0)
            {
                sellTripStartAt = now;
                if (global::Char.myCharz() != null) global::Char.myCharz().arrItemShop = null;
                CloseNpcUi();
            }
            if (now - sellTripStartAt > 45000L)
            {
                isSellMode = false;
                sellTripStartAt = 0;
                sellCooldownUntil = now + 120000L;
                CloseNpcUi();
                SocketClient.SendEvent("stuck", "Bán rác Map " + sellMap + " quá 45s -> hủy tạm 2p quay lại farm");
                SetState("TRAVEL", "Bán rác quá hạn -> quay lại farm");
                return;
            }
            if (IsInPrivateMap())
            {
                SetState("SELL", "Rời map riêng đi bán đồ");
                if (now - lastTicketUseAt > 3000L)
                {
                    lastTicketUseAt = now;
                    GameEvents.UseItem(1825);
                }
                return;
            }
            if (TileMap.mapID != sellMap)
            {
                SetState("SELL", "Xmap sang Trạm tàu (Map " + sellMap + ") bán rác");
                XmapController.StartRunToMapId(sellMap);
                return;
            }
            Npc npc = GameEvents.FindNpcByNameOrId(16, "dende", "appule", "bunma");
            int npcId = (npc != null && npc.template != null) ? npc.template.npcTemplateId : 16;
            if (npc != null)
            {
                global::Char.myCharz().npcFocus = npc;
                if (global::Char.abs(npc.cx - global::Char.myCharz().cx) > 30)
                {
                    string npcLabel = (npc.template != null && !string.IsNullOrEmpty(npc.template.name)) ? npc.template.name : "Shop";
                    SetState("SELL", "Tới NPC " + npcLabel);
                    if (now - lastNpcTeleAt > 600L)
                    {
                        lastNpcTeleAt = now;
                        GameEvents.TeleChar(npc.cx, GameEvents.GetYGround(npc.cx, npc.cy));
                    }
                    return;
                }
            }
            if (GameCanvas.panel != null && GameCanvas.panel.isShow)
            {
                if (global::Char.myCharz().arrItemShop == null)
                {
                    if (shopPanelOpenedAt == 0) shopPanelOpenedAt = now;
                    else if (now - shopPanelOpenedAt > 2500L)
                    {
                        shopPanelOpenedAt = 0;
                        CloseNpcUi();
                    }
                    return;
                }
                shopPanelOpenedAt = 0;
                if (now - lastBagOpAt < 650L) return;
                GameEvents.PruneBagAttemptCache();
                // Duyệt ngược từ cuối túi về 0 tránh lệch index!
                var bag = global::Char.myCharz().arrItemBag;
                if (bag != null)
                {
                    for (int i = bag.Length - 1; i >= 0; i--)
                    {
                        Item item = bag[i];
                        if (item != null && GameEvents.ShouldSellItem(item, i))
                        {
                            lastBagOpAt = now;
                            short bagIdx = (short)(item.indexUI >= 0 ? item.indexUI : i);
                            GameEvents.RecordSellAttempt(item, i);
                            SetState("SELL", "Bán rác: " + item.template.name);
                            Service.gI().saleItem(0, 1, bagIdx);
                            Service.gI().saleItem(1, 1, bagIdx);
                            return;
                        }
                    }
                }
                isSellMode = false;
                GameCanvas.panel.ForceHide();
                SetState("TRAVEL", "Đã bán sạch đồ rác");
                return;
            }
            shopPanelOpenedAt = 0;
            OpenNpcMenuAndSelect(npcId, ShopCaptions);
        }

    }
}
