using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TowerDefence.Battlefield
{
    public sealed class GamePanelController : MonoBehaviour
    {
        public BattlefieldSession Session;
        public CommandHud Hud;
        public ConstructionController Construction;
        public ConstructionPreview Preview;
        public WorldInteraction Interaction;
        public TutorialPopupController Tutorials;
        public TMP_Text ResourceText, RankText, PlacementText, StatusText;
        public Slider RankProgress;
        public GameObject PanelContent, ConstructionTab, GlobalTab, CommanderRoot, CollapsedMinimap;
        public Transform ConstructionRows, GlobalRows;
        public CatalogEntryView ConstructionRowPrefab, GlobalRowPrefab;
        public TowerActionView Actions;
        public GameObject CatalogBody;
        public Button BackToCatalog;
        public Button NavyTab, UpgradeTab, ExpandMap, CloseMap, ConfirmPlacement, CancelPlacement, RotatePlacement, RankHelp, TutorialHelp;
        public Button ComfortMovement, ComfortDots;
        public Button AchievementTab;
        public AchievementBoardView AchievementBoard;
        public bool AchievementsOpen {get;private set;}
        public bool SettingsOpen {get;private set;}
        public SettingsBoardView SettingsBoard;
        public FactionPanelTheme Theme {get;private set;}
        public Button SettingsTab;
        public bool ManagementVisible => PanelContent!=null&&PanelContent.activeSelf&&(PanelContent.GetComponent<UiTransition>()==null||!PanelContent.GetComponent<UiTransition>().IsHiding);
        public Behaviour[] LocomotionProviders;
        private readonly List<CatalogEntryView> rows = new List<CatalogEntryView>();
        private float nextStats,errorUntil;
        private bool initialized;
        private bool globalTabOpen, positioned;
        private ComfortLocomotion comfort;
        [Range(1.5f,4)] public float OpenDistance = 2.6f;
        public bool CommanderOpen => Interaction != null && Interaction.CommanderOpen;
        private void Start() => Initialize();
        public void Initialize()
        {
            if (initialized || Session == null || Construction == null) return;
            initialized = true;
            Theme=GetComponent<FactionPanelTheme>()??gameObject.AddComponent<FactionPanelTheme>();Theme.Panel=this;
            RebuildCatalog();
            NavyTab.GetComponentInChildren<TMP_Text>().text="Buildings";
            NavyTab.onClick.AddListener(() => ShowTab(false));
            UpgradeTab.onClick.AddListener(() => { ShowTab(true); Tutorials.ShowOnce("UpgradeTower"); });
            ExpandMap.onClick.AddListener(() => SetCommander(true));
            CloseMap.onClick.AddListener(() => SetCommander(false));
            if(ConfirmPlacement!=null)ConfirmPlacement.onClick.AddListener(() => Preview.Confirm());
            if(CancelPlacement!=null)CancelPlacement.onClick.AddListener(Preview.Cancel);
            if(RotatePlacement!=null)RotatePlacement.onClick.AddListener(Preview.Rotate);
            RankHelp.onClick.AddListener(() => Tutorials.Show("RankExplanation"));
            TutorialHelp.onClick.AddListener(Tutorials.ShowNextTopic);
            if(AchievementTab!=null)AchievementTab.onClick.AddListener(()=>SetAchievements(!AchievementsOpen));
            if(AchievementBoard!=null&&Session.Game!=null)AchievementBoard.Bind(Session.Game.Achievements);
            comfort=Interaction!=null&&Interaction.PhysicalCamera!=null?Interaction.PhysicalCamera.GetComponentInParent<ComfortLocomotion>():null;
            if(ComfortMovement!=null)ComfortMovement.onClick.AddListener(()=>{if(comfort!=null){comfort.SetSkipMovement(!comfort.SkipMovement);PlayerPrefs.SetInt("Game.Blink",comfort.SkipMovement?1:0);}RefreshComfort();});
            if(ComfortDots!=null)ComfortDots.onClick.AddListener(()=>{if(comfort!=null){comfort.SetMotionDots(!comfort.MotionDots);PlayerPrefs.SetInt("Game.Dots",comfort.MotionDots?1:0);}RefreshComfort();});
            if(comfort!=null){if(PlayerPrefs.HasKey("Game.Blink"))comfort.SetSkipMovement(PlayerPrefs.GetInt("Game.Blink")!=0);if(PlayerPrefs.HasKey("Game.Dots"))comfort.SetMotionDots(PlayerPrefs.GetInt("Game.Dots")!=0);}
            if(SettingsTab!=null)SettingsTab.onClick.AddListener(()=>SetSettings(!SettingsOpen));
            if(SettingsBoard!=null)SettingsBoard.Initialize();
            Session.Changed += Refresh;
            Construction.SelectionChanged += OnSelected;
            Construction.Feedback += OnFeedback;
            Preview.Changed += Refresh;
            Actions.Bind(this);
            if(BackToCatalog!=null)BackToCatalog.onClick.AddListener(()=>Construction.Select(null));
            ShowTab(false); Refresh(); Tutorials.ShowOnce("ChooseFaction");
        }
        public void RebuildCatalog()
        {
            foreach (var row in rows) if (row != null) { row.gameObject.SetActive(false); Destroy(row.gameObject); }
            rows.Clear();
            foreach (var entry in Session.Catalog)
            {
                if (!Session.FactionActive(entry.Faction)) continue;
                var row = Instantiate(ConstructionRowPrefab, ConstructionRows, false); row.Bind(this, entry, false); rows.Add(row);
                if(entry.Tiers.Length>1&&!Construction.Native(entry)){var upgrade = Instantiate(GlobalRowPrefab, GlobalRows, false); upgrade.Bind(this, entry, true); rows.Add(upgrade);}
            }
        }
        private void OnDestroy()
        {
            if (!initialized) return;
            Session.Changed -= Refresh; Construction.SelectionChanged -= OnSelected;
            Construction.Feedback -= OnFeedback; Preview.Changed -= Refresh;
        }
        private void Update()
        {
            if(initialized&&errorUntil>0&&Time.unscaledTime>=errorUntil){errorUntil=0;Refresh();}
            if (initialized && Time.unscaledTime >= nextStats && PanelContent.activeSelf)
            { nextStats = Time.unscaledTime + 0.25f; Actions.Refresh(); }
        }
        private void OnSelected(PlacedStructure instance)
        {
            bool selected=instance!=null&&instance.Selectable;
            if(CatalogBody!=null){CatalogBody.SetActive(!selected&&!AchievementsOpen&&!SettingsOpen);Actions.gameObject.SetActive(selected&&!AchievementsOpen&&!SettingsOpen);}
            Actions.Refresh();
        }
        public void Refresh()
        {
            if (!initialized) return;
            RefreshComfort();
            int active = 0;
            foreach (var entry in Session.Catalog) if (Session.FactionActive(entry.Faction)) active+=entry.Tiers.Length>1&&!Construction.Native(entry)?2:1;
            if (rows.Count != active) RebuildCatalog();
            ResourceText.text = "MONEY  " + Session.Resources.Money + "     EXP  " + Session.Resources.Exp + "     UPGRADE POINTS  " + Session.Resources.UpgradePoints;
            RankText.text = (Session.PrimaryFaction==TowerDefence.Shared.Faction.Sky?"AIR FORCE":Session.PrimaryFaction.ToString().ToUpperInvariant())+"  /  " + Session.RankName + "  (" + Session.RankNumber + "/"+(Session.RanksFor(Session.PrimaryFaction)?.Ranks.Length??1)+")  •  " +
                (Session.NextRankExp < 0 ? "MAXIMUM RANK" : Session.Resources.Exp + " / " + Session.NextRankExp + " EXP");
            RankProgress.SetValueWithoutNotify(Session.RankProgress);
            PlacementText.text = Preview.Entry != null ? Preview.Entry.DisplayName + "  •  " + Preview.Reason : string.IsNullOrEmpty(StatusText.text)?"Select a build card or inspect a tower.":StatusText.text;
            if(ConfirmPlacement!=null)ConfirmPlacement.interactable = Preview.Entry != null && Preview.Valid;
            if(RotatePlacement!=null)RotatePlacement.interactable = Preview.Entry != null&&!Construction.Native(Preview.Entry);
            if(CancelPlacement!=null)CancelPlacement.interactable = Preview.Entry != null;
            if(errorUntil>Time.unscaledTime)PlacementText.text=StatusText.text;
            PlacementText.color=errorUntil>Time.unscaledTime?StatusText.color:Preview.Entry!=null?(Preview.Valid?new Color(.4f,.95f,.75f):new Color(1,.35f,.32f)):StatusText.color;
            bool globalAvailable=false;foreach(var entry in Session.Catalog)if(Session.FactionActive(entry.Faction)&&!Construction.Native(entry)&&entry.Tiers.Length>1)globalAvailable=true;
            UpgradeTab.interactable=globalAvailable;UpgradeTab.GetComponent<UnavailableActionFeedback>()?.Configure(this,"Air Force upgrades are individual. Select a Sky structure, then choose Upgrade.");
            foreach (var row in rows) row.Refresh(); Actions.Refresh();
            if(SettingsBoard!=null)SettingsBoard.RefreshStyle();
            Theme?.Apply();
        }
        private void RefreshComfort()
        {
            if(ComfortMovement!=null)
            {
                ComfortMovement.interactable=comfort!=null;
                ComfortMovement.GetComponentInChildren<TMP_Text>(true).text=comfort!=null&&comfort.SkipMovement?"Movement: Blink steps":"Movement: Smooth";
            }
            if(ComfortDots!=null)
            {
                ComfortDots.interactable=comfort!=null;
                ComfortDots.GetComponentInChildren<TMP_Text>(true).text=comfort!=null&&comfort.MotionDots?"Rest-frame dots: On":"Rest-frame dots: Off";
            }
        }
        public void ShowError(string message)=>OnFeedback(message,false);
        private void OnFeedback(string message, bool success)
        {
            errorUntil=success?0:Time.unscaledTime+3;
            StatusText.text = message; StatusText.color = success ? new Color(0.4f, 0.95f, 0.75f) : new Color(1, 0.48f, 0.42f);
            Refresh();
        }
        public void BeginConstruction(ConstructionDefinition entry)
        {
            if (Construction.State(entry, out var reason) != CatalogState.Available){ShowError(reason);return;}
            errorUntil=0;Construction.Select(null);
            Preview.Begin(entry); if(!Construction.Native(entry))Tutorials.ShowOnce(entry.IsFoundation ? "PlaceFoundation" : "PlaceTower");
            if(!CommanderOpen)HideForPlacement();
        }
        public void HideForPlacement()
        {
            // Closing only the physical panel keeps the preview and movement live.
            var animation=PanelContent.GetComponent<UiTransition>();
            if(animation!=null)animation.Hide();else PanelContent.SetActive(false);
        }
        private void ShowTab(bool global)
        {
            if(AchievementsOpen)SetAchievements(false);
            if(SettingsOpen)SetSettings(false);
            globalTabOpen=global;
            Construction.Select(null);
            ConstructionTab.SetActive(!global); GlobalTab.SetActive(global);
            Theme?.Apply();
        }
        public void CycleTab()
        {
            if(!PanelContent.activeSelf)return;
            bool next=CommanderOpen?false:!globalTabOpen;
            ShowTab(next);if(next)Tutorials.ShowOnce("UpgradeTower");
        }
        public void ToggleCommander()=>SetCommander(!CommanderOpen);
        public void HandleOverviewButton()
        {
            if(CommanderOpen)SetCommander(false);
            else if(ManagementVisible)
            {
                if(AchievementsOpen)SetSettings(true);
                else if(SettingsOpen)SetSettings(false);
                else SetAchievements(true);
            }
            else SetCommander(true);
        }
        public void SetAchievements(bool value)
        {
            if(value&&SettingsOpen)SetSettings(false);
            AchievementsOpen=value;
            if(!value&&!Tutorials.ManagedByGame&&Tutorials.Current!=null&&Tutorials.Current.Definition.Id=="Achievements")Tutorials.Close();
            if(AchievementBoard!=null){AchievementBoard.gameObject.SetActive(value);AchievementBoard.Refresh();}
            ConstructionTab.SetActive(!value&&!SettingsOpen&&!globalTabOpen);GlobalTab.SetActive(!value&&!SettingsOpen&&globalTabOpen);
            OnSelected(Construction.Selected);
            if(value)Tutorials.ShowOnce("Achievements");
            PlayToggleSound();
        }
        public void SetSettings(bool value)
        {
            if(value&&AchievementsOpen)SetAchievements(false);
            SettingsOpen=value;
            if(SettingsBoard!=null){SettingsBoard.gameObject.SetActive(value);if(value)SettingsBoard.RefreshStyle();}
            ConstructionTab.SetActive(!value&&!AchievementsOpen&&!globalTabOpen);GlobalTab.SetActive(!value&&!AchievementsOpen&&globalTabOpen);
            OnSelected(Construction.Selected);PlayToggleSound();
        }
        public void PlayToggleSound()
        {TowerDefence.Navy.NavyEffectPool.Instance?.Play(TowerDefence.Navy.NavyEffectId.PanelToggled,Interaction.PhysicalCamera.transform.position);}
        public void ToggleMinimap(){Hud.ToggleCompact();PlayToggleSound();}
        public void SetCommander(bool value)
        {
            if (value == Interaction.CommanderOpen) return;
            Interaction.CommanderOpen = value;
            if (value)
            {
                ShowPhysicalPanel();PositionNearPlayer();
                var forward=Vector3.ProjectOnPlane(Interaction.PhysicalCamera.transform.forward,Vector3.up).normalized;
                transform.position+=Vector3.Cross(Vector3.up,forward)*.90f;
                Tutorials.ShowOnce("CommanderMode");
            }
            else
            {
                if(AchievementsOpen)SetAchievements(false);
                if(SettingsOpen)SetSettings(false);
                HideForPlacement();
            }
            ConstructionTab.SetActive(!AchievementsOpen&&!SettingsOpen&&!globalTabOpen); GlobalTab.SetActive(!AchievementsOpen&&!SettingsOpen&&globalTabOpen);
            CommanderRoot.SetActive(value); CollapsedMinimap.SetActive(!value);
            if(Hud!=null)Hud.SetExpanded(value);
            PlayToggleSound();
        }
        public void ToggleVisible()
        {
            PlayToggleSound();
            var animation=PanelContent.GetComponent<UiTransition>();
            if(PanelContent.activeSelf&&(animation==null||!animation.IsHiding))
            {
                if(AchievementsOpen)SetAchievements(false);
                if(SettingsOpen)SetSettings(false);
                if(CommanderOpen)SetCommander(false);
                if(animation!=null)animation.Hide();else PanelContent.SetActive(false);return;
            }
            ShowPhysicalPanel();
            if(Session.Game!=null&&Session.Game.isActiveAndEnabled&&!Session.Game.CanManage&&Tutorials.Current==null)Session.Game.Resume();
        }
        public void ShowPhysicalPanel(bool reposition=false)
        {
            if(AchievementsOpen)SetAchievements(false);
            if(SettingsOpen)SetSettings(false);
            var animation=PanelContent.GetComponent<UiTransition>();
            if(reposition||!PanelContent.activeSelf||!positioned||(animation!=null&&animation.IsHiding))PositionNearPlayer();
            if(animation!=null)animation.Show();else PanelContent.SetActive(true);
        }
        public void PositionNearPlayer()
        {
            if(Interaction==null||Interaction.PhysicalCamera==null)return;
            var camera=Interaction.PhysicalCamera.transform;
            Vector3 forward=Vector3.ProjectOnPlane(camera.forward,Vector3.up);
            if(forward.sqrMagnitude<.001f)forward=Quaternion.Euler(0,camera.eulerAngles.y,0)*Vector3.forward;
            forward.Normalize();
            Vector3 eye=camera.position;
            // Tracking may initialize after the first popup. Use a standing height until a valid pose arrives.
            var origin=camera.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>();
            if(origin!=null&&eye.y<origin.transform.position.y+.7f)eye.y=origin.transform.position.y+1.7f;
            transform.SetPositionAndRotation(eye+forward*OpenDistance-Vector3.Cross(Vector3.up,forward)*.14f-Vector3.up*.1f,Quaternion.LookRotation(forward,Vector3.up));
            positioned=true;
        }
        public void ConfirmSale()
        {
            var target = Construction.Selected;
            if (target == null || !target.Selectable) return;
            var popup = Session.Game!=null&&Session.Game.isActiveAndEnabled&&Session.Game.State==NavyGameState.Tutorial?
                Tutorials.ShowForGame("SellTower"):Tutorials.Show("SellTower");
            if (popup != null) popup.Confirmation("Sell " + target.Definition.DisplayName + "?",
                "• Refund: " + Construction.Refund(target) + " Money.\n• This structure will be removed.",
                () => Construction.TrySell(target, out _));
        }
    }
}
