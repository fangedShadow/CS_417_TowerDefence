using TowerDefence.Battlefield;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TowerDefence.Army
{
    public sealed class ArmyDefenseView : MonoBehaviour
    {
        public ArmyDefenseGame Game;
        public Camera Viewer;
        private int towerIndex;
        private Vector3 overviewPosition;
        private Quaternion overviewRotation;
        private float overviewSize;
        private Vector2 scroll;
        private void Start()
        {
            overviewPosition = Viewer.transform.position;
            overviewRotation = Viewer.transform.rotation;
            overviewSize = Viewer.orthographicSize;
        }
        private void Update()
        {
            if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame || Mouse.current.position.ReadValue().x < 355) return;
            if (!Physics.Raycast(Viewer.ScreenPointToRay(Mouse.current.position.ReadValue()), out var hit, 500)) return;
            var pad = hit.collider.GetComponentInParent<ArmyBuildPad>();
            if (pad != null) { Game.SelectPad(pad.Index); return; }
            var structure = hit.collider.GetComponentInParent<PlacedStructure>();
            if (structure != null)
                for (int i = 0; i < Game.BuildPads.Length; i++)
                    if (Game.BuildPads[i] == structure.Cell.Definition.Coordinates) { Game.SelectPad(i); break; }
        }
        private void OnGUI()
        {
            if (Game == null || Game.Session == null) return;
            GUILayout.BeginArea(new Rect(12, 12, 340, Screen.height - 24), GUI.skin.box);
            scroll = GUILayout.BeginScrollView(scroll);
            GUILayout.Label("ARMY DEFENSE");
            GUILayout.Label(Game.EncounterName + "  /  " + Game.CompletedWaves + " of " + Game.WaveCount + " cleared");
            var resources = Game.Session.Resources;
            GUILayout.Label($"Money {resources.Money}   EXP {resources.Exp}   Upgrades {resources.UpgradePoints}");
            GUILayout.Label("Base: " + (Game.Spawner.Objective != null ? Game.Spawner.Objective.Health.CurrentHealth.ToString("0") : "0"));
            GUILayout.Label($"Enemies: {Game.ActiveCount} active / {Game.PendingCount} incoming");
            GUILayout.Space(8);
            for (int i = 0; i < Game.Session.Catalog.Length; i++)
            {
                var entry = Game.Session.Catalog[i];
                if (GUILayout.Toggle(towerIndex == i, entry.DisplayName + "  /  " + entry.Tiers[Game.Session.GlobalTier(entry)].Stats.PurchaseCost, "Button")) towerIndex = i;
            }
            GUILayout.Space(8);
            GUILayout.Label("Select a corner-marked build site or use the arrows.");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("<")) Game.SelectPad((Game.SelectedPad + Game.BuildPads.Length - 1) % Game.BuildPads.Length);
            GUILayout.Label("Pad " + (Game.SelectedPad + 1) + " / " + Game.BuildPads.Length);
            if (GUILayout.Button(">")) Game.SelectPad((Game.SelectedPad + 1) % Game.BuildPads.Length);
            GUILayout.EndHorizontal();
            if (GUILayout.Button("Focus selected pad"))
            {
                var point = Game.Construction.Grid.World(Game.Construction.Grid.Get(Game.BuildPads[Game.SelectedPad]));
                Viewer.transform.position = point + new Vector3(2, 18, -10);
                Viewer.transform.LookAt(point);
                Viewer.orthographicSize = 12;
            }
            if (GUILayout.Button("Battlefield overview"))
            { Viewer.transform.SetPositionAndRotation(overviewPosition, overviewRotation); Viewer.orthographicSize = overviewSize; }
            bool wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && Game.CanManage;
            if (GUILayout.Button("Build on selected pad")) Game.Build(towerIndex, Game.SelectedPad, out _);
            var selected = Game.Construction.Selected;
            if (selected != null && selected.Alive)
            {
                GUILayout.Label(selected.Definition.DisplayName + "  L" + (selected.TierIndex + 1));
                GUILayout.Label($"Health {selected.Runtime.CurrentHealth:0}/{selected.Runtime.Health.MaxHealth:0}   Damage {selected.Runtime.Damage:0}");
                if (GUILayout.Button("Upgrade selected")) Game.Upgrade(out _);
                if (GUILayout.Button("Repair selected  /  " + selected.Runtime.Stats.RepairCost)) Game.Repair(out _);
                if (GUILayout.Button("Sell selected  /  +" + selected.Runtime.Stats.SellValue)) Game.Sell(out _);
            }
            GUI.enabled = wasEnabled && Game.CanManage && !Game.WaveActive;
            if (GUILayout.Button("Start next wave")) Game.StartNextWave();
            GUI.enabled = wasEnabled;
            if (Game.CompletedWaves == 0 && !Game.WaveActive && !Game.GameOver && Game.AvailableCharts != null)
                foreach (var chart in Game.AvailableCharts)
                    if (GUILayout.Button("Encounter: " + chart.name)) Game.LoadChart(chart);
            if (GUILayout.Button("Restart encounter")) Game.Restart();
            if (GUILayout.Button("Quit"))
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }
            GUILayout.Space(8);
            GUILayout.Label(Game.Status);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }
    }
}
