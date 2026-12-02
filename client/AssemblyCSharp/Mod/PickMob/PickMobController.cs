using AssemblyCSharp.Mod;
using System;
using System.Collections.Generic;
using System.Linq;
using static AssemblyCSharp.Mod.LoadData;

// Token: 0x02000125 RID: 293
public partial class PickMobController
{
    public static void Update()
    {
        global::Char @char = global::Char.myCharz();
        if (@char == null || global::Char.isLoadingMap || GameScr.isChangeZone)
        {
            return;
        }
        if (@char.statusMe == 14 || @char.cHP <= 0 || @char.isFreez || @char.blindEff || @char.sleepEff)
        {
            return;
        }

        long nowMs = mSystem.currentTimeMillis();

        // Sinh tồn ưu tiên cao nhất (có giãn nhịp 1.5s chống spam "Hết đậu thần" 60 lần/giây khi túi hết đậu)
        bool selfNeedBean = (PickMob.HpBuff > 0 && @char.cHP <= (long)@char.cHPFull * PickMob.HpBuff / 100L) ||
                            (PickMob.MpBuff > 0 && @char.cMP <= (long)@char.cMPFull * PickMob.MpBuff / 100L);
        bool petNeedBean = false;
        if (GameEvents.Profile.IsPetMode)
        {
            global::Char pet = global::Char.myPetz();
            if (pet != null && pet.cHPFull > 0 && pet.cHP > 0)
            {
                petNeedBean = (PickMob.HpBuff > 0 && pet.cHP <= (long)pet.cHPFull * PickMob.HpBuff / 100L) ||
                              (PickMob.MpBuff > 0 && pet.cMP <= (long)pet.cMPFull * PickMob.MpBuff / 100L) ||
                              (PickMob.HpBuff > 0 && pet.cMaxStamina > 0 && pet.cStamina <= (long)pet.cMaxStamina * PickMob.HpBuff / 100L);
            }
        }
        if ((selfNeedBean || petNeedBean) && nowMs - _lastBeanTryAt >= 1500L)
        {
            _lastBeanTryAt = nowMs;
            if (GameEvents.HasAnyBeanInBag())
            {
                GameScr.gI().doUseHP();
            }
        }
        if (GameEvents.Profile.AutoPurpleGrape > 0 && @char.cMaxStamina > 0 && @char.cStamina <= (long)@char.cMaxStamina * GameEvents.Profile.AutoPurpleGrape / 100L)
        {
            GameEvents._useNhoTim();
        }

        bool flag = GameEvents.IsTDLTActive();

        // Chế độ Up Đệ Tử: vẫn ưu tiên dịch nhặt nhanh mọi đồ SKH/Sao đệ đánh rơi trên map rồi quay về tọa độ đứng!
        if (GameEvents.Profile.IsPetMode)
        {
            if (PickMob.IsAutoPickItems && TryFastPickItem(@char, nowMs, flag))
            {
                return;
            }
            if (PickMob.IsTanSat)
            {
                if (nowMs - _lastPetInfoAt > 10000L)
                {
                    _lastPetInfoAt = nowMs;
                    Service.gI().petInfo();
                }
                if (nowMs - _lastPetProtectAssertAt > 25000L)
                {
                    _lastPetProtectAssertAt = nowMs;
                    Service.gI().petStatus(1);
                }
                if (Account.cxEnd > 0 && (Char.abs(@char.cx - Account.cxEnd) > 30 || (Account.cyEnd > 0 && Char.abs(@char.cy - Account.cyEnd) > 30)))
                {
                    GameEvents.TeleChar(Account.cxEnd, Account.cyEnd > 0 ? Account.cyEnd : @char.cy);
                }
                else if (GameEvents.Profile.PetWiggle)
                {
                    if (nowMs - LastWiggleAt > 2200L)
                    {
                        LastWiggleAt = nowMs;
                        WiggleDir = !WiggleDir;
                        int baseX = Account.cxEnd > 0 ? Account.cxEnd : @char.cx;
                        int baseY = Account.cyEnd > 0 ? Account.cyEnd : @char.cy;
                        Move(baseX + (WiggleDir ? 12 : -12), baseY);
                    }
                }
            }
            return;
        }

        // Chế độ Đánh Quái Xóa Anim (Tele sát quái + ra chiêu thẳng không chờ hiệu ứng)
        if (GameEvents.Profile.FastAttackNoAnim)
        {
            UpdateFastNoAnim(@char);
            return;
        }

        // Ngay cả khi tắt Xóa Anim mà đang bật TDLT, vẫn quét nhặt nhanh trang bị (SKH/Sao) và Ngọc rơi trên map!
        if (PickMob.IsAutoPickItems && flag && TryFastPickItem(@char, nowMs, true))
        {
            return;
        }

        if (PickMobController.IsWaiting())
        {
            return;
        }

        bool flag2 = PickMob.IsTanSat && flag;
        if (PickMob.IsAutoPickItems && !flag2)
        {
            if (PickMobController.IsPickingItems)
            {
                if (PickMobController.IndexItemPick >= PickMobController.ItemPicks.Count)
                {
                    PickMobController.IsPickingItems = false;
                    return;
                }
                ItemMap itemMap = PickMobController.ItemPicks[PickMobController.IndexItemPick];
                switch (PickMobController.GetTpyePickItem(itemMap))
                {
                    case PickMobController.TpyePickItem.CanNotPickItem:
                        PickMobController.IndexItemPick++;
                        return;
                    case PickMobController.TpyePickItem.PickItemNormal:
                        Service.gI().charMove();
                        Service.gI().pickItem(itemMap.itemMapID);
                        itemMap.countAutoPick++;
                        PickMobController.IndexItemPick++;
                        PickMobController.Wait(500);
                        return;
                    case PickMobController.TpyePickItem.PickItemTDLT:
                        @char.cx = itemMap.xEnd;
                        @char.cy = itemMap.yEnd;
                        Service.gI().charMove();
                        Service.gI().pickItem(itemMap.itemMapID);
                        itemMap.countAutoPick++;
                        PickMobController.IndexItemPick++;
                        PickMobController.Wait(500);
                        return;
                    case PickMobController.TpyePickItem.PickItemTanSat:
                        itemMap.countAutoPick++;
                        PickMobController.Move(itemMap.xEnd, itemMap.yEnd);
                        @char.mobFocus = null;
                        if (Res.abs(@char.cx - itemMap.xEnd) < 50 && Res.abs(@char.cy - itemMap.yEnd) < 50)
                        {
                            Service.gI().pickItem(itemMap.itemMapID);
                            PickMobController.IndexItemPick++;
                        }
                        PickMobController.Wait(500);
                        return;
                }
            }
            PickMobController.ItemPicks.Clear();
            PickMobController.IndexItemPick = 0;
            if (GameScr.vItemMap != null)
            {
                for (int i = 0; i < GameScr.vItemMap.size(); i++)
                {
                    ItemMap itemMap2 = (ItemMap)GameScr.vItemMap.elementAt(i);
                    if (PickMobController.GetTpyePickItem(itemMap2) != PickMobController.TpyePickItem.CanNotPickItem)
                    {
                        PickMobController.ItemPicks.Add(itemMap2);
                    }
                }
            }
            if (PickMobController.ItemPicks.Count > 0)
            {
                PickMobController.IsPickingItems = true;
                return;
            }
        }

        if (PickMob.IsTanSat)
        {
            if (@char.isCharge)
            {
                PickMobController.Wait(500);
                return;
            }
            @char.charFocus = null;
            @char.npcFocus = null;
            @char.itemFocus = null;
            @char.clearFocus(0);
            if (@char.mobFocus != null && !PickMobController.IsMobTanSat(@char.mobFocus))
            {
                @char.mobFocus = null;
            }
            if (@char.mobFocus == null)
            {
                @char.mobFocus = PickMobController.GetMobTanSat();
                if (flag && GameEvents.Profile.TeleToMobTDLT && @char.mobFocus != null)
                {
                    int tx = @char.mobFocus.xFirst - 24;
                    int ty = ResolveCombatStandY(tx, @char.mobFocus.yFirst, 48);
                    GameEvents.TeleChar(tx, ty);
                }
            }
            if (@char.mobFocus != null)
            {
                AutoGame.OnNoMobTick(true);
                if (@char.skillInfoPaint() == null)
                {
                    Skill skillAttack = PickMobController.GetSkillAttack();

                    if (skillAttack != null && !skillAttack.paintCanNotUseSkill)
                    {
                        Mob mobFocus = @char.mobFocus;
                        mobFocus.x = mobFocus.xFirst;
                        mobFocus.y = mobFocus.yFirst;

                        int rawMobY = mobFocus.yFirst > 0 ? mobFocus.yFirst : 24;
                        int standY = ResolveCombatStandY(mobFocus.xFirst, rawMobY, 48);
                        if (Res.abs(mobFocus.xFirst - @char.cx) <= 48 && Res.abs(standY - @char.cy) <= 48 &&
                            (standY == rawMobY || Res.abs(rawMobY - @char.cy) <= 48))
                        {
                            if (@char.statusMe == 4 || @char.statusMe == 10)
                            {
                                StabilizeCharStand(@char);
                            }
                            if (!GameEvents.Profile.IsPetMode)
                            {
                                NotifySelfAttack(mobFocus);
                                if (flag)
                                {
                                    Attack.toggleAutoAttack();
                                }
                                else
                                {
                                    Attack.stopAutoAttack();
                                    GameScr.gI().doDoubleClickToObj(mobFocus);
                                }
                            }
                        }
                        else
                        {
                            PickMobController.Move(mobFocus.xFirst, mobFocus.yFirst);
                        }
                    }
                }
            }
            else
            {
                AutoGame.OnNoMobTick(false);
                if (!flag)
                {
                    Mob mobNext = PickMobController.GetMobNext();
                    if (mobNext != null)
                    {
                        PickMobController.Move(mobNext.xFirst, mobNext.yFirst);
                    }
                }
            }
            PickMobController.Wait(200);
        }
    }

    public static void Move(int x, int y)
    {
        if (TileMap.pxw > 100)
        {
            if (x < 36) x = 36;
            else if (x > TileMap.pxw - 36) x = TileMap.pxw - 36;
        }
        if (ItemTime.isExistItem(4387))
        {
            GameEvents.TeleChar(x, y);
            return;
        }
        if ((AutoGame.isAuto && !AutoGame.isPaused) || GameEvents.Profile.FastAttackNoAnim)
        {
            StepWalkNoTDLT(global::Char.myCharz(), x, y, 48, 48, mSystem.currentTimeMillis());
            return;
        }
        if (PickMob.IsVuotDiaHinh)
        {
            GameScr.gI().checkClickMoveTo(x, y);
            return;
        }
    }

    public static void Wait(int time)
    {
        PickMobController.IsWait = true;
        PickMobController.TimeStartWait = mSystem.currentTimeMillis();
        PickMobController.TimeWait = (long)time;
    }

    public static bool IsWaiting()
    {
        if (PickMobController.IsWait && mSystem.currentTimeMillis() - PickMobController.TimeStartWait >= PickMobController.TimeWait)
        {
            PickMobController.IsWait = false;
        }
        return PickMobController.IsWait;
    }

    public const int TIME_REPICKITEM = 500;
    public const int TIME_DELAY_TANSAT = 500;
    public const int ID_ICON_ITEM_TDLT = 4387;

    public static readonly sbyte[] IdSkillsMelee = new sbyte[] { 0, 9, 2, 17, 4 };
    public static readonly sbyte[] IdSkillsCanNotAttack = new sbyte[] { 10, 11, 14, 23, 7 };

    public static readonly PickMobController _Instance = new PickMobController();

    public static bool IsPickingItems;
    public static bool IsWait;
    public static long TimeStartWait;
    public static long TimeWait;
    public static List<ItemMap> ItemPicks = new List<ItemMap>();
    public static int IndexItemPick = 0;

    private static long LastWiggleAt = 0;
    private static bool WiggleDir = false;
    private static long _lastPetInfoAt = 0;
    private static long _lastPetProtectAssertAt = 0;
    private static long _lastBeanTryAt = 0;

    private static long _lastAttackAt = 0;
    private static Mob _lastAttackedMob = null;
    private static long _lastTeleAt = 0;
    private static long _lastPickAt = 0;
    private static Skill _lastFastSkill = null;
    private static readonly Dictionary<int, long> _triedPick = new Dictionary<int, long>();

    public static void NotifySelfAttack(Mob target)
    {
        _lastAttackAt = mSystem.currentTimeMillis();
        if (target != null)
        {
            _lastAttackedMob = target;
        }
    }

    public static void ResetTransientState()
    {
        IsPickingItems = false;
        IsWait = false;
        ItemPicks.Clear();
        IndexItemPick = 0;
        _lastAttackAt = 0;
        _lastAttackedMob = null;
        _lastTeleAt = 0;
        _lastPickAt = 0;
        _lastFastSkill = null;
        _triedPick.Clear();
    }

    private static bool HasOtherPlayerNearMob(Mob m, int radius)
    {
        if (m == null || GameScr.vCharInMap == null) return false;
        global::Char myChar = global::Char.myCharz();
        int myId = myChar != null ? myChar.charID : 0;
        for (int i = 0; i < GameScr.vCharInMap.size(); i++)
        {
            global::Char c = (global::Char)GameScr.vCharInMap.elementAt(i);
            if (c == null || c.charID == myId || c.charID == -myId || c.charID < 0 || c.cHP <= 0) continue;
            if (!string.IsNullOrEmpty(c.cName) && (c.cName.StartsWith("$") || c.cName.StartsWith("#"))) continue;
            if (Res.abs(c.cx - m.x) <= radius && Res.abs(c.cy - m.y) <= radius)
            {
                return true;
            }
        }
        return false;
    }

    public static bool IsRecentSelfOrPetHit(Mob m)
    {
        if (m == null || !PickMob.IsTanSat) return false;
        global::Char myChar = global::Char.myCharz();
        if (myChar == null || HasOtherPlayerNearMob(m, 72)) return false;
        long now = mSystem.currentTimeMillis();
        if ((myChar.mobFocus == m || _lastAttackedMob == m) && now - _lastAttackAt <= 1200L)
        {
            return true;
        }
        if (GameEvents.Profile.IsPetMode)
        {
            global::Char pet = GameScr.findCharInMap(-myChar.charID);
            if (pet != null && (pet.mobFocus == m || (Res.abs(pet.cx - m.x) <= 96 && Res.abs(pet.cy - m.y) <= 96)))
            {
                return true;
            }
        }
        return false;
    }

    public enum TpyePickItem
    {
        CanNotPickItem,
        PickItemNormal,
        PickItemTDLT,
        PickItemTanSat
    }
}
