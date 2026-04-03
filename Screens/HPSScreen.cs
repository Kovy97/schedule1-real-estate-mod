using System;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
using KowyxUI;

namespace RealEstateMod.Screens;

public static class HPSScreen
{
    public static void Render(RealEstateApp app, Transform parent, InvestmentManager mgr)
    {
        var hps = app.HPS ?? new RepairServiceData();

        // ── SERVICE MODE ──
        var (_, modeContent) = Layout.Section(parent, "SERVICE MODE");

        FormControls.ButtonGroup(modeContent.transform,
            new[] { "MANUAL", "AUTOMATED" },
            hps.IsAutomated ? 1 : 0,
            idx =>
            {
                hps.IsAutomated = idx == 1;
                app.RefreshUI();
            }, 36f);

        UI.Text(modeContent.transform, hps.IsAutomated
                ? "HPS auto-dispatches repairs from your dedicated budget."
                : "You manually call HPS per repair. Cost is paid from your bank.",
            Styles.BodySm);

        // ── BUDGET (automated only) ──
        if (hps.IsAutomated)
        {
            Layout.Spacer(parent, 4);

            var (_, budgetContent) = Layout.Section(parent, "HPS BUDGET");

            Color budgetCol = hps.Budget > hps.LowBudgetThreshold ? Theme.Success
                : hps.Budget > 0 ? Theme.Gold : Theme.Danger;
            UI.Text(budgetContent.transform, $"${hps.Budget:N0}",
                new TextStyle(Styles.Value) { FontSize = Theme.FontXXL, Color = budgetCol });

            // Deposit row
            var depositRow = Layout.Row(budgetContent.transform, 34, 4f);
            foreach (var (lbl, amt) in new[] { ("+$500", 500f), ("+$1K", 1000f), ("+$5K", 5000f), ("+$10K", 10000f) })
            {
                float a = amt;
                RealEstateApp.FlexBtn(depositRow.transform, lbl, new BtnStyle(Styles.BtnOutlineSuccess) { Height = 30f }, () =>
                {
                    if (!mgr.TryTopUpHPSBudget(a)) { Toast.Error("Not enough funds!"); Sound.Error(); }
                    else Sound.CashRegister();
                    app.RefreshUI();
                });
            }

            // Withdraw row
            var withdrawRow = Layout.Row(budgetContent.transform, 34, 4f);
            foreach (var (lbl, amt) in new[] { ("-$500", 500f), ("-$1K", 1000f), ("-$5K", 5000f) })
            {
                float a = amt;
                RealEstateApp.FlexBtn(withdrawRow.transform, lbl, new BtnStyle(Styles.BtnOutlineDanger) { Height = 30f }, () =>
                {
                    if (!mgr.TryWithdrawHPSBudget(a)) { Toast.Error("Not enough budget!"); Sound.Error(); }
                    app.RefreshUI();
                });
            }

            Layout.Spacer(parent, 4);

            // ── THRESHOLD ──
            var (_, threshContent) = Layout.Section(parent, "AUTO-REPAIR THRESHOLD");

            UI.Text(threshContent.transform, $"Repair properties below: {hps.RepairThreshold:N0}%", Styles.BodySm);

            FormControls.ButtonGroup(threshContent.transform,
                new[] { "30%", "40%", "50%", "60%", "70%", "80%", "90%" },
                Array.IndexOf(new[] { 30, 40, 50, 60, 70, 80, 90 }, (int)hps.RepairThreshold),
                idx =>
                {
                    hps.RepairThreshold = new[] { 30, 40, 50, 60, 70, 80, 90 }[idx];
                    app.RefreshUI();
                }, 30f);

            Layout.Spacer(parent, 4);

            // ── AUTO-REPAIR APARTMENT EVENTS ──
            FormControls.Toggle(parent, "Auto-repair apartment events", hps.AutoRepairApartmentEvents, val =>
            {
                hps.AutoRepairApartmentEvents = val;
            });
            UI.Text(parent, "When enabled, HPS automatically dispatches repairs for apartment events from budget.",
                new TextStyle(Styles.Caption) { Color = Theme.TextMuted });
        }

        Layout.Spacer(parent, 8);

        // ── NOTIFICATIONS ──
        FormControls.Toggle(parent, "SMS Notifications", hps.NotificationsEnabled, val =>
        {
            hps.NotificationsEnabled = val;
        });

        Layout.Spacer(parent, 8);

        // ── SERVICE HISTORY ──
        var (_, statsContent) = Layout.Section(parent, "SERVICE HISTORY");
        var statsRow = Layout.Row(statsContent.transform, 22);
        UI.Text(statsRow.transform, "Total spent", Styles.Label);
        UI.Text(statsRow.transform, $"${hps.TotalSpent:N0}", new TextStyle(Styles.ValueSm) { Color = Theme.Gold, Align = TextAnchor.MiddleRight });
        var statsRow2 = Layout.Row(statsContent.transform, 22);
        UI.Text(statsRow2.transform, "Repairs done", Styles.Label);
        UI.Text(statsRow2.transform, $"{hps.TotalRepairsDone}", new TextStyle(Styles.ValueSm) { Color = Theme.Success, Align = TextAnchor.MiddleRight });
    }
}
