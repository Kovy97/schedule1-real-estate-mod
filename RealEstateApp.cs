using System;
using System.Collections.Generic;
using System.Linq;
using S1API.Money;
using S1API.UI;
using MelonLoader;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using KowyxUI;

namespace RealEstateMod;

public class RealEstateApp : WindowApp
{
    protected override string AppName => "RealEstateMod";
    protected override string AppTitle => "Real Estate";
    protected override string IconLabel => "T.R.M";
    protected override string IconFileName => "TRM_Icon.png";
    protected override string WindowId => "TRM_RealEstate";

    // ═══════════════ STATE ═══════════════
    private GameObject _container = null!;
    private float _cachedBalance;

    private enum Screen { Dashboard, RegionList, PropertyList, PropertyDetail, Engineer, TenantOverview }
    private Screen _currentScreen = Screen.Dashboard;
    private PropertyRegion? _selectedRegion;
    private PropertyData? _selectedProperty;

    private enum PropertySortMode { Default, Price, Income, ROI, Condition }
    private PropertySortMode _propertySortMode = PropertySortMode.Default;

    private enum TenantSortMode { Building, Name, Rent, Happy }
    private TenantSortMode _tenantSortMode = TenantSortMode.Building;

    private static readonly PropertyRegion[] AllRegions = (PropertyRegion[])Enum.GetValues(typeof(PropertyRegion));

    // Shortcut accessors
    private TenantManager? TenantMgr => RealEstateModMain.Instance?.InvestmentManager?.TenantManager;
    private JanitorData? Janitor => TenantMgr?.Janitor;

    // ═══════════════ LIFECYCLE ═══════════════

    protected override void OnCreated()
    {
        base.OnCreated();
        Sound.Initialize();
        Toast.Initialize();
        var mgr = RealEstateModMain.Instance?.InvestmentManager;
        if (mgr != null)
        {
            mgr.OnStateChanged -= OnManagerStateChanged;
            mgr.OnStateChanged += OnManagerStateChanged;
        }
    }

    protected override void OnDestroyed()
    {
        var mgr = RealEstateModMain.Instance?.InvestmentManager;
        if (mgr != null)
            mgr.OnStateChanged -= OnManagerStateChanged;
        base.OnDestroyed();
    }

    private void OnManagerStateChanged()
    {
        if (!IsWindowOpen) return;
        RefreshUI();
    }

    protected override void OnBuildWindow(GameObject content)
    {
        _container = content;
        _currentScreen = Screen.Dashboard;
        RefreshUI();
    }

    private void RefreshUI()
    {
        if (_container == null) return;
        ClearChildren(_container);

        var mgr = RealEstateModMain.Instance?.InvestmentManager;
        if (mgr == null) return;
        _cachedBalance = Money.GetOnlineBalance();

        switch (_currentScreen)
        {
            case Screen.Dashboard: ShowDashboard(mgr); break;
            case Screen.RegionList: ShowRegionList(mgr); break;
            case Screen.PropertyList: ShowPropertyList(mgr); break;
            case Screen.PropertyDetail:
                if (_selectedProperty != null) ShowPropertyDetail(mgr);
                else { _currentScreen = Screen.Dashboard; ShowDashboard(mgr); }
                break;
            case Screen.Engineer: ShowEngineerScreen(mgr); break;
            case Screen.TenantOverview: ShowTenantOverview(mgr); break;
        }
    }

    private void Navigate(Screen screen, PropertyRegion? region = null, PropertyData? prop = null)
    {
        _currentScreen = screen;
        if (region.HasValue) _selectedRegion = region;
        if (prop != null) _selectedProperty = prop;
        Sound.Click();
        RefreshUI();
    }

    // ═══════════════ HELPERS ═══════════════

    private static void ClearChildren(GameObject go)
    {
        for (int i = go.transform.childCount - 1; i >= 0; i--)
            UnityEngine.Object.Destroy(go.transform.GetChild(i).gameObject);
    }

    private static string Fmt(float v) => v >= 1_000_000 ? $"${v / 1_000_000:N1}M" : v >= 1_000 ? $"${v / 1_000:N1}K" : $"${v:N0}";
    private static string RegionName(PropertyRegion r) => r.ToString();
    private static Color CondColor(float c) => c > 60 ? Theme.Success : c > 30 ? Theme.Gold : Theme.Danger;
    private static Color HappyColor(float h) => h > 60 ? Theme.Success : h > 30 ? Theme.Gold : Theme.Danger;

    private static string TypeColor(PropertyType t) => t switch
    {
        PropertyType.Residential => "6CB4EE", PropertyType.Retail => "E6A040",
        PropertyType.Gastro => "E06080", PropertyType.Commercial => "A0C850",
        PropertyType.Industrial => "9090A0", PropertyType.Premium => "F0C838", _ => "AAAAAA"
    };

    private static Color TypeColorObj(PropertyType t) => t switch
    {
        PropertyType.Residential => Theme.Primary, PropertyType.Retail => Theme.Gold,
        PropertyType.Gastro => new Color(0.88f, 0.38f, 0.50f), PropertyType.Commercial => new Color(0.63f, 0.78f, 0.31f),
        PropertyType.Industrial => Theme.TextSecondary, PropertyType.Premium => Theme.Gold, _ => Theme.TextSecondary
    };

    private Color GetRegionAccent(PropertyRegion r) => r switch
    {
        PropertyRegion.Docks => new Color(0.35f, 0.55f, 0.75f),
        PropertyRegion.Downtown => new Color(0.85f, 0.55f, 0.25f),
        PropertyRegion.Suburbia => new Color(0.45f, 0.75f, 0.45f),
        PropertyRegion.Northtown => new Color(0.65f, 0.45f, 0.65f),
        PropertyRegion.Uptown => new Color(0.90f, 0.75f, 0.30f),
        PropertyRegion.Westville => new Color(0.70f, 0.45f, 0.40f),
        _ => Theme.TextSecondary
    };

    /// <summary>Helper: create a styled button with flexibleWidth=1.</summary>
    private static GameObject FlexBtn(Transform parent, string label, BtnStyle style, Action onClick)
    {
        var btn = UI.Button(parent, label, style, onClick);
        var le = btn.GetComponent<LayoutElement>();
        if (le != null) le.flexibleWidth = 1;
        return btn;
    }

    /// <summary>Navigation card: accent bar + title + subtitle, clickable.</summary>
    private static GameObject NavCard(Transform parent, string title, string sub, Color accent, Action onClick)
    {
        var card = new GameObject("NavCard");
        card.transform.SetParent(parent, false);
        card.AddComponent<RectTransform>();
        Effects.ApplyRounded(card, Theme.Bg2, Theme.RadiusSM);
        Effects.AddShadow(card, Theme.ShadowLight, 1f, -1f);
        Effects.AddBorder(card, Theme.Alpha(Theme.BorderLight, 0.15f), Theme.RadiusSM);
        card.AddComponent<LayoutElement>().flexibleWidth = 1;

        UI.AccentBar(card.transform, accent, 0.02f);

        var t1 = UIFactory.Text("T", title, card.transform, 14, TextAnchor.MiddleLeft, FontStyle.Bold);
        t1.color = Color.white;
        var r1 = t1.GetComponent<RectTransform>();
        r1.anchorMin = new Vector2(0.07f, 0.48f); r1.anchorMax = new Vector2(0.94f, 0.95f);
        r1.offsetMin = r1.offsetMax = Vector2.zero;

        var t2 = UIFactory.Text("S", sub, card.transform, 11, TextAnchor.MiddleLeft, FontStyle.Normal);
        t2.color = Theme.TextSecondary;
        var r2 = t2.GetComponent<RectTransform>();
        r2.anchorMin = new Vector2(0.07f, 0.05f); r2.anchorMax = new Vector2(0.94f, 0.48f);
        r2.offsetMin = r2.offsetMax = Vector2.zero;

        var btn = card.AddComponent<Button>();
        ((UnityEvent)btn.onClick).AddListener((UnityAction)(() => { Sound.Click(); onClick?.Invoke(); }));
        return card;
    }

    // ═══════════════ DASHBOARD ═══════════════

    private void ShowDashboard(InvestmentManager mgr)
    {
        var root = Layout.FluidContainer(_container.transform, 10f, 6f);
        Layout.Header(root.transform, "THE REAL ESTATE MOD", null, 46f);

        float totalVal = mgr.GetTotalPortfolioValue();
        float totalInc = mgr.GetTotalDailyIncome();
        float rentInc = 0;
        try { rentInc = TenantMgr?.GetTotalRentIncome() ?? 0; } catch (Exception ex) { Melon<RealEstateModMain>.Logger.Warning($"[TRM-UI] {ex.Message}"); }
        float combinedInc = totalInc + rentInc;
        int hiredJanitors = TenantMgr?.HiredJanitorCount ?? 0;
        int tenantCount = 0, warnCount = 0;
        try { tenantCount = TenantMgr?.GetTotalTenantCount() ?? 0; warnCount = TenantMgr?.GetWarningCount() ?? 0; } catch (Exception ex2) { Melon<RealEstateModMain>.Logger.Warning($"[TRM-UI] {ex2.Message}"); }

        // ═══ SIDEBAR LAYOUT: portfolio left, actions right ═══
        var (sidebar, main) = Layout.SidebarLayout(root.transform, 0.38f, 8f);

        // ── LEFT: Portfolio + Metrics ──
        var pCard = Layout.Card(sidebar.transform, Styles.CardDark, 0, "PORTFOLIO");
        UI.Text(pCard.transform, $"${totalVal:N0}", new TextStyle(Styles.Value) { FontSize = Theme.FontXXL, Color = totalVal > 0 ? Theme.Success : Theme.TextMuted });
        UI.Text(pCard.transform, $"+${combinedInc:N0}/day", Styles.Caption);

        // Sparkline
        try
        {
            var allVals = new List<float>();
            foreach (var p in mgr.OwnedProperties)
                if (mgr.ValueHistories.TryGetValue(p.Id, out var vh) && vh.HasData)
                {
                    var d = vh.GetAll();
                    while (allVals.Count < d.Count) allVals.Add(0);
                    for (int i = 0; i < d.Count; i++) allVals[i] += d[i];
                }
            if (allVals.Count >= 2)
            {
                var spark = Sparkline.Create(pCard.transform, allVals, 160, 38);
                var sle = spark.gameObject.AddComponent<LayoutElement>();
                sle.preferredHeight = 38; sle.flexibleWidth = 1;
            }
        }
        catch (Exception ex) { Melon<RealEstateModMain>.Logger.Warning($"[TRM-UI] Sparkline: {ex.Message}"); }

        var mCard = Layout.Card(sidebar.transform, Styles.CardDefault, 0, "KEY METRICS");
        foreach (var (lbl, val, col) in new[] {
            ("Properties", $"{mgr.TotalOwned}", Theme.Primary),
            ("Income/day", $"${combinedInc:N0}", combinedInc > 0 ? Theme.Success : Theme.TextMuted),
            ("Rent/day", $"${rentInc:N0}", rentInc > 0 ? Theme.Success : Theme.TextMuted),
            ("Collected", Fmt(mgr.TotalIncomeCollected), Theme.Success),
            ("Bank", $"${_cachedBalance:N0}", Theme.Gold)
        })
        {
            var row = Layout.Row(mCard.transform, 22);
            UI.Text(row.transform, lbl, Styles.Label);
            UI.Text(row.transform, val, new TextStyle(Styles.ValueSm) { Color = col, Align = TextAnchor.MiddleRight });
        }

        // ── RIGHT: 2x2 Navigation Grid + Top Earners ──
        UI.Text(main.transform, "QUICK ACTIONS", Styles.Label);

        var navRow1 = Layout.Row(main.transform, 56, 6f);
        NavCard(navRow1.transform, "BROWSE", "Explore all regions", Theme.Success, () => Navigate(Screen.RegionList));
        NavCard(navRow1.transform, mgr.TotalOwned > 0 ? $"PROPERTIES ({mgr.TotalOwned})" : "PROPERTIES", "View your portfolio",
            Theme.Primary, () => { _selectedRegion = null; Navigate(Screen.PropertyList); });

        var navRow2 = Layout.Row(main.transform, 56, 6f);
        string janLabel = hiredJanitors > 0 ? $"STAFF ({hiredJanitors})" : "HIRE STAFF";
        NavCard(navRow2.transform, janLabel, "Manage employees", Theme.Gold, () => Navigate(Screen.Engineer));
        string tenLabel = tenantCount > 0 ? $"TENANTS ({tenantCount})" : "TENANTS";
        NavCard(navRow2.transform, tenLabel, warnCount > 0 ? $"{warnCount} warnings!" : "View all tenants",
            warnCount > 0 ? Theme.Danger : Theme.Info, () => Navigate(Screen.TenantOverview));

        // Top earners
        if (mgr.TotalOwned > 0)
        {
            Layout.Spacer(main.transform, 4);
            var topCard = Layout.Card(main.transform, Styles.CardSubtle, 0, "TOP EARNERS");
            var topProps = mgr.OwnedProperties.OrderByDescending(p => p.EffectiveDailyIncome).Take(3).ToList();
            foreach (var p in topProps)
            {
                var row = Layout.Row(topCard.transform, 24);
                UI.Text(row.transform, p.Name, new TextStyle(Styles.Body) { Color = TypeColorObj(p.Type) });
                UI.Text(row.transform, $"${p.EffectiveDailyIncome:N0}/d", new TextStyle(Styles.Money) { Align = TextAnchor.MiddleRight });
            }
        }

        PageTransition.FadeInChildren(root, 0.04f);
    }

    // ═══════════════ REGION LIST ═══════════════

    private void ShowRegionList(InvestmentManager mgr)
    {
        var root = Layout.FluidContainer(_container.transform, 10f, 6f);
        Layout.NavBar(root.transform, "SELECT REGION", () => Navigate(Screen.Dashboard));

        var scroll = Layout.ScrollContainer(root.transform, 6f);

        // ═══ 2x3 GRID of region cards ═══
        for (int i = 0; i < AllRegions.Length; i += 2)
        {
            var row = Layout.Row(scroll.transform, 105, 6f);
            BuildRegionCard(row.transform, AllRegions[i], mgr);
            if (i + 1 < AllRegions.Length)
                BuildRegionCard(row.transform, AllRegions[i + 1], mgr);
        }

        PageTransition.FadeInChildren(scroll, 0.04f);
    }

    private void BuildRegionCard(Transform parent, PropertyRegion region, InvestmentManager mgr)
    {
        var props = mgr.GetPropertiesByRegion(region);
        int owned = props.Count(p => p.IsOwned);
        bool hasApts = props.Any(p => p.HasApartments);
        Color accent = GetRegionAccent(region);

        // Card with region-tinted dark background
        var card = new GameObject($"Reg_{region}");
        card.transform.SetParent(parent, false);
        card.AddComponent<RectTransform>();
        Effects.ApplyRounded(card, Theme.Darken(accent, 0.50f), Theme.RadiusSM);
        Effects.AddShadow(card, Theme.ShadowLight, 1.5f, -1.5f);
        card.AddComponent<LayoutElement>().flexibleWidth = 1;

        // Accent bar left
        UI.AccentBar(card.transform, accent, 0.02f);

        // Region name (large, bold)
        var nameTxt = UIFactory.Text($"RN_{region}", RegionName(region), card.transform, 18, TextAnchor.MiddleLeft, FontStyle.Bold);
        nameTxt.color = Color.white;
        Effects.AddShadow(nameTxt.gameObject);
        var nrt = nameTxt.GetComponent<RectTransform>();
        nrt.anchorMin = new Vector2(0.06f, 0.55f); nrt.anchorMax = new Vector2(0.70f, 0.95f);
        nrt.offsetMin = nrt.offsetMax = Vector2.zero;

        // Subtitle: property count + cheapest
        float cheapest = float.MaxValue;
        foreach (var p in props) if (!p.IsOwned && p.PurchasePrice < cheapest) cheapest = p.PurchasePrice;
        string sub = cheapest < float.MaxValue ? $"{props.Count} properties · from ${cheapest / 1000:N0}k" : $"{props.Count} properties";
        var subTxt = UIFactory.Text($"RS_{region}", sub, card.transform, 11, TextAnchor.MiddleLeft, FontStyle.Normal);
        subTxt.color = new Color(1f, 1f, 1f, 0.65f);
        var srt = subTxt.GetComponent<RectTransform>();
        srt.anchorMin = new Vector2(0.06f, 0.08f); srt.anchorMax = new Vector2(0.70f, 0.45f);
        srt.offsetMin = srt.offsetMax = Vector2.zero;

        // Owned badge (top-right)
        if (owned > 0)
        {
            var badge = UI.Badge(card.transform, $"{owned} owned", Styles.BadgeSuccess);
            var brt = badge.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0.68f, 0.60f); brt.anchorMax = new Vector2(0.96f, 0.90f);
            brt.offsetMin = brt.offsetMax = Vector2.zero;

            float regInc = props.Where(p => p.IsOwned).Sum(p => p.EffectiveDailyIncome);
            if (regInc > 0)
            {
                var incTxt = UIFactory.Text($"RI_{region}", $"+${regInc:N0}/d", card.transform, 10, TextAnchor.MiddleRight, FontStyle.Bold);
                incTxt.color = Theme.Success;
                var irt = incTxt.GetComponent<RectTransform>();
                irt.anchorMin = new Vector2(0.68f, 0.10f); irt.anchorMax = new Vector2(0.96f, 0.45f);
                irt.offsetMin = irt.offsetMax = Vector2.zero;
            }
        }

        // APT badge
        if (hasApts && owned == 0)
        {
            var aptBadge = UI.Badge(card.transform, "APT", Styles.BadgeInfo);
            var art = aptBadge.GetComponent<RectTransform>();
            art.anchorMin = new Vector2(0.72f, 0.10f); art.anchorMax = new Vector2(0.94f, 0.42f);
            art.offsetMin = art.offsetMax = Vector2.zero;
        }

        var r = region;
        var btn = card.AddComponent<Button>();
        btn.onClick.AddListener((UnityAction)(() => { _selectedRegion = r; Navigate(Screen.PropertyList); }));
    }

    // ═══════════════ PROPERTY LIST ═══════════════

    private void ShowPropertyList(InvestmentManager mgr)
    {
        bool showOwned = _selectedRegion == null;
        string title = showOwned ? "MY PROPERTIES" : RegionName(_selectedRegion!.Value).ToUpper();

        var root = Layout.FluidContainer(_container.transform, 12f, 6f);
        Layout.NavBar(root.transform, title, () =>
        {
            _propertySortMode = PropertySortMode.Default;
            Navigate(showOwned ? Screen.Dashboard : Screen.RegionList);
        });

        var props = showOwned ? mgr.OwnedProperties : mgr.GetPropertiesByRegion(_selectedRegion!.Value);

        // Sort
        var sorted = _propertySortMode switch
        {
            PropertySortMode.Price => props.OrderByDescending(p => p.IsOwned ? p.CurrentValue : p.PurchasePrice).ToList(),
            PropertySortMode.Income => props.OrderByDescending(p => p.EffectiveDailyIncome).ToList(),
            PropertySortMode.ROI => props.OrderByDescending(p => p.PurchasePrice > 0 ? p.DailyIncome / p.PurchasePrice : 0).ToList(),
            PropertySortMode.Condition => props.Where(p => p.IsOwned).OrderBy(p => p.Condition).Concat(props.Where(p => !p.IsOwned)).ToList(),
            _ => props.ToList()
        };

        var list = DataList.Create(root.transform, new DataListConfig
        {
            ItemHeight = 88f,
            Spacing = 4f,
            SortLabels = new[] { "DEFAULT", "PRICE", "INCOME", "ROI", "COND" },
            ActiveSortIndex = (int)_propertySortMode,
            OnSortChanged = idx => { _propertySortMode = (PropertySortMode)idx; RefreshUI(); },
            EmptyMessage = showOwned ? "No properties yet. Browse regions to invest!" : "No properties in this region."
        });

        if (sorted.Count == 0)
        {
            list.ShowEmpty();
        }
        else
        {
            // 2-column grid
            int totalRows = (int)Math.Ceiling(sorted.Count / 2.0);
            for (int r = 0; r < totalRows; r++)
            {
                var row = UI.SizedPanel(list.Content.transform, Color.clear, 88f, $"Row{r}");
                row.AddComponent<LayoutElement>().flexibleWidth = 1;

                for (int c = 0; c < 2; c++)
                {
                    int idx = r * 2 + c;
                    if (idx >= sorted.Count) break;
                    var prop = sorted[idx];

                    float xMin = c == 0 ? 0.005f : 0.505f;
                    float xMax = c == 0 ? 0.495f : 0.995f;

                    Color cardBg = prop.IsOwned ? Theme.Darken(Theme.Success, 0.75f) : Theme.Bg2;
                    var card = UIFactory.Panel($"P{idx}", row.transform, cardBg);
                    var crt = card.GetComponent<RectTransform>();
                    crt.anchorMin = new Vector2(xMin, 0); crt.anchorMax = new Vector2(xMax, 1);
                    crt.offsetMin = crt.offsetMax = Vector2.zero;
                    Effects.ApplyRounded(card, cardBg, Theme.RadiusMD);

                    UI.AccentBar(card.transform, TypeColorObj(prop.Type), 0.018f);

                    // Name
                    string nameCol = prop.IsOwned ? "0DD286" : "FFFFFF";
                    var nameTxt = UIFactory.Text($"N{idx}", $"<color=#{nameCol}>{prop.Name}</color>", card.transform, 13, TextAnchor.MiddleLeft, FontStyle.Bold);
                    if (prop.IsOwned) Effects.AddShadow(nameTxt.gameObject);
                    var nrt2 = nameTxt.GetComponent<RectTransform>();
                    nrt2.anchorMin = new Vector2(0.06f, 0.62f); nrt2.anchorMax = new Vector2(0.94f, 0.94f);
                    nrt2.offsetMin = nrt2.offsetMax = Vector2.zero;

                    // APT badge
                    if (prop.HasApartments)
                    {
                        var ab = UI.Badge(card.transform, $"APT x{prop.ApartmentCount}", Theme.Alpha(Theme.Primary, 0.25f), 9);
                        var abr = ab.GetComponent<RectTransform>();
                        abr.anchorMin = new Vector2(0.58f, 0.67f); abr.anchorMax = new Vector2(0.94f, 0.93f);
                        abr.offsetMin = abr.offsetMax = Vector2.zero;
                    }

                    // Type + Price/Value + Income
                    var tCol = TypeColor(prop.Type);
                    var typeTxt = UIFactory.Text($"T{idx}", $"<color=#{tCol}>{prop.TypeLabel}</color>", card.transform, 11, TextAnchor.MiddleLeft, FontStyle.Normal);
                    var trt = typeTxt.GetComponent<RectTransform>();
                    trt.anchorMin = new Vector2(0.06f, 0.40f); trt.anchorMax = new Vector2(0.50f, 0.62f);
                    trt.offsetMin = trt.offsetMax = Vector2.zero;

                    if (prop.IsOwned)
                    {
                        var valTxt = UIFactory.Text($"V{idx}", $"<color=#E6A040>${prop.CurrentValue:N0}</color>", card.transform, 13, TextAnchor.MiddleLeft, FontStyle.Bold);
                        var vrt = valTxt.GetComponent<RectTransform>();
                        vrt.anchorMin = new Vector2(0.06f, 0.20f); vrt.anchorMax = new Vector2(0.50f, 0.42f);
                        vrt.offsetMin = vrt.offsetMax = Vector2.zero;

                        string incL = prop.HasApartments ? "<color=#6CB4EE>RENT</color>" : $"<color=#0DD286>${prop.EffectiveDailyIncome:N0}/d</color>";
                        var incTxt = UIFactory.Text($"I{idx}", incL, card.transform, 12, TextAnchor.MiddleRight, FontStyle.Bold);
                        var irt = incTxt.GetComponent<RectTransform>();
                        irt.anchorMin = new Vector2(0.50f, 0.20f); irt.anchorMax = new Vector2(0.94f, 0.42f);
                        irt.offsetMin = irt.offsetMax = Vector2.zero;

                        // Condition bar
                        var condBg = UIFactory.Panel($"CB{idx}", card.transform, new Color(0.2f, 0.2f, 0.25f));
                        Effects.ApplyRounded(condBg, new Color(0.2f, 0.2f, 0.25f), Theme.RadiusSM);
                        var cbr = condBg.GetComponent<RectTransform>();
                        cbr.anchorMin = new Vector2(0.06f, 0.05f); cbr.anchorMax = new Vector2(0.78f, 0.17f);
                        cbr.offsetMin = cbr.offsetMax = Vector2.zero;
                        var condFill = UIFactory.Panel($"CF{idx}", condBg.transform, CondColor(prop.Condition));
                        Effects.ApplyRounded(condFill, CondColor(prop.Condition), Theme.RadiusSM);
                        var cfr = condFill.GetComponent<RectTransform>();
                        cfr.anchorMin = Vector2.zero; cfr.anchorMax = new Vector2(prop.Condition / 100f, 1);
                        cfr.offsetMin = cfr.offsetMax = Vector2.zero;

                        var pctTxt = UIFactory.Text($"CP{idx}", $"{prop.Condition:N0}%", card.transform, 10, TextAnchor.MiddleRight, FontStyle.Normal);
                        pctTxt.color = CondColor(prop.Condition);
                        var prt = pctTxt.GetComponent<RectTransform>();
                        prt.anchorMin = new Vector2(0.78f, 0.03f); prt.anchorMax = new Vector2(0.94f, 0.19f);
                        prt.offsetMin = prt.offsetMax = Vector2.zero;
                    }
                    else
                    {
                        var priceTxt = UIFactory.Text($"PR{idx}", $"<color=#E6A040>${prop.PurchasePrice:N0}</color>", card.transform, 13, TextAnchor.MiddleLeft, FontStyle.Bold);
                        var prr = priceTxt.GetComponent<RectTransform>();
                        prr.anchorMin = new Vector2(0.06f, 0.20f); prr.anchorMax = new Vector2(0.50f, 0.42f);
                        prr.offsetMin = prr.offsetMax = Vector2.zero;

                        var hintTxt = UIFactory.Text($"H{idx}", $"<color=#737880>${prop.DailyIncome:N0}/d</color>", card.transform, 12, TextAnchor.MiddleRight, FontStyle.Normal);
                        var hrt = hintTxt.GetComponent<RectTransform>();
                        hrt.anchorMin = new Vector2(0.50f, 0.20f); hrt.anchorMax = new Vector2(0.94f, 0.42f);
                        hrt.offsetMin = hrt.offsetMax = Vector2.zero;
                    }

                    var p2 = prop;
                    var b = card.AddComponent<Button>();
                    b.onClick.AddListener((UnityAction)(() => { Sound.Click(); Navigate(Screen.PropertyDetail, prop: p2); }));
                }
            }
        }

        // Transition disabled
    }

    // ═══════════════ PROPERTY DETAIL ═══════════════

    private void ShowPropertyDetail(InvestmentManager mgr)
    {
        var prop = _selectedProperty!;
        var root = Layout.FluidContainer(_container.transform, 12f, 6f);
        Layout.NavBar(root.transform, prop.Name, () => Navigate(Screen.PropertyList));

        // Stats badges row — 4 equal columns with semantic styles
        var badgeRow = Layout.Row(root.transform, 30, 6f);
        float roi = prop.PurchasePrice > 0 ? (prop.DailyIncome * 30f) / prop.PurchasePrice * 100f : 0;
        float pb = prop.DailyIncome > 0 ? prop.PurchasePrice / prop.DailyIncome : 0;
        foreach (var (lbl, style) in new (string, BadgeStyle)[] {
            (prop.TypeLabel.ToUpper(), new BadgeStyle { Bg = Theme.Alpha(TypeColorObj(prop.Type), 0.3f), Text = TypeColorObj(prop.Type), FontSize = 12, Radius = Theme.RadiusSM, Height = Theme.BadgeHeight }),
            ($"{roi:N1}% ROI", Styles.BadgeSuccess),
            (prop.RegionLabel.ToUpper(), Styles.BadgeMuted),
            ($"{pb:N0}d payback", Styles.BadgeMuted)
        })
        {
            var badge = UI.Badge(badgeRow.transform, lbl, style);
            var ble = badge.AddComponent<LayoutElement>();
            ble.flexibleWidth = 1;
            ble.flexibleHeight = 0;
        }

        if (prop.IsOwned && prop.HasApartments)
            ShowApartmentDetail(root, mgr, prop);
        else if (prop.IsOwned)
            ShowOwnedDetail(root, mgr, prop);
        else
            ShowUnownedDetail(root, mgr, prop);

        // Transition disabled
    }

    private void ShowOwnedDetail(GameObject root, InvestmentManager mgr, PropertyData prop)
    {
        float pnl = prop.CurrentValue - prop.PurchasePrice;
        string pnlSign = pnl >= 0 ? "+" : "";

        // ═══ SIDEBAR LAYOUT: value/chart left, condition/actions right ═══
        var (sidebar, main) = Layout.SidebarLayout(root.transform, 0.40f, 8f);

        // ── LEFT: Value + Chart ──
        var valCard = Layout.Card(sidebar.transform, Styles.CardDark, 0, "VALUE");
        UI.Text(valCard.transform, $"${prop.CurrentValue:N0}", new TextStyle(Styles.Value) { FontSize = Theme.FontXXL, Color = pnl >= 0 ? Theme.Success : Theme.Danger });
        UI.Text(valCard.transform, $"{pnlSign}${Math.Abs(pnl):N0} from purchase", Styles.Caption);

        try
        {
            if (mgr.ValueHistories.TryGetValue(prop.Id, out var vh) && vh.HasData)
            {
                var spark = Sparkline.Create(valCard.transform, vh.GetAll(), 180, 42);
                var sle = spark.gameObject.AddComponent<LayoutElement>();
                sle.preferredHeight = 42; sle.flexibleWidth = 1;
            }
        }
        catch (Exception ex2) { Melon<RealEstateModMain>.Logger.Warning($"[TRM-UI] {ex2.Message}"); }

        var incCard = Layout.Card(sidebar.transform, Styles.CardDefault, 0, "INCOME");
        var incRow = Layout.Row(incCard.transform, 22);
        UI.Text(incRow.transform, "Daily", Styles.Label);
        UI.Text(incRow.transform, $"${prop.EffectiveDailyIncome:N0}", new TextStyle(Styles.Money) { Align = TextAnchor.MiddleRight });
        var upgRow = Layout.Row(incCard.transform, 22);
        UI.Text(upgRow.transform, "Upgrade", Styles.Label);
        string upgStr = prop.UpgradeLevel >= 3 ? "MAX" : $"Lv {prop.UpgradeLevel}/3";
        UI.Text(upgRow.transform, upgStr, new TextStyle(Styles.ValueSm) { Color = prop.UpgradeLevel >= 3 ? Theme.Gold : Theme.TextPrimary, Align = TextAnchor.MiddleRight });

        // ── RIGHT: Condition + Actions ──
        var condCard = Layout.Card(main.transform, Styles.CardDefault, 0, "CONDITION");
        UI.Text(condCard.transform, $"{prop.Condition:N0}%", new TextStyle(Styles.Value) { FontSize = Theme.FontH2, Color = CondColor(prop.Condition) });
        UI.ProgressBar(condCard.transform, prop.Condition / 100f, CondColor(prop.Condition), Theme.Bg3, 10f);
        string condLabel = prop.Condition > 80 ? "Excellent" : prop.Condition > 50 ? "Good" : prop.Condition > 25 ? "Fair" : "Critical";
        UI.Text(condCard.transform, condLabel, new TextStyle(Styles.Caption) { Color = CondColor(prop.Condition) });

        Layout.Spacer(main.transform, 4);

        // Action buttons
        if (prop.Condition < 95f)
        {
            float repCost = Math.Max(50f, (float)(Math.Round((100f - prop.Condition) * prop.RepairCostPerPoint / 50) * 50));
            float rc = repCost;
            FlexBtn(main.transform, $"REPAIR — ${repCost:N0}", Styles.BtnPrimary, () =>
            {
                if (!mgr.TryRepair(prop)) { Toast.Error("Not enough funds!"); Sound.Error(); }
                else { Toast.Success($"Repaired for ${rc:N0}!"); Sound.Success(); }
                RefreshUI();
            });
        }

        if (prop.UpgradeLevel < 3)
        {
            FlexBtn(main.transform, $"UPGRADE — ${prop.UpgradeCost:N0}",
                new BtnStyle(Styles.BtnOutline) { Bg = Theme.Mix(Theme.Bg1, Theme.Gold, 0.10f), Text = Theme.Gold, Border = Theme.Gold },
                () =>
                {
                    if (!mgr.TryUpgrade(prop)) { Toast.Error("Not enough funds!"); Sound.Error(); }
                    else { Toast.Success("Upgraded!"); Sound.CashRegister(); }
                    RefreshUI();
                });
        }

        float sellPrice = (float)(Math.Round(prop.CurrentValue * 0.95f / 50) * 50);
        float sp = sellPrice;
        FlexBtn(main.transform, $"SELL — ${sellPrice:N0}  (5% fee)", Styles.BtnOutlineDanger, () =>
        {
            Modal.Confirm("Sell Property", $"Sell {prop.Name} for ${sp:N0}?\n5% broker fee applied.", () =>
            {
                if (mgr.TrySell(prop)) { Toast.Success($"Sold for ${sp:N0}!"); Sound.CashRegister(); _currentScreen = Screen.Dashboard; }
                else { Toast.Error("Sale failed!"); Sound.Error(); }
                RefreshUI();
            });
        });

        PageTransition.FadeInChildren(root, 0.03f);
    }

    private void ShowUnownedDetail(GameObject root, InvestmentManager mgr, PropertyData prop)
    {
        float roi = prop.PurchasePrice > 0 ? (prop.DailyIncome * 30f) / prop.PurchasePrice * 100f : 0;
        float pbDays = prop.DailyIncome > 0 ? prop.PurchasePrice / prop.DailyIncome : 0;
        bool canAfford = _cachedBalance >= prop.PurchasePrice;

        // ── Hero price card (centered, prominent) ──
        var heroCard = Layout.Card(root.transform, Styles.CardDark, 80);
        UI.Text(heroCard.transform, "INVESTMENT OPPORTUNITY", new TextStyle(Styles.Label) { Align = TextAnchor.MiddleCenter });
        UI.Text(heroCard.transform, $"${prop.PurchasePrice:N0}", new TextStyle(Styles.Value) { FontSize = Theme.FontH1, Color = Theme.Gold, Align = TextAnchor.MiddleCenter, Shadow = true });

        // ── 2x2 metrics grid ──
        var row1 = Layout.Row(root.transform, 64, 6f);
        Layout.StatCard(row1.transform, "Daily Income", $"${prop.DailyIncome:N0}", Theme.Success, 6);
        Layout.StatCard(row1.transform, "Monthly ROI", $"{roi:N1}%", Theme.Success, 6);

        var row2 = Layout.Row(root.transform, 64, 6f);
        Layout.StatCard(row2.transform, "Payback", $"{pbDays:N0} days", Theme.TextPrimary, 6);
        Layout.StatCard(row2.transform, prop.HasApartments ? "Apartments" : "Type",
            prop.HasApartments ? $"{prop.ApartmentCount} units" : prop.TypeLabel,
            prop.HasApartments ? Theme.Primary : TypeColorObj(prop.Type), 6);

        Layout.Spacer(root.transform, 8);

        // ── Big invest CTA ──
        FlexBtn(root.transform, canAfford ? $"INVEST — ${prop.PurchasePrice:N0}" : "INSUFFICIENT FUNDS",
            canAfford
                ? new BtnStyle(Styles.BtnSuccess) { Height = 54f, Shadow = true }
                : new BtnStyle(Styles.BtnGhost) { Height = 54f },
            () =>
            {
                if (!canAfford) { Toast.Error("Not enough funds!"); Sound.Error(); return; }
                if (mgr.TryPurchase(prop)) { Toast.Success($"Purchased {prop.Name}!"); Sound.CashRegister(); }
                else { Toast.Error("Purchase failed!"); Sound.Error(); }
                RefreshUI();
            });

        UI.Text(root.transform, $"Bank: ${_cachedBalance:N0}",
            new TextStyle(Styles.BodySm) { Color = canAfford ? Theme.Success : Theme.Danger, Align = TextAnchor.MiddleCenter });

        PageTransition.SlideUp(root);
    }

    // ═══════════════ APARTMENT DETAIL ═══════════════

    private void ShowApartmentDetail(GameObject root, InvestmentManager mgr, PropertyData prop)
    {
        var (sidebar, main) = Layout.SidebarLayout(root.transform, 0.35f);

        // ── SIDEBAR: Property stats ──
        float pnl = prop.CurrentValue - prop.PurchasePrice;
        UI.Text(sidebar.transform, "MARKET VALUE", Styles.Label);
        UI.Text(sidebar.transform, $"${prop.CurrentValue:N0}", new TextStyle(Styles.ValueSm) { Color = pnl >= 0 ? Theme.Success : Theme.Danger });

        Layout.Divider(sidebar.transform);

        List<ApartmentData>? apts = null;
        int occupied = 0; float totalRent = 0;
        try
        {
            apts = TenantMgr?.GetApartments(prop.Id);
            if (apts != null) { occupied = apts.Count(a => a.IsOccupied); totalRent = apts.Where(a => a.IsOccupied).Sum(a => a.CurrentRent); }
        }
        catch (Exception ex) { Melon<RealEstateModMain>.Logger.Warning($"[TRM-UI] {ex.Message}"); }

        UI.Text(sidebar.transform, "APARTMENTS", Styles.Label);
        UI.Text(sidebar.transform, $"{prop.ApartmentCount} units", new TextStyle(Styles.Body) { FontWeight = FontStyle.Bold, Color = Theme.Primary });
        UI.Text(sidebar.transform, $"{occupied}/{prop.ApartmentCount} occupied", Styles.TextSuccess);

        Layout.Divider(sidebar.transform);

        UI.Text(sidebar.transform, "RENT INCOME", Styles.Label);
        UI.Text(sidebar.transform, $"${totalRent:N0}/day", Styles.Money);

        Layout.Divider(sidebar.transform);

        UI.Text(sidebar.transform, "CONDITION", Styles.Label);
        UI.Text(sidebar.transform, $"{prop.Condition:N0}%", new TextStyle(Styles.ValueSm) { Color = CondColor(prop.Condition) });
        UI.ProgressBar(sidebar.transform, prop.Condition / 100f, CondColor(prop.Condition), Theme.Bg3, 8f);

        // ── MAIN: Apartment slots ──
        var scroll = Layout.ScrollContainer(main.transform, 3f);

        var slotHdr = UI.SizedPanel(scroll.transform, Theme.Alpha(Theme.Primary, 0.15f), 24f, "SlotHdr");
        slotHdr.AddComponent<LayoutElement>().flexibleWidth = 1;
        UI.Text(slotHdr.transform, "UNIT SLOTS", Theme.FontSM, FontStyle.Bold, TextAnchor.MiddleCenter, color: Theme.Primary);

        if (apts != null)
        {
            foreach (var apt in apts.OrderBy(a => a.UnitNumber))
            {
                try { BuildApartmentSlot(scroll.transform, apt, mgr); }
                catch (Exception ex) { Melon<RealEstateModMain>.Logger.Warning($"[TRM-UI] Slot U{apt.UnitNumber}: {ex.Message}"); }
            }
        }
    }

    private void BuildApartmentSlot(Transform parent, ApartmentData apt, InvestmentManager mgr)
    {
        if (apt.IsOccupied && apt.Tenant != null)
        {
            float slotH = apt.ActiveEvents.Count > 0 ? 55f : 48f;
            var slot = UI.SizedPanel(parent, Theme.Bg2, slotH, $"Slot{apt.UnitNumber}");
            Effects.ApplyRounded(slot, Theme.Bg2, Theme.RadiusSM);
            slot.AddComponent<LayoutElement>().flexibleWidth = 1;

            float h = apt.HappinessComputed;
            UI.AccentBar(slot.transform, HappyColor(h), 0.02f);

            var uTxt = UIFactory.Text($"U{apt.UnitNumber}", $"U{apt.UnitNumber}", slot.transform, 10, TextAnchor.MiddleCenter, FontStyle.Bold);
            uTxt.color = Theme.Primary;
            var urt = uTxt.GetComponent<RectTransform>();
            urt.anchorMin = new Vector2(0.03f, 0.5f); urt.anchorMax = new Vector2(0.12f, 1f);
            urt.offsetMin = urt.offsetMax = Vector2.zero;

            var nTxt = UIFactory.Text($"TN{apt.UnitNumber}", apt.Tenant.NpcFullName, slot.transform, 12, TextAnchor.MiddleLeft, FontStyle.Bold);
            nTxt.color = Color.white;
            var nrt = nTxt.GetComponent<RectTransform>();
            nrt.anchorMin = new Vector2(0.14f, 0.50f); nrt.anchorMax = new Vector2(0.65f, 0.95f);
            nrt.offsetMin = nrt.offsetMax = Vector2.zero;

            string hCol = h > 60 ? "0DD286" : h > 30 ? "E6A040" : "E64050";
            var hTxt = UIFactory.Text($"TH{apt.UnitNumber}", $"<color=#{hCol}>♥{h:N0}%</color>", slot.transform, 10, TextAnchor.MiddleLeft, FontStyle.Normal);
            var hrt = hTxt.GetComponent<RectTransform>();
            hrt.anchorMin = new Vector2(0.14f, 0.05f); hrt.anchorMax = new Vector2(0.50f, 0.50f);
            hrt.offsetMin = hrt.offsetMax = Vector2.zero;

            var rTxt = UIFactory.Text($"TR{apt.UnitNumber}", $"<color=#0DD286>${apt.CurrentRent:N0}</color>", slot.transform, 12, TextAnchor.MiddleRight, FontStyle.Bold);
            var rrt = rTxt.GetComponent<RectTransform>();
            rrt.anchorMin = new Vector2(0.65f, 0.50f); rrt.anchorMax = new Vector2(0.98f, 0.95f);
            rrt.offsetMin = rrt.offsetMax = Vector2.zero;

            if (apt.ActiveEvents.Count > 0)
            {
                // "EVENTS" button on the slot
                var evBtn = UIFactory.Panel($"EvBtn{apt.UnitNumber}", slot.transform, Theme.Darken(Theme.Danger, 0.4f));
                Effects.ApplyRounded(evBtn, Theme.Darken(Theme.Danger, 0.4f), Theme.RadiusSM);
                var ebr = evBtn.GetComponent<RectTransform>();
                ebr.anchorMin = new Vector2(0.50f, 0.08f); ebr.anchorMax = new Vector2(0.98f, 0.45f);
                ebr.offsetMin = ebr.offsetMax = Vector2.zero;
                var ebtxt = UIFactory.Text($"EBT{apt.UnitNumber}", $"{apt.ActiveEvents.Count} EVENT(S) — VIEW", evBtn.transform, 9, TextAnchor.MiddleCenter, FontStyle.Bold);
                ebtxt.color = Theme.Danger;
                var ebrt = ebtxt.GetComponent<RectTransform>();
                ebrt.anchorMin = Vector2.zero; ebrt.anchorMax = Vector2.one; ebrt.offsetMin = ebrt.offsetMax = Vector2.zero;
            }

            // Below the slot: expanded event list (always shown if events exist)
            if (apt.ActiveEvents.Count > 0)
            {
                foreach (var evt in apt.ActiveEvents)
                {
                    var evtSlot = UI.SizedPanel(parent, Theme.Darken(Theme.Danger, 0.7f), 36f, $"Evt_{apt.UnitNumber}_{evt.Type}");
                    Effects.ApplyRounded(evtSlot, Theme.Darken(Theme.Danger, 0.7f), Theme.RadiusSM);
                    evtSlot.AddComponent<LayoutElement>().flexibleWidth = 1;

                    // Event icon + name
                    var evNameTxt = UIFactory.Text($"EN_{apt.UnitNumber}_{evt.Type}", $"⚠ {TenantManager.EventName(evt.Type)}", evtSlot.transform, 12, TextAnchor.MiddleLeft, FontStyle.Bold);
                    evNameTxt.color = Theme.Danger;
                    var enrt = evNameTxt.GetComponent<RectTransform>();
                    enrt.anchorMin = new Vector2(0.04f, 0f); enrt.anchorMax = new Vector2(0.45f, 1f);
                    enrt.offsetMin = enrt.offsetMax = Vector2.zero;

                    // Status: being repaired or cost
                    string statusTxt;
                    Color statusCol;
                    if (evt.IsBeingRepaired)
                    {
                        float hrs = evt.FixTimeRemaining / 3600f;
                        statusTxt = $"Repairing... {hrs:N1}h left";
                        statusCol = Theme.Info;
                    }
                    else
                    {
                        statusTxt = $"Cost: ${evt.RepairCost:N0}";
                        statusCol = Theme.Gold;
                    }
                    var stTxt = UIFactory.Text($"ES_{apt.UnitNumber}_{evt.Type}", statusTxt, evtSlot.transform, 10, TextAnchor.MiddleCenter, FontStyle.Normal);
                    stTxt.color = statusCol;
                    var strt = stTxt.GetComponent<RectTransform>();
                    strt.anchorMin = new Vector2(0.45f, 0f); strt.anchorMax = new Vector2(0.70f, 1f);
                    strt.offsetMin = strt.offsetMax = Vector2.zero;

                    // Janitor dispatch buttons (one per available janitor)
                    if (!evt.IsBeingRepaired)
                    {
                        var allJanitors = TenantMgr?.Janitors ?? new List<JanitorData>();
                        if (allJanitors.Count == 0)
                        {
                            var noJanTxt = UIFactory.Text($"NJ_{apt.UnitNumber}_{evt.Type}", "NO JANITOR", evtSlot.transform, 9, TextAnchor.MiddleCenter, FontStyle.Bold);
                            noJanTxt.color = Theme.TextMuted;
                            var njrt = noJanTxt.GetComponent<RectTransform>();
                            njrt.anchorMin = new Vector2(0.72f, 0f); njrt.anchorMax = new Vector2(0.98f, 1f);
                            njrt.offsetMin = njrt.offsetMax = Vector2.zero;
                        }
                        else
                        {
                            // Show a button per janitor
                            float btnWidth = 0.26f / allJanitors.Count;
                            for (int ji = 0; ji < allJanitors.Count; ji++)
                            {
                                var jan = allJanitors[ji];
                                bool available = jan.IsHired && !jan.IsOnCooldown && jan.Budget >= evt.RepairCost;
                                float xStart = 0.72f + ji * btnWidth;
                                Color jCol = available ? Theme.Info : Theme.Bg3;

                                var jBtn = UIFactory.Panel($"J{ji}_{apt.UnitNumber}_{evt.Type}", evtSlot.transform, jCol);
                                Effects.ApplyRounded(jBtn, jCol, Theme.RadiusSM);
                                var jbr = jBtn.GetComponent<RectTransform>();
                                jbr.anchorMin = new Vector2(xStart, 0.08f); jbr.anchorMax = new Vector2(xStart + btnWidth - 0.005f, 0.92f);
                                jbr.offsetMin = jbr.offsetMax = Vector2.zero;

                                string jLabel = available ? jan.DisplayName : (jan.IsOnCooldown ? $"{jan.DisplayName}\nCD" : $"{jan.DisplayName}\n$?");
                                var jtxt = UIFactory.Text($"JT{ji}_{apt.UnitNumber}", jLabel, jBtn.transform, 8, TextAnchor.MiddleCenter, FontStyle.Bold);
                                jtxt.color = available ? Color.white : Theme.TextMuted;
                                var jrt = jtxt.GetComponent<RectTransform>();
                                jrt.anchorMin = Vector2.zero; jrt.anchorMax = Vector2.one; jrt.offsetMin = jrt.offsetMax = Vector2.zero;

                                if (available)
                                {
                                    int capturedIdx = ji;
                                    var capturedApt2 = apt;
                                    var capturedJan = jan;
                                    var capturedEvt = evt; // Target THIS specific event
                                    var b2 = jBtn.AddComponent<Button>();
                                    b2.onClick.AddListener((UnityAction)(() =>
                                    {
                                        bool ok = false;
                                        try { ok = TenantMgr?.TryDispatchJanitor(capturedApt2, capturedIdx, capturedEvt) ?? false; } catch (Exception ex2) { Melon<RealEstateModMain>.Logger.Warning($"[TRM-UI] {ex2.Message}"); }
                                        if (ok) { Sound.Success(); Toast.Success($"{capturedJan.DisplayName} dispatched to U{capturedApt2.UnitNumber}!"); }
                                        else { Sound.Error(); Toast.Error("Dispatch failed!"); }
                                        RefreshUI();
                                    }));
                                }
                            }
                        }
                    }
                    else
                    {
                        // Show which janitor is repairing
                        var assignedJan = TenantMgr?.GetJanitor(evt.AssignedJanitorIndex);
                        string repName = assignedJan?.DisplayName ?? "Janitor";
                        var repTxt = UIFactory.Text($"Rep_{apt.UnitNumber}_{evt.Type}", repName, evtSlot.transform, 9, TextAnchor.MiddleCenter, FontStyle.Bold);
                        repTxt.color = Theme.Info;
                        var rrt2 = repTxt.GetComponent<RectTransform>();
                        rrt2.anchorMin = new Vector2(0.72f, 0f); rrt2.anchorMax = new Vector2(0.98f, 1f);
                        rrt2.offsetMin = rrt2.offsetMax = Vector2.zero;
                    }
                }
            }
        }
        else
        {
            var campaign = TenantMgr?.ActiveCampaigns?.FirstOrDefault(c => c.ApartmentId == apt.Id);

            if (campaign != null && campaign.IsComplete && campaign.ApplicantNpcNames.Count > 0)
            {
                float slotH = 26f + campaign.ApplicantNpcNames.Count * 28f;
                var slot = UI.SizedPanel(parent, Theme.Bg2, slotH, $"Slot{apt.UnitNumber}");
                Effects.ApplyRounded(slot, Theme.Bg2, Theme.RadiusSM);
                slot.AddComponent<LayoutElement>().flexibleWidth = 1;

                var uTxt = UIFactory.Text($"U{apt.UnitNumber}", $"U{apt.UnitNumber}", slot.transform, 10, TextAnchor.MiddleCenter, FontStyle.Bold);
                uTxt.color = Theme.Primary;
                var urt = uTxt.GetComponent<RectTransform>();
                urt.anchorMin = new Vector2(0f, 0f); urt.anchorMax = new Vector2(0.12f, 1f);
                urt.offsetMin = urt.offsetMax = Vector2.zero;

                int i = 0;
                foreach (var npcName in campaign.ApplicantNpcNames)
                {
                    float rowTop = 1f - (26f / slotH) - (i * 28f / slotH);
                    float rowBot = rowTop - (26f / slotH);
                    var accBtn = UIFactory.Panel($"Acc{apt.UnitNumber}_{i}", slot.transform, Theme.Darken(Theme.Success, 0.6f));
                    Effects.ApplyRounded(accBtn, Theme.Darken(Theme.Success, 0.6f), Theme.RadiusSM);
                    var abr = accBtn.GetComponent<RectTransform>();
                    abr.anchorMin = new Vector2(0.14f, rowBot); abr.anchorMax = new Vector2(0.98f, rowTop);
                    abr.offsetMin = abr.offsetMax = Vector2.zero;
                    var atxt = UIFactory.Text($"AccN{apt.UnitNumber}_{i}", $"✓ {npcName}", accBtn.transform, 11, TextAnchor.MiddleCenter, FontStyle.Bold);
                    atxt.color = Theme.Success;
                    var atrt = atxt.GetComponent<RectTransform>();
                    atrt.anchorMin = Vector2.zero; atrt.anchorMax = Vector2.one; atrt.offsetMin = atrt.offsetMax = Vector2.zero;

                    var capturedApt = apt; var capturedName = npcName;
                    var b = accBtn.AddComponent<Button>();
                    b.onClick.AddListener((UnityAction)(() =>
                    {
                        bool ok = false;
                        try { ok = TenantMgr?.TryAcceptTenant(capturedApt, capturedName) ?? false; } catch (Exception ex2) { Melon<RealEstateModMain>.Logger.Warning($"[TRM-UI] {ex2.Message}"); }
                        if (ok) { Sound.Success(); Toast.Success($"{capturedName} moved in!"); } else { Sound.Error(); Toast.Error("Failed to accept tenant."); }
                        RefreshUI();
                    }));
                    i++;
                }
            }
            else if (campaign != null && !campaign.IsComplete)
            {
                var slot = UI.SizedPanel(parent, Theme.Bg2, 34f, $"Slot{apt.UnitNumber}");
                Effects.ApplyRounded(slot, Theme.Bg2, Theme.RadiusSM);
                slot.AddComponent<LayoutElement>().flexibleWidth = 1;

                var uTxt = UIFactory.Text($"U{apt.UnitNumber}", $"U{apt.UnitNumber}", slot.transform, 10, TextAnchor.MiddleCenter, FontStyle.Bold);
                uTxt.color = Theme.Primary;
                var urt = uTxt.GetComponent<RectTransform>();
                urt.anchorMin = new Vector2(0f, 0f); urt.anchorMax = new Vector2(0.12f, 1f);
                urt.offsetMin = urt.offsetMax = Vector2.zero;

                var stxt = UIFactory.Text($"Srch{apt.UnitNumber}", $"VACANT — Searching {campaign.DaysRemaining}d...", slot.transform, 11, TextAnchor.MiddleLeft, FontStyle.Italic);
                stxt.color = Theme.Gold;
                var srt = stxt.GetComponent<RectTransform>();
                srt.anchorMin = new Vector2(0.14f, 0f); srt.anchorMax = new Vector2(0.98f, 1f);
                srt.offsetMin = srt.offsetMax = Vector2.zero;
            }
            else
            {
                var slot = UI.SizedPanel(parent, Theme.Bg2, 34f, $"Slot{apt.UnitNumber}");
                Effects.ApplyRounded(slot, Theme.Bg2, Theme.RadiusSM);
                slot.AddComponent<LayoutElement>().flexibleWidth = 1;

                var uTxt = UIFactory.Text($"U{apt.UnitNumber}", $"U{apt.UnitNumber}", slot.transform, 10, TextAnchor.MiddleCenter, FontStyle.Bold);
                uTxt.color = Theme.Primary;
                var urt = uTxt.GetComponent<RectTransform>();
                urt.anchorMin = new Vector2(0f, 0f); urt.anchorMax = new Vector2(0.12f, 1f);
                urt.offsetMin = urt.offsetMax = Vector2.zero;

                var adBtn = UIFactory.Panel($"Ad{apt.UnitNumber}", slot.transform, Theme.Darken(Theme.Success, 0.5f));
                Effects.ApplyRounded(adBtn, Theme.Darken(Theme.Success, 0.5f), Theme.RadiusSM);
                var abr = adBtn.GetComponent<RectTransform>();
                abr.anchorMin = new Vector2(0.55f, 0.1f); abr.anchorMax = new Vector2(0.98f, 0.9f);
                abr.offsetMin = abr.offsetMax = Vector2.zero;
                var adtxt = UIFactory.Text($"AdT{apt.UnitNumber}", "ADVERTISE $500", adBtn.transform, 10, TextAnchor.MiddleCenter, FontStyle.Bold);
                adtxt.color = Theme.Success;
                var adrt = adtxt.GetComponent<RectTransform>();
                adrt.anchorMin = Vector2.zero; adrt.anchorMax = Vector2.one; adrt.offsetMin = adrt.offsetMax = Vector2.zero;

                var vtxt = UIFactory.Text($"Vac{apt.UnitNumber}", "VACANT", slot.transform, 11, TextAnchor.MiddleLeft, FontStyle.Italic);
                vtxt.color = Theme.TextMuted;
                var vrt = vtxt.GetComponent<RectTransform>();
                vrt.anchorMin = new Vector2(0.14f, 0f); vrt.anchorMax = new Vector2(0.55f, 1f);
                vrt.offsetMin = vrt.offsetMax = Vector2.zero;

                var capturedApt = apt;
                var b = adBtn.AddComponent<Button>();
                b.onClick.AddListener((UnityAction)(() =>
                {
                    bool ok = false;
                    try { ok = TenantMgr?.TryStartCampaign(capturedApt, 500f) ?? false; } catch (Exception ex2) { Melon<RealEstateModMain>.Logger.Warning($"[TRM-UI] {ex2.Message}"); }
                    if (ok) { Sound.CashRegister(); Toast.Info("Advertising for tenants... (-$500)"); } else { Sound.Error(); Toast.Error("Not enough funds! ($500 required)"); }
                    RefreshUI();
                }));
            }
        }
    }

    // ═══════════════ JANITOR ═══════════════

    private void ShowEngineerScreen(InvestmentManager mgr)
    {
        var janitors = TenantMgr?.Janitors ?? new List<JanitorData>();
        var root = Layout.FluidContainer(_container.transform, 12f, 6f);

        int hired = janitors.Count(j => j.IsHired);
        Layout.NavBar(root.transform, $"EMPLOYEES ({hired}/{JanitorData.MaxJanitors})", () => Navigate(Screen.Dashboard));

        var scroll = Layout.ScrollContainer(root.transform, 6f);

        // ── Janitor Cards ──
        for (int i = 0; i < janitors.Count; i++)
        {
            var jan = janitors[i];
            if (!jan.IsHired) continue;
            int idx = i;

            var card = Layout.Card(scroll.transform, Styles.CardDefault, 0, $"{jan.DisplayName} — Lv{jan.Level} {jan.Title}");

            // Stats row
            var infoRow = Layout.Row(card.transform, 22, 4f);
            UI.Text(infoRow.transform, $"Salary: ${jan.DailySalary:N0}/d", new TextStyle(Styles.Body) { Color = Theme.Gold });
            UI.Text(infoRow.transform, $"Speed: {jan.RepairSpeedMultiplier:N1}x", new TextStyle(Styles.Body) { Color = Theme.Info, Align = TextAnchor.MiddleCenter });
            string cdTxt = jan.IsOnCooldown ? $"CD: {jan.CooldownRemaining / 3600f:N1}h" : "READY";
            Color cdCol = jan.IsOnCooldown ? Theme.Gold : Theme.Success;
            UI.Text(infoRow.transform, cdTxt, new TextStyle(Styles.Body) { FontWeight = FontStyle.Bold, Color = cdCol, Align = TextAnchor.MiddleRight });

            // XP bar
            Color xpCol = jan.IsMaxLevel ? Theme.Gold : Theme.Success;
            UI.ProgressBar(card.transform, jan.XpProgress, xpCol, Theme.Bg3, 8f);
            string xpLabel = jan.IsMaxLevel ? "MAX LEVEL" : $"XP {jan.Experience}/{jan.XpForNextLevel:N0}";
            UI.Text(card.transform, xpLabel, Theme.FontXS, FontStyle.Normal, TextAnchor.MiddleRight, color: Theme.TextMuted);

            // Budget row
            var budgetRow = Layout.Row(card.transform, 22, 4f);
            string bCol = jan.Budget > jan.LowBudgetThreshold ? "0DD286" : jan.Budget > 0 ? "E6A040" : "E64050";
            UI.Text(budgetRow.transform, $"Budget: <color=#{bCol}>${jan.Budget:N0}</color>", Theme.FontMD, FontStyle.Bold, TextAnchor.MiddleLeft);
            UI.Text(budgetRow.transform, $"Repairs: {jan.TotalRepairsDone}", Theme.FontSM, FontStyle.Normal, TextAnchor.MiddleRight, color: Theme.TextSecondary);

            // Budget buttons — deposit (outline green) / withdraw (outline red)
            var btnRow = Layout.Row(card.transform, 30, 4f);
            foreach (var (lbl, amt) in new[] { ("+$500", 500f), ("+$1K", 1000f), ("+$5K", 5000f) })
            {
                float a = amt; int ii = idx;
                FlexBtn(btnRow.transform, lbl, new BtnStyle(Styles.BtnOutlineSuccess) { Height = 26f }, () =>
                {
                    if (!mgr.TryTopUpBudget(a, ii)) { Toast.Error("Not enough funds!"); Sound.Error(); } else Sound.CashRegister();
                    RefreshUI();
                });
            }
            foreach (var (lbl, amt) in new[] { ("-$500", 500f), ("-$1K", 1000f) })
            {
                float a = amt; int ii = idx;
                FlexBtn(btnRow.transform, lbl, new BtnStyle(Styles.BtnOutlineDanger) { Height = 26f }, () =>
                {
                    if (!mgr.TryWithdrawBudget(a, ii)) { Toast.Error("Not enough budget!"); Sound.Error(); }
                    RefreshUI();
                });
            }

            // Fire button — solid danger (destructive)
            int fireIdx = idx;
            FlexBtn(card.transform, $"FIRE {jan.DisplayName.ToUpper()}",
                new BtnStyle(Styles.BtnDanger) { Height = 28f, FontSize = Theme.FontSM }, () =>
                {
                    Modal.Confirm("Fire Employee", $"Fire {jan.DisplayName}? Level {jan.Level} progress will be lost.", () =>
                    {
                        mgr.TryFireJanitor(fireIdx); Toast.Warning($"{jan.DisplayName} fired."); Sound.Error();
                        RefreshUI();
                    });
                });
        }

        // ── Settings (shared) ──
        if (hired > 0)
        {
            var firstJan = janitors.First(j => j.IsHired);
            var (_, settingsContent) = Layout.Section(scroll.transform, "SETTINGS (ALL JANITORS)");

            UI.Text(settingsContent.transform, $"Auto-repair below: {firstJan.RepairThreshold:N0}%", Theme.FontMD, FontStyle.Normal, TextAnchor.MiddleLeft, color: Theme.TextSecondary);
            FormControls.ButtonGroup(settingsContent.transform,
                new[] { "30%", "40%", "50%", "60%", "70%", "80%", "90%" },
                Array.IndexOf(new[] { 30, 40, 50, 60, 70, 80, 90 }, (int)firstJan.RepairThreshold),
                idx =>
                {
                    float val = new[] { 30, 40, 50, 60, 70, 80, 90 }[idx];
                    foreach (var j in janitors) j.RepairThreshold = val;
                    RefreshUI();
                }, 30f);

            FormControls.Toggle(settingsContent.transform, "Notifications", firstJan.NotificationsEnabled, val =>
            {
                foreach (var j in janitors) j.NotificationsEnabled = val;
            });
        }

        // ── Hire Button ──
        if (hired < JanitorData.MaxJanitors)
        {
            Layout.Spacer(scroll.transform, 8);
            FlexBtn(scroll.transform, $"HIRE NEW JANITOR — $100/day  ({hired}/{JanitorData.MaxJanitors})",
                new BtnStyle(Styles.BtnSuccess) { Height = 44f, Radius = Theme.RadiusMD }, () =>
                {
                    if (mgr.TryHireEngineer()) { Sound.Success(); Toast.Success("New janitor hired!"); }
                    else { Sound.Error(); Toast.Error("Max janitors reached!"); }
                    RefreshUI();
                });
        }

        // Transition disabled
    }

    // ═══════════════ TENANT OVERVIEW ═══════════════

    private void ShowTenantOverview(InvestmentManager mgr)
    {
        var root = Layout.FluidContainer(_container.transform, 12f, 6f);
        Layout.NavBar(root.transform, "TENANTS", () => { _tenantSortMode = TenantSortMode.Building; Navigate(Screen.Dashboard); });

        int totalTenants = 0; float avgHappy = 0; float totalRent = 0; int warns = 0;
        try
        {
            totalTenants = TenantMgr?.GetTotalTenantCount() ?? 0;
            avgHappy = TenantMgr?.GetAverageHappiness() ?? 0;
            totalRent = TenantMgr?.GetTotalRentIncome() ?? 0;
            warns = TenantMgr?.GetWarningCount() ?? 0;
        }
        catch (Exception ex) { Melon<RealEstateModMain>.Logger.Warning($"[TRM-UI] {ex.Message}"); }

        var statsRow = Layout.Row(root.transform, 64, 6f);
        Layout.StatCard(statsRow.transform, "Tenants", $"{totalTenants}", Theme.Success, 3);
        Layout.StatCard(statsRow.transform, "Happiness", $"{avgHappy:N0}%", HappyColor(avgHappy), 3);
        Layout.StatCard(statsRow.transform, "Rent/day", $"${totalRent:N0}", Theme.Success, 3);
        Layout.StatCard(statsRow.transform, "Warnings", $"{warns}", warns > 0 ? Theme.Danger : Theme.TextMuted, 3);

        var list = DataList.Create(root.transform, new DataListConfig
        {
            ItemHeight = 52f, Spacing = 3f,
            SortLabels = new[] { "BUILDING", "NAME", "RENT", "HAPPY" },
            ActiveSortIndex = (int)_tenantSortMode,
            OnSortChanged = idx => { _tenantSortMode = (TenantSortMode)idx; RefreshUI(); },
            EmptyMessage = "No tenants yet. Buy apartment buildings!"
        });

        if (totalTenants == 0)
        {
            list.ShowEmpty();
        }
        else
        {
            try
            {
                var allTenants = new List<(ApartmentData apt, PropertyData prop)>();
                foreach (var prop in mgr.OwnedProperties)
                {
                    if (!prop.HasApartments) continue;
                    var apts = TenantMgr?.GetApartments(prop.Id);
                    if (apts == null) continue;
                    foreach (var apt in apts.Where(a => a.IsOccupied && a.Tenant != null))
                        allTenants.Add((apt, prop));
                }

                var sorted = _tenantSortMode switch
                {
                    TenantSortMode.Name => allTenants.OrderBy(t => t.apt.Tenant!.NpcFullName).ToList(),
                    TenantSortMode.Rent => allTenants.OrderByDescending(t => t.apt.CurrentRent).ToList(),
                    TenantSortMode.Happy => allTenants.OrderBy(t => t.apt.HappinessComputed).ToList(),
                    _ => allTenants
                };

                string? lastBldg = null;
                foreach (var (apt, prop) in sorted)
                {
                    if (_tenantSortMode == TenantSortMode.Building && prop.Name != lastBldg)
                    {
                        lastBldg = prop.Name;
                        float bldgRent = allTenants.Where(t => t.prop.Id == prop.Id).Sum(t => t.apt.CurrentRent);
                        list.AddSectionHeader(prop.Name, $"${bldgRent:N0}/d");
                    }

                    var tenant = apt.Tenant!;
                    float h = apt.HappinessComputed;
                    var item = list.AddItem(HappyColor(h), () => Navigate(Screen.PropertyDetail, prop: prop));

                    // NPC Portrait (mugshot)
                    try
                    {
                        var npc = S1API.Entities.NPC.All?.FirstOrDefault(n => n.FullName == tenant.NpcFullName);
                        if (npc?.Icon != null)
                        {
                            var portrait = UIFactory.Panel($"Pic", item.transform, Color.white);
                            var pImg = portrait.GetComponent<UnityEngine.UI.Image>();
                            if (pImg != null) { pImg.sprite = npc.Icon; pImg.preserveAspect = true; }
                            var prt = portrait.GetComponent<RectTransform>();
                            prt.anchorMin = new Vector2(0.02f, 0.15f); prt.anchorMax = new Vector2(0.10f, 0.85f);
                            prt.offsetMin = prt.offsetMax = Vector2.zero;
                        }
                    }
                    catch (Exception ex2) { Melon<RealEstateModMain>.Logger.Warning($"[TRM-UI] {ex2.Message}"); }

                    float nameX = 0.12f;
                    var nTxt = UIFactory.Text("TN", tenant.NpcFullName, item.transform, 14, TextAnchor.UpperLeft, FontStyle.Bold);
                    nTxt.color = Color.white; Effects.AddShadow(nTxt.gameObject);
                    var nrt = nTxt.GetComponent<RectTransform>();
                    nrt.anchorMin = new Vector2(nameX, 0.52f); nrt.anchorMax = new Vector2(0.55f, 0.95f);
                    nrt.offsetMin = nrt.offsetMax = Vector2.zero;

                    var bTxt = UIFactory.Text("TB", $"{prop.Name} #U{apt.UnitNumber}", item.transform, 10, TextAnchor.MiddleLeft, FontStyle.Normal);
                    bTxt.color = Theme.TextMuted;
                    var brt = bTxt.GetComponent<RectTransform>();
                    brt.anchorMin = new Vector2(nameX, 0.08f); brt.anchorMax = new Vector2(0.55f, 0.52f);
                    brt.offsetMin = brt.offsetMax = Vector2.zero;

                    string hCol = h > 60 ? "0DD286" : h > 30 ? "E6A040" : "E64050";
                    var hTxt = UIFactory.Text("TH", $"<color=#{hCol}>♥{h:N0}%</color>", item.transform, 13, TextAnchor.MiddleLeft, FontStyle.Bold);
                    var hrt = hTxt.GetComponent<RectTransform>();
                    hrt.anchorMin = new Vector2(0.56f, 0.52f); hrt.anchorMax = new Vector2(0.72f, 0.95f);
                    hrt.offsetMin = hrt.offsetMax = Vector2.zero;

                    var rTxt = UIFactory.Text("TR", $"${apt.CurrentRent:N0}/d", item.transform, 13, TextAnchor.UpperRight, FontStyle.Bold);
                    rTxt.color = Theme.Success;
                    var rrt = rTxt.GetComponent<RectTransform>();
                    rrt.anchorMin = new Vector2(0.80f, 0.52f); rrt.anchorMax = new Vector2(0.96f, 0.95f);
                    rrt.offsetMin = rrt.offsetMax = Vector2.zero;

                    // Events indicator
                    if (apt.ActiveEvents.Count > 0)
                    {
                        var evBadge = UI.Badge(item.transform, $"⚠ {apt.ActiveEvents.Count} event(s)", Theme.Darken(Theme.Danger, 0.3f), 9);
                        var evrt = evBadge.GetComponent<RectTransform>();
                        evrt.anchorMin = new Vector2(0.56f, 0.08f); evrt.anchorMax = new Vector2(0.80f, 0.45f);
                        evrt.offsetMin = evrt.offsetMax = Vector2.zero;
                    }

                    // Warning badge
                    if (tenant.WarningDaysRemaining >= 0)
                    {
                        var wb = UI.Badge(item.transform, $"WARN {tenant.WarningDaysRemaining}d", Theme.Danger, 9);
                        var wrt = wb.GetComponent<RectTransform>();
                        wrt.anchorMin = new Vector2(0.80f, 0.08f); wrt.anchorMax = new Vector2(0.96f, 0.45f);
                        wrt.offsetMin = wrt.offsetMax = Vector2.zero;
                    }
                }
            }
            catch (Exception ex) { Melon<RealEstateModMain>.Logger.Warning($"[TRM-UI] TenantOverview: {ex.Message}"); }
        }

        // Transition disabled
    }
}
