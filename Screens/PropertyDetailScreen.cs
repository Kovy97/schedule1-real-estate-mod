using System;
using System.Collections.Generic;
using System.Linq;
using MelonLoader;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using KowyxUI;
using S1API.UI;

namespace RealEstateMod.Screens;

public static class PropertyDetailScreen
{
    public static void Render(RealEstateApp app, Transform parent, InvestmentManager mgr)
    {
        var prop = app._selectedProperty!;

        // ── BACK BUTTON — anchor top-left, 30px tall ──
        var backBtn = UI.Panel(parent, Color.clear, "BackBar");
        var bbRt = backBtn.GetComponent<RectTransform>();
        bbRt.anchorMin = new Vector2(0f, 1f);
        bbRt.anchorMax = new Vector2(1f, 1f);
        bbRt.pivot = new Vector2(0f, 1f);
        bbRt.offsetMin = new Vector2(0f, -30f);
        bbRt.offsetMax = Vector2.zero;
        var bbHlg = backBtn.AddComponent<HorizontalLayoutGroup>();
        bbHlg.padding = new RectOffset(12, 12, 2, 2);
        bbHlg.childControlWidth = true; bbHlg.childControlHeight = true;
        bbHlg.childForceExpandWidth = false; bbHlg.childForceExpandHeight = true;
        RealEstateApp.FlexBtn(backBtn.transform, "< Back to Properties",
            new BtnStyle(Styles.BtnGhost) { Height = 26f, FontSize = Theme.FontSM },
            () => app.Navigate(RealEstateApp.Screen.Properties));

        // ── BADGES — anchor below back button, 30px tall ──
        float roi = prop.PurchasePrice > 0 ? (prop.DailyIncome * 30f) / prop.PurchasePrice * 100f : 0;
        float pb = prop.DailyIncome > 0 ? prop.PurchasePrice / prop.DailyIncome : 0;
        var badgeBar = UI.Panel(parent, Color.clear, "BadgeBar");
        var bbrRt = badgeBar.GetComponent<RectTransform>();
        bbrRt.anchorMin = new Vector2(0f, 1f);
        bbrRt.anchorMax = new Vector2(1f, 1f);
        bbrRt.pivot = new Vector2(0f, 1f);
        bbrRt.offsetMin = new Vector2(0f, -62f);
        bbrRt.offsetMax = new Vector2(0f, -32f);
        var bdHlg = badgeBar.AddComponent<HorizontalLayoutGroup>();
        bdHlg.spacing = 6f; bdHlg.padding = new RectOffset(12, 12, 0, 0);
        bdHlg.childControlWidth = true; bdHlg.childControlHeight = true;
        bdHlg.childForceExpandWidth = true; bdHlg.childForceExpandHeight = true;
        BuildBadge(badgeBar.transform, prop.TypeLabel.ToUpper(),
            new BadgeStyle { Bg = Theme.Alpha(RealEstateApp.TypeColorObj(prop.Type), 0.3f), Text = RealEstateApp.TypeColorObj(prop.Type), FontSize = 11, Radius = Theme.RadiusSM, Height = Theme.BadgeHeight });
        BuildBadge(badgeBar.transform, $"{roi:N1}% ROI", Styles.BadgeSuccess);
        BuildBadge(badgeBar.transform, prop.RegionLabel.ToUpper(), Styles.BadgeMuted);
        BuildBadge(badgeBar.transform, $"{pb:N0}d payback", Styles.BadgeMuted);

        // ── MAIN AREA: fills from y=0 to 66px below top ──
        var mainArea = UI.Panel(parent, Color.clear, "DetailMain");
        var maRt = mainArea.GetComponent<RectTransform>();
        maRt.anchorMin = Vector2.zero;
        maRt.anchorMax = Vector2.one;
        maRt.offsetMin = new Vector2(0f, 0f);
        maRt.offsetMax = new Vector2(0f, -66f);

        // All variants render directly into mainArea (anchor-based, no ScrollContainer)
        if (prop.IsOwned && prop.HasApartments)
            RenderApartmentDetail(app, mainArea.transform, mgr, prop);
        else if (prop.IsOwned)
            RenderOwnedDetail(app, mainArea.transform, mgr, prop);
        else
            RenderUnownedDetail(app, mainArea.transform, mgr, prop);
    }

    private static void BuildBadge(Transform parent, string label, BadgeStyle style)
    {
        var badge = UI.Badge(parent, label, style);
        var le = badge.AddComponent<LayoutElement>();
        le.flexibleWidth = 1;
        le.flexibleHeight = 0;
    }

    // ═══════════════ UNOWNED ═══════════════

    private static void RenderUnownedDetail(RealEstateApp app, Transform parent, InvestmentManager mgr, PropertyData prop)
    {
        float roi = prop.PurchasePrice > 0 ? (prop.DailyIncome * 30f) / prop.PurchasePrice * 100f : 0;
        float pbDays = prop.DailyIncome > 0 ? prop.PurchasePrice / prop.DailyIncome : 0;
        bool canAfford = app._cachedBalance >= prop.PurchasePrice;

        var container = Layout.FluidContainer(parent, 12f, 8f);

        // Hero price card
        var heroCard = Layout.Card(container.transform, Styles.CardDark, 80);
        UI.Text(heroCard.transform, "INVESTMENT OPPORTUNITY", new TextStyle(Styles.Label) { Align = TextAnchor.MiddleCenter });
        UI.Text(heroCard.transform, $"${prop.PurchasePrice:N0}", new TextStyle(Styles.Value) { FontSize = Theme.FontH1, Color = Theme.Gold, Align = TextAnchor.MiddleCenter, Shadow = true });

        // 2x2 metrics grid
        var row1 = Layout.Row(container.transform, 64, 8f);
        Layout.StatCard(row1.transform, "Daily Income", $"${prop.DailyIncome:N0}", Theme.Success, 6);
        Layout.StatCard(row1.transform, "Monthly ROI", $"{roi:N1}%", Theme.Success, 6);

        var row2 = Layout.Row(container.transform, 64, 8f);
        Layout.StatCard(row2.transform, "Payback", $"{pbDays:N0} days", Theme.TextPrimary, 6);
        Layout.StatCard(row2.transform, prop.HasApartments ? "Apartments" : "Type",
            prop.HasApartments ? $"{prop.ApartmentCount} units" : prop.TypeLabel,
            prop.HasApartments ? Theme.Primary : RealEstateApp.TypeColorObj(prop.Type), 6);

        Layout.Spacer(container.transform, 8);

        // Big invest CTA
        RealEstateApp.FlexBtn(container.transform,
            canAfford ? $"INVEST  --  ${prop.PurchasePrice:N0}" : "INSUFFICIENT FUNDS",
            canAfford
                ? new BtnStyle(Styles.BtnSuccess) { Height = 54f, Shadow = true }
                : new BtnStyle(Styles.BtnGhost) { Height = 54f },
            () =>
            {
                if (!canAfford) { Toast.Error("Not enough funds!"); Sound.Error(); return; }
                if (mgr.TryPurchase(prop)) { Toast.Success($"Purchased {prop.Name}!"); Sound.CashRegister(); }
                else { Toast.Error("Purchase failed!"); Sound.Error(); }
                app.RefreshUI();
            });

        UI.Text(container.transform, $"Bank: ${app._cachedBalance:N0}",
            new TextStyle(Styles.BodySm) { Color = canAfford ? Theme.Success : Theme.Danger, Align = TextAnchor.MiddleCenter });
    }

    // ═══════════════ OWNED (NON-APARTMENT) ═══════════════

    private static void RenderOwnedDetail(RealEstateApp app, Transform parent, InvestmentManager mgr, PropertyData prop)
    {
        float pnl = prop.CurrentValue - prop.PurchasePrice;
        string pnlSign = pnl >= 0 ? "+" : "";

        var (sidebar, main) = Layout.SidebarLayout(parent, 0.40f, 8f);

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
        catch (Exception ex) { Melon<RealEstateModMain>.Logger.Warning($"[SV-UI] {ex.Message}"); }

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
        UI.Text(condCard.transform, $"{prop.Condition:N0}%", new TextStyle(Styles.Value) { FontSize = Theme.FontH2, Color = RealEstateApp.CondColor(prop.Condition) });
        UI.ProgressBar(condCard.transform, prop.Condition / 100f, RealEstateApp.CondColor(prop.Condition), Theme.Bg3, 10f);
        string condLabel = prop.Condition > 80 ? "Excellent" : prop.Condition > 50 ? "Good" : prop.Condition > 25 ? "Fair" : "Critical";
        UI.Text(condCard.transform, condLabel, new TextStyle(Styles.Caption) { Color = RealEstateApp.CondColor(prop.Condition) });

        Layout.Spacer(main.transform, 4);

        // Repair button
        if (prop.Condition < 95f)
        {
            float repCost = Math.Max(50f, (float)(Math.Round((100f - prop.Condition) * prop.RepairCostPerPoint / 50) * 50));
            float rc = repCost;
            RealEstateApp.FlexBtn(main.transform, $"REPAIR  --  ${repCost:N0}", Styles.BtnPrimary, () =>
            {
                if (!mgr.TryRepair(prop)) { Toast.Error("Not enough funds!"); Sound.Error(); }
                else { Toast.Success($"Repaired for ${rc:N0}!"); Sound.Success(); }
                app.RefreshUI();
            });
        }

        // Upgrade button
        if (prop.UpgradeLevel < 3)
        {
            RealEstateApp.FlexBtn(main.transform, $"UPGRADE  --  ${prop.UpgradeCost:N0}",
                new BtnStyle(Styles.BtnOutline) { Bg = Theme.Mix(Theme.Bg1, Theme.Gold, 0.10f), Text = Theme.Gold, Border = Theme.Gold },
                () =>
                {
                    if (!mgr.TryUpgrade(prop)) { Toast.Error("Not enough funds!"); Sound.Error(); }
                    else { Toast.Success("Upgraded!"); Sound.CashRegister(); }
                    app.RefreshUI();
                });
        }

        // Sell button
        float sellPrice = (float)(Math.Round(prop.CurrentValue * 0.95f / 50) * 50);
        float sp = sellPrice;
        RealEstateApp.FlexBtn(main.transform, $"SELL  --  ${sellPrice:N0}  (5% fee)", Styles.BtnOutlineDanger, () =>
        {
            Modal.Confirm("Sell Property", $"Sell {prop.Name} for ${sp:N0}?\n5% broker fee applied.", () =>
            {
                if (mgr.TrySell(prop)) { Toast.Success($"Sold for ${sp:N0}!"); Sound.CashRegister(); app.Navigate(RealEstateApp.Screen.Dashboard); }
                else { Toast.Error("Sale failed!"); Sound.Error(); }
                app.RefreshUI();
            });
        });
    }

    // ═══════════════ OWNED APARTMENT ═══════════════

    private static void RenderApartmentDetail(RealEstateApp app, Transform parent, InvestmentManager mgr, PropertyData prop)
    {
        var (sidebar, main) = Layout.SidebarLayout(parent, 0.35f);

        // ── SIDEBAR: Property stats ──
        float pnl = prop.CurrentValue - prop.PurchasePrice;
        UI.Text(sidebar.transform, "MARKET VALUE", Styles.Label);
        UI.Text(sidebar.transform, $"${prop.CurrentValue:N0}", new TextStyle(Styles.ValueSm) { Color = pnl >= 0 ? Theme.Success : Theme.Danger });

        Layout.Divider(sidebar.transform);

        List<ApartmentData>? apts = null;
        int occupied = 0; float totalRent = 0;
        try
        {
            apts = app.TenantMgr?.GetApartments(prop.Id);
            if (apts != null)
            {
                occupied = apts.Count(a => a.IsOccupied);
                totalRent = apts.Where(a => a.IsOccupied).Sum(a => a.EffectiveRent) * prop.IncomeMultiplier;
            }
        }
        catch (Exception ex) { Melon<RealEstateModMain>.Logger.Warning($"[SV-UI] {ex.Message}"); }

        UI.Text(sidebar.transform, "APARTMENTS", Styles.Label);
        UI.Text(sidebar.transform, $"{prop.ApartmentCount} units", new TextStyle(Styles.Body) { FontWeight = FontStyle.Bold, Color = Theme.Primary });
        UI.Text(sidebar.transform, $"{occupied}/{prop.ApartmentCount} occupied", Styles.TextSuccess);

        Layout.Divider(sidebar.transform);

        UI.Text(sidebar.transform, "RENT INCOME", Styles.Label);
        UI.Text(sidebar.transform, $"${totalRent:N0}/day", Styles.Money);

        Layout.Divider(sidebar.transform);

        var upgRow = Layout.Row(sidebar.transform, 22);
        UI.Text(upgRow.transform, "Upgrade", Styles.Label);
        string upgStr = prop.UpgradeLevel >= 3 ? "MAX" : $"Lv {prop.UpgradeLevel}/3";
        UI.Text(upgRow.transform, upgStr, new TextStyle(Styles.ValueSm) { Color = prop.UpgradeLevel >= 3 ? Theme.Gold : Theme.TextPrimary, Align = TextAnchor.MiddleRight });

        Layout.Divider(sidebar.transform);

        UI.Text(sidebar.transform, "CONDITION", Styles.Label);
        UI.Text(sidebar.transform, $"{prop.Condition:N0}%", new TextStyle(Styles.ValueSm) { Color = RealEstateApp.CondColor(prop.Condition) });
        UI.ProgressBar(sidebar.transform, prop.Condition / 100f, RealEstateApp.CondColor(prop.Condition), Theme.Bg3, 8f);

        Layout.Spacer(sidebar.transform, 6);

        // Repair button
        if (prop.Condition < 95f)
        {
            float repCost = Math.Max(50f, (float)(Math.Round((100f - prop.Condition) * prop.RepairCostPerPoint / 50) * 50));
            float rc = repCost;
            RealEstateApp.FlexBtn(sidebar.transform, $"CALL HPS  --  ${repCost:N0}", Styles.BtnPrimary, () =>
            {
                if (!mgr.TryRepair(prop)) { Toast.Error("Not enough funds!"); Sound.Error(); }
                else { Toast.Success($"Repaired for ${rc:N0}!"); Sound.Success(); }
                app.RefreshUI();
            });
        }

        // Upgrade button
        if (prop.UpgradeLevel < 3)
        {
            RealEstateApp.FlexBtn(sidebar.transform, $"UPGRADE  --  ${prop.UpgradeCost:N0}",
                new BtnStyle(Styles.BtnOutline) { Bg = Theme.Mix(Theme.Bg1, Theme.Gold, 0.10f), Text = Theme.Gold, Border = Theme.Gold },
                () =>
                {
                    if (!mgr.TryUpgrade(prop)) { Toast.Error("Not enough funds!"); Sound.Error(); }
                    else { Toast.Success("Upgraded! Rent +15%"); Sound.CashRegister(); }
                    app.RefreshUI();
                });
        }

        // Sell button
        float sellPrice = (float)(Math.Round(prop.CurrentValue * 0.95f / 50) * 50);
        float sp = sellPrice;
        RealEstateApp.FlexBtn(sidebar.transform, $"SELL  --  ${sellPrice:N0}", Styles.BtnOutlineDanger, () =>
        {
            Modal.Confirm("Sell Property", $"Sell {prop.Name} for ${sp:N0}?\n5% broker fee applied.", () =>
            {
                if (mgr.TrySell(prop)) { Toast.Success($"Sold for ${sp:N0}!"); Sound.CashRegister(); app.Navigate(RealEstateApp.Screen.Dashboard); }
                else { Toast.Error("Sale failed!"); Sound.Error(); }
                app.RefreshUI();
            });
        });

        // ── MAIN: Apartment slots ──
        var scroll = Layout.ScrollContainer(main.transform, 3f);

        var slotHdr = UI.SizedPanel(scroll.transform, Theme.Alpha(Theme.Primary, 0.15f), 24f, "SlotHdr");
        slotHdr.AddComponent<LayoutElement>().flexibleWidth = 1;
        UI.Text(slotHdr.transform, "UNIT SLOTS", Theme.FontSM, FontStyle.Bold, TextAnchor.MiddleCenter, color: Theme.Primary);

        if (apts != null)
        {
            foreach (var apt in apts.OrderBy(a => a.UnitNumber))
            {
                try { BuildApartmentSlot(app, scroll.transform, apt, mgr, prop); }
                catch (Exception ex) { Melon<RealEstateModMain>.Logger.Warning($"[SV-UI] Slot U{apt.UnitNumber}: {ex.Message}"); }
            }
        }
    }

    // ═══════════════ APARTMENT SLOT ═══════════════

    private static void BuildApartmentSlot(RealEstateApp app, Transform parent, ApartmentData apt, InvestmentManager mgr, PropertyData prop)
    {
        if (apt.IsOccupied && apt.Tenant != null)
        {
            BuildOccupiedSlot(app, parent, apt, mgr, prop);
        }
        else
        {
            var campaign = app.TenantMgr?.ActiveCampaigns?.FirstOrDefault(c => c.ApartmentId == apt.Id);
            if (campaign != null && campaign.IsComplete && campaign.ApplicantNpcNames.Count > 0)
                BuildApplicantSlot(app, parent, apt, campaign);
            else if (campaign != null && !campaign.IsComplete)
                BuildSearchingSlot(parent, apt, campaign);
            else
                BuildVacantSlot(app, parent, apt);
        }
    }

    private static void BuildOccupiedSlot(RealEstateApp app, Transform parent, ApartmentData apt, InvestmentManager mgr, PropertyData prop)
    {
        float slotH = apt.ActiveEvents.Count > 0 ? 55f : 48f;
        var slot = UI.SizedPanel(parent, Theme.Bg2, slotH, $"Slot{apt.UnitNumber}");
        Effects.ApplyRounded(slot, Theme.Bg2, Theme.RadiusSM);
        slot.AddComponent<LayoutElement>().flexibleWidth = 1;

        float h = apt.HappinessComputed;
        UI.AccentBar(slot.transform, RealEstateApp.HappyColor(h), 0.02f);

        // Unit number
        var uTxt = UIFactory.Text($"U{apt.UnitNumber}", $"U{apt.UnitNumber}", slot.transform, 10, TextAnchor.MiddleCenter, FontStyle.Bold);
        uTxt.color = Theme.Primary;
        var urt = uTxt.GetComponent<RectTransform>();
        urt.anchorMin = new Vector2(0.03f, 0.5f); urt.anchorMax = new Vector2(0.12f, 1f);
        urt.offsetMin = urt.offsetMax = Vector2.zero;

        // Tenant name
        var nTxt = UIFactory.Text($"TN{apt.UnitNumber}", apt.Tenant!.NpcFullName, slot.transform, 12, TextAnchor.MiddleLeft, FontStyle.Bold);
        nTxt.color = Color.white;
        var nrt = nTxt.GetComponent<RectTransform>();
        nrt.anchorMin = new Vector2(0.14f, 0.50f); nrt.anchorMax = new Vector2(0.65f, 0.95f);
        nrt.offsetMin = nrt.offsetMax = Vector2.zero;

        // Happiness
        string hCol = h > 60 ? "0DD286" : h > 30 ? "E6A040" : "E64050";
        var hTxt = UIFactory.Text($"TH{apt.UnitNumber}", $"<color=#{hCol}>{h:N0}%</color>", slot.transform, 10, TextAnchor.MiddleLeft, FontStyle.Normal);
        var hrt = hTxt.GetComponent<RectTransform>();
        hrt.anchorMin = new Vector2(0.14f, 0.05f); hrt.anchorMax = new Vector2(0.50f, 0.50f);
        hrt.offsetMin = hrt.offsetMax = Vector2.zero;

        // Rent
        float displayRent = apt.EffectiveRent * prop.IncomeMultiplier;
        var rTxt = UIFactory.Text($"TR{apt.UnitNumber}", $"<color=#0DD286>${displayRent:N0}</color>", slot.transform, 12, TextAnchor.MiddleRight, FontStyle.Bold);
        var rrt = rTxt.GetComponent<RectTransform>();
        rrt.anchorMin = new Vector2(0.65f, 0.50f); rrt.anchorMax = new Vector2(0.98f, 0.95f);
        rrt.offsetMin = rrt.offsetMax = Vector2.zero;

        // Event indicator + Evict button row (bottom half of slot)
        if (apt.ActiveEvents.Count > 0)
        {
            var evBtn = UIFactory.Panel($"EvBtn{apt.UnitNumber}", slot.transform, Theme.Darken(Theme.Danger, 0.4f));
            Effects.ApplyRounded(evBtn, Theme.Darken(Theme.Danger, 0.4f), Theme.RadiusSM);
            var ebr = evBtn.GetComponent<RectTransform>();
            ebr.anchorMin = new Vector2(0.40f, 0.08f); ebr.anchorMax = new Vector2(0.74f, 0.45f);
            ebr.offsetMin = ebr.offsetMax = Vector2.zero;
            var ebtxt = UIFactory.Text($"EBT{apt.UnitNumber}", $"{apt.ActiveEvents.Count} EVENT(S)", evBtn.transform, 9, TextAnchor.MiddleCenter, FontStyle.Bold);
            ebtxt.color = Theme.Danger;
            var ebrt = ebtxt.GetComponent<RectTransform>();
            ebrt.anchorMin = Vector2.zero; ebrt.anchorMax = Vector2.one; ebrt.offsetMin = ebrt.offsetMax = Vector2.zero;
        }

        // Evict button (bottom-right corner of slot)
        {
            var evictBtn = UIFactory.Panel($"Evict{apt.UnitNumber}", slot.transform, Theme.Darken(Theme.Danger, 0.55f));
            Effects.ApplyRounded(evictBtn, Theme.Darken(Theme.Danger, 0.55f), Theme.RadiusSM);
            var evrt = evictBtn.GetComponent<RectTransform>();
            evrt.anchorMin = new Vector2(0.76f, 0.08f); evrt.anchorMax = new Vector2(0.98f, 0.45f);
            evrt.offsetMin = evrt.offsetMax = Vector2.zero;
            var evtxt = UIFactory.Text($"EvT{apt.UnitNumber}", "EVICT", evictBtn.transform, 8, TextAnchor.MiddleCenter, FontStyle.Bold);
            evtxt.color = Theme.Danger;
            var evtrt = evtxt.GetComponent<RectTransform>();
            evtrt.anchorMin = Vector2.zero; evtrt.anchorMax = Vector2.one; evtrt.offsetMin = evtrt.offsetMax = Vector2.zero;

            var capturedApt = apt;
            var btn = evictBtn.AddComponent<Button>();
            btn.onClick.AddListener((UnityAction)(() =>
            {
                Modal.Confirm("Evict Tenant",
                    $"Evict {capturedApt.Tenant?.NpcFullName ?? "tenant"} from Unit #{capturedApt.UnitNumber}?",
                    () =>
                    {
                        bool ok = false;
                        try { ok = app.TenantMgr?.TryEvictTenant(capturedApt) ?? false; }
                        catch (Exception ex2) { Melon<RealEstateModMain>.Logger.Warning($"[TRM-UI] Evict: {ex2.Message}"); }
                        if (ok) { Sound.Success(); Toast.Info("Tenant evicted."); }
                        else { Sound.Error(); Toast.Error("Eviction failed!"); }
                        app.RefreshUI();
                    });
            }));
        }

        // Below: expanded event list
        if (apt.ActiveEvents.Count > 0)
        {
            foreach (var evt in apt.ActiveEvents)
            {
                var evtSlot = UI.SizedPanel(parent, Theme.Darken(Theme.Danger, 0.7f), 36f, $"Evt_{apt.UnitNumber}_{evt.Type}");
                Effects.ApplyRounded(evtSlot, Theme.Darken(Theme.Danger, 0.7f), Theme.RadiusSM);
                evtSlot.AddComponent<LayoutElement>().flexibleWidth = 1;

                var evNameTxt = UIFactory.Text($"EN", $"  {TenantManager.EventName(evt.Type)}", evtSlot.transform, 12, TextAnchor.MiddleLeft, FontStyle.Bold);
                evNameTxt.color = Theme.Danger;
                var enrt = evNameTxt.GetComponent<RectTransform>();
                enrt.anchorMin = new Vector2(0.04f, 0f); enrt.anchorMax = new Vector2(0.45f, 1f);
                enrt.offsetMin = enrt.offsetMax = Vector2.zero;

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
                var stTxt = UIFactory.Text($"ES", statusTxt, evtSlot.transform, 10, TextAnchor.MiddleCenter, FontStyle.Normal);
                stTxt.color = statusCol;
                var strt = stTxt.GetComponent<RectTransform>();
                strt.anchorMin = new Vector2(0.45f, 0f); strt.anchorMax = new Vector2(0.70f, 1f);
                strt.offsetMin = strt.offsetMax = Vector2.zero;

                if (!evt.IsBeingRepaired)
                {
                    var hpsBtn = UIFactory.Panel($"HPS", evtSlot.transform, Theme.Info);
                    Effects.ApplyRounded(hpsBtn, Theme.Info, Theme.RadiusSM);
                    var hbr = hpsBtn.GetComponent<RectTransform>();
                    hbr.anchorMin = new Vector2(0.72f, 0.08f); hbr.anchorMax = new Vector2(0.98f, 0.92f);
                    hbr.offsetMin = hbr.offsetMax = Vector2.zero;

                    var htxt = UIFactory.Text($"HPT", $"CALL HPS\n${evt.RepairCost:N0}", hpsBtn.transform, 9, TextAnchor.MiddleCenter, FontStyle.Bold);
                    htxt.color = Color.white;
                    var hprt = htxt.GetComponent<RectTransform>();
                    hprt.anchorMin = Vector2.zero; hprt.anchorMax = Vector2.one; hprt.offsetMin = hprt.offsetMax = Vector2.zero;

                    var capturedApt = apt;
                    var capturedEvt = evt;
                    var b = hpsBtn.AddComponent<Button>();
                    b.onClick.AddListener((UnityAction)(() =>
                    {
                        bool ok = false;
                        try { ok = app.TenantMgr?.TryDispatchRepair(capturedApt, capturedEvt, fromBudget: false) ?? false; }
                        catch (Exception ex2) { Melon<RealEstateModMain>.Logger.Warning($"[SV-UI] {ex2.Message}"); }
                        if (ok) { Sound.Success(); Toast.Success($"HPS dispatched to U{capturedApt.UnitNumber}!"); }
                        else { Sound.Error(); Toast.Error("Not enough funds!"); }
                        app.RefreshUI();
                    }));
                }
                else
                {
                    var repTxt = UIFactory.Text($"Rep", "HPS", evtSlot.transform, 9, TextAnchor.MiddleCenter, FontStyle.Bold);
                    repTxt.color = Theme.Info;
                    var rrt2 = repTxt.GetComponent<RectTransform>();
                    rrt2.anchorMin = new Vector2(0.72f, 0f); rrt2.anchorMax = new Vector2(0.98f, 1f);
                    rrt2.offsetMin = rrt2.offsetMax = Vector2.zero;
                }
            }
        }
    }

    private static void BuildApplicantSlot(RealEstateApp app, Transform parent, ApartmentData apt, AdCampaignData campaign)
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
            var atxt = UIFactory.Text($"AccN{apt.UnitNumber}_{i}", $"  {npcName}", accBtn.transform, 11, TextAnchor.MiddleCenter, FontStyle.Bold);
            atxt.color = Theme.Success;
            var atrt = atxt.GetComponent<RectTransform>();
            atrt.anchorMin = Vector2.zero; atrt.anchorMax = Vector2.one; atrt.offsetMin = atrt.offsetMax = Vector2.zero;

            var capturedApt = apt;
            var capturedName = npcName;
            var b = accBtn.AddComponent<Button>();
            b.onClick.AddListener((UnityAction)(() =>
            {
                bool ok = false;
                try { ok = app.TenantMgr?.TryAcceptTenant(capturedApt, capturedName) ?? false; }
                catch (Exception ex) { Melon<RealEstateModMain>.Logger.Warning($"[SV-UI] {ex.Message}"); }
                if (ok) { Sound.Success(); Toast.Success($"{capturedName} moved in!"); }
                else { Sound.Error(); Toast.Error("Failed to accept tenant."); }
                app.RefreshUI();
            }));
            i++;
        }
    }

    private static void BuildSearchingSlot(Transform parent, ApartmentData apt, AdCampaignData campaign)
    {
        var slot = UI.SizedPanel(parent, Theme.Bg2, 34f, $"Slot{apt.UnitNumber}");
        Effects.ApplyRounded(slot, Theme.Bg2, Theme.RadiusSM);
        slot.AddComponent<LayoutElement>().flexibleWidth = 1;

        var uTxt = UIFactory.Text($"U{apt.UnitNumber}", $"U{apt.UnitNumber}", slot.transform, 10, TextAnchor.MiddleCenter, FontStyle.Bold);
        uTxt.color = Theme.Primary;
        var urt = uTxt.GetComponent<RectTransform>();
        urt.anchorMin = new Vector2(0f, 0f); urt.anchorMax = new Vector2(0.12f, 1f);
        urt.offsetMin = urt.offsetMax = Vector2.zero;

        var stxt = UIFactory.Text($"Srch{apt.UnitNumber}", $"VACANT -- Searching {campaign.DaysRemaining}d...", slot.transform, 11, TextAnchor.MiddleLeft, FontStyle.Italic);
        stxt.color = Theme.Gold;
        var srt = stxt.GetComponent<RectTransform>();
        srt.anchorMin = new Vector2(0.14f, 0f); srt.anchorMax = new Vector2(0.98f, 1f);
        srt.offsetMin = srt.offsetMax = Vector2.zero;
    }

    private static void BuildVacantSlot(RealEstateApp app, Transform parent, ApartmentData apt)
    {
        var slot = UI.SizedPanel(parent, Theme.Bg2, 34f, $"Slot{apt.UnitNumber}");
        Effects.ApplyRounded(slot, Theme.Bg2, Theme.RadiusSM);
        slot.AddComponent<LayoutElement>().flexibleWidth = 1;

        var uTxt = UIFactory.Text($"U{apt.UnitNumber}", $"U{apt.UnitNumber}", slot.transform, 10, TextAnchor.MiddleCenter, FontStyle.Bold);
        uTxt.color = Theme.Primary;
        var urt = uTxt.GetComponent<RectTransform>();
        urt.anchorMin = new Vector2(0f, 0f); urt.anchorMax = new Vector2(0.12f, 1f);
        urt.offsetMin = urt.offsetMax = Vector2.zero;

        var vtxt = UIFactory.Text($"Vac{apt.UnitNumber}", "VACANT", slot.transform, 11, TextAnchor.MiddleLeft, FontStyle.Italic);
        vtxt.color = Theme.TextMuted;
        var vrt = vtxt.GetComponent<RectTransform>();
        vrt.anchorMin = new Vector2(0.14f, 0f); vrt.anchorMax = new Vector2(0.55f, 1f);
        vrt.offsetMin = vrt.offsetMax = Vector2.zero;

        var adBtn = UIFactory.Panel($"Ad{apt.UnitNumber}", slot.transform, Theme.Darken(Theme.Success, 0.5f));
        Effects.ApplyRounded(adBtn, Theme.Darken(Theme.Success, 0.5f), Theme.RadiusSM);
        var abr = adBtn.GetComponent<RectTransform>();
        abr.anchorMin = new Vector2(0.55f, 0.1f); abr.anchorMax = new Vector2(0.98f, 0.9f);
        abr.offsetMin = abr.offsetMax = Vector2.zero;
        var adtxt = UIFactory.Text($"AdT{apt.UnitNumber}", "ADVERTISE $500", adBtn.transform, 10, TextAnchor.MiddleCenter, FontStyle.Bold);
        adtxt.color = Theme.Success;
        var adrt = adtxt.GetComponent<RectTransform>();
        adrt.anchorMin = Vector2.zero; adrt.anchorMax = Vector2.one; adrt.offsetMin = adrt.offsetMax = Vector2.zero;

        var capturedApt = apt;
        var b = adBtn.AddComponent<Button>();
        b.onClick.AddListener((UnityAction)(() =>
        {
            bool ok = false;
            try { ok = app.TenantMgr?.TryStartCampaign(capturedApt, 500f) ?? false; }
            catch (Exception ex) { Melon<RealEstateModMain>.Logger.Warning($"[SV-UI] {ex.Message}"); }
            if (ok) { Sound.CashRegister(); Toast.Info("Advertising for tenants... (-$500)"); }
            else { Sound.Error(); Toast.Error("Not enough funds! ($500 required)"); }
            app.RefreshUI();
        }));
    }
}
