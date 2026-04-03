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
using RealEstateMod.Screens;

namespace RealEstateMod;

public class RealEstateApp : WindowApp
{
    protected override string AppName => "RealEstateMod";
    protected override string AppTitle => "T.R.M";
    protected override string IconLabel => "TRM";
    protected override string IconFileName => "TRM_Icon.png";
    protected override string WindowId => "TRM_RealEstate";

    // ═══════════════ SCREEN ENUM ═══════════════

    public enum Screen
    {
        Dashboard,
        Properties,
        PropertyDetail,
        Tenants,
        HPS,
        Dev
    }

    // ═══════════════ STATE ═══════════════

    private GameObject _shell = null!;
    private GameObject _contentArea = null!;
    private Text _titleText = null!;
    private Screen _currentScreen = Screen.Dashboard;
    private readonly Dictionary<Screen, GameObject> _sidebarItems = new();
    internal float _cachedBalance;

    internal PropertyRegion? _selectedRegion;
    internal PropertyData? _selectedProperty;

    internal enum PropertySortMode { Default, Price, Income, ROI, Condition }
    internal PropertySortMode _propertySortMode = PropertySortMode.Default;

    internal enum TenantSortMode { Building, Name, Rent, Happy }
    internal TenantSortMode _tenantSortMode = TenantSortMode.Building;

    internal static readonly PropertyRegion[] AllRegions = (PropertyRegion[])Enum.GetValues(typeof(PropertyRegion));

    // Theme save/restore
    private static Color _origPrimary;
    private static Color _origPrimaryDark;
    private static Color _origDanger;
    private static Color _origDangerDark;
    private static bool _themeSaved;

    private static readonly Color GreenAccent = new Color(0.30f, 0.78f, 0.47f, 1f);
    private static readonly Color GreenAccentDark = new Color(0.15f, 0.40f, 0.24f, 1f);

    // Shortcut accessors
    internal InvestmentManager? Mgr => RealEstateModMain.Instance?.InvestmentManager;
    internal TenantManager? TenantMgr => Mgr?.TenantManager;
    internal RepairServiceData? HPS => TenantMgr?.RepairService;

    // ═══════════════ LIFECYCLE ═══════════════

    protected override void OnCreated()
    {
        base.OnCreated();
        Sound.Initialize();
        Toast.Initialize();
        var mgr = Mgr;
        if (mgr != null)
        {
            mgr.OnStateChanged -= OnManagerStateChanged;
            mgr.OnStateChanged += OnManagerStateChanged;
        }
    }

    protected override void OnDestroyed()
    {
        var mgr = Mgr;
        if (mgr != null)
            mgr.OnStateChanged -= OnManagerStateChanged;
        base.OnDestroyed();
    }

    protected override void OnWindowOpened()
    {
        base.OnWindowOpened();
        ApplyGreenTheme();
    }

    protected override void OnWindowClosed()
    {
        RestoreTheme();
        base.OnWindowClosed();
    }

    private void OnManagerStateChanged()
    {
        if (!IsWindowOpen) return;
        RefreshUI();
    }

    // ═══════════════ THEME ═══════════════

    private static void ApplyGreenTheme()
    {
        if (!_themeSaved)
        {
            _origPrimary = Theme.Primary;
            _origPrimaryDark = Theme.PrimaryDark;
            _origDanger = Theme.Danger;
            _origDangerDark = Theme.DangerDark;
            _themeSaved = true;
        }
        Theme.Primary = GreenAccent;
        Theme.PrimaryDark = GreenAccentDark;
        // Keep Danger as original red
        Theme.Danger = _origDanger;
        Theme.DangerDark = _origDangerDark;
    }

    private static void RestoreTheme()
    {
        if (!_themeSaved) return;
        Theme.Primary = _origPrimary;
        Theme.PrimaryDark = _origPrimaryDark;
        Theme.Danger = _origDanger;
        Theme.DangerDark = _origDangerDark;
    }

    // ═══════════════ SHELL BUILD ═══════════════

    protected override void OnBuildWindow(GameObject content)
    {
        _shell = content;

        // Hide the built-in Window CloseBtn
        try
        {
            var closeBtn = content.transform.parent?.Find("CloseBtn");
            if (closeBtn != null) closeBtn.gameObject.SetActive(false);
        }
        catch { }

        // ── TOPBAR: anchored top strip, 44px tall ──
        var topBar = UI.Panel(content.transform, Theme.Bg0, "TopBar");
        var topBarRt = topBar.GetComponent<RectTransform>();
        topBarRt.anchorMin = new Vector2(0f, 1f);
        topBarRt.anchorMax = new Vector2(1f, 1f);
        topBarRt.pivot = new Vector2(0.5f, 1f);
        topBarRt.sizeDelta = new Vector2(0f, 44f);

        // Title text (centered in topbar)
        _titleText = UI.Text(topBar.transform, "DASHBOARD", Theme.FontLG, FontStyle.Bold, TextAnchor.MiddleCenter,
            color: Theme.TextPrimary, shadow: true, name: "TitleText");

        // X close button (right side of topbar)
        var closeGo = new GameObject("AppCloseBtn");
        closeGo.transform.SetParent(topBar.transform, false);
        var closeBtnRt = closeGo.AddComponent<RectTransform>();
        closeBtnRt.anchorMin = new Vector2(1f, 0f);
        closeBtnRt.anchorMax = new Vector2(1f, 1f);
        closeBtnRt.pivot = new Vector2(1f, 0.5f);
        closeBtnRt.sizeDelta = new Vector2(44f, 0f);
        var closeBtnImg = closeGo.AddComponent<Image>();
        closeBtnImg.color = Color.clear;
        var xText = UI.Text(closeGo.transform, "X", Theme.FontLG, FontStyle.Bold, TextAnchor.MiddleCenter, Theme.TextSecondary, name: "X");
        var closeBtnComp = closeGo.AddComponent<Button>();
        closeBtnComp.targetGraphic = closeBtnImg;
        closeBtnComp.onClick.AddListener((UnityAction)(() => { Sound.Click(); CloseWindow(); }));

        // Thin green accent line under topbar
        var topAccent = UI.Panel(topBar.transform, GreenAccent, "TopAccent");
        var taRt = topAccent.GetComponent<RectTransform>();
        taRt.anchorMin = new Vector2(0f, 0f);
        taRt.anchorMax = new Vector2(1f, 0f);
        taRt.pivot = new Vector2(0.5f, 0f);
        taRt.sizeDelta = new Vector2(0f, 2f);

        // ── SIDEBAR: anchored left, 200px wide, below topbar ──
        var sidebar = UI.Panel(content.transform, Theme.Bg0, "Sidebar");
        var sidebarRt = sidebar.GetComponent<RectTransform>();
        sidebarRt.anchorMin = new Vector2(0f, 0f);
        sidebarRt.anchorMax = new Vector2(0f, 1f);
        sidebarRt.pivot = new Vector2(0f, 0.5f);
        sidebarRt.sizeDelta = new Vector2(200f, 0f);
        sidebarRt.offsetMax = new Vector2(200f, -44f); // Below topbar
        sidebarRt.offsetMin = new Vector2(0f, 0f);

        // Sidebar VLG for stacking items
        var sidebarVlg = sidebar.AddComponent<VerticalLayoutGroup>();
        sidebarVlg.spacing = 0f;
        sidebarVlg.padding = new RectOffset(0, 0, 8, 8);
        sidebarVlg.childControlWidth = true;
        sidebarVlg.childControlHeight = false;
        sidebarVlg.childForceExpandWidth = true;
        sidebarVlg.childForceExpandHeight = false;

        // Sidebar header
        var headerPanel = UI.SizedPanel(sidebar.transform, Color.clear, 40f, "SidebarHeader");
        UI.Text(headerPanel.transform, "T.R.M", Theme.FontLG, FontStyle.Bold,
            TextAnchor.MiddleLeft, 0.08f, 0f, 0.95f, 1f,
            color: GreenAccent, shadow: true);

        // Thin accent line under header (1px)
        UI.SizedPanel(sidebar.transform, Theme.Alpha(GreenAccent, 0.4f), 1f, "SidebarAccent");
        UI.SizedPanel(sidebar.transform, Color.clear, 6f, "HeaderSpacer");

        // Sidebar nav items
        _sidebarItems.Clear();
        BuildSidebarItem(sidebar.transform, Screen.Dashboard, "Dashboard");
        BuildSidebarItem(sidebar.transform, Screen.Properties, "Properties");
        BuildSidebarItem(sidebar.transform, Screen.Tenants, "Tenants");
        BuildSidebarItem(sidebar.transform, Screen.HPS, "HPS");

        // Flexible spacer before Dev
        var spacer = new GameObject("FlexSpacer");
        spacer.transform.SetParent(sidebar.transform, false);
        spacer.AddComponent<RectTransform>();
        var spacerLe = spacer.AddComponent<LayoutElement>();
        spacerLe.flexibleHeight = 1f;

        // Divider before Dev
        UI.SizedPanel(sidebar.transform, Theme.Divider, 1f, "DevDivider");
        UI.SizedPanel(sidebar.transform, Color.clear, 4f, "DevSpacer");
        BuildSidebarItem(sidebar.transform, Screen.Dev, "Dev");

        // ── CONTENT AREA: fills remainder (right of sidebar, below topbar) ──
        var contentArea = UI.Panel(content.transform, Theme.Bg1, "ContentArea");
        var contentRt = contentArea.GetComponent<RectTransform>();
        contentRt.anchorMin = new Vector2(0f, 0f);
        contentRt.anchorMax = new Vector2(1f, 1f);
        contentRt.offsetMin = new Vector2(200f, 0f);  // Right of sidebar
        contentRt.offsetMax = new Vector2(0f, -44f);   // Below topbar

        _contentArea = contentArea;

        // Navigate to dashboard
        _currentScreen = Screen.Dashboard;
        _cachedBalance = Money.GetOnlineBalance();
        Navigate(Screen.Dashboard);
    }

    private void BuildSidebarItem(Transform parent, Screen screen, string label)
    {
        var item = UI.SizedPanel(parent, Color.clear, 36f, $"Nav_{screen}");

        // Green accent bar — anchored left edge, 3px wide, full height
        var accentBar = UI.Panel(item.transform, GreenAccent, "AccentBar");
        var abRt = accentBar.GetComponent<RectTransform>();
        abRt.anchorMin = new Vector2(0f, 0f);
        abRt.anchorMax = new Vector2(0f, 1f);
        abRt.pivot = new Vector2(0f, 0.5f);
        abRt.sizeDelta = new Vector2(3f, 0f);
        accentBar.SetActive(false);

        // Text label — anchored to fill, with left padding
        var navLabel = UI.Text(item.transform, label, Theme.FontSM, FontStyle.Normal,
            TextAnchor.MiddleLeft, 0.04f, 0f, 1f, 1f,
            color: Theme.TextSecondary, padL: 16f);
        navLabel.gameObject.name = "NavLabel";

        // Clickable background
        var img = item.GetComponent<Image>();
        if (img == null) img = item.AddComponent<Image>();
        img.color = Color.clear;
        img.raycastTarget = true;
        var btn = item.AddComponent<Button>();
        btn.targetGraphic = img;
        var colors = btn.colors;
        colors.highlightedColor = new Color(1f, 1f, 1f, 0.05f);
        colors.pressedColor = new Color(1f, 1f, 1f, 0.1f);
        colors.normalColor = Color.white;
        colors.selectedColor = Color.white;
        btn.colors = colors;
        var capturedScreen = screen;
        btn.onClick.AddListener((UnityAction)(() => Navigate(capturedScreen)));

        _sidebarItems[screen] = item;
    }

    // ═══════════════ NAVIGATION ═══════════════

    public void Navigate(Screen screen, PropertyData? prop = null)
    {
        if (prop != null) _selectedProperty = prop;
        _currentScreen = screen;
        _cachedBalance = Money.GetOnlineBalance();
        Sound.Click();

        // Update topbar title
        string title = screen switch
        {
            Screen.Dashboard => "DASHBOARD",
            Screen.Properties => "PROPERTIES",
            Screen.PropertyDetail => _selectedProperty?.Name?.ToUpper() ?? "PROPERTY",
            Screen.Tenants => "TENANTS",
            Screen.HPS => "HYLAND PROPERTY SERVICES",
            Screen.Dev => "DEV TOOLS",
            _ => "T.R.M"
        };
        if (_titleText != null) _titleText.text = title;

        // Update sidebar highlights
        UpdateSidebarHighlight(screen);

        // Clear and rebuild content area
        RefreshUI();
    }

    private void UpdateSidebarHighlight(Screen activeScreen)
    {
        // PropertyDetail highlights the Properties tab
        Screen highlightScreen = activeScreen == Screen.PropertyDetail ? Screen.Properties : activeScreen;

        foreach (var (screen, item) in _sidebarItems)
        {
            bool active = screen == highlightScreen;

            // Background tint
            var img = item.GetComponent<Image>();
            if (img != null) img.color = active ? Theme.Bg3 : Color.clear;

            // Green accent bar
            var accentBar = item.transform.Find("AccentBar");
            if (accentBar != null) accentBar.gameObject.SetActive(active);

            // Text style
            var navLabel = item.transform.Find("NavLabel");
            if (navLabel != null)
            {
                var txt = navLabel.GetComponent<Text>();
                if (txt != null)
                {
                    txt.color = active ? Theme.TextPrimary : Theme.TextSecondary;
                    txt.fontStyle = active ? FontStyle.Bold : FontStyle.Normal;
                }
            }
        }
    }

    internal void RefreshUI()
    {
        if (_contentArea == null) return;
        ClearChildren(_contentArea);

        var mgr = Mgr;
        if (mgr == null) return;
        _cachedBalance = Money.GetOnlineBalance();

        // Content area doesn't need a LayoutGroup — children use anchors or add their own

        try
        {
            switch (_currentScreen)
            {
                case Screen.Dashboard:
                case Screen.HPS:
                case Screen.Dev:
                {
                    var scrollWrap = new GameObject("ScrollWrap");
                    scrollWrap.transform.SetParent(_contentArea.transform, false);
                    var swrt = scrollWrap.AddComponent<RectTransform>();
                    swrt.anchorMin = Vector2.zero; swrt.anchorMax = Vector2.one;
                    swrt.offsetMin = Vector2.zero; swrt.offsetMax = Vector2.zero;
                    var swvlg = scrollWrap.AddComponent<VerticalLayoutGroup>();
                    swvlg.childControlWidth = true; swvlg.childControlHeight = true;
                    swvlg.childForceExpandWidth = true; swvlg.childForceExpandHeight = true;

                    var scroll = Layout.ScrollContainer(scrollWrap.transform, 8f,
                        new RectOffset(12, 12, 8, 8), 40f, "ScreenScroll");

                    if (_currentScreen == Screen.Dashboard)
                        DashboardScreen.Render(this, scroll.transform, mgr);
                    else if (_currentScreen == Screen.HPS)
                        HPSScreen.Render(this, scroll.transform, mgr);
                    else
                        DevScreen.Render(this, scroll.transform, mgr);
                    break;
                }
                case Screen.Properties:
                    PropertiesScreen.Render(this, _contentArea.transform, mgr);
                    break;
                case Screen.Tenants:
                    TenantsScreen.Render(this, _contentArea.transform, mgr);
                    break;
                case Screen.PropertyDetail:
                    if (_selectedProperty != null)
                        PropertyDetailScreen.Render(this, _contentArea.transform, mgr);
                    else
                        Navigate(Screen.Properties);
                    break;
            }
        }
        catch (Exception ex)
        {
            Melon<RealEstateModMain>.Logger.Error($"[SV-UI] RefreshUI error on {_currentScreen}: {ex}");
        }
    }

    // ═══════════════ HELPERS ═══════════════

    internal static void ClearChildren(GameObject go)
    {
        if (go == null) return;
        for (int i = go.transform.childCount - 1; i >= 0; i--)
            UnityEngine.Object.Destroy(go.transform.GetChild(i).gameObject);
    }

    internal static string Fmt(float v) =>
        v >= 1_000_000 ? $"${v / 1_000_000:N1}M" :
        v >= 1_000 ? $"${v / 1_000:N1}K" :
        $"${v:N0}";

    internal static Color CondColor(float c) => c > 60 ? Theme.Success : c > 30 ? Theme.Gold : Theme.Danger;
    internal static Color HappyColor(float h) => h > 60 ? Theme.Success : h > 30 ? Theme.Gold : Theme.Danger;

    internal static Color TypeColorObj(PropertyType t) => t switch
    {
        PropertyType.Residential => new Color(0.42f, 0.70f, 0.93f),
        PropertyType.Retail => Theme.Gold,
        PropertyType.Gastro => new Color(0.88f, 0.38f, 0.50f),
        PropertyType.Commercial => new Color(0.63f, 0.78f, 0.31f),
        PropertyType.Industrial => Theme.TextSecondary,
        PropertyType.Premium => Theme.Gold,
        _ => Theme.TextSecondary
    };

    internal static Color GetRegionAccent(PropertyRegion r) => r switch
    {
        PropertyRegion.Docks => new Color(0.35f, 0.55f, 0.75f),
        PropertyRegion.Downtown => new Color(0.85f, 0.55f, 0.25f),
        PropertyRegion.Suburbia => new Color(0.45f, 0.75f, 0.45f),
        PropertyRegion.Northtown => new Color(0.65f, 0.45f, 0.65f),
        PropertyRegion.Uptown => new Color(0.90f, 0.75f, 0.30f),
        PropertyRegion.Westville => new Color(0.70f, 0.45f, 0.40f),
        _ => Theme.TextSecondary
    };

    internal static GameObject FlexBtn(Transform parent, string label, BtnStyle style, Action onClick)
    {
        var btn = UI.Button(parent, label, style, onClick);
        var le = btn.GetComponent<LayoutElement>();
        if (le != null) le.flexibleWidth = 1;
        return btn;
    }
}
