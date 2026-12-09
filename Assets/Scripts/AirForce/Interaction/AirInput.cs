using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace TowerDefence.AirForce
{
    // VR controls for the Sky faction (with a mouse/keyboard fallback for desktop testing).
    //   Right trigger   : build at the aimed sky cell / select the aimed structure
    //   Right B         : cancel placement / clear selection
    //   Left X          : open or close the Air Command menu
    //   Left Y          : launch the next wave
    // Desktop: left click, Esc, Tab, N.
    public sealed class AirInput : MonoBehaviour
    {
        public float MaxRayDistance = 400;

        public bool XRActive => XRSettings.isDeviceActive;
        public Vector3 PointerPoint { get; private set; }
        public bool HasPointer { get; private set; }
        public AirTower HoveredTower { get; private set; }
        public AirEnemy HoveredEnemy { get; private set; }
        public Transform LeftHand { get; private set; }
        public Transform RightAim => rightNearFar != null ? (rightNearFar.curveOrigin != null ? rightNearFar.curveOrigin : rightNearFar.transform) : null;

        private AirGame game;
        private NearFarInteractor rightNearFar;
        private InputAction confirm, cancel, menu, wave;
        private LineRenderer laser;
        private Transform reticle;
        private Renderer reticleRenderer;
        private AirRangeRing hoverRing, selectionRing;
        private MaterialPropertyBlock block;
        private float searchTimer;

        private void Awake()
        {
            game = GetComponent<AirGame>();
            confirm = new InputAction("AirConfirm", InputActionType.Button);
            confirm.AddBinding("<XRController>{RightHand}/{TriggerButton}");
            confirm.AddBinding("<Mouse>/leftButton");
            cancel = new InputAction("AirCancel", InputActionType.Button);
            cancel.AddBinding("<XRController>{RightHand}/{SecondaryButton}");
            cancel.AddBinding("<Keyboard>/escape");
            cancel.AddBinding("<Keyboard>/backspace");
            menu = new InputAction("AirMenu", InputActionType.Button);
            menu.AddBinding("<XRController>{LeftHand}/{PrimaryButton}");
            menu.AddBinding("<Keyboard>/tab");
            wave = new InputAction("AirWave", InputActionType.Button);
            wave.AddBinding("<XRController>{LeftHand}/{SecondaryButton}");
            wave.AddBinding("<Keyboard>/n");
        }

        private void OnEnable() { confirm.Enable(); cancel.Enable(); menu.Enable(); wave.Enable(); }
        private void OnDisable() { confirm.Disable(); cancel.Disable(); menu.Disable(); wave.Disable(); }
        private void OnDestroy() { confirm.Dispose(); cancel.Dispose(); menu.Dispose(); wave.Dispose(); }

        private void Start()
        {
            block = new MaterialPropertyBlock();
            laser = new GameObject("AirLaser").AddComponent<LineRenderer>();
            laser.transform.SetParent(transform, false);
            laser.gameObject.layer = 2;
            laser.sharedMaterial = game.Config.LineMaterial;
            laser.positionCount = 2;
            laser.widthMultiplier = .012f;
            laser.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            laser.enabled = false;

            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "AirReticle";
            sphere.layer = 2;
            Destroy(sphere.GetComponent<Collider>());
            sphere.transform.SetParent(transform, false);
            reticle = sphere.transform;
            reticleRenderer = sphere.GetComponent<Renderer>();
            reticleRenderer.sharedMaterial = game.Config.BarMaterial;
            reticleRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            reticle.gameObject.SetActive(false);

            hoverRing = AirRangeRing.Create(transform, game.Config.LineMaterial, new Color(.6f, .9f, 1f, .7f));
            hoverRing.gameObject.SetActive(false);
            selectionRing = AirRangeRing.Create(transform, game.Config.LineMaterial, new Color(.2f, .9f, 1f, .9f));
            selectionRing.SetWidth(.2f);
            selectionRing.gameObject.SetActive(false);
            FindControllers();
        }

        private void FindControllers()
        {
            foreach (var interactor in FindObjectsByType<NearFarInteractor>(FindObjectsSortMode.None))
                if (OnSide(interactor.transform, "Right")) { rightNearFar = interactor; break; }
            var origin = FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
            if (origin != null) LeftHand = FindDeep(origin.transform, "Left Controller");
        }

        private static bool OnSide(Transform t, string side)
        {
            for (; t != null; t = t.parent) if (t.name.Contains(side)) return true;
            return false;
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform child in root)
            {
                var found = FindDeep(child, name);
                if (found != null) return found;
            }
            return null;
        }

        public void HandleSharedPlacementRay(Ray ray,bool pressed){if(game.Preview.Active)HandleRay(ray,pressed);}
        private void Update()
        {
            if(game.SharedCampaign){UpdateSelectionRing();if(!game.Preview.Active)ClearPointer();return;}
            if ((rightNearFar == null || LeftHand == null) && (searchTimer -= Time.unscaledDeltaTime) <= 0)
            {
                searchTimer = 1;
                FindControllers();
            }

            UpdateSelectionRing();
            if (menu.WasPressedThisFrame()) game.Menu.Toggle();
            if (wave.WasPressedThisFrame()) game.TryStartWave();
            if (cancel.WasPressedThisFrame())
            {
                if (game.Preview.Active) game.Preview.Cancel();
                else if (game.Build.Selected != null) { game.Build.Select(null); game.Feedback.Click(); }
            }

            bool pressed = confirm.WasPressedThisFrame();
            if (!TryGetRay(out Ray ray, out bool overUI))
            {
                ClearPointer();
                return;
            }
            if (overUI) { ClearPointer(); return; }
            HandleRay(ray, pressed);
        }

        private bool TryGetRay(out Ray ray, out bool overUI)
        {
            overUI = false;
            ray = default;
            if (XRActive)
            {
                if (rightNearFar == null) return false;
                if (rightNearFar.TryGetCurrentUIRaycastResult(out RaycastResult ui) && ui.isValid) overUI = true;
                var aim = RightAim;
                ray = new Ray(aim.position, aim.forward);
                return true;
            }
            var cam = Camera.main;
            if (cam == null || Mouse.current == null) return false;
            overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            ray = cam.ScreenPointToRay(Mouse.current.position.ReadValue());
            return true;
        }

        private void HandleRay(Ray ray, bool pressed)
        {
            var grid = game.Grid;
            bool skyHit = grid.RaycastSky(ray, out Vector3 skyPoint);

            if (game.Preview.Active)
            {
                SetHover(null, null);
                if (!skyHit) { game.Preview.ClearHover(); ClearPointer(); if (pressed) game.Feedback.Error("Aim up at the sky layer to place Sky structures."); return; }
                var cell = grid.InsideAirspace(skyPoint) ? grid.CellAt(skyPoint) : null;
                game.Preview.Hover(cell, skyPoint);
                ShowPointer(ray.origin, cell != null ? cell.Position : skyPoint, game.Preview.Valid ? new Color(.4f, 1f, .6f) : new Color(1f, .4f, .35f));
                if (pressed) game.Preview.Confirm();
                return;
            }

            AirTower tower = null;
            AirEnemy enemy = null;
            Vector3 point = skyPoint;
            bool any = skyHit;
            if (Physics.Raycast(ray, out RaycastHit hit, MaxRayDistance, 1 << 0, QueryTriggerInteraction.Ignore))
            {
                tower = hit.collider.GetComponentInParent<AirTower>();
                enemy = tower == null ? hit.collider.GetComponentInParent<AirEnemy>() : null;
                if (tower != null || enemy != null || !skyHit) { point = hit.point; any = true; }
            }
            if (tower != null && !tower.Alive) tower = null;
            SetHover(tower, enemy);
            if (any) ShowPointer(ray.origin, point, tower != null ? new Color(.5f, .9f, 1f) : new Color(1f, 1f, 1f, .6f));
            else ClearPointer();

            if (!pressed) return;
            if (tower != null)
            {
                game.Build.Select(tower);
                game.Menu.ShowSelected();
                game.Feedback.Click();
            }
            else if (enemy != null)
            {
                game.Feedback.Text(enemy.DisplayName + "  " + Mathf.CeilToInt(enemy.Runtime.CurrentHealth) + " HP", enemy.AimPoint + Vector3.up, new Color(1f, .7f, .6f), .8f, 1.4f);
            }
            else if (game.Build.Selected != null) game.Build.Select(null);
        }

        private void SetHover(AirTower tower, AirEnemy enemy)
        {
            HoveredEnemy = enemy;
            if (HoveredTower == tower) return;
            HoveredTower = tower;
            if (tower != null && tower.Stats != null)
            {
                hoverRing.gameObject.SetActive(true);
                hoverRing.transform.position = tower.transform.position;
                bool aura = tower.Type != null && (tower.Type.Category == TowerDefence.Shared.StructureCategory.Support ||
                                                    tower.Type.Category == TowerDefence.Shared.StructureCategory.Defense);
                hoverRing.SetRadius(aura ? tower.Runtime.SupportRange : tower.Runtime.AttackRange);
            }
            else hoverRing.gameObject.SetActive(false);
        }

        // Range ring that stays on the selected structure (live: grows with radar range buffs).
        private void UpdateSelectionRing()
        {
            var selected = game.Build.Selected;
            bool show = selected != null && selected.Alive && selected.Stats != null;
            selectionRing.gameObject.SetActive(show);
            if (!show) return;
            selectionRing.transform.position = selected.transform.position;
            bool aura = selected.Type != null && (selected.Type.Category == TowerDefence.Shared.StructureCategory.Support ||
                                                  selected.Type.Category == TowerDefence.Shared.StructureCategory.Defense);
            selectionRing.SetRadius(aura ? selected.Runtime.SupportRange : selected.Runtime.AttackRange);
        }

        private void ShowPointer(Vector3 origin, Vector3 point, Color color)
        {
            HasPointer = true;
            PointerPoint = point;
            reticle.gameObject.SetActive(true);
            reticle.position = point;
            float distance = Vector3.Distance(origin, point);
            reticle.localScale = Vector3.one * Mathf.Clamp(distance * .012f, .05f, .6f);
            reticleRenderer.GetPropertyBlock(block);
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            reticleRenderer.SetPropertyBlock(block);
            // Our own laser reaches the sky layer; the XRI ray is tuned for menus.
            laser.enabled = XRActive;
            if (laser.enabled)
            {
                laser.SetPosition(0, origin);
                laser.SetPosition(1, point);
                laser.startColor = new Color(color.r, color.g, color.b, .15f);
                laser.endColor = new Color(color.r, color.g, color.b, .8f);
            }
        }

        private void ClearPointer()
        {
            HasPointer = false;
            if (reticle != null) reticle.gameObject.SetActive(false);
            if (laser != null) laser.enabled = false;
            SetHover(null, null);
        }
    }
}
