using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using AssemblyCSharp.Mod.Xmap;
using UnityEngine;
using static AssemblyCSharp.Mod.LoadData;

namespace AssemblyCSharp.Mod
{
    // Đăng nhập tự động, kết nối lại, xử lý hộp thoại và phát hiện bảo trì server.
    public static partial class GameEvents
    {
        private static long _getDataStartAt = 0;

        public static bool HasLoggedInOnce => _hasLoggedInOnce;

        private static bool IsLoginHandshakeReady(long now)
        {
            if (!Session_ME.gI().IsReadyForLogin()) return false;
            if (!GameMidlet.isConnect2 || Session_ME2.gI().IsReadyForSub()) return true;
            long waitSince = Session_ME.keyCompletedAt > 0 ? Session_ME.keyCompletedAt : _connectWaitStartAt;
            return waitSince > 0 && (now - waitSince >= 2500L);
        }

        public static void ScheduleReloginAfterClose(long delayMs = 850L)
        {
            _waitingConnectForLogin = false;
            _loginPacketSentAt = 0;
            long target = mSystem.currentTimeMillis() + System.Math.Max(500L, delayMs);
            if (_lastDisconnectedAt > 0) target = System.Math.Max(target, _lastDisconnectedAt + 14000L);
            if (_nextReloginAt == 0 || _nextReloginAt > target) _nextReloginAt = target;
        }

        public static void onSceenDownloadDataShow()
        {
            if (GameCanvas.currentScreen == GameCanvas.serverScreen && !ServerListScreen.isGetData)
            {
                if (!Session_ME.connected && !Session_ME.connecting) GameCanvas.connect();
                if (IsLoginHandshakeReady(mSystem.currentTimeMillis()))
                {
                    _getDataStartAt = mSystem.currentTimeMillis();
                    GameCanvas.serverScreen.perform(2, null);
                }
            }
        }

        public static void RequestAutoLogin()
        {
            if (string.IsNullOrEmpty(Account.username) || _fatalLoginBlock) return;
            long now = mSystem.currentTimeMillis();
            GameCanvas.endDlg();
            if (GameCanvas.loginScr == null) GameCanvas.loginScr = new LoginScr();
            if (GameCanvas.currentScreen != GameCanvas.loginScr) GameCanvas.loginScr.switchToMe();

            if (IsLoginHandshakeReady(now))
            {
                _waitingConnectForLogin = false;
                _loginPacketSentAt = now;
                LoginScr.timeLogin = 0;
                Service.gI().login("", "", GameMidlet.VERSION, 0);
                GameCanvas.startWaitDlg();
                return;
            }

            _waitingConnectForLogin = true;
            _connectWaitStartAt = now;
            if (!Session_ME.connected && !Session_ME.connecting)
            {
                if (Session_ME2.connected || Session_ME2.connecting) Session_ME2.gI().close();
                GameCanvas.connect();
            }
            GameCanvas.startWaitDlg();
        }

        public static void onServerListScreenLoaded()
        {
            if (string.IsNullOrEmpty(Account.username) || _fatalLoginBlock) return;
            long now = mSystem.currentTimeMillis();
            if (_hasLoggedInOnce)
            {
                long baseDelay = (_reloginAttempts == 0) ? 14000L : System.Math.Min(25000L, 14000L + _reloginAttempts * 3000L);
                long minTarget = (_lastDisconnectedAt > 0) ? System.Math.Max(now + 3000L, _lastDisconnectedAt + baseDelay) : (now + 3000L);
                if (_nextReloginAt < minTarget) _nextReloginAt = minTarget;
                return;
            }
            _hasLoggedInOnce = true;
            _nextReloginAt = now + 10000L; // Fallback nếu lần khởi động đầu bị treo
            RequestAutoLogin();
        }

        public static void OnDisconnected()
        {
            long now = mSystem.currentTimeMillis();
            _waitingConnectForLogin = false;
            _loginPacketSentAt = 0;
            _getDataStartAt = 0;
            _lastDisconnectedAt = now;
            Controller.isLoadingData = false;
            ServerListScreen.isGetData = false;
            LoginScr.isUpdateAll = false;
            LoginScr.timeLogin = 0;
            Service.reciveFromMainSession = false;
            PickMob.IsTanSat = false;
            PickMob.IsAutoPickItems = false;
            if (Pk9rXmap.IsXmapRunning) XmapController.FinishXmap();
            AutoGame.ResetOnDisconnect();
            if (string.IsNullOrEmpty(Account.username) || _fatalLoginBlock) return;
            long delay = (_reloginAttempts == 0) ? 14000L : System.Math.Min(25000L, 14000L + _reloginAttempts * 3000L);
            _nextReloginAt = now + delay;
            string rawReason = !string.IsNullOrEmpty(Session_ME.lastDisconnectReason) ? Session_ME.lastDisconnectReason : Session_ME2.lastDisconnectReason;
            string cleanReason = string.IsNullOrEmpty(rawReason) ? "" : rawReason.Replace('\r', ' ').Replace('\n', ' ').Trim();
            if (cleanReason.Length > 160) cleanReason = cleanReason.Substring(0, 160) + "...";
            _lastDialogStatus = "Mất kết nối — tự đăng nhập lại sau " + (delay / 1000L) + "s" + (string.IsNullOrEmpty(cleanReason) ? "" : (" [" + cleanReason + "]"));
            SocketClient.SendEvent("login_status", _lastDialogStatus);
            if (!string.IsNullOrEmpty(cleanReason)) SocketClient.SendEvent("net_diag", "Session_ME: " + cleanReason);
        }

        public static void OnDialogMessage(string info)
        {
            if (string.IsNullOrEmpty(info) || string.IsNullOrEmpty(Account.username)) return;
            string low = info.ToLower();

            bool isFatal =
                low.Contains("tạm khóa") || low.Contains("tam khoa") ||
                low.Contains("bị khóa") || low.Contains("bi khoa") ||
                low.Contains("khóa vĩnh viễn") || low.Contains("khoa vinh vien") ||
                low.Contains("sai mật khẩu") || low.Contains("sai mat khau") ||
                low.Contains("sai thông tin") || low.Contains("sai thong tin") ||
                low.Contains("tài khoản hoặc mật khẩu") || low.Contains("tai khoan hoac mat khau") ||
                low.Contains("không tồn tại") || low.Contains("khong ton tai") ||
                low.Contains("chưa đăng ký") || low.Contains("chua dang ky");

            if (isFatal)
            {
                _fatalLoginBlock = true;
                _nextReloginAt = 0;
                _lastDialogStatus = info;
                SocketClient.SendEvent("fatal_error", info);
                return;
            }

            if (CheckServerMaintenanceText(info, true))
            {
                long nowMaint = mSystem.currentTimeMillis();
                _nextReloginAt = nowMaint + 60000L;
                _lastDialogStatus = info;
                return;
            }

            bool inGame = GameCanvas.currentScreen == GameScr.instance &&
                global::Char.myCharz() != null && !string.IsNullOrEmpty(global::Char.myCharz().cName);
            if (inGame)
            {
                InfoMe(info);
                if (AutoGame.isAuto && !AutoGame.isPaused) GameCanvas.endDlg();
                return;
            }

            _waitingConnectForLogin = false;
            _loginPacketSentAt = 0;
            long now = mSystem.currentTimeMillis();
            long delay = System.Math.Min(20000L, 6000L + _reloginAttempts * 2500L);
            if (low.Contains("đang đăng nhập") || low.Contains("đang được đăng nhập") || low.Contains("đang có người"))
                delay = System.Math.Min(25000L, 10000L + _reloginAttempts * 3000L);
            else if (low.Contains("vui lòng chờ") || low.Contains("vui long cho") || low.Contains("xin hãy thử lại") || low.Contains("xin hay thu lai") || low.Contains("thử lại sau") || low.Contains("thu lai sau") || low.Contains("có lỗi xảy ra") || low.Contains("co loi xay ra"))
                delay = System.Math.Min(30000L, 15000L + _reloginAttempts * 3000L);
            long cooldownFloor = (_lastDisconnectedAt > 0) ? (_lastDisconnectedAt + 14000L) : 0;
            _nextReloginAt = System.Math.Max(_nextReloginAt, System.Math.Max(now + delay, cooldownFloor));
            if (_lastDisconnectedAt > 0 && now - _lastDisconnectedAt < 2000L && (low.Contains("máy chủ tắt") || low.Contains("mất sóng"))) return;
            _lastDialogStatus = info + " (tự vào lại sau " + ((_nextReloginAt - now) / 1000L) + "s)";
            SocketClient.SendEvent("login_status", _lastDialogStatus);
        }

        private static int ParseMaintDurationSeconds(Match m)
        {
            if (m == null || !m.Success) return -1;
            int val;
            if (!int.TryParse(m.Groups[1].Value, out val)) return -1;
            string unit = m.Groups[2].Value.ToLower();
            if (unit.StartsWith("giờ") || unit.StartsWith("gio") || unit == "h") return val * 3600;
            if (unit.StartsWith("phút") || unit.StartsWith("phut") || unit == "p") return val * 60;
            return val;
        }

        /// <summary>
        /// Phân tích thông báo bảo trì từ server NRO (30p / 15p / 5p / 1p / đang bảo trì):
        /// - Còn > 1 phút -> chỉ báo log QLTK (maint_notice), tiếp tục farm tới phút cuối!
        /// - Còn <= 1 phút / sắp bảo trì / đang bảo trì -> bắn server_maintenance để QLTK đóng tab nghỉ & dò mỗi 60s!
        /// </summary>
        public static bool CheckServerMaintenanceText(string raw, bool isDialog)
        {
            if (string.IsNullOrEmpty(raw)) return false;
            string clean = raw.Replace("\r", " ").Replace("\n", " ").Trim();
            string low = clean.ToLower();
            bool hasMaintKw =
                low.Contains("bảo trì") || low.Contains("bao tri") ||
                low.Contains("bảo dưỡng") || low.Contains("bao duong") ||
                low.Contains("đang đóng cửa") || low.Contains("dang dong cua") ||
                low.Contains("ngừng hoạt động") || low.Contains("ngung hoat dong") ||
                low.Contains("tắt máy chủ") || low.Contains("tat may chu");
            if (!hasMaintKw) return false;

            long now = mSystem.currentTimeMillis();

            // Kiểm tra mốc đếm ngược cụ thể: "sau X phút/giây", "còn X phút/giây"
            int remainSec = -1;
            Match mRemain = MaintRemainRegex.Match(low);
            if (mRemain.Success)
            {
                remainSec = ParseMaintDurationSeconds(mRemain);
            }
            else if (!isDialog)
            {
                Match mAny = MaintAnyTimeRegex.Match(low);
                if (mAny.Success)
                {
                    int idx = mAny.Index;
                    string prefix = idx > 0 ? low.Substring(System.Math.Max(0, idx - 14), System.Math.Min(14, idx)) : "";
                    if (!prefix.Contains("dự kiến") && !prefix.Contains("du kien") && !prefix.Contains("khoảng") && !prefix.Contains("khoang"))
                        remainSec = ParseMaintDurationSeconds(mAny);
                }
            }

            if (remainSec > 60 && !isDialog)
            {
                // Vẫn còn > 1 phút (vd 30p, 15p, 5p, 2p) -> chỉ log lên QLTK, giữ acc farm tiếp!
                if (clean != _lastMaintNoticeText || now - _lastMaintNoticeAt >= 15000L)
                {
                    _lastMaintNoticeText = clean;
                    _lastMaintNoticeAt = now;
                    SocketClient.SendEvent("maint_notice", clean);
                }
                return false;
            }

            bool isImmediate = isDialog ||
                (remainSec >= 0 && remainSec <= 60) ||
                low.Contains("đang bảo trì") || low.Contains("dang bao tri") ||
                low.Contains("tiến hành bảo trì") || low.Contains("tien hanh bao tri") ||
                low.Contains("sắp bảo trì") || low.Contains("sap bao tri") ||
                low.Contains("vui lòng thoát") || low.Contains("vui long thoat") ||
                low.Contains("đang đóng cửa") || low.Contains("dang dong cua") ||
                low.Contains("ngừng hoạt động") || low.Contains("ngung hoat dong") ||
                low.Contains("tắt máy chủ") || low.Contains("tat may chu");

            if (!isImmediate)
            {
                if (clean != _lastMaintNoticeText || now - _lastMaintNoticeAt >= 15000L)
                {
                    _lastMaintNoticeText = clean;
                    _lastMaintNoticeAt = now;
                    SocketClient.SendEvent("maint_notice", clean);
                }
                return false;
            }

            if (now - _lastMaintTriggerAt >= 12000L)
            {
                _lastMaintTriggerAt = now;
                string payload = (!isDialog && remainSec > 0 && remainSec <= 60) ? ("imminent|" + clean) : clean;
                SocketClient.SendEvent("server_maintenance", payload);
            }
            return true;
        }

        public static void UpdateGlobal()
        {
            try
            {
                // Tự nâng 60 FPS khi cửa sổ đang focus (kéo cửa sổ / thao tác cực mượt), hạ về TargetFPS khi chạy nền VPS; Headless luôn khóa <= 15 FPS
                int bgFps = System.Math.Max(8, System.Math.Min(60, Profile != null ? Profile.TargetFPS : 15));
                int wantFps = Account.headlessMode
                    ? System.Math.Max(6, System.Math.Min(15, bgFps))
                    : (Application.isFocused ? System.Math.Max(60, bgFps) : bgFps);
                if (wantFps != _appliedFps) { _appliedFps = wantFps; Application.targetFrameRate = wantFps; }

                long now = mSystem.currentTimeMillis();
                // To hop phim bi mat Ctrl+Shift+H bat xac thuc ban goc truc tiep trong game
                if ((Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) &&
                    (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) &&
                    Input.GetKeyDown(KeyCode.H) && GameScr.info1 != null) GameScr.info1.addInfo(NetProfileMap.VerifyBanner(), 0);

                // Xử lý hộp thoại ClientInput (Chat kênh liên vũ trụ 1653 / Mua nhiều Cỏ 4 lá / TDLT / Vé) ngay cả khi GameScr đang tạm dừng!
                if (Assets.src.g.ClientInput.instance != null && GameCanvas.currentScreen == Assets.src.g.ClientInput.instance)
                {
                    if (_clientInputOpenedAt == 0) _clientInputOpenedAt = now;
                    string inputVal;
                    if (AutoGame.TryConsumePendingClientInput(now, out inputVal))
                    {
                        _clientInputOpenedAt = 0;
                        Service.gI().sendClientInput2(inputVal);
                        GameScr.gI().switchToMe();
                        Assets.src.g.ClientInput.instance.clearScreen();
                    }
                    else if (AutoGame.isAuto && !AutoGame.isPaused && now - _clientInputOpenedAt > 6000L)
                    {
                        // Chống kẹt hộp thoại ClientInput mồ côi khi chạy 24/7
                        _clientInputOpenedAt = 0;
                        GameScr.gI().switchToMe();
                        Assets.src.g.ClientInput.instance.clearScreen();
                    }
                    return;
                }
                _clientInputOpenedAt = 0;

                bool inGameNow = Session_ME.connected && (GameCanvas.instance == null || !GameCanvas.instance.resetToLoginScr) &&
                    (GameCanvas.currentScreen == GameScr.instance ||
                    (TransportScr.instance != null && GameCanvas.currentScreen == TransportScr.instance)) &&
                    global::Char.myCharz() != null && !string.IsNullOrEmpty(global::Char.myCharz().cName);
                if (inGameNow && !_wasInGame) AutoGame.OnEnterGameReset();
                else if (!inGameNow && _wasInGame) AutoGame.ResetOnDisconnect();
                _wasInGame = inGameNow;
                if (inGameNow)
                {
                    _hasLoggedInOnce = true;
                    _waitingConnectForLogin = false;
                    _loginPacketSentAt = 0;
                    _lastDisconnectedAt = 0;
                    _splashStuckSince = 0;
                    _reloginAttempts = 0;
                    _nextReloginAt = 0;
                    _lastDialogStatus = "";
                    if (GameCanvas.currentScreen != GameScr.instance) PushTelemetryIfNeeded();
                }

                if (_waitingConnectForLogin)
                {
                    if (_fatalLoginBlock) _waitingConnectForLogin = false;
                    else if (IsLoginHandshakeReady(now))
                    {
                        _waitingConnectForLogin = false;
                        _loginPacketSentAt = now;
                        LoginScr.timeLogin = 0;
                        Service.gI().login("", "", GameMidlet.VERSION, 0);
                        GameCanvas.startWaitDlg();
                        return;
                    }
                    else if (now - _connectWaitStartAt > 8000L)
                    {
                        _waitingConnectForLogin = false;
                        Session_ME.gI().close(); Session_ME2.gI().close();
                        _nextReloginAt = (_lastDisconnectedAt > 0) ? System.Math.Max(now + 2000L, _lastDisconnectedAt + 14000L) : (now + 2000L);
                    }
                }
                if (!inGameNow && LoginScr.timeLogin > 0)
                {
                    _loginPacketSentAt = 0;
                    long minWait = now + (LoginScr.timeLogin + 6L) * 1000L;
                    if (_nextReloginAt < minWait) _nextReloginAt = minWait;
                }
                if (!inGameNow && _loginPacketSentAt > 0)
                {
                    if (LoginScr.isUpdateAll || Controller.isLoadingData)
                    {
                        if (now - _loginPacketSentAt > 15000L)
                        {
                            _loginPacketSentAt = 0; LoginScr.isUpdateAll = false; Controller.isLoadingData = false;
                            Session_ME.gI().close(); Session_ME2.gI().close();
                            _nextReloginAt = (_lastDisconnectedAt > 0) ? System.Math.Max(now + 1000L, _lastDisconnectedAt + 14000L) : (now + 1000L);
                        }
                    }
                    else if (GameCanvas.currentScreen == GameCanvas.loginScr && now - _loginPacketSentAt >= 8000L)
                    {
                        _loginPacketSentAt = 0;
                        Session_ME.gI().close(); Session_ME2.gI().close();
                        _nextReloginAt = (_lastDisconnectedAt > 0) ? System.Math.Max(now + 850L, _lastDisconnectedAt + 14000L) : (now + 850L);
                    }
                }

                if (now - _lastGlobalTickAt < 500L) return;
                _lastGlobalTickAt = now;

                UnstickMapAndNetworkFlags(now, inGameNow);

                if (NetProfileMap.IsPeerSyncTimedOut(now))
                {
                    AutoGame.isPaused = true;
                    PickMob.IsTanSat = false;
                    PickMob.IsAutoPickItems = false;
                    AutoGame.SetState("ERROR", "Ban mod bi chinh sua");
                }

                if (inGameNow) return;

                if (string.IsNullOrEmpty(Account.username) || _fatalLoginBlock) return;
                if (GameCanvas.currentScreen == SplashScr.instance)
                {
                    if (_splashStuckSince == 0) _splashStuckSince = now;
                    else if (now - _splashStuckSince > 15000L)
                    {
                        _splashStuckSince = now;
                        GameCanvas.endDlg();
                        if (GameCanvas.loginScr == null) GameCanvas.loginScr = new LoginScr();
                        GameCanvas.loginScr.switchToMe();
                        _nextReloginAt = now + 1500L;
                    }
                    return;
                }
                _splashStuckSince = 0;
                if (GameCanvas.currentScreen != GameCanvas.loginScr && GameCanvas.currentScreen != GameCanvas.serverScreen) return;
                if (GameCanvas.currentScreen == GameCanvas.serverScreen)
                {
                    if (ServerListScreen.isGetData)
                    {
                        if (_getDataStartAt == 0) _getDataStartAt = now;
                        if ((!Session_ME.connected && !Session_ME.connecting) || now - _getDataStartAt > 25000L)
                        {
                            // Đứt kết nối hoặc treo quá 25s lúc đang tải dữ liệu -> hạ cờ tải dữ liệu để tự relog sạch!
                            ServerListScreen.isGetData = false;
                            Controller.isLoadingData = false;
                            _getDataStartAt = 0;
                            if (_nextReloginAt == 0 || _nextReloginAt > now + 2000L) _nextReloginAt = now + 2000L;
                        }
                        else return;
                    }
                    else
                    {
                        _getDataStartAt = 0;
                        if (!ServerListScreen.loadScreen && IsLoginHandshakeReady(now))
                        {
                            _getDataStartAt = now;
                            GameCanvas.serverScreen.perform(2, null);
                            return;
                        }
                    }
                }

                // Bắn nhịp tim login (tối đa 8 lần relog nội bộ; quá 8 lần chủ động thoát để Go Watchdog mở mới / xoay Proxy)
                if (_reloginAttempts < 8 && now - _lastLoginHbAt >= 10000L)
                {
                    _lastLoginHbAt = now;
                    SocketClient.SendEvent("login_heartbeat", string.IsNullOrEmpty(_lastDialogStatus) ? "Đang chờ tự đăng nhập lại..." : _lastDialogStatus);
                }

                if (_waitingConnectForLogin) return;
                if (GameCanvas.currentScreen == GameCanvas.loginScr && LoginScr.timeLogin > 0) return;

                if (_nextReloginAt == 0)
                {
                    _nextReloginAt = now + 8000L;
                    return;
                }

                if (now >= _nextReloginAt)
                {
                    if (Session_ME.connected || Session_ME.connecting || Session_ME2.connected || Session_ME2.connecting)
                    {
                        // Đóng kết nối treo trước, nhường 800ms cho luồng mạng cũ thoát sạch rồi tick kế tiếp mới mở kết nối mới
                        GameCanvas.endDlg();
                        Session_ME.gI().close(); Session_ME2.gI().close();
                        _nextReloginAt = now + 800L;
                        return;
                    }
                    if (_reloginAttempts >= 8)
                    {
                        SocketClient.SendEvent("stuck", "Tự đăng nhập lại thất bại quá 8 lần -> thoát tab để QLTK mở mới");
                        Main.exit();
                        return;
                    }
                    _reloginAttempts++;
                    LoginScr.timeLogin = 0;
                    _loginPacketSentAt = 0;
                    LoginScr.isUpdateAll = false;
                    Service.reciveFromMainSession = false;
                    _nextReloginAt = now + System.Math.Min(30000L, 12000L + _reloginAttempts * 3000L);
                    GameCanvas.endDlg();
                    RequestAutoLogin();
                    _lastDialogStatus = "Tự đăng nhập lại (lần " + _reloginAttempts + ")...";
                    SocketClient.SendEvent("login_status", _lastDialogStatus);
                }
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.Log("[MX] UpdateGlobal ERR: " + ex.Message);
            }
        }

        public static void onLogin(ref string username, ref string pass, ref sbyte type)
        {
            if (!string.IsNullOrEmpty(Account.username))
            {
                username = Account.username;
                if (username.StartsWith("User"))
                {
                    pass = string.Empty;
                    type = 1;
                }
                else
                {
                    pass = Account.password ?? string.Empty;
                }
            }
        }

    }
}
