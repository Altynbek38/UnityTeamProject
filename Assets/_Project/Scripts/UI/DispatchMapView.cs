using System;
using System.Collections.Generic;
using BushPilot.Cargo;
using BushPilot.Flight;
using BushPilot.Missions;
using BushPilot.Progression;
using UnityEngine;
using UnityEngine.UI;

namespace BushPilot.UI
{
    /// <summary>
    /// Renders the interactive Sectional Topo Dispatch Map on the left and the 6 Contract cards
    /// + Refuel + Take Off controls on the right. Shows live origin -> destination route vectors.
    /// </summary>
    public static class DispatchMapView
    {
        public static void Render(
            Transform parent,
            AirstripNetwork network,
            CargoBay cargoBay,
            FuelSystem fuel,
            Action<int> onLaunchFlight,
            Action onRefresh,
            Action onBack)
        {
            RectTransform board = MenuUiFactory.CreatePanel("DispatchBoard", parent, MenuUiFactory.GlassDark).GetComponent<RectTransform>();
            board.anchorMin = board.anchorMax = board.pivot = new Vector2(0.5f, 0.5f);
            board.sizeDelta = new Vector2(1260f, 760f);

            Outline rim = board.gameObject.AddComponent<Outline>();
            rim.effectColor = new Color(0.95f, 0.68f, 0.20f, 0.55f);
            rim.effectDistance = new Vector2(2f, -2f);

            string currentStrip = network != null && network.CurrentAirstrip != null ? network.CurrentAirstrip.runwayName : "Valley Base";
            float fuelPct = fuel != null ? fuel.FuelPercent : 100f;

            // Header bar
            Vector2 top = new Vector2(0.5f, 1f);
            MenuUiFactory.CreateCrispText(board, "Hdr", $"FLIGHT DISPATCH   •   PARKED AT: <color=#55FF88>{currentStrip.ToUpperInvariant()}</color>",
                22, MenuUiFactory.Cream, top, new Vector2(-180f, -38f), new Vector2(820f, 34f), FontStyle.Bold, TextAnchor.MiddleLeft);
            MenuUiFactory.CreateCrispText(board, "Bank", $"BANK <color=#FFCC44>${PilotProgression.BankBalance}</color>   |   FUEL {fuelPct:0}%",
                18, MenuUiFactory.Cream, top, new Vector2(360f, -38f), new Vector2(440f, 32f), FontStyle.Bold, TextAnchor.MiddleRight);
            MenuUiFactory.CreateCrispText(board, "Career", $"{PilotProgression.PilotRankTitle}  •  STREAK {PilotProgression.CurrentStreak} (x{PilotProgression.StreakMultiplier:0.00})  •  {PilotProgression.CompletedDeliveries} COMPLETED",
                13, MenuUiFactory.Gold, top, new Vector2(350f, -78f), new Vector2(540f, 26f), FontStyle.Bold, TextAnchor.MiddleRight);

            CargoContract active = cargoBay != null ? cargoBay.ActiveContract : null;
            int originIdx = network != null ? network.CurrentAirstripIndex : 0;
            int destIdx = network != null && active != null ? network.ResolveDestinationIndex(active.targetAirstripOffset) : 0;

            // Left: Sectional Topo Map with live airstrip pins and active route line
            BuildMapPanel(board, network, originIdx, destIdx);

            // Right: 6 Distinct Contracts list
            BuildContractsColumn(board, network, cargoBay, fuel, originIdx, destIdx, onLaunchFlight, onRefresh, onBack);
        }

        private static void BuildMapPanel(RectTransform board, AirstripNetwork network, int originIdx, int destIdx)
        {
            const float mapSize = 580f;
            RectTransform mapRt = MenuUiFactory.CreatePanel("TopoMapContainer", board, Color.black).GetComponent<RectTransform>();
            mapRt.anchorMin = mapRt.anchorMax = new Vector2(0f, 0.5f);
            mapRt.pivot = new Vector2(0f, 0.5f);
            mapRt.anchoredPosition = new Vector2(34f, -18f);
            mapRt.sizeDelta = new Vector2(mapSize, mapSize);

            Image mapImg = mapRt.GetComponent<Image>();
            mapImg.sprite = MenuUiFactory.LoadMenuSprite("menu_topo_map");
            mapImg.color = Color.white;

            if (network == null || network.Airstrips.Count == 0) return;

            IReadOnlyList<LandingZone> strips = network.Airstrips;
            Vector2[] pinCoords = new Vector2[strips.Count];
            for (int i = 0; i < strips.Count; i++)
            {
                pinCoords[i] = WorldToMapLocal(strips[i].transform.position, mapSize);
            }

            // Draw golden route vector line between Origin and Destination
            if (strips.Count > 1 && originIdx != destIdx)
            {
                DrawRouteLine(mapRt, pinCoords[originIdx], pinCoords[destIdx]);
            }

            // Draw airstrip pins & readable labels
            for (int i = 0; i < strips.Count; i++)
            {
                bool isOrigin = i == originIdx;
                bool isDest = i == destIdx;
                Color pinColor = isOrigin ? MenuUiFactory.Green : (isDest ? MenuUiFactory.Gold : new Color(0.55f, 0.72f, 0.85f));
                float sz = isOrigin || isDest ? 20f : 14f;

                RectTransform pin = MenuUiFactory.CreatePanel($"Pin_{i}", mapRt, pinColor).GetComponent<RectTransform>();
                pin.anchorMin = pin.anchorMax = new Vector2(0.5f, 0.5f);
                pin.anchoredPosition = pinCoords[i];
                pin.sizeDelta = new Vector2(sz, sz);

                string tag = isOrigin ? " [YOU]" : (isDest ? " [DEST]" : "");
                MenuUiFactory.CreateCrispText(mapRt, $"PinLbl_{i}", $"{strips[i].runwayName}{tag}", 13,
                    isOrigin ? MenuUiFactory.Green : (isDest ? MenuUiFactory.Gold : MenuUiFactory.Cream),
                    new Vector2(0.5f, 0.5f), pinCoords[i] + new Vector2(0f, -22f), new Vector2(210f, 22f), FontStyle.Bold, TextAnchor.MiddleCenter);
            }
        }

        private static void BuildContractsColumn(
            RectTransform board, AirstripNetwork network, CargoBay cargoBay, FuelSystem fuel,
            int originIdx, int destIdx, Action<int> onLaunchFlight, Action onRefresh, Action onBack)
        {
            Vector2 rightTop = new Vector2(1f, 1f);
            CargoContract[] list = cargoBay != null ? cargoBay.AvailableContracts : Array.Empty<CargoContract>();

            for (int i = 0; i < list.Length; i++)
            {
                int idx = i;
                CargoContract c = list[i];
                bool sel = cargoBay != null && cargoBay.SelectedContractIndex == i;
                int cDest = network != null ? network.ResolveDestinationIndex(c.targetAirstripOffset) : 0;
                string destName = network != null && network.Airstrips.Count > cDest ? network.Airstrips[cDest].runwayName : "Outpost";
                float km = network != null ? network.GetRouteDistanceKm(originIdx, cDest) : 2.5f;

                int unlockAt = PilotProgression.DeliveriesToUnlock(c.contractId);
                bool unlocked = PilotProgression.CanLaunchContract(c.contractId);
                string line = unlocked
                    ? $"{c.contractTitle}  <color=#FFCC44>${c.baseReward}</color>   <color=#88CCFF>[{c.GetTagLabel()}]</color>\n" +
                      $"<color=#AABBCC>→ {destName} ({km:F1} km)  •  {c.weightKg:0} kg  •  {c.timeLimitSeconds:0}s</color>"
                    : $"{c.contractTitle}  <color=#8899AA>[CLASSIFIED / LOCKED]</color>\n" +
                      $"<color=#AABBCC>COMPLETE {unlockAt} DELIVERIES TO UNLOCK  •  {PilotProgression.CompletedDeliveries}/{unlockAt}</color>";

                Button contractButton = MenuUiFactory.CreateButton(board, line, rightTop,
                    new Vector2(-315f, -118f - i * 74f), new Vector2(580f, 64f), false,
                    () => { if (unlocked) { cargoBay?.SelectContract(idx); onRefresh?.Invoke(); } },
                    13, TextAnchor.MiddleLeft,
                    unlocked ? (sel ? MenuUiFactory.CardSelected : MenuUiFactory.CardBg) : new Color(.10f, .11f, .13f, .93f));
                contractButton.interactable = unlocked;
            }

            CargoContract active = cargoBay != null ? cargoBay.ActiveContract : null;
            if (active != null)
            {
                MenuUiFactory.CreateCrispText(board, "Brief", active.briefDescription, 14, MenuUiFactory.Muted,
                    rightTop, new Vector2(-315f, -578f), new Vector2(580f, 48f), FontStyle.Normal, TextAnchor.UpperLeft, false);
            }

            // Refuel button (FREE at Valley Base, $40 at outposts)
            int refuelCost = originIdx == 0 ? 0 : 40;
            bool needsFuel = fuel != null && fuel.FuelPercent < 98f;
            string refuelLabel = needsFuel ? (refuelCost == 0 ? "REFUEL TANK (FREE)" : $"REFUEL TANK (${refuelCost})") : "TANK FULL (100%)";

            MenuUiFactory.CreateButton(board, "◀  BACK", rightTop, new Vector2(-518f, -660f), new Vector2(170f, 52f), false, onBack, 16);
            MenuUiFactory.CreateButton(board, refuelLabel, rightTop, new Vector2(-315f, -660f), new Vector2(215f, 52f), false,
                () => { if (fuel != null && fuel.TryPaidRefuel(refuelCost)) onRefresh?.Invoke(); }, 14);
            MenuUiFactory.CreateButton(board, "TAKE OFF  ▶", rightTop, new Vector2(-112f, -660f), new Vector2(175f, 52f), true,
                () => onLaunchFlight?.Invoke(destIdx), 17);
        }

        private static Vector2 WorldToMapLocal(Vector3 worldPos, float mapSize)
        {
            float u = Mathf.Clamp01((worldPos.x - (-1450f)) / 2900f) - 0.5f;
            float v = Mathf.Clamp01((worldPos.z - (-750f)) / 3300f) - 0.5f;
            return new Vector2(u * (mapSize - 56f), v * (mapSize - 56f));
        }

        private static void DrawRouteLine(RectTransform mapRt, Vector2 from, Vector2 to)
        {
            Vector2 delta = to - from;
            RectTransform line = MenuUiFactory.CreatePanel("RouteVector", mapRt, MenuUiFactory.Gold).GetComponent<RectTransform>();
            line.anchorMin = line.anchorMax = new Vector2(0.5f, 0.5f);
            line.anchoredPosition = (from + to) * 0.5f;
            line.sizeDelta = new Vector2(delta.magnitude, 4f);
            line.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        }
    }
}
