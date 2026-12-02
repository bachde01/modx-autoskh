using AssemblyCSharp.Mod;
using System;
using System.Collections.Generic;
using System.Linq;
using static AssemblyCSharp.Mod.LoadData;

public partial class PickMobController
{
    private static readonly MyVector _fastAttackMobVec = new MyVector();
    private static readonly MyVector _fastEmptyCharVec = new MyVector();
    private static readonly List<int> _expiredPickKeys = new List<int>();
    private static long _lastTriedPickPruneAt = 0;

    private static void UpdateFastNoAnim(global::Char myChar)
    {
        if (!PickMob.IsTanSat && !PickMob.IsAutoPickItems)
        {
            return;
        }

        long now = mSystem.currentTimeMillis();
        bool hasTDLT = GameEvents.IsTDLTActive();

        // 1. Nhặt nhanh item dưới chân không cần tele & không ngắt nhịp đánh
        if (PickMob.IsAutoPickItems)
        {
            if (TryFastPickItem(myChar, now, hasTDLT))
            {
                return; // chỉ return nếu vừa tele đi nhặt đồ quý ở xa
            }
        }

        if (!PickMob.IsTanSat)
        {
            return;
        }

        // 2. Xóa sạch animation chiêu & đường chạy tồn đọng (0 frame anim, không bao giờ khựng)
        if (myChar.skillPaint != null || myChar.dart != null || myChar.arr != null)
        {
            myChar.skillPaint = null;
            myChar.skillPaintRandomPaint = null;
            myChar.dart = null;
            myChar.arr = null;
            myChar.effPaints = null;
        }
        if (myChar.currentMovePoint != null)
        {
            myChar.currentMovePoint = null;
            if (myChar.vMovePoints != null) myChar.vMovePoints.removeAllElements();
        }

        if (myChar.isCharge)
        {
            return;
        }

        myChar.charFocus = null;
        myChar.npcFocus = null;
        myChar.itemFocus = null;

        if (myChar.mobFocus != null && !IsMobTanSat(myChar.mobFocus))
        {
            myChar.mobFocus = null;
        }
        if (myChar.mobFocus == null)
        {
            myChar.mobFocus = GetMobTanSat();
        }

        // 3. Không có quái sống trong khu
        if (myChar.mobFocus == null)
        {
            AutoGame.OnNoMobTick(false);
            // Có TDLT (và tắt Dịch Quái TDLT) -> đứng yên 1 chỗ, không dịch thừa
            if (!hasTDLT)
            {
                Mob mobNext = GetMobNext();
                if (mobNext != null)
                {
                    StepWalkNoTDLT(myChar, mobNext.xFirst, mobNext.yFirst, 48, 48, now);
                }
            }
            else if (GameEvents.Profile.TeleToMobTDLT)
            {
                Mob mobNext = GetMobNext();
                if (mobNext != null && now - _lastTeleAt >= 250L)
                {
                    int ty = ResolveCombatStandY(mobNext.xFirst, mobNext.yFirst, 48);
                    if (Res.abs(myChar.cx - mobNext.xFirst) > 48 || Res.abs(myChar.cy - ty) > 48)
                    {
                        GameEvents.TeleChar(mobNext.xFirst, ty);
                        _lastTeleAt = now;
                    }
                }
            }
            return;
        }

        AutoGame.OnNoMobTick(true);
        Mob target = myChar.mobFocus;
        int targetX = hasTDLT ? target.x : target.xFirst;
        int targetY = hasTDLT ? target.y : target.yFirst;
        int distX = Res.abs(myChar.cx - targetX);
        int distY = Res.abs(myChar.cy - targetY);

        // Chọn chiêu thông minh: ưu tiên chiêu tầm xa nếu quái đang xa (khỏi phải dịch!), hoặc chiêu hồi nhanh nhất
        Skill skill = GetFastSkillAttack(myChar, now, hasTDLT, distX, distY);
        myChar.cdir = (targetX >= myChar.cx) ? 1 : -1;

        // 4. Rẽ nhánh TDLT vs Không TDLT
        if (hasTDLT)
        {
            // Mặc định TeleToMobTDLT == false -> ĐỨNG YÊN 1 CHỖ ĐÁNH THẲNG TOÀN MAP (0ms đi tìm quái!)
            int tdltY = GameEvents.Profile.TeleToMobTDLT ? ResolveCombatStandY(target.xFirst, target.yFirst, 48) : target.yFirst;
            if (GameEvents.Profile.TeleToMobTDLT && (Res.abs(myChar.cx - target.xFirst) > 50 || Res.abs(myChar.cy - tdltY) > 50))
            {
                if (now - _lastTeleAt >= 100L)
                {
                    GameEvents.TeleChar(target.xFirst, tdltY);
                    _lastTeleAt = now;
                }
                else
                {
                    return;
                }
            }
        }
        else
        {
            // Không có TDLT (chuẩn Mod PC AutoTrainModule + AutoCombatModule): bước BFS <= 3 ô / 200ms tới (xFirst, yFirst) để server nhận dame & không bị văng kết nối
            Skill refSkill = skill ?? myChar.myskill;
            int rangeX = (refSkill != null && refSkill.dx > 70) ? refSkill.dx : 48;
            int rangeY = (refSkill != null && refSkill.dy > 50) ? refSkill.dy : 48;

            StepWalkNoTDLT(myChar, target.xFirst, target.yFirst, rangeX, rangeY, now);

            int atkRangeX = System.Math.Max(rangeX, (refSkill != null && refSkill.dx > 0) ? (refSkill.dx * 5 / 3) : 60);
            int atkRangeY = System.Math.Max(rangeY, (refSkill != null && refSkill.dy > 0) ? (refSkill.dy * 5 / 3) : 60);
            int normTargetY = target.yFirst > 0 ? target.yFirst : 24;
            if (Res.abs(myChar.cx - target.xFirst) > atkRangeX || Res.abs(myChar.cy - normTargetY) > atkRangeY)
            {
                return;
            }
        }

        if (skill == null || now - _lastAttackAt < 50L)
        {
            return;
        }

        // 5. Gửi thẳng gói đánh Message(54) không qua doFire/setSkillPaint (Xóa Anim 100%, chuẩn hy.cxl)
        if (myChar.myskill != skill)
        {
            myChar.myskill = skill;
            Service.gI().selectSkill(skill.template.id);
        }

        _fastAttackMobVec.removeAllElements();
        _fastAttackMobVec.addElement(target);

        int maxTargets = System.Math.Max(1, skill.maxFight);
        if (maxTargets > 1 && GameScr.vMob != null)
        {
            int aoeX = (skill.dx > 70) ? skill.dx : 50;
            int aoeY = (skill.dy > 50) ? skill.dy : 50;
            for (int i = 0; i < GameScr.vMob.size() && _fastAttackMobVec.size() < maxTargets; i++)
            {
                Mob other = (Mob)GameScr.vMob.elementAt(i);
                if (other == null || other == target || !IsMobTanSat(other)) continue;
                if (hasTDLT || (Res.abs(myChar.cx - other.x) <= aoeX && Res.abs(myChar.cy - other.y) <= aoeY))
                {
                    _fastAttackMobVec.addElement(other);
                }
            }
        }

        _fastEmptyCharVec.removeAllElements();
        Service.gI().sendPlayerAttack(_fastAttackMobVec, _fastEmptyCharVec, 1);
        skill.lastTimeUseThisSkill = now;
        skill.paintCanNotUseSkill = true;
        NotifySelfAttack(target);
        _lastFastSkill = skill;
    }

    private static bool TryFastPickItem(global::Char myChar, long now, bool hasTDLT)
    {
        if (now - _lastPickAt < 250L || GameScr.vItemMap == null || GameScr.vItemMap.size() == 0)
        {
            return false;
        }

        if (_triedPick.Count > 200 && now - _lastTriedPickPruneAt > 3000L)
        {
            _lastTriedPickPruneAt = now;
            if (_triedPick.Count > 512)
            {
                _triedPick.Clear();
            }
            else
            {
                _expiredPickKeys.Clear();
                foreach (var kv in _triedPick)
                {
                    if (now - kv.Value > 10000L) _expiredPickKeys.Add(kv.Key);
                }
                for (int i = 0; i < _expiredPickKeys.Count; i++) _triedPick.Remove(_expiredPickKeys[i]);
            }
        }

        ItemMap bestNear = null;
        bool bestNearIsEquip = false;
        ItemMap bestFar = null;
        bool bestFarIsEquip = false;
        int bestFarDist = int.MaxValue;

        for (int i = 0; i < GameScr.vItemMap.size(); i++)
        {
            ItemMap it = (ItemMap)GameScr.vItemMap.elementAt(i);
            if (it == null || it.template == null) continue;
            bool isEquip = it.template.type >= 0 && it.template.type <= 4;
            int maxRetries = isEquip ? 6 : PickMob.TimesAutoPickItemMax;
            if (PickMob.IsLimitTimesPickItem && it.countAutoPick > maxRetries) continue;

            long triedAt;
            long retryCooldown = isEquip ? 600L : 3500L;
            if (_triedPick.TryGetValue(it.itemMapID, out triedAt) && now - triedAt < retryCooldown) continue;

            bool isWanted = GameEvents.ItemMe(it.template.id) || isEquip;
            bool isGold = it.template.type == 9;
            bool mineOrPublic = (it.playerId == myChar.charID || it.playerId == -myChar.charID || it.playerId == -1);

            if (hasTDLT && PickMob.IsTanSat)
            {
                // Khi có TDLT: nhặt cả đồ của mình lẫn đồ vừa hết 30s bảo hộ (-1) hoặc đệ tử đánh rơi; bỏ qua vàng vì TDLT tự hút
                if (!mineOrPublic || !isWanted || isGold) continue;
            }
            else
            {
                bool mineOk = mineOrPublic && isWanted;
                if (PickMob.IsItemMe && !mineOk) continue;
                if (!isEquip && !FilterItemPick(it)) continue;
            }

            int dx = Res.abs(myChar.cx - it.xEnd);
            int dy = Res.abs(myChar.cy - it.yEnd);
            if (dx <= 65 && dy <= 65)
            {
                if (bestNear == null || (isEquip && !bestNearIsEquip))
                {
                    bestNear = it;
                    bestNearIsEquip = isEquip;
                    if (isEquip) break;
                }
                continue;
            }
            // Đồ ở xa: chỉ tele nhặt đồ giá trị (trang bị / item chọn / pick_all), bỏ qua vàng rác để khỏi tele loạn
            if (!GameEvents.Profile.PickAll && isGold) continue;
            // Nếu có TDLT & đang tắt Dịch Quái TDLT -> chỉ tele nhặt nếu đúng là trang bị (type 0..4) hoặc ngọc!
            if (hasTDLT && !GameEvents.Profile.TeleToMobTDLT && !isEquip && !GameEvents.ItemMe(it.template.id)) continue;

            int dist = dx + dy;
            if (bestFar == null || (isEquip && !bestFarIsEquip) || (isEquip == bestFarIsEquip && dist < bestFarDist))
            {
                bestFarDist = dist;
                bestFar = it;
                bestFarIsEquip = isEquip;
            }
        }

        // Nếu có trang bị (có thể là đồ SKH!) rơi trên đất mà túi đã 0 ô trống -> bật ngay chế độ Cất rương hoặc Bán rác!
        if ((bestNearIsEquip || bestFarIsEquip) && GameEvents.GetBagFree() == 0)
        {
            if (GameEvents.Profile.AutoStoreHouse && GameEvents.CountItemsToStore() > 0 && !GameEvents.IsBoxFull())
            {
                AutoGame.isStoreMode = true;
            }
            else if (GameEvents.Profile.AutoSellTrash && GameEvents.CountItemsToSell() > 0)
            {
                AutoGame.isSellMode = true;
            }
        }

        // Đồ ngay dưới chân -> gửi pickItem và trả false để KHÔNG ngắt nhịp đánh quái!
        if (bestNear != null)
        {
            _lastPickAt = now;
            _triedPick[bestNear.itemMapID] = now;
            bestNear.countAutoPick++;
            Service.gI().pickItem(bestNear.itemMapID);
            return false;
        }

        if (bestFar == null)
        {
            return false;
        }

        if (!hasTDLT)
        {
            if (StepWalkNoTDLT(myChar, bestFar.xEnd, bestFar.yEnd, 55, 55, now))
            {
                if (Res.abs(myChar.cx - bestFar.xEnd) <= 65 && Res.abs(myChar.cy - bestFar.yEnd) <= 65)
                {
                    _lastPickAt = now;
                    _triedPick[bestFar.itemMapID] = now;
                    bestFar.countAutoPick++;
                    Service.gI().pickItem(bestFar.itemMapID);
                }
                return true;
            }
        }
        else
        {
            GameEvents.TeleChar(bestFar.xEnd, bestFar.yEnd);
        }
        _lastPickAt = now;
        _triedPick[bestFar.itemMapID] = now;
        bestFar.countAutoPick++;
        Service.gI().pickItem(bestFar.itemMapID);
        return true;
    }
}
