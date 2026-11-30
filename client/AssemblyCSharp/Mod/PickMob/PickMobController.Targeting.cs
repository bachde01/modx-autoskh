using AssemblyCSharp.Mod;
using System;
using System.Collections.Generic;
using System.Linq;
using static AssemblyCSharp.Mod.LoadData;

public partial class PickMobController
{
    public static PickMobController.TpyePickItem GetTpyePickItem(ItemMap itemMap)
    {
        global::Char @char = global::Char.myCharz();
        if (itemMap == null || itemMap.template == null || @char == null || GameScr.vItemMap == null || !GameScr.vItemMap.contains(itemMap))
        {
            return PickMobController.TpyePickItem.CanNotPickItem;
        }
        bool flag = (itemMap.playerId == @char.charID || itemMap.playerId == -@char.charID || itemMap.playerId == -1) && (GameEvents.ItemMe(itemMap.template.id) || (itemMap.template.type >= 0 && itemMap.template.type <= 4));
        if (PickMob.IsItemMe && !flag)
        {
            return PickMobController.TpyePickItem.CanNotPickItem;
        }
        if (PickMob.IsLimitTimesPickItem && itemMap.countAutoPick > PickMob.TimesAutoPickItemMax)
        {
            return PickMobController.TpyePickItem.CanNotPickItem;
        }
        if (!PickMobController.FilterItemPick(itemMap))
        {
            return PickMobController.TpyePickItem.CanNotPickItem;
        }
        if (Res.abs(@char.cx - itemMap.xEnd) < 50 && Res.abs(@char.cy - itemMap.yEnd) < 50)
        {
            return PickMobController.TpyePickItem.PickItemNormal;
        }
        if (ItemTime.isExistItem(4387))
        {
            return PickMobController.TpyePickItem.PickItemTDLT;
        }
        if (PickMob.IsTanSat)
        {
            return PickMobController.TpyePickItem.PickItemTanSat;
        }
        return PickMobController.TpyePickItem.CanNotPickItem;
    }

    public static bool FilterItemPick(ItemMap itemMap)
    {
        if (itemMap == null || itemMap.template == null) return false;
        return (PickMob.IdItemPicks.Count == 0 || PickMob.IdItemPicks.Contains(itemMap.template.id)) && (PickMob.IdItemBlocks.Count == 0 || !PickMob.IdItemBlocks.Contains(itemMap.template.id)) && (PickMob.TypeItemPicks.Count == 0 || PickMob.TypeItemPicks.Contains(itemMap.template.type)) && (PickMob.TypeItemBlock.Count == 0 || !PickMob.TypeItemBlock.Contains(itemMap.template.type));
    }

    public static Mob GetMobTanSat()
    {
        Mob result = null;
        int num = int.MaxValue;
        global::Char @char = global::Char.myCharz();
        if (@char == null || GameScr.vMob == null) return null;
        for (int i = 0; i < GameScr.vMob.size(); i++)
        {
            Mob mob = (Mob)GameScr.vMob.elementAt(i);
            if (mob == null) continue;
            int num2 = (mob.xFirst - @char.cx) * (mob.xFirst - @char.cx) + (mob.yFirst - @char.cy) * (mob.yFirst - @char.cy);
            if (!(mob is NewBoss) && PickMobController.IsMobTanSat(mob) && num2 < num)
            {
                result = mob;
                num = num2;
            }
        }
        return result;
    }

    public static Mob GetMobNext()
    {
        Mob result = null;
        long num = mSystem.currentTimeMillis();
        if (GameScr.vMob == null) return null;
        for (int i = 0; i < GameScr.vMob.size(); i++)
        {
            Mob mob = (Mob)GameScr.vMob.elementAt(i);
            if (mob != null && PickMobController.IsMobNext(mob) && mob.timeLastDie < num)
            {
                result = mob;
                num = mob.timeLastDie;
            }
        }
        return result;
    }

    public static bool IsMobTanSat(Mob mob)
    {
        if (mob == null || mob.status == 0 || mob.status == 1 || mob.hp <= 0 || mob.mobName == "" || mob.mobName == " " || mob.isMobMe || mob.isBigBoss())
        {
            return false;
        }
        return mob.levelBoss == 0 && PickMobController.FilterMobTanSat(mob);
    }

    public static bool IsMobNext(Mob mob)
    {
        if (mob == null || mob.isMobMe)
        {
            return false;
        }
        if (!PickMobController.FilterMobTanSat(mob))
        {
            return false;
        }
        if (PickMob.IsNeSieuQuai && !ItemTime.isExistItem(4387) && mob.getTemplate() != null && mob.getTemplate().hp >= 3000)
        {
            if (mob.levelBoss != 0)
            {
                Mob mob2 = null;
                bool flag = false;
                for (int i = 0; i < GameScr.vMob.size(); i++)
                {
                    mob2 = (Mob)GameScr.vMob.elementAt(i);
                    if (mob2.countDie == 10 && (mob2.status == 0 || mob2.status == 1))
                    {
                        flag = true;
                        break;
                    }
                }
                if (!flag)
                {
                    return false;
                }
                mob.timeLastDie = mob2.timeLastDie;
            }
            else if (mob.countDie == 10 && (mob.status == 0 || mob.status == 1))
            {
                return false;
            }
        }
        return true;
    }

    public static bool FilterMobTanSat(Mob mob)
    {
        return (PickMob.IdMobsTanSat.Count == 0 || PickMob.IdMobsTanSat.Contains(mob.mobId)) && (PickMob.TypeMobsTanSat.Count == 0 || PickMob.TypeMobsTanSat.Contains(mob.templateId));
    }

    public static Skill GetSkillAttack()
    {
        global::Char myChar = global::Char.myCharz();
        var allowed = CollectAllowedAttackSkills(myChar);
        Skill skill = null;
        for (int i = 0; i < allowed.Count; i++)
        {
            Skill skill2 = allowed[i];
            if (PickMobController.IsSkillBetter(skill2, skill))
            {
                skill = skill2;
            }
        }
        return skill;
    }

    public static bool IsSkillBetter(Skill SkillBetter, Skill skill)
    {
        if (SkillBetter == null)
        {
            return false;
        }
        if (!PickMobController.CanUseSkill(SkillBetter))
        {
            return false;
        }
        bool flag = skill != null && ((SkillBetter.template.id == 17 && skill.template.id == 2) || (SkillBetter.template.id == 9 && skill.template.id == 0));
        return skill == null || skill.coolDown < SkillBetter.coolDown || flag;
    }

    public static bool CanUseSkill(Skill skill)
    {
        if (skill == null || skill.template == null || global::Char.myCharz() == null) return false;
        if (mSystem.currentTimeMillis() - skill.lastTimeUseThisSkill > (long)skill.coolDown)
        {
            skill.paintCanNotUseSkill = false;
        }
        return (!skill.paintCanNotUseSkill || PickMobController.IdSkillsMelee.Contains(skill.template.id)) && !PickMobController.IdSkillsCanNotAttack.Contains(skill.template.id) && global::Char.myCharz().cMP >= PickMobController.GetManaUseSkill(skill);
    }

    public static int GetManaUseSkill(Skill skill)
    {
        if (skill == null || skill.template == null || global::Char.myCharz() == null) return 0;
        if (skill.template.manaUseType == 2)
        {
            return 1;
        }
        if (skill.template.manaUseType == 1)
        {
            return (int)((long)skill.manaUse * global::Char.myCharz().cMPFull / 100L);
        }
        return skill.manaUse;
    }

    public static int GetYsd(int xsd)
    {
        Char myChar = Char.myCharz();
        int dmin = TileMap.pxh;
        int d;
        int ysdBest = -1;
        for (int i = 24; i < TileMap.pxh; i += 24)
        {
            if (TileMap.tileTypeAt(xsd, i, 2))
            {
                d = Res.abs(i - myChar.cy);
                if (d < dmin)
                {
                    dmin = d;
                    ysdBest = i;
                }
            }
        }
        return ysdBest;
    }

    public static int[] GetPointYsdMax(int xStart, int xEnd)
    {
        int ysdMin = TileMap.pxh;
        int x = -1;

        if (xStart > xEnd)
        {
            for (int i = xEnd; i < xStart; i += 24)
            {
                int ysd = GetYsd(i);
                if (ysd < ysdMin)
                {
                    ysdMin = ysd;
                    x = i;
                }
            }
        }
        else
        {
            for (int i = xEnd; i > xStart; i -= 24)
            {
                int ysd = GetYsd(i);
                if (ysd < ysdMin)
                {
                    ysdMin = ysd;
                    x = i;
                }
            }
        }
        int[] vs = { x, ysdMin };
        return vs;
    }
}
