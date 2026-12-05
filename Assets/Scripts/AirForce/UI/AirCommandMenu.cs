using System.Collections.Generic;
using System.Text;
using TMPro;
using TowerDefence.Shared;
using UnityEngine;
using UnityEngine.UI;

namespace TowerDefence.AirForce
{
    // The Air Command hand menu (left controller in VR, right side of the screen on desktop):
    // resources, base health and wave status, the construction catalogue, and the selected
    // structure's live stats with Upgrade / Repair / Sell / Targeting actions.
    public sealed class AirCommandMenu : MonoBehaviour
    {
        public Vector3 HandOffset = new Vector3(0, .17f, .06f);
        public Vector3 HandEuler = new Vector3(30, 0, 0);
        public float WorldScale = .00045f;

        public bool Visible { get; private set; }
        public bool ShowingSelected { get; private set; }
        public event System.Action Opened;

        private const float Width = 640, Height = 940;
        private AirGame game;
        private AirUI.Surface surface;
        private TextMeshProUGUI resources, status, selectedTitle, selectedStats, waveButtonLabel;
        private Image baseBar;
        private TextMeshProUGUI baseLabel;
        private Button waveButton, tutorialButton, buildTab, selectedTab, upgrade, repair, sell, target;
        private RectTransform buildPage, selectedPage;
        private readonly List<Row> rows = new List<Row>();
        private bool? worldMode;
        private float refresh, modeCheck, sellConfirmUntil;
        private AirTower sellPending;

        private sealed class Row
        {
            public AirTowerType Type;
            public TextMeshProUGUI Title, Detail;
            public Button Buy;
            public Image Background;
        }

        private void Awake() => game = GetComponent<AirGame>();

        private void Start()
        {
            Build();
            game.Changed += MarkDirty;
            game.Build.SelectionChanged += OnSelection;
            ApplyMode(true);
            SetVisible(true);
            ShowTab(false);
        }

        private void OnDestroy()
        {
            if (game == null) return;
            game.Changed -= MarkDirty;
            if (game.Build != null) game.Build.SelectionChanged -= OnSelection;
        }

        private void MarkDirty() => refresh = Mathf.Min(refresh, .05f);

        // ---------- Construction ----------
        private void Build()
        {
            surface = AirUI.CreateSurface("AirCommandMenu", transform, new Vector2(Width, Height), WorldScale, 10);
            var f = surface.Frame;
            AirUI.Fill(f, AirUI.PanelColor);
            AirUI.Label(f, "<b>AIR COMMAND</b>", 24, 16, 400, 44, 34, TextAlignmentOptions.Left, AirUI.Accent);
            AirUI.Button(f, "Close", Width - 124, 16, 100, 44, () => SetVisible(false), 22);
            resources = AirUI.Label(f, "", 24, 66, Width - 48, 36, 26);
            baseBar = AirUI.Bar(f, 24, 108, Width - 48, 30, new Color(.3f, .9f, .5f), out _);
            baseLabel = AirUI.Label(baseBar.transform.parent, "", 0, 0, Width - 48, 30, 20, TextAlignmentOptions.Center);
            AirUI.Stretch(baseLabel.rectTransform);

            waveButton = AirUI.Button(f, "Launch Wave 1", 24, 150, 370, 56, () => game.TryStartWave(), 24);
            waveButtonLabel = waveButton.GetComponentInChildren<TextMeshProUGUI>();
            tutorialButton = AirUI.Button(f, "Tips: On", 406, 150, 210, 56, ToggleTutorials, 22);
            status = AirUI.Label(f, "", 24, 214, Width - 48, 64, 20, TextAlignmentOptions.TopLeft, new Color(.8f, .88f, 1f));

            buildTab = AirUI.Button(f, "Build", 24, 284, 290, 50, () => ShowTab(false), 24);
            selectedTab = AirUI.Button(f, "Selected", 326, 284, 290, 50, () => ShowTab(true), 24);

            buildPage = AirUI.Rect(f, "BuildPage", 0, 344, Width, Height - 344);
            float y = 0;
            foreach (var type in game.Config.Towers)
            {
                if (type == null) continue;
                var row = new Row { Type = type };
                row.Background = AirUI.Panel(buildPage, "Row " + type.DisplayName, 24, y, Width - 48, 136, AirUI.RowColor);
                AirUI.Panel(row.Background.transform, "Accent", 0, 0, 8, 136, type.AccentColor);
                row.Title = AirUI.Label(row.Background.transform, "", 22, 8, 400, 36, 26);
                row.Detail = AirUI.Label(row.Background.transform, "", 22, 44, 400, 88, 18, TextAlignmentOptions.TopLeft, new Color(.78f, .84f, .92f));
                var captured = type;
                row.Buy = AirUI.Button(row.Background.transform, "Buy", 436, 34, 150, 68, () => game.Preview.Begin(captured), 24);
                rows.Add(row);
                y += 146;
            }

            selectedPage = AirUI.Rect(f, "SelectedPage", 0, 344, Width, Height - 344);
            selectedTitle = AirUI.Label(selectedPage, "", 24, 0, Width - 48, 44, 28);
            selectedStats = AirUI.Label(selectedPage, "", 24, 46, Width - 48, 380, 19, TextAlignmentOptions.TopLeft, new Color(.86f, .9f, .96f));
            selectedStats.overflowMode = TextOverflowModes.Truncate;
            upgrade = AirUI.Button(selectedPage, "Upgrade", 24, 436, 290, 66, () => game.Build.TryUpgrade(game.Build.Selected), 22);
            repair = AirUI.Button(selectedPage, "Repair", 326, 436, 290, 66, () => game.Build.TryRepair(game.Build.Selected), 22);
            sell = AirUI.Button(selectedPage, "Sell", 24, 512, 290, 66, SellPressed, 22);
            target = AirUI.Button(selectedPage, "Target", 326, 512, 290, 66, () => game.Build.CycleTargeting(game.Build.Selected), 22);
        }

        // ---------- Visibility and placement ----------
        public void Toggle()
        {
            SetVisible(!Visible);
            game.Feedback.Click();
        }

        public void SetVisible(bool visible)
        {
            Visible = visible;
            if (surface == null) return;
            surface.Canvas.gameObject.SetActive(visible);
            if (visible)
            {
                PlaceInWorld();
                refresh = 0;
                Opened?.Invoke();
            }
        }

        public void ShowSelected()
        {
            if (!Visible) SetVisible(true);
            ShowTab(true);
        }

        private void ShowTab(bool selected)
        {
            ShowingSelected = selected;
            buildPage.gameObject.SetActive(!selected);
            selectedPage.gameObject.SetActive(selected);
            AirUI.SetButton(buildTab, "Build", selected ? AirUI.ButtonDisabled : AirUI.ButtonColor);
            AirUI.SetButton(selectedTab, "Selected", selected ? AirUI.ButtonColor : AirUI.ButtonDisabled);
            refresh = 0;
        }

        private void OnSelection(AirTower tower)
        {
            sellPending = null;
            if (tower != null) ShowSelected();
            else if (ShowingSelected) ShowTab(false);
        }

        private void ApplyMode(bool force)
        {
            bool world = game.Input.XRActive;
            if (!force && worldMode == world) return;
            worldMode = world;
            if (!world) surface.Canvas.transform.SetParent(transform, false);
            AirUI.SetWorldMode(surface, world, new Vector2(1, .5f));
            PlaceInWorld();
        }

        // The canvas always stays a child of AirForceGame (so disabling AirForceGame hides it) and
        // follows the left controller each frame instead of being parented to it.
        private Transform followHand;

        private void PlaceInWorld()
        {
            if (worldMode != true) return;
            var canvasTransform = surface.Canvas.transform;
            canvasTransform.SetParent(transform, true);
            followHand = game.Input.LeftHand;
            if (followHand != null) { FollowHand(); return; }
            // No tracked left hand yet: float the menu in front of the player.
            var cam = Camera.main;
            if (cam == null) return;
            var forward = cam.transform.forward; forward.y = 0;
            if (forward.sqrMagnitude < .01f) forward = Vector3.forward;
            forward.Normalize();
            canvasTransform.position = cam.transform.position + forward * .7f + Vector3.Cross(Vector3.up, forward) * -.25f - Vector3.up * .15f;
            canvasTransform.rotation = Quaternion.LookRotation(canvasTransform.position - cam.transform.position);
        }

        private void FollowHand()
        {
            if (followHand == null || surface == null) return;
            var canvasTransform = surface.Canvas.transform;
            canvasTransform.position = followHand.TransformPoint(HandOffset);
            canvasTransform.rotation = followHand.rotation * Quaternion.Euler(HandEuler);
            canvasTransform.localScale = Vector3.one * WorldScale / Mathf.Max(.0001f, transform.lossyScale.x);
        }

        private void LateUpdate()
        {
            if (worldMode == true && Visible) FollowHand();
        }

        private void OnDisable()
        {
            if (surface != null) surface.Canvas.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            if (surface != null) surface.Canvas.gameObject.SetActive(Visible);
        }

        private void Update()
        {
            if (surface == null) return;
            if ((modeCheck -= Time.unscaledDeltaTime) <= 0)
            {
                modeCheck = 1;
                ApplyMode(false);
                if (worldMode == true && Visible && followHand == null && game.Input.LeftHand != null) PlaceInWorld();
            }
            if (sellPending != null && Time.unscaledTime > sellConfirmUntil) { sellPending = null; refresh = 0; }
            if (!Visible) return;
            if ((refresh -= Time.unscaledDeltaTime) > 0) return;
            refresh = .2f;
            RefreshHeader();
            if (ShowingSelected) RefreshSelected(); else RefreshRows();
        }

        // ---------- Contents ----------
        private void RefreshHeader()
        {
            var r = game.Resources;
            int wave = game.Waves.CurrentWave;
            string waveText = game.Endless ? "Wave " + wave + " (Endless)" : "Wave " + wave + " / " + game.Config.CampaignWaves;
            resources.text = "<color=#FFD95A><b>" + AirUI.Money(r.Money) + "</b></color>     <color=#9FD8FF>EXP " + game.TotalExpEarned + "</color>     " + waveText;
            float hp = game.BaseHealthFraction;
            AirUI.SetBar(baseBar, hp);
            baseBar.color = hp <= .25f ? new Color(1f, .3f, .3f) : hp <= .6f ? new Color(1f, .78f, .25f) : new Color(.3f, .9f, .5f);
            baseLabel.text = game.Base != null ? "Headquarters " + Mathf.CeilToInt(game.Base.Health.CurrentHealth) + " / " + Mathf.CeilToInt(game.Base.Health.MaxHealth) : "Headquarters missing";

            switch (game.State)
            {
                case AirGameState.WaveActive:
                    waveButtonLabel.text = "Wave " + wave + " in progress";
                    ((Image)waveButton.targetGraphic).color = AirUI.ButtonDisabled;
                    status.text = "Enemy aircraft: " + game.Waves.Alive + " airborne, " + game.Waves.RemainingToSpawn + " inbound.  Kills: " + game.Kills;
                    break;
                case AirGameState.GameOver:
                    waveButtonLabel.text = "Game over";
                    ((Image)waveButton.targetGraphic).color = AirUI.ButtonWarning;
                    status.text = "The headquarters fell. Use Restart on the popup.";
                    break;
                default:
                    waveButtonLabel.text = "Launch Wave " + (wave + 1);
                    ((Image)waveButton.targetGraphic).color = AirTower.Active.Count > 0 ? new Color(.18f, .55f, .3f) : AirUI.ButtonDisabled;
                    status.text = "Next: " + AirWaveDirector.Describe(wave + 1, game.Config.BossEvery);
                    break;
            }
            AirUI.SetButton(tutorialButton, game.Tutorials.Enabled ? "Tips: On" : "Tips: Off", game.Tutorials.Enabled ? AirUI.ButtonColor : AirUI.ButtonDisabled);
        }

        private void RefreshRows()
        {
            foreach (var row in rows)
            {
                var type = row.Type;
                var stats = type.Stats(1);
                bool unlocked = game.IsUnlocked(type);
                bool canBuy = game.Build.CanBuy(type, out _);
                string category = "<color=#" + AirUI.Hex(type.AccentColor) + ">" + type.Category + "</color>";
                row.Title.text = "<b>" + type.DisplayName + "</b>  " + category;
                row.Detail.text = unlocked
                    ? type.Description + "\n<color=#FFD95A>Cost " + AirUI.Money(stats.PurchaseCost) + "</color>  HP " + stats.MaxHealth + "  Range " + Range(type, stats)
                    : "<color=#FF9A8A>Locked: earn " + type.UnlockExp + " EXP (" + game.TotalExpEarned + " now)</color>\n" + type.Description;
                AirUI.SetButton(row.Buy, unlocked ? "Buy\n" + AirUI.Money(stats.PurchaseCost) : "Locked",
                    canBuy ? AirUI.ButtonColor : unlocked ? AirUI.ButtonWarning : AirUI.ButtonDisabled);
                row.Background.color = game.Preview.Type == type ? new Color(.16f, .3f, .2f, .95f) : AirUI.RowColor;
            }
        }

        private static string Range(AirTowerType type, TowerStatsData stats) =>
            (type.Category == StructureCategory.Support || type.Category == StructureCategory.Defense ? stats.SupportRange : stats.AttackRange).ToString("0.#") + "m";

        private void RefreshSelected()
        {
            var tower = game.Build.Selected;
            bool has = tower != null && tower.Alive;
            upgrade.gameObject.SetActive(has);
            repair.gameObject.SetActive(has);
            sell.gameObject.SetActive(has);
            target.gameObject.SetActive(has);
            if (!has)
            {
                selectedTitle.text = "No structure selected";
                selectedStats.text = "Point the right controller at a Sky structure and pull the trigger to inspect it.";
                return;
            }
            selectedTitle.text = "<b>" + tower.DisplayName + "</b>  <color=#" + AirUI.Hex(tower.Type.AccentColor) + ">" + tower.Type.Category + "</color>";
            selectedStats.text = Describe(tower);

            bool canUpgrade = game.Build.CanUpgrade(tower, out _, out int upgradeCost);
            bool maxed = !tower.Type.HasLevel(tower.Level + 1);
            AirUI.SetButton(upgrade, maxed ? "Max level" : "Upgrade\n" + AirUI.Money(upgradeCost), canUpgrade ? AirUI.ButtonColor : maxed ? AirUI.ButtonDisabled : AirUI.ButtonWarning);
            bool canRepair = game.Build.CanRepair(tower, out _, out int repairCost);
            AirUI.SetButton(repair, repairCost > 0 ? "Repair\n" + AirUI.Money(repairCost) : "Full health", canRepair ? AirUI.ButtonColor : repairCost > 0 ? AirUI.ButtonWarning : AirUI.ButtonDisabled);
            bool canSell = game.Build.CanSell(tower, out _, out int value);
            string sellText = sellPending == tower ? "Confirm sell\n+" + AirUI.Money(value) : "Sell\n+" + AirUI.Money(game.Build.SellValue(tower));
            AirUI.SetButton(sell, sellText, canSell ? (sellPending == tower ? AirUI.ButtonWarning : AirUI.ButtonColor) : AirUI.ButtonDisabled);
            bool armed = tower.GetComponent<AirGunship>() != null || tower.GetComponent<AirBomber>() != null;
            AirUI.SetButton(target, armed ? "Target:\n" + tower.TargetMode : "No weapon", armed ? AirUI.ButtonColor : AirUI.ButtonDisabled);
        }

        private void SellPressed()
        {
            var tower = game.Build.Selected;
            if (!game.Build.CanSell(tower, out string reason, out int value))
            {
                game.Feedback.Error(reason, tower != null ? tower.transform.position : (Vector3?)null);
                return;
            }
            // Two-step sell guards against an accidental trigger pull.
            if (sellPending != tower)
            {
                sellPending = tower;
                sellConfirmUntil = Time.unscaledTime + 3;
                game.Feedback.Text("Press Sell again to confirm (+" + AirUI.Money(value) + ")", tower.transform.position + Vector3.up * 2, new Color(1f, .85f, .3f), .9f, 2.5f);
                refresh = 0;
                return;
            }
            sellPending = null;
            game.Build.TrySell(tower);
        }

        private void ToggleTutorials()
        {
            game.Tutorials.Enabled = !game.Tutorials.Enabled;
            game.Feedback.Click();
            refresh = 0;
        }

        // Live stat sheet. Every number reflects buffs, upgrades and damage as they happen.
        private string Describe(AirTower tower)
        {
            var runtime = tower.Runtime;
            var stats = tower.Stats;
            var buff = runtime.ActiveBuff;
            var text = new StringBuilder();
            text.Append("Health <b>").Append(Mathf.CeilToInt(tower.Health.CurrentHealth)).Append(" / ").Append(Mathf.CeilToInt(tower.Health.MaxHealth))
                .Append("</b>   Armor ").Append(stats.Armor.ToString("0"));
            if (tower.MaxShield > 0) text.Append("   <color=#7FD4FF>Shield ").Append(Mathf.CeilToInt(tower.Shield)).Append(" / ").Append(Mathf.CeilToInt(tower.MaxShield)).Append("</color>");
            text.Append('\n');

            var gunship = tower.GetComponent<AirGunship>();
            var bomber = tower.GetComponent<AirBomber>();
            var aegis = tower.GetComponent<AirAegis>();
            var radar = tower.GetComponent<AirRadar>();
            if (gunship != null || bomber != null)
            {
                text.Append("Damage <b>").Append(runtime.Damage.ToString("0.#")).Append("</b>   Range ").Append(runtime.AttackRange.ToString("0.#"))
                    .Append("m   Fire every ").Append(runtime.AttackInterval.ToString("0.00")).Append("s\n");
                text.Append("Projectile speed ").Append(stats.ProjectileSpeed.ToString("0")).Append("   Armor pierce ").Append(stats.ArmorPenetration.ToString("0"));
                if (gunship != null) text.Append("   Pierce ").Append(gunship.PierceCount);
                if (bomber != null) text.Append("   Missiles/volley ").Append(bomber.MissilesPerVolley);
                text.Append('\n');
                if (bomber != null)
                {
                    text.Append("Blast radius ").Append(stats.SplashRadius.ToString("0.#")).Append("m");
                    if (stats.PoisonDamage > 0) text.Append("   Burn ").Append(stats.PoisonDamage.ToString("0")).Append(" every ").Append(stats.PoisonTickInterval.ToString("0.#")).Append("s for ").Append(stats.PoisonDuration.ToString("0")).Append("s");
                    text.Append('\n');
                }
                text.Append("Reload ").Append(runtime.FireCooldown.ToString("0.00")).Append("s   Targeting ").Append(tower.TargetMode).Append('\n');
            }
            if (aegis != null)
            {
                text.Append("Shield projector ").Append(aegis.ShieldCapacity.ToString("0")).Append(" (+").Append(aegis.ShieldRegenPerSecond.ToString("0.#")).Append("/s)   Radius ").Append(runtime.SupportRange.ToString("0.#")).Append("m\n");
                text.Append("Interceptors: range ").Append(runtime.AttackRange.ToString("0.#")).Append("m, every ").Append(runtime.AttackInterval.ToString("0.00")).Append("s\n");
                text.Append("Shielding ").Append(aegis.ShieldedCount).Append(" structure(s).  Draws enemy fire in its radius.\n");
            }
            if (radar != null)
            {
                text.Append("Buffs nearby: damage +").Append(AirUI.Pct(stats.BuffStrength)).Append(", range +").Append(AirUI.Pct(radar.RangeBuff))
                    .Append(", fire rate +").Append(AirUI.Pct(radar.FireRateBuff)).Append('\n');
                text.Append("Aura radius ").Append(runtime.SupportRange.ToString("0.#")).Append("m   Buffing ").Append(radar.BuffedCount).Append(" structure(s)\n");
                text.Append("EMP: slows ").Append(AirUI.Pct(stats.SlowStrength)).Append(" for ").Append(stats.SlowDuration.ToString("0.#")).Append("s in ")
                    .Append(runtime.AttackRange.ToString("0.#")).Append("m, cooldown ").Append(runtime.AbilityCooldown.ToString("0.0")).Append(" / ").Append(stats.AbilityCooldown.ToString("0.0")).Append("s\n");
            }
            if (buff.Damage > 0 || buff.Range > 0 || buff.DefenseFrequency > 0)
                text.Append("<color=#FFD95A>Radar boost: dmg +").Append(AirUI.Pct(buff.Damage)).Append(", range +").Append(AirUI.Pct(buff.Range)).Append(", rate +").Append(AirUI.Pct(buff.DefenseFrequency)).Append("</color>\n");

            text.Append("Invested ").Append(AirUI.Money(tower.InvestedMoney)).Append("   Repair base ").Append(AirUI.Money(stats.RepairCost)).Append('\n');
            if (tower.Type.HasLevel(tower.Level + 1))
                text.Append("Next level needs ").Append(tower.Type.Level(tower.Level + 1).RequiredExp).Append(" EXP and ").Append(AirUI.Money(stats.UpgradeCost));
            else text.Append("Fully upgraded.");
            return text.ToString();
        }
    }
}