// 文件：HookType.cs
// 描述：钩子的两个作用域与效果类型。
//
// 设计取舍见 Docs/钩子系统.md。这里的枚举顺序不重要，重要的是「触发时机」的唯一性 ——
// 同一个时机只能有一个枚举值，否则以后的卡会一半挂 A 一半挂 B，读代码的人要去翻两处。

using System;
using TinyFramework;
using System.Collections.Generic;

/// <summary>战斗内钩子：一场战斗内有效，由 DeckBattle 派发。</summary>
public enum HookType
{
    None = 0,
    BattleStart,   // 战斗开始（双方手牌已抽满）
    SelfPlay,      // 自己打出一张牌（含这张牌自己）
    AllyPlay,      // 其他牌被打出
    SelfHit,       // 自己造成伤害
    SelfHurt,      // 自己受到伤害
    ShieldGain,    // 自己获得护体
    HealGain,      // 自己获得治疗
    EnemyPlay,     // 敌方打出一张牌
    Kill,          // 击杀敌方
    Fatigue,       // 力歇每跳（自己那一下）
    Cycle,         // 抽牌堆洗回（牌组走完一圈）
    BattleEnd,     // 战斗结束

    // —— v2 三态（2026-11-30）：同一件事分「施加方 / 承受方 / 本卡」——
    FreezeDealt,     // 我冻住了别人
    FreezeReceived,  // 我被冻住了
    FreezeThis,      // **本卡**被冻住了（单卡粒度，挂在槽位上）
    SlowDealt,       // 我减速了别人
    SlowReceived,    // 我被减速
    SlowThis,        // 本卡被减速
    HasteDealt,      // 我加速了队友
    HasteReceived,   // 我被加速
    HasteThis,       // 本卡被加速
    PoisonDealt,     // 我给别人上毒
    PoisonReceived,  // 我中毒
    // 注：毒没有「本卡中毒」—— 毒是叠在人身上的（FighterState.PoisonStacks），
    // 不是叠在某张牌上。给单卡加毒这个概念本身不成立。
    ChargeDealt,     // 我给别人充能
    ChargeReceived,  // 我被充能
    ChargeThis,      // 本卡被充能
    KillDealt,       // 我击杀了
    KilledBy,        // 我被击杀
}

/// <summary>一局内钩子：跨战斗，由 RunManager 派发。</summary>
public enum RunHookType
{
    None = 0,
    DayStart,      // 每天开始（日俸之后）
    DayEnd,        // 当天最后一个时辰结算完
    EncounterWin,  // 普通遭遇胜利
    NemesisWin,    // 宿敌战胜利
    CardAdded,     // 新卡进入牌组
    LevelUp,       // 阅历升级
    Purchase,      // 集市消费
    Enchant,       // 淬炉附魔
}

/// <summary>钩子触发后做什么。</summary>
public enum HookEffectType
{
    None = 0,
    Damage,      // 对敌造成伤害
    Shield,      // 自己得护体
    Heal,        // 自己回血
    Poison,      // 敌方叠毒
    Haste,       // 自己手牌加速
    Slow,        // 敌方手牌减速
    Gold,        // 得银两（一局内）
    Experience,  // 得阅历（一局内）
    MaxHp,       // 气血上限（一局内）
    DamagePercent,  // 按上下文数值的百分比造成伤害（v2）
    ShieldPercent,  // 按上下文数值的百分比给护体
    ClearCountdown, // 蓄积清零（本卡被冻时「挣扎一下」）
}

/// <summary>
/// 钩子触发时带上的上下文。效果实现可以拿它算比例（比如「反弹受伤害的 30%」）。
/// </summary>
public sealed class HookContext
{
    /// <summary>施加方。</summary>
    public FighterState Actor;
    /// <summary>承受方。</summary>
    public FighterState Target;
    /// <summary>涉及的槽位（`*This` 类钩子靠它定位「哪张牌」）。</summary>
    public int Slot = -1;
    /// <summary>本次数值（冻了几秒、受了几点伤）。</summary>
    public int Value;
    /// <summary>触发源，用来防递归。</summary>
    public HookType Trigger;

    public static HookContext Of(FighterState actor, FighterState target, int value, HookType trigger)
    {
        HookContext ctx = new HookContext();
        ctx.Actor = actor;
        ctx.Target = target;
        ctx.Value = value;
        ctx.Trigger = trigger;
        return ctx;
    }
}

/// <summary>
/// 一条钩子规则：`SelfHit|Poison,1` 这样的字符串解析出来。
/// 一张卡可以挂多条，用 `;` 分隔。
/// </summary>
public sealed class HookRule
{
    public HookType Hook;
    public RunHookType RunHook;
    public HookEffectType Effect;
    public int Value;

    /// <summary>这条规则属于战斗内还是一局内（由解析时用的是哪个枚举决定）。</summary>
    public bool IsRunHook;

    public static Dictionary<HookEffectType, string> EffectNames = new Dictionary<HookEffectType, string>
    {
        { HookEffectType.Damage, "伤害" },
        { HookEffectType.Shield, "护体" },
        { HookEffectType.Heal, "治疗" },
        { HookEffectType.Poison, "中毒" },
        { HookEffectType.Haste, "加速" },
        { HookEffectType.Slow, "减速" },
        { HookEffectType.Gold, "银两" },
        { HookEffectType.Experience, "阅历" },
        { HookEffectType.MaxHp, "气血上限" },
        { HookEffectType.DamagePercent, "伤害%" },
        { HookEffectType.ShieldPercent, "护体%" },
        { HookEffectType.ClearCountdown, "清空蓄势" },
    };

    /// <summary>
    /// 解析 `"SelfHit|Poison,1;SelfPlay|Shield,2"`。
    /// 非法条目只记一条警告并跳过 —— 一张卡配错一条不该让整张卡进不了游戏。
    /// </summary>
    public static List<HookRule> Parse(string text)
    {
        List<HookRule> rules = new List<HookRule>();
        if (string.IsNullOrEmpty(text))
        {
            return rules;
        }

        string[] entries = text.Split(';');
        for (int i = 0; i < entries.Length; i++)
        {
            string entry = entries[i].Trim();
            if (entry.Length == 0)
            {
                continue;
            }

            string[] parts = entry.Split('|');
            if (parts.Length != 2)
            {
                TinyLog.Warn("Hook", "条目格式应为 时机|效果,数值：" + entry);
                continue;
            }

            string[] effectParts = parts[1].Split(',');
            if (effectParts.Length != 2)
            {
                TinyLog.Warn("Hook", "效果格式应为 效果,数值：" + entry);
                continue;
            }

            HookRule rule = new HookRule();
            rule.Value = 0;
            if (!int.TryParse(effectParts[1].Trim(), out rule.Value))
            {
                TinyLog.Warn("Hook", "数值不是整数：" + entry);
                continue;
            }

            string effectName = effectParts[0].Trim();
            HookEffectType effect;
            if (!Enum.TryParse(effectName, out effect))
            {
                TinyLog.Warn("Hook", "未知效果：" + effectName);
                continue;
            }
            rule.Effect = effect;

            string hookName = parts[0].Trim();
            HookType battleHook;
            RunHookType runHook;
            if (Enum.TryParse(hookName, out battleHook))
            {
                rule.Hook = battleHook;
                rule.IsRunHook = false;
                rules.Add(rule);
                continue;
            }
            if (Enum.TryParse(hookName, out runHook))
            {
                rule.RunHook = runHook;
                rule.IsRunHook = true;
                rules.Add(rule);
                continue;
            }

            TinyLog.Warn("Hook", "未知钩子：" + hookName);
        }

        return rules;
    }

    /// <summary>是不是「本卡」类钩子（改手牌槽位的那几种）。</summary>
    public bool IsThisHook
    {
        get
        {
            return Hook == HookType.FreezeThis || Hook == HookType.SlowThis ||
                   Hook == HookType.HasteThis || Hook == HookType.ChargeThis;
        }
    }

    /// <summary>给人看的一行说明（卡片详情页用）。</summary>
    public string Describe()
    {
        string when = IsRunHook ? RunHookNames( RunHook) : BattleHookNames(Hook);
        string what = EffectNames.ContainsKey(Effect) ? EffectNames[Effect] : Effect.ToString();
        return when + "：" + what + " +" + Value;
    }

    private static string BattleHookNames(HookType hook)
    {
        switch (hook)
        {
            case HookType.BattleStart: return "战斗开始";
            case HookType.SelfPlay: return "自己出牌";
            case HookType.AllyPlay: return "队友出牌";
            case HookType.SelfHit: return "造成伤害";
            case HookType.SelfHurt: return "受到伤害";
            case HookType.ShieldGain: return "获得护体";
            case HookType.HealGain: return "获得治疗";
            case HookType.EnemyPlay: return "敌方出牌";
            case HookType.Kill: return "击杀";
            case HookType.Fatigue: return "力歇";
            case HookType.Cycle: return "牌组循环";
            case HookType.BattleEnd: return "战斗结束";
            case HookType.FreezeDealt: return "冻住他人";
            case HookType.FreezeReceived: return "被冻住";
            case HookType.FreezeThis: return "本卡被冻";
            case HookType.SlowDealt: return "拖慢他人";
            case HookType.SlowReceived: return "被拖慢";
            case HookType.SlowThis: return "本卡被拖慢";
            case HookType.HasteDealt: return "加速他人";
            case HookType.HasteReceived: return "被加速";
            case HookType.HasteThis: return "本卡被加速";
            case HookType.PoisonDealt: return "上毒";
            case HookType.PoisonReceived: return "中毒";
            case HookType.ChargeDealt: return "充能他人";
            case HookType.ChargeReceived: return "被充能";
            case HookType.ChargeThis: return "本卡被充能";
            case HookType.KillDealt: return "击杀";
            case HookType.KilledBy: return "被击杀";
            default: return "—";
        }
    }

    private static string RunHookNames(RunHookType hook)
    {
        switch (hook)
        {
            case RunHookType.DayStart: return "每天开始";
            case RunHookType.DayEnd: return "每天结束";
            case RunHookType.EncounterWin: return "遭遇胜利";
            case RunHookType.NemesisWin: return "宿敌胜利";
            case RunHookType.CardAdded: return "获得新卡";
            case RunHookType.LevelUp: return "升级";
            case RunHookType.Purchase: return "消费";
            case RunHookType.Enchant: return "附魔";
            default: return "—";
        }
    }
}
