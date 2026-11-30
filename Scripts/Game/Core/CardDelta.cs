// 文件：CardDelta.cs
// 描述：卡牌数值的三层结构 —— 基准 / 局内差值 / 战斗临时差值。
//
// 为什么要拆三层（2026-11-30）：
//   以前所有改动都塞进 RunCard 的一堆 BonusXxx 字段，分不清「百炼台改的」和「本场 buff 加的」。
//   结果有三个问题：
//     ① 卡面只能写「改 2」，玩家不知道这 2 点是永久的还是这场的；
//     ② 战斗结束要回滚临时增益，得靠「重算一遍配置」而不是「减掉差值」；
//     ③ 存档只该存局内差值，战斗差值必须丢掉，混在一起容易写进存档。
//
// 现在三层各管各的：
//     Base   —— 配置表（CardConfig），一阶一条，永远不改
//     Local  —— 局内永久（百炼台 / 附魔 / 升阶），进存档
//     Battle —— 战斗临时（本场 buff），战斗结束即丢
//
// 合成顺序：Base → +Local → +Battle → ×ValueScale（快枪那种倍率）。

/// <summary>一组数值差值。同时用于「局内差值」和「战斗临时差值」。</summary>
public sealed class CardDelta
{
    public int Damage;
    public int Shield;
    public int Heal;
    public int Poison;
    public int Expose;
    public int Multi;
    public float Countdown;

    public bool IsEmpty
    {
        get
        {
            return Damage == 0 && Shield == 0 && Heal == 0 && Poison == 0 &&
                   Expose == 0 && Multi == 0 && Countdown == 0f;
        }
    }

    public CardDelta Clone()
    {
        CardDelta copy = new CardDelta();
        copy.Damage = Damage;
        copy.Shield = Shield;
        copy.Heal = Heal;
        copy.Poison = Poison;
        copy.Expose = Expose;
        copy.Multi = Multi;
        copy.Countdown = Countdown;
        return copy;
    }

    /// <summary>把另一份差值叠进来（同向累加）。</summary>
    public void Add(CardDelta other)
    {
        if (other == null)
        {
            return;
        }
        Damage += other.Damage;
        Shield += other.Shield;
        Heal += other.Heal;
        Poison += other.Poison;
        Expose += other.Expose;
        Multi += other.Multi;
        Countdown += other.Countdown;
    }

    /// <summary>给卡面看的一行短标记：`伤+2 护+1`。空差值返回空串。</summary>
    public string Describe()
    {
        string text = "";
        if (Damage != 0)
        {
            text += "伤" + Signed(Damage) + " ";
        }
        if (Shield != 0)
        {
            text += "护" + Signed(Shield) + " ";
        }
        if (Heal != 0)
        {
            text += "疗" + Signed(Heal) + " ";
        }
        if (Poison != 0)
        {
            text += "毒" + Signed(Poison) + " ";
        }
        if (Expose != 0)
        {
            text += "破" + Signed(Expose) + " ";
        }
        if (Multi != 0)
        {
            text += "多" + Signed(Multi) + " ";
        }
        if (Countdown != 0f)
        {
            text += "蓄" + (Countdown > 0f ? "+" : "") + Countdown.ToString("0.0") + " ";
        }
        return text.Trim();
    }

    private static string Signed(int value)
    {
        if (value > 0)
        {
            return "+" + value;
        }
        return value.ToString();
    }
}
