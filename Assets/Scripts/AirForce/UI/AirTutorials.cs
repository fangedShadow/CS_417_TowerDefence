using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TowerDefence.AirForce
{
    // Pop-up tutorials for the Sky faction. Each tip appears once, the first time its threshold
    // is met (first kill, first unlock, first damaged structure, ...). Tips queue one at a time.
    public sealed class AirTutorials : MonoBehaviour
    {
        public float Distance = 1.6f;
        public float WorldScale = .0011f;
        public bool Enabled { get => enabledTips; set { enabledTips = value; if (!value && !modal) Hide(); } }

        public IReadOnlyCollection<string> Seen => seen;
        public static readonly Dictionary<string, (string Title, string Body)> Tips = new Dictionary<string, (string, string)>
        {
            ["welcome"] = ("Welcome, Air Commander", "Enemy aircraft will fly in from every direction to attack the headquarters at the centre of the battlefield.\n\nBuild Sky structures in the air layer above the map to shoot them down before they dive into the base."),
            ["controls"] = ("VR controls", "<b>Right trigger</b>: build / select a structure\n<b>Right grip</b>: cancel placement\n<b>Y</b>: open or close management\n<b>X</b>: overview; cycle pages when management is open\n<b>A</b>: minimap. <b>B</b>: jump\n\nUse the thumbsticks to move and turn as usual."),
            ["menu"] = ("Air Command", "The management panel shows money, EXP, wave and headquarters health.\n\nThe <b>Buildings</b> tab lists Sky structures. Start with a <b>Gunship</b>: point at it with the right controller and pull the trigger to buy it."),
            ["placing"] = ("Placing in the sky", "Aim at the glowing grid above the battlefield.\n\n<color=#6BFF9A>Green</color> cells are free. <color=#FF6B6B>Red</color> cells are outside the airspace or above the HQ. <color=#FFA54F>Orange</color> cells sit on an enemy flight lane and must stay clear. <color=#B07BFF>Purple</color> cells are occupied.\n\nPull the trigger to build, press right grip to cancel."),
            ["first_tower"] = ("Ready for the first wave", "Your structure will fire automatically at aircraft inside its range ring.\n\nWhen you are ready, press <b>Start wave</b> at the bottom of the management panel."),
            ["wave"] = ("Wave incoming", "Enemy aircraft follow fixed flight lanes (the orange lines shown while placing). Early waves use one lane; later waves open more directions.\n\nAircraft that reach the end of their lane dive into the headquarters."),
            ["money"] = ("Earning money", "Every aircraft you destroy pays money (gold text). Clearing a wave pays a bonus.\n\nSpend money on new structures, upgrades and repairs."),
            ["exp"] = ("Experience (EXP)", "Kills and cleared waves also award EXP. EXP never gets spent: it permanently unlocks new structure types and higher upgrade levels.\n\nLocked items in Air Command show the EXP they need."),
            ["unlock_bomber"] = ("Bomber unlocked", "The <b>Bomber</b> launches homing cluster missiles that explode in an area. Great against tight groups.\n\nFrom level 3 its warheads are incendiary and keep burning targets."),
            ["unlock_aegis"] = ("Aegis Platform unlocked (Defense)", "The <b>Aegis</b> projects a regenerating shield over itself and nearby Sky structures. Shields absorb damage before health.\n\nIt also draws enemy fire toward itself and shoots down incoming missiles."),
            ["unlock_radar"] = ("AWACS Radar unlocked (Support)", "The <b>AWACS Radar</b> boosts the damage, range and fire rate of Sky structures in its aura.\n\nIts EMP pulse also slows every aircraft nearby."),
            ["neighbors"] = ("Neighbour bonuses", "Support and Defense structures affect neighbours inside their aura (the ring shown when you point at them).\n\nLines connect them to every structure they are boosting or shielding. Cluster attack structures around them."),
            ["selected"] = ("Inspecting a structure", "The selected-structure panel shows live stats: health, shield, damage, range, reload and any active boosts.\n\nFrom here you can upgrade, repair, sell, or change who it targets."),
            ["upgrade"] = ("Upgrades available", "You can afford an upgrade. Each structure has 4 levels with more health, damage and range, and new abilities at higher levels.\n\nHigher levels also need EXP."),
            ["repair"] = ("Structure damaged", "Enemy guns and missiles damage your structures. Select a damaged structure and press <b>Repair</b> to restore it to full health for money.\n\nA destroyed structure is lost for good."),
            ["sell"] = ("Selling", "Between waves you can sell a structure to get part of its value back (less if it is damaged).\n\nSelling is locked while a wave is in progress. Choose Sell, then confirm the sale."),
            ["base"] = ("Headquarters under attack", "An aircraft broke through and dived into the headquarters. If its health reaches zero the game is over.\n\nCover every open flight lane, especially near the end of each route."),
            ["boss"] = ("Sky Fortress inbound", "A heavily armoured <b>Sky Fortress</b> joins this wave. It soaks huge damage and fires guns and missiles.\n\nStack Bombers and radar-boosted Gunships along its lane."),
            ["lost"] = ("Structure destroyed", "One of your structures was shot down. Keep an eye on the health bars, repair between waves, and use Aegis shields to protect your front line."),
            ["targeting"] = ("Targeting priority", "Attack structures can target the <b>First</b>, <b>Last</b>, <b>Strongest</b> or <b>Closest</b> aircraft in range.\n\nChange it from the selected-structure panel with the <b>Target</b> button."),
        };

        public Action<string,string,string,Action,string,Action> CampaignPresent;
        public Action CampaignHide;
        public Func<bool> CampaignCanPresent,CampaignVisible;
        string currentHeading,currentMessage,currentPrimary,currentSecondary;
        public void BeginCampaign(bool replay=false)
        {if(replay){seen.Clear();queue.Clear();}enabledTips=true;Queue("welcome");Queue("controls");Queue("menu");}
        private AirGame game;
        private AirUI.Surface surface;
        private TextMeshProUGUI title, body, progress;
        private Button primary, secondary;
        private readonly Queue<string> queue = new Queue<string>();
        private readonly HashSet<string> seen = new HashSet<string>();
        private bool enabledTips = true, modal, showing;
        private Action primaryAction, secondaryAction;
        private float pollTimer;
        private bool? worldMode;

        private void Awake() => game = GetComponent<AirGame>();

        private void Start()
        {
            if(!game.SharedCampaign){BuildUI();Hide();}
            game.WaveStarted += wave =>
            {
                Queue("wave");
                if (game.Config.BossEvery > 0 && wave % game.Config.BossEvery == 0) Queue("boss");
            };
            game.WaveCleared += wave => { Queue("sell"); if (wave >= 3) Queue("targeting"); };
            game.EnemyKilled += _ => { Queue("money"); Queue("exp"); };
            game.TypeUnlocked += type => Queue("unlock_" + type.Id);
            game.TowerBuilt += tower =>
            {
                Queue("first_tower");
                var category = tower.Type.Category;
                if (category == TowerDefence.Shared.StructureCategory.Support || category == TowerDefence.Shared.StructureCategory.Defense) Queue("neighbors");
            };
            game.TowerDestroyed += _ => Queue("lost");
            game.BaseBreached += _ => Queue("base");
            game.Preview.Began += _ => Queue("placing");
            game.Build.SelectionChanged += tower => { if (tower != null) Queue("selected"); };
            if(!game.SharedCampaign){Queue("welcome");Queue("controls");Queue("menu");}
        }

        private void BuildUI()
        {
            surface = AirUI.CreateSurface("AirTutorialPopup", transform, new Vector2(780, 470), WorldScale, 20);
            var f = surface.Frame;
            AirUI.Fill(f, new Color(.05f, .08f, .13f, .96f));
            AirUI.Panel(f, "TopAccent", 0, 0, 780, 8, AirUI.Accent);
            title = AirUI.Label(f, "", 30, 22, 720, 50, 32, TextAlignmentOptions.Left, AirUI.Accent);
            body = AirUI.Label(f, "", 30, 80, 720, 300, 24);
            progress = AirUI.Label(f, "", 30, 400, 300, 50, 18, TextAlignmentOptions.Left, new Color(.6f, .7f, .8f));
            secondary = AirUI.Button(f, "Hide tips", 330, 392, 200, 58, () => Run(secondaryAction), 22);
            primary = AirUI.Button(f, "Got it", 546, 392, 204, 58, () => Run(primaryAction), 24);
        }

        public void Queue(string id)
        {
            if(game.SharedCampaign&&game.CampaignFactionActive!=null&&!game.CampaignFactionActive())return;
            if (!enabledTips || seen.Contains(id) || !Tips.ContainsKey(id) || queue.Contains(id)) return;
            queue.Enqueue(id);
            if (!showing) ShowNext();
        }

        private void ShowNext()
        {
            if (modal || !enabledTips || game.SharedCampaign&&CampaignCanPresent!=null&&!CampaignCanPresent()) return;
            while (queue.Count > 0)
            {
                var id = queue.Dequeue();
                if (seen.Contains(id)) continue;
                seen.Add(id);
                var tip = Tips[id];
                Present(tip.Title, tip.Body, "Got it", null, "Hide tips", () => Enabled = false);
                if(progress!=null)progress.text = "Tip " + seen.Count + " of " + Tips.Count + (queue.Count > 0 ? "   (" + queue.Count + " more)" : "");
                return;
            }
            Hide();
        }

        // Game over / victory dialogs. Always shown, even with tips turned off.
        public void ShowModal(string heading, string message, string primaryLabel, Action onPrimary, string secondaryLabel, Action onSecondary)
        {
            modal = true;
            Present(heading, message, primaryLabel, onPrimary, secondaryLabel, onSecondary);
            if(progress!=null)progress.text = string.Empty;
        }

        private void Present(string heading, string message, string primaryLabel, Action onPrimary, string secondaryLabel, Action onSecondary)
        {
            showing = true;
            currentHeading=heading;currentMessage=message;currentPrimary=primaryLabel;currentSecondary=secondaryLabel;
            primaryAction=onPrimary;secondaryAction=onSecondary;
            if(game.SharedCampaign)
            {
                CampaignPresent?.Invoke(heading,message,primaryLabel,()=>Run(primaryAction),secondaryLabel,()=>Run(secondaryAction));return;
            }
            title.text = heading;
            body.text = message;
            primaryAction = onPrimary;
            secondaryAction = onSecondary;
            AirUI.SetButton(primary, primaryLabel, new Color(.18f, .55f, .3f));
            primary.gameObject.SetActive(!string.IsNullOrEmpty(primaryLabel));
            secondary.gameObject.SetActive(!string.IsNullOrEmpty(secondaryLabel));
            if (!string.IsNullOrEmpty(secondaryLabel)) AirUI.SetButton(secondary, secondaryLabel, AirUI.ButtonDisabled);
            surface.Canvas.gameObject.SetActive(true);
            ApplyMode(true);
            game.Feedback.Sound(AirSound.Click, Vector3.zero, .8f, false, .1f);
        }

        private void Run(Action action)
        {
            modal = false;
            showing = false;
            Hide();
            action?.Invoke();
            if (!modal) ShowNext();
        }

        private void Hide()
        {
            showing = false;
            if(game.SharedCampaign)CampaignHide?.Invoke();
            if (surface != null) surface.Canvas.gameObject.SetActive(false);
        }

        private void ApplyMode(bool reposition)
        {
            bool world = game.Input.XRActive;
            if (worldMode != world)
            {
                worldMode = world;
                AirUI.SetWorldMode(surface, world);
                reposition = true;
            }
            if (!world) return;
            var cam = Camera.main;
            if (cam == null) return;
            var t = surface.Canvas.transform;
            if (!reposition)
            {
                // Keep the popup in view: recentre it if the player turned or walked away.
                var look = cam.transform.forward; look.y = 0;
                var toPopup = t.position - cam.transform.position;
                var flat = toPopup; flat.y = 0;
                float distance = toPopup.magnitude;
                if (look.sqrMagnitude < .01f || (Vector3.Angle(look, flat) < 55 && distance > .8f && distance < 3)) return;
            }
            var forward = cam.transform.forward; forward.y = 0;
            if (forward.sqrMagnitude < .01f) forward = Vector3.forward;
            forward.Normalize();
            t.position = cam.transform.position + forward * Distance - Vector3.up * .1f;
            t.rotation = Quaternion.LookRotation(t.position - cam.transform.position, Vector3.up);
        }

        private void Update()
        {
            if(game.SharedCampaign)
            {
                bool available=CampaignCanPresent==null||CampaignCanPresent();
                if(available&&showing&&CampaignVisible!=null&&!CampaignVisible())
                    CampaignPresent?.Invoke(currentHeading,currentMessage,currentPrimary,()=>Run(primaryAction),currentSecondary,()=>Run(secondaryAction));
                else if(available&&!showing&&queue.Count>0)ShowNext();
            }
            if (showing && surface != null) ApplyMode(false);
            if ((pollTimer -= Time.unscaledDeltaTime) > 0) return;
            pollTimer = .5f;
            if (!enabledTips || game.State == AirGameState.GameOver) return;
            // Threshold tips that depend on continuous values rather than one event.
            foreach (var tower in AirTower.Active)
            {
                if (tower == null || !tower.Alive) continue;
                if (!seen.Contains("upgrade") && game.Build.CanUpgrade(tower, out _, out _)) Queue("upgrade");
                if (!seen.Contains("repair") && tower.Health.CurrentHealth < tower.Health.MaxHealth * .7f) Queue("repair");
            }
        }
    }
}
