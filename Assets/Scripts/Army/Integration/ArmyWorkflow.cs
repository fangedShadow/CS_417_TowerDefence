using System.Collections.Generic;
using TowerDefence.Battlefield;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace TowerDefence.Army
{
    // Same construction preview and input assets as Navy; only faction content differs.
    public sealed class ArmyWorkflow : MonoBehaviour
    {
        public ArmyDefenseGame Game;
        public ArmyCommandBoard Board;
        public ConstructionPreview Preview;
        public InputActionReference SelectAction, CancelAction, MenuAction, CommanderAction, SecondaryMapAction, JumpAction;
        public NearFarInteractor RightNearFar;
        public PlacedStructure PendingSale { get; private set; }
        public bool SalePending => PendingSale != null && PendingSale.Selectable;
        public string Feedback { get; private set; }
        private readonly List<RaycastResult> uiHits = new List<RaycastResult>();
        private void Start()
        {
            foreach (var action in new[] { SelectAction, CancelAction, MenuAction, CommanderAction, SecondaryMapAction, JumpAction })
                if (action != null && action.action != null) action.action.Enable();
        }
        public bool Begin(int index)
        {
            if (!Game.CanManage || index < 0 || index >= Game.Session.Catalog.Length) return false;
            var entry = Game.Session.Catalog[index];
            if (Game.Construction.State(entry, out var reason) != CatalogState.Available) { Feedback = reason; return false; }
            PendingSale = null; Game.Construction.Select(null); Preview.Begin(entry);
            Preview.Hover(Game.Construction.Grid.World(Game.Construction.Grid.Get(Game.BuildPads[Game.SelectedPad])));
            Feedback = "Choose a site, inspect the preview, then confirm.";
            return true;
        }
        public void Hover(Vector3 point) { if (Preview.Entry != null) Preview.Hover(point); }
        public bool Confirm()
        {
            if (!Game.CanManage || Preview.Entry == null) return false;
            bool result = Preview.Confirm(); Feedback = result ? "Built structure" : Preview.Reason; return result;
        }
        public void Cancel() { Preview.Cancel(); PendingSale = null; Feedback = "Placement cancelled"; }
        public void Rotate() { if (Preview.Entry != null) Preview.Rotate(); }
        public void RequestSell() { if (Game.CanManage) PendingSale = Game.Construction.Selected; }
        public bool ConfirmSale()
        {
            var target = PendingSale; PendingSale = null;
            if (target == null || !target.Selectable || Game.Construction.Selected != target || !Game.CanManage) return false;
            return Game.Sell(out _);
        }
        public void CancelSale() => PendingSale = null;
        public void HandleWorldRay(Ray ray, bool pressed)
        {
            if (!Game.CanManage || SalePending || !Physics.Raycast(ray, out var hit, 250, ~(1 << 2 | 1 << 5 | 1 << 8 | 1 << 9), QueryTriggerInteraction.Collide)) return;
            if (Preview.Entry != null) { Hover(hit.point); if (pressed) Confirm(); }
            else if (pressed)
            {
                var target = hit.collider.GetComponentInParent<PlacedStructure>();
                if (target != null) { Game.Construction.Select(target); Board.ShowPanel(); }
            }
        }
        private bool DesktopOverUI()
        {
            if (EventSystem.current == null || Mouse.current == null) return false;
            uiHits.Clear(); EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = Mouse.current.position.ReadValue() }, uiHits);
            return uiHits.Count != 0;
        }
        public bool UIEngaged => RightNearFar != null && SelectAction != null && SelectAction.action.IsPressed() && RightNearFar.TryGetCurrentUIRaycastResult(out var hit) && hit.isValid;
        private void Update()
        {
            if (Board == null || !Board.Ready) return;
            if (ArmyUx.CancelPressed(CancelAction)) Cancel();
            if (ArmyUx.MenuPressed(MenuAction)) Board.TogglePanel();
            if (ArmyUx.CommanderPressed(CommanderAction)) Board.SetCommander(!Board.CommanderOpen);
            if (ArmyUx.Pressed(SecondaryMapAction)) Board.ToggleCompact();
            if (ArmyUx.RotatePressed) Rotate();
            if (Board.CommanderOpen) return;
            if (XRSettings.isDeviceActive && RightNearFar != null)
            {
                if (RightNearFar.TryGetCurrentUIRaycastResult(out var ui) && ui.isValid) return;
                var aim = RightNearFar.curveOrigin != null ? RightNearFar.curveOrigin : RightNearFar.transform;
                HandleWorldRay(new Ray(aim.position, aim.forward), ArmyUx.Pressed(SelectAction));
            }
            else if (Mouse.current != null && Board.PhysicalCamera != null && !DesktopOverUI())
                HandleWorldRay(Board.PhysicalCamera.ScreenPointToRay(Mouse.current.position.ReadValue()), Mouse.current.leftButton.wasPressedThisFrame);
        }
    }
}
