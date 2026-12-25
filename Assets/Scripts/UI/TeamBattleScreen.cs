using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 3v3 battle of the Hidden Location, and of the Boss location (the 3 build slots against one boss that acts several times a round). Each side is one team (shared HP, ATK, DEF, mana pool and statuses) of 3 cards
/// that act on their own SPD. The engine runs the battle; this screen replays its events. Built at runtime.
/// </summary>
public class TeamBattleScreen : MonoBehaviour
{
    static readonly float[] Speeds = { 1f, 1.5f };   // Dec 2026: max x1.5 (was x1 / x2 / x4)

    RectTransform root, arena, fxLayer;
    StatBar playerHp, playerMana, enemyHp, enemyMana;
    Text title, roundText, orderText, playerStatus, enemyStatus, logText;
    ScrollRect logScroll;
    Button speedButton, skipButton;
    GameObject resultPanel;
    Text resultTitle, resultBody;
    Button nextButton, retryButton, mapButton;
    readonly List<string> logLines = new List<string>();
    readonly List<string> fullLog = new List<string>();     // every line (the screen keeps the last 250): SAVE BATTLE LOG
    BattleEngine lastEngine;
    Button saveLogButton;
    readonly Dictionary<TeamMember, CardView> views = new Dictionary<TeamMember, CardView>();
    readonly List<CardView> playerViews = new List<CardView>(), enemyViews = new List<CardView>();
    CardRuntime player, enemy;
    int location, floor, speedIndex;
    bool skipping, finished;
    bool bossMode, testFight;
    int bossGate;
    NpcInfo npc;              // a wandering NPC of the open world: free 3v3, no Hidden Location progress
    BattlePauseMenu pauseMenu;
    SeriesHud seriesHud;                                   // Dec 2026: the moon in the middle, the Song Notes next to each team's HP
    RectTransform playerStatusArea, enemyStatusArea;       // the team's buff / debuff pictures (yours on the left, the enemy's on the right)
    string BackScene => npc != null ? GameSession.Hub : bossMode ? SceneNames.Boss : SceneNames.HiddenLocation;

    float Speed => Speeds[Mathf.Clamp(speedIndex, 0, Speeds.Length - 1)] * 0.6f;

    public static void BuildLayout(RectTransform canvas)
    {
        canvas.gameObject.AddComponent<TeamBattleScreen>();
    }

    void Start()
    {
        root = (RectTransform)transform;
        if (GameSession.HasPendingBossBattle)
        {
            bossMode = true;
            bossGate = GameSession.PendingBossGate;
            testFight = GameSession.BossTestFight;
            GameSession.HasPendingBossBattle = false;
            StartBoss();
            return;
        }
        if (GameSession.HasPendingNpcBattle && GameSession.PendingNpc != null)
        {
            npc = GameSession.PendingNpc;
            GameSession.HasPendingNpcBattle = false;
            location = npc.loc;
            floor = npc.floor;
        }
        else if (GameSession.HasPendingHiddenBattle)
        {
            location = GameSession.PendingHiddenLocation;
            floor = GameSession.PendingHiddenFloor;
            GameSession.HasPendingHiddenBattle = false;
        }
        else
        {
            var next = PlayerProfile.NextHiddenFloor(); // scene opened directly in the editor
            location = next.loc;
            floor = next.floor;
        }
        var db = CardDatabase.Instance;
        var loc = db != null ? db.GetHidden(location) : null;
        Color tint = loc != null ? CardStats.RarityColor(loc.rarity) : UIFactory.Accent;
        UIFactory.CreateBackground(root, UIFactory.WithAlpha(Color.Lerp(tint, Color.black, 0.45f), 0.85f), UIFactory.BgDark, out _);
        arena = UIFactory.CreateRect("Arena", root);
        UIFactory.Stretch(arena);
        BuildHud(loc);

        speedIndex = PlayerProfile.Data.battleSpeed > 1 ? 1 : 0;
        UpdateSpeed();
        SfxSynth.Volume = PlayerProfile.Data.sfxVolume;

        player = PlayerProfile.HiddenTeamRuntime();
        enemy = PlayerProfile.HiddenEnemyRuntime(location, floor);
        if (player == null || enemy == null)
        {
            ShowResult(false, player == null ? (PlayerProfile.HiddenTeamProblem() ?? "Your team is not ready.") : "This floor could not be loaded.", null, true);
            return;
        }
        BuildTeam(player, playerViews, true);
        BuildTeam(enemy, enemyViews, false);
        StartCoroutine(RunBattle());
    }

    void StartBoss()
    {
        var gate = BossConfig.Current.Gate(bossGate);
        Color tint = gate != null ? CardStats.RarityColor(gate.rarity) : UIFactory.Accent2;
        UIFactory.CreateBackground(root, UIFactory.WithAlpha(Color.Lerp(tint, new Color(0.5f, 0f, 0.05f), 0.55f), 0.9f), UIFactory.BgDark, out _);
        arena = UIFactory.CreateRect("Arena", root);
        UIFactory.Stretch(arena);
        BuildHud(null);
        speedIndex = PlayerProfile.Data.battleSpeed > 1 ? 1 : 0;
        UpdateSpeed();
        SfxSynth.Volume = PlayerProfile.Data.sfxVolume;

        player = PlayerProfile.TeamRuntime(testFight || PlayerProfile.HiddenTestMode);
        enemy = PlayerProfile.BossRuntime(bossGate);
        if (player == null || enemy == null)
        {
            ShowResult(false, player == null ? (PlayerProfile.BossTeamProblem() ?? PlayerProfile.TeamSlotsProblem() ?? "Your team is not ready.") : "This boss could not be loaded.", null, true);
            return;
        }
        BuildTeam(player, playerViews, true);
        BuildTeam(enemy, enemyViews, false);
        StartCoroutine(RunBattle());
    }

    // ---------------------------------------------------------------- layout

    void BuildHud(CardDatabase.HiddenLocationData loc)
    {
        var bar = UIFactory.CreateTopBar(root, "", out Button back, out title, out Text info);
        info.gameObject.SetActive(false);
        back.onClick.AddListener(() => { if (!finished && pauseMenu != null) OpenPause(); else GameSession.LoadScene(BackScene); });
        if (bossMode)
        {
            var gate = BossConfig.Current.Gate(bossGate);
            title.text = (Endless.IsEndlessGate(bossGate) ? $"BOSS  -  ENDLESS GATE {Endless.GateIndex(bossGate)}" : $"BOSS  -  GATE {bossGate}/{BossConfig.Current.gates.Count}") + (gate != null ? $"   <size=24><color=#FFB0B0>{gate.name}</color></size>" : "") + (testFight ? "   <size=22><color=#FFB23D>TEST FIGHT</color></size>" : "");
        }
        else if (npc != null)
            title.text = $"<color=#FFD54F>{npc.name.ToUpperInvariant()}</color>  <size=24>{npc.title}  -  3v3" + (loc != null ? $"  <color=#C9CEDA>{loc.anime}</color>" : "") + "</size>";
        else
        title.text = (Endless.IsEndlessHidden(location) ? $"HIDDEN ENDLESS {Endless.HiddenNumber(location)}" : $"HIDDEN LOC {location}") +
                     $"  -  FLOOR {floor}/{GameRules.HiddenFloorsPerLocation}" + (loc != null ? $"   <size=24><color=#C9CEDA>{loc.anime}</color></size>" : "");
        title.rectTransform.sizeDelta = new Vector2(1100, 80);
        UIFactory.BestFit(title, 20);

        speedButton = UIFactory.CreateButton(bar, "Speed", "SPEED x1", UIFactory.PanelLight, 22);
        UIFactory.Place((RectTransform)speedButton.transform, new Vector2(1f, 0.5f), new Vector2(-330, 0), new Vector2(180, 60));
        speedButton.onClick.AddListener(() => { speedIndex = (speedIndex + 1) % Speeds.Length; PlayerProfile.Data.battleSpeed = speedIndex == 0 ? 1 : 2; PlayerProfile.Save(); UpdateSpeed(); });
        skipButton = UIFactory.CreateButton(bar, "PauseButton", "PAUSE ||", new Color(0.6f, 0.25f, 0.35f), 22);   // SKIP was removed (Dec 2026)
        UIFactory.Place((RectTransform)skipButton.transform, new Vector2(1f, 0.5f), new Vector2(-130, 0), new Vector2(180, 60));
        skipButton.onClick.AddListener(OpenPause);
        TooltipTrigger.Add(skipButton.image, "<b>Pause</b>\nStops the fight: read the whole log, then RESUME, RETRY or EXIT. Escape or BACK also pause.");

        roundText = UIFactory.CreateText(root, "Round", "ROUND 1", 34, UIFactory.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
        UIFactory.Place(roundText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -130), new Vector2(400, 50));
        orderText = UIFactory.CreateText(root, "Order", "", 18, UIFactory.TextDim, TextAnchor.MiddleCenter);
        UIFactory.Place(orderText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -170), new Vector2(1800, 34));
        UIFactory.BestFit(orderText, 12);

        playerHp = TeamBar("PlayerHP", new Vector2(-430, -220), UIFactory.HpColor, 20, 32, 720);
        playerMana = TeamBar("PlayerMana", new Vector2(-430, -256), UIFactory.ManaColor, 15, 24, 720);
        enemyHp = TeamBar("EnemyHP", new Vector2(430, -220), UIFactory.HpColor, 20, 32, 720);
        enemyMana = TeamBar("EnemyMana", new Vector2(430, -256), UIFactory.ManaColor, 15, 24, 720);
        var top = new Vector2(0.5f, 1f);
        seriesHud = SeriesHud.Build(root, new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), 110f,
                                    top, new Vector2(-870f, -248f), new Vector2(870f, -248f), new Vector2(140f, 72f));
        seriesHud.AddBalance(root, new Vector2(0.5f, 0.5f), new Vector2(0f, -255f), 600f); // Yin & Yang: under the cards
        seriesHud.AddTrays(root, new Vector2(0.5f, 0.5f), new Vector2(-520f, -262f), new Vector2(520f, -262f), 0.85f); // Alchemy / Poker Hand: under each team's cards
        playerStatusArea = SideStatusArea.Build(root, "PlayerStatusIcons", top, new Vector2(-430, -300), new Vector2(720, 46), true, false, 44f, 1);
        enemyStatusArea = SideStatusArea.Build(root, "EnemyStatusIcons", top, new Vector2(430, -300), new Vector2(720, 46), false, false, 44f, 1);
        var pl = UIFactory.CreateText(root, "PlayerLabel", "YOUR TEAM", 24, new Color(0.55f, 0.85f, 1f), TextAnchor.MiddleLeft, FontStyle.Bold);
        UIFactory.Place(pl.rectTransform, new Vector2(0.5f, 1f), new Vector2(-380, -188), new Vector2(820, 30)); // starts over the bars (the Notes sit left of them)
        var el = UIFactory.CreateText(root, "EnemyLabel", bossMode ? "BOSS" : "ENEMY TEAM", 24, new Color(1f, 0.6f, 0.6f), TextAnchor.MiddleRight, FontStyle.Bold);
        UIFactory.Place(el.rectTransform, new Vector2(0.5f, 1f), new Vector2(380, -188), new Vector2(820, 30));
        playerStatus = UIFactory.CreateText(root, "PlayerStatus", "", 16, UIFactory.TextMain, TextAnchor.MiddleLeft);
        UIFactory.Place(playerStatus.rectTransform, new Vector2(0.5f, 1f), new Vector2(-480, -288), new Vector2(820, 28));
        enemyStatus = UIFactory.CreateText(root, "EnemyStatus", "", 16, UIFactory.TextMain, TextAnchor.MiddleRight);
        UIFactory.Place(enemyStatus.rectTransform, new Vector2(0.5f, 1f), new Vector2(480, -288), new Vector2(820, 28));
        playerStatus.gameObject.SetActive(false); // Dec 2026: the pictures in the status areas replace this text
        enemyStatus.gameObject.SetActive(false);

        var logBox = UIFactory.CreatePanel(root, "LogBox", new Color(0.03f, 0.03f, 0.07f, 0.85f), true);
        UIFactory.Place(logBox.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 16), new Vector2(1860, 200));
        var logHint = UIFactory.CreateText(logBox.transform, "Hint", "BATTLE LOG  -  scroll for more", 14, UIFactory.TextDim, TextAnchor.UpperRight, FontStyle.Italic);
        UIFactory.TopStrip(logHint.rectTransform, 4, 20, 16, 24);
        logScroll = UIFactory.CreateScroll(logBox.transform, "LogScroll", true, out RectTransform logContent);
        UIFactory.Stretch((RectTransform)logScroll.transform, 16, 8, 16, 8);
        UIFactory.AddVertical(logContent, 0f, 4);
        logText = UIFactory.CreateText(logContent, "Log", "", 17, UIFactory.TextMain, TextAnchor.UpperLeft);
        logText.verticalOverflow = VerticalWrapMode.Overflow;
        logScroll.horizontal = false;
        logScroll.scrollSensitivity = 30f;

        fxLayer = UIFactory.CreateRect("Fx", root);
        UIFactory.Stretch(fxLayer);
    }

    StatBar TeamBar(string name, Vector2 pos, Color color, int labelSize, float height = 32, float width = 820)
    {
        var b = StatBar.Build(root, name, color, labelSize);
        UIFactory.Place((RectTransform)b.transform, new Vector2(0.5f, 1f), pos, new Vector2(width, height));
        return b;
    }

    void BuildTeam(CardRuntime team, List<CardView> list, bool isPlayer)
    {
        for (int i = 0; i < team.members.Count; i++)
        {
            var m = team.members[i];
            var view = CardView.Build(arena, (isPlayer ? "P" : "E") + i);
            var rt = (RectTransform)view.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            bool solo = team.members.Count == 1;                   // a boss: one big card in the middle of its side
            rt.localScale = Vector3.one * (solo ? 0.8f : 0.6f);
            view.defenseScale = 0.75f; // Attacking Shield's sideways card keeps the row's width
            float x = (isPlayer ? -480f : 480f) + (solo ? 0f : (i - 1) * 272f);
            rt.anchoredPosition = new Vector2(x, 0f);
            view.ShowMember(m, team);
            if (view.hpBar != null) view.hpBar.gameObject.SetActive(false);   // HP and mana are the team's: shown above
            if (view.manaBar != null) view.manaBar.gameObject.SetActive(false);
            // the team's buffs and debuffs are shown once, at its side of the screen (first card's area)
            if (i == 0) view.SetStatusArea(isPlayer ? playerStatusArea : enemyStatusArea);
            else view.statusIconsHidden = true;
            view.idle = true;
            list.Add(view);
            views[m] = view;
        }
    }

    void UpdateSpeed()
    {
        var label = UIFactory.ButtonLabel(speedButton);
        if (label != null) label.text = $"SPEED x{Speeds[speedIndex]:0.#}";
        DamagePopup.SpeedMultiplier = Speed;
        UIFx.Speed = Speed;
    }

    void OnDestroy()
    {
        UIFx.Speed = 1f;
        DamagePopup.SpeedMultiplier = 1f;
        BattlePause.Paused = false;
    }

    // ---------------------------------------------------------------- pause (replaces SKIP, Dec 2026)

    bool FreeFight => npc != null || (bossMode && (testFight || PlayerProfile.HiddenTestMode)) || (!bossMode && PlayerProfile.HiddenTestMode);

    void SetupPause()
    {
        BattlePause.Paused = false;
        pauseMenu = BattlePauseMenu.Create(root);
        pauseMenu.getLog = () => string.Join("\n", logLines);
        pauseMenu.freeFight = FreeFight;
        pauseMenu.staminaCost = bossMode ? BossConfig.Current.staminaCost : PlayerProfile.StaminaCost;
        pauseMenu.exitLabel = npc != null ? "EXIT TO TOWN" : bossMode ? "EXIT TO BOSSES" : "EXIT TO MAP";
        pauseMenu.onExit = () => GameSession.LoadScene(BackScene);
        pauseMenu.onRetry = RetryFromPause;
    }

    void OpenPause()
    {
        if (finished || pauseMenu == null || pauseMenu.IsOpen) return;
        pauseMenu.Open();
    }

    string RetryFromPause()
    {
        if (npc != null)
        {
            if (PlayerProfile.NpcTeamProblem() is string p) return p;
            GameSession.StartNpcBattle(npc);
            return null;
        }
        return bossMode ? StartBossFight(bossGate) : StartHiddenFight(location, floor);
    }

    // ---------------------------------------------------------------- battle

    IEnumerator RunBattle()
    {
        SetupPause();
        float auraMul = AuraFarming.RewardMultiplier(player); // Aura Farming: +50% rewards in 3v3
        var engine = new BattleEngine(player, enemy, System.Environment.TickCount);
        lastEngine = engine;
        fullLog.Clear();
        if (seriesHud != null) seriesHud.Setup(player, enemy);
        engine.Begin();
        ApplySnapshot(engine.Events.Count > 0 ? engine.Events[0] : null);
        RefreshTeams();
        int processed = 0, guard = 0;
        while (guard++ < 20000)
        {
            while (processed < engine.Events.Count)
            {
                while ((TutorialRunner.HoldBattle || BattlePause.Paused) && !skipping) yield return null; // a tour or PAUSE is on screen
                var e = engine.Events[processed++];
                if (skipping) PlayInstant(e);
                else yield return PlayEvent(e, engine);
            }
            if (engine.IsOver) break;
            engine.Step();
        }
        finished = true;
        foreach (var v in playerViews.Concat(enemyViews)) { v.ResetPose(); v.RefreshLive(); }
        var state = engine.State;
        bool victory = state == BattleState.PlayerWon || (state == BattleState.Draw && !enemy.IsAlive);
        foreach (var v in victory ? enemyViews : playerViews) v.SetDefeated(true);
        if (victory && bossMode)
        {
            foreach (var v in playerViews) v.Victory();
            var rewards = PlayerProfile.ApplyBossVictory(bossGate, testFight, auraMul);
            var gate = BossConfig.Current.Gate(bossGate);
            ShowResult(true, $"You defeated {(gate != null ? gate.name : "the boss")} (gate {bossGate}) in {engine.Round} rounds.", rewards, false);
        }
        else if (victory && npc != null)
        {
            foreach (var v in playerViews) v.Victory();
            var rewards = PlayerProfile.ApplyNpcVictory(npc, auraMul);
            ShowResult(true, $"You beat {npc.name} in {engine.Round} rounds.", rewards, false);
        }
        else if (victory)
        {
            foreach (var v in playerViews) v.Victory();
            var rewards = PlayerProfile.ApplyHiddenVictory(location, floor, auraMul);
            ShowResult(true, $"You beat Hidden {(Endless.IsEndlessHidden(location) ? $"ENDLESS {Endless.HiddenNumber(location)}" : $"LOC {location}")} floor {floor} in {engine.Round} rounds.", rewards, false);
        }
        else if (bossMode)
        {
            int back = testFight || PlayerProfile.HiddenTestMode ? 0 : PlayerProfile.ApplyDefeat();
            string why = state == BattleState.Draw ? $"Time is up after {engine.Round} rounds." : $"Your team fell in round {engine.Round}.";
            ShowResult(false, why + (back > 0 ? $"\nReturning Heroes: +{back} stamina." : "") + "\nThe boss acts several times a round: try faster cards, healing or debuffs in your 3 slots.", null, false);
        }
        else if (npc != null)
        {
            string why = state == BattleState.Draw ? $"Time is up after {engine.Round} rounds." : $"Your team fell in round {engine.Round}.";
            ShowResult(false, $"{npc.name}: \"{npc.loseLine}\"\n{why}\n<color=#7CFC6A>Free fight: try again as often as you like.</color>", null, false);
        }
        else
        {
            int back = PlayerProfile.ApplyDefeat();
            string why = state == BattleState.Draw ? $"Time is up after {engine.Round} rounds." : $"Your team fell in round {engine.Round}.";
            ShowResult(false, why + (back > 0 ? $"\nReturning Heroes: +{back} stamina." : "") + "\nTry other builds in your 3 slots: SPD decides who acts first, and talents work for the whole team.", null, false);
        }
    }

    float Wait(float s) => s / Mathf.Max(0.1f, Speed);

    CardView ViewOf(BattleEvent e) => e.member != null && views.TryGetValue(e.member, out var v) ? v : null;

    List<CardView> SideOf(CardRuntime team) => team == player ? playerViews : enemyViews;

    void ApplySnapshot(BattleEvent e)
    {
        if (e == null) return;
        playerHp.Set(Mathf.Max(0, e.playerHp), Mathf.Max(1, e.playerMaxHp), Mathf.Max(0, e.playerShield), skipping);
        enemyHp.Set(Mathf.Max(0, e.enemyHp), Mathf.Max(1, e.enemyMaxHp), Mathf.Max(0, e.enemyShield), skipping);
        playerMana.Set(Mathf.Max(0, e.playerMana), Mathf.Max(1, e.playerMaxMana), skipping);
        enemyMana.Set(Mathf.Max(0, e.enemyMana), Mathf.Max(1, e.enemyMaxMana), skipping);
        float p = e.playerMaxHp > 0 ? (float)e.playerHp / e.playerMaxHp : 0f, q = e.enemyMaxHp > 0 ? (float)e.enemyHp / e.enemyMaxHp : 0f;
        playerHp.SetColor(p > 0.5f ? UIFactory.HpColor : p > 0.25f ? new Color(1f, 0.8f, 0.25f) : UIFactory.Bad);
        enemyHp.SetColor(q > 0.5f ? UIFactory.HpColor : q > 0.25f ? new Color(1f, 0.8f, 0.25f) : UIFactory.Bad);
        if (seriesHud != null) seriesHud.Apply(e, skipping);
    }

    void RefreshTeams()
    {
        foreach (var v in playerViews) v.RefreshLive();
        foreach (var v in enemyViews) v.RefreshLive();
        playerHp.SetMarkers(player.mechaParts, player.mechaBroken); // Mecha Suit's part lines
        enemyHp.SetMarkers(enemy.mechaParts, enemy.mechaBroken);
        string ps = player.StatusSummary(), es = enemy.StatusSummary();
        playerStatus.text = string.IsNullOrEmpty(ps) ? "" : ps;
        enemyStatus.text = string.IsNullOrEmpty(es) ? "" : es;
    }

    void Log(string line)
    {
        if (string.IsNullOrEmpty(line)) return;
        fullLog.Add(line);
        logLines.Add(line);
        while (logLines.Count > 250) logLines.RemoveAt(0); // the last 250 lines; scroll up to read them
        // follow the newest line unless the player scrolled up to read
        bool atBottom = logScroll == null || logScroll.verticalNormalizedPosition <= 0.02f || logScroll.content.rect.height <= logScroll.viewport.rect.height + 1f;
        logText.text = string.Join("\n", logLines);
        if (logScroll != null && atBottom)
        {
            Canvas.ForceUpdateCanvases();
            logScroll.verticalNormalizedPosition = 0f;
        }
    }

    void PlayInstant(BattleEvent e)
    {
        if (e.type != BattleEventType.TurnStart) Log(e.text);
        ApplySnapshot(e);
        if (e.type == BattleEventType.RoundStart) roundText.text = $"ROUND {e.round}";
        if (e.type == BattleEventType.RoundStart || e.type == BattleEventType.BattleEnd) RefreshTeams();
    }

    Vector2 PopupPos(CardRuntime team, CardView view)
    {
        var target = view != null ? (RectTransform)view.transform : null;
        if (target == null)
        {
            var side = SideOf(team);
            target = side.Count > 1 ? (RectTransform)side[1].transform : null;
        }
        if (target == null) return Vector2.zero;
        Vector3 world = target.TransformPoint(new Vector3(0, CardView.Height * 0.2f, 0));
        return fxLayer.InverseTransformPoint(world);
    }

    IEnumerator PlayEvent(BattleEvent e, BattleEngine engine)
    {
        ApplySnapshot(e);
        var actorView = ViewOf(e);
        float dir = e.actor == player ? 1f : -1f;
        switch (e.type)
        {
            case BattleEventType.RoundStart:
                Log(e.text);
                roundText.text = $"ROUND {e.round}";
                orderText.text = "ORDER: " + string.Join("  >  ", engine.TeamTurnOrder().Select(m => $"{(player.members.Contains(m) ? "<color=#8FD3FF>" : "<color=#FF9E9E>")}{m.name} {m.Speed(player.members.Contains(m) ? player : enemy)}</color>"));
                RefreshTeams();
                yield return new PausableWait(Wait(0.35f));
                break;
            case BattleEventType.TurnStart:
                if (actorView != null) { actorView.Pulse(Wait(0.3f), 0.08f); actorView.Flash(new Color(1f, 1f, 1f, 0.35f), Wait(0.25f)); }
                yield return new PausableWait(Wait(0.18f));
                break;
            case BattleEventType.SkillActivated:
                Log(e.text);
                if (actorView != null) actorView.Flash(new Color(0.45f, 0.85f, 1f, 0.7f), Wait(0.5f));
                DamagePopup.Spawn(fxLayer, PopupPos(e.actor, actorView), e.skill != null ? e.skill.DisplayName.ToUpperInvariant() : "SKILL", new Color(0.55f, 0.9f, 1f), 34, 1.2f);
                SfxSynth.Play("skill", 0.6f);
                yield return new PausableWait(Wait(0.55f));
                RefreshTeams();
                break;
            case BattleEventType.NormalAttack:
                Log(e.text);
                if (actorView != null) actorView.Lunge(dir, Wait(0.3f));
                SfxSynth.Play("sword_swing", e.crit ? 0.8f : 0.55f);
                yield return new PausableWait(Wait(0.22f));
                break;
            case BattleEventType.Damage:
            {
                Log(e.text);
                bool crit = e.kind == DamageKind.Critical;
                var side = SideOf(e.target);
                foreach (var v in side) v.Shake(Wait(0.2f), crit ? 12f : 6f);
                SfxSynth.Play(crit ? "sword_crit" : e.kind == DamageKind.Burn ? "burn" : e.kind == DamageKind.Poison ? "poison" : "sword_hit", crit ? 0.9f : 0.6f, Random.Range(0.94f, 1.06f));
                if (crit) SfxSynth.Play("hurt", 0.45f);
                DamagePopup.Spawn(fxLayer, PopupPos(e.target, null) + new Vector2(Random.Range(-60f, 60f), 0), (crit ? "CRIT " : "") + e.amount.ToString("N0"),
                                  crit ? new Color(1f, 0.75f, 0.2f) : e.kind == DamageKind.True ? new Color(0.8f, 0.6f, 1f) : e.kind == DamageKind.Burn ? new Color(1f, 0.55f, 0.2f) : e.kind == DamageKind.Poison ? new Color(0.5f, 1f, 0.4f) : Color.white,
                                  crit ? 46 : 36);
                yield return new PausableWait(Wait(0.2f));
                break;
            }
            case BattleEventType.Heal:
                Log(e.text);
                DamagePopup.Spawn(fxLayer, PopupPos(e.target, null) + new Vector2(0, 40), "+" + e.amount.ToString("N0"), new Color(0.4f, 1f, 0.6f), 32);
                yield return new PausableWait(Wait(0.14f));
                break;
            case BattleEventType.Evaded:
                Log(e.text);
                DamagePopup.Spawn(fxLayer, PopupPos(e.target, null), e.miss ? "MISS" : "EVADE", new Color(0.7f, 0.85f, 1f), 34);
                SfxSynth.Play("sword_miss", 0.7f);
                yield return new PausableWait(Wait(0.25f));
                break;
            case BattleEventType.TurnSkipped:
                Log(e.text);
                if (actorView != null) actorView.Shake(Wait(0.3f), 8f);
                DamagePopup.Spawn(fxLayer, PopupPos(e.actor, actorView), "SKIP", new Color(1f, 0.9f, 0.3f), 32);
                yield return new PausableWait(Wait(0.35f));
                break;
            case BattleEventType.BattleEnd:
                Log(e.text);
                RefreshTeams();
                yield return new PausableWait(Wait(0.4f));
                break;
            default:
                Log(e.text);
                if (e.type == BattleEventType.Status || e.type == BattleEventType.PassiveTriggered) RefreshTeams();
                if (!skipping && e.text != null && e.text.Contains("barrier absorbs")) // a barrier holds the hit, or breaks
                    SfxSynth.Play(e.text.Contains("breaks") ? "shield_break" : "block", e.text.Contains("breaks") ? 0.75f : 0.55f, Random.Range(0.95f, 1.05f));
                if (e.tag == "weather" && !skipping) // the weather's element flashes in the middle of the screen
                {
                    WeatherFlash.Show(fxLayer, (CardElement)e.amount);
                    SfxSynth.Play("whoosh", 0.45f, 0.8f);
                    yield return new PausableWait(Wait(0.4f));
                    break;
                }
                yield return new PausableWait(Wait(e.type == BattleEventType.BattleStart ? 0.4f : 0.08f));
                break;
        }
    }

    // ---------------------------------------------------------------- save log

    /// <summary>SAVE BATTLE LOG (3v3, boss, travellers): same file as the 1v1 screen's (<see cref="BattleLogFile"/>).</summary>
    /// <summary>The whole log file (readable log + data block) and its default file name.</summary>
    string BuildLogText(out string defaultName)
    {
        var st = lastEngine.State;
        string result = st == BattleState.PlayerWon ? "VICTORY" : st == BattleState.EnemyWon ? "DEFEAT" : "DRAW";
        string mode = bossMode ? "boss" : npc != null ? "npc 3v3" : "hidden 3v3";
        string headline = bossMode ? $"BOSS - Gate {bossGate} - {result}" : npc != null ? $"TRAVELLER {npc.name} - 3v3 - {result}" : $"HIDDEN LOC {location} - Floor {floor} - {result}";
        string stamp = System.DateTime.Now.ToString("yyyy-MM-dd_HHmm");
        defaultName = bossMode ? $"AniGame_battle_BOSS{bossGate}_{result}_{stamp}" : npc != null ? $"AniGame_battle_NPC_{result}_{stamp}" : $"AniGame_battle_HIDDEN{location}_F{floor}_{result}_{stamp}";
        return BattleLogFile.Build(mode, headline, result, bossMode ? bossGate : location, floor, fullLog, lastEngine, player, enemy);
    }

    Button analyzeButton;
    bool analyzing;

    /// <summary>ANALYZE IN BROWSER: sends the log to the online analyzer and opens it in the browser (no file is saved).</summary>
    void AnalyzeInBrowser()
    {
        if (analyzing || lastEngine == null || fullLog.Count == 0) return;
        string text = BuildLogText(out string defaultName);
        analyzing = true;
        StartCoroutine(AnalyzeRoutine(text, defaultName));
    }

    System.Collections.IEnumerator AnalyzeRoutine(string text, string defaultName)
    {
        var label = UIFactory.ButtonLabel(analyzeButton);
        yield return BattleAnalyzerLink.Send(text, defaultName, msg =>
        {
            if (label != null) label.text = msg.Contains("Opened") ? "OPENED!" : msg.StartsWith("Sending") ? "SENDING..." : "SAVED INSTEAD";
            if (analyzeButton != null) TooltipTrigger.Add(analyzeButton.image, msg);
        });
        analyzing = false;
    }

    void SaveBattleLog()
    {
        if (lastEngine == null || fullLog.Count == 0) return;
        string text = BuildLogText(out string defaultName);
        string path = FileDialogs.Supported ? FileDialogs.SaveFile("Save battle log", "Text file", "txt", defaultName) : null;
        if (path == null && FileDialogs.Supported) return; // cancelled
        try
        {
            if (path == null)
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "BattleLogs");
                System.IO.Directory.CreateDirectory(dir);
                path = System.IO.Path.Combine(dir, defaultName + ".txt");
            }
            System.IO.File.WriteAllText(path, text);
            UIFactory.ButtonLabel(saveLogButton).text = "SAVED!";
            TooltipTrigger.Add(saveLogButton.image, $"<b>Battle log saved</b>\n{path}");
            SfxSynth.Play("buff", 0.6f);
        }
        catch (System.Exception ex)
        {
            UIFactory.ButtonLabel(saveLogButton).text = "SAVE FAILED";
            TooltipTrigger.Add(saveLogButton.image, $"<b>Could not save the log</b>\n{ex.Message}");
        }
    }

    // ---------------------------------------------------------------- result

    void ShowResult(bool victory, string body, BattleRewards rewards, bool fatal)
    {
        finished = true;
        if (resultPanel == null)
        {
            var dim = UIFactory.CreateImage(root, "Result", new Color(0, 0, 0, 0.7f), null, false, true);
            UIFactory.Stretch(dim.rectTransform);
            resultPanel = dim.gameObject;
            var panel = UIFactory.CreatePanel(dim.transform, "Panel", new Color(0.08f, 0.07f, 0.14f, 0.98f), true);
            UIFactory.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 560));
            UIFactory.AddOutline(panel, new Color(0.75f, 0.5f, 1f, 0.8f), 3f);
            resultTitle = UIFactory.CreateText(panel.transform, "Title", "", 60, UIFactory.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.TopStrip(resultTitle.rectTransform, 24, 80, 20, 20);
            resultBody = UIFactory.CreateText(panel.transform, "Body", "", 24, UIFactory.TextMain, TextAnchor.UpperCenter);
            UIFactory.TopStrip(resultBody.rectTransform, 120, 300, 40, 40);
            resultBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            nextButton = UIFactory.CreateButton(panel.transform, "Next", "NEXT FLOOR", new Color(1f, 0.35f, 0.62f), 26);
            UIFactory.Place((RectTransform)nextButton.transform, new Vector2(0.5f, 0f), new Vector2(-290, 30), new Vector2(260, 70));
            retryButton = UIFactory.CreateButton(panel.transform, "Retry", "RETRY", UIFactory.Accent, 26);
            UIFactory.Place((RectTransform)retryButton.transform, new Vector2(0.5f, 0f), new Vector2(0, 30), new Vector2(260, 70));
            mapButton = UIFactory.CreateButton(panel.transform, "Map", "MAP", UIFactory.PanelLight, 26);
            UIFactory.Place((RectTransform)mapButton.transform, new Vector2(0.5f, 0f), new Vector2(290, 30), new Vector2(260, 70));
            mapButton.onClick.AddListener(() => GameSession.LoadScene(BackScene));
            saveLogButton = UIFactory.CreateButton(panel.transform, "SaveLog", "SAVE BATTLE LOG", new Color(0.25f, 0.3f, 0.45f), 18);
            UIFactory.Place((RectTransform)saveLogButton.transform, new Vector2(1f, 1f), new Vector2(-24, -24), new Vector2(220, 46));
            saveLogButton.onClick.AddListener(SaveBattleLog);
            TooltipTrigger.Add(saveLogButton.image, "<b>Save battle log</b>\nThe whole log plus the data the Battle Log Analyzer reads: both teams' cards, stats and every talent number of this fight.");
            analyzeButton = UIFactory.CreateButton(panel.transform, "AnalyzeLog", "ANALYZE IN BROWSER", new Color(0.42f, 0.31f, 0.85f), 18);
            UIFactory.Place((RectTransform)analyzeButton.transform, new Vector2(1f, 1f), new Vector2(-24, -78), new Vector2(220, 46));
            analyzeButton.onClick.AddListener(AnalyzeInBrowser);
        }
        saveLogButton.gameObject.SetActive(!fatal && lastEngine != null);
        UIFactory.ButtonLabel(saveLogButton).text = "SAVE BATTLE LOG";
        analyzeButton.gameObject.SetActive(!fatal && lastEngine != null);
        UIFactory.ButtonLabel(analyzeButton).text = "ANALYZE IN BROWSER";
        TooltipTrigger.Add(analyzeButton.image, BattleAnalyzerLink.Tooltip);
        resultPanel.SetActive(true);
        resultPanel.transform.SetAsLastSibling();
        resultTitle.text = fatal ? "CAN'T START" : victory ? "VICTORY!" : "DEFEAT";
        resultTitle.color = fatal ? UIFactory.Bad : victory ? UIFactory.Gold : new Color(1f, 0.45f, 0.45f);
        var sb = new System.Text.StringBuilder(body);
        if (rewards != null)
        {
            sb.Append("\n\n");
            foreach (var l in rewards.lines) sb.Append("<color=#FFD54F>").Append(l).Append("</color>\n");
            foreach (var n in rewards.notes) sb.Append("<color=#C9A2FF>").Append(n).Append("</color>\n");
        }
        int cost = bossMode ? BossConfig.Current.staminaCost : PlayerProfile.StaminaCost;
        if (npc == null) sb.Append($"\n<size=18><color=#9AA4B5>Stamina {PlayerProfile.Data.stamina}/{PlayerProfile.MaxStamina} (each fight costs {cost})</color></size>");
        resultBody.text = sb.ToString();
        if (npc != null)
        {
            UIFactory.ButtonLabel(mapButton).text = "TOWN";
            nextButton.gameObject.SetActive(false);
            retryButton.gameObject.SetActive(!fatal && !victory); // a beaten NPC is gone
            retryButton.onClick.RemoveAllListeners();
            var again = npc;
            retryButton.onClick.AddListener(() => { if (PlayerProfile.NpcTeamProblem() is string p) resultBody.text = p; else GameSession.StartNpcBattle(again); });
            SfxSynth.Play(victory ? "buff" : "lose", 0.7f);
            return;
        }
        if (bossMode)
        {
            UIFactory.ButtonLabel(nextButton).text = "NEXT GATE";
            UIFactory.ButtonLabel(mapButton).text = "BOSSES";
            bool next = victory && !fatal && !testFight && BossConfig.Current.Gate(bossGate + 1) != null; // endless gates never run out
            nextButton.gameObject.SetActive(next);
            retryButton.gameObject.SetActive(!fatal);
            nextButton.onClick.RemoveAllListeners();
            retryButton.onClick.RemoveAllListeners();
            nextButton.onClick.AddListener(() => TryStartBoss(bossGate + 1));
            retryButton.onClick.AddListener(() => TryStartBoss(bossGate));
            SfxSynth.Play(victory ? "buff" : "lose", 0.7f);
            return;
        }

        int nextLoc = floor < GameRules.HiddenFloorsPerLocation ? location : location + 1;
        int nextFloor = floor < GameRules.HiddenFloorsPerLocation ? floor + 1 : 1;
        bool hasNext = victory && !fatal && CardDatabase.Instance != null && (Endless.IsEndlessHidden(nextLoc) || CardDatabase.Instance.GetHidden(nextLoc) != null); // endless floors never run out
        nextButton.gameObject.SetActive(hasNext);
        retryButton.gameObject.SetActive(!fatal);
        nextButton.onClick.RemoveAllListeners();
        retryButton.onClick.RemoveAllListeners();
        nextButton.onClick.AddListener(() => TryStart(nextLoc, nextFloor));
        retryButton.onClick.AddListener(() => TryStart(location, floor));
        SfxSynth.Play(victory ? "buff" : "lose", 0.7f);
    }

    void TryStartBoss(int gate)
    {
        string err = StartBossFight(gate);
        if (err != null) { resultBody.text = err; SfxSynth.Play("fail", 0.6f); }
    }

    /// <summary>Pays and starts a boss fight; returns why it can't, or null.</summary>
    string StartBossFight(int gate)
    {
        bool test = testFight || PlayerProfile.HiddenTestMode;
        string problem = test ? null : PlayerProfile.BossTeamProblem();
        if (problem != null) return problem;
        int cost = BossConfig.Current.staminaCost;
        if (!test && !PlayerProfile.TrySpendStamina(cost))
            return $"Not enough stamina: each boss fight costs {cost} (you have {PlayerProfile.Data.stamina}).";
        GameSession.StartBossBattle(gate, testFight);
        return null;
    }

    void TryStart(int loc, int fl)
    {
        string err = StartHiddenFight(loc, fl);
        if (err != null) { resultBody.text = err; SfxSynth.Play("fail", 0.6f); }
    }

    /// <summary>Pays and starts a Hidden Location fight; returns why it can't, or null.</summary>
    string StartHiddenFight(int loc, int fl)
    {
        string problem = PlayerProfile.HiddenTeamProblem();
        if (problem != null) return problem;
        if (!PlayerProfile.HiddenTestMode && !PlayerProfile.TrySpendStamina(PlayerProfile.StaminaCost))
            return $"Not enough stamina: each fight costs {PlayerProfile.StaminaCost} (you have {PlayerProfile.Data.stamina}).";
        GameSession.StartHiddenBattle(loc, fl);
        return null;
    }

    void Update()
    {
        // SKIP (button and Space) was removed in Dec 2026: the button is PAUSE now and hides once the fight is over
        if (finished && skipButton != null && skipButton.gameObject.activeSelf) skipButton.gameObject.SetActive(false);
    }
}
