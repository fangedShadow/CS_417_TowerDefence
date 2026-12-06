using System;
using UnityEngine;

namespace TowerDefence.AirForce
{
    // Placement mode: a translucent ghost of the chosen structure snaps to sky cells, the grid
    // lights up green/red/purple/orange, flight lanes are drawn, and the range ring is shown.
    public sealed class AirPlacementPreview : MonoBehaviour
    {
        public AirTowerType Type { get; private set; }
        public AirCell Hovered { get; private set; }
        public bool Active => Type != null;
        public bool Valid { get; private set; }
        public string Reason { get; private set; } = string.Empty;
        public event Action<AirTowerType> Began;
        public event Action Ended;
        public event Action Changed;
        public GameObject Ghost=>ghost;

        private AirGame game;
        private GameObject ghost;
        private Renderer[] ghostRenderers = new Renderer[0];
        private AirRangeRing ring;
        private TMPro.TextMeshPro label;
        private Vector3 pointer;
        private float refreshTimer;

        private void Awake() => game = GetComponent<AirGame>();

        public void Begin(AirTowerType type)
        {
            if (!game.Build.CanBuy(type, out string reason))
            {
                game.Feedback.Error(reason);
                return;
            }
            Cancel();
            Type = type;
            game.Build.Select(null);
            ghost = BuildGhost(type.Level(1).Prefab);
            ghostRenderers = ghost.GetComponentsInChildren<Renderer>();
            ring = AirRangeRing.Create(ghost.transform, game.Config.LineMaterial, new Color(.4f, 1f, .6f, .8f));
            var stats = type.Stats(1);
            float radius = type.Category == TowerDefence.Shared.StructureCategory.Support ||
                           type.Category == TowerDefence.Shared.StructureCategory.Defense ? stats.SupportRange : stats.AttackRange;
            ring.SetRadius(radius);
            label = AirFloatingText.CreateLabel(ghost.transform, new Vector3(0, 3.2f, 0));
            ghost.SetActive(false);
            game.Grid.ShowMarkers(true);
            RefreshMarkers();
            game.Feedback.Click();
            Began?.Invoke(type);
        }

        // A visual-only copy: meshes and materials, no colliders or gameplay scripts.
        private static GameObject BuildGhost(GameObject prefab)
        {
            var root = new GameObject("PlacementGhost");
            root.layer = 2;
            Copy(prefab.transform, root.transform);
            return root;
        }

        private static void Copy(Transform source, Transform target)
        {
            foreach (Transform child in source)
            {
                var copy = new GameObject(child.name);
                copy.layer = 2;
                copy.transform.SetParent(target, false);
                copy.transform.localPosition = child.localPosition;
                copy.transform.localRotation = child.localRotation;
                copy.transform.localScale = child.localScale;
                var filter = child.GetComponent<MeshFilter>();
                var renderer = child.GetComponent<MeshRenderer>();
                if (filter != null && renderer != null)
                {
                    copy.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                    var r = copy.AddComponent<MeshRenderer>();
                    r.sharedMaterials = renderer.sharedMaterials;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                Copy(child, copy.transform);
            }
        }

        public void Hover(AirCell cell, Vector3 point)
        {
            if (!Active) return;
            pointer = point;
            if (cell == Hovered && ghost != null && ghost.activeSelf) return;
            Hovered = cell;
            Refresh();
        }

        public void ClearHover()
        {
            if (!Active) return;
            Hovered = null;
            if (ghost != null) ghost.SetActive(false);
        }

        private void Update()
        {
            if (!Active) return;
            // Money or EXP can change mid-placement; keep colours honest.
            refreshTimer -= Time.unscaledDeltaTime;
            if (refreshTimer <= 0) { refreshTimer = .25f; RefreshMarkers(); Refresh(); }
        }

        private void Refresh()
        {
            if (!Active || ghost == null) return;
            Valid = game.Build.ValidateCell(Type, Hovered, Hovered != null ? Hovered.Position : pointer, out string reason, out _);
            Reason = Valid ? "Trigger to build ($" + Type.Stats(1).PurchaseCost + ")" : reason;
            ghost.SetActive(Hovered != null);
            if (Hovered == null) return;
            ghost.transform.position = Hovered.Position;
            var toBase = game.BaseAimPoint - Hovered.Position; toBase.y = 0;
            if (toBase.sqrMagnitude > .01f) ghost.transform.rotation = Quaternion.LookRotation(toBase);
            var material = Valid ? game.Config.GhostValid : game.Config.GhostInvalid;
            foreach (var r in ghostRenderers)
            {
                if (r == null || r is LineRenderer) continue;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = material;
                r.sharedMaterials = mats;
            }
            Changed?.Invoke();
            if (ring != null) ring.SetColor(Valid ? new Color(.4f, 1f, .6f, .8f) : new Color(1f, .35f, .3f, .8f));
            if (label != null)
            {
                label.text = Reason;
                label.color = Valid ? new Color(.6f, 1f, .7f) : new Color(1f, .55f, .5f);
            }
        }

        private void RefreshMarkers()
        {
            if (!Active) return;
            foreach (var cell in game.Grid.Cells)
            {
                game.Build.ValidateCell(Type, cell, cell.Position, out _, out var look);
                game.Grid.SetLook(cell, look);
            }
        }

        public bool Confirm()
        {
            if (!Active) return false;
            if (Hovered == null)
            {
                game.Feedback.Error("Aim at a sky cell above the battlefield.", pointer);
                return false;
            }
            var type = Type;
            if (!game.Build.TryBuild(type, Hovered, Hovered.Position)) return false;
            End();
            return true;
        }

        public void Cancel()
        {
            if (!Active) return;
            End();
            game.Feedback.Click();
        }

        private void End()
        {
            if (ghost != null) Destroy(ghost);
            ghost = null; ring = null; label = null;
            ghostRenderers = new Renderer[0];
            Type = null; Hovered = null; Valid = false; Reason = string.Empty;
            game.Grid.ShowMarkers(false);
            Ended?.Invoke();
        }
    }
}
