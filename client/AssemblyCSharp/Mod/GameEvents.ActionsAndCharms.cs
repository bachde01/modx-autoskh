using System;
using System.Collections.Generic;
using System.Linq;
using AssemblyCSharp.Mod.Xmap;
using UnityEngine;
using static AssemblyCSharp.Mod.LoadData;

namespace AssemblyCSharp.Mod
{
    // Thao tác dùng vật phẩm, di chuyển/tele, chọn Bùa và cộng Tiềm Năng an toàn.
    public static partial class GameEvents
    {
        public static int GetTimeTDLT()
        {
            var bag = global::Char.myCharz()?.arrItemBag;
            if (bag == null) return 0;
            for (int i = 0; i < bag.Length; i++)
            {
                Item item = bag[i];
                if (item != null && item.template != null && (item.template.id == 521 || item.template.id == 1523 || item.template.id == 1524) &&
                    item.itemOption != null && item.itemOption.Length > 0 && item.itemOption[0] != null)
                {
                    if (item.itemOption[0].param > 0) return item.itemOption[0].param;
                }
            }
            return 0;
        }

        public static int GetItemQty(int itemId)
        {
            var bag = global::Char.myCharz()?.arrItemBag;
            if (bag == null) return 0;
            int total = 0;
            for (int i = 0; i < bag.Length; i++)
            {
                if (bag[i] != null && bag[i].template != null && bag[i].template.id == itemId)
                    total += System.Math.Max(1, bag[i].quantity);
            }
            return total;
        }

        public static void UseItem(int itemId)
        {
            var bag = global::Char.myCharz()?.arrItemBag;
            if (bag == null) return;
            for (int i = 0; i < bag.Length; i++)
            {
                if (bag[i] != null && bag[i].template != null && bag[i].template.id == itemId)
                {
                    sbyte bagIdx = (sbyte)(bag[i].indexUI >= 0 ? bag[i].indexUI : i);
                    Service.gI().useItem(0, 1, bagIdx, -1);
                    return;
                }
            }
        }

        private static long _lastUseGrapeAt = 0;
        private static long _lastUpPotentialAt = 0;

        public static bool HasAnyBeanInBag()
        {
            var bag = global::Char.myCharz()?.arrItemBag;
            if (bag == null) return false;
            for (int i = 0; i < bag.Length; i++)
            {
                Item it = bag[i];
                if (it != null && it.template != null && it.template.type == 6)
                {
                    return true;
                }
            }
            return false;
        }

        public static void _useNhoTim()
        {
            long now = mSystem.currentTimeMillis();
            if (now - _lastUseGrapeAt < 2500L) return;
            var bag = global::Char.myCharz()?.arrItemBag;
            if (bag == null) return;
            for (int i = 0; i < bag.Length; i++)
            {
                if (bag[i] != null && bag[i].template != null && (bag[i].template.id == 211 || bag[i].template.id == 212))
                {
                    _lastUseGrapeAt = now;
                    sbyte bagIdx = (sbyte)(bag[i].indexUI >= 0 ? bag[i].indexUI : i);
                    Service.gI().useItem(0, 1, bagIdx, -1);
                    return;
                }
            }
        }

        public static void GoHome()
        {
            PickMob.IsTanSat = false;
            PickMob.IsAutoPickItems = false;
            int homeMap = MyHome();
            if (TileMap.mapID != homeMap)
            {
                XmapController.StartRunToMapId(homeMap);
            }
        }

        public static void TeleToNpc(Npc npc)
        {
            var c = global::Char.myCharz();
            if (npc == null || c == null) return;
            c.currentMovePoint = new MovePoint(npc.cx, npc.ySd - npc.ySd % 24);
            c.npcFocus = npc;
        }

        public static void UseAnyTDLT()
        {
            var bag = global::Char.myCharz()?.arrItemBag;
            if (bag == null) return;
            for (int i = 0; i < bag.Length; i++)
            {
                Item it = bag[i];
                if (it != null && it.template != null &&
                    (it.template.id == 521 || it.template.id == 1523 || it.template.id == 1524) &&
                    it.itemOption != null && it.itemOption.Length > 0 && it.itemOption[0].param > 0)
                {
                    sbyte bagIdx = (sbyte)(it.indexUI >= 0 ? it.indexUI : i);
                    Service.gI().useItem(0, 1, bagIdx, -1);
                    return;
                }
            }
        }

        public static void TeleChar(int x, int y)
        {
            var c = global::Char.myCharz();
            if (c == null) return;
            int ty = y > 0 ? y : 24;
            c.currentMovePoint = null;
            if (c.vMovePoints != null) c.vMovePoints.removeAllElements();
            c.cvx = 0;
            c.cvy = 0;
            c.delayFall = 0;
            if (c.statusMe != 14 && c.statusMe != 5 && c.statusMe != 16)
            {
                c.statusMe = 1;
            }
            if (c.cx == x && c.cy == ty && c.cxSend == x && c.cySend == ty)
            {
                return;
            }
            // Logic chuẩn Mod PC (AutoMapEngine.teleportTo): khi NoTDLT nhảy >= 50px gửi 3 gói (x,y)->(x,y+1)->(x,y) tránh server kéo ngược
            bool needTriple = !IsTDLTActive() && (Res.abs(c.cx - x) >= 50 || Res.abs(c.cy - ty) >= 50);
            if (needTriple)
            {
                c.cx = x;
                c.cy = ty;
                c.cxSend = -1;
                c.cySend = -1;
                Service.gI().charMove();
                c.cx = x;
                c.cy = ty + 1;
                Service.gI().charMove();
            }
            c.cx = x;
            c.cy = ty;
            Service.gI().charMove();
        }

        // Chuẩn Mod PC (AutoMapEngine.findLandingY): dò mặt đất T_TOP theo bước 24px từ startY xuống dưới
        public static int FindLandingY(int x, int startY)
        {
            int num = startY;
            while (num % 24 != 0) num--;
            if (num < 24) num = 24;
            for (int i = 0; i <= 29; i++)
            {
                if (TileMap.tileTypeAt(x, num, 2))
                {
                    return num;
                }
                num += 24;
            }
            return num;
        }

        public static int GetYGround(int x, int fallbackY)
        {
            if (TileMap.pxh <= 0) return fallbackY;
            int bestY = -1;
            int bestDist = int.MaxValue;
            int y = 24;
            while (y < TileMap.pxh)
            {
                if (TileMap.tileTypeAt(x, y, 2))
                {
                    int gy = y - y % 24;
                    int d = Res.abs(gy - fallbackY);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        bestY = gy;
                    }
                }
                y += 24;
            }
            if (bestY > 0 && bestDist <= 96)
            {
                return bestY;
            }
            return fallbackY;
        }

        public static int GetNextCharmToBuy()
        {
            int price, minRemain;
            return GetNextCharmToBuy(out price, out minRemain);
        }

        /// <summary>
        /// Quét bảng Shop Bùa Hạt Mít:
        /// - Trả -2 nếu bảng đang mở CHƯA phải là shop Bùa (chưa nạp arrItemShop hoặc mở nhầm hành trang/shop khác).
        /// - Trả -1 nếu đã là shop Bùa và toàn bộ bùa trong Profile.CharmIDs đều đang còn hạn.
        /// - Trả template.id (> 0) của bùa đầu tiên cần mua.
        /// </summary>
        public static int GetNextCharmToBuy(out int gemPrice, out int minActiveRemainMinutes)
        {
            gemPrice = 0;
            minActiveRemainMinutes = int.MaxValue;
            LearnPricesFromOpenShop();
            var shops = global::Char.myCharz()?.arrItemShop;
            if (shops == null || shops.Length == 0 || shops[0] == null || Profile.CharmIDs == null) return -2;
            bool foundAnyCharmInShop = false;
            for (int i = 0; i < shops[0].Length; i++)
            {
                Item it = shops[0][i];
                if (it == null || it.template == null) continue;
                int tid = it.template.id;
                if ((tid >= 213 && tid <= 219) || tid == 671 || tid == 672)
                {
                    foundAnyCharmInShop = true;
                }
                if (!Profile.CharmIDs.Contains(tid)) continue;
                bool active = false;
                int remMin = 0;
                if (it.itemOption != null)
                {
                    for (int j = 0; j < it.itemOption.Length; j++)
                    {
                        var opt = it.itemOption[j];
                        if (opt == null || opt.optionTemplate == null || opt.optionTemplate.name == null) continue;
                        if (opt.optionTemplate.name.Contains("Còn"))
                        {
                            active = true;
                            int oid = opt.optionTemplate.id;
                            if (oid == 63 || oid == 93) remMin += System.Math.Max(1, opt.param) * 1440;
                            else if (oid == 64 || oid == 252) remMin += System.Math.Max(1, opt.param) * 60;
                            else remMin += System.Math.Max(1, opt.param);
                        }
                    }
                }
                if (active)
                {
                    if (remMin > 0 && remMin < minActiveRemainMinutes) minActiveRemainMinutes = remMin;
                    continue;
                }
                gemPrice = ExtractShopItemGemCost(it);
                if (gemPrice > 0) SetRememberedKindPrice("charm", gemPrice);
                return tid;
            }
            if (!foundAnyCharmInShop) return -2;
            if (minActiveRemainMinutes == int.MaxValue) minActiveRemainMinutes = 60;
            return -1;
        }

        private static void AutoUpPotentialSafe()
        {
            long now = mSystem.currentTimeMillis();
            if (now - _lastUpPotentialAt < 1200L) return;
            var c = global::Char.myCharz();
            if (c == null) return;
            long tn = c.cTiemNang;
            if (Profile.TargetHP > 0 && c.cHPGoc < Profile.TargetHP)
            {
                long cost = 10L * (2L * (c.cHPGoc + 1000) + 180) / 2;
                if (tn >= cost) { _lastUpPotentialAt = now; Service.gI().upPotential(0, 10); return; }
            }
            if (Profile.TargetKI > 0 && c.cMPGoc < Profile.TargetKI)
            {
                long cost = 10L * (2L * (c.cMPGoc + 1000) + 180) / 2;
                if (tn >= cost) { _lastUpPotentialAt = now; Service.gI().upPotential(1, 10); return; }
            }
            if (Profile.TargetSD > 0 && c.cDamGoc < Profile.TargetSD)
            {
                long cost = 10L * (2L * c.cDamGoc + 9) / 2 * System.Math.Max(1, (int)c.expForOneAdd);
                if (tn >= cost) { _lastUpPotentialAt = now; Service.gI().upPotential(2, 10); return; }
            }
        }
    }
}
