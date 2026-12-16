using System;
using System.Linq;
using System.IO;
using System.Globalization;
using TMPro;
using UnityEditor;
using UnityEngine;
using static CountryGovernmentBuilder;
using Object = UnityEngine.Object;
using Theme = CountryGovernmentTheme;

public static class CountrySoldierBuilder
{
    private const string Folder = "Assets/Prefabs/Country/UI";
    private const string WeaponTiers = "ⅠⅡⅢⅣαβγδεζ";
    private const string DataPath = "Assets/Data/Country/CountryRosterExample.asset";

    [MenuItem("WarSim/Country/Set Up Soldier UI")]
    public static void Build()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode before editing prefabs.");
        EnsureAssets();
        RemoveDeveloperNotes();
        using (var scope = new PrefabUtility.EditPrefabContentsScope(Folder + "/CountryGovernment.prefab"))
        {
            var root = scope.prefabContentsRoot;
            foreach (var scroll in root.GetComponentsInChildren<UnityEngine.UI.ScrollRect>(true))
                scroll.scrollSensitivity = ScrollSensitivity;
            ApplyTraining(root.transform.Find("Window/Shell/Main/Training"), root.GetComponent<CountryGovernmentPanel>());
            root.transform.Find("Window/Shell/Footer/Confirm").GetComponentInChildren<TextMeshProUGUI>().fontSize = 36;
        }
        SavePrefab("CountryPersonnel", BuildPersonnel);
        using (var scope = new PrefabUtility.EditPrefabContentsScope(Folder + "/CountryHud.prefab"))
        {
            var hud = scope.prefabContentsRoot.transform;
            var root = Instance(hud, "Personnel", "CountryPersonnel");
            var personnel = root.GetComponent<CountryPersonnelPanel>();
            Set(personnel, ("_government", hud.Find("Government").GetComponent<CountryGovernmentPanel>()));
            PrefabUtility.RecordPrefabInstancePropertyModifications(personnel);
            Wire(hud.Find("BottomLeftButtons/Buttons/Button4").GetComponent<UnityEngine.UI.Button>(), personnel.OpenSoldiers);
        }
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Fonts/Noto_Sans_JP/static/NotoSansJP-Regular SDF.asset");
        string glyphs = "合計件点来月適用予約当見込着工解除技持替使用可能装備中ステータス最大基礎内訳兵士武器一覧装備変更所持未設定待機中復活予定訓練対象加選択外開始前完了定員人期間途中不可国戻付替年月日能力値初期成長補正習得済使用可能現在剣盾杖魔導書聖ロザリオ個別名前配置No.CP0123456789HPSTRINTFAIAGI●・／＋→〈〉（）準備確認基本学戦魔法教会学校税予算調整研磨見習練";
        var data = BuildData();
        foreach (var weapon in data.Weapons)
        {
            if (weapon.Name.StartsWith("試作", StringComparison.Ordinal)) weapon.Name = weapon.Name.Substring(2);
            if (weapon.Image == WeaponIcon(weapon.Kind)) weapon.Image = null;
        }
        EditorUtility.SetDirty(data);
        glyphs += string.Concat(data.Skills.Definitions.Where(skill => skill != null).Select(skill => data.SkillName(skill.SkillId)));
        if (!font.HasCharacters(glyphs))
        {
            if (!font.TryAddCharacters(glyphs, out string missing)) throw new InvalidOperationException("Missing soldier glyphs: " + missing);
            EditorUtility.SetDirty(font);
        }
        EditorUtility.SetDirty(AssetDatabase.LoadAssetAtPath<CountryGovernmentData>("Assets/Data/Country/CountryGovernmentExample.asset"));
        AssetDatabase.SaveAssets();
        CountryFormationBuilder.Build();
        Debug.Log("Soldier UI prefabs updated. The open scene was not saved or reloaded.");
    }

    private static void EnsureAssets()
    {
        BuildData();
        SavePrefab("CountryRosterConfirm", BuildConfirm);
        SavePrefab("CountryTraining", BuildTraining);
    }

    private static CountryRosterData BuildData()
    {
        var existing = AssetDatabase.LoadAssetAtPath<CountryRosterData>(DataPath);
        if (existing != null) return existing;
        var data = ScriptableObject.CreateInstance<CountryRosterData>();
        data.Skills = AssetDatabase.LoadAssetAtPath<CombatSkillCatalog>("Assets/Data/Combat/Skills/CombatSkillCatalog.asset");
        data.Schools = new[] {
            new CountrySchoolDefinition { Name = "戦士学校", FirstWeapon = WeaponKind.Sword, SecondWeapon = WeaponKind.Shield,
                FirstSkills = new[] { SkillId.Sword_QuickSlash, SkillId.Sword_StrongSlash, SkillId.None, SkillId.None, SkillId.None },
                SecondSkills = new[] { SkillId.Shield_ShoulderGuard, SkillId.Shield_IronWall, SkillId.Shield_Taunt, SkillId.None, SkillId.None } },
            new CountrySchoolDefinition { Name = "魔法学校", FirstWeapon = WeaponKind.Wand, SecondWeapon = WeaponKind.Grimoire,
                FirstSkills = new[] { SkillId.Wand_ArcaneBlast, SkillId.Wand_AreaBlast, SkillId.Wand_GodsHand, SkillId.None, SkillId.None },
                SecondSkills = new[] { SkillId.Grimoire_StrDebuff, SkillId.StatDebuff_AGI, SkillId.Grimoire_Bind, SkillId.Grimoire_Poison, SkillId.Grimoire_Stealth } },
            new CountrySchoolDefinition { Name = "教会", FirstWeapon = WeaponKind.Bible, SecondWeapon = WeaponKind.Rosary,
                FirstSkills = new[] { SkillId.Bible_StrBuff, SkillId.Bible_FaiBuff, SkillId.Bible_IntBuff, SkillId.Bible_Invulnerable, SkillId.Bible_Gotsume },
                SecondSkills = new[] { SkillId.Rosary_DistantHeal, SkillId.Rosary_CloseHeal, SkillId.Rosary_Regeneration, SkillId.Rosary_HealingArea, SkillId.Rosary_SacrificeThunder } }
        };
        ImportRoster(data, ReadRosterSource(), createSoldiers: true);
        AssetDatabase.CreateAsset(data, DataPath);
        return data;
    }

    [MenuItem("WarSim/Country/Import Roster CSV")]
    public static void ImportRosterCsv()
    {
        var data = AssetDatabase.LoadAssetAtPath<CountryRosterData>(DataPath);
        if (data == null) { BuildData(); return; }
        ImportRoster(data, ReadRosterSource());
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssetIfDirty(data);
    }

    private static string[][] ReadRosterSource() => File.ReadLines("Assets/Data/Country/Source/基礎ステータス.csv")
        .Where(line => !string.IsNullOrWhiteSpace(line))
        .Select(line => line.Split(',').Select(cell => cell.Trim()).ToArray()).ToArray();

    private static void ImportRoster(CountryRosterData data, string[][] table, bool createSoldiers = false)
    {
        if (table.Length < 2 || table.Skip(1).Any(row => row.Length != table[0].Length))
            throw new FormatException("The roster CSV rows must match the header width.");

        string[] statNames = { "HP", "STR", "INT", "FAI", "AGI" };
        int NameColumn(string name, string prefix)
        {
            int column = Array.IndexOf(table[0], name);
            if (column < 0 || !table[0].Skip(column + 1).Take(statNames.Length).SequenceEqual(statNames.Select(stat => prefix + stat)))
                throw new FormatException($"Invalid roster CSV section: {name}");
            return column;
        }

        var rows = table.Skip(1).ToArray();
        int soldierColumn = NameColumn("キャラ名", "基礎");
        int schoolColumn = NameColumn("施設名", "増加");
        int weaponColumn = NameColumn("武器名", "増加");
        var soldierRows = rows.Where(row => row[soldierColumn] is not ("" or "下限-上限" or "平均" or "分散")).ToArray();
        var soldiers = soldierRows.ToDictionary(row => row[soldierColumn], row => ReadStats(row, soldierColumn + 1, false, false));
        var schools = rows.Where(row => row[schoolColumn].Length > 0).ToDictionary(row => row[schoolColumn], row => ReadStats(row, schoolColumn + 1, true, false));
        var weapons = rows.Where(row => row[weaponColumn].Length > 0).ToDictionary(row => row[weaponColumn], row => ReadStats(row, weaponColumn + 1, false, true));
        var roster = createSoldiers
            ? soldierRows.Select((row, i) => new CountrySoldierDefinition { Id = $"soldier-{i + 1:00}", Name = row[soldierColumn] }).ToArray()
            : data.Soldiers;
        if (soldiers.Count != 26 || roster.Length != soldiers.Count || roster.Select(soldier => soldier.Name).Distinct().Count() != soldiers.Count ||
            data.Schools.Length * 5 != schools.Count || data.Schools.Select(school => school.Name).Distinct().Count() != data.Schools.Length ||
            weapons.Count != WeaponTiers.Length * 6)
            throw new FormatException("The CSV does not match the roster, schools and weapon catalogue.");

        var stats = roster.Select(soldier => soldiers[soldier.Name]).ToArray();
        var bonuses = data.Schools.Select(school => Enumerable.Range(1, 5).Select(level => schools[$"{school.Name}lv{level}"]).ToArray()).ToArray();
        var templates = (from tier in Enumerable.Range(1, WeaponTiers.Length)
                         from kind in Enumerable.Range(1, 6).Select(value => (WeaponKind)value)
                         let title = CountryRoster.WeaponName(kind)
                         let name = title + WeaponTiers[tier - 1]
                         let previous = data.Weapons.FirstOrDefault(weapon => weapon.Tier == tier && weapon.Kind == kind)
                         select new CountryWeaponDefinition {
                             Id = $"weapon-{tier}-{(int)kind}", Name = name, Kind = kind, Tier = tier,
                             Bonus = weapons[name], Image = previous?.Image, MaxDurability = previous?.MaxDurability ?? 5
                         }).ToArray();
        var government = AssetDatabase.LoadAssetAtPath<CountryGovernmentData>("Assets/Data/Country/CountryGovernmentExample.asset");
        if (government == null) throw new InvalidOperationException("Country government data is missing.");

        Undo.RecordObject(data, "Import Country Roster CSV");
        for (int i = 0; i < stats.Length; i++)
        {
            roster[i].InitialStats = stats[i];
            roster[i].InitialWeaponId = "";
        }
        data.Soldiers = roster;
        for (int i = 0; i < bonuses.Length; i++) data.Schools[i].LevelBonusPercent = bonuses[i];
        data.Weapons = templates;
        data.Government = government;
        data.Provisional = false;
    }

    private static CountrySoldierStats ReadStats(string[] row, int start, bool percent, bool weapon)
    {
        int Value(int offset)
        {
            string cell = row[start + offset];
            if ((percent || weapon) && cell.Length == 0) return 0;
            if (percent)
            {
                if (!cell.EndsWith("%", StringComparison.Ordinal)) throw new FormatException($"Invalid percentage: {cell}");
                cell = cell[..^1];
            }
            int value = int.Parse(cell, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
            if (value < 0 && !weapon) throw new FormatException($"Negative stat: {cell}");
            return value;
        }
        return new CountrySoldierStats { HP = Value(0), STR = Value(1), INT = Value(2), FAI = Value(3), AGI = Value(4) };
    }

    private static Sprite WeaponIcon(WeaponKind kind)
    {
        string name = kind switch { WeaponKind.Sword => "sword", WeaponKind.Shield => "shield", WeaponKind.Wand => "staff", WeaponKind.Grimoire => "grimoire", WeaponKind.Bible => "holybook", _ => "rosary" };
        return AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Images/Icons/{name}.png");
    }

    private static void BuildTraining(GameObject root)
    {
        Stretch((RectTransform)root.transform);
        var training = Add<CountryTrainingView>(root);
        var schoolBar = TopFill(root.transform, "Schools", 0, 112, 0, 0); var buttons = new UnityEngine.UI.Button[3];
        var data = BuildData();
        for (int i = 0; i < buttons.Length; i++)
        {
            buttons[i] = Button(Top(schoolBar, $"School{i + 1}", i * 264, 0, 248, 112), data.Schools[i].Name, Theme.Panel); Tab(buttons[i]);
        }
        var schoolName = Label(Fill(schoolBar, "SchoolName", new Vector2(824, 0), new Vector2(-16, 0)), "", 30, Theme.Accent);
        Fill(root.transform, "Selection").offsetMax = new Vector2(0, -112);
        Set(training, ("_schoolName", schoolName));
        SetArray(training, "_schools", buttons);
        CountryGovernmentControlsBuilder.Training(root);
    }

    public static void ApplyTraining(Transform page, CountryGovernmentPanel panel)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/CountryTraining.prefab") == null) EnsureAssets();
        var legacy = page.Find("Content");
        if (legacy != null && legacy.GetComponent<CountryTrainingView>() == null) Object.DestroyImmediate(legacy.gameObject);
        var guide = page.Find("Guide"); if (guide != null) Object.DestroyImmediate(guide.gameObject);
        var training = Instance(page, "Content", "CountryTraining").GetComponent<CountryTrainingView>();
        CountryFormationBuilder.SetPageInsets((RectTransform)training.transform);
        var confirm = Instance(panel.transform.Find("Window"), "TrainingConfirm", "CountryRosterConfirm").GetComponent<CountryRosterConfirm>();
        Set(confirm, ("_blocked", panel.transform.Find("Window/Shell").GetComponent<CanvasGroup>()));
        Set(training, ("_confirmation", confirm)); Set(panel, ("_training", training));
        PrefabUtility.RecordPrefabInstancePropertyModifications(training); PrefabUtility.RecordPrefabInstancePropertyModifications(confirm);
    }

    private static void BuildPersonnel(GameObject root)
    {
        Stretch((RectTransform)root.transform); var panel = Add<CountryPersonnelPanel>(root);
        var window = Fill(root.transform, "Window"); var canvas = Add<Canvas>(window.gameObject); canvas.overrideSorting = true; canvas.sortingOrder = 50;
        Add<UnityEngine.UI.GraphicRaycaster>(window.gameObject); Image(window, Theme.Background).raycastTarget = true;
        var shell = Fill(window, "Shell"); var group = Add<CanvasGroup>(shell.gameObject);
        var background = TopFill(window, "HeaderBackground", 0, 112);
        Image(background, Theme.Panel).raycastTarget = false; background.SetAsFirstSibling();
        var header = TopFill(shell, "Header", 0, 112); Image(header, Theme.Panel).enabled = false;
        var provisional = Label(Fill(header, "DataState", new Vector2(624, 0), new Vector2(-32, 0)), "", 28, Theme.Muted); provisional.gameObject.SetActive(false);
        var oldContext = shell.Find("Context"); if (oldContext != null) oldContext.SetParent(header, false);
        var context = Label(Top(header, "Context", 40, 0, 400, 112), "兵士一覧", 32, Theme.Accent);
        var main = Fill(shell, "Main", new Vector2(40, 24), new Vector2(-40, -180)); Board(main);
        var footer = BottomFill(shell, "Footer", 128); Image(footer, Theme.Panel).enabled = false;
        var oldBack = header.Find("Back"); if (oldBack != null) oldBack.SetParent(footer, false);
        var backRect = Child(footer, "Back");
        Theme.PlacePageItem(backRect, 0, Theme.PageBarInset, Theme.PageBarBackWidth);
        var back = PageButton(backRect, Theme.CountryReturnText);
        var help = footer.Find("Help"); if (help != null) help.gameObject.SetActive(false);
        var confirmation = Instance(window, "Confirm", "CountryRosterConfirm").GetComponent<CountryRosterConfirm>(); Set(confirmation, ("_blocked", group));
        Set(panel, ("_window", window.gameObject), ("_confirmation", confirmation),
            ("_shell", group), ("_headerBackground", background), ("_back", back), ("_context", context), ("_dataState", provisional), ("_backLabel", back.GetComponentInChildren<TextMeshProUGUI>(true)));
        CountryDefenseBuilder.ApplyPersonnel(root);
        window.gameObject.SetActive(false);
    }

    private static void BuildConfirm(GameObject root)
    {
        Stretch((RectTransform)root.transform); var controller = Add<CountryRosterConfirm>(root);
        var window = Fill(root.transform, "Window"); var canvas = Add<Canvas>(window.gameObject); canvas.overrideSorting = true; canvas.sortingOrder = 80;
        Add<UnityEngine.UI.GraphicRaycaster>(window.gameObject);
        Image(Fill(window, "Dim"), new Color(.02f, .04f, .08f, .85f)).raycastTarget = true;
        var card = Child(window, "Card"); card.anchorMin = card.anchorMax = card.pivot = Vector2.one * .5f; card.sizeDelta = new Vector2(1240, 660);
        Plate(Fill(card, "Surface"), Theme.Panel, 8); Plate(Fill(card, "Frame"), Theme.Border, 8, 2);
        var title = Label(TopFill(card, "Title", 24, 88, 48, 48), "訓練を開始", 44);
        var bodyRect = card.Find("BodyScroll/Viewport/Content/Body") as RectTransform ?? Fill(card, "Body", new Vector2(48, 160), new Vector2(-48, -136));
        var body = Label(bodyRect, "", 34); body.textWrappingMode = TextWrappingModes.Normal; body.alignment = TextAlignmentOptions.TopLeft;
        var footer = BottomFill(card, "Footer", 128);
        var cancel = Button(Top(footer, "Cancel", 48, 0, 248, 112), "戻る", Theme.Face);
        var confirm = Button(Right(footer, "Confirm", 48, 0, 336, 112), "訓練を開始", Theme.Selected, true);
        Set(controller, ("_window", window.gameObject), ("_title", title), ("_body", body), ("_confirm", confirm), ("_cancel", cancel), ("_confirmLabel", confirm.GetComponentInChildren<TextMeshProUGUI>()));
        CountryUsabilityBuilder.ApplyConfirmation(root);
        window.gameObject.SetActive(false);
    }

    private static void RemoveDeveloperNotes()
    {
        foreach (string name in new[] { "CountryGovernment" })
        {
            using var scope = new PrefabUtility.EditPrefabContentsScope(Folder + "/" + name + ".prefab");
            foreach (var label in scope.prefabContentsRoot.GetComponentsInChildren<TextMeshProUGUI>(true))
                if (label.text.Contains("〈表示例〉")) label.text = label.text.Replace("〈表示例〉", "");
        }
    }
    private static RectTransform Instance(Transform parent, string name, string prefab)
    {
        var rect = parent.Find(name) as RectTransform;
        if (rect == null) { rect = (RectTransform)((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/" + prefab + ".prefab"), parent)).transform; rect.name = name; }
        Stretch(rect); return rect;
    }
    private static void Board(Transform parent)
    {
        var board = Instance(parent, "Workboard", "CountryWorkboard"); board.SetAsFirstSibling();
        board.offsetMin = new Vector2(-12, -8); board.offsetMax = new Vector2(12, 8);
    }
}
