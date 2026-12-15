// 文件：DevShot.cs
// 描述：开发期截图开关 —— 带 --shot=秒数 启动，到点截一张图存到 user:// 然后退出。
//       用途：改完界面立刻自证"画面非空白、没有报错"，不靠猜。

using System;
using System.Collections.Generic;
using Godot;
using TinyFramework;

public static class DevShot
{
    /// <summary>命令行里有没有这个参数。调试开关散在各面板时，统一走这里查。</summary>
    public static bool HasArg(string key)
    {
        string[] args = OS.GetCmdlineArgs();
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == key)
            {
                return true;
            }
        }
        return false;
    }

    public static void RunIfRequested(Node host)
    {
        string[] all = OS.GetCmdlineArgs();
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] == "--ui=select")
            {
                OpenSelectLater(host);
            }
            if (all[i] == "--ui=settings")
            {
                OpenSettingsLater(host);
            }
            if (all[i] == "--ui=battle")
            {
                OpenBattleLater(host);
            }
            if (all[i] == "--ui=run")
            {
                OpenRunLater(host, "free");
            }
            if (all[i] == "--ui=runshop")
            {
                OpenRunLater(host, "shop");
            }
            if (all[i] == "--ui=runevent")
            {
                if (ReadIntArg("--eventsel=", 0) > 0)
                {
                    AutoPickFirstEventCard = true;
                }
                OpenRunLater(host, "event");
            }
            if (all[i] == "--ui=runforge")
            {
                OpenRunLater(host, "forge");
            }
            if (all[i] == "--ui=runresume")
            {
                OpenRunLater(host, "resume");
            }
            if (all[i] == "--ui=runformation")
            {
                OpenFormationOnStart = true;
                OpenRunLater(host, "shop");
            }
            if (all[i] == "--ui=rundeck")
            {
                OpenDeckOnStart = true;
                OpenRunLater(host, "shop");
            }
            if (all[i] == "--forcesummon=1")
            {
                ForceSummon = true;
            }
            if (all[i] == "--ui=runfight")
            {
                // --summon=1：塞 4 张火猴进牌组，用来看御灵栏
                if (ReadIntArg("--summon=", 0) > 0)
                {
                    host.GetTree().CreateTimer(0.3f).Timeout += () =>
                    {
                        RunState sr = RunManager.Instance.Current;
                        if (sr != null)
                        {
                            for (int k = 0; k < 6; k++)
                            {
                                RunCard spirit = new RunCard(1106, CardTier.Silver);
                                spirit.PriorityDraw = true;   // 起手就在，方便看御灵栏
                                sr.AddCard(spirit);
                            }
                        }
                    };
                }
                // 自动进第一个遭遇（看御灵栏要用）
                if (ReadIntArg("--autofight=", 0) > 0)
                {
                    host.GetTree().CreateTimer(1.5f).Timeout += () =>
                    {
                        RunPanel panel = RunPanel.Current;
                        if (panel != null)
                        {
                            panel.DevStartFirstEncounter();
                        }
                    };
                }
                OpenRunLater(host, "fight");
            }
            if (all[i] == "--ui=runremove")
            {
                OpenRunLater(host, "remove");
            }
            if (all[i] == "--ui=runlevel")
            {
                OpenRunLater(host, "level");
            }
            if (all[i] == "--ui=runlevel8")
            {
                OpenRunLater(host, "level8");
            }
            if (all[i] == "--ui=runbattle")
            {
                OpenRunLater(host, "battle");
            }
            if (all[i] == "--clicktest")
            {
                RunClickTest(host);
            }
            if (all[i] == "--clicklog")
            {
                RunLogClickTest(host);
            }
            if (all[i] == "--resetdeck")
            {
                // 「移除」关键字会永久扣牌组，调试时用它复原
                DeckStore.ResetAll();
                GD.Print("RESETDECK 已清空永久移除记录");
            }
            if (all[i].StartsWith("--sim="))
            {
                RunSim(all[i].Substring(6), host);
            }
        }

        float seconds = 2f;
        string[] args = OS.GetCmdlineArgs();
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i].StartsWith("--shot="))
            {
                float parsed;
                if (float.TryParse(args[i].Substring(7), out parsed))
                {
                    seconds = parsed;
                }
            }
        }

        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--shot" || args[i].StartsWith("--shot="))
            {
                Capture(host, seconds);
                return;
            }
        }
    }

    /// <summary>用真实输入事件走一遍：开局 → 选王小虎 → 就他了。位置按 2 倍放大换算。</summary>
    private static async void RunClickTest(Node host)
    {
        await host.ToSignal(host.GetTree().CreateTimer(0.6f), SceneTreeTimer.SignalName.Timeout);
        await ClickAt(host, new Vector2(328f, 472f));
        await host.ToSignal(host.GetTree().CreateTimer(0.5f), SceneTreeTimer.SignalName.Timeout);
        await ClickAt(host, new Vector2(198f, 356f));
        await host.ToSignal(host.GetTree().CreateTimer(0.4f), SceneTreeTimer.SignalName.Timeout);
        await ClickAt(host, new Vector2(1654f, 904f));
        GD.Print("CLICKTEST 已点击：开局 / 第一张卡 / 就他了");
    }

    private static async System.Threading.Tasks.Task ClickAt(Node host, Vector2 position)
    {
        InputEventMouseMotion motion = new InputEventMouseMotion();
        motion.Position = position;
        Input.ParseInputEvent(motion);
        await host.ToSignal(host.GetTree(), SceneTree.SignalName.ProcessFrame);

        InputEventMouseButton down = new InputEventMouseButton();
        down.ButtonIndex = MouseButton.Left;
        down.Pressed = true;
        down.Position = position;
        Input.ParseInputEvent(down);
        await host.ToSignal(host.GetTree(), SceneTree.SignalName.ProcessFrame);

        InputEventMouseButton up = new InputEventMouseButton();
        up.ButtonIndex = MouseButton.Left;
        up.Pressed = false;
        up.Position = position;
        Input.ParseInputEvent(up);
        await host.ToSignal(host.GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    /// <summary>真实鼠标点一遍：进战斗 → 开交战记录 → 切统计页。</summary>
    private static async void RunLogClickTest(Node host)
    {
        await host.ToSignal(host.GetTree().CreateTimer(0.5f), SceneTreeTimer.SignalName.Timeout);

        GameFlow.SelectedCharacterId = ReadCharId();
        TinyFramework.UIManager.ShowPanel<BattlePanel>();
        TinyFramework.UIManager.HidePanel<MainMenuPanel>();

        await host.ToSignal(host.GetTree().CreateTimer(1.2f), SceneTreeTimer.SignalName.Timeout);

        Vector2 scale = host.GetViewport().GetVisibleRect().Size / new Vector2(960f, 540f);

        await ClickAt(host, new Vector2(872f, 21f) * scale);
        await host.ToSignal(host.GetTree().CreateTimer(0.4f), SceneTreeTimer.SignalName.Timeout);

        await ClickAt(host, new Vector2(164f, 103f) * scale);
        GD.Print("CLICKLOG 已点击：交战记录开关 / 统计页");
    }

    /// <summary>
    /// 无头批量对局：--sim=20 打 20 场，只打印胜负与用时。
    /// 用来在没人陪玩时量一下改动对胜率的影响，别靠感觉调数值。
    /// </summary>
    /// <summary>
    /// 「第 day 天该有什么牌组」—— 敌血校准用的模拟工具。
    ///
    /// 以前模拟只能用起手 8 张打任意敌人，等于「最弱的矛 vs 最强的盾」，测出来的战斗时长不可信。
    /// 这里按天数和阅历推进模拟典型构筑：
    ///   张数：起手 8 张 + 每天约 1.5 张（含合成/删卡，取净值）
    ///   阶位：按 CardTierRules.DayWeights 抽（和敌人牌组同一套权重）
    /// 抽卡从真实卡池随机（排除起始卡）。
    /// </summary>
    /// <summary>
    /// 「第 day 天该有什么牌组」—— 敌血校准用的模拟工具。
    ///
    /// 2026-12-09 重写：原来是无脑随机抽卡，抽出来的牌组没有协同（剑卡配毒卡、器物配刀法），
    /// 胜率被严重低估。真实玩家会「围绕自己的主系构筑」——这里按协同度加权：
    ///   1. 先看角色起手牌组的标签，找出他的「主系」（出现次数最多的体系标签）
    ///   2. 抽卡时，和主系同标签的牌权重 ×4，同 Type 的 ×2，其它 ×1
    ///   3. Type 配比上偏向攻击（玩家不会拿一半护体卡去打人）
    ///
    /// 这仍然不是「最优构筑」，但至少是「像人打出来的构筑」。
    /// </summary>
    private static List<int> BuildTypicalDeck(CharacterConfig character, int day, System.Random rng)
    {
        List<int> deck = new List<int>(character.Deck);
        int extra = (int)System.Math.Round((day - 1) * 1.5);

        List<CardConfig> pool = CardPool.All();
        if (pool == null || pool.Count == 0)
        {
            return deck;
        }

        int[] weights = CardTierRules.DayWeights(day);
        int total = 0;
        for (int i = 0; i < weights.Length; i++)
        {
            total += weights[i];
        }
        if (total <= 0)
        {
            return deck;
        }

        // 找主系：起手牌组里出现最多的「体系标签」
        string[] systemTags = { "Sword", "SwordArt", "Palm", "Tiger", "SaberArt", "Poison", "Spell", "Formation", "Summon", "Gu" };
        Dictionary<string, int> systemHits = new Dictionary<string, int>();
        for (int i = 0; i < character.Deck.Length; i++)
        {
            CardConfig starter = ConfigManager.GetOne<CardConfig>(character.Deck[i]);
            if (starter == null)
            {
                continue;
            }
            string tags = starter.Tags ?? "";
            for (int t = 0; t < systemTags.Length; t++)
            {
                if (tags.Contains(systemTags[t]))
                {
                    int hit;
                    systemHits.TryGetValue(systemTags[t], out hit);
                    systemHits[systemTags[t]] = hit + 1;
                }
            }
        }
        string mainSystem = "";
        int bestHits = 0;
        foreach (KeyValuePair<string, int> pair in systemHits)
        {
            if (pair.Value > bestHits)
            {
                bestHits = pair.Value;
                mainSystem = pair.Key;
            }
        }

        for (int n = 0; n < extra; n++)
        {
            int roll = rng.Next(total);
            int tier = 0;
            int acc = 0;
            for (int i = 0; i < weights.Length; i++)
            {
                acc += weights[i];
                if (roll < acc)
                {
                    tier = i;
                    break;
                }
            }

            // 加权抽：主系 ×4，攻击类 ×2，其余 ×1
            List<CardConfig> bucket = new List<CardConfig>();
            List<int> bucketWeights = new List<int>();
            for (int i = 0; i < pool.Count; i++)
            {
                CardConfig c = pool[i];
                if (c == null || c.StarterOnly || (int)c.MinTier != tier)
                {
                    continue;
                }
                string tags = c.Tags ?? "";
                int w = 1;
                if (mainSystem.Length > 0 && tags.Contains(mainSystem))
                {
                    w = 4;
                }
                if (c.Type == CardType.Attack || c.Type == CardType.Spell)
                {
                    w *= 2;
                }
                else if (c.Type == CardType.Guard || c.Type == CardType.Heal)
                {
                    w = 1;
                }
                bucket.Add(c);
                bucketWeights.Add(w);
            }
            if (bucket.Count == 0)
            {
                continue;
            }

            int wsum = 0;
            for (int i = 0; i < bucketWeights.Count; i++)
            {
                wsum += bucketWeights[i];
            }
            int pick = rng.Next(wsum);
            int run = 0;
            for (int i = 0; i < bucket.Count; i++)
            {
                run += bucketWeights[i];
                if (pick < run)
                {
                    deck.Add(bucket[i].Id);
                    break;
                }
            }
        }

        return deck;
    }

    private static void RunSim(string raw, Node host)
    {
        int rounds;
        if (!int.TryParse(raw, out rounds) || rounds <= 0)
        {
            rounds = 10;
        }

        int charId = ReadCharId();
        CharacterConfig character = ConfigManager.GetOne<CharacterConfig>(charId);
        // --simenemy=N 指定打哪只怪（默认 1 号），用来比较同一天三档候选的难度差
        int enemyId = ReadIntArg("--simenemy=", 1);
        EnemyConfig enemy = ConfigManager.GetOne<EnemyConfig>(enemyId);
        if (character == null || enemy == null)
        {
            GD.Print("SIM 配置缺失 charId=" + charId);
            System.Console.Out.Flush();
            host.GetTree().Quit(1);
            return;
        }

        // --simhp=N 临时覆盖敌方气血：扫平衡曲线时不用反复改 EnemyConfig.json
        int enemyHp = ReadIntArg("--simhp=", enemy.Hp);
        // --simmyhp=N 覆盖我方气血（默认取 CharacterConfig.Hp）
        int playerHp = ReadIntArg("--simmyhp=", character.Hp > 0 ? character.Hp : 200);
        bool logEach = ReadIntArg("--simlog=", 0) > 0;
        // --simhand=N 覆盖上场数（模拟阅历升到 2/4/6 级之后的 6/7/8 槽）
        int playerSlots = ReadIntArg("--simhand=", 0);

        // --simdeck=143,143,... 用指定牌组顶掉角色自带牌组（测「买了几张之后能不能过」）
        List<int> playerDeck = new List<int>(character.Deck);
        string deckArg = ReadStringArg("--simdeck=", "");
        if (deckArg.Length > 0)
        {
            playerDeck.Clear();
            string[] ids = deckArg.Split(',');
            for (int i = 0; i < ids.Length; i++)
            {
                int cardId;
                if (int.TryParse(ids[i], out cardId))
                {
                    playerDeck.Add(cardId);
                }
            }
        }

        // --simtier=N 统一给牌组定一个阶位（0 铜 / 1 银 / 2 金 / 3 钻）。
        // 这是模拟「后期构筑起来」的唯一办法：不指定就是铜，跟以前的模拟等价。
        int deckTierArg = ReadIntArg("--simtier=", 0);
        CardTier deckTier = CardTier.Copper;
        if (deckTierArg >= 1 && deckTierArg <= 3)
        {
            deckTier = (CardTier)deckTierArg;
        }
        List<CardConfig> battleCards = new List<CardConfig>();
        for (int i = 0; i < playerDeck.Count; i++)
        {
            battleCards.Add(new RunCard(playerDeck[i], deckTier).ToBattleConfig());
        }

        // --simpriority=1 给牌组第一张打「先发」，统计它进起手的比例（对照默认随机）
        bool testPriority = ReadIntArg("--simpriority=", 0) > 0;
        if (testPriority && battleCards.Count > 0)
        {
            battleCards[0].PriorityDraw = true;
        }
        int priorityHits = 0;

        int wins = 0;
        int playerShieldPeak = 0;
        int enemyShieldPeak = 0;
        List<HookRunner.ActiveHook> lastHooks = null;
        float totalTime = 0f;
        int maxHand = DeckBattle.HandBase;
        int minHand = DeckBattle.HandBase;

        for (int round = 0; round < rounds; round++)
        {
            // --simday=N 用「第 N 天该有的牌组 + 该天敌血 + 该级玩家血」跑一场。
        // 没有这个参数时，模拟只能用起手 8 张打任意敌人 —— 那是「最强的矛 vs 最弱的盾」的错配。
        int simDay = ReadIntArg("--simday=", 0);
        if (simDay > 0)
        {
            int lv = System.Math.Max(1, System.Math.Min(13, simDay));
            playerHp = RunState.BaseHpOfLevel(lv);
            playerDeck = BuildTypicalDeck(character, simDay, new System.Random(20261207 + simDay));
            playerSlots = lv >= 6 ? 7 : (lv >= 4 ? 6 : 5);
            int dayHp = RunState.EncounterHp(simDay, 1);
            enemyHp = dayHp;
            GD.Print("SIMDAY 第 " + simDay + " 天：玩家 Lv" + lv + " " + playerHp + " 血 / " +
                     playerDeck.Count + " 张牌 / " + playerSlots + " 槽，敌人 " + enemyHp + " 血");
        }

        // --formation=N 指定布哪一门阵（默认布 145 聚灵阵，测阵法师时要用强的阵）
            int formationArg = ReadIntArg("--formation=", 0);

            // 2026-12-16：敌人温和升级（与 BattlePanel 一致）
            int[] simEnemyDeck = enemy.Deck;
            if (simDay > 0)
            {
                simEnemyDeck = CardPool.EnemyDeckForDay(enemy.Deck, simDay, new System.Random(9000 + simDay));
            }

            DeckBattle battle = DeckBattle.CreateWithCards(character.Name, character.Portrait, playerHp,
                new List<CardConfig>(battleCards), enemy.Name, enemy.Portrait, enemyHp, simEnemyDeck, playerSlots);

            if (formationArg > 0)
            {
                battle.SelectedFormationId = formationArg;
            }

            // --simpoison=N 开局给玩家叠 N 层毒（验「治疗带解毒」）
            int startPoison = ReadIntArg("--simpoison=", 0);
            if (startPoison > 0)
            {
                battle.Player.PoisonStacks = startPoison;
            }

            // --simfatigue=1（旧名 --simstorm 仍可用）打印力歇的头几跳，验证「起始 1 伤、每跳 +1」
            bool traceStorm = ReadIntArg("--simfatigue=", 0) > 0 || ReadIntArg("--simstorm=", 0) > 0
                || ReadIntArg("--simpoison=", 0) > 0;
            int stormPrinted = 0;
            if (testPriority && battleCards.Count > 0)
            {
                for (int h = 0; h < battle.Player.Hand.Length; h++)
                {
                    if (battle.Player.Hand[h].Card == battleCards[0])
                    {
                        priorityHits++;
                        break;
                    }
                }
            }

            lastHooks = battle.Player.ActiveHooks;
            while (!battle.Finished)
            {
                List<BattleEvent> stepEvents = battle.Step(0.05f);
                if (battle.Player.Shield > playerShieldPeak)
                {
                    playerShieldPeak = battle.Player.Shield;
                }
                if (battle.Enemy.Shield > enemyShieldPeak)
                {
                    enemyShieldPeak = battle.Enemy.Shield;
                }
                if (traceStorm && stormPrinted < 5)
                {
                    for (int e = 0; e < stepEvents.Count; e++)
                    {
                        if (stepEvents[e].Text != null &&
                            (stepEvents[e].Text.StartsWith("化毒") || stepEvents[e].Text.StartsWith("力歇")))
                        {
                            GD.Print("CURE " + stepEvents[e].Text);
                            stormPrinted++;
                        }
                    }
                }
            }

            if (battle.PlayerWon)
            {
                wins++;
            }
            totalTime += battle.Elapsed;

            int peak = Mathf.Max(battle.Player.HandCapacity, battle.Enemy.HandCapacity);
            if (peak > maxHand)
            {
                maxHand = peak;
            }
            if (peak < minHand)
            {
                minHand = peak;
            }

            // --simlog=1：逐场打印残局，用来判断「输是因为打不动还是挨不住」
            if (logEach)
            {
                GD.Print("  R" + round + " 敌余 " + Mathf.RoundToInt(battle.Enemy.Hp) + " / 我余 " +
                         Mathf.RoundToInt(battle.Player.Hp) + " / " + battle.Elapsed.ToString("0.0") + " 秒");
            }
        }

        GD.Print("SIM " + character.Name + " vs " + enemy.Name + "(敌 " + enemyHp + " / 我 " + playerHp +
                 " 血)：" + rounds + " 场 " + wins + " 胜（" + Mathf.RoundToInt(100f * wins / rounds) +
                 "%），均时 " + (totalTime / rounds).ToString("0.0") + " 秒，上场数区间 " + minHand + "~" + maxHand);
        if (playerShieldPeak > 0 || enemyShieldPeak > 0)
        {
            GD.Print("SHIELD 护体峰值：我方 " + playerShieldPeak + " / 敌方 " + enemyShieldPeak);
        }

        if (lastHooks != null && lastHooks.Count > 0)
        {
            for (int i = 0; i < lastHooks.Count; i++)
            {
                GD.Print("HOOKS 「" + lastHooks[i].SourceName + "」派发 " +
                    lastHooks[i].DispatchCount + " 次");
            }
        }

        if (testPriority)
        {
            GD.Print("PRIORITY 起手含先发卡 " + priorityHits + "/" + rounds +
                "（" + Mathf.RoundToInt(100f * priorityHits / rounds) + "%）");
        }

        // headless 下 Quit 紧跟 print 会丢掉标准输出缓冲，重定向到文件时看不到结果
        System.Console.Out.Flush();
        host.GetTree().Quit(0);
    }

    /// <summary>局内面板的三个状态：自由时辰三选一 / 集市货架 / 遭遇时辰。</summary>
    private static async void OpenRunLater(Node host, string mode)
    {
        GameFlow.SelectedCharacterId = ReadCharId();
        GameFlow.InRun = true;

        await host.ToSignal(host.GetTree().CreateTimer(0.3f), SceneTreeTimer.SignalName.Timeout);

        RunManager run = RunManager.Instance;
        run.StartRun(GameFlow.SelectedCharacterId, 0);

        // --buff=N 给牌组每张牌永久 +N 伤害（验「事件改单卡」是否真的进了战斗）
        int buffDamage = ReadIntArg("--buff=", 0);
        if (buffDamage != 0)
        {
            for (int i = 0; i < run.Current.Deck.Count; i++)
            {
                RunCard card = run.Current.Deck[i];
                int before = card.Damage;
                run.Current.BuffCard(card, CardStatType.Damage, buffDamage);
                GD.Print("BUFF " + card.CardName + " 伤害 " + before + " → " + card.Damage);
            }
        }

        // --day=N 直接跳到第 N 天（验后期敌血曲线 / 界面对不对）
        int dayOverride = ReadIntArg("--day=", 0);
        if (dayOverride > 0)
        {
            run.Current.Day = dayOverride;
        }

        // --shopalign=1 验「货架对齐牌组阶位」：先塞一张大刀·银，再刷店看有没有铜版大刀
        if (ReadIntArg("--shopalign=", 0) > 0)
        {
            RunState st = run.Current;
            int probeDay = ReadIntArg("--day=", 1);
            if (probeDay > 0)
            {
                st.Day = probeDay;
            }
            // 塞一张金大刀：验「牌组有金卡，但当天上限是银」时货架只到银
            st.AddCard(new RunCard(2001, CardTier.Gold));
            st.Shop.Open(st.Day, st.CharacterId, st.Rng, st.Deck);
            GD.Print("ALIGN 第 " + st.Day + " 天（上限 " + st.Shop.MaxTierToday() + "），牌组已有大刀·金");
            // 商店池子大，单次抽不到大刀很正常 —— 连刷 60 次，只统计「大刀」这一族
            int hits = 0;
            int wrong = 0;
            for (int round = 0; round < 300; round++)
            {
                st.Shop.Open(st.Day, st.CharacterId, st.Rng, st.Deck);
                for (int i = 0; i < st.Shop.Offers.Count; i++)
                {
                    ShopOffer offer = st.Shop.Offers[i];
                    if (offer.Card.CardName != "大刀")
                    {
                        continue;
                    }
                    hits++;
                    // 第 2 天的上限是银：金大刀也不能把金卡摆上货架
                    if ((int)offer.Card.Tier > (int)st.Shop.MaxTierToday())
                    {
                        wrong++;
                        GD.Print("ALIGN 异常：大刀出现了 " + offer.Card.DisplayName +
                            "（超过当天上限 " + st.Shop.MaxTierToday() + "）");
                    }
                }
            }
            GD.Print("ALIGN 300 次刷新里大刀出现 " + hits + " 次（应全为 " +
                (st.Shop.MaxTierToday() >= CardTier.Gold ? "金" : "银") +
                "），超出当天上限 " + wrong + " 次（期望 0）");
            System.Console.Out.Flush();
            host.GetTree().Quit(0);
            return;
        }

        // --cardtext=<id> 打印一张卡的效果文本（查卡面不显示时用）
        int cardTextId = ReadIntArg("--cardtext=", 0);
        if (cardTextId > 0)
        {
            CardConfig cc = ConfigManager.GetOne<CardConfig>(cardTextId);
            if (cc == null)
            {
                GD.Print("CARDTEXT 找不到卡 " + cardTextId);
            }
            else
            {
                GD.Print("CARDTEXT " + cc.Name + " tags=[" + cc.Tags + "] priority=" + cc.PriorityDraw);
                GD.Print("CARDTEXT 效果文本：" + CardColors.BuildEffectText(cc));
                GD.Print("CARDTEXT 描述：" + CardColors.ResolveDesc(cc));
            }
            System.Console.Out.Flush();
            host.GetTree().Quit(0);
            return;
        }

        // --saverun=1 验阵法是否进存档：开局 → 存档 → 读档 → 比对
        if (ReadIntArg("--saverun=", 0) > 0)
        {
            RunState before = run.Current;
            string beforeList = "";
            for (int i = 0; i < before.Formations.Count; i++)
            {
                beforeList += RunState.FormationName(before.Formations[i]) + "、";
            }
            if (before.Formations.Count > 0)
            {
                before.SetActiveFormation(before.Formations[0]);
            }
            GD.Print("SAVE 存档前：角色 " + before.CharacterId + "，阵法 " + before.Formations.Count +
                " 个（" + beforeList + "），布下 " + before.ActiveFormation);

            run.SaveRun();
            run.LoadRun();
            RunState after = run.Current;
            string afterList = "";
            for (int i = 0; i < after.Formations.Count; i++)
            {
                afterList += RunState.FormationName(after.Formations[i]) + "、";
            }
            GD.Print("SAVE 读档后：角色 " + after.CharacterId + "，阵法 " + after.Formations.Count +
                " 个（" + afterList + "），布下 " + after.ActiveFormation);
            System.Console.Out.Flush();
            host.GetTree().Quit(0);
            return;
        }

        // --formationtest=1 验阵法：开局收录 / 布阵 / 互斥 / 升级收录
        if (ReadIntArg("--formationtest=", 0) > 0)
        {
            RunState fs = run.Current;
            string names = "";
            for (int i = 0; i < fs.Formations.Count; i++)
            {
                names += RunState.FormationName(fs.Formations[i]) + "、";
            }
            GD.Print("FORMATION 角色 " + fs.CharacterId + "，开局收录 " + fs.Formations.Count + " 个：" + names);

            if (fs.Formations.Count > 0)
            {
                fs.SetActiveFormation(fs.Formations[0]);
                GD.Print("FORMATION 布下：" + RunState.FormationName(fs.ActiveFormation));
            }
            if (fs.Formations.Count > 1)
            {
                fs.SetActiveFormation(fs.Formations[1]);
                GD.Print("FORMATION 换成：" + RunState.FormationName(fs.ActiveFormation) +
                    "（互斥，只剩一个主动）");
            }

            // 手动升一级，看有没有收录
            int before = fs.Formations.Count;
            fs.GainExperience(RunState.ExpPerLevel);
            GD.Print("FORMATION 升级后：" + fs.Formations.Count + " 个（" +
                (fs.Formations.Count > before ? "收录了新的" : "这次没收录") + "）");

            System.Console.Out.Flush();
            host.GetTree().Quit(0);
            return;
        }

        // --hooktest=1 验一局内钩子：塞一张聚宝盆，派发一次 DayStart，看银两涨不涨
        if (ReadIntArg("--hooktest=", 0) > 0)
        {
            RunState st = run.Current;
            RunHookRunner.Rebuild(st);
            GD.Print("HOOK 初始常驻钩子 " + st.ActiveRunHooks.Count + " 条");

            st.AddCard(new RunCard(2293, CardTier.Gold));
            RunHookRunner.Rebuild(st);
            GD.Print("HOOK 加聚宝盆后常驻钩子 " + st.ActiveRunHooks.Count + " 条");

            int before = st.Gold;
            RunHookRunner.Dispatch(st, RunHookType.DayStart);
            GD.Print("HOOK 派发 DayStart：银两 " + before + " → " + st.Gold);
            System.Console.Out.Flush();
            host.GetTree().Quit(0);
            return;
        }

        // 从存档读一局，打印关键状态（验存档是否真的能续上）：--ui=runresume
        if (mode == "resume")
        {
            RunManager mgr = RunManager.Instance;
            GD.Print("RESUME 有存档=" + mgr.HasSaveOnDisk());
            bool ok = mgr.LoadRun();
            if (ok)
            {
                RunState st = mgr.Current;
                GD.Print("RESUME 读取成功：主角 " + st.CharacterId + " 第 " + st.Day + " 天，" +
                    "银两 " + st.Gold + "，牌组 " + st.Deck.Count + " 张，胜 " + st.Victories);
            }
            else
            {
                GD.Print("RESUME 读取失败");
            }
            System.Console.Out.Flush();
            host.GetTree().Quit(0);
            return;
        }

        // --deckmerge=1 再获得一张同名卡，验「自动升阶」，打印前后阶位分布（验牌组抽屉的合成）
        if (ReadIntArg("--deckmerge=", 0) > 0)
        {
            RunState st = run.Current;
            RunCard first = st.Deck[0];
            GD.Print("DECK 之前 " + st.Deck.Count + " 张，首张 " + first.DisplayName);
            // 再获得一张同名同阶（模拟拾取/购买）
            st.AddCard(new RunCard(first.CardId, first.Tier));
            GD.Print("DECK 之后 " + st.Deck.Count + " 张，首张 " + st.Deck[0].DisplayName);
            string last = st.Notes.Count > 0 ? st.Notes[st.Notes.Count - 1] : "";
            GD.Print("DECK 记录：" + last);
            System.Console.Out.Flush();
            host.GetTree().Quit(0);
            return;
        }

        // --enchtest=1 给第一张牌附魔，打印数值变化（验淬炉是否真的改数值）
        if (ReadIntArg("--enchtest=", 0) > 0)
        {
            RunState st = run.Current;
            RunCard card = st.Deck[0];
            GD.Print("ENCH 前 " + card.CardName + " 攻 " + card.Damage + " 护 " + card.Shield +
                " 蓄 " + card.Countdown.ToString("0.00"));
            bool ok = st.ApplyEnchant(card, EnchantType.Sharp);
            GD.Print("ENCH 锋锐 成功=" + ok + " → 攻 " + card.Damage + "（已用免费次数=" + st.FreeEnchantUsed + "）");

            RunCard guard = null;
            for (int i = 0; i < st.Deck.Count; i++)
            {
                if (st.Deck[i].Shield > 0)
                {
                    guard = st.Deck[i];
                    break;
                }
            }
            if (guard != null)
            {
                st.FreeEnchantUsed = false;   // 调试：绕过一天一次
                int beforeShield = guard.Shield;
                st.ApplyEnchant(guard, EnchantType.Sturdy);
                GD.Print("ENCH 厚土 " + guard.CardName + " 护 " + beforeShield + " → " + guard.Shield);
            }

            System.Console.Out.Flush();
            host.GetTree().Quit(0);
            return;
        }

        // --eventstat=N 连开 N 次百炼台，统计每个选项的出现频率（验权重）
        int eventStat = ReadIntArg("--eventstat=", 0);
        if (eventStat > 0)
        {
            RunState st = run.Current;
            Dictionary<EventOptionType, int> counter = new Dictionary<EventOptionType, int>();
            for (int i = 0; i < eventStat; i++)
            {
                st.PendingEvent = null;
                st.EventPhaseIndex = -1;
                st.OpenRunEvent(0);
                if (st.PendingEvent == null)
                {
                    continue;
                }
                for (int k = 0; k < st.PendingEvent.Options.Count; k++)
                {
                    EventOptionType kind = st.PendingEvent.Options[k].Kind;
                    if (!counter.ContainsKey(kind))
                    {
                        counter[kind] = 0;
                    }
                    counter[kind]++;
                }
            }

            GD.Print("FORGESTAT 共 " + eventStat + " 次，每次 3 个选项，合计 " + (eventStat * 3));
            foreach (KeyValuePair<EventOptionType, int> pair in counter)
            {
                GD.Print("FORGESTAT " + pair.Key + " " + pair.Value + " 次（" +
                    (100f * pair.Value / (eventStat * 3f)).ToString("0.0") + "%）");
            }
            System.Console.Out.Flush();
            host.GetTree().Quit(0);
            return;
        }

        // --eventact=merge|sharp|quick|multi 直接跑一次百炼台结算（不依赖 UI），验数值改动
        string eventAct = ReadStringArg("--eventact=", "");
        if (eventAct.Length > 0)
        {
            RunState st = run.Current;
            st.OpenRunEvent(0);
            RunEvent forge = st.PendingEvent;
            GD.Print("EVENT 牌组 " + st.Deck.Count + " 张，候选 " + (forge == null ? -1 : forge.Candidates.Count));

            if (forge != null && forge.Candidates.Count >= 2)
            {
                RunCard a = forge.Candidates[0];
                RunCard b = forge.Candidates[1];
                GD.Print("FORGE 前 " + a.CardName + " 攻 " + a.Damage + " 蓄 " + a.Countdown.ToString("0.0"));
                GD.Print("FORGE 前 " + b.CardName + " 攻 " + b.Damage + " 蓄 " + b.Countdown.ToString("0.0"));

                EventOption opt = new EventOption();
                opt.Kind = EventOptionType.Merge;
                opt.TargetCount = 2;
                if (eventAct == "sharp")
                {
                    opt.Kind = EventOptionType.Sharp;
                    opt.TargetCount = 1;
                }
                else if (eventAct == "quick")
                {
                    opt.Kind = EventOptionType.QuickDraw;
                    opt.TargetCount = 1;
                }
                else if (eventAct == "multi")
                {
                    opt.Kind = EventOptionType.Multi;
                    opt.TargetCount = 1;
                }
                else if (eventAct == "transmute")
                {
                    opt.Kind = EventOptionType.Transmute;
                    opt.TargetCount = 1;
                }
                else if (eventAct == "greed")
                {
                    opt.Kind = EventOptionType.Greed;
                    opt.TargetCount = 0;
                    opt.Gold = 80;
                }
                else if (eventAct == "exile")
                {
                    opt.Kind = EventOptionType.Exile;
                    opt.TargetCount = 1;
                }

                List<RunCard> targets = new List<RunCard>();
                targets.Add(a);
                if (opt.TargetCount == 2)
                {
                    targets.Add(b);
                }

                bool ok = st.ApplyEventOption(opt, targets);
                string lastNote = st.Notes.Count > 0 ? st.Notes[st.Notes.Count - 1] : "（无记录）";
                GD.Print("FORGE " + eventAct + " 成功=" + ok + "，牌组 " + st.Deck.Count + " 张");
                GD.Print("FORGE 记录：" + lastNote + "（现有银两 " + st.Gold + "）");
                if (ok && st.Deck.Count > 0)
                {
                    RunCard shown = st.Deck[0];
                    GD.Print("FORGE 牌组首张：" + shown.CardName + " 攻 " + shown.Damage +
                        " 蓄 " + shown.Countdown.ToString("0.0"));
                }
            }
        }

        if (mode == "shop")
        {
            run.SelectFreePhase(PhaseType.Shop);
        }
        else if (mode == "event")
        {
            run.SelectFreePhase(PhaseType.Event);
        }
        else if (mode == "forge")
        {
            run.SelectFreePhase(PhaseType.Forge);
        }
        else if (mode == "remove")
        {
            // 删牌列表是集市里的子视图，得先开店
            run.SelectFreePhase(PhaseType.Shop);
        }
        else if (mode == "fight")
        {
            // 推到第 3 时辰（固定遭遇）：前两个自由时辰各选一样并结算
            run.SelectFreePhase(PhaseType.Shop);
            run.ResolveCurrentPhase(true);
            run.SelectFreePhase(PhaseType.Forge);
            run.ResolveCurrentPhase(true);
        }
        else if (mode == "level")
        {
            // 升一级，停在「三选一奖励」界面
            run.Current.GainExperience(RunState.ExpPerLevel);
        }
        else if (mode == "level8")
        {
            // 连升到 8 级：看满级槽位 / 气血，也顺手把三选一选掉
            while (run.Current.Level < 8)
            {
                run.Current.GainExperience(RunState.ExpPerLevel);
                if (run.Current.PendingRewards.Count > 0)
                {
                    run.Current.ApplyReward(run.Current.PendingRewards[0]);
                }
            }
        }

        if (mode == "remove")
        {
            GameFlow.PendingOpenRemoval = true;
        }

        TinyFramework.UIManager.ShowPanel<RunPanel>();
        TinyFramework.UIManager.HidePanel<MainMenuPanel>();

        if (mode == "remove")
        {
            GameFlow.PendingOpenRemoval = true;
        }

        // 局内直接开战：验证「战斗吃的是 RunState 的等级气血 + 当天敌血」
        if (mode == "battle")
        {
            DayPhase phase = run.CurrentPhase;
            int enemyHp = RunState.EncounterHp(run.Current.Day, 1);
            if (phase != null && phase.Type == PhaseType.Nemesis)
            {
                enemyHp = RunState.NemesisHp(run.Current.Day);
            }
            GameFlow.PendingEnemyHp = enemyHp;
            TinyFramework.UIManager.ShowPanel<BattlePanel>();
            TinyFramework.UIManager.HidePanel<RunPanel>();
        }
    }

    private static async void OpenBattleLater(Node host)
    {
        GameFlow.SelectedCharacterId = ReadCharId();
        await host.ToSignal(host.GetTree().CreateTimer(0.3f), SceneTreeTimer.SignalName.Timeout);
        TinyFramework.UIManager.ShowPanel<BattlePanel>();
        TinyFramework.UIManager.HidePanel<MainMenuPanel>();
    }

    /// <summary>--char=N 指定进战斗时用哪位侠客（截不同牌组用）。</summary>
    private static int ReadCharId()
    {
        string[] args = OS.GetCmdlineArgs();
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i].StartsWith("--char="))
            {
                int parsed;
                if (int.TryParse(args[i].Substring(7), out parsed))
                {
                    return parsed;
                }
            }
        }
        return 1;
    }

    /// <summary>读 `--xxx=123` 形式的整数参数，缺省时返回 fallback。</summary>
    private static int ReadIntArg(string prefix, int fallback)
    {
        string[] args = OS.GetCmdlineArgs();
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i].StartsWith(prefix))
            {
                int parsed;
                if (int.TryParse(args[i].Substring(prefix.Length), out parsed) && parsed > 0)
                {
                    return parsed;
                }
            }
        }
        return fallback;
    }

    /// <summary>读 `--xxx=abc` 形式的字符串参数，缺省时返回 fallback。</summary>
    /// <summary>--ui=rundeck 用：RunPanel 第一次刷新时把牌组抽屉打开。</summary>
    public static bool OpenDeckOnStart;

    /// <summary>--ui=runformation 用：RunPanel 第一次刷新时把阵法抽屉打开。</summary>
    public static bool OpenFormationOnStart;

    /// <summary>--forcesummon=1：战斗一开场直接把两只御灵放上场（绕开抽牌与打出的随机性）。</summary>
    public static bool ForceSummon;

    /// <summary>--ui=runevent --eventsel=1 用：自动选中第一张候选，截「已定」态用。</summary>
    public static bool AutoPickFirstEventCard;

    private static string ReadStringArg(string prefix, string fallback)
    {
        string[] args = OS.GetCmdlineArgs();
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i].StartsWith(prefix))
            {
                return args[i].Substring(prefix.Length);
            }
        }
        return fallback;
    }

    private static async void OpenSettingsLater(Node host)
    {
        await host.ToSignal(host.GetTree().CreateTimer(0.3f), SceneTreeTimer.SignalName.Timeout);
        TinyFramework.UIManager.ShowPanel<SettingsPanel>();
    }

    private static async void OpenSelectLater(Node host)
    {
        await host.ToSignal(host.GetTree().CreateTimer(0.3f), SceneTreeTimer.SignalName.Timeout);
        TinyFramework.UIManager.ShowPanel<CharacterSelectPanel>();
        TinyFramework.UIManager.HidePanel<MainMenuPanel>();
    }

    private static async void Capture(Node host, float seconds)
    {
        await host.ToSignal(host.GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);
        await host.ToSignal(host.GetTree(), SceneTree.SignalName.ProcessFrame);

        Image image = host.GetViewport().GetTexture().GetImage();
        string path = "user://shot_" + DateTime.Now.ToString("HHmmss") + ".png";
        Error error = image.SavePng(path);
        GD.Print("SHOT " + (error == Error.Ok ? "已保存 " : "保存失败 ") + ProjectSettings.GlobalizePath(path) +
                 "（FPS " + Engine.GetFramesPerSecond() + "）");

        host.GetTree().Quit(0);
    }
}
