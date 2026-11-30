using System;
using System.Collections.Generic;
using System.Linq;
using AssemblyCSharp.Mod.Xmap;
using Assets.src.g;
using static AssemblyCSharp.Mod.LoadData;

namespace AssemblyCSharp.Mod
{
    // Các chuyến mua Thỏi vàng/TDLT/Cỏ/Vé/Bùa, chọn menu NPC và tiện ích phụ trợ.
    public static partial class AutoGame
    {
        private static long buyNpcArrivedAt = 0;

        private static long tripGoldBeforeClick = -1;

        private static void RunBuyGoldBar(long now)
        {
            var c = global::Char.myCharz();
            if (c.xu < 500000000L)
            {
                AbortBuyTrip("goldbar", now, "Đã đổi Thỏi vàng xong");
                return;
            }
            if (GameEvents.GetBagFree() <= 0 && !GameEvents.HasItemInBag(457))
            {
                AbortBuyTripCooldown("goldbar", now, 120000L, "Đầy túi không đổi được Thỏi vàng -> về xử lý túi");
                return;
            }
            if (!GoToMap5ShopNpc(now, "Qua Đảo Kame đổi Thỏi vàng (457)", out int npcId)) return;
            long atNpcMs = buyNpcArrivedAt > 0 ? (now - buyNpcArrivedAt) : 0;
            if (GameCanvas.panel.isShow)
            {
                if (shopPanelOpenedAt == 0) shopPanelOpenedAt = now;
                if (!GameEvents.ShopHasItem(457))
                {
                    if (now - shopPanelOpenedAt > 2500L && atNpcMs <= 16000L) { shopPanelOpenedAt = 0; CloseNpcUi(); return; }
                    if (atNpcMs > 16000L) AbortBuyTrip("goldbar", now, "Không thấy Thỏi vàng (457) trong shop");
                    return;
                }
                if (tripBuyClicks >= 3)
                {
                    if (tripGoldBeforeClick > 0 && c.xu < tripGoldBeforeClick) { tripBuyClicks = 0; tripGoldBeforeClick = c.xu; }
                    else { AbortBuyTripCooldown("goldbar", now, 300000L, "Không đổi được Thỏi vàng sau 3 lần thử -> về bãi up"); return; }
                }
                if (now - lastBuyClickAt > 1200L)
                {
                    lastBuyClickAt = now;
                    if (tripBuyClicks == 0 || (tripGoldBeforeClick > 0 && c.xu < tripGoldBeforeClick)) { tripGoldBeforeClick = c.xu; tripBuyClicks = 1; }
                    else tripBuyClicks++;
                    pendingClientInput = "1";
                    pendingClientInputReadyAt = now + 300L;
                    SetState("BUFF", "Mua Thỏi vàng (457)");
                    GameEvents.SendShopBuyPacket(457, 0);
                }
                return;
            }
            shopPanelOpenedAt = 0;
            SetState("BUFF", "Mở Cửa hàng Santa đổi Thỏi vàng");
            OpenNpcMenuAndSelect(npcId, new[] { "Cửa hàng" });
        }

        private static void RunBuyTDLT(long now)
        {
            var prof = GameEvents.Profile;
            int minTdlt = System.Math.Max(1, prof.TDLTMinMinutes);
            int curTdlt = GameEvents.GetTimeTDLT();
            if (curTdlt >= minTdlt || (curTdlt <= 0 && GameEvents.IsTDLTActive()))
            {
                AbortBuyTrip("tdlt", now, "Xong chuyến mua TDLT");
                return;
            }
            int price = GameEvents.GetTDLTGemPrice(prof.TDLTItemID);
            if (!GameEvents.HasEnoughGemForKind("tdlt", price))
            {
                GameEvents.LockKindInsufficientGem("tdlt", price, false, false);
                AbortBuyTrip("tdlt", now, "Thiếu ngọc mua TDLT -> về đánh thường");
                return;
            }
            if (!GoToMap5ShopNpc(now, "Qua Đảo Kame mua TDLT", out int npcId)) return;
            long atNpcMs = buyNpcArrivedAt > 0 ? (now - buyNpcArrivedAt) : 0;
            if (GameCanvas.panel.isShow)
            {
                if (shopPanelOpenedAt == 0) shopPanelOpenedAt = now;
                if (global::Char.myCharz().arrItemShop == null || !GameEvents.ShopHasItem(prof.TDLTItemID))
                {
                    if (now - shopPanelOpenedAt > 2500L && atNpcMs <= 16000L)
                    {
                        shopPanelOpenedAt = 0;
                        CloseNpcUi();
                        return;
                    }
                    if (atNpcMs > 16000L) AbortBuyTrip("tdlt", now, "Không thấy TDLT (" + prof.TDLTItemID + ") trong shop");
                    return;
                }
                int realPrice = GameEvents.GetTDLTGemPrice(prof.TDLTItemID);
                GameEvents.SetRememberedKindPrice("tdlt", realPrice);
                if (!GameEvents.HasEnoughGemForKind("tdlt", realPrice))
                {
                    GameEvents.LockKindInsufficientGem("tdlt", realPrice, false, false);
                    NotifyLowGemOnce("Không đủ " + realPrice + " ngọc mua TDLT (" + GameEvents.GetWalletSummaryText() + ") -> về bãi đánh thường");
                    AbortBuyTrip("tdlt", now, "Thiếu " + realPrice + " ngọc TDLT -> đánh thường");
                    return;
                }
                if (IsStuckClickingWithoutEffect("tdlt", now, realPrice)) return;
                if (now - lastBuyClickAt > 1200L)
                {
                    lastBuyClickAt = now;
                    RecordBuyClick(realPrice);
                    pendingClientInput = "1";
                    pendingClientInputReadyAt = now + 300L;
                    SetState("BUFF", "Mua TDLT (ID " + prof.TDLTItemID + ")");
                    GameEvents.SendShopBuyPacket(prof.TDLTItemID, 1);
                }
                return;
            }
            shopPanelOpenedAt = 0;
            SetState("BUFF", "Mở Cửa hàng Santa mua TDLT");
            OpenNpcMenuAndSelect(npcId, new[] { "Cửa hàng" });
        }

        private static void RunBuyLuckyGrass(long now)
        {
            var prof = GameEvents.Profile;
            int qty = System.Math.Max(1, prof.LuckyGrassQty);
            int curQty = GameEvents.GetItemQty(1635);
            int effectiveQty = curQty + (ItemTime.isExistItem(GameEvents.ID_ICON_ITEM_COBONLA) ? 1 : 0);
            // Tính cả Cỏ 4 lá vừa ăn bật buff (effectiveQty) để không bao giờ mua đúp!
            if (effectiveQty >= qty)
            {
                AbortBuyTrip("lucky", now, "Xong chuyến mua Cỏ 4 lá");
                return;
            }
            int unitCost = GameEvents.GetItemShopGemPrice(1635, 10);
            if (!GameEvents.HasEnoughGemForKind("lucky", unitCost))
            {
                GameEvents.LockKindInsufficientGem("lucky", unitCost, false, false);
                AbortBuyTrip("lucky", now, "Thiếu ngọc mua Cỏ 4 lá -> về bãi up");
                return;
            }
            if (!GoToMap5ShopNpc(now, "Qua Đảo Kame mua Cỏ 4 lá", out int npcId)) return;
            long atNpcMs = buyNpcArrivedAt > 0 ? (now - buyNpcArrivedAt) : 0;
            if (GameCanvas.panel.isShow)
            {
                if (shopPanelOpenedAt == 0) shopPanelOpenedAt = now;
                // Nếu đang mở nhầm panel khác (vd hành trang / shop khác không có Cỏ 4 lá 1635) -> đóng mở lại đúng Cửa hàng Santa
                if (global::Char.myCharz().arrItemShop == null || !GameEvents.ShopHasItem(1635))
                {
                    if (now - shopPanelOpenedAt > 2500L && atNpcMs <= 16000L)
                    {
                        shopPanelOpenedAt = 0;
                        CloseNpcUi();
                        return;
                    }
                    if (atNpcMs > 16000L) AbortBuyTrip("lucky", now, "Không thấy Cỏ 4 lá (1635) trong shop Santa");
                    return;
                }
                int realCost = GameEvents.GetItemShopGemPrice(1635, 10);
                GameEvents.SetRememberedKindPrice("lucky", realCost);
                if (!GameEvents.HasEnoughGemForKind("lucky", realCost))
                {
                    GameEvents.LockKindInsufficientGem("lucky", realCost, false, false);
                    NotifyLowGemOnce("Không đủ " + realCost + " ngọc mua Cỏ 4 lá (" + GameEvents.GetWalletSummaryText() + ") -> về bãi up");
                    AbortBuyTrip("lucky", now, "Thiếu " + realCost + " ngọc Cỏ 4 lá -> về up");
                    return;
                }
                if (IsStuckClickingWithoutEffect("lucky", now, realCost)) return;
                if (now - lastBuyClickAt > 1400L)
                {
                    int need = System.Math.Max(1, qty - curQty);
                    int affordable = System.Math.Max(1, GameEvents.MaxAffordableQtyForKind("lucky", realCost));
                    int buyNow = System.Math.Min(need, affordable);
                    lastBuyClickAt = now;
                    RecordBuyClick(realCost * buyNow);
                    pendingClientInput = buyNow.ToString();
                    pendingClientInputReadyAt = now + 300L;
                    SetState("BUFF", "Mua Cỏ 4 lá x" + buyNow);
                    GameEvents.SendShopBuyPacket(1635, 1);
                }
                return;
            }
            shopPanelOpenedAt = 0;
            SetState("BUFF", "Mở Cửa hàng Santa mua Cỏ 4 lá");
            OpenNpcMenuAndSelect(npcId, new[] { "Cửa hàng" });
        }

        private static void RunBuyPrivateTicket(long now)
        {
            if (!GameEvents.IsConMam() || IsInPrivateMap() || GameEvents.HasPrivateTicketInBag())
            {
                AbortBuyTrip("ticket", now, "Xong chuyến mua Vé riêng tư");
                return;
            }
            if (!GoToMap5ShopNpc(now, "Qua Đảo Kame mua Vé riêng tư", out int npcId)) return;
            long atNpcMs = buyNpcArrivedAt > 0 ? (now - buyNpcArrivedAt) : 0;
            if (GameCanvas.panel.isShow)
            {
                if (shopPanelOpenedAt == 0) shopPanelOpenedAt = now;
                int price;
                int ticketShopId = GameEvents.FindPrivateTicketInShop(out price);
                if (ticketShopId < 0)
                {
                    if (now - shopPanelOpenedAt > 2500L && atNpcMs <= 16000L)
                    {
                        shopPanelOpenedAt = 0;
                        CloseNpcUi();
                        return;
                    }
                    if (atNpcMs > 16000L)
                    {
                        AbortBuyTripCooldown("ticket", now, 300000L, "Không thấy Vé riêng tư trong shop Santa");
                    }
                    return;
                }
                int reqPrice = price > 0 ? price : 1;
                GameEvents.SetRememberedKindPrice("ticket", reqPrice);
                if (!GameEvents.HasEnoughGemForKind("ticket", reqPrice))
                {
                    GameEvents.LockKindInsufficientGem("ticket", reqPrice, false, false);
                    NotifyLowGemOnce("Không đủ " + reqPrice + " ngọc mua Vé riêng tư [" + ticketShopId + "] (" + GameEvents.GetWalletSummaryText() + ") -> tự nhớ giá & về map thường up");
                    AbortBuyTripCooldown("ticket", now, 300000L, "Thiếu " + reqPrice + " ngọc Vé -> về up thường");
                    return;
                }
                if (IsStuckClickingWithoutEffect("ticket", now, reqPrice)) return;
                if (now - lastBuyClickAt > 1200L)
                {
                    lastBuyClickAt = now;
                    RecordBuyClick(reqPrice);
                    pendingClientInput = "1";
                    pendingClientInputReadyAt = now + 350L;
                    SetState("BUFF", "Mua Vé riêng tư [" + ticketShopId + "]");
                    GameEvents.SendShopBuyPacket(ticketShopId, 1);
                }
                return;
            }
            shopPanelOpenedAt = 0;
            SetState("BUFF", "Mở Cửa hàng Santa mua Vé riêng tư");
            OpenNpcMenuAndSelect(npcId, new[] { "Cửa hàng" });
        }

        private static bool GoToMap5ShopNpc(long now, string statusText, out int npcId)
        {
            npcId = 39;
            if (IsInPrivateMap())
            {
                SetState("BUFF", "Rời map riêng qua Đảo Kame");
                if (now - lastTicketUseAt > 3000L)
                {
                    lastTicketUseAt = now;
                    GameEvents.UseItem(1825);
                }
                return false;
            }
            if (TileMap.mapID != 5)
            {
                SetState("BUFF", statusText);
                XmapController.StartRunToMapId(5);
                return false;
            }
            Npc npc = GameEvents.FindNpcByNameOrId(39, "satan", "santa", "noel");
            if (npc != null)
            {
                npcId = npc.template.npcTemplateId;
                // Luôn gắn npcFocus = Santa để case 32 / confirmMenu nhận đúng NPC (kể cả khi đã đứng sẵn sát bên)
                global::Char.myCharz().npcFocus = npc;
                if (global::Char.abs(npc.cx - global::Char.myCharz().cx) > 30)
                {
                    if (now - lastNpcTeleAt > 600L)
                    {
                        lastNpcTeleAt = now;
                        GameEvents.TeleChar(npc.cx, GameEvents.GetYGround(npc.cx, npc.cy));
                    }
                    return false;
                }
            }
            if (buyNpcArrivedAt == 0) buyNpcArrivedAt = now;
            return true;
        }

        private static void RunBuyCharm(long now)
        {
            var prof = GameEvents.Profile;
            if (!prof.AutoBuyCharm || prof.CharmIDs == null || prof.CharmIDs.Count == 0)
            {
                AbortBuyTrip("charm", now, "Xong mua Bùa");
                return;
            }
            if (IsInPrivateMap())
            {
                SetState("BUFF", "Rời map riêng đi mua Bùa Hạt Mít");
                if (now - lastTicketUseAt > 3000L)
                {
                    lastTicketUseAt = now;
                    GameEvents.UseItem(1825);
                }
                return;
            }
            int mapBua = global::Char.myCharz().cgender + 42;
            if (TileMap.mapID != mapBua)
            {
                SetState("BUFF", "Đi mua Bùa Hạt Mít");
                XmapController.StartRunToMapId(mapBua);
                return;
            }
            Npc npc = GameEvents.FindNpcByNameOrId(21, "hạt mít", "hat mit");
            int npcId = npc != null ? npc.template.npcTemplateId : 21;
            if (npc != null)
            {
                global::Char.myCharz().npcFocus = npc;
                if (global::Char.abs(npc.cx - global::Char.myCharz().cx) > 30)
                {
                    if (now - lastNpcTeleAt > 600L)
                    {
                        lastNpcTeleAt = now;
                        GameEvents.TeleChar(npc.cx, GameEvents.GetYGround(npc.cx, npc.cy));
                    }
                    return;
                }
            }
            if (buyNpcArrivedAt == 0) buyNpcArrivedAt = now;
            long atNpcMs = buyNpcArrivedAt > 0 ? (now - buyNpcArrivedAt) : 0;
            if (GameCanvas.panel.isShow)
            {
                if (shopPanelOpenedAt == 0) shopPanelOpenedAt = now;
                int charmPrice, minRemainMin;
                int charmId = GameEvents.GetNextCharmToBuy(out charmPrice, out minRemainMin);
                if (charmId == -2)
                {
                    if (now - shopPanelOpenedAt > 2500L && atNpcMs <= 16000L)
                    {
                        shopPanelOpenedAt = 0;
                        CloseNpcUi();
                    }
                    return;
                }
                if (charmId == -1)
                {
                    // Ghi nhớ chính xác thời gian hiệu lực còn lại của bùa để hết hạn mới quay lại mua tiếp!
                    charmVerifiedUntilMs = now + (long)System.Math.Max(5, minRemainMin - 1) * 60000L;
                    AbortBuyTrip("charm", now, "Đã mua đủ Bùa Hạt Mít");
                    return;
                }
                int reqGem = charmPrice > 0 ? charmPrice : 1;
                GameEvents.SetRememberedKindPrice("charm", reqGem);
                if (!GameEvents.HasEnoughGemForKind("charm", reqGem))
                {
                    GameEvents.LockKindInsufficientGem("charm", reqGem, false, false);
                    NotifyLowGemOnce("Không đủ " + reqGem + " ngọc mua Bùa Hạt Mít (" + GameEvents.GetWalletSummaryText() + ") -> tự nhớ giá & về bãi up");
                    AbortBuyTrip("charm", now, "Thiếu " + reqGem + " ngọc Bùa -> về bãi up");
                    return;
                }
                if (IsStuckClickingWithoutEffect("charm", now, reqGem)) return;
                if (now - lastBuyClickAt > 1200L)
                {
                    lastBuyClickAt = now;
                    RecordBuyClick(reqGem);
                    pendingClientInput = "1";
                    pendingClientInputReadyAt = now + 300L;
                    SetState("BUFF", "Mua Bùa ID=" + charmId);
                    GameEvents.SendShopBuyPacket(charmId, 1);
                }
                return;
            }
            shopPanelOpenedAt = 0;
            string durCaption = prof.CharmDuration == "1m" ? "1 tháng" : (prof.CharmDuration == "8h" ? "8 giờ" : "1 giờ");
            OpenNpcMenuAndSelect(npcId, new[] { durCaption, "Cửa hàng", "OK", "Thưởng", "Từ chối", "Cho kẹo" });
        }

        private static void OpenNpcMenuAndSelect(int npcId, string[] captions)
        {
            long now = mSystem.currentTimeMillis();
            if (!GameCanvas.menu.showMenu)
            {
                // Chống spam openMenu liên tục 5 lần/giây và cho server 1.5s sau confirmMenu để bật Shop Panel!
                if (now - lastMenuOpenAt < 1300L || now - lastMenuSelectAt < 1500L) return;
                lastMenuOpenAt = now;
                Service.gI().openMenu(npcId);
                return;
            }
            if (GameCanvas.menu.menuItems == null || GameCanvas.menu.menuItems.size() == 0) return;
            if (now - lastMenuSelectAt < 900L) return;

            // Ưu tiên khớp chính xác caption trước (tránh nhầm "Cửa hàng" với "Cửa hàng Hạn sử dụng")
            for (int i = 0; i < GameCanvas.menu.menuItems.size(); i++)
            {
                Command cmd = (Command)GameCanvas.menu.menuItems.elementAt(i);
                if (cmd == null || string.IsNullOrEmpty(cmd.caption)) continue;
                string normCap = NormalizeMenuCaption(cmd.caption);
                if (captions.Any(c => !string.IsNullOrEmpty(c) && string.Equals(normCap, c, StringComparison.OrdinalIgnoreCase)))
                {
                    SelectMenuIndex(i, now);
                    return;
                }
            }
            for (int i = 0; i < GameCanvas.menu.menuItems.size(); i++)
            {
                Command cmd = (Command)GameCanvas.menu.menuItems.elementAt(i);
                if (cmd == null || string.IsNullOrEmpty(cmd.caption)) continue;
                string normCap = NormalizeMenuCaption(cmd.caption);
                if (captions.Any(c => !string.IsNullOrEmpty(c) && normCap.IndexOf(c, StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    SelectMenuIndex(i, now);
                    return;
                }
            }
        }

        private static string NormalizeMenuCaption(string raw)
        {
            string s = (raw ?? "").Replace("\n", " ").Replace("\r", " ").Trim();
            while (s.Contains("  ")) s = s.Replace("  ", " ");
            return s;
        }

        private static void SelectMenuIndex(int index, long now)
        {
            if (GameCanvas.menu == null) return;
            GameCanvas.menu.menuSelectedItem = index;
            GameCanvas.menu.performSelect();
            GameCanvas.menu.doCloseMenu();
            try { ChatPopup.currChatPopup = null; } catch { }
            lastMenuSelectAt = now;
            lastMenuOpenAt = now;
        }
    }
}
