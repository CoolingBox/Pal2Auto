// 文件：CardColors.cs
// 描述：卡面的颜色编码唯一出处 —— 大卡（玩家手牌）、小卡（敌方手牌）、伤害飘字都从这里取色，
//       避免同一个效果在三个地方三种颜色。

using System.Collections.Generic;
using Godot;

public static class CardColors
{
    /// <summary>主色：按卡牌定位（Type）取，法术按元素色。
    /// 不按"数值最大"判定——蛇涎蛊挂了 3 点伤害，但它的身份是毒，边框该是绿。</summary>
    public static Color PrimaryColor(CardConfig card)
    {
        if (card.MultiCount > 1)
        {
            return UiKit.MultiMagenta;
        }
        if (card.HasteCount > 0)
        {
            return UiKit.HasteGreen;
        }
        if (card.FreezeCount > 0)
        {
            return UiKit.FreezeIce;
        }
        if (card.SlowCount > 0)
        {
            return UiKit.SlowBlue;
        }
        if (card.ChargeCount > 0)
        {
            return UiKit.ChargeGold;
        }

        if (card.Type == CardType.Spell)
        {
            return ElementColor(card.Element);
        }
        if (card.Type == CardType.Guard)
        {
            return UiKit.ShieldGold;
        }
        if (card.Type == CardType.Heal)
        {
            return UiKit.HealGreen;
        }
        if (card.Type == CardType.Poison)
        {
            return UiKit.PoisonGreen;
        }
        if (card.Type == CardType.Support)
        {
            return UiKit.HandTeal;
        }

        return UiKit.DamageRed;
    }

    public static Color ElementColor(SpellElement element)
    {
        if (element == SpellElement.Fire)
        {
            return UiKit.FireOrange;
        }
        if (element == SpellElement.Ice)
        {
            return UiKit.IceCyan;
        }
        if (element == SpellElement.Thunder)
        {
            return UiKit.ThunderLilac;
        }
        return UiKit.FireOrange;
    }

    public static string ElementName(SpellElement element)
    {
        if (element == SpellElement.Fire)
        {
            return "火";
        }
        if (element == SpellElement.Ice)
        {
            return "冰";
        }
        if (element == SpellElement.Thunder)
        {
            return "雷";
        }
        return "术";
    }

    /// <summary>这张牌带的效果色，按"攻 → 术 → 守 → 疗 → 毒 → 破"排序。</summary>
    public static Color[] EffectColors(CardConfig card)
    {
        Color[] buffer = new Color[6];
        int count = 0;

        if (card.HandSelf != 0 || card.HandFoe != 0)
        {
            buffer[count] = UiKit.HandTeal;
            count++;
        }
        if (card.Damage > 0)
        {
            buffer[count] = UiKit.DamageRed;
            count++;
        }
        if (card.Spell > 0)
        {
            buffer[count] = ElementColor(card.Element);
            count++;
        }
        if (card.Shield > 0)
        {
            buffer[count] = UiKit.ShieldGold;
            count++;
        }
        if (card.Heal > 0)
        {
            buffer[count] = UiKit.HealGreen;
            count++;
        }
        if (card.Poison > 0)
        {
            buffer[count] = UiKit.PoisonGreen;
            count++;
        }
        if (card.Expose > 0)
        {
            buffer[count] = UiKit.ExposeViolet;
            count++;
        }

        Color[] result = new Color[count];
        for (int i = 0; i < count; i++)
        {
            result[i] = buffer[i];
        }
        return result;
    }

    /// <summary>大卡上的彩色标签，复合牌会并排显示多个。</summary>
    public static string BuildEffectText(CardConfig card)
    {
        string text = "";

        if (card.MultiCount > 1)
        {
            text += Tag(UiKit.MultiMagenta, "重" + card.MultiCount);
        }
        // 时机标签一律带范围前缀（我 / 敌 / 双），张数为 0 写"全"——卡面自己说清楚打给谁
        if (card.HasteTime > 0f)
        {
            text += Tag(UiKit.HasteGreen,
                ScopeWord(card.Scope) + "速" + Amount(card.HasteCount) + "·" + Short(card.HasteTime) + "s");
        }
        if (card.SlowTime > 0f)
        {
            text += Tag(UiKit.SlowBlue,
                ScopeWord(card.Scope) + "缓" + Amount(card.SlowCount) + "·" + Short(card.SlowTime) + "s");
        }
        if (card.FreezeTime > 0f)
        {
            text += Tag(UiKit.FreezeIce,
                ScopeWord(card.Scope) + "冻" + Amount(card.FreezeCount) + "·" + Short(card.FreezeTime) + "s");
        }
        if (card.HasKeyword(CardKeyword.Charge))
        {
            text += Tag(UiKit.ChargeGold, ScopeWord(card.Scope) + "充" + Amount(card.ChargeCount));
        }

        if (card.HandSelf != 0 || card.HandFoe != 0)
        {
            text += Tag(UiKit.HandTeal, HandBody(card));
        }
        if (card.Damage > 0)
        {
            text += Tag(UiKit.DamageRed, "攻 " + card.Damage);
        }
        if (card.Spell > 0)
        {
            text += Tag(ElementColor(card.Element), ElementName(card.Element) + " " + card.Spell);
        }
        if (card.Shield > 0)
        {
            text += Tag(UiKit.ShieldGold, "守 " + card.Shield);
        }
        if (card.Heal > 0)
        {
            text += Tag(UiKit.HealGreen, "疗 " + card.Heal);
        }
        if (card.Poison > 0)
        {
            text += Tag(UiKit.PoisonGreen, "毒 " + card.Poison);
        }
        if (card.Expose > 0)
        {
            text += Tag(UiKit.ExposeViolet, "破 " + card.Expose);
        }

        // 成长卡（淬炼/药性）：本场每打出一次就强一点，卡面要标出来
        if (card.HasTag("Growth"))
        {
            text += Tag(UiKit.HealGreen, "成长");
        }

        // 阵法位（玄门阵图）：本身没有数值，卡面得说清它干嘛用的
        if (card.HasTag("FormationSlot"))
        {
            text += Tag(UiKit.Gold, "布阵·" + (card.PriorityDraw ? "先发" : "阵图"));
        }

        // 钩子：卡面只放第一条（位置有限），完整列表在 tooltip 里
        List<HookRule> hooks = HookRule.Parse(card.Hooks);
        if (hooks.Count > 0)
        {
            string hookText = "◈" + HookShort(hooks[0]);
            if (hooks.Count > 1)
            {
                hookText += "+" + (hooks.Count - 1);
            }
            text += Tag(UiKit.Gold, hookText);
        }

        return text.TrimEnd();
    }

    /// <summary>
    /// 把描述里的占位符替换成**校准后的实际数值**（按阶放大 + 附魔 + 局内差值）。
    ///
    /// 为什么用占位符而不是写死数字：数值随阶变化，写死的数字在别的阶上一定是错的。
    /// 为什么入参是 RunCard 而不是 CardConfig：只有 RunCard 知道「这张是金阶、被百炼台改过 +2、还附了锋锐」。
    ///
    /// 支持的位：{dmg} {shield} {heal} {poison} {haste} {multi} {cd}
    /// </summary>
    public static string ResolveDesc(RunCard card)
    {
        if (card == null || card.Config == null)
        {
            return "";
        }

        string desc = card.Config.Desc;
        if (string.IsNullOrEmpty(desc) || desc.IndexOf('{') < 0)
        {
            return desc;
        }

        desc = desc.Replace("{dmg}", card.Damage.ToString());
        desc = desc.Replace("{shield}", card.Shield.ToString());
        desc = desc.Replace("{heal}", card.Heal.ToString());
        desc = desc.Replace("{poison}", card.Poison.ToString());
        desc = desc.Replace("{expose}", card.Config.Expose.ToString());

        CardConfig cfg = card.Config;
        desc = desc.Replace("{haste}", cfg.HasteTime.ToString("0.0"));
        desc = desc.Replace("{multi}", (cfg.MultiCount > 0 ? cfg.MultiCount : 1).ToString());
        desc = desc.Replace("{cd}", cfg.Countdown.ToString("0.0"));
        return desc;
    }

    /// <summary>战斗内没有 RunCard（只有按阶展开后的 CardConfig），用这个版本。</summary>
    public static string ResolveDesc(CardConfig card)
    {
        if (card == null)
        {
            return "";
        }
        string desc = card.Desc;
        if (string.IsNullOrEmpty(desc) || desc.IndexOf('{') < 0)
        {
            return desc;
        }
        desc = desc.Replace("{dmg}", card.Damage.ToString());
        desc = desc.Replace("{shield}", card.Shield.ToString());
        desc = desc.Replace("{heal}", card.Heal.ToString());
        desc = desc.Replace("{poison}", card.Poison.ToString());
        desc = desc.Replace("{expose}", card.Expose.ToString());
        desc = desc.Replace("{haste}", card.HasteTime.ToString("0.0"));
        desc = desc.Replace("{multi}", (card.MultiCount > 0 ? card.MultiCount : 1).ToString());
        desc = desc.Replace("{cd}", card.Countdown.ToString("0.0"));
        return desc;
    }

    /// <summary>tooltip 用的完整钩子说明：每条一行「◈ 自己出牌：护体 +3」。</summary>
    public static string HookDetail(CardConfig card)
    {
        List<HookRule> hooks = HookRule.Parse(card.Hooks);
        if (hooks.Count == 0)
        {
            return "";
        }

        string text = "\n";
        for (int i = 0; i < hooks.Count; i++)
        {
            text += "◈ " + hooks[i].Describe() + "\n";
        }
        return text;
    }

    /// <summary>钩子的卡面缩写：`出牌+3守`。卡面只有一行位置，所以用最短的字。</summary>
    public static string HookShort(HookRule rule)
    {
        string when = HookShortName(rule);
        string what = EffectShortName(rule);
        if (rule.Effect == HookEffectType.ClearCountdown)
        {
            return when + "·清零";
        }
        return when + "+" + rule.Value + what;
    }

    private static string HookShortName(HookRule rule)
    {
        if (rule.IsRunHook)
        {
            switch (rule.RunHook)
            {
                case RunHookType.DayStart: return "日始";
                case RunHookType.DayEnd: return "日终";
                case RunHookType.EncounterWin: return "遭遇胜";
                case RunHookType.NemesisWin: return "宿敌胜";
                case RunHookType.CardAdded: return "得卡";
                case RunHookType.LevelUp: return "升级";
                case RunHookType.Purchase: return "消费";
                case RunHookType.Enchant: return "附魔";
                default: return "—";
            }
        }

        switch (rule.Hook)
        {
            case HookType.BattleStart: return "开局";
            case HookType.SelfPlay: return "出牌";
            case HookType.AllyPlay: return "友出";
            case HookType.EnemyPlay: return "敌出";
            case HookType.SelfHit: return "命中";
            case HookType.SelfHurt: return "挨打";
            case HookType.ShieldGain: return "得守";
            case HookType.HealGain: return "得疗";
            case HookType.Kill: return "击杀";
            case HookType.Fatigue: return "力歇";
            case HookType.Cycle: return "转圈";
            case HookType.BattleEnd: return "战终";
            case HookType.FreezeDealt: return "冻人";
            case HookType.FreezeReceived: return "被冻";
            case HookType.FreezeThis: return "本卡冻";
            case HookType.SlowDealt: return "拖人";
            case HookType.SlowReceived: return "被拖";
            case HookType.SlowThis: return "本卡拖";
            case HookType.HasteDealt: return "加速";
            case HookType.HasteReceived: return "被加速";
            case HookType.HasteThis: return "本卡速";
            case HookType.PoisonDealt: return "下毒";
            case HookType.PoisonReceived: return "中毒";
            case HookType.ChargeDealt: return "充能";
            case HookType.ChargeReceived: return "被充";
            case HookType.ChargeThis: return "本卡充";
            case HookType.KillDealt: return "击杀";
            case HookType.KilledBy: return "阵亡";
            default: return "—";
        }
    }

    private static string EffectShortName(HookRule rule)
    {
        switch (rule.Effect)
        {
            case HookEffectType.Damage: return "伤";
            case HookEffectType.Shield: return "守";
            case HookEffectType.Heal: return "疗";
            case HookEffectType.Poison: return "毒";
            case HookEffectType.Haste: return "速";
            case HookEffectType.Slow: return "缓";
            case HookEffectType.Gold: return "两";
            case HookEffectType.Experience: return "阅";
            case HookEffectType.MaxHp: return "血";
            case HookEffectType.DamagePercent: return "伤%";
            case HookEffectType.ShieldPercent: return "守%";
            default: return "";
        }
    }

    /// <summary>上场数标签的正文：我+1 / 敌-1 / 双+1，限时的再加 ·6s。</summary>
    public static string HandBody(CardConfig card)
    {
        string body;
        if (card.HandSelf != 0 && card.HandFoe != 0 && card.HandSelf == card.HandFoe)
        {
            body = "双" + Sign(card.HandSelf);
        }
        else if (card.HandSelf != 0 && card.HandFoe == 0)
        {
            body = "我" + Sign(card.HandSelf);
        }
        else if (card.HandFoe != 0 && card.HandSelf == 0)
        {
            body = "敌" + Sign(card.HandFoe);
        }
        else
        {
            body = "我" + Sign(card.HandSelf) + " 敌" + Sign(card.HandFoe);
        }

        if (card.HandTime > 0f)
        {
            body += "·" + card.HandTime.ToString("0") + "s";
        }

        return body;
    }

    private static string ScopeName(TimingScope scope)
    {
        if (scope == TimingScope.Foe)
        {
            return "敌方";
        }
        if (scope == TimingScope.Both)
        {
            return "双方";
        }
        return "我方";
    }

    private static string CountName(int count)
    {
        if (count <= 0)
        {
            return "全体";
        }
        return count + " 张";
    }

    /// <summary>范围前缀：我 / 敌 / 双。</summary>
    public static string ScopeWord(TimingScope scope)
    {
        if (scope == TimingScope.Foe)
        {
            return "敌";
        }
        if (scope == TimingScope.Both)
        {
            return "双";
        }
        return "我";
    }

    /// <summary>张数，0 表示该范围全体。</summary>
    public static string Amount(int count)
    {
        if (count <= 0)
        {
            return "全";
        }
        return count.ToString();
    }

    /// <summary>秒数去掉多余的 .0：6 秒写 "6"，2.5 秒写 "2.5"。</summary>
    private static string Short(float seconds)
    {
        return seconds.ToString("0.#");
    }

    private static string Sign(int value)
    {
        if (value > 0)
        {
            return "+" + value;
        }
        return value.ToString();
    }

    private static string Tag(Color color, string content)
    {
        return "[color=#" + color.ToHtml(false) + "]" + content + "[/color]  ";
    }

    /// <summary>把底色朝主色偏一点：卡面能一眼看出是攻牌还是守牌，又不至于像色卡。</summary>
    public static Color Tint(Color baseColor, Color accent, float amount)
    {
        return new Color(
            baseColor.R + (accent.R - baseColor.R) * amount,
            baseColor.G + (accent.G - baseColor.G) * amount,
            baseColor.B + (accent.B - baseColor.B) * amount,
            baseColor.A);
    }

    /// <summary>纯文本摘要，给悬浮提示用。</summary>
    public static string EffectSummary(CardConfig card)
    {
        string summary = "";
        if (card.MultiCount > 1)
        {
            summary += "多重 " + card.MultiCount + "　";
        }
        if (card.HasteTime > 0f)
        {
            summary += ScopeName(card.Scope) + "加速 " + CountName(card.HasteCount) + " " +
                       Short(card.HasteTime) + " 秒　";
        }
        if (card.SlowTime > 0f)
        {
            summary += ScopeName(card.Scope) + "减速 " + CountName(card.SlowCount) + " " +
                       Short(card.SlowTime) + " 秒　";
        }
        if (card.FreezeTime > 0f)
        {
            summary += ScopeName(card.Scope) + "冰冻 " + CountName(card.FreezeCount) + " " +
                       Short(card.FreezeTime) + " 秒　";
        }
        if (card.HasKeyword(CardKeyword.Charge))
        {
            summary += ScopeName(card.Scope) + "充能 " + CountName(card.ChargeCount) + "　";
        }
        if (card.HandSelf != 0 || card.HandFoe != 0)
        {
            summary += "上场 " + HandBody(card) + "　";
        }
        if (card.Damage > 0)
        {
            summary += "攻 " + card.Damage + "　";
        }
        if (card.Spell > 0)
        {
            summary += ElementName(card.Element) + " " + card.Spell + "　";
        }
        if (card.Shield > 0)
        {
            summary += "守 " + card.Shield + "　";
        }
        if (card.Heal > 0)
        {
            summary += "疗 " + card.Heal + "　";
        }
        if (card.Poison > 0)
        {
            summary += "毒 " + card.Poison + "　";
        }
        if (card.Expose > 0)
        {
            summary += "破绽 " + card.Expose + "　";
        }
        if (card.IgnoreShield)
        {
            summary += "无视护体　";
        }

        return summary.TrimEnd();
    }
}
