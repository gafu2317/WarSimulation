using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class CombatCountryResultPanel
{
    private const float CardWidth = 336f, CardHeight = 248f, StandaloneCardHeight = 184f, Gap = 16f, Columns = 5;
    private static readonly Color Gold = new(1f, .84f, .42f), Danger = new(1f, .42f, .36f);
    private static readonly Color Face = new(.06f, .08f, .12f, .95f), Light = new(1f, 1f, 1f, .62f);
    private static readonly Color AllyColor = new(.24f, .5f, .86f), EnemyColor = new(.76f, .24f, .24f);

    private readonly CountryUiKit _kit;
    private readonly TMP_FontAsset _font;
    private readonly Material _material;
    private readonly RectTransform _root, _cards;
    private readonly GridLayoutGroup _grid;
    private readonly CanvasGroup _head;
    private readonly TextMeshProUGUI _gain;
    private readonly (Image Fill, TextMeshProUGUI Value) _allyStone, _enemyStone;
    private readonly List<(RectTransform Body, CanvasGroup Group)> _reveals = new();
    private readonly List<(Image Fill, float From, float To, int Order)> _drains = new();
    private readonly RectTransform _reward;
    private readonly Image _rewardIcon;
    private readonly TextMeshProUGUI _rewardValue;
    private int _rewardAmount;
    private float _allyRatio, _enemyRatio, _currentCardHeight = CardHeight;
    private int _allyStoneHp, _allyStoneMaxHp, _enemyStoneHp, _enemyStoneMaxHp;

    public CombatCountryResultPanel(Transform parent, TMP_FontAsset font, Material material)
    {
        _font = font; _material = material;
        _kit = new CountryUiKit(font, CombatHudTheme.RoundedFillSprite);
        _root = CountryUiKit.Node("CountryResult", parent);
        _root.sizeDelta = new Vector2(1920f, 1080f);
        _head = CountryUiKit.Node("Head", _root).gameObject.AddComponent<CanvasGroup>();
        var head = (RectTransform)_head.transform;
        head.sizeDelta = _root.sizeDelta;
        _gain = Text(head, "Gain", 40f, Color.white, TextAlignmentOptions.Center, true);
        CountryUiKit.Place(_gain.rectTransform, new Vector2(.5f, .5f), new Vector2(0f, 226f), new Vector2(1600f, 56f));
        _allyStone = Stone(head, -1f, "味方の魔石", AllyColor);
        _enemyStone = Stone(head, 1f, "敵の魔石", EnemyColor);
        var versus = Text(head, "Versus", 30f, Gold, TextAlignmentOptions.Center, true);
        CountryUiKit.Place(versus.rectTransform, new Vector2(.5f, .5f), new Vector2(0f, 160f), new Vector2(100f, 50f));
        versus.text = "VS";

        _reward = CountryUiKit.Node("Reward", head);
        _reward.anchoredPosition = new Vector2(0f, 232f);
        foreach (float side in new[] { -1f, 1f })
        {
            Wing(side, 0f, 88f, new Color(.55f, .36f, .06f, .95f));
            Wing(side, 44f, 3f, Gold);
            Wing(side, -44f, 3f, Gold);
        }
        _rewardIcon = CountryUiKit.Node("Icon", _reward).gameObject.AddComponent<Image>();
        _rewardIcon.preserveAspect = true; _rewardIcon.raycastTarget = false;
        CountryUiKit.Place(_rewardIcon.rectTransform, new Vector2(.5f, .5f), new Vector2(-150f, 0f), new Vector2(104f, 104f));
        var purse = Text(_reward, "Label", 34f, Color.white, TextAlignmentOptions.Center, true);
        CountryUiKit.Place(purse.rectTransform, new Vector2(.5f, .5f), new Vector2(-48f, 0f), new Vector2(90f, 50f));
        purse.text = "国庫";
        _rewardValue = Text(_reward, "Value", 80f, new Color(1f, .93f, .62f), TextAlignmentOptions.MidlineLeft, true);
        CountryUiKit.Place(_rewardValue.rectTransform, new Vector2(.5f, .5f), new Vector2(152f, 0f), new Vector2(290f, 96f));

        var scroll = _kit.Scroll(_root, "Cards", out _cards);
        CountryUiKit.Place((RectTransform)scroll.transform, new Vector2(.5f, .5f), new Vector2(0f, -156f),
            new Vector2(Columns * CardWidth + (Columns - 1) * Gap + 40f, 2 * CardHeight + Gap + 12f));
        Object.DestroyImmediate(_cards.GetComponent<VerticalLayoutGroup>());
        var grid = _cards.gameObject.AddComponent<GridLayoutGroup>();
        _grid = grid;
        grid.padding = new RectOffset(4, 4, 4, 4);
        grid.cellSize = new Vector2(CardWidth, CardHeight);
        grid.spacing = new Vector2(Gap, Gap);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = (int)Columns;
        grid.childAlignment = TextAnchor.UpperCenter;
        _root.gameObject.SetActive(false);
    }

    public void Show(
        CombatBattleResult result,
        CountryBattle battle,
        bool victory,
        System.Func<WeaponKind, Sprite> resolveWeaponSprite = null)
    {
        _root.gameObject.SetActive(true);
        _gain.text = battle != null
            ? (battle.Resolved ? Outcome(battle, victory) : string.Empty)
            : (victory ? "敵の魔石を破壊" : "味方の魔石が破壊された");
        _gain.color = victory ? Gold : new Color(1f, .86f, .84f);
        _rewardAmount = battle?.Reward ?? 0;
        _reward.gameObject.SetActive(_rewardAmount > 0);
        _gain.gameObject.SetActive(_rewardAmount == 0);
        _rewardIcon.sprite = battle?.RewardIcon;
        _allyRatio = Ratio(result?.Allies);
        _enemyRatio = Ratio(result?.Enemies);
        _allyStoneHp = result?.Allies?.MagicStoneHp ?? 0;
        _allyStoneMaxHp = result?.Allies?.MagicStoneMaxHp ?? 0;
        _enemyStoneHp = result?.Enemies?.MagicStoneHp ?? 0;
        _enemyStoneMaxHp = result?.Enemies?.MagicStoneMaxHp ?? 0;
        _allyStone.Value.text = StoneText(result?.Allies);
        _enemyStone.Value.text = StoneText(result?.Enemies);
        _currentCardHeight = battle != null ? CardHeight : StandaloneCardHeight;
        _grid.cellSize = new Vector2(CardWidth, _currentCardHeight);

        for (int i = _cards.childCount - 1; i >= 0; i--)
        {
            var child = _cards.GetChild(i).gameObject;
            child.SetActive(false);
            child.transform.SetParent(null, false);
            if (Application.isPlaying) Object.Destroy(child);
            else Object.DestroyImmediate(child);
        }
        _reveals.Clear(); _drains.Clear();
        var characters = result?.Allies?.Characters;
        int mvp = characters != null ? CombatBattleResultView.MvpIndex(characters) : -1;
        int cardCount = 0;

        if (battle != null)
        {
            cardCount = battle.Soldiers.Count;
            for (int i = 0; i < cardCount; i++)
            {
                var soldier = battle.Soldiers[i];
                var after = i < battle.Aftermaths.Count ? battle.Aftermaths[i] : (CountryBattle.Aftermath?)null;
                var stats = characters != null && i < characters.Count ? characters[i] : null;
                Card(i, soldier.Name, soldier.WeaponName, soldier.Icon, soldier.WeaponImage, after, stats, i == mvp);
            }
        }
        else if (characters != null)
        {
            cardCount = characters.Count;
            for (int i = 0; i < cardCount; i++)
            {
                var c = characters[i];
                var weaponImage = resolveWeaponSprite?.Invoke(c.WeaponKind);
                Card(i, c.DisplayName, c.WeaponDisplayName, null, weaponImage, null, c, i == mvp);
            }
        }

        int rows = Mathf.Clamp(Mathf.CeilToInt(cardCount / Columns), 1, 2);
        var scroll = (RectTransform)_cards.parent.parent;
        scroll.sizeDelta = new Vector2(scroll.sizeDelta.x, rows * _currentCardHeight + (rows - 1) * Gap + 12f);
        var scrollRect = scroll.GetComponent<ScrollRect>();
        bool scrollable = cardCount > Columns * 2;
        scrollRect.vertical = scrollable;
        if (scrollRect.verticalScrollbar != null) scrollRect.verticalScrollbar.gameObject.SetActive(scrollable);
        _cards.anchoredPosition = Vector2.zero;
    }

    public void Hide() => _root.gameObject.SetActive(false);

    public void Animate(float time)
    {
        if (!_root.gameObject.activeSelf) return;
        float head = Out((time - .50f) / .30f);
        _head.alpha = head;
        ((RectTransform)_head.transform).anchoredPosition = new Vector2(0f, -16f * (1f - head));
        _reward.localScale = Vector3.one * Mathf.Lerp(1.5f, 1f, Out((time - .60f) / .35f));
        _rewardValue.text = $"+{CountryResourceDisplay.Format(Mathf.RoundToInt(_rewardAmount * Out((time - .80f) / .70f)))}";
        _rewardValue.rectTransform.localScale = Vector3.one * (1f + .2f * Mathf.Sin(Mathf.Clamp01((time - 1.5f) / .3f) * Mathf.PI));
        float drop = Out((time - .65f) / .60f);
        Fill(_allyStone.Fill, Mathf.Lerp(1f, _allyRatio, drop));
        Fill(_enemyStone.Fill, Mathf.Lerp(1f, _enemyRatio, drop));
        if (_allyStoneMaxHp > 0 || _allyStoneHp > 0)
            _allyStone.Value.text = StoneText(drop >= 1f ? _allyStoneHp : Mathf.RoundToInt(Mathf.Lerp(_allyStoneMaxHp, _allyStoneHp, drop)), _allyStoneMaxHp);
        if (_enemyStoneMaxHp > 0 || _enemyStoneHp > 0)
            _enemyStone.Value.text = StoneText(drop >= 1f ? _enemyStoneHp : Mathf.RoundToInt(Mathf.Lerp(_enemyStoneMaxHp, _enemyStoneHp, drop)), _enemyStoneMaxHp);
        for (int i = 0; i < _reveals.Count; i++)
        {
            float p = Out((time - .72f - .045f * Mathf.Min(i, 20)) / .35f);
            _reveals[i].Group.alpha = p;
            _reveals[i].Body.anchoredPosition = new Vector2(0f, -40f * (1f - p));
        }
        foreach (var (fill, from, to, order) in _drains)
            CountryUiKit.SetBar(fill, Mathf.Lerp(from, to, Out((time - 1.02f - .045f * Mathf.Min(order, 20)) / .50f)));
    }

    internal static string Outcome(CountryBattle battle, bool victory)
    {
        if (battle.IsDefense) return victory ? $"{battle.Region}を守り抜いた" : $"{battle.Region}の防衛に失敗した";
        string home = battle.ReturnDate is { } date ? $"　{date}に帰還" : string.Empty;
        return (victory ? $"{battle.Region}を獲得" : "領地は獲得できなかった") + home;
    }

    private static float Ratio(CombatBattleTeamResult team) =>
        team == null || team.MagicStoneMaxHp <= 0 ? 0f : Mathf.Clamp01((float)team.MagicStoneHp / team.MagicStoneMaxHp);

    private static string StoneText(CombatBattleTeamResult team) =>
        team == null ? string.Empty : StoneText(team.MagicStoneHp, team.MagicStoneMaxHp);

    private static string StoneText(int hp, int maxHp) =>
        $"<mspace=0.56em>{hp}</mspace><size=70%><color=#FFFFFF90> / {maxHp}</color></size>";

    private (Image, TextMeshProUGUI) Stone(RectTransform head, float side, string caption, Color color)
    {
        var track = _kit.Box(head, side < 0 ? "AllyStone" : "EnemyStone", CountryUiKit.Track, 0f);
        CountryUiKit.Place(track.rectTransform, new Vector2(.5f, .5f), new Vector2(330f * side, 160f), new Vector2(520f, 18f));
        var fill = _kit.Box(track.transform, "Fill", Color.Lerp(color, Color.white, .3f), 0f);
        fill.rectTransform.pivot = new Vector2(side < 0 ? 1f : 0f, .5f);
        var label = Text(head, "Caption", 24f, Light, side < 0 ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.MidlineLeft);
        CountryUiKit.Place(label.rectTransform, new Vector2(.5f, .5f), new Vector2(735f * side, 176f), new Vector2(250f, 32f));
        label.text = caption;
        var value = Text(head, "Value", 30f, Color.white, label.alignment, true);
        CountryUiKit.Place(value.rectTransform, new Vector2(.5f, .5f), new Vector2(735f * side, 142f), new Vector2(250f, 38f));
        return (fill, value);
    }

    private void Wing(float side, float y, float height, Color color)
    {
        var wing = CountryUiKit.Slant(_reward, "Wing", color, 0f, 0f).rectTransform;
        wing.pivot = new Vector2(0f, .5f);
        wing.anchoredPosition = new Vector2(0f, y);
        wing.sizeDelta = new Vector2(420f, height);
        wing.localScale = new Vector3(side, 1f, 1f);
    }

    private static void Fill(Image fill, float ratio)
    {
        var rect = fill.rectTransform;
        bool fromRight = rect.pivot.x > .5f;
        rect.anchorMin = new Vector2(fromRight ? 1f - ratio : 0f, 0f);
        rect.anchorMax = new Vector2(fromRight ? 1f : ratio, 1f);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private void Card(
        int order,
        string soldierName,
        string weaponName,
        Sprite portrait,
        Sprite weaponImage,
        CountryBattle.Aftermath? after,
        CombatBattleCharacterResult stats,
        bool mvp)
    {
        var cell = CountryUiKit.Node("Soldier", _cards);
        var body = CountryUiKit.Fill(CountryUiKit.Node("Body", cell));
        var group = body.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        _reveals.Add((body, group));
        bool down = after?.RevivalDue != null || (after == null && stats != null && !stats.IsAlive);
        bool broken = after is { } a && a.DurabilityBefore > 0 && a.Durability == 0;
        Color accent = mvp ? Gold : down ? Danger : AllyColor;

        if (mvp) CountryUiKit.Fill(_kit.Box(body, "Frame", Gold, 12f).rectTransform, -3f, -3f, -3f, -3f);
        CountryUiKit.Fill(_kit.Box(body, "Face", Face, 10f).rectTransform);
        var stripe = _kit.Box(body, "Stripe", accent, 3f).rectTransform;
        stripe.anchorMin = Vector2.zero; stripe.anchorMax = new Vector2(0f, 1f); stripe.pivot = new Vector2(0f, .5f);
        stripe.offsetMin = new Vector2(4f, 10f); stripe.offsetMax = new Vector2(10f, -10f);
        if (mvp)
        {
            var glow = CountryUiKit.Slant(body, "Glow", new Color(Gold.r, Gold.g, Gold.b, .2f), 0f, 0f);
            CountryUiKit.Place(glow.rectTransform, new Vector2(0f, 1f), Vector2.zero, new Vector2(CardWidth, 92f));
        }

        var icon = _kit.Portrait(body, "Portrait", 76f, out var ring);
        CountryUiKit.Place((RectTransform)icon.transform.parent.parent, new Vector2(0f, 1f), new Vector2(18f, -12f), new Vector2(76f, 76f));
        if (portrait != null)
        {
            icon.sprite = portrait;
            icon.enabled = true;
            var weapon = CountryUiKit.WeaponBadge(icon.transform.parent.parent);
            weapon.rectTransform.sizeDelta = new Vector2(38f, 38f);
            weapon.sprite = weaponImage;
            weapon.enabled = weaponImage != null;
        }
        else
        {
            icon.sprite = weaponImage;
            icon.enabled = weaponImage != null;
        }
        ring.color = accent;

        var name = Text(body, "Name", 30f, Color.white, TextAlignmentOptions.MidlineLeft, true);
        name.enableAutoSizing = true; name.fontSizeMin = 20f; name.fontSizeMax = 30f;
        CountryUiKit.Place(name.rectTransform, new Vector2(0f, 1f), new Vector2(108f, -8f), new Vector2(mvp ? 146f : 214f, 50f));
        name.text = soldierName; name.overflowMode = TextOverflowModes.Ellipsis;
        var arm = Text(body, "Weapon", 20f, Light);
        CountryUiKit.Place(arm.rectTransform, new Vector2(0f, 1f), new Vector2(108f, -54f), new Vector2(214f, 34f));
        arm.text = weaponName; arm.overflowMode = TextOverflowModes.Ellipsis;
        if (mvp)
        {
            var tag = CountryUiKit.Slant(body, "Mvp", Gold, 12f);
            CountryUiKit.Place(tag.rectTransform, Vector2.one, Vector2.zero, new Vector2(80f, 28f));
            var text = Text(tag.transform, "Label", 20f, new Color(.22f, .13f, .03f), TextAlignmentOptions.Center, true);
            CountryUiKit.Fill(text.rectTransform, 8f);
            text.text = "MVP";
        }

        var feat = Text(body, "Feat", 21f, Color.white);
        feat.textWrappingMode = TextWrappingModes.NoWrap;
        feat.enableAutoSizing = true; feat.fontSizeMin = 15f; feat.fontSizeMax = 21f;
        CountryUiKit.Place(feat.rectTransform, new Vector2(0f, 1f), new Vector2(18f, -96f), new Vector2(300f, 30f));
        feat.text = Feat(stats);
        if (after is not { } state)
        {
            if (stats != null)
            {
                var meta = Text(body, "Meta", 18f, Light);
                CountryUiKit.Place(meta.rectTransform, new Vector2(0f, 1f), new Vector2(18f, -138f), new Vector2(300f, 28f));
                meta.text = $"性格 {stats.PersonalityDisplayName}　被ダメ {stats.DamageTaken}";
            }
            return;
        }

        Caption(body, "CP", -134f);
        var cpTrack = _kit.Box(body, "CpBar", CountryUiKit.Track, 4f);
        CountryUiKit.Place(cpTrack.rectTransform, new Vector2(0f, 1f), new Vector2(104f, -141f), new Vector2(124f, 12f));
        float before = state.MaxCP > 0 ? (float)state.CPBefore / state.MaxCP : 0f;
        float now = state.MaxCP > 0 ? (float)state.CP / state.MaxCP : 0f;
        var lost = _kit.Box(cpTrack.transform, "Lost", new Color(Danger.r, Danger.g, Danger.b, .55f), 4f);
        lost.rectTransform.anchorMin = new Vector2(now, 0f); lost.rectTransform.anchorMax = new Vector2(before, 1f);
        lost.rectTransform.offsetMin = lost.rectTransform.offsetMax = Vector2.zero;
        var cpFill = _kit.Box(cpTrack.transform, "Fill", Color.Lerp(AllyColor, Color.white, .35f), 4f);
        cpFill.rectTransform.anchorMin = Vector2.zero; cpFill.rectTransform.offsetMin = Vector2.zero;
        CountryUiKit.SetBar(cpFill, before);
        _drains.Add((cpFill, before, now, order));
        Value(body, -134f, state.CPBefore, state.CP);

        Caption(body, "武器耐久", -166f);
        float step = Mathf.Min(25f, 125f / Mathf.Max(1, state.MaxDurability));
        for (int i = 0; i < state.MaxDurability; i++)
        {
            bool left = i < state.Durability, spent = !left && i < state.DurabilityBefore;
            var pip = _kit.Box(body, "Pip", left ? Gold : spent ? Danger : CountryUiKit.Track, 4f);
            CountryUiKit.Place(pip.rectTransform, new Vector2(0f, 1f), new Vector2(104f + i * step, -158f), new Vector2(step - 6f, 14f));
        }
        Value(body, -166f, state.DurabilityBefore, state.Durability);

        var notes = new List<string>();
        if (state.LosesTraining) notes.Add("訓練の成果と習得技を失う");
        if (state.LostReservation) notes.Add("訓練予約を解除");
        if (broken) notes.Add(down ? "武器が破損" : $"{weaponName}が破損");
        if (!down && notes.Count == 0) return;
        var band = _kit.Box(body, "Warning", new Color(.42f, .07f, .08f, .92f), 8f).rectTransform;
        band.anchorMin = Vector2.zero; band.anchorMax = new Vector2(1f, 0f); band.pivot = new Vector2(.5f, 0f);
        band.offsetMin = new Vector2(8f, 4f); band.offsetMax = new Vector2(-4f, 56f);
        var head = Text(band, "Head", 21f, new Color(1f, .8f, .76f), TextAlignmentOptions.MidlineLeft, true);
        CountryUiKit.Place(head.rectTransform, new Vector2(0f, 1f), new Vector2(12f, -2f), new Vector2(300f, 28f));
        head.text = down ? $"戦闘不能　{state.RevivalDue}に復活" : notes[0];
        if (!down) notes.RemoveAt(0);
        if (notes.Count == 0) { CountryUiKit.Place(head.rectTransform, new Vector2(0f, .5f), new Vector2(12f, 0f), new Vector2(300f, 28f)); return; }
        var sub = Text(band, "Detail", 17f, new Color(1f, .8f, .76f, .85f));
        CountryUiKit.Place(sub.rectTransform, new Vector2(0f, 1f), new Vector2(12f, -28f), new Vector2(304f, 24f));
        sub.text = string.Join("・", notes);
        sub.enableAutoSizing = true; sub.fontSizeMin = 12f; sub.fontSizeMax = 17f;
    }

    private static string Feat(CombatBattleCharacterResult stats)
    {
        if (stats == null) return string.Empty;
        var parts = new List<string>();
        if (stats.Defeats > 0) parts.Add(Pair("撃破", stats.Defeats));
        if (stats.DamageDealt > 0) parts.Add(Pair("キャラ与ダメ", stats.DamageDealt));
        (string label, int value) = stats.MagicStoneDamage >= stats.HealingDone
            ? ("魔石へ", stats.MagicStoneDamage)
            : ("回復", stats.HealingDone);
        if (value > 0) parts.Add(Pair(label, value));
        else if (stats.DamagePrevented > 0) parts.Add(Pair("防御", stats.DamagePrevented));
        else
        {
            int supportCount = stats.SupportSummary.BuffActivationCount + stats.SupportSummary.DebuffActivationCount;
            if (supportCount > 0) parts.Add(Pair("支援", supportCount));
        }
        return parts.Count > 0 ? string.Join("  ", parts) : "<color=#FFFFFF80>目立った戦果なし</color>";

        static string Pair(string label, int value) => $"<color=#FFFFFF99><size=85%>{label}</size></color> <b>{value}</b>";
    }

    private void Caption(RectTransform body, string text, float y)
    {
        var label = Text(body, "Caption", 18f, Light);
        CountryUiKit.Place(label.rectTransform, new Vector2(0f, 1f), new Vector2(18f, y + 14f), new Vector2(80f, 28f));
        label.text = text;
    }

    private void Value(RectTransform body, float y, int from, int to)
    {
        var value = Text(body, "Value", 21f, Color.white, TextAlignmentOptions.MidlineRight, true);
        CountryUiKit.Place(value.rectTransform, new Vector2(1f, 1f), new Vector2(-14f, y + 14f), new Vector2(110f, 28f));
        value.text = from == to ? $"{to}" : $"<color=#FFFFFF80><size=80%>{from}→</size></color>{(to == 0 ? $"<color=#FF8C80>{to}</color>" : $"{to}")}";
    }

    private TextMeshProUGUI Text(Transform parent, string name, float size, Color color,
        TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft, bool bold = false)
    {
        var text = _kit.Label(parent, name, size, color, alignment, bold);
        text.fontSharedMaterial = _material;
        return text;
    }

    private static float Out(float t) { t = Mathf.Clamp01(t); return 1f - (1f - t) * (1f - t) * (1f - t); }
}
