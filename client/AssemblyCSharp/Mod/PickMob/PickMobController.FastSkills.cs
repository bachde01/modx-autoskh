using AssemblyCSharp.Mod;
using System;
using System.Collections.Generic;
using System.Linq;
using static AssemblyCSharp.Mod.LoadData;

public partial class PickMobController
{
    private static readonly sbyte[] IdSkillsPunchOnly = new sbyte[] { 0, 2, 4 };
    private static readonly sbyte[] IdSkillsMeleeOnly = new sbyte[] { 0, 2, 4, 9, 17 };

    public static void OnProfileChanged(FarmProfile prof)
    {
        _lastFastSkill = null;
        string mode = (prof != null && !string.IsNullOrEmpty(prof.AttackSkillMode)) ? prof.AttackSkillMode : "punch_only";
        PickMob.IdSkillsTanSat.Clear();
        if (mode == "punch_only")
        {
            PickMob.IdSkillsTanSat.AddRange(IdSkillsPunchOnly);
        }
        else if (mode == "melee_only")
        {
            PickMob.IdSkillsTanSat.AddRange(IdSkillsMeleeOnly);
        }
        else
        {
            PickMob.IdSkillsTanSat.AddRange(new sbyte[] { 0, 1, 2, 3, 4, 5, 9, 17 });
        }
    }

    public static string GetActiveSkillLabel(global::Char myChar)
    {
        if (myChar == null) return "";
        Skill s = _lastFastSkill ?? myChar.myskill;
        string name = (s != null && s.template != null && !string.IsNullOrEmpty(s.template.name))
            ? s.template.name : "Chưa chọn";
        var prof = GameEvents.Profile;
        string mode = (prof != null && !string.IsNullOrEmpty(prof.AttackSkillMode)) ? prof.AttackSkillMode : "punch_only";
        if (mode == "punch_only") return name + " (Chỉ Đấm)";
        if (mode == "melee_only") return name + " (Đấm + Liên hoàn)";
        if (mode == "slots")
        {
            var sl = prof.AttackSkillSlots;
            string slTxt = (sl != null && sl.Count > 0) ? string.Join(",", sl.Select(x => x.ToString()).ToArray()) : "1";
            return name + " (Ô " + slTxt + ")";
        }
        return name + " (Tự động Đấm+Chưởng)";
    }

    private static bool IsFastAttackSkill(Skill s)
    {
        if (s == null || s.template == null) return false;
        sbyte id = s.template.id;
        if (IdSkillsCanNotAttack.Contains(id)) return false;
        if (id == 6 || id == 8 || id == 12 || id == 13 || id == 19 || id == 21) return false;
        int t = s.template.type;
        return t != 2 && t != 3 && t != 4;
    }

    private static bool HasAnySlotAttackSkill(FarmProfile prof)
    {
        if (prof == null || prof.AttackSkillSlots == null || GameScr.keySkill == null) return false;
        for (int i = 0; i < prof.AttackSkillSlots.Count; i++)
        {
            int idx = prof.AttackSkillSlots[i] - 1;
            if (idx >= 0 && idx < GameScr.keySkill.Length && IsFastAttackSkill(GameScr.keySkill[idx]))
            {
                return true;
            }
        }
        return false;
    }

    private static bool IsSkillAllowedByProfile(global::Char myChar, Skill s)
    {
        if (!IsFastAttackSkill(s)) return false;
        var prof = GameEvents.Profile;
        string mode = (prof != null && !string.IsNullOrEmpty(prof.AttackSkillMode)) ? prof.AttackSkillMode : "punch_only";
        sbyte id = s.template.id;

        if (mode == "punch_only")
        {
            return id == 0 || id == 2 || id == 4;
        }
        if (mode == "melee_only")
        {
            return id == 0 || id == 2 || id == 4 || id == 9 || id == 17;
        }
        if (mode == "slots")
        {
            if (prof == null || prof.AttackSkillSlots == null || prof.AttackSkillSlots.Count == 0 || !HasAnySlotAttackSkill(prof))
            {
                return id == 0 || id == 2 || id == 4;
            }
            for (int i = 0; i < prof.AttackSkillSlots.Count; i++)
            {
                int idx = prof.AttackSkillSlots[i] - 1;
                if (idx >= 0 && idx < GameScr.keySkill.Length &&
                    GameScr.keySkill[idx] != null && GameScr.keySkill[idx].template != null &&
                    GameScr.keySkill[idx].template.id == id)
                {
                    return true;
                }
            }
            return false;
        }
        return PickMob.IdSkillsTanSat.Count == 0 || PickMob.IdSkillsTanSat.Contains(id);
    }

    private static readonly List<Skill> _allowedSkillsBuffer = new List<Skill>(8);
    private static readonly SkillTemplate _skillLookupTmpl = new SkillTemplate();

    private static List<Skill> CollectAllowedAttackSkills(global::Char myChar)
    {
        _allowedSkillsBuffer.Clear();
        if (myChar == null) return _allowedSkillsBuffer;
        var prof = GameEvents.Profile;
        string mode = (prof != null && !string.IsNullOrEmpty(prof.AttackSkillMode)) ? prof.AttackSkillMode : "punch_only";

        if (mode == "slots" && prof != null && prof.AttackSkillSlots != null && GameScr.keySkill != null && HasAnySlotAttackSkill(prof))
        {
            for (int i = 0; i < prof.AttackSkillSlots.Count; i++)
            {
                int idx = prof.AttackSkillSlots[i] - 1;
                if (idx >= 0 && idx < GameScr.keySkill.Length)
                {
                    Skill sk = GameScr.keySkill[idx];
                    if (IsFastAttackSkill(sk) && !_allowedSkillsBuffer.Contains(sk))
                    {
                        _allowedSkillsBuffer.Add(sk);
                    }
                }
            }
            if (_allowedSkillsBuffer.Count > 0) return _allowedSkillsBuffer;
        }

        if (mode == "punch_only" || mode == "melee_only")
        {
            sbyte[] ids = (mode == "punch_only") ? IdSkillsPunchOnly : IdSkillsMeleeOnly;
            for (int i = 0; i < ids.Length; i++)
            {
                _skillLookupTmpl.id = ids[i];
                Skill s = myChar.getSkill(_skillLookupTmpl);
                if (IsFastAttackSkill(s) && !_allowedSkillsBuffer.Contains(s))
                {
                    _allowedSkillsBuffer.Add(s);
                }
            }
            return _allowedSkillsBuffer;
        }

        for (int i = 0; i < PickMob.IdSkillsTanSat.Count; i++)
        {
            _skillLookupTmpl.id = PickMob.IdSkillsTanSat[i];
            Skill s = myChar.getSkill(_skillLookupTmpl);
            if (IsFastAttackSkill(s) && !_allowedSkillsBuffer.Contains(s))
            {
                _allowedSkillsBuffer.Add(s);
            }
        }
        return _allowedSkillsBuffer;
    }

    // Tính nhịp hồi chiêu an toàn:
    // - Skill đặc biệt (7, 18, 20, 22, 23): coolDown + 500ms
    // - Skill đánh thường: max(415ms, (coolDown * 6) / 5)
    private static long GetSkillAttackDelayMs(Skill s)
    {
        if (s == null || s.template == null) return 415L;
        sbyte id = s.template.id;
        long cd = s.coolDown;
        if (id == 7 || id == 18 || id == 20 || id == 22 || id == 23)
        {
            return cd + 500L;
        }
        long scaled = cd * 6L;
        return scaled >= 2075L ? (scaled / 5L) : 415L;
    }

    private static bool IsSkillReadyFast(global::Char myChar, Skill s, long now)
    {
        if (!IsSkillAllowedByProfile(myChar, s)) return false;
        if (now - s.lastTimeUseThisSkill < GetSkillAttackDelayMs(s)) return false;
        s.paintCanNotUseSkill = false;
        return myChar.cMP >= GetManaUseSkill(s);
    }

    private static Skill GetFastSkillAttack(global::Char myChar, long now, bool hasTDLT, int distX, int distY)
    {
        var allowed = CollectAllowedAttackSkills(myChar);

        // 1. Khi không có TDLT và quái đang ở xa -> ưu tiên chiêu tầm xa (trong danh sách được phép) bắn tới khỏi cần tele!
        if (!hasTDLT && (distX > 70 || distY > 70))
        {
            Skill bestInRange = null;
            for (int i = 0; i < allowed.Count; i++)
            {
                Skill s = allowed[i];
                if (!IsSkillReadyFast(myChar, s, now)) continue;
                int rx = s.dx > 70 ? s.dx : 48;
                int ry = s.dy > 50 ? s.dy : 48;
                if (distX <= rx && distY <= ry)
                {
                    if (bestInRange == null || s.coolDown < bestInRange.coolDown)
                    {
                        bestInRange = s;
                    }
                }
            }
            if (bestInRange != null) return bestInRange;
        }

        // 2. Nếu chiêu hiện tại (hoặc _lastFastSkill) ĐƯỢC PHÉP & đã hồi xong -> dùng luôn (0 tốn gói selectSkill)
        if (myChar.myskill != null && IsSkillReadyFast(myChar, myChar.myskill, now))
        {
            return myChar.myskill;
        }
        if (_lastFastSkill != null && IsSkillReadyFast(myChar, _lastFastSkill, now))
        {
            return _lastFastSkill;
        }

        // 3. Chọn chiêu hồi NHANH NHẤT trong đúng tập chiêu người dùng chọn (tuyệt đối KHÔNG nhảy sang Chưởng nếu đã khóa Chỉ Đấm!)
        Skill best = null;
        for (int i = 0; i < allowed.Count; i++)
        {
            Skill s = allowed[i];
            if (!IsSkillReadyFast(myChar, s, now)) continue;
            if (best == null || s.coolDown < best.coolDown)
            {
                best = s;
            }
        }
        if (best != null) return best;

        // 4. Chỉ fallback sang vSkill nếu nhân vật không sở hữu bất kỳ skill nào trong tập được phép (tránh kẹt acc lạ)
        if (allowed.Count == 0 && myChar.vSkill != null)
        {
            for (int i = 0; i < myChar.vSkill.size(); i++)
            {
                Skill s = (Skill)myChar.vSkill.elementAt(i);
                if (!IsFastAttackSkill(s)) continue;
                if (now - s.lastTimeUseThisSkill < GetSkillAttackDelayMs(s)) continue;
                if (myChar.cMP < GetManaUseSkill(s)) continue;
                if (best == null || s.coolDown < best.coolDown)
                {
                    best = s;
                }
            }
        }
        return best;
    }
}
