using System;
using System.Collections.Generic;
using System.Linq;
using AssemblyCSharp.Mod.Xmap;
using UnityEngine;
using static AssemblyCSharp.Mod.LoadData;

namespace AssemblyCSharp.Mod
{
    // Bộ lọc đồ SKH/Sao 3 lớp, đếm hành trang/rương, thông tin khu và tìm NPC.
    public static partial class GameEvents
    {
        // --- Bộ lọc Đồ SKH & Đồ Sao 3 lớp (tuyệt đối không bán nhầm!) ---

        // Ánh xạ chuẩn Option ID từ NRitem0 NRO chính (127..135, 233, 237, 241, 245, 254)
        private static string SetNameFromOptionId(int optId)
        {
            switch (optId)
            {
                case 127: return "Thiên Xin Hăng";
                case 128: return "Kirin";
                case 129: return "Songoku";
                case 130: return "Picolo";
                case 131: return "Ốc Tiêu";
                case 132: return "Pikkoro Daimao";
                case 133: return "Kakarot";
                case 134: return "Cadic";
                case 135: return "Nappa";
                case 233: return "Gohan";
                case 237: return "Nail Chiến Binh Namếc";
                case 241: return "Cadic M";
                case 245: return "Thần Vũ Trụ Kaio";
                case 254: return "Thần Hủy Diệt Champa";
                default: return "";
            }
        }

        public static bool IsSKH(Item item)
        {
            if (item == null || item.itemOption == null || item.template == null || item.template.type < 0 || item.template.type > 4) return false;
            for (int i = 0; i < item.itemOption.Length; i++)
            {
                var opt = item.itemOption[i];
                if (opt == null) continue;
                if (opt.activeCard != 0) return true;
                if (opt.optionTemplate == null) continue;
                if (!string.IsNullOrEmpty(SetNameFromOptionId(opt.optionTemplate.id))) return true;
                if (string.IsNullOrEmpty(opt.optionTemplate.name)) continue;
                string name = opt.optionTemplate.name;
                if (name.StartsWith("$") || name.StartsWith("Set ", StringComparison.OrdinalIgnoreCase) ||
                    name.IndexOf("kích hoạt", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
            return !string.IsNullOrEmpty(ExtractSKHSetName(item));
        }

        public static string ExtractSKHSetName(Item item)
        {
            if (item == null || item.itemOption == null) return "";
            // Tầng 1 (chuẩn tuyệt đối): Bắt thẳng theo Option ID chính chủ NRitem0
            for (int i = 0; i < item.itemOption.Length; i++)
            {
                var opt = item.itemOption[i];
                if (opt != null && opt.optionTemplate != null)
                {
                    string byId = SetNameFromOptionId(opt.optionTemplate.id);
                    if (!string.IsNullOrEmpty(byId)) return byId;
                }
            }
            // Tầng 2: Dòng option có chữ "Set ..."
            for (int i = 0; i < item.itemOption.Length; i++)
            {
                var opt = item.itemOption[i];
                if (opt == null) continue;
                string s = opt.getOptionString();
                if (string.IsNullOrEmpty(s)) continue;
                int idx = s.IndexOf("Set ", StringComparison.OrdinalIgnoreCase);
                if (idx >= 0)
                {
                    string sub = s.Substring(idx + 4);
                    int plusIdx = sub.IndexOf(" +");
                    if (plusIdx >= 0) sub = sub.Substring(0, plusIdx);
                    int parenIdx = sub.IndexOf('(');
                    if (parenIdx >= 0) sub = sub.Substring(0, parenIdx);
                    return NormalizeSetName(sub.Trim());
                }
            }
            // Tầng 3: Fallback dò trực tiếp tên 14 set chuẩn trong mọi dòng option
            for (int i = 0; i < item.itemOption.Length; i++)
            {
                var opt = item.itemOption[i];
                if (opt == null) continue;
                string s = opt.getOptionString();
                if (string.IsNullOrEmpty(s)) continue;
                string known = MatchKnownSetName(s);
                if (!string.IsNullOrEmpty(known)) return known;
            }
            return "";
        }

        private static string MatchKnownSetName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            string low = raw.ToLower().Trim();
            // Kiểm tra tên dài / có hậu tố trước để không match nhầm
            if (low.Contains("daimao")) return "Pikkoro Daimao";
            if (low.Contains("picolo") || low.Contains("pikkoro")) return "Picolo";
            if (low.Contains("ốc tiêu") || low.Contains("oc tieu")) return "Ốc Tiêu";
            if (low.Contains("nail")) return "Nail Chiến Binh Namếc";
            if (low.Contains("vũ trụ kaio") || low.Contains("vu tru kaio") || low.Contains("set kaio") || low == "kaio") return "Thần Vũ Trụ Kaio";
            if (low.Contains("champa")) return "Thần Hủy Diệt Champa";
            if (low.Contains("gohan")) return "Gohan";
            if (low.Contains("cađic m") || low.Contains("cadic m") || low.Contains("ca đíc m") || low.Contains("ca dic m")) return "Cadic M";
            if (low.Contains("ca đíc") || low.Contains("cađic") || low.Contains("cadic") || low.Contains("ca dic")) return "Cadic";
            if (low.Contains("kirin")) return "Kirin";
            if (low.Contains("sôngôku") || low.Contains("songoku") || low.Contains("son goku") || low.Contains("sgk")) return "Songoku";
            if (low.Contains("thên xin") || low.Contains("thiên xin") || low.Contains("thien xin") || low.Contains("then xin") || low.Contains("txh")) return "Thiên Xin Hăng";
            if (low.Contains("kakarot") || low.Contains("ca ca rot")) return "Kakarot";
            if (low.Contains("nappa")) return "Nappa";
            return "";
        }

        public static string NormalizeSetName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            string known = MatchKnownSetName(raw);
            if (!string.IsNullOrEmpty(known)) return known;
            string low = raw.ToLower().Trim();
            if (low.Contains("ốc")) return "Ốc Tiêu";
            if (low.Contains("sông")) return "Songoku";
            if (low.Contains("thiên") || low.Contains("thien") || low.Contains("thên")) return "Thiên Xin Hăng";
            if (low.Contains("kaio")) return "Thần Vũ Trụ Kaio";
            return raw.Trim();
        }

        /// <summary>
        /// Kiểm tra cả option 107 (lỗ sao pha lê) lẫn 102 (sao đã ép) — chuẩn ModItemShop!
        /// </summary>
        public static int GetStars(Item item)
        {
            if (item == null || item.itemOption == null) return 0;
            int maxStar = 0;
            for (int i = 0; i < item.itemOption.Length; i++)
            {
                var opt = item.itemOption[i];
                if (opt != null && opt.optionTemplate != null && (opt.optionTemplate.id == 107 || opt.optionTemplate.id == 102))
                {
                    if (opt.param > maxStar) maxStar = opt.param;
                }
            }
            return maxStar;
        }

        /// <summary>
        /// Tóm tắt nhanh số sao pha lê (102/107), cấp cường hóa (72), HSD và các dòng ép (HP/KI/SĐ/TNSM/HHP/HKI/PST/GST/SKH...)
        /// Chỉ chạy khi người dùng đang mở bảng Hành trang / Rương nên tốn 0% CPU lúc treo auto!
        /// </summary>
        public static void GetItemOverlayInfo(Item item, out int filledStars, out int totalStars, out int upgradeLvl, out string hsdTag, out string enchantSummary, out bool isSkh)
        {
            filledStars = 0;
            totalStars = 0;
            upgradeLvl = 0;
            hsdTag = "";
            enchantSummary = "";
            isSkh = false;
            if (item == null || item.template == null || item.itemOption == null) return;

            int firstOptId = (item.itemOption.Length > 0 && item.itemOption[0] != null && item.itemOption[0].optionTemplate != null)
                ? item.itemOption[0].optionTemplate.id : -1;
            var parts = new List<string>(4);

            for (int i = 0; i < item.itemOption.Length; i++)
            {
                var opt = item.itemOption[i];
                if (opt == null || opt.optionTemplate == null) continue;
                int oid = opt.optionTemplate.id;
                int val = opt.param;

                if (oid == 102 && val > filledStars) filledStars = val;
                else if (oid == 107 && val > totalStars) totalStars = val;
                else if (oid == 72 && val > upgradeLvl) upgradeLvl = val;
                else if ((oid == 93 || oid == 63) && val > 0 && string.IsNullOrEmpty(hsdTag)) hsdTag = val + "D";
                else if ((oid == 252 || oid == 64) && val > 0 && string.IsNullOrEmpty(hsdTag)) hsdTag = val + "H";
                else if (val > 0 && i > 0)
                {
                    // Bỏ qua nếu trùng dòng đầu tiên đã hiện bên trái
                    if (oid == firstOptId) continue;
                    string tag = null;
                    switch (oid)
                    {
                        case 77: tag = val + "% HP"; break;
                        case 103: tag = val + "% KI"; break;
                        case 50: tag = val + "% SD"; break;
                        case 101: tag = val + "% TN"; break;
                        case 100: tag = val + "% Vang"; break;
                        case 95: tag = val + "% BS"; break;
                        case 96: tag = val + "% MS"; break;
                        case 97: tag = val + "% PS"; break;
                        case 94: tag = val + "% GST"; break;
                        case 98: tag = val + "% XGC"; break;
                        case 99: tag = val + "% XGCC"; break;
                        case 108: tag = val + "% Ne"; break;
                        case 5: tag = val + "% SDCM"; break;
                        case 14: if (item.template.type != 4) tag = val + "% CM"; break;
                        case 19: tag = val + "% Quai"; break;
                        case 236: tag = val + "% MM"; break;
                    }
                    if (tag != null && parts.Count < 3) parts.Add(tag);
                }
            }

            if (item.template.type >= 0 && item.template.type <= 4 && IsSKH(item))
            {
                isSkh = true;
                string sName = ExtractSKHSetName(item);
                string skhTag = "SKH " + ShortSetLabel(string.IsNullOrEmpty(sName) ? "SKH" : sName);
                parts.Insert(0, skhTag);
            }

            if (parts.Count > 0)
            {
                enchantSummary = string.Join(", ", parts.ToArray());
            }
        }

        private static readonly Dictionary<string, int> _sellFailCounts = new Dictionary<string, int>();
        private static readonly Dictionary<string, int> _storeFailCounts = new Dictionary<string, int>();
        private static string _lastSellAttemptKey = "";
        private static string _lastStoreAttemptKey = "";

        public static string GetBagItemKey(Item item, int fallbackIdx = -1)
        {
            if (item == null || item.template == null) return "";
            int idx = item.indexUI >= 0 ? item.indexUI : fallbackIdx;
            return item.template.id + ":" + idx + ":" + GetStars(item);
        }

        public static void PruneBagAttemptCache()
        {
            var bag = global::Char.myCharz()?.arrItemBag;
            if (bag == null)
            {
                _sellFailCounts.Clear();
                _storeFailCounts.Clear();
                return;
            }
            if (_sellFailCounts.Count == 0 && _storeFailCounts.Count == 0) return;
            var activeKeys = new HashSet<string>();
            for (int i = 0; i < bag.Length; i++)
            {
                if (bag[i] != null) activeKeys.Add(GetBagItemKey(bag[i], i));
            }
            var deadSell = _sellFailCounts.Keys.Where(k => !activeKeys.Contains(k)).ToList();
            for (int i = 0; i < deadSell.Count; i++) _sellFailCounts.Remove(deadSell[i]);
            var deadStore = _storeFailCounts.Keys.Where(k => !activeKeys.Contains(k)).ToList();
            for (int i = 0; i < deadStore.Count; i++) _storeFailCounts.Remove(deadStore[i]);
        }

        public static void RecordSellAttempt(Item item, int fallbackIdx)
        {
            string key = GetBagItemKey(item, fallbackIdx);
            if (string.IsNullOrEmpty(key)) return;
            _lastSellAttemptKey = key;
            int cur;
            _sellFailCounts.TryGetValue(key, out cur);
            _sellFailCounts[key] = cur + 1;
        }

        public static void MarkLastSellRejected()
        {
            if (!string.IsNullOrEmpty(_lastSellAttemptKey))
            {
                _sellFailCounts[_lastSellAttemptKey] = 99;
            }
        }

        public static void RecordStoreAttempt(Item item, int fallbackIdx)
        {
            string key = GetBagItemKey(item, fallbackIdx);
            if (string.IsNullOrEmpty(key)) return;
            _lastStoreAttemptKey = key;
            int cur;
            _storeFailCounts.TryGetValue(key, out cur);
            _storeFailCounts[key] = cur + 1;
        }

        public static void MarkLastStoreRejected()
        {
            if (!string.IsNullOrEmpty(_lastStoreAttemptKey))
            {
                _storeFailCounts[_lastStoreAttemptKey] = 99;
            }
        }

        private static bool HasExpiryOrUnsellableOption(Item item)
        {
            if (item == null || item.itemOption == null) return false;
            for (int i = 0; i < item.itemOption.Length; i++)
            {
                var opt = item.itemOption[i];
                if (opt == null) continue;
                // Nếu optionTemplate chưa nạp xong từ server (type == -1 hoặc null) -> tuyệt đối không bán mù!
                if (opt.optionTemplate == null || opt.optionTemplate.type == -1) return true;
                int oid = opt.optionTemplate.id;
                // Trang bị có hạn sử dụng (ngày/giờ) hoặc không thể giao dịch/bán (30) server NRO không cho bán shop
                if (oid == 93 || oid == 63 || oid == 252 || oid == 64 || oid == 30) return true;
                if (!string.IsNullOrEmpty(opt.optionTemplate.name) && opt.optionTemplate.name.StartsWith("$")) return true;
            }
            return false;
        }

        public static bool IsWantedSKH(Item item)
        {
            if (!IsSKH(item)) return false;
            if (Profile.KeepAllSKH) return true;
            if (Profile.KeepSKHSets == null || Profile.KeepSKHSets.Count == 0) return true;
            string setName = ExtractSKHSetName(item);
            if (string.IsNullOrEmpty(setName)) return true;
            return Profile.KeepSKHSets.Any(s => string.Equals(s, setName, StringComparison.OrdinalIgnoreCase));
        }

        public static bool IsValuableKeepItem(Item item)
        {
            if (item == null || item.template == null || item.template.type < 0 || item.template.type > 4) return false;
            if (IsWantedSKH(item)) return true;
            int stars = GetStars(item);
            return Profile.MinKeepStars > 0 && stars >= Profile.MinKeepStars;
        }

        public static bool ShouldStoreItem(Item item, int fallbackIdx = -1)
        {
            if (!IsValuableKeepItem(item)) return false;
            string key = GetBagItemKey(item, fallbackIdx);
            int failCnt;
            if (!string.IsNullOrEmpty(key) && _storeFailCounts.TryGetValue(key, out failCnt) && failCnt >= 3) return false;
            return true;
        }

        public static bool ShouldSellItem(Item item, int fallbackIdx = -1)
        {
            if (item == null || item.template == null || item.template.type == 99) return false;
            // Bảo vệ 2 lớp: kể cả khi cất rương thất bại >= 3 lần vẫn TUYỆT ĐỐI KHÔNG BAO GIỜ bán đồ SKH/Sao cần giữ!
            if (IsValuableKeepItem(item) || ShouldStoreItem(item, fallbackIdx)) return false;
            string key = GetBagItemKey(item, fallbackIdx);
            int failCnt;
            if (!string.IsNullOrEmpty(key) && _sellFailCounts.TryGetValue(key, out failCnt) && failCnt >= 2) return false;
            if (Profile.SellItemIDs != null && Profile.SellItemIDs.Contains(item.template.id)) return true;
            if (item.template.type >= 0 && item.template.type <= 4)
            {
                // Chuẩn TrainItemFilter: không tự bán trang bị cấp cao (Thần linh/Hủy diệt/Sự kiện id >= 555) hoặc đồ có HSD/khóa
                if (item.template.id >= 555) return false;
                if (HasExpiryOrUnsellableOption(item)) return false;
                return true;
            }
            return false;
        }

        public static bool ItemMe(int itemID)
        {
            if (Profile.PickAll) return true;
            return Profile.PickItemIDs != null && Profile.PickItemIDs.Contains(itemID);
        }

        public static int CountItemsToStore()
        {
            PruneBagAttemptCache();
            int count = 0;
            var bag = global::Char.myCharz()?.arrItemBag;
            if (bag == null) return 0;
            HealPlaceholderTemplates(bag);
            for (int i = 0; i < bag.Length; i++)
                if (bag[i] != null && ShouldStoreItem(bag[i], i)) count++;
            return count;
        }

        public static int CountItemsToSell()
        {
            PruneBagAttemptCache();
            int count = 0;
            var bag = global::Char.myCharz()?.arrItemBag;
            if (bag == null) return 0;
            HealPlaceholderTemplates(bag);
            for (int i = 0; i < bag.Length; i++)
                if (bag[i] != null && ShouldSellItem(bag[i], i)) count++;
            return count;
        }

        public static int GetBagFree()
        {
            int free = 0;
            var bag = global::Char.myCharz()?.arrItemBag;
            if (bag == null) return 0;
            for (int i = 0; i < bag.Length; i++)
                if (bag[i] == null) free++;
            return free;
        }

        public static bool IsBoxFull()
        {
            var box = global::Char.myCharz()?.arrItemBox;
            if (box == null || box.Length == 0) return false;
            for (int i = 0; i < box.Length; i++)
                if (box[i] == null) return false;
            return true;
        }

        public static int GetBagUsed()
        {
            int n = 0;
            var bag = global::Char.myCharz()?.arrItemBag;
            if (bag == null) return 0;
            for (int i = 0; i < bag.Length; i++) if (bag[i] != null) n++;
            return n;
        }

        public static int GetBoxUsed()
        {
            int n = 0;
            var box = global::Char.myCharz()?.arrItemBox;
            if (box == null) return 0;
            for (int i = 0; i < box.Length; i++) if (box[i] != null) n++;
            return n;
        }

        public static int GetBoxMax() => (global::Char.myCharz() != null && global::Char.myCharz().arrItemBox != null && global::Char.myCharz().arrItemBox.Length > 0) ? global::Char.myCharz().arrItemBox.Length : 20;
        public static int MyHome() => (global::Char.myCharz() != null ? global::Char.myCharz().cgender : 0) + 21;
        public static int MySpaceStation() => (global::Char.myCharz() != null ? global::Char.myCharz().cgender : 0) + 24;

        public static int CountOtherPlayersInZone()
        {
            var me = global::Char.myCharz();
            int n = 0;
            if (GameScr.vCharInMap == null) return 0;
            for (int i = 0; i < GameScr.vCharInMap.size(); i++)
            {
                global::Char ch = (global::Char)GameScr.vCharInMap.elementAt(i);
                if (ch != null && ch != me && ch.charID > 0 && ch.cHP > 0 &&
                    !string.IsNullOrEmpty(ch.cName) && !ch.cName.StartsWith("$") && !ch.cName.StartsWith("#"))
                {
                    n++;
                }
            }
            return n;
        }

        public static int GetCurrentZonePlayers()
        {
            return CountOtherPlayersInZone() + 1;
        }

        public static int GetCurrentZoneMax()
        {
            var scr = GameScr.gI();
            if (scr != null && scr.maxPlayer != null && TileMap.zoneID >= 0 && TileMap.zoneID < scr.maxPlayer.Length && scr.maxPlayer[TileMap.zoneID] > 0)
                return scr.maxPlayer[TileMap.zoneID];
            return 15;
        }

        public static Npc FindNpcByNameOrId(short fallbackId, params string[] keywords)
        {
            if (GameScr.vNpc != null && keywords != null && keywords.Length > 0)
            {
                for (int i = 0; i < GameScr.vNpc.size(); i++)
                {
                    Npc n = (Npc)GameScr.vNpc.elementAt(i);
                    if (n == null || n.template == null || string.IsNullOrEmpty(n.template.name)) continue;
                    string low = n.template.name.ToLower();
                    for (int k = 0; k < keywords.Length; k++)
                    {
                        if (low.Contains(keywords[k])) return n;
                    }
                }
            }
            return GameScr.findNPCInMap(fallbackId);
        }
    }
}
