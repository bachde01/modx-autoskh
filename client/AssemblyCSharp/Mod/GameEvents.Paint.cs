using System;
using System.Collections.Generic;
using System.Linq;
using AssemblyCSharp.Mod.Xmap;
using UnityEngine;
using static AssemblyCSharp.Mod.LoadData;

namespace AssemblyCSharp.Mod
{
    // Cache thông số HUD, vẽ màn đen VPS và lớp Paint hiển thị trên game.
    public static partial class GameEvents
    {
        private static string ShortSetLabel(string canonical)
        {
            if (canonical == "Songoku") return "SGK";
            if (canonical == "Kirin") return "Kirin";
            if (canonical == "Thiên Xin Hăng") return "TXH";
            if (canonical == "Thần Vũ Trụ Kaio") return "Kaio";
            if (canonical == "Ốc Tiêu") return "OcTieu";
            if (canonical == "Pikkoro Daimao") return "Daimao";
            if (canonical == "Picolo") return "Picolo";
            if (canonical == "Nail Chiến Binh Namếc") return "Nail";
            if (canonical == "Kakarot") return "Kakarot";
            if (canonical == "Cadic M") return "CadicM";
            if (canonical == "Cadic") return "Cadic";
            if (canonical == "Nappa") return "Nappa";
            if (canonical == "Gohan") return "Gohan";
            if (canonical == "Thần Hủy Diệt Champa") return "Champa";
            return canonical;
        }

        private static string BuildLuckDetailString(int pk, int dh, int gohan, int co)
        {
            var parts = new List<string>();
            parts.Add("PK:" + pk + "%");
            parts.Add("DH:" + dh + "%");
            if (gohan > 0) parts.Add("Gohan:" + gohan + "%");
            if (co > 0) parts.Add("Co:" + co + "%");
            return string.Join(" ", parts.ToArray());
        }

        private static string ShortTitleLabel(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "Chua co";
            string low = raw.ToLower();
            if (low.Contains("tay nhanh")) return "Tay nhanh";
            if (low.Contains("fan cứng") || low.Contains("fan cung")) return "Fan cung";
            return raw.Length > 14 ? raw.Substring(0, 14) : raw;
        }

        private static void RebuildPaintCacheIfNeeded()
        {
            long now = mSystem.currentTimeMillis();
            if (now - _lastPaintCacheAt < 1200) return;
            _lastPaintCacheAt = now;

            int pk, dh, gohan, co;
            string tName, tRem;
            ComputeLuckAndTitle(out pk, out dh, out gohan, out co, out tName, out tRem);
            _cachedTotalLuck = pk + dh + gohan + co;
            _cachedLuckDetail = BuildLuckDetailString(pk, dh, gohan, co);
            _cachedTitleName = tName;
            _cachedTitleRemain = tRem;

            _cachedSKHLines.Clear();
            var c = global::Char.myCharz();
            if (c == null) return;

            var orderedSets = new List<string>();
            var countsBySet = new Dictionary<string, int[]>();

            // Luôn hiện đủ 4 bộ SKH theo hành tinh + 2 bộ dùng chung (Gohan, Champa) ở dạng 0-0-0-0-0
            string[] planetSets;
            if (c.cgender == 1)
                planetSets = new string[] { "Ốc Tiêu", "Pikkoro Daimao", "Picolo", "Nail Chiến Binh Namếc", "Gohan", "Thần Hủy Diệt Champa" };
            else if (c.cgender == 2)
                planetSets = new string[] { "Kakarot", "Cadic M", "Cadic", "Nappa", "Gohan", "Thần Hủy Diệt Champa" };
            else
                planetSets = new string[] { "Songoku", "Kirin", "Thiên Xin Hăng", "Thần Vũ Trụ Kaio", "Gohan", "Thần Hủy Diệt Champa" };

            for (int i = 0; i < planetSets.Length; i++)
            {
                orderedSets.Add(planetSets[i]);
                countsBySet[planetSets[i]] = new int[5];
            }

            ScanPaintArray(c.arrItemBox, orderedSets, countsBySet);
            ScanPaintArray(c.arrItemBag, orderedSets, countsBySet);

            int totalSkh = 0;
            for (int i = 0; i < orderedSets.Count; i++)
            {
                string setKey = orderedSets[i];
                int[] arr = countsBySet[setKey];
                int sum = arr[0] + arr[1] + arr[2] + arr[3] + arr[4];
                totalSkh += sum;
                bool fullSet = arr[0] > 0 && arr[1] > 0 && arr[2] > 0 && arr[3] > 0 && arr[4] > 0;
                string code = arr[0] + "-" + arr[1] + "-" + arr[2] + "-" + arr[3] + "-" + arr[4];
                _cachedSKHLines.Add(new SKHHudLine
                {
                    Text = ShortSetLabel(setKey) + ": " + code,
                    HasAny = sum > 0,
                    Total = sum,
                    IsFullSet = fullSet
                });
            }
            _cachedTotalSKH = totalSkh;
            _cachedCloverBag = CountCloverInArray(c.arrItemBag);
            _cachedCloverBox = CountCloverInArray(c.arrItemBox);
            RefreshPrivateTicketCache(c.arrItemBag);
        }

        private static int CountCloverInArray(Item[] arr)
        {
            if (arr == null) return 0;
            int total = 0;
            for (int i = 0; i < arr.Length; i++)
            {
                Item it = arr[i];
                if (it == null || it.template == null) continue;
                if (it.template.id == ID_ITEM_COBONLA ||
                    (!string.IsNullOrEmpty(it.template.name) && it.template.name.ToLower().Contains("cỏ bốn lá")))
                {
                    total += System.Math.Max(1, it.quantity);
                }
            }
            return total;
        }

        private static void RefreshPrivateTicketCache(Item[] bag)
        {
            _cachedTicketIcon = 0;
            _cachedTicketText = "";
            if (bag == null) return;
            for (int i = 0; i < bag.Length; i++)
            {
                Item it = bag[i];
                if (it == null || it.template == null) continue;
                bool isTicket = it.template.id == 1825 ||
                    (!string.IsNullOrEmpty(it.template.name) && it.template.name.ToLower().Contains("vé riêng tư"));
                if (!isTicket) continue;

                _cachedTicketIcon = it.template.iconID > 0 ? it.template.iconID : ID_ICON_ITEM_VE_RIENG_TU;
                int totalMin = 0;
                bool foundTime = false;
                if (it.itemOption != null)
                {
                    for (int j = 0; j < it.itemOption.Length; j++)
                    {
                        var opt = it.itemOption[j];
                        if (opt == null || opt.optionTemplate == null) continue;
                        int oid = opt.optionTemplate.id;
                        int val = opt.param;
                        if (oid == 63 || oid == 93) { totalMin += System.Math.Max(0, val) * 1440; foundTime = true; }
                        else if (oid == 64 || oid == 252) { totalMin += System.Math.Max(0, val) * 60; foundTime = true; }
                        else if (oid == 65 || oid == 9 || oid == 1) { totalMin += System.Math.Max(0, val); foundTime = true; }
                    }
                }
                if (foundTime)
                {
                    int d = totalMin / 1440;
                    int h = (totalMin % 1440) / 60;
                    int m = totalMin % 60;
                    _cachedTicketText = d + "n " + h + "g " + m + "p";
                }
                else
                {
                    _cachedTicketText = "0n 0g 0p";
                }
                return;
            }
        }

        public static void PaintPrivateTicketBuff(mGraphics g, int x, int y)
        {
            try
            {
                if (_cachedTicketIcon <= 0) return;
                // Tránh vẽ trùng nếu game gốc đã đẩy Vé riêng tư vào Char.vItemTime
                if (ItemTime.isExistItem(_cachedTicketIcon) || ItemTime.isExistItem(ID_ICON_ITEM_VE_RIENG_TU)) return;
                SmallImage.drawSmallImage(g, _cachedTicketIcon, x, y, 0, 3);
                mFont txtFont = (_cachedTicketText == "0n 0g 0p") ? mFont.tahoma_7b_yellow : mFont.tahoma_7b_white;
                txtFont.drawString(g, _cachedTicketText, 3, y + 12, mFont.LEFT, mFont.tahoma_7b_dark);
            }
            catch { }
        }

        private static void ScanPaintArray(Item[] arr, List<string> orderedSets, Dictionary<string, int[]> countsBySet)
        {
            if (arr == null) return;
            for (int i = 0; i < arr.Length; i++)
            {
                Item it = arr[i];
                if (it == null || it.template == null || it.template.type < 0 || it.template.type > 4 || !IsSKH(it)) continue;
                string setName = ExtractSKHSetName(it);
                if (string.IsNullOrEmpty(setName)) setName = "SKH";
                if (!countsBySet.ContainsKey(setName))
                {
                    orderedSets.Add(setName);
                    countsBySet[setName] = new int[5];
                }
                countsBySet[setName][it.template.type]++;
            }
        }

        public static bool PaintBlackScreenIfEnabled(mGraphics g)
        {
            if (!Profile.BlackScreenVPS) return false;
            g.reset();
            g.setColor(0x0E1118);
            g.fillRect(0, 0, GameCanvas.w, GameCanvas.h);
            Paint(g);
            return true;
        }

        public static void Paint(mGraphics g)
        {
            try
            {
                RebuildPaintCacheIfNeeded();

                // Góc trên bên phải: thống kê tổng % May Mắn + hạn Danh hiệu + IP & Phím tắt xếp từng dòng
                int rx = GameCanvas.w - 5;
                string luckHead = "May Man: +" + _cachedTotalLuck + "%";
                mFont luckFont = _cachedTotalLuck > 0 ? mFont.tahoma_7b_green2 : mFont.tahoma_7b_yellow;
                luckFont.drawString(g, luckHead, rx, 4, mFont.RIGHT);
                mFont.tahoma_7b_white.drawString(g, _cachedLuckDetail, rx, 14, mFont.RIGHT);
                string dhTxt = string.IsNullOrEmpty(_cachedTitleName)
                    ? "DH: Chua co"
                    : ("DH: " + ShortTitleLabel(_cachedTitleName) + (string.IsNullOrEmpty(_cachedTitleRemain) ? "" : " (" + _cachedTitleRemain + ")"));
                mFont dhFont = string.IsNullOrEmpty(_cachedTitleName) ? mFont.tahoma_7b_white : mFont.tahoma_7b_yellow;
                dhFont.drawString(g, dhTxt, rx, 24, mFont.RIGHT);

                // IP Proxy + Các lệnh phím tắt chuyển sang góc phải, xếp gọn từng dòng
                int ry = 37;
                string netTxt = Account.privacyMode ? "IP: ***" : ("IP: " + (string.IsNullOrEmpty(IpConnect) ? "Home" : IpConnect));
                mFont.tahoma_7b_red.drawString(g, netTxt, rx, ry, mFont.RIGHT); ry += 10;
                mFont.tahoma_7b_white.drawString(g, Profile.BlackScreenVPS ? "B: Tat den" : "B: Man den", rx, ry, mFont.RIGHT, mFont.tahoma_7b_dark); ry += 10;
                mFont.tahoma_7b_white.drawString(g, Profile.ShowMobGraphics ? "M: An quai" : "M: Hien quai", rx, ry, mFont.RIGHT, mFont.tahoma_7b_dark); ry += 10;
                mFont.tahoma_7b_white.drawString(g, Profile.ShowCharGraphics ? "N: An NV" : "N: Hien NV", rx, ry, mFont.RIGHT, mFont.tahoma_7b_dark); ry += 10;
                mFont.tahoma_7b_white.drawString(g, Profile.HorizontalInventory ? "G: Tui Doc" : "G: Tui Ngang", rx, ry, mFont.RIGHT, mFont.tahoma_7b_dark); ry += 10;
                mFont.tahoma_7b_white.drawString(g, Profile.FastAttackNoAnim ? "K: Xoa anim" : "K: Danh thuong", rx, ry, mFont.RIGHT, mFont.tahoma_7b_dark); ry += 10;
                mFont.tahoma_7b_white.drawString(g, AutoGame.isPaused ? "P: Tiep tuc" : "P: Tam dung", rx, ry, mFont.RIGHT, mFont.tahoma_7b_dark);

                // Góc trên bên trái: tự co gọn theo pixel để KHÔNG BAO GIỜ đè lên cột May Mắn bên phải
                string mamTxt = IsConMam() ? ("Mam" + (string.IsNullOrEmpty(GetMamRemain()) ? "" : ":" + GetMamRemain())) : "HetMam";
                string tdltTxt = IsTDLTActive() ? "TDLT" : "NoTDLT";
                string head = NetProfileMap.HudFullPrefix() + " | " + AutoGame.fsmState + " | K" + TileMap.zoneID + " | " + tdltTxt + " | " + mamTxt;
                int maxHeadW = GameCanvas.w - luckFont.getWidth(luckHead) - 16;
                if (mFont.tahoma_7b_yellow.getWidth(head) > maxHeadW && maxHeadW > 80)
                {
                    head = NetProfileMap.HudShortPrefix() + " | " + AutoGame.fsmState + " | K" + TileMap.zoneID + " | " + tdltTxt + " | " + mamTxt;
                }
                if (mFont.tahoma_7b_yellow.getWidth(head) > maxHeadW && maxHeadW > 80)
                {
                    head = NetProfileMap.HudShortPrefix() + " | " + AutoGame.fsmState + " | K" + TileMap.zoneID;
                }
                mFont.tahoma_7b_yellow.drawString(g, head, 6, 4, 0);

                string bagBoxTxt = "T:" + GetBagUsed() + " R:" + GetBoxUsed() + "/" + GetBoxMax();
                string stTxt = AutoGame.isStatus ?? "";
                int maxLine2W = GameCanvas.w - mFont.tahoma_7b_white.getWidth(_cachedLuckDetail) - 16;
                string line2 = stTxt + " | " + bagBoxTxt;
                if (mFont.tahoma_7b_white.getWidth(line2) > maxLine2W && maxLine2W > 60)
                {
                    int availStW = maxLine2W - mFont.tahoma_7b_white.getWidth(".. | " + bagBoxTxt);
                    if (availStW > 24 && stTxt.Length > 4)
                    {
                        int keep = stTxt.Length;
                        while (keep > 3 && mFont.tahoma_7b_white.getWidth(stTxt.Substring(0, keep)) > availStW) keep--;
                        line2 = stTxt.Substring(0, keep) + ".. | " + bagBoxTxt;
                    }
                    else
                    {
                        line2 = bagBoxTxt;
                    }
                }
                mFont.tahoma_7b_white.drawString(g, line2, 6, 14, 0);

                int y = 25;
                if (_cachedSKHLines.Count > 0)
                {
                    mFont.tahoma_7b_yellow.drawString(g, "SKH (Ao-Quan-Gang-Giay-Rd):", 6, y, 0);
                    y += 10;
                    int flashPhase = (GameCanvas.gameTick / 4) % 4;
                    for (int i = 0; i < _cachedSKHLines.Count && i < 8; i++)
                    {
                        var line = _cachedSKHLines[i];
                        if (line.Total >= 5)
                        {
                            // Hiệu ứng nhấp nháy kiểu trúng số / nổ set cho các bộ đã đạt >= 5 món
                            mFont mainF;
                            mFont borderF;
                            string suffix = line.IsFullSet ? " [5/5]!!" : " !!";
                            string disp = (flashPhase % 2 == 0) ? ("* " + line.Text + suffix) : (line.Text + suffix);
                            switch (flashPhase)
                            {
                                case 0: mainF = mFont.tahoma_7b_yellow; borderF = mFont.tahoma_7b_red; break;
                                case 1: mainF = mFont.tahoma_7b_red; borderF = mFont.tahoma_7b_yellow; break;
                                case 2: mainF = mFont.tahoma_7b_green2; borderF = mFont.tahoma_7b_dark; break;
                                default: mainF = mFont.tahoma_7b_white; borderF = mFont.tahoma_7b_red; break;
                            }
                            mainF.drawString(g, disp, 8, y, 0, borderF);
                        }
                        else
                        {
                            mFont font = line.HasAny ? mFont.tahoma_7b_green2 : mFont.tahoma_7b_white;
                            font.drawString(g, line.Text, 10, y, 0);
                        }
                        y += 10;
                    }
                    mFont.tahoma_7b_yellow.drawString(g, "Tong: " + _cachedTotalSKH + " mon", 6, y + 1, 0, mFont.tahoma_7b_dark);
                }

                // Thanh đáy: Vàng, Ngọc xanh, Ngọc hồng, số lượng Cỏ 4 lá còn lại (Rương / Hành trang)
                var me = global::Char.myCharz();
                if (me != null)
                {
                    int by = GameCanvas.h - 12;
                    int iconY = GameCanvas.h - 7;
                    int bx = 6;

                    string goldStr = !string.IsNullOrEmpty(me.xuStr) ? me.xuStr : mSystem.numberTostring(me.xu);
                    if (Panel.imgXu != null)
                    {
                        g.drawImage(Panel.imgXu, bx + 5, iconY, 3);
                        bx += 13;
                    }
                    else
                    {
                        goldStr = "V:" + goldStr;
                    }
                    mFont.tahoma_7b_yellow.drawString(g, goldStr, bx, by, 0, mFont.tahoma_7b_dark);
                    bx += mFont.tahoma_7b_yellow.getWidth(goldStr) + 9;

                    string gemStr = mSystem.numberTostring(me.luong);
                    if (Panel.imgLuong != null)
                    {
                        g.drawImage(Panel.imgLuong, bx + 5, iconY, 3);
                        bx += 13;
                    }
                    else
                    {
                        gemStr = "NX:" + gemStr;
                    }
                    mFont.tahoma_7b_green2.drawString(g, gemStr, bx, by, 0, mFont.tahoma_7b_dark);
                    bx += mFont.tahoma_7b_green2.getWidth(gemStr) + 9;

                    string pinkStr = mSystem.numberTostring(me.luongKhoa);
                    if (Panel.imgLuongKhoa != null)
                    {
                        g.drawImage(Panel.imgLuongKhoa, bx + 5, iconY, 3);
                        bx += 13;
                    }
                    else
                    {
                        pinkStr = "NH:" + pinkStr;
                    }
                    mFont.tahoma_7b_red.drawString(g, pinkStr, bx, by, 0, mFont.tahoma_7b_dark);
                    bx += mFont.tahoma_7b_red.getWidth(pinkStr) + 9;

                    string cloverStr;
                    if (_cachedCloverBox > 0 && _cachedCloverBag > 0)
                        cloverStr = "Co: " + _cachedCloverBox + "R+" + _cachedCloverBag + "T";
                    else if (_cachedCloverBox > 0)
                        cloverStr = "Co(R): " + _cachedCloverBox;
                    else
                        cloverStr = "Co: " + _cachedCloverBag;
                    mFont.tahoma_7b_green2.drawString(g, cloverStr, bx, by, 0, mFont.tahoma_7b_dark);
                }
            }
            catch { }
        }
    }
}
