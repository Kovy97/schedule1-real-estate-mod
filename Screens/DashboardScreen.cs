using System;
using System.Collections.Generic;
using System.Linq;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
using KowyxUI;

namespace RealEstateMod.Screens;

public static class DashboardScreen
{
    public static void Render(RealEstateApp app, Transform parent, InvestmentManager mgr)
    {
        float totalVal = mgr.GetTotalPortfolioValue();
        float totalInc = mgr.GetTotalDailyIncome();
        float rentInc = 0;
        try { rentInc = app.TenantMgr?.GetTotalRentIncome() ?? 0; }
        catch (Exception ex) { Melon<RealEstateModMain>.Logger.Warning($"[SV-UI] {ex.Message}"); }
        float combinedInc = totalInc + rentInc;
        int tenantCount = 0, warnCount = 0;
        try
        {
            tenantCount = app.TenantMgr?.GetTotalTenantCount() ?? 0;
            warnCount = app.TenantMgr?.GetWarningCount() ?? 0;
        }
        catch (Exception ex) { Melon<RealEstateModMain>.Logger.Warning($"[SV-UI] {ex.Message}"); }

        // ── STAT CARDS ROW ──
        var statsRow = Layout.Row(parent, 64, 8f);
        Layout.StatCard(statsRow.transform, "Portfolio Value", RealEstateApp.Fmt(totalVal), Theme.Success, 3);
        Layout.StatCard(statsRow.transform, "Daily Income", $"${combinedInc:N0}", Theme.Success, 3);
        Layout.StatCard(statsRow.transform, "Rent Income", $"${rentInc:N0}", Theme.Success, 3);
        Layout.StatCard(statsRow.transform, "Bank Balance", $"${app._cachedBalance:N0}", Theme.Gold, 3);

        Layout.Spacer(parent, 4);

        // ── PORTFOLIO SPARKLINE ──
        try
        {
            var allVals = new List<float>();
            foreach (var p in mgr.OwnedProperties)
            {
                if (mgr.ValueHistories.TryGetValue(p.Id, out var vh) && vh.HasData)
                {
                    var d = vh.GetAll();
                    while (allVals.Count < d.Count) allVals.Add(0);
                    for (int i = 0; i < d.Count; i++) allVals[i] += d[i];
                }
            }
            if (allVals.Count >= 2)
            {
                var sparkCard = Layout.Card(parent, Styles.CardDark, 80, "PORTFOLIO TREND");
                var spark = Sparkline.Create(sparkCard.transform, allVals, 280, 42);
                var sle = spark.gameObject.AddComponent<LayoutElement>();
                sle.preferredHeight = 42;
                sle.flexibleWidth = 1;
            }
        }
        catch (Exception ex) { Melon<RealEstateModMain>.Logger.Warning($"[SV-UI] Sparkline: {ex.Message}"); }

        // ── KEY METRICS + TOP EARNERS SIDE BY SIDE ──
        var row = Layout.Row(parent, 0, 8f);
        var leftCol = Layout.Col(row.transform, 6);
        var rightCol = Layout.Col(row.transform, 6);

        // Key Metrics card
        var mCard = Layout.Card(leftCol.transform, Styles.CardDefault, 0, "KEY METRICS");
        foreach (var (lbl, val, col) in new[]
        {
            ("Properties Owned", $"{mgr.TotalOwned}", Theme.Primary),
            ("Income/day", $"${combinedInc:N0}", combinedInc > 0 ? Theme.Success : Theme.TextMuted),
            ("Rent/day", $"${rentInc:N0}", rentInc > 0 ? Theme.Success : Theme.TextMuted),
            ("Collected Total", RealEstateApp.Fmt(mgr.TotalIncomeCollected), Theme.Success),
        })
        {
            var metricRow = Layout.Row(mCard.transform, 22);
            UI.Text(metricRow.transform, lbl, Styles.Label);
            UI.Text(metricRow.transform, val, new TextStyle(Styles.ValueSm) { Color = col, Align = TextAnchor.MiddleRight });
        }

        // Top Earners card
        if (mgr.TotalOwned > 0)
        {
            var topCard = Layout.Card(rightCol.transform, Styles.CardDefault, 0, "TOP EARNERS");
            var topProps = mgr.OwnedProperties.OrderByDescending(p => p.EffectiveDailyIncome).Take(3).ToList();
            if (topProps.Count == 0 || topProps.All(p => p.EffectiveDailyIncome <= 0))
            {
                // Show apartment buildings by rent if no passive earners
                var aptBuildings = mgr.OwnedProperties.Where(p => p.HasApartments).ToList();
                if (aptBuildings.Count > 0)
                {
                    foreach (var p in aptBuildings.Take(3))
                    {
                        float bldgRent = 0;
                        try
                        {
                            var apts = app.TenantMgr?.GetApartments(p.Id);
                            if (apts != null)
                                bldgRent = apts.Where(a => a.IsOccupied).Sum(a => a.EffectiveRent) * p.IncomeMultiplier;
                        }
                        catch { }
                        var eRow = Layout.Row(topCard.transform, 24);
                        UI.Text(eRow.transform, p.Name, new TextStyle(Styles.Body) { Color = RealEstateApp.TypeColorObj(p.Type) });
                        UI.Text(eRow.transform, $"${bldgRent:N0}/d", new TextStyle(Styles.Money) { Align = TextAnchor.MiddleRight });
                    }
                }
                else
                {
                    UI.Text(topCard.transform, "No properties yet", Styles.TextMuted);
                }
            }
            else
            {
                foreach (var p in topProps.Where(p => p.EffectiveDailyIncome > 0))
                {
                    var eRow = Layout.Row(topCard.transform, 24);
                    UI.Text(eRow.transform, p.Name, new TextStyle(Styles.Body) { Color = RealEstateApp.TypeColorObj(p.Type) });
                    UI.Text(eRow.transform, $"${p.EffectiveDailyIncome:N0}/d", new TextStyle(Styles.Money) { Align = TextAnchor.MiddleRight });
                }
            }
        }
        else
        {
            var emptyCard = Layout.Card(rightCol.transform, Styles.CardDefault, 0, "TOP EARNERS");
            UI.Text(emptyCard.transform, "No properties yet", Styles.TextMuted);
        }

        Layout.Spacer(parent, 4);

        // ── SMS TOGGLE ──
        FormControls.Toggle(parent, "SMS Notifications", mgr.SmsEnabled, val => { mgr.SmsEnabled = val; });
    }
}
