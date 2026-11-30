// 文件：RunHookRunner.cs
// 描述：一局内钩子派发器（跨战斗）。
//
// 与战斗内钩子的区别：
//   - 战斗内的钩子挂在 FighterState 上，一场战斗结束就清空；
//   - 一局内的钩子挂在 RunState 上，只要那张牌还在牌组里就一直有效。
//
// 所以「牌组里有一张带 DayStart 钩子的卡」= 每天开始都白得一笔钱 —— 这是一局的构筑决策，
// 不是临场战术。这类卡应该做成「长期投入」而不是「单场爆发」。

using System.Collections.Generic;
using TinyFramework;

public static class RunHookRunner
{
    /// <summary>一局内的一条常驻钩子。</summary>
    public sealed class ActiveRunHook
    {
        public HookRule Rule;
        public string SourceName;
        public int CardId;
    }

    /// <summary>重建整局的常驻钩子表（买卡、合成、放逐之后都要调）。</summary>
    public static void Rebuild(RunState state)
    {
        state.ActiveRunHooks.Clear();
        if (state == null || state.Deck == null)
        {
            return;
        }

        for (int i = 0; i < state.Deck.Count; i++)
        {
            RunCard card = state.Deck[i];
            CardConfig cfg = card.Config;
            if (cfg == null || string.IsNullOrEmpty(cfg.Hooks))
            {
                continue;
            }

            List<HookRule> rules = HookRule.Parse(cfg.Hooks);
            for (int k = 0; k < rules.Count; k++)
            {
                if (!rules[k].IsRunHook)
                {
                    continue;
                }
                ActiveRunHook hook = new ActiveRunHook();
                hook.Rule = rules[k];
                hook.SourceName = cfg.Name;
                hook.CardId = card.CardId;
                state.ActiveRunHooks.Add(hook);
            }
        }
    }

    /// <summary>派发一次一局内钩子。</summary>
    public static void Dispatch(RunState state, RunHookType hook)
    {
        if (state == null || state.ActiveRunHooks.Count == 0)
        {
            return;
        }

        for (int i = 0; i < state.ActiveRunHooks.Count; i++)
        {
            ActiveRunHook active = state.ActiveRunHooks[i];
            if (active.Rule.RunHook != hook)
            {
                continue;
            }
            ApplyEffect(state, active, hook);
        }
    }

    private static void ApplyEffect(RunState state, ActiveRunHook active, RunHookType hook)
    {
        int value = active.Rule.Value;
        if (value <= 0)
        {
            return;
        }

        string label = HookRule.EffectNames.ContainsKey(active.Rule.Effect)
            ? HookRule.EffectNames[active.Rule.Effect]
            : active.Rule.Effect.ToString();

        switch (active.Rule.Effect)
        {
            case HookEffectType.Gold:
                state.Earn(value);
                state.Notes.Add("「" + active.SourceName + "」" + label + " +" + value);
                break;

            case HookEffectType.Experience:
                state.GainExperience(value);
                state.Notes.Add("「" + active.SourceName + "」" + label + " +" + value);
                break;

            case HookEffectType.MaxHp:
                state.BonusHp += value;
                state.Notes.Add("「" + active.SourceName + "」" + label + " +" + value);
                break;

            default:
                // 战斗内效果（伤害/护体/毒…）不进一局内派发
                TinyLog.Warn("Hook", "一局内钩子不支持效果：" + label);
                break;
        }
    }
}
