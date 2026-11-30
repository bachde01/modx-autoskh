using System;
using System.Collections.Generic;
using System.Linq;
using AssemblyCSharp.Mod.Xmap;
using Assets.src.g;
using static AssemblyCSharp.Mod.LoadData;

namespace AssemblyCSharp.Mod
{
    /// <summary>
    /// Máy Trạng Thái (FSM) Up Set Kích Hoạt 24/7 — MOD X · H TEAM
    /// với bộ lọc từng bộ SKH, giữ >= N sao và điều phối đa tab Golang.
    /// </summary>
    public static partial class AutoGame
    {
        public static bool isAuto = false;
        public static bool isPaused = false;
        public static bool isConnect = false;

        public static string fsmState = "IDLE";
        public static string isStatus = "Khởi động";

        // Tương thích hook Panel.cs / Char.cs
        public static bool OnGiaoDich = false;
        public static bool StepGiaoDich = false;
        public static bool isPetProtect = false;
        public static bool isSaoMayLuoiThe = false;

        // Cờ trạng thái tác vụ
        public static bool isStoreMode = false;
        public static bool isSellMode = false;
        public static bool isBuyTDLT = false;
        public static bool isBuyLucky = false;
        public static bool isBuyTicket = false;
        public static bool isBuyGoldBar = false;
        public static bool isBuyCharm = false;
        public static bool isGetTitle = false;
        public static bool isBoxDoneStop = false;
        public static bool isUsingPrivateTicket = false;
        private static bool notifiedBoxFullContinue = false;

        // Sub-FSM tự lấy & gia hạn Danh hiệu Tay nhanh hơn não (1673) bằng 10 Loa LVT (1653)
        private static int titlePhase = 0; // 0=CheckTitleShop, 1=BuyLoa, 2=UseLoa, 3=BuyTitle
        private static int titleNeedLoa = 10;
        private static int titleLoaSeq = 1;
        private static int titleBuyAttempts = 0;
        private static int titleGemBeforeBuy = 0;
        private static int titlePhase0Checks = 0;
        private static long lastLoaUseAt = 0;
        private static string pendingClientInput = null;
        private static long pendingClientInputReadyAt = 0;
        private static long lastClientInputSentAt = 0;
        private static long noMobSince = 0;
        private static int lastTrackedMap = -1;
        private static long mapEnteredAt = 0;

        // ModZone: chờ 8s sau khi vào map, cooldown đổi khu 12s, hỏi danh sách khu 15s
        private static long lastZoneReqAt = 0;
        private static long lastZoneAskAt = 0;
        private static bool waitingZoneCallback = false;
        private static bool zoneExcludeCurrent = false;
        private static int targetZone = -1;
        private static bool manualZonePending = false;
        private static int manualZoneId = -1;
        private static bool hasSwitchedForNoExp = false;

        // ModBuy: timeout chuyến mua 30s + ghi nhớ Giá/Thời hạn + khóa GemGate chống spam khi hết ngọc!
        private static string activeBuyKind = "";
        private static long buyTripStartAt = 0;
        private static long lastBuyClickAt = 0;
        private static long lastMenuOpenAt = 0;
        private static long lastMenuSelectAt = 0;
        private static long lastNpcTeleAt = 0;
        private static long shopPanelOpenedAt = 0;
        private static int tripBuyClicks = 0;
        private static int tripLastAttemptPrice = 1;
        private static int tripWalletBeforeClick = -1;
        private static long charmVerifiedUntilMs = 0;
        private static readonly Dictionary<string, long> BuyCooldownUntil = new Dictionary<string, long>();

        // ModItemShop: bán/cất duyệt ngược cuối túi + giãn nhịp 650ms + cầu chì chống kẹt 24/7
        private static long lastBagOpAt = 0;
        private static long lastAskBeanAt = 0;
        private static long lastLowGemEventAt = 0;
        private static long homeEnteredAt = 0;
        private static long lastHomeHarvestAt = 0;
        private static long lastHomeExitReqAt = 0;
        private static long lastTicketUseAt = 0;
        private static long lastFlagOnAt = 0;
        private static long lastFlagOffTryAt = 0;
        private static long lastReturnDeadAt = 0;
        private static long deadSinceAt = 0;
        private static bool harvestBeanTrip = false;
        private static long lastHarvestBeanTripAt = 0;
        private static long storeTripStartAt = 0;
        private static long storeCooldownUntil = 0;
        private static long sellTripStartAt = 0;
        private static long sellCooldownUntil = 0;
        private static long xmapTripStartAt = 0;
        private static int xmapTargetMap = -1;
        private static int xmapFailCount = 0;

        private static readonly string[] ShopCaptions = { "Cửa hàng", "OK", "Shop", "Cửa", "Từ chối", "Cho kẹo" };

        public static void SetState(string state, string statusText)
        {
            fsmState = state;
            isStatus = statusText;
        }

        public static void ResetNoExpTimer()
        {
            long now = mSystem.currentTimeMillis();
            lastTimeHitTn = now;
            farmStartAt = now;
            noMobSince = 0;
            hasSwitchedForNoExp = false;
        }

        public static void RequestManualSwitchZone(int zoneId)
        {
            manualZonePending = true;
            manualZoneId = zoneId; // -1 = tìm khu vắng
            targetZone = -1;
            ResetNoExpTimer();
        }

        public static void ForceStoreNow()
        {
            isStoreMode = true;
            isSellMode = false;
            isBoxDoneStop = false;
            storeTripStartAt = 0;
            storeCooldownUntil = 0;
            SetState("STORE", "Về nhà cất đồ (lệnh nóng)");
        }

        public static void ForceSellNow()
        {
            isSellMode = true;
            sellTripStartAt = 0;
            sellCooldownUntil = 0;
            SetState("SELL", "Đi bán rác (lệnh nóng)");
        }

        /// <summary>
        /// Callback gắn ở Controller.cs (case 29) khi server trả về danh sách khu thật mới nhất!
        /// </summary>
        public static void OnZoneListReceived()
        {
            if (!waitingZoneCallback) return;
            waitingZoneCallback = false;

            long now = mSystem.currentTimeMillis();
            if (now - mapEnteredAt < 8000L || now - lastZoneReqAt < 10000L) return;

            int best = FindBestEmptyZone(zoneExcludeCurrent);
            if (best >= 0 && best != TileMap.zoneID)
            {
                targetZone = best;
                lastZoneReqAt = now;
                Service.gI().requestChangeZone(best, -1);
                ResetNoExpTimer();
                SetState("ZONE", "Đổi sang khu vắng K" + best);
            }
        }

        /// <summary>
        /// Gọi từ PickMobController khi hết quái sống trong map -> sau 15s tự tìm khu vắng đổi khu.
        /// </summary>
        public static void OnNoMobTick(bool hasMobAlive)
        {
            if (hasMobAlive)
            {
                noMobSince = 0;
                return;
            }
            if (IsInPrivateMap()) return;
            long now = mSystem.currentTimeMillis();
            if (noMobSince == 0) noMobSince = now;

            var prof = GameEvents.Profile;
            bool isFixed = Account.zoneMode == "fixed" || (Account.zoneMode == "profile" && prof.ZoneStrategy == "fixed");
            if (!isFixed && now - noMobSince >= 15000L && CanChangeZone(now))
            {
                noMobSince = now;
                AskZoneListAndSwitch(now, true, "Hết quái 15s -> đổi khu vắng");
            }
        }

        public static int ResolveTargetMapId()
        {
            if (Account.mapID >= 0) return Account.mapID;
            var p = GameEvents.Profile;
            var mc = global::Char.myCharz();
            int gender = mc != null ? mc.cgender : 0;
            if (gender == 1) return p.DefaultMapNM;
            if (gender == 2) return p.DefaultMapXD;
            return p.DefaultMapTD;
        }

        public static bool IsInPrivateMap()
        {
            return (TileMap.mapID == 3 || TileMap.mapID == 11 || TileMap.mapID == 17) &&
                   TileMap.vGo != null && TileMap.vGo.size() == 0;
        }

        public static void TickFSM()
        {
            var myChar = global::Char.myCharz();
            var prof = GameEvents.Profile;
            if (myChar == null || string.IsNullOrEmpty(myChar.cName)) return;

            long now = mSystem.currentTimeMillis();
            if (TileMap.mapID != lastTrackedMap)
            {
                lastTrackedMap = TileMap.mapID;
                mapEnteredAt = now;
                noMobSince = 0;
                hasSwitchedForNoExp = false;
                waitingZoneCallback = false;
                ClearRecentZones();
            }

            if (isPaused)
            {
                StopCombat();
                if (Pk9rXmap.IsXmapRunning) XmapController.FinishXmap();
                SetState("PAUSED", "Đã tạm dừng");
                return;
            }

            if (isBoxDoneStop)
            {
                if (prof.OnBoxFull != "stop_at_home" || !GameEvents.IsBoxFull())
                {
                    isBoxDoneStop = false;
                }
                else
                {
                    StopCombat();
                    SetState("DONE", "Full rương — đứng chờ ở nhà");
                    return;
                }
            }

            AutoDropConfiguredItems();

            if (!isSaoMayLuoiThe && myChar.cFlag == 8 && now - lastFlagOnAt >= 62000L && now - lastFlagOffTryAt >= 10000L)
            {
                lastFlagOffTryAt = now;
                Service.gI().getFlag(1, 0);
            }

            // P1 — Sinh tồn: Chết -> Hồi sinh về nhà (giãn nhịp 2s tránh spam gói -16 + cầu chì 25s chống kẹt xác chết)
            if (myChar.meDead || myChar.cHP <= 0)
            {
                StopCombat();
                if (Pk9rXmap.IsXmapRunning) XmapController.FinishXmap();
                if (deadSinceAt == 0) deadSinceAt = now;
                else if (now - deadSinceAt > 25000L)
                {
                    SocketClient.SendEvent("stuck", "Chết kẹt quá 25s không hồi sinh -> thoát tab mở lại");
                    Main.exit();
                    return;
                }
                SetState("DEAD", "Chết — đang về nhà");
                if (now - lastReturnDeadAt >= 2000L)
                {
                    lastReturnDeadAt = now;
                    Service.gI().returnTownFromDead();
                }
                return;
            }
            deadSinceAt = 0;

            // P1.5 — Hết sạch đậu thần trong túi & cạn KI/HP mà cây đậu ở nhà đang có đậu (và túi còn ô trống) -> về nhà thu đậu ngay!
            if (!harvestBeanTrip && now - lastHarvestBeanTripAt >= 120000L &&
                (myChar.cMP <= 15 || myChar.cHP <= myChar.cHPFull * 12 / 100) &&
                !GameEvents.HasAnyBeanInBag() && GameEvents.GetBagFree() > 0 &&
                GameScr.gI() != null && GameScr.gI().magicTree != null && GameScr.gI().magicTree.currPeas > 0)
            {
                harvestBeanTrip = true;
                lastHarvestBeanTripAt = now;
            }
            if (harvestBeanTrip)
            {
                bool homeTreeEmpty = TileMap.mapID == GameEvents.MyHome() &&
                    (GameScr.gI() == null || GameScr.gI().magicTree == null || GameScr.gI().magicTree.currPeas <= 0) &&
                    (GameScr.vItemMap == null || GameScr.vItemMap.size() == 0);
                if (homeTreeEmpty || GameEvents.HasAnyBeanInBag() || GameEvents.GetBagFree() <= 0 || now - lastHarvestBeanTripAt > 30000L)
                {
                    harvestBeanTrip = false;
                }
                else if (TileMap.mapID != GameEvents.MyHome())
                {
                    StopCombat();
                    if (IsInPrivateMap())
                    {
                        SetState("BUFF", "Rời map riêng về nhà thu đậu thần");
                        if (now - lastTicketUseAt > 3000L)
                        {
                            lastTicketUseAt = now;
                            GameEvents.UseItem(1825);
                        }
                        return;
                    }
                    SetState("BUFF", "Hết đậu & cạn KI — về nhà thu đậu thần");
                    GameEvents.GoHome();
                    return;
                }
            }

            // P2 — Cất đồ SKH / Đồ Sao đạt chuẩn về rương nhà (có cooldown chống lặp vô tận)
            if (prof.AutoStoreHouse && now >= storeCooldownUntil && GameEvents.CountItemsToStore() > 0)
            {
                if (!GameEvents.IsBoxFull())
                {
                    notifiedBoxFullContinue = false;
                    isStoreMode = true;
                }
                else if (prof.OnBoxFull == "mark_done_rotate" || prof.OnBoxFull == "stop_at_home")
                {
                    isStoreMode = true;
                }
                else if (!notifiedBoxFullContinue)
                {
                    // Kệ rương đầy — cứ đánh tiếp tận dụng hành trang ẩn của game!
                    notifiedBoxFullContinue = true;
                    SocketClient.SendEvent("info", "Rương nhà đã đầy (" + GameEvents.GetBoxUsed() + "/" + GameEvents.GetBoxMax() + ") — tiếp tục đánh (hành trang ẩn)");
                }
            }
            if (isStoreMode)
            {
                StopCombat();
                RunStoreAtHome(now);
                return;
            }
            storeTripStartAt = 0;

            // Nếu đang ở trong nhà -> thu đậu + ra khỏi nhà
            if (TileMap.mapID == GameEvents.MyHome())
            {
                StopCombat();
                ExitHomeSafe(now);
                return;
            }
            homeEnteredAt = 0;

            // P3 — Full hành trang (hoặc còn < 2 ô trống) -> bán đồ rác duyệt ngược ở Map 24 (có cooldown chống lặp vô tận)
            if (prof.AutoSellTrash && now >= sellCooldownUntil && GameEvents.GetBagFree() <= 1 && GameEvents.CountItemsToSell() > 0)
            {
                isSellMode = true;
            }
            if (isSellMode)
            {
                StopCombat();
                RunSellTrash(now);
                return;
            }
            sellTripStartAt = 0;

            // P4 — Chuyến mua hàng chống kẹt 30s (TDLT / Cỏ 4 lá / Vé riêng 1823 / Thỏi vàng 457 / Bùa Hạt Mít)
            EvaluateAutoBuyTriggers(now);
            if (RunActiveBuyTrip(now))
            {
                StopCombat();
                return;
            }

            // P5 — Chế độ Map Riêng (Vé 1825, chỉ dùng khi còn Mầm SKH)
            if (prof.IsPrivateTicketMode)
            {
                if (IsInPrivateMap())
                {
                    isUsingPrivateTicket = true;
                    if (prof.IsPetMode && !isPetProtect)
                    {
                        isPetProtect = true;
                        Service.gI().petStatus(1);
                    }
                    StartCombat("Farm SKH (Map riêng)");
                    CheckNoExpWatchdog(allowZoneSwitch: false);
                    return;
                }
                if (GameEvents.IsConMam() && GameEvents.HasPrivateTicketInBag())
                {
                    // Vé riêng tư [1825] dùng được ở MỌI NƠI (sau khi kiểm tra/mua ở Santa, bán rác Map 24, ra khỏi nhà...) -> bấm vào thẳng luôn, KHÔNG chạy Xmap vòng vèo!
                    StopCombat();
                    if (Pk9rXmap.IsXmapRunning) XmapController.FinishXmap();
                    CloseNpcUi();
                    if (now - lastTicketUseAt > 5000L)
                    {
                        lastTicketUseAt = now;
                        isUsingPrivateTicket = true;
                        SetState("TRAVEL", "Dùng Vé riêng tư [1825] vào map riêng ngay");
                        GameEvents.UseItem(1825);
                    }
                    return;
                }
                isUsingPrivateTicket = false;
            }

            // P6 — Map thường: Xmap tới map đích (có cầu chì chống kẹt 60s -> reset, quá 2 lần thoát tab mở lại)
            int dstMap = ResolveTargetMapId();
            if (TileMap.mapID != dstMap)
            {
                targetZone = -1;
                isPetProtect = false;
                StopCombat();
                if (xmapTargetMap != dstMap || xmapTripStartAt == 0)
                {
                    xmapTargetMap = dstMap;
                    xmapTripStartAt = now;
                }
                else if (now - xmapTripStartAt > 60000L)
                {
                    xmapFailCount++;
                    XmapController.FinishXmap();
                    xmapTripStartAt = now;
                    if (xmapFailCount >= 2)
                    {
                        SocketClient.SendEvent("stuck", "Kẹt Xmap tới Map " + dstMap + " quá 2 lần (120s) -> thoát tab mở lại");
                        Main.exit();
                        return;
                    }
                    SocketClient.SendEvent("stuck", "Kẹt Xmap tới Map " + dstMap + " > 60s -> tự tính lại đường");
                }
                SetState("TRAVEL", "Đang Xmap tới Map " + dstMap);
                XmapController.StartRunToMapId(dstMap);
                return;
            }
            xmapTripStartAt = 0;
            xmapFailCount = 0;
            xmapTargetMap = -1;

            // Bật đệ bảo vệ nếu đang ở mode Up Đệ (không return chặn FSM vì đệ đã ở trạng thái Bảo vệ sẽ không chat lại!)
            if (prof.IsPetMode && !isPetProtect)
            {
                isPetProtect = true;
                Service.gI().petStatus(1);
            }

            // P7 — Chọn khu thông minh chuẩn ModZone
            if (HandleZoneSelection(now))
            {
                return;
            }

            // P8 — Farm SKH + Watchdog chống kẹt 2 tầng (nếu hết TDLT mà không đủ ngọc mua -> tự đánh thường 100%, không đứng chờ!)
            string farmNote = (prof.IsTDLTMode && !GameEvents.IsTDLTActive())
                ? ("Đang farm K" + TileMap.zoneID + " (Đánh thường)")
                : ("Đang farm K" + TileMap.zoneID);
            StartCombat(farmNote);
            CheckNoExpWatchdog(allowZoneSwitch: true);
        }

        // --- ModZone: chọn khu an toàn (chờ 8s vào map, cooldown 12s/15s, callback thật) ---

    }
}
