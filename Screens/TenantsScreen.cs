using System;
using System.Collections.Generic;
using System.Linq;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
using KowyxUI;
using S1API.UI;
using Il2CppScheduleOne.NPCs;

namespace RealEstateMod.Screens;

public static class TenantsScreen
{
    public static void Render(RealEstateApp app, Transform parent, InvestmentManager mgr)
    {
        int totalTenants = 0; float avgHappy = 0; float totalRent = 0; int warns = 0;
        try
        {
            totalTenants = app.TenantMgr?.GetTotalTenantCount() ?? 0;
            avgHappy = app.TenantMgr?.GetAverageHappiness() ?? 0;
            totalRent = app.TenantMgr?.GetTotalRentIncome() ?? 0;
            warns = app.TenantMgr?.GetWarningCount() ?? 0;
        }
        catch (Exception ex) { Melon<RealEstateModMain>.Logger.Warning($"[SV-UI] {ex.Message}"); }

        // ── STAT CARDS — anchored at top, 72px ──
        var statsBar = UI.Panel(parent, Color.clear, "StatsBar");
        var sbRt = statsBar.GetComponent<RectTransform>();
        sbRt.anchorMin = new Vector2(0f, 1f);
        sbRt.anchorMax = new Vector2(1f, 1f);
        sbRt.pivot = new Vector2(0.5f, 1f);
        sbRt.sizeDelta = new Vector2(0f, 72f);
        sbRt.offsetMin = new Vector2(12f, sbRt.offsetMin.y);
        sbRt.offsetMax = new Vector2(-12f, sbRt.offsetMax.y);
        var sbHlg = statsBar.AddComponent<HorizontalLayoutGroup>();
        sbHlg.spacing = 8f;
        sbHlg.childControlWidth = true; sbHlg.childControlHeight = true;
        sbHlg.childForceExpandWidth = true; sbHlg.childForceExpandHeight = true;

        Layout.StatCard(statsBar.transform, "Total Tenants", $"{totalTenants}", Theme.Success, 3);
        Layout.StatCard(statsBar.transform, "Avg Happiness", $"{avgHappy:N0}%", RealEstateApp.HappyColor(avgHappy), 3);
        Layout.StatCard(statsBar.transform, "Rent/Day", $"${totalRent:N0}", Theme.Success, 3);
        Layout.StatCard(statsBar.transform, "Warnings", $"{warns}", warns > 0 ? Theme.Danger : Theme.TextMuted, 3);

        // ── DataList — fills from below stat bar to bottom ──
        var listArea = UI.Panel(parent, Color.clear, "ListArea");
        var laRt = listArea.GetComponent<RectTransform>();
        laRt.anchorMin = Vector2.zero;
        laRt.anchorMax = new Vector2(1f, 1f);
        laRt.offsetMin = new Vector2(8f, 4f);
        laRt.offsetMax = new Vector2(-8f, -76f); // below stats bar

        // ── DATA LIST ──
        var list = DataList.Create(listArea.transform, new DataListConfig
        {
            ItemHeight = 60f,
            Spacing = 3f,
            SortLabels = new[] { "BUILDING", "NAME", "RENT", "HAPPY" },
            ActiveSortIndex = (int)app._tenantSortMode,
            OnSortChanged = idx => { app._tenantSortMode = (RealEstateApp.TenantSortMode)idx; app.RefreshUI(); },
            EmptyMessage = "No tenants yet. Buy apartment buildings!"
        });

        if (totalTenants == 0)
        {
            list.ShowEmpty();
            return;
        }

        try
        {
            var allTenants = new List<(ApartmentData apt, PropertyData prop)>();
            foreach (var prop in mgr.OwnedProperties)
            {
                if (!prop.HasApartments) continue;
                var apts = app.TenantMgr?.GetApartments(prop.Id);
                if (apts == null) continue;
                foreach (var apt in apts.Where(a => a.IsOccupied && a.Tenant != null))
                    allTenants.Add((apt, prop));
            }

            var sorted = app._tenantSortMode switch
            {
                RealEstateApp.TenantSortMode.Name => allTenants.OrderBy(t => t.apt.Tenant!.NpcFullName).ToList(),
                RealEstateApp.TenantSortMode.Rent => allTenants.OrderByDescending(t => t.apt.EffectiveRent * t.prop.IncomeMultiplier).ToList(),
                RealEstateApp.TenantSortMode.Happy => allTenants.OrderBy(t => t.apt.HappinessComputed).ToList(),
                _ => allTenants
            };

            string? lastBldg = null;
            foreach (var (apt, prop) in sorted)
            {
                // Section header for Building sort
                if (app._tenantSortMode == RealEstateApp.TenantSortMode.Building && prop.Name != lastBldg)
                {
                    lastBldg = prop.Name;
                    float bldgRent = allTenants.Where(t => t.prop.Id == prop.Id).Sum(t => t.apt.EffectiveRent * t.prop.IncomeMultiplier);
                    list.AddSectionHeader(prop.Name, $"${bldgRent:N0}/d");
                }

                var tenant = apt.Tenant!;
                float h = apt.HappinessComputed;
                var capturedProp = prop;
                var item = list.AddItem(RealEstateApp.HappyColor(h), () => app.Navigate(RealEstateApp.Screen.PropertyDetail, capturedProp));

                // ── NPC Portrait (via Il2Cpp NPCManager → MugshotSprite) ──
                float nameX = 0.025f;
                try
                {
                    Sprite mugshot = null;
                    var registry = NPCManager.NPCRegistry;
                    int registryCount = registry?.Count ?? -1;

                    if (registry != null)
                    {
                        string target = tenant.NpcFullName;
                        foreach (var gameNpc in registry)
                        {
                            if (gameNpc == null) continue;
                            string gn = gameNpc.fullName ?? "";
                            // Try exact match first, then case-insensitive, then contains
                            if (gn == target ||
                                string.Equals(gn, target, StringComparison.OrdinalIgnoreCase) ||
                                gn.Replace(" ", "").Equals(target.Replace(" ", ""), StringComparison.OrdinalIgnoreCase))
                            {
                                mugshot = gameNpc.MugshotSprite;
                                Melon<RealEstateModMain>.Logger.Msg($"[TRM-UI] Found NPC '{target}' as '{gn}', MugshotSprite={(mugshot != null ? "OK" : "NULL")}");
                                break;
                            }
                        }
                    }

                    if (mugshot == null)
                    {
                        // Log first 5 registry names once for debugging
                        if (registry != null && tenant.NpcFullName == sorted[0].apt.Tenant?.NpcFullName)
                        {
                            var sample = new System.Text.StringBuilder("[TRM-UI] Registry sample names: ");
                            int c = 0;
                            foreach (var gn in registry) { if (gn != null && c < 8) { sample.Append($"'{gn.fullName}', "); c++; } }
                            Melon<RealEstateModMain>.Logger.Msg(sample.ToString());
                        }
                        Melon<RealEstateModMain>.Logger.Warning($"[TRM-UI] No mugshot for '{tenant.NpcFullName}' (registry={registryCount})");
                    }

                    if (mugshot != null)
                    {
                        var portraitGo = new GameObject("Portrait");
                        portraitGo.transform.SetParent(item.transform, false);
                        var prt = portraitGo.AddComponent<RectTransform>();
                        prt.anchorMin = new Vector2(0.015f, 0.08f);
                        prt.anchorMax = new Vector2(0.075f, 0.92f);
                        prt.offsetMin = prt.offsetMax = Vector2.zero;
                        var pImg = portraitGo.AddComponent<Image>();
                        pImg.sprite = mugshot;
                        pImg.preserveAspect = true;
                        pImg.raycastTarget = false;
                        nameX = 0.085f;
                    }
                    else
                    {
                        // Fallback: initial letter circle
                        var fallback = new GameObject("PortraitFB");
                        fallback.transform.SetParent(item.transform, false);
                        var frt = fallback.AddComponent<RectTransform>();
                        frt.anchorMin = new Vector2(0.015f, 0.12f);
                        frt.anchorMax = new Vector2(0.070f, 0.88f);
                        frt.offsetMin = frt.offsetMax = Vector2.zero;
                        var fImg = fallback.AddComponent<Image>();
                        fImg.sprite = Effects.GetCircle(32);
                        fImg.color = Theme.Bg4;
                        fImg.raycastTarget = false;
                        var initTxt = UIFactory.Text("I", tenant.NpcFullName.Substring(0, 1).ToUpper(),
                            fallback.transform, 14, TextAnchor.MiddleCenter, FontStyle.Bold);
                        initTxt.color = Theme.TextSecondary;
                        var irt = initTxt.GetComponent<RectTransform>();
                        irt.anchorMin = Vector2.zero; irt.anchorMax = Vector2.one;
                        irt.offsetMin = irt.offsetMax = Vector2.zero;
                        nameX = 0.085f;
                    }
                }
                catch (Exception ex) { Melon<RealEstateModMain>.Logger.Error($"[TRM-UI] Portrait EXCEPTION for '{tenant.NpcFullName}': {ex}"); }

                // ── Name (bold) ──
                var nTxt = UIFactory.Text("TN", tenant.NpcFullName, item.transform, 14, TextAnchor.UpperLeft, FontStyle.Bold);
                nTxt.color = Color.white;
                Effects.AddShadow(nTxt.gameObject);
                var nrt = nTxt.GetComponent<RectTransform>();
                nrt.anchorMin = new Vector2(nameX, 0.52f);
                nrt.anchorMax = new Vector2(0.55f, 0.95f);
                nrt.offsetMin = nrt.offsetMax = Vector2.zero;

                // ── Building + Unit (muted) ──
                var bTxt = UIFactory.Text("TB", $"{prop.Name} #U{apt.UnitNumber}", item.transform, 10, TextAnchor.MiddleLeft, FontStyle.Normal);
                bTxt.color = Theme.TextMuted;
                var brt = bTxt.GetComponent<RectTransform>();
                brt.anchorMin = new Vector2(nameX, 0.08f);
                brt.anchorMax = new Vector2(0.55f, 0.52f);
                brt.offsetMin = brt.offsetMax = Vector2.zero;

                // ── Happiness badge (colored) ──
                string hCol = h > 60 ? "0DD286" : h > 30 ? "E6A040" : "E64050";
                var hTxt = UIFactory.Text("TH", $"<color=#{hCol}>{h:N0}%</color>", item.transform, 13, TextAnchor.MiddleLeft, FontStyle.Bold);
                var hrt = hTxt.GetComponent<RectTransform>();
                hrt.anchorMin = new Vector2(0.56f, 0.52f);
                hrt.anchorMax = new Vector2(0.72f, 0.95f);
                hrt.offsetMin = hrt.offsetMax = Vector2.zero;

                // ── Rent (green) ──
                float tenantRent = apt.EffectiveRent * prop.IncomeMultiplier;
                var rTxt = UIFactory.Text("TR", $"${tenantRent:N0}/d", item.transform, 13, TextAnchor.UpperRight, FontStyle.Bold);
                rTxt.color = Theme.Success;
                var rrt = rTxt.GetComponent<RectTransform>();
                rrt.anchorMin = new Vector2(0.80f, 0.52f);
                rrt.anchorMax = new Vector2(0.96f, 0.95f);
                rrt.offsetMin = rrt.offsetMax = Vector2.zero;

                // ── Events indicator ──
                if (apt.ActiveEvents.Count > 0)
                {
                    var evBadge = UI.Badge(item.transform, $"  {apt.ActiveEvents.Count} event(s)", Theme.Darken(Theme.Danger, 0.3f), 9);
                    var evrt = evBadge.GetComponent<RectTransform>();
                    evrt.anchorMin = new Vector2(0.56f, 0.08f);
                    evrt.anchorMax = new Vector2(0.80f, 0.45f);
                    evrt.offsetMin = evrt.offsetMax = Vector2.zero;
                }

                // ── Warning badge ──
                if (tenant.WarningDaysRemaining >= 0)
                {
                    var wb = UI.Badge(item.transform, $"WARN {tenant.WarningDaysRemaining}d", Theme.Danger, 9);
                    var wbrt = wb.GetComponent<RectTransform>();
                    wbrt.anchorMin = new Vector2(0.80f, 0.08f);
                    wbrt.anchorMax = new Vector2(0.96f, 0.45f);
                    wbrt.offsetMin = wbrt.offsetMax = Vector2.zero;
                }
            }
        }
        catch (Exception ex) { Melon<RealEstateModMain>.Logger.Warning($"[SV-UI] TenantOverview: {ex.Message}"); }
    }
}
