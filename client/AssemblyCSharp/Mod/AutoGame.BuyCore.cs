using System;
using System.Collections.Generic;
using System.Linq;
using AssemblyCSharp.Mod.Xmap;
using Assets.src.g;
using static AssemblyCSharp.Mod.LoadData;

namespace AssemblyCSharp.Mod
{
    // Điều phối chuyến mua tự động, bắt thông báo thiếu ngọc/vàng từ server và đánh giá điều kiện mua.
    public static partial class AutoGame
    {
        // --- ModBuy: Bộ mua hàng chống kẹt 30s + cooldown 60s + tìm NPC theo tên + check shopHasItem ---

        private static bool IsBuyOnCooldown(string kind, long now)
        {
            long until;
            return BuyCooldownUntil.TryGetValue(kind, out until) && now < until;
        }

        private static void AbortBuyTrip(string kind, long now, string reason)
        {
            AbortBuyTripCooldown(kind, now, 60000L, reason);
        }

        public static void OnProfileApplied(FarmProfile prof)
        {
            charmVerifiedUntilMs = 0;
            if (prof == null || !prof.AutoBuyCharm || prof.CharmIDs == null || prof.CharmIDs.Count == 0)
            {
                isBuyCharm = false;
            }
        }

        /// <summary>
        /// Bắt tức thì (0.1s) thông báo thiếu ngọc / thiếu vàng từ Server khi đang mở Shop ->
        /// tự học loại ví (Ngọc Xanh riêng hay Xanh+Hồng), khóa GemGate tới khi ngọc tăng đủ, đóng Shop về bãi up thường ngay!
        /// </summary>
        public static bool OnServerShopMessage(string raw)
        {
            if (string.IsNullOrEmpty(raw) || string.IsNullOrEmpty(activeBuyKind)) return false;
            string low = raw.ToLower();
            long now = mSystem.currentTimeMillis();

            if (activeBuyKind == "goldbar" &&
                (low.Contains("không đủ vàng") || low.Contains("khong du vang") || low.Contains("thiếu vàng") || low.Contains("thieu vang")))
            {
                GameCanvas.endDlg();
                AbortBuyTripCooldown("goldbar", now, 300000L, "Thiếu vàng đổi Thỏi -> về bãi up tiếp");
                return true;
            }

            if (low.Contains("ít nhất 1 ô trống") || low.Contains("trang đã đầy") ||
                low.Contains("hành trang đã đầy") || low.Contains("hanh trang da day") ||
                low.Contains("không đủ chỗ") || low.Contains("khong du cho"))
            {
                GameCanvas.endDlg();
                AbortBuyTripCooldown(activeBuyKind, now, 120000L, "Đầy túi khi mua " + activeBuyKind + " -> về xử lý túi");
                return true;
            }

            bool isGemShortage =
                low.Contains("không đủ ngọc") || low.Contains("khong du ngoc") ||
                low.Contains("thiếu ngọc") || low.Contains("thieu ngoc") ||
                low.Contains("còn thiếu") || low.Contains("con thieu") ||
                low.Contains("không đủ hồng ngọc") || low.Contains("khong du hong ngoc") ||
                low.Contains("không đủ ruby") || low.Contains("khong du ruby") ||
                low.Contains("không đủ vật phẩm") || low.Contains("khong du vat pham");
            if (!isGemShortage) return false;

            string kind = activeBuyKind;
            int price = System.Math.Max(1, tripLastAttemptPrice);
            bool isPinkOnly = low.Contains("hồng ngọc") || low.Contains("hong ngoc") || low.Contains("ruby");
            bool isGreenOnly = low.Contains("ngọc xanh") || low.Contains("ngoc xanh");

            var c = global::Char.myCharz();
            int keep = System.Math.Max(0, GameEvents.Profile.MinGemKeep);
            if (!isPinkOnly && !isGreenOnly && c != null)
            {
                // Nếu tổng Xanh + Hồng đủ tiền nhưng Ngọc Xanh riêng lại thiếu -> món này CHỈ nhận Ngọc Xanh!
                if ((c.luong + c.luongKhoa - keep) >= price && (c.luong - keep) < price)
                {
                    isGreenOnly = true;
                }
            }

            GameEvents.LockKindInsufficientGem(kind, price, isGreenOnly, isPinkOnly);
            GameCanvas.endDlg();
            NotifyLowGemOnce("Thiếu ngọc mua " + kind + " (cần " + price + ", hiện có " + GameEvents.GetWalletSummaryText() + ") -> tự nhớ giá & về bãi up thường");
            AbortBuyTripCooldown(kind, now, 60000L, "Thiếu ngọc mua " + kind + " -> về bãi up thường");
            return true;
        }

        private static bool IsStuckClickingWithoutEffect(string kind, long now, int expectedPrice)
        {
            if (tripBuyClicks < 3) return false;
            var c = global::Char.myCharz();
            int curTotal = c != null ? (c.luong + c.luongKhoa) : 0;
            if (tripWalletBeforeClick >= 0 && curTotal < tripWalletBeforeClick)
            {
                // Có trừ ngọc thật -> reset bộ đếm click để mua tiếp (vd mua Loa nhiều cái)
                tripBuyClicks = 0;
                tripWalletBeforeClick = curTotal;
                return false;
            }
            // Bấm 3 phát liên tiếp mà ngọc không nhúc nhích -> khóa GemGate dừng ngay, tuyệt đối không đứng spam 30s!
            bool greenSuspect = false;
            int keep = System.Math.Max(0, GameEvents.Profile.MinGemKeep);
            if (c != null && (c.luong + c.luongKhoa - keep) >= expectedPrice && (c.luong - keep) < expectedPrice)
            {
                greenSuspect = true;
            }
            GameEvents.LockKindInsufficientGem(kind, expectedPrice, greenSuspect, false);
            NotifyLowGemOnce("Không mua được " + kind + " sau 3 lần thử (" + GameEvents.GetWalletSummaryText() + ") -> tạm khóa chờ thêm ngọc & về bãi up");
            AbortBuyTripCooldown(kind, now, 120000L, "Dừng mua " + kind + " -> về bãi up thường");
            return true;
        }

        private static void RecordBuyClick(int unitOrTotalPrice)
        {
            var c = global::Char.myCharz();
            int curTotal = c != null ? (c.luong + c.luongKhoa) : 0;
            if (tripBuyClicks == 0 || (tripWalletBeforeClick >= 0 && curTotal < tripWalletBeforeClick))
            {
                tripWalletBeforeClick = curTotal;
                tripBuyClicks = 1;
            }
            else
            {
                tripBuyClicks++;
            }
            tripLastAttemptPrice = System.Math.Max(1, unitOrTotalPrice);
        }

        private static void AbortBuyTripCooldown(string kind, long now, long cooldownMs, string reason)
        {
            BuyCooldownUntil[kind] = now + cooldownMs;
            activeBuyKind = "";
            buyTripStartAt = 0;
            buyNpcArrivedAt = 0;
            shopPanelOpenedAt = 0;
            tripBuyClicks = 0;
            tripWalletBeforeClick = -1;
            isBuyTDLT = false;
            isBuyLucky = false;
            isBuyTicket = false;
            isBuyGoldBar = false;
            isBuyCharm = false;
            isGetTitle = false;
            titlePhase = 0;
            titleBuyAttempts = 0;
            titlePhase0Checks = 0;
            pendingClientInput = null;
            CloseNpcUi();
            SetState("TRAVEL", reason);
        }

        private static void EvaluateAutoBuyTriggers(long now)
        {
            var prof = GameEvents.Profile;
            int spendable, needGem;

            // 0. Nếu đã có Danh hiệu Tay nhanh hơn não (1673) trong hành trang mà chưa đeo -> tự đeo luôn (giãn nhịp 2.5s chống spam)!
            if (prof.AutoGetTitle && !GameEvents.IsFastHandTitleActive(now) &&
                GameEvents.HasItemInBag(GameEvents.ID_ITEM_TITLE_FAST_HAND) &&
                !GameEvents.HasItemInBody(GameEvents.ID_ITEM_TITLE_FAST_HAND) &&
                now - lastBuyClickAt > 2500L)
            {
                lastBuyClickAt = now;
                GameEvents.UseItem(GameEvents.ID_ITEM_TITLE_FAST_HAND);
                GameEvents.RecordFastHandTitleAcquired(now);
            }

            // 1. Tự đổi Thỏi vàng (457) chống tràn 2 tỷ vàng (chỉ đi đổi khi túi còn ít nhất 1 ô trống hoặc đã có sẵn cọc 457)
            if (prof.AutoBuyGoldBar && !IsBuyOnCooldown("goldbar", now) && global::Char.myCharz().xu >= 1500000000L &&
                (GameEvents.GetBagFree() >= 1 || GameEvents.HasItemInBag(457)))
            {
                isBuyGoldBar = true;
            }

            // 2. Tự mua Vé riêng tư [1825]: đối chiếu giá đã nhớ + ví Ngọc Xanh/Hồng; thiếu ngọc -> ở ngoài đánh thường 100%!
            if (prof.IsPrivateTicketMode && prof.AutoBuyPrivateTicket && GameEvents.IsConMam() &&
                !IsInPrivateMap() && !GameEvents.HasPrivateTicketInBag() && !IsBuyOnCooldown("ticket", now))
            {
                // Lần đầu chưa biết giá vé cần tối thiểu 15 ngọc mới qua Santa ngó 1 lần; sau đó nhớ cứng giá thật (vd 1999 ngọc)
                int fallbackTicket = GameEvents.HasLearnedKindPrice("ticket") ? 1999 : 15;
                if (GameEvents.CanAffordKind("ticket", fallbackTicket, out spendable, out needGem))
                {
                    isBuyTicket = true;
                }
                else
                {
                    NotifyLowGemOnce("Chưa đủ ngọc mua Vé riêng tư (cần " + needGem + ", khả dụng " + spendable + ") -> tiếp tục up thường");
                }
            }

            // 3. Tự mua TDLT: nếu hết TDLT mà không đủ ngọc -> KHÔNG chờ, để FSM rơi thẳng xuống đánh quái thường!
            if (prof.IsTDLTMode && prof.AutoBuyTDLT && !GameEvents.IsTDLTActive() &&
                GameEvents.GetTimeTDLT() <= 0 && !IsBuyOnCooldown("tdlt", now))
            {
                int price = GameEvents.GetTDLTGemPrice(prof.TDLTItemID);
                if (GameEvents.CanAffordKind("tdlt", price, out spendable, out needGem))
                {
                    isBuyTDLT = true;
                }
                else
                {
                    NotifyLowGemOnce("Chưa đủ ngọc mua TDLT (cần " + needGem + ", khả dụng " + spendable + ") -> tự đánh thường không chờ TDLT");
                }
            }

            // 4. Tự mua Cỏ 4 lá (1635)
            if (prof.AutoBuyLuckyGrass && !ItemTime.isExistItem(GameEvents.ID_ICON_ITEM_COBONLA) &&
                GameEvents.GetItemQty(1635) <= 0 && !IsBuyOnCooldown("lucky", now))
            {
                int cloverPrice = GameEvents.GetItemShopGemPrice(1635, 10);
                if (GameEvents.CanAffordKind("lucky", cloverPrice, out spendable, out needGem))
                {
                    isBuyLucky = true;
                }
                else
                {
                    NotifyLowGemOnce("Chưa đủ ngọc mua Cỏ 4 lá (cần " + needGem + ", khả dụng " + spendable + ") -> tiếp tục up thường");
                }
            }

            // 5. Tự nhận & gia hạn Danh hiệu "Tay nhanh hơn não" (1673 — nhớ chuẩn số Loa còn thiếu * 15 + 2 ngọc)
            if (prof.AutoGetTitle && !GameEvents.IsFastHandTitleActive(now) &&
                !GameEvents.HasItemInBag(GameEvents.ID_ITEM_TITLE_FAST_HAND) && !IsBuyOnCooldown("title", now))
            {
                if (GameEvents.CanAffordKind("title", 2, out spendable, out needGem))
                {
                    isGetTitle = true;
                }
                else
                {
                    NotifyLowGemOnce("Chưa đủ ngọc lấy danh hiệu Tay nhanh (cần " + needGem + ", khả dụng " + spendable + ") -> tiếp tục up thường");
                }
            }

            // 6. Tự mua & gia hạn Bùa Hạt Mít (nhớ thời hạn còn lại + kiểm tra ngọc trước khi đi)
            if (prof.AutoBuyCharm && prof.CharmIDs != null && prof.CharmIDs.Count > 0 &&
                now >= charmVerifiedUntilMs && !IsBuyOnCooldown("charm", now))
            {
                int defCharmGem = prof.CharmDuration == "1m" ? 20 : (prof.CharmDuration == "8h" ? 8 : 2);
                if (GameEvents.CanAffordKind("charm", defCharmGem, out spendable, out needGem))
                {
                    isBuyCharm = true;
                }
                else
                {
                    NotifyLowGemOnce("Chưa đủ ngọc mua Bùa Hạt Mít (cần " + needGem + ", khả dụng " + spendable + ") -> tiếp tục up thường");
                }
            }
        }

        private static bool RunActiveBuyTrip(long now)
        {
            string kind = "";
            if (isBuyGoldBar) kind = "goldbar";
            else if (isBuyTDLT) kind = "tdlt";
            else if (isBuyLucky) kind = "lucky";
            else if (isBuyTicket) kind = "ticket";
            else if (isGetTitle) kind = "title";
            else if (isBuyCharm) kind = "charm";

            if (string.IsNullOrEmpty(kind))
            {
                activeBuyKind = "";
                buyTripStartAt = 0;
                buyNpcArrivedAt = 0;
                return false;
            }

            if (activeBuyKind != kind)
            {
                activeBuyKind = kind;
                buyTripStartAt = now;
                buyNpcArrivedAt = 0;
                shopPanelOpenedAt = 0;
                tripBuyClicks = 0;
                tripWalletBeforeClick = -1;
                if (global::Char.myCharz() != null) global::Char.myCharz().arrItemShop = null;
                CloseNpcUi();
                if (kind == "title")
                {
                    titlePhase = 0;
                    titleNeedLoa = 10;
                    titleLoaSeq = 1;
                    titleBuyAttempts = 0;
                    titlePhase0Checks = 0;
                }
            }

            // Watchdog chống kẹt NPC: tách thời gian chạy Xmap xuyên hành tinh (65s) và thời gian đứng thao tác tại NPC (25s)
            long maxTripMs = (kind == "title") ? 150000L : 65000L;
            long maxAtNpcMs = (kind == "title") ? 110000L : 25000L;
            if (now - buyTripStartAt > maxTripMs || (buyNpcArrivedAt > 0 && now - buyNpcArrivedAt > maxAtNpcMs))
            {
                AbortBuyTripCooldown(kind, now, (kind == "title") ? 600000L : 60000L, "Chuyến " + kind + " quá thời gian -> hủy quay lại farm");
                return false;
            }

            if (kind == "goldbar") RunBuyGoldBar(now);
            else if (kind == "tdlt") RunBuyTDLT(now);
            else if (kind == "lucky") RunBuyLuckyGrass(now);
            else if (kind == "ticket") RunBuyPrivateTicket(now);
            else if (kind == "title") RunGetFastHandTitle(now);
            else if (kind == "charm") RunBuyCharm(now);
            return true;
        }

        public static void FixPetLazy()
        {
            if (!isSaoMayLuoiThe) return;
            var myChar = global::Char.myCharz();
            if (myChar == null || myChar.nClass == null || myChar.nClass.skillTemplates == null || myChar.nClass.skillTemplates.Length == 0)
            {
                isSaoMayLuoiThe = false;
                return;
            }
            Skill skill1 = myChar.getSkill(myChar.nClass.skillTemplates[0]);
            isSaoMayLuoiThe = false;
            if (skill1 != null && skill1.template != null) Service.gI().selectSkill(skill1.template.id);
            Mob nearMob = PickMobController.GetMobTanSat();
            if (nearMob != null && Res.abs(myChar.cx - nearMob.x) <= 120 && Res.abs(myChar.cy - nearMob.y) <= 120)
            {
                MyVector vMobs = new MyVector();
                vMobs.addElement(nearMob);
                Service.gI().sendPlayerAttack(vMobs, new MyVector(), 1);
                return;
            }
            if (myChar.cFlag != 8)
            {
                lastFlagOnAt = mSystem.currentTimeMillis();
                Service.gI().getFlag(1, 8);
            }
            MyVector vMe = new MyVector();
            vMe.addElement(myChar);
            Service.gI().sendPlayerAttack(new MyVector(), vMe, 2);
        }

        public static void AutoAskClanBean()
        {
            if (!GameEvents.Profile.AutoAskClanBean) return;
            var mc = global::Char.myCharz();
            if (mc == null || mc.clan == null) return;
            long now = mSystem.currentTimeMillis();
            if (now - lastAskBeanAt > 305000L)
            {
                Service.gI().clanMessage(1, "", -1);
                lastAskBeanAt = now;
            }
        }

        private static void AutoDropConfiguredItems()
        {
            var drops = GameEvents.Profile.DropItemIDs;
            if (drops == null || drops.Count == 0) return;
            if (GameCanvas.panel != null && GameCanvas.panel.isShow) return;
            long now = mSystem.currentTimeMillis();
            if (now - lastBagOpAt < 650L) return;
            var bag = global::Char.myCharz()?.arrItemBag;
            if (bag == null) return;
            for (int i = bag.Length - 1; i >= 0; i--)
            {
                Item it = bag[i];
                if (it != null && it.template != null && drops.Contains(it.template.id) &&
                    !GameEvents.IsValuableKeepItem(it) && !GameEvents.ShouldStoreItem(it, i))
                {
                    lastBagOpAt = now;
                    sbyte bagIdx = (sbyte)(it.indexUI >= 0 ? it.indexUI : i);
                    Service.gI().useItem(1, 1, bagIdx, -1);
                    Service.gI().useItem(2, 1, bagIdx, -1);
                    return;
                }
            }
        }

        private static void NotifyLowGemOnce(string reason)
        {
            long now = mSystem.currentTimeMillis();
            if (now - lastLowGemEventAt > 600000L)
            {
                lastLowGemEventAt = now;
                SocketClient.SendEvent("low_gem", reason);
            }
        }
    }
}
