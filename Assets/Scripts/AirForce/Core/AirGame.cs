using System;
using System.Collections.Generic;
using TowerDefence.Shared;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TowerDefence.AirForce
{
    public enum AirGameState { Preparation, WaveActive, GameOver }

    // Owns the air session: money/EXP, the shared base, game state and the events every
    // other air system listens to. All air systems live on this same GameObject.
    [DefaultExecutionOrder(-200)]
    public sealed class AirGame : MonoBehaviour
    {
        public static AirGame Instance { get; private set; }

        public AirFactionConfig Config;
        public bool SharedCampaign;
        public event Action<AirEnemy> CampaignEnemyKilled;
        [Tooltip("The shared Battlefield headquarters. Found automatically when left empty.")]
        public CenterBase Base;
        [Tooltip("Point that breaching aircraft dive into. Defaults to the base itself.")]
        public Transform BaseAim;

        public AirSkyGrid Grid { get; private set; }
        public AirBuildController Build { get; private set; }
        public AirPlacementPreview Preview { get; private set; }
        public AirWaveDirector Waves { get; private set; }
        public AirInput Input { get; private set; }
        public AirCommandMenu Menu { get; private set; }
        public AirTutorials Tutorials { get; private set; }
        public AirFeedback Feedback { get; private set; }
        public Transform TowerRoot { get; private set; }
        public Transform EnemyRoot { get; private set; }
        public Transform ProjectileRoot { get; private set; }

        public PlayerResources Resources { get; private set; }
        public AirGameState State { get; private set; } = AirGameState.Preparation;
        public int Kills { get; private set; }
        public int Breaches { get; private set; }
        public int TowersBuilt { get; private set; }
        private int earnedExp;
        public int TotalExpEarned => SharedCampaign&&Resources!=null?Resources.Exp:earnedExp;
        public bool Endless { get; private set; }
        public Func<bool> CampaignCanManage,CampaignFactionActive,CampaignPrimary;
        public bool CanManage => State != AirGameState.GameOver&&(!SharedCampaign||CampaignCanManage==null||CampaignCanManage());

        public event Action Changed;
        public event Action<AirGameState> StateChanged;
        public event Action<int> WaveStarted;
        public event Action<int> WaveCleared;
        public event Action<AirEnemy> EnemyKilled;
        public event Action<AirEnemy> BaseBreached;
        public event Action<AirTower> TowerBuilt;
        public event Action<AirTower> TowerDestroyed;
        public event Action<AirTowerType> TypeUnlocked;
        public event Action BaseDamaged;

        private readonly HashSet<AirTowerType> announcedUnlocks = new HashSet<AirTowerType>();
        private bool restarting;
        private bool victoryShown;

        private void Awake()
        {
            Instance = this;
            Grid = GetComponent<AirSkyGrid>();
            Build = GetComponent<AirBuildController>();
            Preview = GetComponent<AirPlacementPreview>();
            Waves = GetComponent<AirWaveDirector>();
            Input = GetComponent<AirInput>();
            Menu = GetComponent<AirCommandMenu>();
            Tutorials = GetComponent<AirTutorials>();
            Feedback = GetComponent<AirFeedback>();
            TowerRoot = Root("AirTowers");
            EnemyRoot = Root("AirEnemies");
            ProjectileRoot = Root("AirProjectiles");

            if (Base == null) Base = FindAnyObjectByType<CenterBase>();
            if (BaseAim == null && Base != null) BaseAim = Base.transform;
            Resources = new PlayerResources(Config != null ? Config.StartingMoney : 300);
            Resources.Changed += OnResourcesChanged;
            foreach (var type in Config.Towers)
                if (type != null && type.UnlockExp <= 0) announcedUnlocks.Add(type);
            AirEnemy.Active.Clear();
            AirTower.Active.Clear();
            EnemyMissile.Active.Clear();
        }

        private void Start()
        {
            if(SharedCampaign)return;
            if (Base != null)
            {
                Base.Health.Damaged += OnBaseDamaged;
                Base.Health.Died += OnBaseDestroyed;
            }
            else Debug.LogError("[Air Force] No CenterBase found in the scene. Enemies will have nothing to attack.");
            Waves.WaveCleared += OnWaveCleared;
            SetState(AirGameState.Preparation);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if(Resources!=null)Resources.Changed-=OnResourcesChanged;
            if(SharedCampaign)return;
            if (Base != null)
            {
                Base.Health.Damaged -= OnBaseDamaged;
                Base.Health.Died -= OnBaseDestroyed;
            }
        }

        private Transform Root(string name)
        {
            var existing = transform.Find(name);
            if (existing != null) return existing;
            var root = new GameObject(name).transform;
            root.SetParent(transform, false);
            return root;
        }

        public void JoinCampaign(PlayerResources resources, CenterBase objective, Transform aim)
        {
            Resources.Changed-=OnResourcesChanged;
            Resources=resources;Resources.Changed+=OnResourcesChanged;
            Base=objective;BaseAim=aim;
        }
        public void EnableCampaignPresentation()
        {
            Preview=GetComponent<AirPlacementPreview>()??gameObject.AddComponent<AirPlacementPreview>();
            Input=GetComponent<AirInput>()??gameObject.AddComponent<AirInput>();
            Tutorials=GetComponent<AirTutorials>()??gameObject.AddComponent<AirTutorials>();
        }
        public void ReportCampaignWaveStarted(int wave)=>WaveStarted?.Invoke(wave);
        public void ReportCampaignWaveCleared(int wave)
        {
            WaveCleared?.Invoke(wave);
            if(CampaignPrimary!=null&&CampaignPrimary()&&wave>=Config.CampaignWaves&&!victoryShown)
            {
                victoryShown=true;
                Tutorials.ShowModal("Airspace secured!","You held the skies for "+wave+" waves. Keep going in Endless mode or restart the campaign.","Continue (Endless)",()=>{Endless=true;NotifyChanged();},"Restart",Restart);
            }
        }
        public void RefreshCampaignUnlocks()=>OnResourcesChanged();
        public void SyncCampaignState(bool active, bool gameOver) => SetState(gameOver?AirGameState.GameOver:active?AirGameState.WaveActive:AirGameState.Preparation);

        public Vector3 BaseAimPoint => BaseAim != null ? BaseAim.position : Vector3.zero;
        public float BaseHealthFraction => Base != null ? Base.Health.CurrentHealth / Base.Health.MaxHealth : 0;

        public bool IsUnlocked(AirTowerType type, int level = 1) =>
            type != null && type.HasLevel(level) && (SharedCampaign?Resources.Exp:TotalExpEarned) >= type.Level(level).RequiredExp;

        // ---------- Waves ----------
        public bool TryStartWave()
        {
            if (SharedCampaign) return false;
            if (State == AirGameState.GameOver) { Feedback.Error("Game over. Restart to play again."); return false; }
            if (State == AirGameState.WaveActive) { Feedback.Error("A wave is already in progress."); return false; }
            if (AirTower.Active.Count == 0) { Feedback.Error("Build at least one Sky structure before launching a wave."); return false; }
            Preview.Cancel();
            int wave = Waves.CurrentWave + 1;
            Waves.Begin(wave);
            SetState(AirGameState.WaveActive);
            Feedback.WaveStarted(wave);
            WaveStarted?.Invoke(wave);
            return true;
        }

        private void OnWaveCleared(int wave)
        {
            if (State != AirGameState.WaveActive) return;
            int money = Config.WaveBonusMoney + Config.WaveBonusMoneyPerWave * wave;
            int exp = Config.WaveBonusExp + Config.WaveBonusExpPerWave * wave;
            Resources.AddMoney(money);
            GrantExp(exp);
            SetState(AirGameState.Preparation);
            Feedback.WaveCleared(wave, money, exp);
            WaveCleared?.Invoke(wave);
            if (wave >= Config.CampaignWaves && !victoryShown)
            {
                victoryShown = true;
                Tutorials.ShowModal("Airspace secured!",
                    "You held the skies for " + wave + " waves.\n\nKeep going in Endless mode to see how high you can climb, or restart the campaign.",
                    "Continue (Endless)", () => { Endless = true; NotifyChanged(); },
                    "Restart", Restart);
            }
        }

        // ---------- Combat events ----------
        public void ReportKill(AirEnemy enemy)
        {
            if (State == AirGameState.GameOver) return;
            Kills++;
            int money = enemy.Runtime.MoneyReward, exp = enemy.Runtime.ExpReward;
            Resources.AddMoney(money);
            GrantExp(exp);
            Feedback.EnemyDestroyed(enemy, money, exp);
            EnemyKilled?.Invoke(enemy);
            if(SharedCampaign)CampaignEnemyKilled?.Invoke(enemy);
        }

        public void ReportBreach(AirEnemy enemy, float damage)
        {
            if (State == AirGameState.GameOver || Base == null) return;
            Breaches++;
            Base.Health.TakeDamage(new DamageInfo(damage, DamageKind.Energy, enemy));
            if(!SharedCampaign)Feedback.BaseHit(BaseAimPoint, damage);
            BaseBreached?.Invoke(enemy);
            NotifyChanged();
        }

        public void ReportTowerBuilt(AirTower tower)
        {
            TowersBuilt++;
            TowerBuilt?.Invoke(tower);
            NotifyChanged();
        }

        public void ReportTowerDestroyed(AirTower tower)
        {
            Feedback.TowerDestroyed(tower);
            TowerDestroyed?.Invoke(tower);
            NotifyChanged();
        }

        public void GrantExp(int amount)
        {
            if (amount <= 0) return;
            earnedExp += amount;
            Resources.AddExp(amount);
        }

        private void OnResourcesChanged()
        {
            if(SharedCampaign&&CampaignFactionActive!=null&&!CampaignFactionActive()){NotifyChanged();return;}
            foreach (var type in Config.Towers)
            {
                if (type == null || announcedUnlocks.Contains(type) || !IsUnlocked(type)) continue;
                announcedUnlocks.Add(type);
                if(!SharedCampaign)Feedback.Unlocked(type);
                TypeUnlocked?.Invoke(type);
            }
            NotifyChanged();
        }

        private void OnBaseDamaged(DamageInfo damage)
        {
            BaseDamaged?.Invoke();
            NotifyChanged();
        }

        private void OnBaseDestroyed()
        {
            if (State == AirGameState.GameOver) return;
            SetState(AirGameState.GameOver);
            Waves.Stop();
            Preview.Cancel();
            Build.Select(null);
            Feedback.GameOver(BaseAimPoint);
            Tutorials.ShowModal("GAME OVER - Headquarters destroyed",
                "Waves survived: " + Mathf.Max(0, Waves.CurrentWave - 1) + "\nAircraft destroyed: " + Kills +
                "\nStructures built: " + TowersBuilt + "\n\nRestart to reset money, EXP, structures and waves.",
                "Restart", Restart, null, null);
        }

        public void Restart()
        {
            if (restarting) return;
            restarting = true;
            var scene = SceneManager.GetActiveScene();
            if (scene.buildIndex >= 0) SceneManager.LoadScene(scene.buildIndex);
            else SceneManager.LoadScene(scene.name);
        }

        private void SetState(AirGameState value)
        {
            State = value;
            StateChanged?.Invoke(value);
            NotifyChanged();
        }

        public void NotifyChanged() => Changed?.Invoke();
    }
}
