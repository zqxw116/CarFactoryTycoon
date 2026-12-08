#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Binding = ProcessAuthoringSceneEditing.Binding;

public sealed partial class ProcessAuthoringWindow
{
    sealed partial class GameEditing
    {
        static readonly string[] PlacementAxes = { "X", "Y", "Z" };
        static readonly string[] LineAxes = { "좌우", "높이", "진행 방향" };
        readonly List<VisualElement> placementColumns = new();
        PlacementCard expandedStock, arrangedStock;
        bool arrangedPacking;
        int stockCards;

        sealed class PlacementCard
        {
            public Binding Item;
            public VisualElement Root, PositionRow, StockFields;
            public Button Title;
            public FloatField Stop;
            public readonly List<FloatField> Position = new();
            public readonly List<FloatField> Rotation = new();
        }

        static bool SamePlacementTarget(Binding first, Binding second) =>
            first.role == second.role && first.label == second.label &&
            first.actor?.id == second.actor?.id && first.stock?.id == second.stock?.id;

        Binding ResolvePlacementBinding(Binding item)
        {
            if (item == null) return null;
            foreach (var binding in bindings)
                if (SamePlacementTarget(item, binding)) return binding;
            return null;
        }

        void RebuildPlacementCards()
        {
            bool reusable = cardsProcess == preview.selectedProcess && cardsVehicle == preview.selectedVehicle &&
                cardsRobot == preview.robotMode && placementCards.Count == bindings.Count;
            for (int i = 0; reusable && i < placementCards.Count; i++)
                reusable = SamePlacementTarget(placementCards[i].Item, bindings[i]);
            if (reusable)
            {
                for (int i = 0; i < placementCards.Count; i++) placementCards[i].Item = bindings[i];
                return;
            }

            ClearStockFields();
            placementCards.Clear();
            targetList.Clear();
            placementColumns.Clear();
            expandedStock = null;
            arrangedStock = null;
            stockCards = 0;
            cardsProcess = preview.selectedProcess;
            cardsVehicle = preview.selectedVehicle;
            cardsRobot = preview.robotMode;
            foreach (var item in bindings) AddPlacementCard(item);
        }

        void AddPlacementCard(Binding item)
        {
            var card = new PlacementCard
            {
                Item = item,
                Root = new VisualElement { pickingMode = PickingMode.Ignore }
            };
            card.Root.AddToClassList("authoring-target-card");
            placementCards.Add(card);
            card.Title = AddButton(card.Root, "authoring-target-" + item.role, item.label, () =>
            {
                if (PlacementFieldsEnabled && card.Item.target) SelectBinding(card.Item);
            });
            card.Title.AddToClassList("authoring-target-title");
            card.Title.tooltip = item.label;

            if (item.role == "Stop")
            {
                var row = AddPlacementValueRow(card.Root, "진입 후 정차 거리 (m)");
                card.Stop = AddPlacementField(row, "Z", "차량 정차점 · 컨베이어 진행 방향 거리 (m)",
                    value => CommitPlacementField(card, 2, value, false));
                card.Stop.name = "authoring-value-Stop-Z";
                return;
            }

            bool world = item.role == InstallRole;
            string reference = world ? "월드" : "라인";
            card.PositionRow = AddPlacementValueRow(card.Root, reference + " 위치 (m)");
            var rotationRow = CanRotatePlacement(item) ? AddPlacementValueRow(card.Root, reference + " 회전 (°)") : null;
            for (int i = 0; i < PlacementAxes.Length; i++)
            {
                int axis = i;
                string axisName = PlacementAxes[i];
                string direction = world ? axisName : LineAxes[i];
                var field = AddPlacementField(card.PositionRow, axisName, $"{item.label} · {reference} {direction} 위치 (m)",
                    value => CommitPlacementField(card, axis, value, false));
                field.name = $"authoring-value-{item.role}-position-{axisName}";
                card.Position.Add(field);
                if (rotationRow == null) continue;
                var rotation = AddPlacementField(rotationRow, axisName, $"{item.label} · {reference} {axisName} 회전 (°)",
                    value => CommitPlacementField(card, axis, value, true));
                rotation.name = $"authoring-value-{item.role}-rotation-{axisName}";
                card.Rotation.Add(rotation);
            }

            if (item.role == "Stock")
            {
                card.StockFields = new VisualElement { pickingMode = PickingMode.Ignore };
                card.Root.Add(card.StockFields);
                BuildStockFields(item, card.StockFields);
                expandedStock ??= card;
                stockCards++;
            }
        }

        void ArrangePlacementCards(int columnCount, float panelWidth)
        {
            bool packed = expandedStock?.Item.stock?.packing?.enabled == true;
            bool rebuild = columnCount != placementColumns.Count || expandedStock != arrangedStock ||
                packed != arrangedPacking;
            if (rebuild)
            {
                targetList.Clear();
                placementColumns.Clear();
                for (int i = 0; i < columnCount; i++)
                {
                    var column = new VisualElement { pickingMode = PickingMode.Ignore };
                    column.AddToClassList("authoring-placement-column");
                    if (i > 0) column.AddToClassList("authoring-placement-column-divided");
                    targetList.Add(column);
                    placementColumns.Add(column);
                }

                // Reserve room for the only deep card, then put each short card into the lightest column.
                var heights = new int[columnCount];
                if (expandedStock != null)
                {
                    placementColumns[0].Add(expandedStock.Root);
                    heights[0] = packed ? 552 : 160;
                }
                foreach (var card in placementCards)
                {
                    if (card == expandedStock) continue;
                    int next = 0;
                    for (int i = 1; i < columnCount; i++)
                        if (heights[i] < heights[next]) next = i;
                    placementColumns[next].Add(card.Root);
                    heights[next] += card.Rotation.Count == 0 ? 56 : 80;
                }
                arrangedStock = expandedStock;
                arrangedPacking = packed;
            }

            // The stock labels benefit from extra width, especially next to three compact pose columns.
            float stockWeight = expandedStock != null && columnCount > 1
                ? columnCount >= 3 ? 1.33f : 1.14f
                : 1f;
            float unitWidth = (panelWidth - 18f - 9f * (columnCount - 1)) / (columnCount - 1 + stockWeight);
            for (int i = 0; i < columnCount; i++)
            {
                float weight = i == 0 ? stockWeight : 1f;
                var column = placementColumns[i];
                if (column.style.flexGrow.value != weight) column.style.flexGrow = weight;
                column.EnableInClassList("authoring-placement-column-narrow", unitWidth * weight < 248f);
            }
        }

        static bool CanRotatePlacement(Binding item) => item.role switch
        {
            "Home" => item.actor != null,
            "Hose" or "Wait" or "Work" or "Rest" or "RobotPickup" => false,
            _ => true
        };

        static VisualElement AddPlacementValueRow(VisualElement host, string label)
        {
            var group = new VisualElement { pickingMode = PickingMode.Ignore };
            group.AddToClassList("authoring-value-group");
            var caption = new Label(label) { pickingMode = PickingMode.Ignore };
            caption.AddToClassList("authoring-value-label");
            group.Add(caption);
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.AddToClassList("authoring-value-row");
            group.Add(row);
            host.Add(group);
            return row;
        }

        static FloatField AddPlacementField(VisualElement row, string axis, string tooltip, Action<float> onCommit)
        {
            var field = new FloatField(axis)
            {
                isDelayed = true,
                tooltip = tooltip,
                formatString = "0.###"
            };
            field.labelElement.pickingMode = PickingMode.Ignore;
            field.AddToClassList("authoring-value-field");
            field.RegisterValueChangedCallback(evt =>
            {
                if (float.IsFinite(evt.newValue)) onCommit(evt.newValue);
            });
            row.Add(field);
            return field;
        }

        static void SyncPlacementField(FloatField field, float value)
        {
            var focused = field.focusController?.focusedElement as VisualElement;
            if (focused == field || (focused != null && field.Contains(focused))) return;
            if (!field.value.Equals(value)) field.SetValueWithoutNotify(value);
        }

        void RefreshPlacementCards()
        {
            var item = selected;
            foreach (var card in placementCards)
            {
                if (card.StockFields != null && card.Item == item) expandedStock = card;
            }
            foreach (var card in placementCards)
            {
                bool enabled = PlacementFieldsEnabled && card.Item.target;
                if (enabled != card.Root.enabledSelf) card.Root.SetEnabled(enabled);
                card.Title.EnableInClassList("authoring-selected", card.Item == item);
                if (card.StockFields != null)
                {
                    var display = card == expandedStock ? DisplayStyle.Flex : DisplayStyle.None;
                    if (card.StockFields.style.display.value != display)
                        card.StockFields.style.display = display;
                    if (stockCards > 1 && card == expandedStock)
                        card.Title.tooltip = card.Item.label + " · 재고 배치 옵션 표시 중";
                    else if (stockCards > 1)
                        card.Title.tooltip = card.Item.label + " · 선택하면 재고 배치 옵션 표시";
                }
                if (!card.Item.target) continue;
                var pose = dragged == card.Item ? PoseAt(card.Item, lastPosition) : card.Item.Pose;
                if (card.Stop != null)
                {
                    SyncPlacementField(card.Stop, pose.position.z);
                    continue;
                }

                if (card.PositionRow != null && card.Item.role == "Stock")
                    card.PositionRow.parent.style.display = card.Item.stock?.packing?.enabled == true
                        ? DisplayStyle.None : DisplayStyle.Flex;
                for (int i = 0; i < card.Position.Count; i++)
                    SyncPlacementField(card.Position[i], pose.position[i]);
                for (int i = 0; i < card.Rotation.Count; i++)
                    SyncPlacementField(card.Rotation[i], pose.euler[i]);
            }
        }

        void CommitPlacementField(PlacementCard card, int axis, float value, bool rotation)
        {
            var item = card.Item;
            if (!PlacementFieldsEnabled || !item.target) return;

            var pose = item.Pose;
            if (rotation)
            {
                if (Mathf.Abs(Mathf.DeltaAngle(pose.euler[axis], value)) < .0001f) return;
                pose.euler[axis] = value;
            }
            else
            {
                if (item.role == "Stop")
                    value = Mathf.Clamp(value, .1f, preview.progression.prototypeSettings.workZoneMeters - .1f);
                if (Mathf.Abs(pose.position[axis] - value) < .000001f) return;
                pose.position[axis] = value;
            }

            SelectBinding(item);
            Undo.IncrementCurrentGroup();
            Undo.RegisterCompleteObjectUndo(owner.draft, "Edit Process Placement");
            item.Pose = pose;
            owner.Changed();
        }

        void FinishPlacementInput()
        {
            if (targetList.focusController?.focusedElement is not VisualElement focused || !targetList.Contains(focused))
                return;
            focused.Blur();
            if (placement && owner && owner.sceneEditing != bound) Rebuild();
        }
    }
}
#endif
