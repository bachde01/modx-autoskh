using System;
using System.Collections.Generic;
using System.Linq;
using AssemblyCSharp.Mod.Xmap;
using Assets.src.g;
using static AssemblyCSharp.Mod.LoadData;

namespace AssemblyCSharp.Mod
{
    // Sub-FSM tự nhận & gia hạn danh hiệu Tay nhanh hơn não [1673] qua 10 Loa LVT.
    public static partial class AutoGame
    {
        public static bool IsWaitingTitleBuyResult()
        {
            return isGetTitle && titlePhase == 3 && titleBuyAttempts > 0;
        }

        private static void CloseNpcUi()
        {
            try
            {
                if (global::Char.myCharz() != null) global::Char.myCharz().arrItemShop = null;
                if (GameCanvas.panel != null && GameCanvas.panel.isShow)
                {
                    GameCanvas.panel.ForceHide();
                }
            }
            catch { }
            try { if (GameCanvas.menu != null && GameCanvas.menu.showMenu) GameCanvas.menu.doCloseMenu(); } catch { }
            try
            {
                if (ClientInput.instance != null && GameCanvas.currentScreen == ClientInput.instance && GameScr.instance != null)
                {
                    GameScr.gI().switchToMe();
                    ClientInput.instance.clearScreen();
                }
            }
            catch { }
            try
            {
                ChatPopup.currChatPopup = null;
                ChatPopup.serverChatPopUp = null;
                global::Char.chatPopup = null;
                global::Char.isLockKey = false;
                if (GameScr.info1 != null) GameScr.info1.isUpdate = true;
            }
            catch { }
        }

        public static void OnTitleAlreadyActiveFromServer()
        {
            long now = mSystem.currentTimeMillis();
            GameEvents.ConfirmFastHandTitleActive(now, true);
            if (isGetTitle)
            {
                SocketClient.SendEvent("title_acquired", "Xác nhận đang đeo sẵn danh hiệu Tay nhanh hơn não (+20% May mắn)");
                AbortBuyTripCooldown("title", now, 1800000L, "Đã có danh hiệu Tay nhanh -> đi farm");
            }
        }

        public static void OnTitleActivatedFromServer()
        {
            long now = mSystem.currentTimeMillis();
            GameEvents.ConfirmFastHandTitleActive(now, true);
            if (isGetTitle)
            {
                SocketClient.SendEvent("title_acquired", "Đã nhận & kích hoạt danh hiệu Tay nhanh hơn não (+20% May mắn, HSD 7 ngày)");
                AbortBuyTripCooldown("title", now, 1800000L, "Đã kích hoạt danh hiệu -> đi farm");
            }
        }

        public static bool TryConsumePendingClientInput(long now, out string text)
        {
            text = null;
            if (pendingClientInput == null || now < pendingClientInputReadyAt || now - lastClientInputSentAt < 650L)
            {
                return false;
            }
            text = pendingClientInput;
            pendingClientInput = null;
            lastClientInputSentAt = now;
            return true;
        }

        // Watchdog & Cooldowns chuẩn ModZone / ModBuy / ModItemShop + bộ đếm X-Quang Headless
        public static long lastTimeHitTn = 0;
        private static readonly long[] _expHitRing = new long[128];
        private static int _expHitHead = 0;
        private static int _expHitTotal = 0;
        private static long farmStartAt = 0;

        public static void RecordExpHit()
        {
            long now = mSystem.currentTimeMillis();
            lastTimeHitTn = now;
            _expHitRing[_expHitHead] = now;
            _expHitHead = (_expHitHead + 1) % _expHitRing.Length;
            _expHitTotal++;
        }

        public static int GetExpHitsLastMinute(long now)
        {
            long cutoff = now - 60000L;
            int cnt = 0;
            for (int i = 0; i < _expHitRing.Length; i++)
            {
                if (_expHitRing[i] >= cutoff) cnt++;
            }
            return cnt;
        }

        public static int GetTotalExpHits() => _expHitTotal;

        public static int GetLastExpIdleSec(long now)
        {
            if (lastTimeHitTn <= 0) return -1;
            long diff = (now - lastTimeHitTn) / 1000L;
            return diff < 0 ? 0 : (int)diff;
        }


        /// <summary>
        /// Auto nhận & gia hạn danh hiệu "Tay nhanh hơn não" [1673] (+20% May mắn, HSD 7 ngày):
        /// Phase 0: Mở Santa -> Danh hiệu -> kiểm tra Sở hữu hoặc % Hoàn thành (option 220).
        /// Phase 1: Mở Santa -> Cửa hàng -> mua đủ số Loa to liên vũ trụ [1653] còn thiếu (15 ngọc/cái).
        /// Phase 2: Dùng từng loa tại hành trang & chat "hihi1" .. "hihi10" qua ClientInput.
        /// Phase 3: Mở Santa -> Danh hiệu -> mua [1673] (2 ngọc) -> tự đeo & ghi mốc hết hạn 7 ngày!
        /// </summary>
        private static void RunGetFastHandTitle(long now)
        {
            if (!GameEvents.Profile.AutoGetTitle)
            {
                AbortBuyTrip("title", now, "Đã tắt auto nhận danh hiệu");
                return;
            }
            if (GameEvents.IsFastHandTitleActive(now))
            {
                GameEvents.ConfirmFastHandTitleActive(now, true);
                SocketClient.SendEvent("title_acquired", "Đã xác nhận đeo danh hiệu Tay nhanh hơn não (+20% May mắn)");
                AbortBuyTripCooldown("title", now, 1800000L, "Đã có danh hiệu Tay nhanh -> đi farm");
                return;
            }
            if (GameEvents.HasItemInBag(GameEvents.ID_ITEM_TITLE_FAST_HAND))
            {
                CloseNpcUi();
                if (now - lastBuyClickAt > 900L)
                {
                    lastBuyClickAt = now;
                    SetState("BUFF", "Đeo danh hiệu [1673]");
                    GameEvents.UseItem(GameEvents.ID_ITEM_TITLE_FAST_HAND);
                    GameEvents.ConfirmFastHandTitleActive(now, true);
                }
                return;
            }

            if (!GoToMap5ShopNpc(now, "Qua Đảo Kame kiểm tra danh hiệu", out int npcId)) return;

            // Phase 0: Kiểm tra Santa -> Danh hiệu xem đã sở hữu hay hoàn thành bao nhiêu % rồi
            if (titlePhase == 0)
            {
                if (titlePhase0Checks >= 3)
                {
                    AbortBuyTripCooldown("title", now, 900000L, "Kiểm tra danh hiệu xong -> đi farm");
                    return;
                }
                if (GameCanvas.panel.isShow && global::Char.myCharz().arrItemShop != null)
                {
                    GameEvents.LearnPricesFromOpenShop();
                    GameEvents.InspectOwnedTitleInShop(GameEvents.ID_ITEM_TITLE_FAST_HAND, now);
                    bool inOwned;
                    int pct = GameEvents.FindTitleShopProgress(GameEvents.ID_ITEM_TITLE_FAST_HAND, out inOwned);
                    if (pct < 0)
                    {
                        // Chưa phải shop danh hiệu -> đóng mở lại đúng menu Danh hiệu (tối đa 3 lần)
                        titlePhase0Checks++;
                        CloseNpcUi();
                        return;
                    }
                    int titleCost = GameEvents.GetItemShopGemPrice(GameEvents.ID_ITEM_TITLE_FAST_HAND, 2);
                    if (inOwned || pct >= 100)
                    {
                        GameEvents.SetRememberedKindPrice("title", titleCost);
                        titlePhase = 3;
                        titleBuyAttempts = 0;
                        return;
                    }
                    int done = pct / 10;
                    titleNeedLoa = System.Math.Max(1, 10 - done);
                    titleLoaSeq = done + 1;
                    int haveLoa = GameEvents.GetItemQty(GameEvents.ID_ITEM_LOA_LVT);
                    int needBuy = System.Math.Max(0, titleNeedLoa - haveLoa);
                    CloseNpcUi();

                    if (needBuy <= 0)
                    {
                        GameEvents.SetRememberedKindPrice("title", titleCost);
                        titlePhase = 2;
                        SetState("BUFF", "Đủ " + haveLoa + " Loa -> chat lấy DH");
                    }
                    else
                    {
                        int loaUnit = GameEvents.GetItemShopGemPrice(GameEvents.ID_ITEM_LOA_LVT, 15);
                        int cost = needBuy * loaUnit + titleCost;
                        GameEvents.SetRememberedKindPrice("title", cost);
                        if (!GameEvents.HasEnoughGemForKind("title", cost))
                        {
                            GameEvents.LockKindInsufficientGem("title", cost, false, false);
                            NotifyLowGemOnce("Cần " + cost + " ngọc (mua " + needBuy + " Loa LVT + " + titleCost + " ngọc DH, hiện có " + GameEvents.GetWalletSummaryText() + ") -> tự nhớ giá & về bãi up");
                            AbortBuyTripCooldown("title", now, 600000L, "Thiếu " + cost + " ngọc lấy DH -> về bãi up");
                            return;
                        }
                        titlePhase = 1;
                        tripBuyClicks = 0;
                        SetState("BUFF", "Mua " + needBuy + " Loa LVT [1653]");
                    }
                    return;
                }
                SetState("BUFF", "Kiểm tra danh hiệu Santa");
                OpenNpcMenuAndSelect(npcId, new[] { "Danh hiệu", "Danh hieu" });
                return;
            }

            // Phase 1: Santa -> Cửa hàng -> mua đủ Loa to liên vũ trụ [1653]
            if (titlePhase == 1)
            {
                int haveLoa = GameEvents.GetItemQty(GameEvents.ID_ITEM_LOA_LVT);
                if (haveLoa >= titleNeedLoa)
                {
                    CloseNpcUi();
                    titlePhase = 2;
                    SetState("BUFF", "Đủ " + haveLoa + " Loa -> bắt đầu chat");
                    return;
                }
                if (GameCanvas.panel.isShow)
                {
                    if (shopPanelOpenedAt == 0) shopPanelOpenedAt = now;
                    if (global::Char.myCharz().arrItemShop == null || !GameEvents.ShopHasItem(GameEvents.ID_ITEM_LOA_LVT))
                    {
                        if (now - shopPanelOpenedAt > 2500L)
                        {
                            shopPanelOpenedAt = 0;
                            CloseNpcUi();
                        }
                        return;
                    }
                    GameEvents.LearnPricesFromOpenShop();
                    int loaUnit = GameEvents.GetItemShopGemPrice(GameEvents.ID_ITEM_LOA_LVT, 15);
                    int remNeed = System.Math.Max(1, titleNeedLoa - haveLoa);
                    int remTotalCost = remNeed * loaUnit + GameEvents.GetItemShopGemPrice(GameEvents.ID_ITEM_TITLE_FAST_HAND, 2);
                    GameEvents.SetRememberedKindPrice("title", remTotalCost);

                    if (!GameEvents.HasEnoughGemForKind("title", loaUnit))
                    {
                        GameEvents.LockKindInsufficientGem("title", remTotalCost, false, false);
                        NotifyLowGemOnce("Không đủ " + loaUnit + " ngọc mua tiếp Loa LVT (" + GameEvents.GetWalletSummaryText() + ") -> về bãi up");
                        AbortBuyTripCooldown("title", now, 600000L, "Thiếu ngọc mua Loa -> về bãi up");
                        return;
                    }
                    if (IsStuckClickingWithoutEffect("title", now, loaUnit)) return;
                    if (now - lastBuyClickAt > 1050L)
                    {
                        lastBuyClickAt = now;
                        RecordBuyClick(loaUnit);
                        pendingClientInput = "1";
                        pendingClientInputReadyAt = now + 350L;
                        SetState("BUFF", "Mua Loa [1653] (" + haveLoa + "/" + titleNeedLoa + ")");
                        GameEvents.SendShopBuyPacket(GameEvents.ID_ITEM_LOA_LVT, 1);
                    }
                    return;
                }
                SetState("BUFF", "Mở Cửa hàng Santa mua Loa");
                OpenNpcMenuAndSelect(npcId, new[] { "Cửa hàng" });
                return;
            }

            // Phase 2: Dùng từng Loa to liên vũ trụ [1653] trong hành trang & chat "hihi1" .. "hihi10"
            if (titlePhase == 2)
            {
                if (GameCanvas.panel.isShow || GameCanvas.menu.showMenu)
                {
                    CloseNpcUi();
                    return;
                }
                int remLoa = GameEvents.GetItemQty(GameEvents.ID_ITEM_LOA_LVT);
                if (remLoa <= 0)
                {
                    // Tự kiểm tra lại Santa -> Danh hiệu để xác minh đã mở khóa 100% trước khi mua
                    titlePhase = 0;
                    titlePhase0Checks++;
                    SetState("BUFF", "Xong Loa -> kiểm tra lại DH");
                    return;
                }
                if (now - lastLoaUseAt < 1700L) return;
                lastLoaUseAt = now;
                string chatMsg = "hihi" + titleLoaSeq;
                titleLoaSeq++;
                pendingClientInput = chatMsg;
                pendingClientInputReadyAt = now + 350L;
                SetState("BUFF", "Dùng Loa (" + chatMsg + ", còn " + remLoa + ")");
                GameEvents.UseItem(GameEvents.ID_ITEM_LOA_LVT);
                return;
            }

            // Phase 3: Santa -> Danh hiệu -> Sở hữu -> kích hoạt/mua [1673] (2 ngọc) & TỰ XÁC MINH!
            if (titlePhase == 3)
            {
                if (GameCanvas.panel.isShow && global::Char.myCharz().arrItemShop != null)
                {
                    var c = global::Char.myCharz();
                    GameEvents.LearnPricesFromOpenShop();
                    GameEvents.InspectOwnedTitleInShop(GameEvents.ID_ITEM_TITLE_FAST_HAND, now);
                    int titleCost = GameEvents.GetItemShopGemPrice(GameEvents.ID_ITEM_TITLE_FAST_HAND, 2);
                    GameEvents.SetRememberedKindPrice("title", titleCost);
                    if (c.arrItemShop.Length > 1 && GameCanvas.panel.currentTabIndex != 1)
                    {
                        GameCanvas.panel.currentTabIndex = 1;
                    }

                    // Tự kiểm tra kết quả sau khi đã bấm mua/kích hoạt
                    if (titleBuyAttempts > 0)
                    {
                        int curGem = c.luong + c.luongKhoa;
                        if (curGem < titleGemBeforeBuy || GameEvents.IsFastHandTitleActive(now))
                        {
                            OnTitleActivatedFromServer();
                            return;
                        }
                        if (now - lastBuyClickAt < 3000L)
                        {
                            SetState("BUFF", "Đang xác minh danh hiệu...");
                            return;
                        }
                        if (titleBuyAttempts >= 2)
                        {
                            AbortBuyTripCooldown("title", now, 900000L, "Hoàn tất kiểm tra DH -> đi farm");
                            return;
                        }
                    }

                    if (!GameEvents.HasEnoughGemForKind("title", titleCost))
                    {
                        GameEvents.LockKindInsufficientGem("title", titleCost, false, false);
                        NotifyLowGemOnce("Không đủ " + titleCost + " ngọc mua danh hiệu Tay nhanh hơn não");
                        AbortBuyTripCooldown("title", now, 600000L, "Thiếu " + titleCost + " ngọc DH -> về bãi up");
                        return;
                    }

                    titleGemBeforeBuy = c.luong + c.luongKhoa;
                    titleBuyAttempts++;
                    lastBuyClickAt = now;
                    RecordBuyClick(titleCost);
                    pendingClientInput = "1";
                    pendingClientInputReadyAt = now + 350L;
                    SetState("BUFF", "Kích hoạt danh hiệu [1673]");
                    GameEvents.SendShopBuyPacket(GameEvents.ID_ITEM_TITLE_FAST_HAND, 1);
                    return;
                }
                SetState("BUFF", "Mở mục Danh hiệu Santa");
                OpenNpcMenuAndSelect(npcId, new[] { "Danh hiệu", "Danh hieu" });
            }
        }

    }
}
