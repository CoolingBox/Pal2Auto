// 文件：HookRunner.cs
// 描述：战斗内钩子派发器。
//
// 谁能挂钩子：**已经打出去的光环牌**（`Aura` + `Hooks`）。
// 手牌里的卡不派发钩子 —— 那样每张卡都要检查一遍，而且「没打出去的牌也有被动」很难解释给玩家。
//
// 防炸三条（Docs/钩子系统.md 第六节）：
//   1. 钩子执行期间不再派发同类钩子（_inHook 拦住递归）
//   2. 每场每张卡同类钩子最多派发 64 次
//   3. BattleEnd 不派发伤害类效果

using System;
using TinyFramework;
using System.Collections.Generic;

public static class HookRunner
{
    /// <summary>每场每张卡同类钩子的派发上限（防滚雪球把栈打穿）。</summary>
    public const int MaxDispatchPerHook = 64;

    /// <summary>一张已上场的光环牌的钩子实例。</summary>
    public sealed class ActiveHook
    {
        public HookRule Rule;
        public string SourceName;
        public int DispatchCount;
    }

    /// <summary>把一张光环牌的钩子登记到这一方身上。</summary>
    public static void Register(FighterState owner, CardConfig card)
    {
        if (owner == null || card == null || string.IsNullOrEmpty(card.Hooks))
        {
            return;
        }

        List<HookRule> rules = HookRule.Parse(card.Hooks);
        for (int i = 0; i < rules.Count; i++)
        {
            if (rules[i].IsRunHook)
            {
                // 一局内钩子不在这里管
                continue;
            }

            ActiveHook hook = new ActiveHook();
            hook.Rule = rules[i];
            hook.SourceName = card.Name;
            owner.ActiveHooks.Add(hook);
        }
    }

    /// <summary>
    /// 派发一次战斗内钩子。返回这次派发生成了哪些事件（给 UI 用）。
    /// `amount` 是上下文数值（受伤量、护体量…），部分钩子会用到（如反弹按比例）。
    /// </summary>
    public static void Dispatch(FighterState owner, FighterState foe, HookType hook, int amount,
        List<BattleEvent> events)
    {
        if (owner == null || foe == null || owner.ActiveHooks.Count == 0)
        {
            return;
        }
        if (owner.InHook)
        {
            // 钩子里再触发钩子：直接吞掉，不再递归
            return;
        }

        owner.InHook = true;
        for (int i = 0; i < owner.ActiveHooks.Count; i++)
        {
            ActiveHook active = owner.ActiveHooks[i];
            if (active.Rule.Hook != hook)
            {
                continue;
            }
            if (active.DispatchCount >= MaxDispatchPerHook)
            {
                continue;
            }

            active.DispatchCount++;
            ApplyEffect(owner, foe, active, amount, events, hook);
        }
        owner.InHook = false;
    }

    private static void ApplyEffect(FighterState owner, FighterState foe, ActiveHook active,
        int contextAmount, List<BattleEvent> events, HookType hook)
    {
        int value = active.Rule.Value;
        if (value <= 0)
        {
            return;
        }

        BattleEvent evt = new BattleEvent();
        evt.Side = SideOf(owner);
        evt.Text = "「" + active.SourceName + "」" + HookRule.EffectNames[active.Rule.Effect] + " +" + value;

        switch (active.Rule.Effect)
        {
            case HookEffectType.Damage:
                if (hook == HookType.BattleEnd)
                {
                    // 战斗已经结束，再掉血会污染胜负判定
                    return;
                }
                foe.Hp -= value;
                if (foe.Hp < 0)
                {
                    foe.Hp = 0;
                }
                evt.Kind = BattleEventType.Damage;
                evt.Value = value;
                break;

            case HookEffectType.Shield:
                owner.Shield += value;
                evt.Kind = BattleEventType.Shield;
                evt.Value = value;
                break;

            case HookEffectType.Heal:
                owner.Hp = Math.Min(owner.MaxHp, owner.Hp + value);
                evt.Kind = BattleEventType.Heal;
                evt.Value = value;
                break;

            case HookEffectType.Poison:
                foe.PoisonStacks += value;
                evt.Kind = BattleEventType.Poison;
                evt.Value = value;
                break;

            case HookEffectType.Haste:
                for (int i = 0; i < owner.ActiveSlots; i++)
                {
                    owner.Hand[i].Countdown = Math.Max(0f, owner.Hand[i].Countdown - value * 0.5f);
                }
                evt.Kind = BattleEventType.Haste;
                evt.Value = value;
                break;

            case HookEffectType.Slow:
                for (int i = 0; i < foe.ActiveSlots; i++)
                {
                    foe.Hand[i].Countdown += value * 0.5f;
                }
                evt.Kind = BattleEventType.Slow;
                evt.Value = value;
                break;

            default:
                // 一局内效果（Gold / Experience / MaxHp）不进战斗
                return;
        }

        events.Add(evt);
    }

    private static BattleSide SideOf(FighterState owner)
    {
        return owner.IsPlayer ? BattleSide.Player : BattleSide.Enemy;
    }
}
