# -*- coding: utf-8 -*-
"""把卡表按阶位展开：每张卡在它的起步阶及以上的每一阶，各配一条独立条目。

为什么这么做（2026-11-26 用户要求）：
  1. 商店按阶抽卡时，「初始为铜」的卡在后期不会再出现 —— 因为运行时的阶位是乘数，
     铜卡的铜版本永远不会被当成「金卡」抽出来；
  2. 数值藏在乘数里（快 1.35 / 中 1.45 / 慢 1.60，机制再 ×0.85），人工改一个金卡的数值得先心算乘数；
  3. 展开之后，每一阶都是配表里的一行数字，改哪阶改哪行。

Id 规则（人工读 id 就知道阶位）：
  铜 = 原 id（1~283）   银 = 1000 + 原 id   金 = 2000 + 原 id   钻 = 3000 + 原 id
新增字段：
  BaseId —— 同族卡的根源 id（铜版就是自己），合成与卡表分组用它
  MinTier —— 语义改成「这就是第几阶」，于是 CardTierRules 的 steps 恒为 0，不再二次缩放

用法：python Tools/expand_card_tiers.py
"""

import json
import math
import os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PATH = os.path.join(ROOT, "Resources", "Config", "CardConfig.json")

TIER_RANK = {"Copper": 0, "Silver": 1, "Gold": 2, "Diamond": 3}
TIER_NAME = ["Copper", "Silver", "Gold", "Diamond"]
TIER_OFFSET = [0, 1000, 2000, 3000]

# 与 CardTierRules 保持一致
# 2026-12-05 用户重定：以铜为基准，每升一阶数值 +0.5~1 倍。
#   原来 1.35/1.45/1.60 太缓（钻只等于铜的 2.5~4 倍），升阶感觉不到。
#   现在统一 1.6（= +60%），快卡略缓、慢卡略陡，差距保留但不悬殊。
FAST_GROWTH = 1.55
MID_GROWTH = 1.60
SLOW_GROWTH = 1.70

# 弱卡在高阶额外补强：铜阶就低于同品类中位 70% 的卡，升阶时多给一点。
#   为什么不一刀切乘同一系数：弱卡按系数长，永远追不上——10×1.6=16，40×1.6=64，差距反而拉大。
WEAK_THRESHOLD = 0.70
WEAK_BOOST = {1: 1.12, 2: 1.28, 3: 1.45}
MECHANIC_DISCOUNT = 0.85
MECHANIC_COOLING = 0.90
MIXED_COOLING = 0.95
MIN_COUNTDOWN = 0.8

NUMERIC_FIELDS = ("Damage", "Spell", "Shield", "Heal", "Poison")


def has_mechanic(card):
    if card.get("HandSelf", 0) or card.get("HandFoe", 0):
        return True
    if card.get("HasteTime", 0) > 0 or card.get("SlowTime", 0) > 0 or card.get("FreezeTime", 0) > 0:
        return True
    if card.get("ChargeCount", 0) > 0 or card.get("MultiCount", 0) > 1:
        return True
    if card.get("Expose", 0) > 0:
        return True
    return False


def has_numeric(card):
    return any(card.get(f, 0) > 0 for f in NUMERIC_FIELDS)


def growth_of(card):
    cd = card.get("Countdown", 2.0)
    if cd <= 3.0:
        g = FAST_GROWTH
    elif cd <= 5.0:
        g = MID_GROWTH
    else:
        g = SLOW_GROWTH
    if has_mechanic(card):
        g *= MECHANIC_DISCOUNT
    return g


def scaled(base, factor):
    value = int(round(base * factor + 1e-9))
    if value <= base:
        value = base + 1
    return value


def card_power(card):
    """铜版分值（每秒等价伤害），只用来判「这张卡在铜阶算不算弱」。"""
    cd = card.get("Countdown", 2.0) or 2.0
    if cd <= 0:
        cd = 2.0
    per = (card.get("Damage", 0) or 0) * max(1, card.get("MultiCount", 0) or 1)
    per += (card.get("Spell", 0) or 0)
    per += (card.get("Shield", 0) or 0) * 0.6 + (card.get("Heal", 0) or 0) * 0.5
    return per / cd + (card.get("Poison", 0) or 0) * 2.5 + (card.get("Expose", 0) or 0) * 3.0


def tier_waterlines(cards):
    """各品类铜阶的中位分值 —— 判弱卡的尺子。"""
    buckets = {}
    for c in cards:
        if c.get("MinTier", "Copper") != "Copper":
            continue
        if c.get("Aura") or c.get("Hooks") or c.get("Summon"):
            continue
        t = c.get("Type", "?")
        buckets.setdefault(t, []).append(card_power(c))
    out = {}
    for t, vals in buckets.items():
        vals = sorted(vals)
        out[t] = vals[len(vals) // 2] if vals else 0.0
    return out


def is_weak(card, waterlines):
    if card.get("Aura") or card.get("Hooks") or card.get("Summon"):
        return False
    w = waterlines.get(card.get("Type", "?"), 0.0)
    if w <= 0:
        return False
    return card_power(card) < w * WEAK_THRESHOLD


def build_tier(card, tier_rank):
    """按目标阶位造一条新条目（从铜版算起，累乘到该阶）。

    光环卡例外：它的数值是「整场永久加成」，不是每一下的伤害。
    按成长系数乘会把 +2 变成 +3、+4（一张牌让全部牌多打这么多，直接爆表），
    所以光环卡按「每阶 +1」线性长，不乘系数。
    """
    if card.get("Aura"):
        copy = dict(card)
        for field in NUMERIC_FIELDS:
            if card.get(field):
                copy[field] = card[field] + tier_rank
        return copy

    copy = dict(card)
    cd = card.get("Countdown", 2.0)
    factor = 1.0
    cd_factor = 1.0
    g = growth_of(card)
    mechanic = has_mechanic(card)
    numeric = has_numeric(card)

    # 弱卡补强：铜阶就低于中位 70% 的，每阶多给一档（这样升阶能追近，不会被越拉越远）
    weak = is_weak(card, build_tier.waterlines) if hasattr(build_tier, "waterlines") else False

    for r in range(1, tier_rank + 1):
        factor *= g
        if weak:
            factor *= WEAK_BOOST.get(r, 1.0)

    if mechanic and numeric:
        cd_factor = MIXED_COOLING ** tier_rank
    elif mechanic and not numeric:
        cd_factor = MECHANIC_COOLING ** tier_rank

    for field in NUMERIC_FIELDS:
        if card.get(field):
            copy[field] = scaled(card[field], factor)

    new_cd = cd * cd_factor
    if new_cd < MIN_COUNTDOWN:
        new_cd = MIN_COUNTDOWN
    copy["Countdown"] = float(new_cd)

    return copy


# 描述里禁止出现写死的数值：「回 14 点」「六层毒」这类在别的阶上一定是错的。
# 要显示数值就用占位符：{dmg} {shield} {heal} {poison} {haste} {multi} {cd}
import re as _re
_HARDCODED = _re.compile(r"[\d零一二三四五六七八九十]+\s*(点|层)(?![\u4e00-\u9fff]*阵)")


def check_desc(card):
    desc = card.get("Desc") or ""
    if not desc:
        return None
    m = _HARDCODED.search(desc)
    if m:
        return "%s（%s）：描述里有写死的「%s」，请改用占位符" % (
            card.get("Name", "?"), card.get("Id", "?"), m.group(0))
    return None


def collapse_if_expanded(cards):
    """输入如果是「已展开」的表（同族有多条不同阶），先压回每族一条。

    这个脚本不幂等 —— 2026 年踩过三次（888→1890、1220→25277）。
    与其每次靠人记得先压平，不如自己识别：同族出现两条以上就认为已经展开过。
    """
    from collections import Counter
    counts = Counter(c.get("BaseId", c["Id"] % 1000) for c in cards)
    if not counts or max(counts.values()) <= 1:
        return cards

    rank = {"Copper": 0, "Silver": 1, "Gold": 2, "Diamond": 3}
    best = {}
    for c in cards:
        b = c.get("BaseId", c["Id"] % 1000)
        r = rank.get(c.get("MinTier", "Copper"), 0)
        if b not in best or r < rank.get(best[b].get("MinTier", "Copper"), 0):
            best[b] = c

    out = []
    for b, c in sorted(best.items()):
        c = dict(c)
        c["Id"] = b
        c["BaseId"] = b
        out.append(c)
    print("检测到已展开的表（%d 条 → %d 条），先压平" % (len(cards), len(out)))
    return out


def main():
    cards = collapse_if_expanded(json.load(open(PATH, encoding="utf-8")))
    build_tier.waterlines = tier_waterlines(cards)
    out = []

    warnings = []
    for card in cards:
        w = check_desc(card)
        if w and w not in warnings:
            warnings.append(w)
    if warnings:
        print("描述校验：%d 处写死了数值" % len(warnings))
        for w in warnings[:12]:
            print("   " + w)

    for card in cards:
        base_id = card["Id"] % 1000
        start = TIER_RANK.get(card.get("MinTier", "Copper"), 0)

        # 原始条目当铜版：清掉可能存在的旧展开痕迹
        card["Id"] = base_id
        card["BaseId"] = base_id
        if start > 0:
            card["MinTier"] = TIER_NAME[start]

        for rank in range(start, 4):
            if rank == start:
                entry = dict(card)
                if rank > 0:
                    entry = build_tier(card, 0)   # 起步阶本身：数值不动
            else:
                entry = build_tier(card, rank - start)

            entry["Id"] = base_id + TIER_OFFSET[rank]
            entry["BaseId"] = base_id
            entry["MinTier"] = TIER_NAME[rank]
            out.append(entry)

    out.sort(key=lambda c: (c["MinTier"], c["Id"]))
    out.sort(key=lambda c: c["Id"])

    max_id = max(c["Id"] for c in out)
    with open(PATH, "w", encoding="utf-8", newline="\n") as f:
        json.dump(out, f, ensure_ascii=False, indent=2)

    by_tier = {}
    for c in out:
        by_tier[c["MinTier"]] = by_tier.get(c["MinTier"], 0) + 1
    print("展开后 %d 条（最大 Id %d）：%s" % (len(out), max_id, by_tier))

    # 自检：各阶数量必须阶梯递增（铜 <= 银 <= 金 <= 钻）。
    # 因为「起步阶越高、能展开的阶越少」，所以低阶的条数必然不多于高阶。
    # 如果四个数完全相等，几乎一定是「所有卡的 MinTier 都被抹成了铜」——
    # 2026-12-05 就是这样丢了 197 张卡的起步阶，而且表看起来特别整齐，三次都没发现。
    seq = [by_tier.get(t, 0) for t in TIER_NAME]
    if len(set(seq)) == 1:
        print("警告：各阶数量完全相等（%s）——极可能所有卡被当成了同一起步阶。" % seq)
        print("      检查压平脚本是否 pop 掉了 MinTier。")
    else:
        for i in range(len(seq) - 1):
            if seq[i] > seq[i + 1]:
                print("警告：%s(%d) 多于 %s(%d) ——阶位分布反了，可能有卡的 MinTier 错了。"
                      % (TIER_NAME[i], seq[i], TIER_NAME[i + 1], seq[i + 1]))
                break
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
