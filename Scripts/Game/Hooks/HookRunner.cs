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
    // 以前这里有个 MaxDispatchPerHook = 64（每场每卡同类钩子的总量上限）。
    // 2026-12-01 去掉：限流（MinInterval 0.25 秒 + MaxQueued 4）已经管住了频率，
    // 总量上限反而会把正常战斗掐断 —— 实测战鼓 40 秒的战斗就到 64 次，
    // 后半场钩子直接失效，卡的实际收益被砍掉三分之一。
    //
    // 现在唯一的频率约束就是限流本身：最多 4 次/秒，一场 180 秒也就 720 次。

    /// <summary>
    /// 同一张卡的同一条钩子，两次触发之间至少隔这么久（秒）。
    /// 防的是自激：破枷被冻→清零→立刻再打→再被冻，没有间隔就会在一帧里循环几十次。
    /// </summary>
    public const float MinInterval = 0.25f;

    /// <summary>
    /// 间隔内触发的请求进队列，最多存这么多次；超出丢弃（不补发）。
    ///
    /// 从 4 降到 2（2026-12-01）：排 4 个意味着一次集中触发后，会在接下来 1 秒里陆续补发，
    /// 玩家看到的是「没人管这张牌，它还在自己加护体」—— 这个游戏出牌节奏约 1 张/秒，
    /// 1 秒的延迟补偿已经能被感知到。2 个够用：允许一次「补一发」，不让补偿拖太久。
    /// </summary>
    public const int MaxQueued = 2;

    /// <summary>当前战斗时间，由 DeckBattle 每帧写入（限流要用）。</summary>
    public static float Now;

    /// <summary>一张已上场的光环牌的钩子实例。</summary>
    public sealed class ActiveHook
    {
        public HookRule Rule;
        public string SourceName;
        public int SourceCardId;
        public int DispatchCount;
        /// <summary>上一次真正执行的时间（限流用）。</summary>
        public float LastFiredAt = -999f;
        /// <summary>间隔内被拦下、排队等着的次数。</summary>
        public int Queued;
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
            hook.SourceCardId = card.Id;
            owner.ActiveHooks.Add(hook);
        }
    }

    /// <summary>
    /// 派发一次带上下文的战斗内钩子（v2）。光环钩子 + 槽位单卡钩子一起派。
    /// </summary>
    public static void DispatchContext(HookContext ctx, HookType hook, List<BattleEvent> events)
    {
        if (ctx == null || ctx.Actor == null)
        {
            return;
        }

        FighterState owner = ctx.Actor;
        FighterState foe = ctx.Target;
        ctx.Trigger = hook;

        // ① 光环钩子（挂在人身上）
        if (owner.ActiveHooks.Count > 0 && !owner.InHook)
        {
            owner.InHook = true;
            List<ActiveHook> ordered = CollectOrdered(owner, hook);
            for (int i = 0; i < ordered.Count; i++)
            {
                TryFire(owner, foe, ordered[i], ctx.Value, events, hook, ctx.Slot);
            }
            owner.InHook = false;
        }

        // ② 单卡钩子（挂在槽位上，只有 *This 类会走到这里）
        // 只有「作用在具体某张牌上」的效果才有 This 态：
        // 冰冻 / 减速 / 加速 / 充能都是改 HandSlot 的状态，毒是改人的状态，没有 PoisonThis。
        if (hook == HookType.FreezeThis || hook == HookType.SlowThis ||
            hook == HookType.HasteThis || hook == HookType.ChargeThis)
        {
            DispatchCardHook(owner, foe, ctx, hook, events);
        }
    }

    /// <summary>派发槽位上的单卡钩子（「本卡被冻」这类）。</summary>
    private static void DispatchCardHook(FighterState owner, FighterState foe, HookContext ctx,
        HookType hook, List<BattleEvent> events)
    {
        if (ctx.Slot < 0 || ctx.Slot >= owner.Hand.Length)
        {
            return;
        }

        HandSlot handSlot = owner.Hand[ctx.Slot];
        if (handSlot.CardHooks == null || handSlot.CardHooks.Count == 0 || owner.InHook)
        {
            return;
        }

        // 单卡钩子同样限流：间隔没到就排队（最多 MaxQueued 次）
        if (Now - handSlot.CardHookLastAt < MinInterval)
        {
            if (handSlot.CardHookQueued < MaxQueued)
            {
                handSlot.CardHookQueued++;
                handSlot.CardHookQueuedType = hook;
            }
            return;
        }

        owner.InHook = true;
        for (int i = 0; i < handSlot.CardHooks.Count; i++)
        {
            HookRule rule = handSlot.CardHooks[i];
            if (rule.Hook != hook)
            {
                continue;
            }

            ActiveHook active = new ActiveHook();
            active.Rule = rule;
            active.SourceName = handSlot.Card != null ? handSlot.Card.Name : "这张牌";
            ApplyEffect(owner, foe, active, ctx.Value, events, hook, ctx.Slot);
        }
        owner.InHook = false;
        handSlot.CardHookLastAt = Now;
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
        List<ActiveHook> ordered = CollectOrdered(owner, hook);
        for (int i = 0; i < ordered.Count; i++)
        {
            TryFire(owner, foe, ordered[i], amount, events, hook, -1);
        }
        owner.InHook = false;
    }

    /// <summary>限流后真正执行；间隔内则排队（最多 MaxQueued 次）。</summary>
    private static void TryFire(FighterState owner, FighterState foe, ActiveHook active,
        int amount, List<BattleEvent> events, HookType hook, int slot)
    {
        if (Now - active.LastFiredAt >= MinInterval)
        {
            active.LastFiredAt = Now;
            active.DispatchCount++;
            ApplyEffect(owner, foe, active, amount, events, hook, slot);
            return;
        }

        if (active.Queued < MaxQueued)
        {
            active.Queued++;
        }
    }

    /// <summary>
    /// 每帧调一次：把排队中的钩子按间隔放出来。
    /// 间隔没到就继续等，到了就放一次 —— 放完 Queued 减一，不会一次性全放（那等于没限流）。
    /// </summary>
    public static void Tick(FighterState owner, FighterState foe, List<BattleEvent> events)
    {
        if (owner == null || owner.ActiveHooks.Count == 0)
        {
            return;
        }

        for (int i = 0; i < owner.ActiveHooks.Count; i++)
        {
            ActiveHook active = owner.ActiveHooks[i];
            if (active.Queued <= 0 || Now - active.LastFiredAt < MinInterval)
            {
                continue;
            }

            active.Queued--;
            active.LastFiredAt = Now;
            active.DispatchCount++;
            ApplyEffect(owner, foe, active, 0, events, active.Rule.Hook, -1);
        }

        // 单卡钩子的排队：间隔到了就补派一次
        for (int slot = 0; slot < owner.ActiveSlots; slot++)
        {
            HandSlot handSlot = owner.Hand[slot];
            if (handSlot.CardHookQueued <= 0 || Now - handSlot.CardHookLastAt < MinInterval)
            {
                continue;
            }
            if (!handSlot.Occupied || handSlot.CardHooks == null)
            {
                handSlot.CardHookQueued = 0;
                continue;
            }

            HookType queuedHook = handSlot.CardHookQueuedType;
            handSlot.CardHookQueued--;
            handSlot.CardHookLastAt = Now;

            HookContext ctx = HookContext.Of(owner, foe, 0, queuedHook);
            ctx.Slot = slot;
            DispatchCardHook(owner, foe, ctx, queuedHook, events);
            handSlot.CardHookLastAt = Now;
        }
    }

    /// <summary>
    /// 同一次派发内，多个钩子的结算顺序：**按来源卡的 id 升序**。
    ///
    /// 为什么不用登记顺序（打出顺序）：同名卡的不同阶 id 不同，玩家先打哪张全看抽牌运气，
    /// 用 id 排序能保证「同样的牌组 → 同样的结算顺序」，复现和调数值才有意义。
    /// 卡 id 相同的（同一张牌被复制）按登记顺序，仍然是确定的。
    /// </summary>
    private static List<ActiveHook> CollectOrdered(FighterState owner, HookType hook)
    {
        List<ActiveHook> result = new List<ActiveHook>();
        for (int i = 0; i < owner.ActiveHooks.Count; i++)
        {
            if (owner.ActiveHooks[i].Rule.Hook == hook)
            {
                result.Add(owner.ActiveHooks[i]);
            }
        }

        result.Sort(delegate (ActiveHook a, ActiveHook b)
        {
            int byCard = a.SourceCardId.CompareTo(b.SourceCardId);
            if (byCard != 0)
            {
                return byCard;
            }
            return 0;
        });
        return result;
    }

    private static void ApplyEffect(FighterState owner, FighterState foe, ActiveHook active,
        int contextAmount, List<BattleEvent> events, HookType hook, int slot = -1)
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

            case HookEffectType.DamagePercent:
                if (hook == HookType.BattleEnd)
                {
                    return;
                }
                int percentDamage = Math.Max(1, contextAmount * value / 100);
                foe.Hp -= percentDamage;
                if (foe.Hp < 0)
                {
                    foe.Hp = 0;
                }
                evt.Kind = BattleEventType.Damage;
                evt.Value = percentDamage;
                evt.Text = "「" + active.SourceName + "」反弹 " + percentDamage;
                break;

            case HookEffectType.ShieldPercent:
                int percentShield = Math.Max(1, contextAmount * value / 100);
                owner.Shield += percentShield;
                evt.Kind = BattleEventType.Shield;
                evt.Value = percentShield;
                break;

            case HookEffectType.ClearCountdown:
                if (slot >= 0 && slot < owner.Hand.Length)
                {
                    // 只清「本卡」这一张：被冻住的那张自己挣扎一下
                    owner.Hand[slot].Countdown = 0f;
                }
                else
                {
                    for (int i = 0; i < owner.ActiveSlots; i++)
                    {
                        owner.Hand[i].Countdown = 0f;
                    }
                }
                evt.Kind = BattleEventType.Haste;
                evt.Text = "「" + active.SourceName + "」蓄势清零";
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
