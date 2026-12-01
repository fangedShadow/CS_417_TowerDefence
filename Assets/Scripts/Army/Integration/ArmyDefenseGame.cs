using System;
using System.Linq;
using TowerDefence.Battlefield;
using TowerDefence.Shared;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TowerDefence.Army
{
    [Serializable] public sealed class ArmyWave
    {
        public int EnemyIndex, RouteStartIndex;
        public int Count = 5;
        public float Interval = 2;
        public float HealthMultiplier = 1, SpeedMultiplier = 1;
        public int RewardMoney = 60;
    }
    [Serializable] public sealed class ArmyWavePlan
    {
        public string Title;
        public bool Repeat;
        public ArmyWave[] Waves;
    }

    public sealed class ArmyDefenseGame : MonoBehaviour, IProductionActivity
    {
        public BattlefieldSession Session;
        public FactionRankData Ranks;
        public ConstructionController Construction;
        public GroundEnemySpawner Spawner;
        public GroundEnemySpawner RightSpawner;
        public BattlefieldRegions Regions;
        public ArmyOnboarding Tutorial;
        public bool TutorialComplete => Tutorial == null || !Tutorial.isActiveAndEnabled || Tutorial.Completed;
        public Transform ProjectileRoot;
        public Vector2Int[] BuildPads;
        public TextAsset EncounterChart;
        public TextAsset[] AvailableCharts;
        public ArmyLoot LootPrefab;
        public event Action<string, Vector3, bool> Notice;
        public event Action<int> WaveCleared;
        public int Kills { get; private set; }
        public int Breaches { get; private set; }
        public int TowersBuilt { get; private set; }
        public string NextThreat => plan == null || Victory ? "All waves cleared" :
            Spawner.EnemyPrefabs[CurrentWave.EnemyIndex].name + " x" + WaveEnemyCount;
        public int NextEnemyIndex => plan == null || Victory ? -1 : CurrentWave.EnemyIndex;
        public bool Campaign => plan != null && plan.Repeat;
        public bool AwaitingFactionChoice { get; private set; }
        public bool AwaitingFinalUnlock { get; private set; }
        public Faction FinalFaction { get; private set; }
        public int FactionsUnlocked => Enum.GetValues(typeof(Faction)).Cast<Faction>().Count(Session.FactionActive);
        public int ActiveCount => Lanes.Sum(lane => lane.ActiveCount);
        public int PendingCount => Lanes.Sum(lane => lane.PendingCount);
        public GroundEnemySpawner[] Lanes => RightSpawner != null ? new[] { Spawner, RightSpawner } : new[] { Spawner };
        public int SelectedPad { get; private set; }
        public int CompletedWaves { get; private set; }
        public bool WaveActive { get; private set; }
        public bool GameOver { get; private set; }
        public bool Victory => plan != null && !plan.Repeat && CompletedWaves >= plan.Waves.Length;
        public bool ProductionActive => isActiveAndEnabled && WaveActive && !GameOver && Spawner.Objective != null && Spawner.Objective.Health.IsAlive;
        public bool CanManage => initialized && !GameOver && !Victory && !AwaitingFactionChoice && !AwaitingFinalUnlock;
        public string Status { get; private set; } = "Build your defenses, then start a wave.";
        public string EncounterName => plan != null ? plan.Title : "No encounter";
        public int WaveCount => plan != null ? plan.Waves.Length : 0;
        private ArmyWavePlan plan;
        private Transform[] fullRoute;
        private Transform[] rightRoute;
        private ArmyWave CurrentWave => plan.Waves[Campaign ? CompletedWaves % plan.Waves.Length : Mathf.Min(CompletedWaves, plan.Waves.Length - 1)];
        private int Cycle => Campaign ? CompletedWaves / plan.Waves.Length : 0;
        private int WaveEnemyCount => Mathf.Min(32, CurrentWave.Count + Cycle * 2);
        private bool initialized, restarting;
        private int awardedRank = 1;

        private void Start() => Initialize();
        public void Initialize()
        {
            if (initialized) return;
            if (Session == null || Ranks == null || Construction == null || Spawner == null || Spawner.Objective == null || ProjectileRoot == null)
                throw new InvalidOperationException("Army defense scene has incomplete bindings.");
            fullRoute = (Transform[])Spawner.Waypoints.Clone();
            if (RightSpawner != null) rightRoute = (Transform[])RightSpawner.Waypoints.Clone();
            Session.BeginFactionSelection();
            Session.RegisterFaction(Faction.Army, Ranks);
            Session.Resources.Changed += OnResourcesChanged;
            if (Regions != null) { Regions.ResetRegions(); Regions.Unlock(Faction.Army); }
            foreach (var lane in Lanes)
            {
                lane.BindRewards(Session.Resources);
                lane.LootPrefab = LootPrefab;
                lane.Spawned += OnSpawned;
                lane.WaveCompleted += OnWaveCompleted;
            }
            Spawner.Objective.Health.Died += OnGameOver;
            Construction.Completed += OnConstructed;
            Construction.Feedback += OnFeedback;
            initialized = true;
            if (!LoadChart(EncounterChart)) throw new InvalidOperationException("Army encounter chart is invalid.");
        }

        public bool LoadChart(TextAsset chart)
        {
            if (WaveActive || CompletedWaves != 0 || GameOver || chart == null || fullRoute == null) return false;
            ArmyWavePlan candidate;
            try { candidate = JsonUtility.FromJson<ArmyWavePlan>(chart.text); }
            catch (ArgumentException) { return false; }
            if (candidate == null || candidate.Waves == null || candidate.Waves.Length == 0) return false;
            foreach (var wave in candidate.Waves)
                if (wave == null || wave.Count < 1 || wave.Count > 100 || wave.EnemyIndex < 0 || wave.EnemyIndex >= Spawner.EnemyPrefabs.Length ||
                    wave.RouteStartIndex < 0 || wave.RouteStartIndex >= fullRoute.Length - 2 ||
                    !float.IsFinite(wave.Interval) || wave.Interval < .1f ||
                    !float.IsFinite(wave.HealthMultiplier) || wave.HealthMultiplier < 1 ||
                    !float.IsFinite(wave.SpeedMultiplier) || wave.SpeedMultiplier < 1 || wave.SpeedMultiplier > 1.5f || wave.RewardMoney < 0)
                    return false;
            if (rightRoute != null && candidate.Waves.Any(w => w.RouteStartIndex >= rightRoute.Length - 2)) return false;
            plan = candidate;
            EncounterChart = chart;
            Status = "Encounter: " + candidate.Title + ". Build defenses before starting.";
            return true;
        }

        public bool StartNextWave()
        {
            if (!TutorialComplete) { Status = "Complete onboarding first. Use Resume tutorial."; Tutorial.ShowCurrent(); return false; }
            if (!CanManage || WaveActive || plan == null) return false;
            var wave = CurrentWave;
            Spawner.Waypoints = fullRoute.Skip(wave.RouteStartIndex).ToArray();
            Spawner.SpawnInterval = wave.Interval;
            int leftCount = RightSpawner != null ? (WaveEnemyCount + 1) / 2 : WaveEnemyCount;
            if (!Spawner.BeginWave(wave.EnemyIndex, leftCount)) { Status = "The lane cannot start this wave."; return false; }
            if (RightSpawner != null && WaveEnemyCount > 1)
            {
                RightSpawner.Waypoints = rightRoute.Skip(wave.RouteStartIndex).ToArray();
                RightSpawner.SpawnInterval = wave.Interval;
                if (!RightSpawner.BeginWave(wave.EnemyIndex, WaveEnemyCount / 2))
                { Spawner.StopAndClear(); Status = "The second road cannot start this wave."; return false; }
            }
            WaveActive = true;
            Status = "Wave " + (CompletedWaves + 1) + " underway.";
            return true;
        }

        private void OnSpawned(GroundEnemy enemy)
        {
            BindHealthBars(enemy.gameObject);
            var wave = CurrentWave;
            enemy.Runtime.ApplyDifficulty(wave.HealthMultiplier * (1 + Cycle * .15f), 1 + Cycle * .04f, 0, wave.SpeedMultiplier, 1, 1);
            enemy.GetComponent<GroundEnemyAttack>()?.Bind(this, ProjectileRoot);
            enemy.Killed += OnEnemyKilled;
            enemy.ReachedBase += OnBreach;
        }
        private void OnEnemyKilled(GroundEnemy enemy) { Kills++; }
        private void OnBreach(GroundEnemy enemy)
        {
            Breaches++;
            Notice?.Invoke("Base breached!", Spawner.Objective.transform.position, false);
        }

        private void OnWaveCompleted()
        {
            if (!WaveActive || GameOver || Lanes.Any(lane => lane.Running)) return;
            WaveActive = false;
            Session.Resources.AddMoney(CurrentWave.RewardMoney);
            Session.Resources.AddExp(20);
            Session.Resources.AddUpgradePoints(1);
            CompletedWaves++;
            if (Campaign && CompletedWaves == ArmyUx.FirstUnlockWave) AwaitingFactionChoice = true;
            if (Campaign && CompletedWaves == ArmyUx.FinalUnlockWave)
            {
                FinalFaction = Enum.GetValues(typeof(Faction)).Cast<Faction>().First(f => !Session.FactionActive(f));
                UnlockRegion(FinalFaction);
                AwaitingFinalUnlock = true;
            }
            if (AwaitingFactionChoice || AwaitingFinalUnlock) GetComponent<ArmyWorkflow>()?.Cancel();
            ClearProjectiles();
            Status = Victory ? "Victory! All Army waves cleared." : "Wave cleared. Repair, upgrade, or expand your defenses.";
            WaveCleared?.Invoke(CompletedWaves);
            Notice?.Invoke(Status, Spawner.Objective.transform.position, true);
        }
        public bool ChooseFactionUnlock(Faction faction)
        {
            if (!AwaitingFactionChoice || GameOver || faction == Faction.Army || Session.FactionActive(faction)) return false;
            UnlockRegion(faction); AwaitingFactionChoice = false;
            Status = faction + " regions unlocked. Prepare the next Army wave.";
            return true;
        }
        private void UnlockRegion(Faction faction)
        { Regions?.Unlock(faction); Session.RegisterFaction(faction); Notice?.Invoke(faction + " regions unlocked", Spawner.Objective.transform.position, true); }
        public void ConfirmFinalUnlock() { AwaitingFinalUnlock = false; }

        private void OnGameOver()
        {
            GetComponent<ArmyWorkflow>()?.Cancel();
            GameOver = true;
            WaveActive = false;
            foreach (var lane in Lanes) lane.StopAndClear();
            ClearProjectiles();
            Status = "Base destroyed. Restart to try a different defense.";
            Notice?.Invoke(Status, Spawner.Objective.transform.position, false);
        }

        public void SelectPad(int index)
        {
            if (index < 0 || index >= BuildPads.Length) return;
            SelectedPad = index;
            Construction.Select(Construction.Grid.Get(BuildPads[index])?.Structure);
        }

        public bool Build(int catalogIndex, int padIndex, out string reason)
        {
            if (!CanManage) { reason = "Restart after the encounter ends."; Status = reason; return false; }
            if (catalogIndex < 0 || catalogIndex >= Session.Catalog.Length || padIndex < 0 || padIndex >= BuildPads.Length)
            { reason = "Choose a valid tower and build pad."; return false; }
            SelectPad(padIndex);
            return Construction.TryBuild(Session.Catalog[catalogIndex], Construction.Grid.Get(BuildPads[padIndex]), Quaternion.identity, out reason);
        }
        public int RoadFor(Vector3 point)
        {
            float Distance(Transform[] route)
            {
                if (route == null) return float.MaxValue;
                float best = float.MaxValue;
                for (int i = 1; i < route.Length; i++)
                {
                    var a = route[i - 1].position; var delta = route[i].position - a;
                    if (delta.sqrMagnitude < .001f) continue;
                    best = Mathf.Min(best, Vector3.Distance(point, a + delta * Mathf.Clamp01(Vector3.Dot(point - a, delta) / delta.sqrMagnitude)));
                }
                return best;
            }
            return rightRoute != null && Distance(rightRoute) < Distance(fullRoute) ? 1 : 0;
        }
        private void OnResourcesChanged()
        {
            int rank = Session.RankNumberFor(Faction.Army);
            if (rank <= awardedRank) return;
            int earned = rank - awardedRank; awardedRank = rank;
            Session.Resources.AddUpgradePoints(earned);
            Notice?.Invoke("Promoted to " + Ranks.Ranks[rank - 1].Name + " / +" + earned + " Upgrade Points", transform.position, true);
        }

        public bool Upgrade(out string reason)
        {
            if (!CanManage) { reason = "Encounter ended."; return false; }
            return Construction.TryIndividualUpgrade(Construction.Selected, out reason);
        }
        public bool UpgradeBlueprint(int catalogIndex, out string reason)
        {
            if (!CanManage || catalogIndex < 0 || catalogIndex >= Session.Catalog.Length)
            { reason = "Choose an available blueprint."; return false; }
            return Construction.TryGlobalUpgrade(Session.Catalog[catalogIndex], out reason);
        }
        public bool Repair(out string reason)
        {
            if (!CanManage) { reason = "Encounter ended."; return false; }
            return Construction.TryRepair(Construction.Selected, out reason);
        }
        public bool Sell(out string reason)
        {
            if (!CanManage) { reason = "Encounter ended."; return false; }
            return Construction.TrySell(Construction.Selected, out reason);
        }

        private void OnFeedback(string message, bool success)
        {
            Status = message;
            if (!success) Notice?.Invoke(message, transform.position, false);
        }
        private void OnConstructed(ConstructionAction action, PlacedStructure structure, ConstructionDefinition entry, Vector3 point)
        {
            if (action == ConstructionAction.Built) TowersBuilt++;
            if (action == ConstructionAction.Built && structure != null)
            {
                int index = Array.IndexOf(BuildPads, structure.Cell.Definition.Coordinates);
                if (index >= 0) SelectedPad = index;
            }
            Notice?.Invoke(action == ConstructionAction.GlobalUpgrade ? "Blueprint upgraded" :
                action == ConstructionAction.IndividualUpgrade ? "Tower upgraded" : action.ToString(), point, true);
            if (structure == null || !structure.Alive) return;
            var tower = structure.Runtime;
            BindHealthBars(tower.gameObject);
            tower.GetComponent<ArmyWeapon>()?.Bind(this, ProjectileRoot);
            tower.GetComponent<ArmyFieldStation>()?.Bind(this);
            tower.GetComponent<ArmySupplyDepot>()?.Bind(Session.Resources, this);
            if (action == ConstructionAction.Built)
            {
                Tutorial?.OnBuilt();
                GetComponent<ArmyCommandBoard>()?.OnBuiltRole(Array.IndexOf(Session.Catalog, entry));
            }
        }
        private void BindHealthBars(GameObject actor)
        {
            var view = GetComponent<ArmyDefenseView>();
            if (view == null || view.Viewer == null) return;
            var board = GetComponent<ArmyCommandBoard>();
            foreach (var bar in actor.GetComponentsInChildren<GroundEnemyHealthBar>(true)) bar.Viewer = board != null ? board.ActiveWorldCamera : view.Viewer;
        }
        private void ClearProjectiles()
        {
            foreach (var shot in ProjectileRoot.GetComponentsInChildren<ArmyProjectile>())
            { shot.gameObject.SetActive(false); Destroy(shot.gameObject); }
        }
        public void Restart()
        {
            if (restarting) return;
            restarting = true;
            GetComponent<ArmyWorkflow>()?.Cancel();
            foreach (var lane in Lanes) lane.StopAndClear();
            ClearProjectiles();
            SceneManager.LoadSceneAsync(gameObject.scene.path, LoadSceneMode.Single);
        }
        private void OnDestroy()
        {
            if (!initialized) return;
            foreach (var lane in Lanes) if (lane != null) { lane.Spawned -= OnSpawned; lane.WaveCompleted -= OnWaveCompleted; }
            if (Spawner.Objective != null) Spawner.Objective.Health.Died -= OnGameOver;
            Construction.Completed -= OnConstructed;
            Construction.Feedback -= OnFeedback;
            Session.Resources.Changed -= OnResourcesChanged;
        }
    }
}
