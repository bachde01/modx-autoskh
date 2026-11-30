using System;
using System.Collections.Generic;
using System.Linq;
using AssemblyCSharp.Mod.Xmap;
using UnityEngine;
using static AssemblyCSharp.Mod.LoadData;

namespace AssemblyCSharp.Mod
{
    // Tính % May Mắn, Danh Hiệu Nhanh Tay, Vé Riêng Tư và gói danh hiệu server.
    public static partial class GameEvents
    {
        public static int GetLuckPercent()
        {
            int pk, dh, gohan, co;
            string tName, tRem;
            ComputeLuckAndTitle(out pk, out dh, out gohan, out co, out tName, out tRem);
            return pk + dh + gohan + co;
        }

        public static long GetTitleExpiryMs() => _titleExpiryMs;
        public static string GetTitleName() => _cachedTitleName;
        public static string GetTitleRemain() => _cachedTitleRemain;
        public static string GetLuckDetail() => _cachedLuckDetail;

        public static void RecordFastHandTitleAcquired(long now)
        {
            ConfirmFastHandTitleActive(now, false);
        }

        public static void ConfirmFastHandTitleActive(long now, bool preferShopHsd)
        {
            _activeTitleId = ID_ITEM_TITLE_FAST_HAND;
            _activeTitleName = "Tay nhanh hơn não";
            _activeTitleLuck = _shopTitleLuck > 0 ? _shopTitleLuck : 20;

            if (preferShopHsd && _shopTitleExpiryMs > now)
            {
                _titleExpiryMs = _shopTitleExpiryMs;
            }
            else if (_titleExpiryMs <= now)
            {
                _titleExpiryMs = now + 7L * 86400000L;
            }
            Account.titleExpiryMs = _titleExpiryMs;
            _cachedTitleName = _activeTitleName;
            _cachedTitleRemain = FormatRemainMs(_titleExpiryMs - now);
            _lastPaintCacheAt = 0;
            _lastTelemetryAt = 0;
        }

        public static bool HasEffChar(int effId)
        {
            var c = global::Char.myCharz();
            if (c == null || c.vEffChar == null) return false;
            for (int i = 0; i < c.vEffChar.size(); i++)
            {
                Effect e = c.vEffChar.elementAt(i) as Effect;
                if (e != null && e.effId == effId) return true;
            }
            return false;
        }

        /// <summary>
        /// Kiểm tra toàn diện Danh hiệu Tay nhanh hơn não [1673] đã đang bật hay chưa:
        /// 1. Trong arrItemBody (nếu có)
        /// 2. Qua Char.bag == 254 hoặc vEffChar chứa effId == 254 (chuẩn NRO Teamobi part=254)
        /// 3. Đã xác nhận từ Santa/InfoMe hoặc còn hạn titleExpiryMs lưu từ QLTK.
        /// </summary>
        public static bool IsFastHandTitleActive(long now)
        {
            if (HasItemInBody(ID_ITEM_TITLE_FAST_HAND)) return true;

            var c = global::Char.myCharz();
            if (c != null && (c.bag == PART_TITLE_FAST_HAND || HasEffChar(PART_TITLE_FAST_HAND)))
            {
                _activeTitleId = ID_ITEM_TITLE_FAST_HAND;
                if (string.IsNullOrEmpty(_activeTitleName)) _activeTitleName = "Tay nhanh hơn não";
                if (_activeTitleLuck <= 0) _activeTitleLuck = _shopTitleLuck > 0 ? _shopTitleLuck : 20;
                return true;
            }

            if (_titleExpiryMs == 0 && Account.titleExpiryMs > now)
            {
                _titleExpiryMs = Account.titleExpiryMs;
                _activeTitleId = ID_ITEM_TITLE_FAST_HAND;
                if (string.IsNullOrEmpty(_activeTitleName)) _activeTitleName = "Tay nhanh hơn não";
                if (_activeTitleLuck <= 0) _activeTitleLuck = 20;
            }

            return _activeTitleId == ID_ITEM_TITLE_FAST_HAND && _titleExpiryMs > now;
        }

        /// <summary>
        /// Đọc trực tiếp chỉ số May mắn (opt 236) & HSD còn lại (opt 93/63/252/64) của danh hiệu trong tab Sở hữu của Santa.
        /// </summary>
        public static bool InspectOwnedTitleInShop(int templateId, long now)
        {
            var shops = global::Char.myCharz()?.arrItemShop;
            if (shops == null || shops.Length <= 1 || shops[1] == null) return false;
            for (int i = 0; i < shops[1].Length; i++)
            {
                Item it = shops[1][i];
                if (it == null || it.template == null) continue;
                bool match = it.template.id == templateId ||
                    (!string.IsNullOrEmpty(it.template.name) && it.template.name.ToLower().Contains("tay nhanh"));
                if (!match) continue;

                int foundLuck = 0;
                long foundExp = 0;
                if (it.itemOption != null)
                {
                    for (int j = 0; j < it.itemOption.Length; j++)
                    {
                        var opt = it.itemOption[j];
                        if (opt == null || opt.optionTemplate == null) continue;
                        int oid = opt.optionTemplate.id;
                        if (oid == 236 && opt.param > 0) foundLuck += opt.param;
                        else if ((oid == 93 || oid == 63) && opt.param > 0) foundExp = now + (long)opt.param * 86400000L;
                        else if ((oid == 252 || oid == 64) && opt.param > 0) foundExp = now + (long)opt.param * 3600000L;
                    }
                }
                _shopTitleLuck = foundLuck > 0 ? foundLuck : 20;
                if (foundExp > now) _shopTitleExpiryMs = foundExp;
                return true;
            }
            return false;
        }

        public static bool HasItemInBody(int templateId)
        {
            var body = global::Char.myCharz()?.arrItemBody;
            if (body == null) return false;
            for (int i = 0; i < body.Length; i++)
            {
                if (body[i] != null && body[i].template != null && body[i].template.id == templateId) return true;
            }
            return false;
        }

        public static bool HasItemInBag(int templateId)
        {
            var bag = global::Char.myCharz()?.arrItemBag;
            if (bag == null) return false;
            for (int i = 0; i < bag.Length; i++)
            {
                if (bag[i] != null && bag[i].template != null && bag[i].template.id == templateId) return true;
            }
            return false;
        }

        /// <summary>
        /// Riêng Vé riêng tư [1825]: CHỈ kiểm tra còn vé trong hành trang hay không (KHÔNG xem thời gian còn lại),
        /// để tận dụng 1-2 phút bonus sau khi thời gian về 0 tới lúc game thực sự thu hồi vé khỏi hành trang.
        /// </summary>
        public static bool HasPrivateTicketInBag()
        {
            var bag = global::Char.myCharz()?.arrItemBag;
            if (bag == null) return false;
            for (int i = 0; i < bag.Length; i++)
            {
                Item it = bag[i];
                if (it == null || it.template == null) continue;
                if (it.template.id == 1825) return true;
                if (!string.IsNullOrEmpty(it.template.name) && it.template.name.ToLower().Contains("vé riêng tư"))
                {
                    return true;
                }
            }
            return false;
        }

        public static int FindPrivateTicketInShop(out int gemPrice)
        {
            LearnPricesFromOpenShop();
            gemPrice = 0;
            var shops = global::Char.myCharz()?.arrItemShop;
            if (shops == null) return -1;
            int fallbackId = -1;
            int fallbackPrice = 0;
            for (int tab = 0; tab < shops.Length; tab++)
            {
                if (shops[tab] == null) continue;
                for (int i = 0; i < shops[tab].Length; i++)
                {
                    Item it = shops[tab][i];
                    if (it == null || it.template == null) continue;
                    int itemCost = ExtractShopItemGemCost(it);
                    if (it.template.id == 1825 ||
                        (!string.IsNullOrEmpty(it.template.name) && it.template.name.ToLower().Contains("vé riêng tư")))
                    {
                        gemPrice = itemCost > 0 ? itemCost : 0;
                        if (gemPrice > 0) SetRememberedKindPrice("ticket", gemPrice);
                        return it.template.id;
                    }
                    if (it.template.id == 1823 && fallbackId < 0)
                    {
                        fallbackId = 1823;
                        fallbackPrice = itemCost > 0 ? itemCost : 1999;
                    }
                }
            }
            gemPrice = fallbackPrice;
            if (gemPrice > 0) SetRememberedKindPrice("ticket", gemPrice);
            return fallbackId;
        }

        /// <summary>
        /// Quét shop Danh hiệu của NPC Santa: trả % Hoàn thành (option 220) và có nằm trong tab Sở hữu hay không.
        /// </summary>
        public static int FindTitleShopProgress(int templateId, out bool inOwnedTab)
        {
            inOwnedTab = false;
            var shops = global::Char.myCharz()?.arrItemShop;
            if (shops == null) return -1;

            // Tab 1 (Sở hữu) ưu tiên trước
            if (shops.Length > 1 && shops[1] != null)
            {
                for (int i = 0; i < shops[1].Length; i++)
                {
                    Item it = shops[1][i];
                    if (it != null && it.template != null &&
                        (it.template.id == templateId || (!string.IsNullOrEmpty(it.template.name) && it.template.name.ToLower().Contains("tay nhanh"))))
                    {
                        inOwnedTab = true;
                        return 100;
                    }
                }
            }

            // Tab 0 (Danh hiệu) -> đọc option 220 (Hoàn thành #%)
            if (shops.Length > 0 && shops[0] != null)
            {
                for (int i = 0; i < shops[0].Length; i++)
                {
                    Item it = shops[0][i];
                    if (it == null || it.template == null) continue;
                    bool match = it.template.id == templateId ||
                        (!string.IsNullOrEmpty(it.template.name) && it.template.name.ToLower().Contains("tay nhanh"));
                    if (!match) continue;
                    if (it.itemOption != null)
                    {
                        for (int j = 0; j < it.itemOption.Length; j++)
                        {
                            var opt = it.itemOption[j];
                            if (opt != null && opt.optionTemplate != null && opt.optionTemplate.id == 220)
                            {
                                return opt.param;
                            }
                        }
                    }
                    return 0;
                }
            }
            return -1;
        }

        private static string FormatRemainMs(long ms)
        {
            if (ms <= 0) return "hết hạn";
            long hours = ms / 3600000L;
            long days = hours / 24L;
            long remH = hours % 24L;
            if (days > 0) return remH > 0 ? (days + "n " + remH + "g") : (days + "n");
            if (hours > 0) return hours + "g " + ((ms / 60000L) % 60L) + "p";
            return System.Math.Max(1L, ms / 60000L) + "p";
        }

        private static void ComputeLuckAndTitle(out int pkLuck, out int titleLuck, out int gohanLuck, out int cloverLuck, out string titleName, out string titleRemain)
        {
            pkLuck = 0;
            titleLuck = 0;
            gohanLuck = 0;
            cloverLuck = 0;
            titleName = "";
            titleRemain = "";

            if (_titleExpiryMs == 0 && Account.titleExpiryMs > 0)
            {
                _titleExpiryMs = Account.titleExpiryMs;
            }

            long now = mSystem.currentTimeMillis();
            var body = global::Char.myCharz()?.arrItemBody;
            int gohanPieces = 0;
            bool hasPanVip = false;
            bool foundTitle = false;

            if (body != null)
            {
                for (int i = 0; i < body.Length; i++)
                {
                    Item it = body[i];
                    if (it == null || it.template == null) continue;

                    if (it.template.id == 1921) hasPanVip = true;
                    bool isTitle = it.template.type == 36 || it.template.id == ID_ITEM_TITLE_FAST_HAND;
                    if (isTitle)
                    {
                        foundTitle = true;
                        titleName = it.template.name ?? "Danh hiệu";
                    }

                    if (it.itemOption == null) continue;
                    int hsdDays = -1;
                    int hsdHours = -1;
                    bool hasGohanOpt = false;
                    for (int j = 0; j < it.itemOption.Length; j++)
                    {
                        var opt = it.itemOption[j];
                        if (opt == null || opt.optionTemplate == null) continue;
                        int oid = opt.optionTemplate.id;
                        string oname = opt.optionTemplate.name ?? "";
                        string low = oname.ToLower();

                        if (oid == 233 || low.Contains("set gohan")) hasGohanOpt = true;

                        if ((oid == 236 || (oid != 90 && oid != 91 && oid != 234 && (low.Contains("may mắn") || low.Contains("may man")) && low.Contains("%"))) && opt.param > 0)
                        {
                            if (isTitle) titleLuck += opt.param;
                            else pkLuck += opt.param;
                        }
                        if (isTitle)
                        {
                            if ((oid == 93 || oid == 63) && opt.param > 0) hsdDays = opt.param;
                            else if ((oid == 252 || oid == 64) && opt.param > 0) hsdHours = opt.param;
                        }
                    }
                    if (hasGohanOpt && it.template.type >= 0 && it.template.type <= 4)
                    {
                        gohanPieces++;
                    }
                    if (isTitle)
                    {
                        if (hsdDays > 0)
                        {
                            long upper = now + (long)(hsdDays + 1) * 86400000L;
                            long lower = now + (long)(hsdDays - 1) * 86400000L;
                            if (_titleExpiryMs < lower || _titleExpiryMs > upper)
                            {
                                _titleExpiryMs = now + (long)hsdDays * 86400000L;
                                Account.titleExpiryMs = _titleExpiryMs;
                            }
                            titleRemain = FormatRemainMs(_titleExpiryMs - now);
                        }
                        else if (hsdHours > 0)
                        {
                            long target = now + (long)hsdHours * 3600000L;
                            if (System.Math.Abs(_titleExpiryMs - target) > 3600000L)
                            {
                                _titleExpiryMs = target;
                                Account.titleExpiryMs = _titleExpiryMs;
                            }
                            titleRemain = FormatRemainMs(_titleExpiryMs - now);
                        }
                        else
                        {
                            titleRemain = "VV";
                        }
                    }
                }
            }

            // NRO Teamobi chính chủ đeo danh hiệu qua cmd 24 sub 2 / bag / effect (part=254 cho Tay nhanh hơn não) hoặc xác nhận từ Santa
            if (!foundTitle)
            {
                var c = global::Char.myCharz();
                bool effFastHand = _serverDanhHieuEffId == PART_TITLE_FAST_HAND ||
                                   (c != null && (c.bag == PART_TITLE_FAST_HAND || HasEffChar(PART_TITLE_FAST_HAND)));
                bool confirmedFastHand = (_activeTitleId == ID_ITEM_TITLE_FAST_HAND && _titleExpiryMs > now) ||
                                         (_titleExpiryMs > now);
                if (effFastHand || confirmedFastHand)
                {
                    foundTitle = true;
                    _activeTitleId = ID_ITEM_TITLE_FAST_HAND;
                    titleName = string.IsNullOrEmpty(_activeTitleName) ? "Tay nhanh hơn não" : _activeTitleName;
                    int dhVal = _activeTitleLuck > 0 ? _activeTitleLuck : (_shopTitleLuck > 0 ? _shopTitleLuck : 20);
                    titleLuck += dhVal;
                    if (_titleExpiryMs > now)
                    {
                        titleRemain = FormatRemainMs(_titleExpiryMs - now);
                    }
                    else
                    {
                        titleRemain = "Đang dùng";
                    }
                }
                else if (_titleExpiryMs > 0 && now >= _titleExpiryMs)
                {
                    titleRemain = "hết hạn";
                }
            }

            if (gohanPieces >= 5)
            {
                gohanLuck = 300 + (hasPanVip ? 50 : 0);
            }
            if (ItemTime.isExistItem(ID_ICON_ITEM_COBONLA))
            {
                cloverLuck = 100;
            }
        }

        public static void OnDanhHieuPacketFromServer(short effId)
        {
            if (effId <= 0) return;
            _serverDanhHieuEffId = effId;
            if (effId == PART_TITLE_FAST_HAND)
            {
                _activeTitleId = ID_ITEM_TITLE_FAST_HAND;
                if (string.IsNullOrEmpty(_activeTitleName)) _activeTitleName = "Tay nhanh hơn não";
                if (_activeTitleLuck <= 0) _activeTitleLuck = _shopTitleLuck > 0 ? _shopTitleLuck : 20;
            }
            _lastPaintCacheAt = 0;
        }

        public static int GetActiveTitleEffectId()
        {
            if (_serverDanhHieuEffId > 0) return _serverDanhHieuEffId;
            var c = global::Char.myCharz();
            if (c == null) return 0;
            if (c.arrItemBody != null)
            {
                for (int i = 0; i < c.arrItemBody.Length; i++)
                {
                    Item it = c.arrItemBody[i];
                    if (it != null && it.template != null && (it.template.type == 36 || it.template.id == ID_ITEM_TITLE_FAST_HAND))
                    {
                        if (it.template.part > 0) return it.template.part;
                        if (it.template.id == ID_ITEM_TITLE_FAST_HAND) return PART_TITLE_FAST_HAND;
                    }
                }
            }
            if (c.bag == PART_TITLE_FAST_HAND) return PART_TITLE_FAST_HAND;
            long now = mSystem.currentTimeMillis();
            if ((_activeTitleId == ID_ITEM_TITLE_FAST_HAND && _titleExpiryMs > now) || (_titleExpiryMs > now))
            {
                return PART_TITLE_FAST_HAND;
            }
            return 0;
        }
    }
}
