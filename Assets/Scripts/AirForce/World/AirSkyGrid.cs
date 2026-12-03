using System.Collections.Generic;
using UnityEngine;

namespace TowerDefence.AirForce
{
    public sealed class AirCell
    {
        public Vector2Int Coord;
        public Vector3 Position;
        public bool InLane;
        public bool InBaseAirspace;
        public AirTower Tower;
        public Renderer Marker;
        public bool Occupied => Tower != null;
    }

    public enum CellLook { Hidden, Valid, Invalid, Occupied, Lane }

    // The Sky faction's placement grid: one flat layer of cells at the shared sky height,
    // covering the whole battlefield. Flight lanes and the airspace over the HQ stay clear.
    public sealed class AirSkyGrid : MonoBehaviour
    {
        private AirGame game;
        private AirCell[,] cells;
        private int countX, countZ;
        private Transform markerRoot;
        private readonly List<LineRenderer> laneLines = new List<LineRenderer>();
        public AirFlightRoute[] Routes { get; private set; } = new AirFlightRoute[0];
        public float Height => game.Config.SkyHeight;
        public float CellSize => game.Config.CellSize;
        public IEnumerable<AirCell> Cells { get { foreach (var c in cells) yield return c; } }

        private void Awake()
        {
            game = GetComponent<AirGame>();
            Routes = GetComponentsInChildren<AirFlightRoute>();
            var config = game.Config;
            foreach (var route in Routes) route.Build(config.SkyHeight);
            countX = Mathf.FloorToInt((config.GridMax.x - config.GridMin.x) / config.CellSize) + 1;
            countZ = Mathf.FloorToInt((config.GridMax.y - config.GridMin.y) / config.CellSize) + 1;
            cells = new AirCell[countX, countZ];
            Vector3 basePoint = game.Base != null ? game.Base.transform.position : Vector3.zero;
            for (int x = 0; x < countX; x++)
            for (int z = 0; z < countZ; z++)
            {
                var position = new Vector3(config.GridMin.x + x * config.CellSize, config.SkyHeight, config.GridMin.y + z * config.CellSize);
                var cell = new AirCell { Coord = new Vector2Int(x, z), Position = position };
                foreach (var route in Routes)
                    if (route.Built && route.HorizontalDistance(position) < config.LaneHalfWidth + config.CellSize * .3f) { cell.InLane = true; break; }
                cell.InBaseAirspace = new Vector2(position.x - basePoint.x, position.z - basePoint.z).magnitude < config.BaseNoBuildRadius;
                cells[x, z] = cell;
            }
        }

        public AirCell Get(int x, int z) => x >= 0 && z >= 0 && x < countX && z < countZ ? cells[x, z] : null;

        public AirCell CellAt(Vector3 world)
        {
            var config = game.Config;
            int x = Mathf.RoundToInt((world.x - config.GridMin.x) / config.CellSize);
            int z = Mathf.RoundToInt((world.z - config.GridMin.y) / config.CellSize);
            return Get(x, z);
        }

        // Where a ray meets the sky layer, or false if it points away from it.
        public bool RaycastSky(Ray ray, out Vector3 point)
        {
            var plane = new Plane(Vector3.up, new Vector3(0, Height, 0));
            if (plane.Raycast(ray, out float enter) && enter > 0 && enter < 500)
            {
                point = ray.GetPoint(enter);
                return true;
            }
            point = default;
            return false;
        }

        public bool InsideAirspace(Vector3 world)
        {
            var config = game.Config;
            float half = config.CellSize * .5f;
            return world.x >= config.GridMin.x - half && world.x <= config.GridMax.x + half &&
                   world.z >= config.GridMin.y - half && world.z <= config.GridMax.y + half;
        }

        public IEnumerable<AirCell> Neighbours(AirCell cell, float radius)
        {
            int reach = Mathf.CeilToInt(radius / CellSize);
            for (int x = cell.Coord.x - reach; x <= cell.Coord.x + reach; x++)
            for (int z = cell.Coord.y - reach; z <= cell.Coord.y + reach; z++)
            {
                var other = Get(x, z);
                if (other != null && other != cell && Vector3.Distance(other.Position, cell.Position) <= radius) yield return other;
            }
        }

        // ---------- Visuals shown only while placing ----------
        private void EnsureMarkers()
        {
            if (markerRoot != null) return;
            markerRoot = new GameObject("SkyGridMarkers").transform;
            markerRoot.SetParent(transform, false);
            foreach (var cell in cells)
            {
                var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name = "SkyCell " + cell.Coord;
                Destroy(quad.GetComponent<Collider>());
                quad.layer = 2;
                quad.transform.SetParent(markerRoot, false);
                quad.transform.position = cell.Position - Vector3.up * .05f;
                quad.transform.rotation = Quaternion.Euler(90, 0, 0);
                quad.transform.localScale = Vector3.one * (CellSize * .86f);
                cell.Marker = quad.GetComponent<Renderer>();
                cell.Marker.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                cell.Marker.receiveShadows = false;
            }
            foreach (var route in Routes)
            {
                if (!route.Built) continue;
                var line = new GameObject("LanePreview " + route.name).AddComponent<LineRenderer>();
                line.transform.SetParent(markerRoot, false);
                line.sharedMaterial = game.Config.LineMaterial;
                line.widthMultiplier = .35f;
                line.startColor = line.endColor = new Color(1f, .3f, .15f, .9f);
                line.positionCount = route.Samples.Count;
                for (int i = 0; i < route.Samples.Count; i++) line.SetPosition(i, route.Samples[i] + Vector3.up * .1f);
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                laneLines.Add(line);
            }
            markerRoot.gameObject.SetActive(false);
        }

        public void ShowMarkers(bool visible)
        {
            if (visible) EnsureMarkers();
            if (markerRoot != null) markerRoot.gameObject.SetActive(visible);
        }

        public void SetLook(AirCell cell, CellLook look)
        {
            if (cell == null || cell.Marker == null) return;
            var config = game.Config;
            cell.Marker.enabled = look != CellLook.Hidden;
            cell.Marker.sharedMaterial = look == CellLook.Valid ? config.CellValid :
                look == CellLook.Occupied ? config.CellOccupied :
                look == CellLook.Lane ? config.CellLane : config.CellInvalid;
        }
    }
}
