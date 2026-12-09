using System;
using TowerDefence.Shared;
using UnityEngine;

namespace TowerDefence.AirForce
{
    // Every money-spending action for Sky structures: build, upgrade, repair, sell and targeting.
    // Each invalid action is caught here and explained to the player through AirFeedback.Error.
    public sealed class AirBuildController : MonoBehaviour
    {
        [Range(0, 1)] public float SellRefund = .6f;

        public AirTower Selected { get; private set; }
        public event Action<AirTower> SelectionChanged;
        public event Action<AirTower> Upgraded;
        public event Action<AirTower> Repaired;
        public event Action<AirTower> Sold;

        private AirGame game;
        private void Awake() => game = GetComponent<AirGame>();

        // ---------- Buying ----------
        public bool CanBuy(AirTowerType type, out string reason)
        {
            reason = string.Empty;
            if (!game.CanManage) { reason = "Game over. Restart to build again."; return false; }
            if (type == null || !type.HasLevel(1)) { reason = "That structure is not available."; return false; }
            if (!game.IsUnlocked(type)) { reason = type.DisplayName + " unlocks at " + type.UnlockExp + " EXP (you have " + game.TotalExpEarned + ")."; return false; }
            int cost = type.Stats(1).PurchaseCost;
            if (!game.Resources.CanAfford(cost)) { reason = "Not enough money: " + type.DisplayName + " costs $" + cost + "."; return false; }
            return true;
        }

        public bool ValidateCell(AirTowerType type, AirCell cell, Vector3 pointer, out string reason, out CellLook look)
        {
            look = CellLook.Invalid;
            if (!CanBuy(type, out reason)) return false;
            if (cell == null || !game.Grid.InsideAirspace(pointer)) { reason = "Outside the battlefield airspace. Aim above the map."; return false; }
            if (cell.Occupied) { look = CellLook.Occupied; reason = "That sky cell already holds a " + cell.Tower.DisplayName + "."; return false; }
            if (cell.InLane) { look = CellLook.Lane; reason = "Keep the enemy flight lanes clear."; return false; }
            if (cell.InBaseAirspace) { reason = "Airspace above the headquarters is restricted."; return false; }
            look = CellLook.Valid;
            reason = string.Empty;
            return true;
        }

        public bool TryBuild(AirTowerType type, AirCell cell, Vector3 pointer)
        {
            if (!ValidateCell(type, cell, pointer, out string reason, out _)) return Fail(reason, pointer);
            var stats = type.Stats(1);
            if (!game.Resources.SpendMoney(stats.PurchaseCost)) return Fail("Not enough money.", pointer);
            var tower = Spawn(type, 1, cell, Quaternion.LookRotation(Flat(game.BaseAimPoint - cell.Position)));
            if (tower == null) { game.Resources.AddMoney(stats.PurchaseCost); return Fail("Structure prefab missing.", pointer); }
            tower.InvestedMoney = stats.PurchaseCost;
            game.Feedback.Built(tower, stats.PurchaseCost);
            game.ReportTowerBuilt(tower);
            Select(tower);
            return true;
        }

        private static Vector3 Flat(Vector3 v) { v.y = 0; return v.sqrMagnitude < .01f ? Vector3.forward : v; }

        private AirTower Spawn(AirTowerType type, int level, AirCell cell, Quaternion rotation)
        {
            var prefab = type.Level(level).Prefab;
            if (prefab == null) return null;
            var instance = Instantiate(prefab, cell.Position, rotation, game.TowerRoot);
            instance.name = type.DisplayName + " L" + level;
            var tower = instance.GetComponent<AirTower>();
            if (tower == null) { Destroy(instance); return null; }
            tower.Type = type;
            tower.Level = level;
            tower.Cell = cell;
            cell.Tower = tower;
            return tower;
        }

        // ---------- Upgrading ----------
        public bool CanUpgrade(AirTower tower, out string reason, out int cost)
        {
            cost = 0;
            if (!CheckManaged(tower, out reason)) return false;
            if (!tower.Type.HasLevel(tower.Level + 1)) { reason = tower.DisplayName + " is already at maximum level."; return false; }
            cost = tower.Stats.UpgradeCost;
            int exp = tower.Type.Level(tower.Level + 1).RequiredExp;
            if ((game.SharedCampaign?game.Resources.Exp:game.TotalExpEarned) < exp) { reason = "Level " + (tower.Level + 1) + " unlocks at " + exp + " EXP (you have " + game.TotalExpEarned + ")."; return false; }
            if (!game.Resources.CanAfford(cost)) { reason = "Not enough money: the upgrade costs $" + cost + "."; return false; }
            return true;
        }

        public bool TryUpgrade(AirTower tower)
        {
            Vector3 where = tower != null ? tower.transform.position : game.Input.PointerPoint;
            if (!CanUpgrade(tower, out string reason, out int cost)) return Fail(reason, where);
            if (!game.Resources.SpendMoney(cost)) return Fail("Not enough money.", where);
            float healthFraction = tower.Health.CurrentHealth / tower.Health.MaxHealth;
            var cell = tower.Cell;
            var mode = tower.TargetMode;
            var rotation = tower.Body.rotation;
            int invested = tower.InvestedMoney + cost;
            var type = tower.Type;
            int level = tower.Level + 1;
            tower.Retire();
            Destroy(tower.gameObject);
            var replacement = Spawn(type, level, cell, Quaternion.Euler(0, rotation.eulerAngles.y, 0));
            if (replacement == null) return Fail("Upgrade prefab missing.", where);
            replacement.TargetMode = mode;
            replacement.InvestedMoney = invested;
            // Health percentage carries over; a damaged structure stays damaged.
            replacement.Health.PreserveReplacementHealth(healthFraction);
            game.Feedback.UpgradedTower(replacement, cost);
            Upgraded?.Invoke(replacement);
            Select(replacement);
            game.NotifyChanged();
            return true;
        }

        // ---------- Repairing ----------
        public int RepairCost(AirTower tower)
        {
            if (tower == null || !tower.Alive) return 0;
            float missing = 1 - tower.Health.CurrentHealth / tower.Health.MaxHealth;
            if (missing <= 0.0001f) return 0;
            return Mathf.Max(game.Config.MinimumRepairCost, Mathf.CeilToInt(tower.Stats.RepairCost * missing * 2));
        }

        public bool CanRepair(AirTower tower, out string reason, out int cost)
        {
            cost = 0;
            if (!CheckManaged(tower, out reason)) return false;
            cost = RepairCost(tower);
            if (cost <= 0) { reason = tower.DisplayName + " is already at full health."; return false; }
            if (!game.Resources.CanAfford(cost)) { reason = "Not enough money: repairs cost $" + cost + "."; return false; }
            return true;
        }

        public bool TryRepair(AirTower tower)
        {
            Vector3 where = tower != null ? tower.transform.position : game.Input.PointerPoint;
            if (!CanRepair(tower, out string reason, out int cost)) return Fail(reason, where);
            if (!game.Resources.SpendMoney(cost)) return Fail("Not enough money.", where);
            tower.Health.Repair(tower.Health.MaxHealth);
            game.Feedback.RepairedTower(tower, cost);
            Repaired?.Invoke(tower);
            game.NotifyChanged();
            return true;
        }

        // ---------- Selling ----------
        public int SellValue(AirTower tower)
        {
            if (tower == null) return 0;
            // Stats SellValue is the authored refund; damaged structures are worth proportionally less.
            float health = tower.Health != null ? tower.Health.CurrentHealth / tower.Health.MaxHealth : 1;
            int authored = tower.Stats != null ? tower.Stats.SellValue : Mathf.RoundToInt(tower.InvestedMoney * SellRefund);
            return Mathf.RoundToInt(authored * Mathf.Lerp(.5f, 1f, health));
        }

        public bool CanSell(AirTower tower, out string reason, out int value)
        {
            value = 0;
            if (!CheckManaged(tower, out reason)) return false;
            if (game.State == AirGameState.WaveActive) { reason = "Structures can only be sold between waves."; return false; }
            value = SellValue(tower);
            return true;
        }

        public bool TrySell(AirTower tower)
        {
            Vector3 where = tower != null ? tower.transform.position : game.Input.PointerPoint;
            if (!CanSell(tower, out string reason, out int value)) return Fail(reason, where);
            if (Selected == tower) Select(null);
            tower.Retire();
            game.Resources.AddMoney(value);
            game.Feedback.SoldTower(tower, value);
            Sold?.Invoke(tower);
            Destroy(tower.gameObject);
            game.NotifyChanged();
            return true;
        }

        // ---------- Targeting priority ----------
        public void CycleTargeting(AirTower tower)
        {
            if (!CheckManaged(tower, out string reason)) { Fail(reason, game.Input.PointerPoint); return; }
            if (tower.GetComponent<AirGunship>() == null && tower.GetComponent<AirBomber>() == null)
            {
                Fail(tower.Type.DisplayName + " has no weapon to retarget.", tower.transform.position);
                return;
            }
            tower.TargetMode = (AirTargetMode)(((int)tower.TargetMode + 1) % 4);
            game.Feedback.Confirm("Targeting: " + tower.TargetMode, tower.transform.position);
            game.NotifyChanged();
        }

        // ---------- Selection ----------
        public void Select(AirTower tower)
        {
            if (tower != null && !tower.Alive) tower = null;
            Selected = tower;
            SelectionChanged?.Invoke(tower);
            game.NotifyChanged();
        }

        private bool CheckManaged(AirTower tower, out string reason)
        {
            reason = string.Empty;
            if (!game.CanManage) { reason = "Game over. Restart to manage structures."; return false; }
            if (tower == null || !tower.Alive) { reason = "Select a Sky structure first."; return false; }
            return true;
        }

        private bool Fail(string reason, Vector3 where)
        {
            game.Feedback.Error(reason, where);
            return false;
        }
    }
}
