using System;
using System.Collections;

namespace AssemblyCSharp.Mod
{
    /// <summary>
    /// Nhận ảnh PNG captcha thô từ Controller case -85 (b44==0), gửi base64 về Go QLTK qua SocketClient
    /// để giải bằng HTTPS hiện đại (không lỗi TLS .NET 3.5), rồi gõ từng ký tự qua Service.mobCapcha.
    /// </summary>
    public static class AutoCaptcha
    {
        private static string _activeImgB64 = "";
        private static string _activeHint = "";
        private static string _activeReqId = "";
        private static string _pendingAnswer = "";
        private static int _answerIndex = 0;
        private static bool _waitingServer = false;
        private static long _lastSendAt = 0;
        private static long _nextKeyAt = 0;
        private static int _retryCount = 0;
        private static int _reqSeq = 0;

        private const int MaxRetries = 4;
        private const long RetryDelayMs = 6000L;
        private const long RequestTimeoutMs = 18000L;
        private const long KeyIntervalMs = 240L;

        public static void OnServerCaptchaImage(sbyte[] data, int length, string strCapcha)
        {
            try
            {
                if (data == null || length <= 0) return;
                int count = length <= data.Length ? length : data.Length;
                byte[] raw = new byte[count];
                for (int i = 0; i < count; i++)
                {
                    raw[i] = (byte)data[i];
                }
                _activeImgB64 = Convert.ToBase64String(raw);
                _activeHint = strCapcha ?? "";
                _pendingAnswer = "";
                _answerIndex = 0;
                _waitingServer = false;
                _retryCount = 0;
                _lastSendAt = 0;
                _nextKeyAt = 0;
                TryDispatchSolve(mSystem.currentTimeMillis());
            }
            catch { }
        }

        public static void OnServerCaptchaSolved()
        {
            ClearState();
        }

        public static void OnAnswerFromManager(string requestId, string answer, string error)
        {
            try
            {
                if (!string.IsNullOrEmpty(_activeReqId) && !string.IsNullOrEmpty(requestId) && requestId != _activeReqId)
                {
                    return;
                }
                _waitingServer = false;
                if (!IsCaptchaActiveOnScreen())
                {
                    ClearState();
                    return;
                }
                string clean = (answer ?? "").Trim();
                if (!string.IsNullOrEmpty(clean))
                {
                    _pendingAnswer = clean;
                    _answerIndex = 0;
                    _nextKeyAt = mSystem.currentTimeMillis() + 350L;
                    if (GameScr.info1 != null)
                    {
                        GameScr.info1.addInfo("Auto Captcha: " + clean, 0);
                    }
                }
                else
                {
                    _lastSendAt = mSystem.currentTimeMillis();
                }
            }
            catch { }
        }

        public static void Update(long now)
        {
            try
            {
                if (!IsCaptchaActiveOnScreen())
                {
                    if (!string.IsNullOrEmpty(_activeImgB64) || !string.IsNullOrEmpty(_pendingAnswer))
                    {
                        ClearState();
                    }
                    return;
                }

                // Đang gõ từng ký tự đáp án đã nhận
                if (!string.IsNullOrEmpty(_pendingAnswer) && _answerIndex < _pendingAnswer.Length)
                {
                    if (now >= _nextKeyAt)
                    {
                        char ch = _pendingAnswer[_answerIndex];
                        _answerIndex++;
                        _nextKeyAt = now + KeyIntervalMs;
                        SendSingleCaptchaChar(ch);
                        if (_answerIndex >= _pendingAnswer.Length)
                        {
                            _pendingAnswer = "";
                            _lastSendAt = now;
                        }
                    }
                    return;
                }

                if (string.IsNullOrEmpty(_activeImgB64)) return;

                // Chờ phản hồi quá lâu -> mở khóa để thử lại
                if (_waitingServer)
                {
                    if (now - _lastSendAt >= RequestTimeoutMs)
                    {
                        _waitingServer = false;
                    }
                    else
                    {
                        return;
                    }
                }

                if (_retryCount < MaxRetries && (_lastSendAt == 0 || now - _lastSendAt >= RetryDelayMs))
                {
                    TryDispatchSolve(now);
                }
            }
            catch { }
        }

        private static bool IsCaptchaActiveOnScreen()
        {
            var scr = GameScr.gI();
            return scr != null && scr.mobCapcha != null && !MobCapcha.explode;
        }

        private static void TryDispatchSolve(long now)
        {
            if (!SocketClient.IsConnected || string.IsNullOrEmpty(_activeImgB64)) return;
            _reqSeq++;
            _activeReqId = "c" + _reqSeq;
            _waitingServer = true;
            _lastSendAt = now;
            _retryCount++;
            SocketClient.SendCaptcha(_activeReqId, _activeImgB64, _activeHint);
        }

        private static void SendSingleCaptchaChar(char ch)
        {
            var scr = GameScr.gI();
            if (scr == null || scr.mobCapcha == null || MobCapcha.explode) return;
            try
            {
                string cur = scr.keyInput ?? "-----";
                if (cur.Length > 0)
                {
                    scr.keyInput = cur.Substring(1) + char.ToUpper(ch);
                }
                Service.gI().mobCapcha(ch);
            }
            catch { }
        }

        private static void ClearState()
        {
            _activeImgB64 = "";
            _activeHint = "";
            _activeReqId = "";
            _pendingAnswer = "";
            _answerIndex = 0;
            _waitingServer = false;
            _retryCount = 0;
            _lastSendAt = 0;
            _nextKeyAt = 0;
        }
    }
}
