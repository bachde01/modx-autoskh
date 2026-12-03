using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using AssemblyCSharp.Mod.Xmap;
using UnityEngine;
using static AssemblyCSharp.Mod.LoadData;

namespace AssemblyCSharp.Mod
{
    /// <summary>
    /// Sự kiện game, bộ lọc SKH/Sao 3 lớp (activeCard + 102/107), theo dõi Mầm SKH & % May Mắn,
    /// Paint cached siêu nhẹ + Màn đen VPS và Telemetry NDJSON.
    /// </summary>
    public static partial class GameEvents
    {
        public static FarmProfile Profile = new FarmProfile();
        public static string IpConnect = "";

        public const short ID_ICON_ITEM_TDLT = 4387;
        public const short ID_ICON_ITEM_COBONLA = 13618;
        public const short ID_ICON_ITEM_VE_RIENG_TU = 13948;
        public const int ID_ITEM_COBONLA = 1635;
        public const int ID_ITEM_LOA_LVT = 1653;
        public const int ID_ITEM_TITLE_FAST_HAND = 1673;
        public const int PART_TITLE_FAST_HAND = 254;

        private static long _setDeadlineMs = 0;
        private static readonly Regex DeadlineRegex = new Regex(@"(\d{4})/(\d{1,2})/(\d{1,2})[^0-9]+(\d{1,2}):(\d{2})(?::(\d{2}))?");
        private static readonly Regex MaintRemainRegex = new Regex(@"(?:sau|còn|con|trong)\s*(\d+)\s*(giờ|gio|h\b|phút|phut|p\b|giây|giay|s\b)", RegexOptions.IgnoreCase);
        private static readonly Regex MaintAnyTimeRegex = new Regex(@"(\d+)\s*(giờ|gio|h\b|phút|phut|p\b|giây|giay|s\b)", RegexOptions.IgnoreCase);
        private static string _lastMaintNoticeText = "";
        private static long _lastMaintNoticeAt = 0;
        private static long _lastMaintTriggerAt = 0;

        private static long _lastTelemetryAt = 0;
        private static string _lastTelemetrySig = "";
        private static long _lastPaintCacheAt = 0;
        private static long _lastFsmTickAt = 0;
        private static int _appliedFps = -1;
        private static int _cachedTotalLuck = 0;
        private static string _cachedLuckDetail = "PK:0% DH:0%";
        private static string _cachedTitleName = "";
        private static string _cachedTitleRemain = "";
        private static long _titleExpiryMs = 0;
        private static int _activeTitleId = 0;
        private static int _activeTitleLuck = 0;
        private static string _activeTitleName = "";
        private static int _shopTitleLuck = 20;
        private static long _shopTitleExpiryMs = 0;
        private static int _serverDanhHieuEffId = 0;
        private static int _cachedTotalSKH = 0;
        private static int _cachedCloverBag = 0;
        private static int _cachedCloverBox = 0;
        private static int _cachedTicketIcon = 0;
        private static string _cachedTicketText = "";
        private struct SKHHudLine
        {
            public string Text;
            public bool HasAny;
            public int Total;
            public bool IsFullSet;
        }
        private static readonly List<SKHHudLine> _cachedSKHLines = new List<SKHHudLine>();
        private static bool _appliedInitialProfile = false;

        // Trạng thái tự đăng nhập lại & chặn spam khi sai mật khẩu / khóa tài khoản
        private static bool _fatalLoginBlock = false;
        private static bool _hasLoggedInOnce = false;
        private static bool _waitingConnectForLogin = false;
        private static long _connectWaitStartAt = 0;
        private static long _splashStuckSince = 0;
        private static long _nextReloginAt = 0;
        private static int _reloginAttempts = 0;
        private static bool _wasInGame = false;
        private static long _lastDisconnectedAt = 0;
        private static long _loginPacketSentAt = 0;
        private static long _lastGlobalTickAt = 0;
        private static long _lastLoginHbAt = 0;
        private static long _lastMemTrimAt = 0;
        private static long _lastUseTdltAt = 0;
        private static long _lastUseCloverAt = 0;
        private static long _clientInputOpenedAt = 0;
        private static string _lastDialogStatus = "";
        private static long _stopReadStuckSince = 0;
        private static long _changingMapStuckSince = 0;
        private static long _changeZoneStuckSince = 0;
        private static long _loadingMapStuckSince = 0;
        private static long _infoLockStuckSince = 0;
        private static long _teleportStuckSince = 0;
        private static long _resetPointStuckSince = 0;

        public static bool IsFatalLoginBlocked => _fatalLoginBlock;

        internal static void UnstickMapAndNetworkFlags(long now, bool inGameNow)
        {
            if (Controller.isStopReadMessage)
            {
                if (_stopReadStuckSince == 0) _stopReadStuckSince = now;
                else if (now - _stopReadStuckSince >= 2500L)
                {
                    Controller.isStopReadMessage = false;
                    GameScr.lockTick = 0;
                    _stopReadStuckSince = 0;
                }
            }
            else _stopReadStuckSince = 0;

            if (global::Char.ischangingMap)
            {
                if (_changingMapStuckSince == 0) _changingMapStuckSince = now;
                else if (now - _changingMapStuckSince >= 4500L)
                {
                    global::Char.ischangingMap = false;
                    _changingMapStuckSince = 0;
                }
            }
            else _changingMapStuckSince = 0;

            if (GameScr.isChangeZone)
            {
                if (_changeZoneStuckSince == 0) _changeZoneStuckSince = now;
                else if (now - _changeZoneStuckSince >= 4500L)
                {
                    GameScr.isChangeZone = false;
                    _changeZoneStuckSince = 0;
                }
            }
            else _changeZoneStuckSince = 0;

            if (inGameNow && global::Char.isLoadingMap)
            {
                if (_loadingMapStuckSince == 0) _loadingMapStuckSince = now;
                else if (now - _loadingMapStuckSince >= 7500L)
                {
                    global::Char.isLoadingMap = false;
                    InfoDlg.hide();
                    _loadingMapStuckSince = 0;
                }
            }
            else _loadingMapStuckSince = 0;

            if (InfoDlg.isLock)
            {
                if (_infoLockStuckSince == 0) _infoLockStuckSince = now;
                else if (now - _infoLockStuckSince >= 5500L)
                {
                    InfoDlg.hide();
                    _infoLockStuckSince = 0;
                }
            }
            else _infoLockStuckSince = 0;

            var mc = global::Char.myCharz();
            if (mc != null && (mc.isTeleport || mc.telePortSkill))
            {
                if (_teleportStuckSince == 0) _teleportStuckSince = now;
                else if (now - _teleportStuckSince >= 3500L)
                {
                    mc.isTeleport = false;
                    mc.telePortSkill = false;
                    Controller.isStopReadMessage = false;
                    GameScr.lockTick = 0;
                    _teleportStuckSince = 0;
                }
            }
            else _teleportStuckSince = 0;

            if (mc != null && mc.statusMe == 16)
            {
                if (_resetPointStuckSince == 0) _resetPointStuckSince = now;
                else if (now - _resetPointStuckSince >= 2500L)
                {
                    mc.statusMe = 1;
                    global::Char.ischangingMap = false;
                    global::Char.isLockKey = false;
                    _resetPointStuckSince = 0;
                }
            }
            else _resetPointStuckSince = 0;
        }

        public static void TriggerMemoryTrim()
        {
            try
            {
                _lastMemTrimAt = mSystem.currentTimeMillis();
                Resources.UnloadUnusedAssets();
                GC.Collect();
            }
            catch { }
        }

        private static void DismissBlockingInGamePopups()
        {
            try
            {
                if (ChatPopup.serverChatPopUp != null)
                {
                    if (ChatPopup.serverChatPopUp.says != null && ChatPopup.serverChatPopUp.says.Length > 0)
                    {
                        string popTxt = string.Join(" ", ChatPopup.serverChatPopUp.says);
                        CheckServerMaintenanceText(popTxt, false);
                        AutoGame.OnServerShopMessage(popTxt);
                    }
                    ChatPopup.serverChatPopUp.perform(1001, null);
                    ChatPopup.serverChatPopUp = null;
                }
                if (ChatPopup.currChatPopup != null)
                {
                    if (ChatPopup.currChatPopup.says != null && ChatPopup.currChatPopup.says.Length > 0)
                    {
                        string popTxt = string.Join(" ", ChatPopup.currChatPopup.says);
                        CheckServerMaintenanceText(popTxt, false);
                        AutoGame.OnServerShopMessage(popTxt);
                    }
                    ChatPopup.currChatPopup = null;
                    global::Char.chatPopup = null;
                    global::Char.isLockKey = false;
                    if (GameScr.info1 != null) GameScr.info1.isUpdate = true;
                }
                if (GameCanvas.currentDialog != null && GameCanvas.currentDialog == GameCanvas.msgdlg &&
                    GameCanvas.msgdlg != null && !GameCanvas.msgdlg.isWait)
                {
                    GameCanvas.endDlg();
                }
            }
            catch { }
        }

        public static void ApplyProfile(FarmProfile prof)
        {
            if (prof == null) return;
            Profile = prof;

            try
            {
                Time.timeScale = System.Math.Max(1.0f, System.Math.Min(5.0f, prof.GameSpeed));
                Time.maximumDeltaTime = 0.08f;
                int bgFps = System.Math.Max(8, System.Math.Min(60, prof.TargetFPS));
                int targetFps = Account.headlessMode
                    ? System.Math.Max(6, System.Math.Min(15, bgFps))
                    : (Application.isFocused ? System.Math.Max(60, bgFps) : bgFps);
                Application.targetFrameRate = targetFps;
                _appliedFps = targetFps;
                QualitySettings.vSyncCount = 0;
                // Tắt hẳn engine âm thanh để tiết kiệm CPU & RAM tối đa khi treo VPS đa tab
                AudioListener.volume = 0f;
                AudioListener.pause = true;
            }
            catch { }

            PickMob.HpBuff = prof.AutoBeanHP;
            PickMob.MpBuff = prof.AutoBeanMP;
            PickMobController.OnProfileChanged(prof);
            if (prof.FastAttackNoAnim)
            {
                Attack.stopAutoAttack();
            }
            ClearGemGatesOnConfigChange();
            AutoGame.OnProfileApplied(prof);
        }

        public static bool onSetResolution()
        {
            if (LoadData.Width > 0 && LoadData.Height > 0)
            {
                Screen.SetResolution(LoadData.Width, LoadData.Height, false);
                return true;
            }
            return false;
        }

        public static void onSessionConnecting(ref string host, ref int port)
        {
            if (!string.IsNullOrEmpty(Account.server) && Account.server.Contains(":"))
            {
                string[] parts = Account.server.Split(':');
                host = parts[0].Trim();
                int p;
                if (int.TryParse(parts[1].Trim(), out p) && p > 0) port = p;
            }
        }


        public static void Update()
        {
            try
            {
                if (!_appliedInitialProfile && global::Char.myCharz() != null && !string.IsNullOrEmpty(global::Char.myCharz().cName))
                {
                    _appliedInitialProfile = true;
                    ApplyProfile(Profile);
                    AutoGame.isAuto = true;
                }

                Pk9rXmap.Update();
                if (!Pk9rXmap.IsXmapRunning)
                {
                    PickMob.Update();
                }

                long now = mSystem.currentTimeMillis();
                AutoCaptcha.Update(now);
                if (now - _lastFsmTickAt >= 200L)
                {
                    _lastFsmTickAt = now;
                    var myChar = global::Char.myCharz();
                    if (myChar != null && !string.IsNullOrEmpty(myChar.cName))
                    {
                        myChar.cspeed = System.Math.Max(4, Profile.CharSpeed);

                        if (AutoGame.isAuto && !AutoGame.isPaused)
                        {
                            DismissBlockingInGamePopups();

                            // Nếu icon TDLT (4387) đã hết hạn biến mất -> hạ ngay cờ canAutoPlay bị kẹt để nhân vật tự dịch đánh thường 100%, không đứng đơ!
                            bool tdltBuffNow = ItemTime.isExistItem(ID_ICON_ITEM_TDLT);
                            if (!tdltBuffNow && GameScr.canAutoPlay)
                            {
                                GameScr.canAutoPlay = false;
                                GameScr.isAutoPlay = false;
                            }

                            // Tự bật TDLT có sẵn trong hành trang (có giãn nhịp 2.5s tránh spam gói, chờ mua xong nếu đang ở chuyến mua TDLT); KHÔNG bao giờ tự tắt TDLT đang chạy!
                            if (Profile.IsTDLTMode && !AutoGame.isBuyTDLT && !tdltBuffNow && GetTimeTDLT() > 0 && now - _lastUseTdltAt >= 2500L)
                            {
                                _lastUseTdltAt = now;
                                UseAnyTDLT();
                            }

                            // Tự dùng Cỏ 4 lá nếu có sẵn trong túi (có giãn nhịp 2.5s chống ăn đúp 2 cỏ cùng lúc!)
                            if (Profile.AutoBuyLuckyGrass && !ItemTime.isExistItem(ID_ICON_ITEM_COBONLA) && GetItemQty(1635) > 0 && now - _lastUseCloverAt >= 2500L)
                            {
                                _lastUseCloverAt = now;
                                UseItem(1635);
                            }

                            if (Profile.AutoUpPotential) AutoUpPotentialSafe();
                            AutoGame.FixPetLazy();
                            AutoGame.AutoAskClanBean();
                            AutoGame.TickFSM();

                            // Lớp 1 xả RAM định kỳ mỗi 25 phút khi đang đứng FARM yên ổn (tránh tích tụ Texture2D trên VPS)
                            if (_lastMemTrimAt == 0) _lastMemTrimAt = now;
                            else if (AutoGame.fsmState == "FARM" && now - _lastMemTrimAt >= 1500000L)
                            {
                                TriggerMemoryTrim();
                            }
                        }

                        PushTelemetryIfNeeded();
                    }
                }
            }
            catch { }
        }
    }
}
