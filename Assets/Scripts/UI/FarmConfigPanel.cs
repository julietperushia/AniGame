using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Test Mode > FARM SETTINGS: every farm number (production, storage, material rarity chances, upgrade cost, fragments per win)
/// plus test helpers (+fragments, +hours of production, back to level 1). SAVE writes Assets/Resources/Config/farm.json.
/// </summary>
public class FarmConfigPanel : MonoBehaviour
{
    static FarmConfigPanel instance;
    RectTransform grid;
    Text status, preview;
    FarmConfig cfg;

    public static void Open(Transform canvas)
    {
        if (instance == null) instance = Build(canvas);
        instance.gameObject.SetActive(true);
        instance.transform.SetAsLastSibling();
        FarmConfig.Reload();
        instance.cfg = FarmConfig.Current;
        instance.Fill();
        instance.status.text = $"Your farm: level {PlayerProfile.FarmLevel}, {PlayerProfile.Data.fragments:N0} fragments.";
    }

    static FarmConfigPanel Build(Transform canvas)
    {
        var dim = UIFactory.CreateImage(canvas, "FarmConfig", new Color(0, 0, 0, 0.85f), null, false, true);
        UIFactory.Stretch(dim.rectTransform);
        var p = dim.gameObject.AddComponent<FarmConfigPanel>();
        var panel = UIFactory.CreatePanel(dim.transform, "Panel", new Color(0.06f, 0.1f, 0.07f, 1f), true);
        UIFactory.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1700, 1000));
        UIFactory.AddOutline(panel, new Color(0.45f, 0.9f, 0.5f, 0.6f), 3f);
        var pt = panel.transform;
        var title = UIFactory.CreateText(pt, "Title", "FARM SETTINGS  <size=20><color=#9AA4B5>(Test Mode)</color></size>", 38, new Color(0.55f, 1f, 0.6f), TextAnchor.MiddleLeft, FontStyle.Bold);
        UIFactory.TopLeft(title.rectTransform, 30, 14, 1000, 56);
        p.grid = UIFactory.CreateRect("Grid", pt);
        UIFactory.TopLeft(p.grid, 30, 80, 1100, 760);
        p.preview = UIFactory.CreateText(pt, "Preview", "", 18, UIFactory.TextMain, TextAnchor.UpperLeft);
        p.preview.horizontalOverflow = HorizontalWrapMode.Wrap;
        UIFactory.TopLeft(p.preview.rectTransform, 1150, 80, 520, 760);

        Button Btn(string label, Color c, float x, float y, float w, Action click)
        {
            var b = UIFactory.CreateButton(pt, label, label, c, 19);
            UIFactory.TopLeft((RectTransform)b.transform, x, y, w, 56);
            b.onClick.AddListener(() => click());
            return b;
        }
        Btn("SAVE", new Color(0.25f, 0.6f, 0.4f), 30, 860, 180, () => p.SaveNow());
        Btn("RESET TO DEFAULTS", new Color(0.35f, 0.3f, 0.45f), 220, 860, 250, () => { p.cfg = new FarmConfig(); p.CopyIntoCurrent(); p.Fill(); p.status.text = "Defaults (not saved yet)."; });
        Btn("+1,000 FRAGMENTS", new Color(0.55f, 0.45f, 0.15f), 480, 860, 250, () => { PlayerProfile.Data.fragments += 1000; PlayerProfile.Save(); p.status.text = $"{PlayerProfile.Data.fragments:N0} fragments."; });
        Btn("+4 HOURS OF PRODUCTION", new Color(0.2f, 0.5f, 0.6f), 740, 860, 300, () => { PlayerProfile.AddFarmHours(4f); p.status.text = $"Storage: {PlayerProfile.FarmFill * 100f:0}% full."; });
        Btn("FARM BACK TO LEVEL 1", new Color(0.6f, 0.2f, 0.25f), 1050, 860, 290, () => { PlayerProfile.Data.farmLevel = 1; PlayerProfile.Save(); p.Fill(); p.status.text = "Farm set to level 1."; });
        Btn("CLOSE", UIFactory.PanelLight, 1350, 860, 320, () => { p.SaveNow(); dim.gameObject.SetActive(false); });
        p.status = UIFactory.CreateText(pt, "Status", "", 19, new Color(0.55f, 1f, 0.6f), TextAnchor.MiddleLeft, FontStyle.Bold);
        UIFactory.TopLeft(p.status.rectTransform, 34, 928, 1600, 50);
        return p;
    }

    void CopyIntoCurrent()
    {
        var cur = FarmConfig.Current;
        foreach (var f in typeof(FarmConfig).GetFields(BindingFlags.Public | BindingFlags.Instance)) f.SetValue(cur, f.GetValue(cfg));
        cfg = cur;
    }

    void SaveNow()
    {
        cfg.Fix();
        string where = FarmConfig.SaveCurrent();
        status.text = where.StartsWith("Error") ? where : "Saved to " + where;
    }

    static string Nice(string field)
    {
        var sb = new System.Text.StringBuilder();
        foreach (char ch in field) { if (char.IsUpper(ch) && sb.Length > 0) sb.Append(' '); sb.Append(sb.Length == 0 ? char.ToUpper(ch) : char.ToLower(ch)); }
        return sb.ToString();
    }

    void Fill()
    {
        UIFactory.Clear(grid);
        int i = 0;
        foreach (var f in typeof(FarmConfig).GetFields(BindingFlags.Public | BindingFlags.Instance))
        {
            var field = f;
            if (f.FieldType == typeof(float[]))
            {
                var arr = (float[])f.GetValue(cfg);
                string[] names = { "Uncommon", "Rare", "Super Rare", "Ultra Rare", "Epic", "Legendary" };
                for (int k = 0; k < arr.Length && k < names.Length; k++)
                {
                    int idx = k;
                    AddField(i++, $"Max chance % {names[k]}", arr[k].ToString("0.###", System.Globalization.CultureInfo.InvariantCulture), true,
                             s => { if (float.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v)) arr[idx] = Mathf.Max(0f, v); });
                }
                continue;
            }
            bool isFloat = f.FieldType == typeof(float);
            if (!isFloat && f.FieldType != typeof(int)) continue;
            var tip = f.GetCustomAttribute<TooltipAttribute>();
            AddField(i++, Nice(f.Name), isFloat ? ((float)f.GetValue(cfg)).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) : f.GetValue(cfg).ToString(), isFloat, s =>
            {
                if (isFloat) { if (float.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v)) field.SetValue(cfg, v); }
                else if (int.TryParse(s, out int n)) field.SetValue(cfg, n);
            }, tip != null ? tip.tooltip : null);
        }
        RefreshPreview();
    }

    void AddField(int i, string label, string value, bool isFloat, Action<string> set, string tip = null)
    {
        int col = i / 13, row = i % 13;
        float x = col * 550, y = row * 58;
        var l = UIFactory.CreateText(grid, "L" + i, label, 18, UIFactory.TextMain, TextAnchor.MiddleLeft);
        UIFactory.TopLeft(l.rectTransform, x, y, 330, 52);
        UIFactory.BestFit(l, 11);
        if (!string.IsNullOrEmpty(tip)) { l.raycastTarget = true; TooltipTrigger.Add(l, tip); }
        var input = UIFactory.CreateInputField(grid, "F" + i, "0", 20);
        UIFactory.TopLeft((RectTransform)input.transform, x + 340, y, 170, 52);
        input.contentType = isFloat ? InputField.ContentType.DecimalNumber : InputField.ContentType.IntegerNumber;
        input.text = value;
        input.onEndEdit.AddListener(s => { set(s); cfg.Fix(); RefreshPreview(); status.text = "Changed (not saved yet)."; });
    }

    void RefreshPreview()
    {
        var sb = new System.Text.StringBuilder("<b>PREVIEW PER LEVEL</b>  <color=#9AA4B5>(per hour: fragments / gold / materials / orbs / diamonds, storage, upgrade cost)</color>\n");
        foreach (int lv in new[] { 1, 2, 3, 5, 8, 10, 13, 17, 21, 25, 30 })
        {
            if (lv > cfg.maxLevel) break;
            var c = cfg.RarityChances(lv);
            int best = 0; for (int t = 6; t >= 1; t--) if (c[t] > 0f) { best = t; break; }
            sb.Append($"\n<b>L{lv}</b>  {cfg.FragmentsPerHour(lv)} / {cfg.GoldPerHour(lv):N0} / {cfg.MaterialsPerHour(lv)} / {cfg.OrbsPerHour(lv)} / {cfg.DiamondsPerHour(lv)}   {cfg.StorageHours(lv):0.#}h   <color=#FFD54F>{(lv >= cfg.maxLevel ? "max" : cfg.UpgradeCost(lv).ToString("N0"))}</color>\n" +
                      $"   <color=#9AA4B5>best material: {CardStats.RarityName((CardRarity)best)} {c[best]:0.##}%</color>");
        }
        int locWin = cfg.FragmentsForWin(100);
        sb.Append($"\n\nFloor win fragments: LOC 1 = {cfg.FragmentsForWin(1)}, LOC 50 = {cfg.FragmentsForWin(50)}, LOC 100 = {locWin}");
        preview.text = sb.ToString();
    }
}
