using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using AssemblyCSharp.Mod.Xmap;
using UnityEngine;
using static AssemblyCSharp.Mod.LoadData;

namespace AssemblyCSharp.Mod
{
    // Phím tắt nóng, nhận thông báo chat và theo dõi hạn Mầm SKH.
    public static partial class GameEvents
    {
        public static void HotKeys()
        {
            Pk9rXmap.HotKeys();
            if (GameCanvas.keyAsciiPress == 'b')
            {
                Profile.BlackScreenVPS = !Profile.BlackScreenVPS;
            }
            else if (GameCanvas.keyAsciiPress == 'm')
            {
                Profile.ShowMobGraphics = !Profile.ShowMobGraphics;
                if (GameScr.info1 != null) GameScr.info1.addInfo(Profile.ShowMobGraphics ? "Đã HIỆN hình ảnh quái" : "Đã ẨN hình ảnh quái (siêu nhẹ)", 0);
            }
            else if (GameCanvas.keyAsciiPress == 'n')
            {
                Profile.ShowCharGraphics = !Profile.ShowCharGraphics;
                if (GameScr.info1 != null) GameScr.info1.addInfo(Profile.ShowCharGraphics ? "Đã HIỆN nhân vật & phụ kiện" : "Đã ẨN nhân vật & phụ kiện (nhẹ VPS)", 0);
            }
            else if (GameCanvas.keyAsciiPress == 'g')
            {
                Profile.HorizontalInventory = !Profile.HorizontalInventory;
                if (GameCanvas.panel != null) GameCanvas.panel.RefreshInventoryLayout();
                if (GameCanvas.panel2 != null) GameCanvas.panel2.RefreshInventoryLayout();
                if (GameScr.info1 != null) GameScr.info1.addInfo(Profile.HorizontalInventory ? "Hành trang: NGANG (lưới 5 cột)" : "Hành trang: DỌC (chi tiết)", 0);
            }
            else if (GameCanvas.keyAsciiPress == 'k')
            {
                Profile.FastAttackNoAnim = !Profile.FastAttackNoAnim;
                if (Profile.FastAttackNoAnim) Attack.stopAutoAttack();
                if (GameScr.info1 != null) GameScr.info1.addInfo(Profile.FastAttackNoAnim ? "Đã BẬT đánh quái xóa anim" : "Đã TẮT đánh quái xóa anim", 0);
            }
            else if (GameCanvas.keyAsciiPress == 'p')
            {
                AutoGame.isPaused = !AutoGame.isPaused;
                if (AutoGame.isPaused)
                {
                    PickMob.IsTanSat = false;
                    PickMob.IsAutoPickItems = false;
                    if (Pk9rXmap.IsXmapRunning) XmapController.FinishXmap();
                    AutoGame.SetState("PAUSED", "Tạm dừng bằng phím P");
                }
                else
                {
                    AutoGame.isBoxDoneStop = false;
                    AutoGame.ResetNoExpTimer();
                }
            }
        }

        public static void InfoMe(string text)
        {
            if (string.IsNullOrEmpty(text)) return;

            CheckServerMaintenanceText(text, false);
            AutoGame.OnServerShopMessage(text);

            // Bắt thời hạn tìm set kích hoạt từ thông báo server
            string low = text.ToLower();
            if (PickMob.IsTanSat && (low.Contains("tiềm năng") || low.Contains("potential") || low.Contains("giới hạn sức mạnh")))
            {
                AutoGame.RecordExpHit();
            }
            if (low.Contains("kích hoạt") || low.Contains("kich hoat"))
            {
                ParseSetDeadline(text);
            }

            if (text.Contains("ít nhất 1 ô trống") || text.Contains("trang đã đầy") || low.Contains("hành trang đã đầy") || low.Contains("hanh trang da day"))
            {
                if (Profile.AutoStoreHouse && CountItemsToStore() > 0 && !IsBoxFull()) AutoGame.isStoreMode = true;
                else if (Profile.AutoSellTrash && CountItemsToSell() > 0) AutoGame.isSellMode = true;
            }

            if (low.Contains("không thể bán") || low.Contains("khong the ban"))
            {
                MarkLastSellRejected();
            }
            else if (AutoGame.isStoreMode && (low.Contains("rương đã đầy") || low.Contains("ruong da day") ||
                low.Contains("rương đồ đã đầy") || low.Contains("ruong do da day") ||
                low.Contains("rương không còn") || low.Contains("ruong khong con")))
            {
                AutoGame.OnServerBoxFullNotice();
            }
            else if (AutoGame.isStoreMode && (low.Contains("không thể cất") || low.Contains("khong the cat")))
            {
                MarkLastStoreRejected();
            }

            // Tự xác minh kết quả nhận/đeo Danh hiệu từ thông báo server (chống lặp vô tận ở Santa!)
            if (low.Contains("danh hiệu đang được sử dụng") || low.Contains("danh hieu dang duoc su dung"))
            {
                AutoGame.OnTitleAlreadyActiveFromServer();
            }
            else if (AutoGame.isGetTitle && AutoGame.IsWaitingTitleBuyResult() &&
                (low.Contains("sử dụng danh hiệu") || low.Contains("su dung danh hieu") ||
                 low.Contains("nhận danh hiệu") || low.Contains("nhan danh hieu") ||
                 low.Contains("đã chọn danh hiệu") || low.Contains("da chon danh hieu") ||
                 low.Contains("mua thành công") || low.Contains("mua thanh cong") ||
                 low.Contains("bạn đã mua") || low.Contains("ban da mua")))
            {
                AutoGame.OnTitleActivatedFromServer();
            }

            Pk9rXmap.Info(text);
        }

        private static void ParseSetDeadline(string text)
        {
            try
            {
                Match m = DeadlineRegex.Match(text);
                if (!m.Success) return;
                int y = int.Parse(m.Groups[1].Value);
                int mo = int.Parse(m.Groups[2].Value);
                int d = int.Parse(m.Groups[3].Value);
                int h = int.Parse(m.Groups[4].Value);
                int mi = int.Parse(m.Groups[5].Value);
                int s = m.Groups[6].Success ? int.Parse(m.Groups[6].Value) : 0;
                DateTime dt = new DateTime(y, mo, d, h, mi, s, DateTimeKind.Local);
                _setDeadlineMs = (long)(dt.ToUniversalTime() - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds;
            }
            catch { }
        }

        public static bool IsConMam()
        {
            return GameScr.isNewMember == 1;
        }

        public static string GetMamRemain()
        {
            if (_setDeadlineMs > 0)
            {
                long remain = _setDeadlineMs - mSystem.currentTimeMillis();
                if (remain <= 0) return "hết hạn";
                long hours = remain / 3600000L;
                long days = hours / 24L;
                long remH = hours % 24L;
                if (days > 0) return days + "n " + remH + "g";
                if (hours > 0) return remH + "g " + ((remain / 60000L) % 60L) + "p";
                return (remain / 60000L) + "p";
            }
            int dBag = FindMamHsdDays();
            return dBag > 0 ? (dBag + " ngày") : "";
        }

        private static int FindMamHsdDays()
        {
            var c = global::Char.myCharz();
            if (c == null) return -1;
            int d = ScanMamDays(c.arrItemBody);
            if (d < 0) d = ScanMamDays(c.arrItemBag);
            if (d < 0) d = ScanMamDays(c.arrItemBox);
            return d;
        }

        private static int ScanMamDays(Item[] arr)
        {
            if (arr == null) return -1;
            for (int i = 0; i < arr.Length; i++)
            {
                Item it = arr[i];
                if (it == null || it.template == null || string.IsNullOrEmpty(it.template.name)) continue;
                string nameLow = it.template.name.ToLower();
                if (!nameLow.Contains("mầm") && !nameLow.Contains("mam")) continue;
                if (it.itemOption == null) continue;
                for (int j = 0; j < it.itemOption.Length; j++)
                {
                    var opt = it.itemOption[j];
                    if (opt != null && opt.optionTemplate != null && opt.optionTemplate.name != null &&
                        opt.optionTemplate.name.ToLower().Contains("sử dụng") && opt.param >= 1)
                    {
                        return opt.param;
                    }
                }
            }
            return -1;
        }
    }
}
