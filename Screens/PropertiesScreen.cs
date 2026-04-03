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

public static class PropertiesScreen
{
    public static void Render(RealEstateApp app, Transform parent, InvestmentManager mgr)
    {
        // ── REGION FILTER — anchored at top, 36px ──
        var filterBar = UI.Panel(parent, Color.clear, "FilterBar");
        var fbRt = filterBar.GetComponent<RectTransform>();
        fbRt.anchorMin = new Vector2(0f, 1f);
        fbRt.anchorMax = new Vector2(1f, 1f);
        fbRt.pivot = new Vector2(0.5f, 1f);
        fbRt.sizeDelta = new Vector2(0f, 36f);
        fbRt.offsetMin = new Vector2(12f, fbRt.offsetMin.y);
        fbRt.offsetMax = new Vector2(-12f, fbRt.offsetMax.y);
        var fbVlg = filterBar.AddComponent<VerticalLayoutGroup>();
        fbVlg.childControlWidth = true; fbVlg.childControlHeight = true;
        fbVlg.childForceExpandWidth = true; fbVlg.childForceExpandHeight = true;

        string[] regionLabels = new[] { "All", "Docks", "Downtown", "Suburbia", "Northtown", "Uptown", "Westville" };
        int activeRegionIdx = app._selectedRegion.HasValue
            ? Array.IndexOf(RealEstateApp.AllRegions, app._selectedRegion.Value) + 1
            : 0;

        FormControls.ButtonGroup(filterBar.transform, regionLabels, activeRegionIdx, idx =>
        {
            app._selectedRegion = idx == 0 ? null : RealEstateApp.AllRegions[idx - 1];
            app._propertySortMode = RealEstateApp.PropertySortMode.Default;
            app.RefreshUI();
        }, 28f);

        // ── DataList container — fills from below filter bar to bottom ──
        var listArea = UI.Panel(parent, Color.clear, "ListArea");
        var laRt = listArea.GetComponent<RectTransform>();
        laRt.anchorMin = Vector2.zero;
        laRt.anchorMax = new Vector2(1f, 1f);
        laRt.offsetMin = new Vector2(8f, 4f);
        laRt.offsetMax = new Vector2(-8f, -40f); // below filter bar

        // ── Get filtered properties ──
        List<PropertyData> props;
        if (app._selectedRegion.HasValue)
            props = mgr.GetPropertiesByRegion(app._selectedRegion.Value);
        else
            props = mgr.Properties;

        // ── Sort ──
        var sorted = app._propertySortMode switch
        {
            RealEstateApp.PropertySortMode.Price => props.OrderByDescending(p => p.IsOwned ? p.CurrentValue : p.PurchasePrice).ToList(),
            RealEstateApp.PropertySortMode.Income => props.OrderByDescending(p => p.EffectiveDailyIncome).ToList(),
            RealEstateApp.PropertySortMode.ROI => props.OrderByDescending(p => p.PurchasePrice > 0 ? p.DailyIncome / p.PurchasePrice : 0).ToList(),
            RealEstateApp.PropertySortMode.Condition => props.Where(p => p.IsOwned).OrderBy(p => p.Condition).Concat(props.Where(p => !p.IsOwned)).ToList(),
            _ => props.ToList()
        };

        // ── SORT BAR + DATA LIST ──
        var list = DataList.Create(listArea.transform, new DataListConfig
        {
            ItemHeight = 88f,
            Spacing = 4f,
            SortLabels = new[] { "DEFAULT", "PRICE", "INCOME", "ROI", "COND" },
            ActiveSortIndex = (int)app._propertySortMode,
            OnSortChanged = idx => { app._propertySortMode = (RealEstateApp.PropertySortMode)idx; app.RefreshUI(); },
            EmptyMessage = "No properties found."
        });

        if (sorted.Count == 0)
        {
            list.ShowEmpty();
            return;
        }

        foreach (var prop in sorted)
        {
            Color accent = RealEstateApp.TypeColorObj(prop.Type);
            var capturedProp = prop;
            var item = list.AddItem(accent, () => app.Navigate(RealEstateApp.Screen.PropertyDetail, capturedProp));

            // ── Name ──
            Color nameCol = prop.IsOwned ? Theme.Success : Theme.TextPrimary;
            var nameTxt = UIFactory.Text("N", prop.Name, item.transform, 14, TextAnchor.MiddleLeft, FontStyle.Bold);
            nameTxt.color = nameCol;
            if (prop.IsOwned) Effects.AddShadow(nameTxt.gameObject);
            var nrt = nameTxt.GetComponent<RectTransform>();
            nrt.anchorMin = new Vector2(0.04f, 0.60f);
            nrt.anchorMax = new Vector2(0.55f, 0.95f);
            nrt.offsetMin = nrt.offsetMax = Vector2.zero;

            // ── Type badge ──
            string typeLabel = prop.TypeLabel;
            if (prop.HasApartments) typeLabel += $" (x{prop.ApartmentCount})";
            var typeTxt = UIFactory.Text("T", typeLabel, item.transform, 11, TextAnchor.MiddleLeft, FontStyle.Normal);
            typeTxt.color = RealEstateApp.TypeColorObj(prop.Type);
            var trt = typeTxt.GetComponent<RectTransform>();
            trt.anchorMin = new Vector2(0.04f, 0.35f);
            trt.anchorMax = new Vector2(0.40f, 0.60f);
            trt.offsetMin = trt.offsetMax = Vector2.zero;

            // ── Price / Value ──
            if (prop.IsOwned)
            {
                var valTxt = UIFactory.Text("V", $"${prop.CurrentValue:N0}", item.transform, 13, TextAnchor.MiddleLeft, FontStyle.Bold);
                valTxt.color = Theme.Gold;
                var vrt = valTxt.GetComponent<RectTransform>();
                vrt.anchorMin = new Vector2(0.04f, 0.06f);
                vrt.anchorMax = new Vector2(0.40f, 0.35f);
                vrt.offsetMin = vrt.offsetMax = Vector2.zero;

                // Income
                string incLabel = prop.HasApartments ? "RENT" : $"${prop.EffectiveDailyIncome:N0}/d";
                Color incColor = prop.HasApartments ? new Color(0.42f, 0.70f, 0.93f) : Theme.Success;
                var incTxt = UIFactory.Text("I", incLabel, item.transform, 13, TextAnchor.MiddleRight, FontStyle.Bold);
                incTxt.color = incColor;
                var irt = incTxt.GetComponent<RectTransform>();
                irt.anchorMin = new Vector2(0.55f, 0.55f);
                irt.anchorMax = new Vector2(0.96f, 0.80f);
                irt.offsetMin = irt.offsetMax = Vector2.zero;

                // Condition bar
                var condBg = UIFactory.Panel("CB", item.transform, new Color(0.2f, 0.2f, 0.25f));
                Effects.ApplyRounded(condBg, new Color(0.2f, 0.2f, 0.25f), Theme.RadiusSM);
                var cbr = condBg.GetComponent<RectTransform>();
                cbr.anchorMin = new Vector2(0.55f, 0.12f);
                cbr.anchorMax = new Vector2(0.86f, 0.32f);
                cbr.offsetMin = cbr.offsetMax = Vector2.zero;

                var condFill = UIFactory.Panel("CF", condBg.transform, RealEstateApp.CondColor(prop.Condition));
                Effects.ApplyRounded(condFill, RealEstateApp.CondColor(prop.Condition), Theme.RadiusSM);
                var cfr = condFill.GetComponent<RectTransform>();
                cfr.anchorMin = Vector2.zero;
                cfr.anchorMax = new Vector2(prop.Condition / 100f, 1);
                cfr.offsetMin = cfr.offsetMax = Vector2.zero;

                var pctTxt = UIFactory.Text("CP", $"{prop.Condition:N0}%", item.transform, 10, TextAnchor.MiddleRight, FontStyle.Normal);
                pctTxt.color = RealEstateApp.CondColor(prop.Condition);
                var prt = pctTxt.GetComponent<RectTransform>();
                prt.anchorMin = new Vector2(0.87f, 0.08f);
                prt.anchorMax = new Vector2(0.96f, 0.36f);
                prt.offsetMin = prt.offsetMax = Vector2.zero;

                // Owned badge
                var ownBadge = UI.Badge(item.transform, "OWNED", Styles.BadgeSuccess);
                var obr = ownBadge.GetComponent<RectTransform>();
                obr.anchorMin = new Vector2(0.55f, 0.35f);
                obr.anchorMax = new Vector2(0.72f, 0.55f);
                obr.offsetMin = obr.offsetMax = Vector2.zero;
            }
            else
            {
                // Price
                var priceTxt = UIFactory.Text("PR", $"${prop.PurchasePrice:N0}", item.transform, 14, TextAnchor.MiddleLeft, FontStyle.Bold);
                priceTxt.color = Theme.Gold;
                var prr = priceTxt.GetComponent<RectTransform>();
                prr.anchorMin = new Vector2(0.04f, 0.06f);
                prr.anchorMax = new Vector2(0.40f, 0.35f);
                prr.offsetMin = prr.offsetMax = Vector2.zero;

                // Daily hint
                var hintTxt = UIFactory.Text("H", $"${prop.DailyIncome:N0}/d", item.transform, 12, TextAnchor.MiddleRight, FontStyle.Normal);
                hintTxt.color = Theme.TextMuted;
                var hrt = hintTxt.GetComponent<RectTransform>();
                hrt.anchorMin = new Vector2(0.55f, 0.55f);
                hrt.anchorMax = new Vector2(0.96f, 0.80f);
                hrt.offsetMin = hrt.offsetMax = Vector2.zero;

                // Region badge
                var regBadge = UI.Badge(item.transform, prop.RegionLabel, Styles.BadgeMuted);
                var rbr = regBadge.GetComponent<RectTransform>();
                rbr.anchorMin = new Vector2(0.55f, 0.10f);
                rbr.anchorMax = new Vector2(0.80f, 0.38f);
                rbr.offsetMin = rbr.offsetMax = Vector2.zero;
            }
        }
    }
}
