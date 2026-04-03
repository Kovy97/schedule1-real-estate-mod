using System;
using System.Collections.Generic;
using System.Linq;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
using KowyxUI;

namespace RealEstateMod.Screens;

public static class DevScreen
{
    public static void Render(RealEstateApp app, Transform parent, InvestmentManager mgr)
    {
        // ── MONEY ──
        var (_, moneyContent) = Layout.Section(parent, "MONEY");

        var moneyRow1 = Layout.Row(moneyContent.transform, 34, 4f);
        RealEstateApp.FlexBtn(moneyRow1.transform, "+$100K", Styles.BtnSuccess, () =>
        {
            mgr.PayOrDeposit("DEV Cheat", 100_000f, "Dev: +$100K");
            Toast.Success("+$100,000"); Sound.CashRegister(); app.RefreshUI();
        });
        RealEstateApp.FlexBtn(moneyRow1.transform, "+$500K", Styles.BtnSuccess, () =>
        {
            mgr.PayOrDeposit("DEV Cheat", 500_000f, "Dev: +$500K");
            Toast.Success("+$500,000"); Sound.CashRegister(); app.RefreshUI();
        });
        RealEstateApp.FlexBtn(moneyRow1.transform, "+$1M", Styles.BtnSuccess, () =>
        {
            mgr.PayOrDeposit("DEV Cheat", 1_000_000f, "Dev: +$1M");
            Toast.Success("+$1,000,000"); Sound.CashRegister(); app.RefreshUI();
        });

        // ── DAY SIMULATION ──
        var (_, dayContent) = Layout.Section(parent, "DAY SIMULATION");

        var dayRow = Layout.Row(dayContent.transform, 34, 4f);
        RealEstateApp.FlexBtn(dayRow.transform, "+1 DAY", Styles.BtnPrimary, () =>
        {
            try { mgr.OnNewDay(); Toast.Success("Day pass triggered!"); Sound.Success(); }
            catch (Exception ex) { Toast.Error($"Error: {ex.Message}"); Sound.Error(); }
            app.RefreshUI();
        });
        RealEstateApp.FlexBtn(dayRow.transform, "+7 DAYS", Styles.BtnPrimary, () =>
        {
            try { for (int i = 0; i < 7; i++) mgr.OnNewDay(); Toast.Success("7 days simulated!"); Sound.Success(); }
            catch (Exception ex) { Toast.Error($"Error: {ex.Message}"); Sound.Error(); }
            app.RefreshUI();
        });
        RealEstateApp.FlexBtn(dayRow.transform, "+30 DAYS", Styles.BtnPrimary, () =>
        {
            try { for (int i = 0; i < 30; i++) mgr.OnNewDay(); Toast.Success("30 days simulated!"); Sound.Success(); }
            catch (Exception ex) { Toast.Error($"Error: {ex.Message}"); Sound.Error(); }
            app.RefreshUI();
        });

        // ── PROPERTY CONDITION ──
        var (_, condContent) = Layout.Section(parent, "PROPERTY CONDITION");

        var condRow = Layout.Row(condContent.transform, 34, 4f);
        RealEstateApp.FlexBtn(condRow.transform, "ALL -> 100%", Styles.BtnSuccess, () =>
        {
            foreach (var p in mgr.OwnedProperties) p.Condition = 100f;
            Toast.Success("All conditions -> 100%"); Sound.Success(); app.RefreshUI();
        });
        RealEstateApp.FlexBtn(condRow.transform, "ALL -> 50%", Styles.BtnOutline, () =>
        {
            foreach (var p in mgr.OwnedProperties) p.Condition = 50f;
            Toast.Info("All conditions -> 50%"); Sound.Click(); app.RefreshUI();
        });
        RealEstateApp.FlexBtn(condRow.transform, "ALL -> 10%", Styles.BtnOutlineDanger, () =>
        {
            foreach (var p in mgr.OwnedProperties) p.Condition = 10f;
            Toast.Warning("All conditions -> 10%"); Sound.Error(); app.RefreshUI();
        });

        // ── APARTMENT CONDITION ──
        var (_, aptCondContent) = Layout.Section(parent, "APARTMENT CONDITION");

        var aptCondRow = Layout.Row(aptCondContent.transform, 34, 4f);
        RealEstateApp.FlexBtn(aptCondRow.transform, "ALL APT -> 100%", Styles.BtnSuccess, () =>
        {
            int count = 0;
            if (app.TenantMgr != null)
                foreach (var apts in app.TenantMgr.ApartmentsByProperty.Values)
                    foreach (var a in apts) { a.Condition = 100f; a.ActiveEvents.Clear(); count++; }
            Toast.Success($"{count} apartments -> 100%, events cleared"); Sound.Success(); app.RefreshUI();
        });
        RealEstateApp.FlexBtn(aptCondRow.transform, "ALL APT -> 30%", Styles.BtnOutlineDanger, () =>
        {
            int count = 0;
            if (app.TenantMgr != null)
                foreach (var apts in app.TenantMgr.ApartmentsByProperty.Values)
                    foreach (var a in apts) { a.Condition = 30f; count++; }
            Toast.Warning($"{count} apartments -> 30%"); Sound.Error(); app.RefreshUI();
        });

        // ── APARTMENT EVENTS ──
        var (_, evtContent) = Layout.Section(parent, "APARTMENT EVENTS");

        RealEstateApp.FlexBtn(evtContent.transform, "TRIGGER RANDOM EVENT (occupied apt)", Styles.BtnOutlineDanger, () =>
        {
            if (app.TenantMgr == null) { Toast.Error("TenantMgr null"); return; }
            var occupied = app.TenantMgr.GetOccupiedApartments();
            if (occupied.Count == 0) { Toast.Error("No occupied apartments!"); Sound.Error(); return; }
            var rng = new System.Random();
            var apt = occupied[rng.Next(occupied.Count)];
            var types = Enum.GetValues(typeof(ApartmentEventType));
            var type = (ApartmentEventType)types.GetValue(rng.Next(types.Length))!;
            var evt = ApartmentEvent.Create(type);
            apt.Condition -= evt.ConditionDrain;
            apt.ActiveEvents.Add(evt);
            Toast.Warning($"Event: {TenantManager.EventName(type)} in U#{apt.UnitNumber}"); Sound.Error(); app.RefreshUI();
        });

        // Specific event type buttons
        var evtTypes = new[] {
            ApartmentEventType.PipeBurst, ApartmentEventType.Mold, ApartmentEventType.RoofLeak,
            ApartmentEventType.PestInfestation, ApartmentEventType.WaterDamage, ApartmentEventType.ElectricalFault
        };
        var evtRow = Layout.Row(evtContent.transform, 34, 3f);
        foreach (var evtType in evtTypes)
        {
            var captured = evtType;
            RealEstateApp.FlexBtn(evtRow.transform, TenantManager.EventName(evtType), new BtnStyle(Styles.BtnOutlineDanger) { FontSize = 10 }, () =>
            {
                if (app.TenantMgr == null) return;
                var occupied2 = app.TenantMgr.GetOccupiedApartments();
                if (occupied2.Count == 0) { Toast.Error("No occupied apartments!"); Sound.Error(); return; }
                var rng2 = new System.Random();
                var apt2 = occupied2[rng2.Next(occupied2.Count)];
                var evt2 = ApartmentEvent.Create(captured);
                apt2.Condition -= evt2.ConditionDrain;
                apt2.ActiveEvents.Add(evt2);
                Toast.Warning($"{TenantManager.EventName(captured)} in U#{apt2.UnitNumber}"); Sound.Error(); app.RefreshUI();
            });
        }

        RealEstateApp.FlexBtn(evtContent.transform, "CLEAR ALL EVENTS", Styles.BtnSuccess, () =>
        {
            int cleared = 0;
            if (app.TenantMgr != null)
            {
                foreach (var apts in app.TenantMgr.ApartmentsByProperty.Values)
                    foreach (var a in apts)
                    {
                        cleared += a.ActiveEvents.Count;
                        a.ActiveEvents.Clear();
                    }
            }
            Toast.Success($"Cleared {cleared} events"); Sound.Success(); app.RefreshUI();
        });

        // ── TENANTS ──
        var (_, tenantContent) = Layout.Section(parent, "TENANTS");

        RealEstateApp.FlexBtn(tenantContent.transform, "FILL ALL VACANT APARTMENTS (instant)", Styles.BtnPrimary, () =>
        {
            if (app.TenantMgr == null) { Toast.Error("TenantMgr null"); return; }
            int filled = 0;
            var rng = new System.Random();
            foreach (var apts in app.TenantMgr.ApartmentsByProperty.Values)
            {
                foreach (var a in apts)
                {
                    if (!a.IsVacant) continue;
                    a.Tenant = new TenantData
                    {
                        NpcFullName = $"Dev Tenant {rng.Next(1000, 9999)}",
                        Cleanliness = 50 + rng.Next(51),
                        Reliability = 70 + rng.Next(31),
                        Patience = 50 + rng.Next(51),
                        Happiness = 100f
                    };
                    filled++;
                }
            }
            Toast.Success($"Filled {filled} vacant apartments"); Sound.Success(); app.RefreshUI();
        });

        RealEstateApp.FlexBtn(tenantContent.transform, "EVICT ALL TENANTS (free)", Styles.BtnOutlineDanger, () =>
        {
            if (app.TenantMgr == null) return;
            int evicted = 0;
            foreach (var apts in app.TenantMgr.ApartmentsByProperty.Values)
                foreach (var a in apts)
                    if (a.Tenant != null) { a.Tenant = null; evicted++; }
            app.TenantMgr.ActiveCampaigns.Clear();
            Toast.Warning($"Evicted {evicted} tenants (free)"); Sound.Error(); app.RefreshUI();
        });

        // ── TENANT HAPPINESS ──
        var (_, happyContent) = Layout.Section(parent, "TENANT HAPPINESS");

        var happyRow = Layout.Row(happyContent.transform, 34, 4f);
        foreach (var (lbl, val) in new[] { ("-> 100%", 100f), ("-> 50%", 50f), ("-> 15%", 15f), ("-> 0%", 0f) })
        {
            float v = val;
            RealEstateApp.FlexBtn(happyRow.transform, lbl, val >= 50 ? Styles.BtnOutlineSuccess : Styles.BtnOutlineDanger, () =>
            {
                if (app.TenantMgr == null) return;
                int count = 0;
                foreach (var apts in app.TenantMgr.ApartmentsByProperty.Values)
                    foreach (var a in apts)
                        if (a.Tenant != null) { a.Tenant.Happiness = v; count++; }
                Toast.Info($"{count} tenants happiness -> {v:N0}%"); Sound.Click(); app.RefreshUI();
            });
        }

        // ── UPGRADES ──
        var (_, upgContent) = Layout.Section(parent, "UPGRADES");

        var upgRow = Layout.Row(upgContent.transform, 34, 4f);
        RealEstateApp.FlexBtn(upgRow.transform, "ALL -> MAX UPGRADE", Styles.BtnSuccess, () =>
        {
            int count = 0;
            foreach (var p in mgr.OwnedProperties)
                if (p.UpgradeLevel < 3) { p.UpgradeLevel = 3; count++; }
            Toast.Success($"{count} properties maxed"); Sound.CashRegister(); app.RefreshUI();
        });
        RealEstateApp.FlexBtn(upgRow.transform, "ALL -> NO UPGRADE", Styles.BtnOutlineDanger, () =>
        {
            foreach (var p in mgr.OwnedProperties) p.UpgradeLevel = 0;
            Toast.Warning("All upgrades reset"); Sound.Error(); app.RefreshUI();
        });

        // ── OWNERSHIP ──
        var (_, buyContent) = Layout.Section(parent, "OWNERSHIP");

        RealEstateApp.FlexBtn(buyContent.transform, "BUY ALL PROPERTIES (free)", Styles.BtnSuccess, () =>
        {
            int bought = 0;
            foreach (var p in mgr.Properties)
            {
                if (!p.IsOwned)
                {
                    p.IsOwned = true;
                    p.CurrentValue = p.PurchasePrice;
                    p.Condition = 100f;
                    mgr.InvalidateOwnedCache();
                    if (p.HasApartments) app.TenantMgr?.OnPropertyPurchased(p);
                    bought++;
                }
            }
            Toast.Success($"Bought {bought} properties (free)"); Sound.CashRegister(); app.RefreshUI();
        });

        RealEstateApp.FlexBtn(buyContent.transform, "SELL ALL PROPERTIES (keep money)", Styles.BtnOutlineDanger, () =>
        {
            int sold = 0;
            foreach (var p in mgr.Properties)
            {
                if (p.IsOwned)
                {
                    if (p.HasApartments) app.TenantMgr?.OnPropertySold(p);
                    p.IsOwned = false;
                    p.UpgradeLevel = 0;
                    p.Condition = 100f;
                    sold++;
                }
            }
            mgr.InvalidateOwnedCache();
            Toast.Warning($"Sold {sold} properties"); Sound.Error(); app.RefreshUI();
        });

        // ── HPS ──
        var (_, hpsContent) = Layout.Section(parent, "HPS REPAIR SERVICE");

        var hpsRow1 = Layout.Row(hpsContent.transform, 34, 4f);
        RealEstateApp.FlexBtn(hpsRow1.transform, "TOGGLE AUTO", Styles.BtnPrimary, () =>
        {
            if (app.TenantMgr == null) return;
            app.TenantMgr.RepairService.IsAutomated = !app.TenantMgr.RepairService.IsAutomated;
            Toast.Info($"HPS Auto: {app.TenantMgr.RepairService.IsAutomated}"); Sound.Click(); app.RefreshUI();
        });
        RealEstateApp.FlexBtn(hpsRow1.transform, "BUDGET +$10K", Styles.BtnOutlineSuccess, () =>
        {
            if (app.TenantMgr == null) return;
            app.TenantMgr.RepairService.Budget += 10_000f;
            Toast.Success("HPS Budget +$10K"); Sound.CashRegister(); app.RefreshUI();
        });
        RealEstateApp.FlexBtn(hpsRow1.transform, "BUDGET -> $0", Styles.BtnOutlineDanger, () =>
        {
            if (app.TenantMgr == null) return;
            app.TenantMgr.RepairService.Budget = 0f;
            Toast.Warning("HPS Budget zeroed"); Sound.Error(); app.RefreshUI();
        });

        // ── MARKET VALUE ──
        var (_, marketContent) = Layout.Section(parent, "MARKET VALUE");

        var marketRow = Layout.Row(marketContent.transform, 34, 4f);
        RealEstateApp.FlexBtn(marketRow.transform, "+20% ALL", Styles.BtnOutlineSuccess, () =>
        {
            foreach (var p in mgr.OwnedProperties) p.CurrentValue *= 1.2f;
            Toast.Success("All values +20%"); Sound.CashRegister(); app.RefreshUI();
        });
        RealEstateApp.FlexBtn(marketRow.transform, "-20% ALL", Styles.BtnOutlineDanger, () =>
        {
            foreach (var p in mgr.OwnedProperties) p.CurrentValue *= 0.8f;
            Toast.Warning("All values -20%"); Sound.Error(); app.RefreshUI();
        });
        RealEstateApp.FlexBtn(marketRow.transform, "RESET TO PURCHASE", Styles.BtnOutline, () =>
        {
            foreach (var p in mgr.OwnedProperties) p.CurrentValue = p.PurchasePrice;
            Toast.Info("All values reset to purchase price"); Sound.Click(); app.RefreshUI();
        });

        // ── SAVE ──
        var (_, saveContent) = Layout.Section(parent, "SAVE / LOAD");

        RealEstateApp.FlexBtn(saveContent.transform, "FORCE SAVE NOW", Styles.BtnPrimary, () =>
        {
            try { mgr.Save(); Toast.Success("Saved!"); Sound.Success(); }
            catch (Exception ex) { Toast.Error($"Save failed: {ex.Message}"); Sound.Error(); }
        });
    }
}
