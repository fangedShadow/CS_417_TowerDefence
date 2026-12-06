using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using TowerDefence.Battlefield;
using TowerDefence.Shared;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Jump;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;

namespace TowerDefence.Army
{
    // One set of real UI controls for mouse, tracked rays, and XR poke interaction.
    public sealed class ArmyCommandBoard : MonoBehaviour
    {
        public ArmyDefenseGame Game;
        public Camera MapCamera;
        public GameObject RigPrefab;
        public Font Font;
        public Font SimpleFont;
        public ArmyFeedback Feedback;
        public ArmyWorkflow Workflow;
        public bool CommanderOpen { get; private set; }
        public bool PanelVisible => contentRoot != null && contentRoot.gameObject.activeSelf;
        public Camera PhysicalCamera { get; private set; }
        public Camera ActiveWorldCamera => CommanderOpen || PhysicalCamera == null ? MapCamera : PhysicalCamera;
        public Canvas Board { get; private set; }
        public bool HighContrast { get; private set; }
        public float TextSize { get; private set; } = 18;
        public bool SimpleText { get; private set; }
        public int TutorialCount => tutorials.Count;
        public EnemyRuntime InspectedEnemy { get; private set; }
        private readonly List<Text> texts = new List<Text>();
        private readonly List<Image> panels = new List<Image>();
        private readonly List<Button> management = new List<Button>();
        private readonly HashSet<string> tutorials = new HashSet<string>();
        private readonly List<GameObject> tutorialSigns = new List<GameObject>();
        private Text header, status, selected, wave, summary, intel;
        private Image intelPanel;
        private RectTransform mapRect;
        private Button contrastToggle, fontToggle;
        private Button[] cards;
        private Button nextWave, blueprint, reveal;
        private GameObject controls, settings, briefing;
        private RectTransform contentRoot;
        private Image backdrop;
        private GameObject catalogGroup, inspectionGroup, compactHud, tutorialPrompt, salePrompt;
        private Text compactInfo, tutorialTitle, tutorialBody, saleText, placementText;
        private Button confirmBuild, rotateBuild, cancelBuild, tutorialNext, tutorialBack;
        private bool globalTab;
        private GameObject factionPrompt;
        private Text factionText;
        private Button navyUnlock, skyUnlock, confirmUnlock;
        private Text briefingText;
        private RenderTexture map;
        private XROrigin origin;
        private Camera xrCamera;
        private int catalogIndex, lastCleared;
        private string tip;
        private float tipUntil;
        private float refresh;
        private LineRenderer range;
        private Material rangeMaterial;
        private float height;
        private bool quitArmed;
        private bool recenterPressed;
        private float quitUntil;
        public bool Ready => Board != null;
        private void Start()
        {
            Game.Initialize();
            if (MapCamera == null) throw new InvalidOperationException("Army command board requires its tactical camera.");
            CreateBoard();
            EnsureRig();
            SetCommander(false);
            Game.Tutorial?.Begin();
            ShowTutorial("start", "Both roads lead to the base. Cover both approaches.\nSelect a corner-marked site, build, then start a wave.", PadPoint());
            Refresh();
        }
        private void CreateBoard()
        {
            // Populate both dynamic font atlases before UI meshes cache their UVs.
            // Switching fonts/sizes must not invalidate unrelated, unchanged labels.
            string glyphs = "—–";
            for (int character = 32; character < 127; character++) glyphs += (char)character;
            foreach (var font in new[] { Font, SimpleFont })
                if (font != null) for (int size = 17; size <= 25; size++) font.RequestCharactersInTexture(glyphs, size, FontStyle.Normal);
            HighContrast = PlayerPrefs.GetInt("Army.Contrast", 0) != 0;
            SimpleText = PlayerPrefs.GetInt("Army.SimpleText", 1) != 0;
            TextSize = Mathf.Clamp(PlayerPrefs.GetFloat("Army.TextSize", 18), 18, 22);
            height = Mathf.Clamp(PlayerPrefs.GetFloat("Army.Height", 0), -.6f, .6f);
            var root = new GameObject("Army command board", typeof(RectTransform)); root.layer = 5;
            root.transform.SetParent(transform, false);
            Board = root.AddComponent<Canvas>();
            var scaler = root.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            scaler.referenceResolution = new Vector2(1280, 850); scaler.matchWidthOrHeight = 1;
            root.AddComponent<TrackedDeviceGraphicRaycaster>();
            // TrackedDeviceGraphicRaycaster only accepts XR pointer data; desktop
            // mouse events need the standard raycaster on this same canvas.
            root.AddComponent<GraphicRaycaster>();
            if (EventSystem.current == null)
            {
                var events = new GameObject("Army UI events", typeof(EventSystem), typeof(XRUIInputModule));
                events.transform.SetParent(transform, false);
            }
            else if (EventSystem.current.GetComponent<XRUIInputModule>() == null)
            {
                // Dedicated scene: use the XR module for both tracked and mouse UI input.
                foreach (var module in EventSystem.current.GetComponents<BaseInputModule>()) module.enabled = false;
                EventSystem.current.gameObject.AddComponent<XRUIInputModule>();
            }
            Board.renderMode = RenderMode.ScreenSpaceOverlay;
            if (XRSettings.isDeviceActive && RigPrefab != null)
            {
                UseVRBoard();
            }
            map = new RenderTexture(1305, 1029, 24) { name = "Army tactical map" };
            MapCamera.targetTexture = map; MapCamera.cullingMask &= ~(1 << 5);
            FrameBattlefield();
            contentRoot = Rect(Board.transform, "Panel content", 0, 0, 1280, 850);
            backdrop = Panel(contentRoot, "Background", 0, 0, 373, 850);
            header = Label(contentRoot, "ARMY / GROUND DEFENSE", 22, 12, 975, 36, 22);
            var mapObject = Rect(contentRoot, "Battlefield map", 392, 66, 870, 686);
            mapRect = mapObject;
            var image = mapObject.gameObject.AddComponent<RawImage>(); image.texture = map;
            var input = mapObject.gameObject.AddComponent<ArmyMapInput>(); input.Board = this;
            summary = Label(contentRoot, "", 407, 765, 830, 70, 18);
            controls = Rect(contentRoot, "Construction", 18, 60, 355, 710).gameObject;
            Button(controls.transform, "Build", 0, 0, 171, 36, () => ShowCatalog(false));
            Button(controls.transform, "Upgrades", 181, 0, 174, 36, () => ShowCatalog(true));
            catalogGroup = Rect(controls.transform, "Catalog", 0, 42, 355, 248).gameObject;
            cards = new Button[4];
            for (int i = 0; i < 4; i++)
            {
                int index = i;
                cards[i] = Button(catalogGroup.transform, "Build card", 0, i * 62, 355, 60, () => { if (globalTab) Game.UpgradeBlueprint(index, out _); else Build(index); Refresh(); });
            }
            inspectionGroup = Rect(controls.transform, "Structure actions", 0, 42, 355, 290).gameObject;
            Button(inspectionGroup.transform, "Back to catalog", 0, 0, 355, 36, () => ShowCatalog(globalTab));
            selected = Label(inspectionGroup.transform, "", 0, 40, 355, 196, 18);
            management.Add(Button(inspectionGroup.transform, "Upgrade", 0, 242, 112, 44, () => { Game.Upgrade(out _); Refresh(); }));
            management.Add(Button(inspectionGroup.transform, "Repair", 120, 242, 112, 44, () => { Game.Repair(out _); Refresh(); }));
            management.Add(Button(inspectionGroup.transform, "Sell", 240, 242, 115, 44, () => { Workflow.RequestSell(); Refresh(); }));
            Button(controls.transform, "< Site", 0, 338, 106, 38, () => SelectPad((Game.SelectedPad + Game.BuildPads.Length - 1) % Game.BuildPads.Length));
            Button(controls.transform, "Focus", 117, 338, 107, 38, Focus);
            Button(controls.transform, "Site >", 235, 338, 120, 38, () => SelectPad((Game.SelectedPad + 1) % Game.BuildPads.Length));
            confirmBuild = Button(controls.transform, "Confirm", 0, 384, 112, 44, () => { Workflow.Confirm(); Refresh(); });
            rotateBuild = Button(controls.transform, "Rotate", 120, 384, 112, 44, () => { Workflow.Rotate(); Refresh(); });
            cancelBuild = Button(controls.transform, "Cancel", 240, 384, 115, 44, () => { Workflow.Cancel(); Refresh(); });
            placementText = Label(controls.transform, "", 0, 430, 355, 56, 18);
            nextWave = Button(controls.transform, "Start next wave", 0, 490, 355, 48, StartWave);
            wave = Label(controls.transform, "", 0, 546, 355, 56, 18);
            Button(controls.transform, "Campaign", 0, 610, 171, 36, () => ChooseChart(2));
            Button(controls.transform, "Forward", 181, 610, 174, 36, () => ChooseChart(1));
            Button(controls.transform, "Help", 0, 654, 171, 40, Help);
            Button(controls.transform, "Controls", 181, 654, 174, 40, () => { Game.Tutorial.Begin(true); Refresh(); });
            status = Label(contentRoot, "", 19, 762, 355, 85, 17);
            Button(contentRoot, "Settings", 1000, 13, 130, 39, ToggleSettings);
            Button(contentRoot, "World", 1140, 13, 122, 39, Overview);
            settings = Rect(contentRoot, "Settings", 18, 60, 355, 700).gameObject;
            Label(settings.transform, "COMFORT & AUDIO", 0, 0, 350, 36, 23);
            Slider(settings.transform, "Combat", 50, 0, 1, PlayerPrefs.GetFloat("Army.Combat", .8f), value => SetVolume("Combat", value));
            Slider(settings.transform, "Alerts", 130, 0, 1, PlayerPrefs.GetFloat("Army.Alerts", .8f), value => SetVolume("Alerts", value));
            Slider(settings.transform, "Seated height", 210, -.6f, .6f, height, SetHeight);
            contrastToggle = Button(settings.transform, "High contrast on / off", 0, 295, 355, 44, () => SetContrast(!HighContrast));
            fontToggle = Button(settings.transform, "Plain font on / off", 0, 347, 355, 44, () => SetSimpleText(!SimpleText));
            Slider(settings.transform, "Text size", 400, 18, 22, TextSize, SetTextSize);
            Button(settings.transform, "Recenter panel", 0, 482, 355, 44, Recenter);
            Button(settings.transform, "Restart", 0, 534, 171, 44, () => Game.Restart());
            Button(settings.transform, "Quit", 182, 534, 173, 44, Quit);
            settings.SetActive(false);
            briefing = Rect(contentRoot, "New threat briefing", 502, 245, 650, 290).gameObject;
            Panel(briefing.transform, "Briefing background", 0, 0, 650, 290);
            briefingText = Label(briefing.transform, "", 25, 20, 600, 185, 23);
            reveal = Button(briefing.transform, "Understood — prepare defenses", 25, 218, 600, 48, () => { briefing.SetActive(false); Refresh(); });
            briefing.SetActive(false);
            intelPanel = Panel(contentRoot, "Inspection background", 400, 66, 660, 110); intelPanel.raycastTarget = false;
            intel = Label(contentRoot, "", 410, 70, 640, 100, 19);
            factionPrompt = Rect(contentRoot, "Faction regions", 502, 230, 650, 350).gameObject;
            Panel(factionPrompt.transform, "Region choice background", 0, 0, 650, 350);
            factionText = Label(factionPrompt.transform, "", 25, 22, 600, 220, 22);
            navyUnlock = Button(factionPrompt.transform, "Navy: Ocean", 25, 270, 290, 52, () => { Game.ChooseFactionUnlock(Faction.Navy); Refresh(); });
            skyUnlock = Button(factionPrompt.transform, "Sky regions", 335, 270, 290, 52, () => { Game.ChooseFactionUnlock(Faction.Sky); Refresh(); });
            confirmUnlock = Button(factionPrompt.transform, "Continue", 25, 270, 600, 52, () => { Game.ConfirmFinalUnlock(); Refresh(); });
            factionPrompt.SetActive(false);
            tutorialPrompt = Rect(contentRoot, "Guided tutorial", 450, 140, 780, 520).gameObject;
            Panel(tutorialPrompt.transform, "Tutorial background", 0, 0, 780, 520);
            tutorialTitle = Label(tutorialPrompt.transform, "", 24, 24, 732, 48, 22);
            tutorialBody = Label(tutorialPrompt.transform, "", 24, 84, 732, 310, 20);
            tutorialBack = Button(tutorialPrompt.transform, ArmyUx.Back, 24, 430, 150, 54, () => { Game.Tutorial.Back(); Refresh(); });
            tutorialNext = Button(tutorialPrompt.transform, ArmyUx.Next, 186, 430, 332, 54, TutorialPrimary);
            Button(tutorialPrompt.transform, ArmyUx.HideInstructions, 530, 430, 226, 54, () => { Game.Tutorial.Hide(); Refresh(); });
            tutorialPrompt.SetActive(false);
            salePrompt = Rect(contentRoot, "Confirm sale", 502, 230, 650, 350).gameObject;
            Panel(salePrompt.transform, "Sale background", 0, 0, 650, 350);
            saleText = Label(salePrompt.transform, "", 25, 25, 600, 200, 22);
            Button(salePrompt.transform, "Confirm sale", 25, 270, 290, 52, () => { Workflow.ConfirmSale(); Refresh(); });
            Button(salePrompt.transform, "Cancel sale", 335, 270, 290, 52, () => { Workflow.CancelSale(); Refresh(); });
            salePrompt.SetActive(false);
            compactHud = Rect(Board.transform, "Compact HUD", 18, 12, 355, 170).gameObject;
            Panel(compactHud.transform, "HUD background", 0, 0, 355, 170);
            compactInfo = Label(compactHud.transform, "", 12, 10, 330, 150, 18);
            compactHud.SetActive(false);
            var ring = new GameObject("Selected tower range"); ring.transform.SetParent(transform, false);
            range = ring.AddComponent<LineRenderer>(); range.loop = true; range.useWorldSpace = true;
            range.widthMultiplier = .09f; range.positionCount = 65;
            rangeMaterial = new Material(Shader.Find("Sprites/Default")); range.sharedMaterial = rangeMaterial;
            SetContrast(HighContrast); SetSimpleText(SimpleText); SetTextSize(TextSize);
            SetVolume("Combat", PlayerPrefs.GetFloat("Army.Combat", .8f));
            SetVolume("Alerts", PlayerPrefs.GetFloat("Army.Alerts", .8f));
        }
        public void Build(int index)
        {
            catalogIndex = index;
            if (Workflow.Begin(index) && !CommanderOpen) { contentRoot.gameObject.SetActive(false); compactHud.SetActive(true); }
            Refresh();
        }
        public void OnBuiltRole(int index)
        {
            string[] tips = { "Artillery: splash damage and armor penetration.\nL2 shells also apply damage over time.", "Bunker: durable rapid fire slows the lane.\nPair it with artillery to hold armored enemies.", "Field Station: spends regenerating medical stock\nto repair nearby towers during waves.", "Supply Depot: earns Money and accelerates nearby weapons." };
            if (index >= 0 && index < tips.Length) ShowTutorial("build" + index, tips[index], PadPoint());
        }
        public void ShowCatalog(bool upgrades)
        { globalTab = upgrades; Game.Construction.Select(null); Workflow.Cancel(); Refresh(); }
        private void Help()
        { if (Game.Tutorial == null) return; if (Game.Tutorial.Completed) Game.Tutorial.Begin(true); else Game.Tutorial.ShowCurrent(); ShowPanel(); Refresh(); }
        private void TutorialPrimary()
        {
            if (Game.Tutorial.RequiresBuild)
            {
                var first = Game.Construction.StructureRoot.GetComponentsInChildren<PlacedStructure>().FirstOrDefault(t => t.Alive && t.Runtime.GetComponent<ArmyWeapon>() != null);
                int desiredRoad = Game.Tutorial.StepIndex == 2 && first != null ? 1 - Game.RoadFor(first.transform.position) : 0;
                for (int i = 0; i < Game.BuildPads.Length; i++)
                    if (!Game.Construction.Grid.Get(Game.BuildPads[i]).Occupied && Game.RoadFor(Game.Construction.Grid.World(Game.Construction.Grid.Get(Game.BuildPads[i]))) == desiredRoad) { SelectPad(i); break; }
                Build(0); Game.Tutorial.Hide();
            }
            else Game.Tutorial.Next();
            Refresh();
        }
        public void SelectPad(int index)
        {
            Game.SelectPad(index); InspectedEnemy = null;
            if (Workflow.Preview.Entry != null) Workflow.Hover(PadPoint());
            if (Game.Construction.Selected != null)
            {
                catalogIndex = Array.IndexOf(Game.Session.Catalog, Game.Construction.Selected.Definition);
                ShowTutorial("manage", "Upgrade boosts this tower. Repair restores health.\nSell refunds money and frees the pad.\nL2 blueprints improve future builds of this type.", PadPoint());
            }
            Refresh();
        }
        public void MapClick(Vector2 uv)
        {
            if (briefing.activeSelf || factionPrompt.activeSelf || salePrompt.activeSelf) return;
            if (!Physics.Raycast(MapCamera.ViewportPointToRay(uv), out var hit, 500, ~(1 << 5))) return;
            if (Workflow.Preview.Entry != null) { Workflow.Hover(hit.point); Workflow.Confirm(); Refresh(); return; }
            var pad = hit.collider.GetComponentInParent<ArmyBuildPad>();
            if (pad != null) { SelectPad(pad.Index); return; }
            var enemy = hit.collider.GetComponentInParent<EnemyRuntime>();
            if (enemy != null) { InspectedEnemy = enemy; Refresh(); return; }
            var structure = hit.collider.GetComponentInParent<PlacedStructure>();
            if (structure == null) return;
            for (int i = 0; i < Game.BuildPads.Length; i++)
                if (Game.BuildPads[i] == structure.Cell.Definition.Coordinates) { SelectPad(i); break; }
        }
        public void MapHover(Vector2 uv)
        {
            if (Workflow.Preview.Entry == null) return;
            if (Physics.Raycast(MapCamera.ViewportPointToRay(uv), out var hit, 500, ~(1 << 2 | 1 << 5 | 1 << 8 | 1 << 9))) Workflow.Hover(hit.point);
        }
        public void SetContrast(bool enabled)
        {
            HighContrast = enabled; PlayerPrefs.SetInt("Army.Contrast", enabled ? 1 : 0);
            if (contrastToggle != null) contrastToggle.GetComponentInChildren<Text>().text = "High contrast: " + (enabled ? "On" : "Off");
            foreach (var panel in panels) panel.color = enabled ? Color.black : ArmyUx.Panel;
            foreach (var text in texts) text.color = enabled ? Color.white : ArmyUx.Text;
            if (range != null) range.startColor = range.endColor = enabled ? Color.yellow : Color.cyan;
            foreach (var pad in FindObjectsByType<ArmyBuildPad>(FindObjectsSortMode.None)) pad.HighContrast = enabled;
        }
        public void SetSimpleText(bool enabled)
        {
            SimpleText = enabled; PlayerPrefs.SetInt("Army.SimpleText", enabled ? 1 : 0);
            if (fontToggle != null) fontToggle.GetComponentInChildren<Text>().text = "Plain font: " + (enabled ? "On" : "Off");
            foreach (var text in texts) text.font = enabled && SimpleFont != null ? SimpleFont : Font;
        }
        public void SetTextSize(float value)
        {
            TextSize = Mathf.Clamp(value, 18, 22); PlayerPrefs.SetFloat("Army.TextSize", TextSize);
            foreach (var text in texts) if (text.gameObject.name != "ARMY / GROUND DEFENSE") text.fontSize = Mathf.RoundToInt(TextSize);
            Feedback.TextScale = TextSize / 18;
            foreach (var sign in tutorialSigns) if (sign != null) sign.GetComponent<TextMeshPro>().fontSize = 6 * TextSize / 18;
            foreach (var text in Feedback.GetComponentsInChildren<TextMeshPro>()) if (text.name == "Army feedback") text.fontSize = 6 * TextSize / 18;
        }
        public void UseVRBoard()
        {
            EnsureRig(); if (origin == null || Board == null) return;
            xrCamera = PhysicalCamera;
            Board.renderMode = RenderMode.WorldSpace; Board.worldCamera = xrCamera;
            var rect = (RectTransform)Board.transform; rect.sizeDelta = new Vector2(1280, 850);
            rect.localScale = Vector3.one * .0015f;
            Recenter();
        }
        private void EnsureRig()
        {
            if (origin != null || RigPrefab == null) return;
            var rig = Instantiate(RigPrefab, RigPrefab.transform.position, RigPrefab.transform.rotation, transform);
            origin = rig.GetComponent<XROrigin>(); PhysicalCamera = origin.Camera;
            foreach (var t in rig.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 8;
            origin.transform.position += Vector3.up * height;
            Workflow.RightNearFar = rig.GetComponentsInChildren<NearFarInteractor>(true).FirstOrDefault(i => i.handedness == InteractorHandedness.Right);
            var desktop = rig.GetComponent<ArmyDesktopNavigation>() ?? rig.AddComponent<ArmyDesktopNavigation>();
            desktop.View = PhysicalCamera; desktop.Body = rig.GetComponent<CharacterController>();
            var jump = rig.GetComponentInChildren<JumpProvider>(true);
            if (jump != null)
            {
                var gate = rig.AddComponent<ArmyJumpGate>(); gate.JumpAction = Workflow.JumpAction;
                gate.Blocked = () => Workflow.Preview.Entry != null || Workflow.SalePending ||
                    (Game.Tutorial != null && Game.Tutorial.isActiveAndEnabled && Game.Tutorial.Visible) || Workflow.UIEngaged;
                jump.jumpInput.inputSourceMode = XRInputButtonReader.InputSourceMode.ObjectReference;
                jump.jumpInput.SetObjectReference(gate);
            }
            var listener = MapCamera.GetComponent<AudioListener>(); if (listener != null) listener.enabled = false;
            MapCamera.cullingMask &= ~(1 << 8);
        }
        public void ShowPanel()
        { if (contentRoot == null) return; contentRoot.gameObject.SetActive(true); compactHud.SetActive(false); Recenter(); }
        public void TogglePanel()
        {
            if (PanelVisible) { SetCommander(false); contentRoot.gameObject.SetActive(false); compactHud.SetActive(true); }
            else ShowPanel();
        }
        public void ToggleCompact() { if (compactHud != null) compactHud.SetActive(!compactHud.activeSelf); }
        public void SetCommander(bool enabled)
        {
            CommanderOpen = enabled;
            if (mapRect != null) mapRect.gameObject.SetActive(enabled);
            if (backdrop != null) backdrop.rectTransform.sizeDelta = new Vector2(enabled ? 1280 : 373, 850);
            if (mapRect != null) mapRect.anchoredPosition = new Vector2(18, -66);
            if (controls != null) ((RectTransform)controls.transform).anchoredPosition = new Vector2(enabled ? 907 : 18, -60);
            if (settings != null) ((RectTransform)settings.transform).anchoredPosition = new Vector2(enabled ? 907 : 18, -60);
            if (status != null) status.rectTransform.anchoredPosition = new Vector2(enabled ? 907 : 19, -762);
            if (summary != null) summary.rectTransform.anchoredPosition = new Vector2(enabled ? 18 : 407, -765);
            if (intelPanel != null) intelPanel.rectTransform.anchoredPosition = new Vector2(enabled ? 26 : 400, -66);
            if (intel != null) intel.rectTransform.anchoredPosition = new Vector2(enabled ? 36 : 410, -70);
            if (enabled) ShowPanel();
            foreach (var lane in Game.Lanes) foreach (var bar in lane.GetComponentsInChildren<GroundEnemyHealthBar>()) bar.Viewer = ActiveWorldCamera;
            foreach (var bar in Game.Construction.StructureRoot.GetComponentsInChildren<GroundEnemyHealthBar>()) bar.Viewer = ActiveWorldCamera;
            Recenter();
        }
        public void SetHeight(float value)
        {
            float next = Mathf.Clamp(value, -.6f, .6f);
            if (origin != null) origin.transform.position += Vector3.up * (next - height);
            height = next; PlayerPrefs.SetFloat("Army.Height", height);
        }
        public void SetVolume(string channel, float value)
        { Feedback.Volume("Army" + channel, value); PlayerPrefs.SetFloat("Army." + channel, value); }
        public Vector3 SoundPosition(Vector3 worldPoint)
        {
            if (origin == null || mapRect == null || !CommanderOpen) return worldPoint;
            var uv = MapCamera.WorldToViewportPoint(worldPoint);
            var bounds = mapRect.rect;
            return mapRect.TransformPoint(new Vector3(bounds.xMin + Mathf.Clamp01(uv.x) * bounds.width,
                bounds.yMin + Mathf.Clamp01(uv.y) * bounds.height, 0));
        }
        public void Recenter()
        {
            if (xrCamera == null) return;
            Vector3 forward = Vector3.ProjectOnPlane(xrCamera.transform.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < .01f) forward = Vector3.forward;
            float offset = CommanderOpen ? 0 : .0015f * (1280 - 373) * .5f - .14f;
            Vector3 eye = xrCamera.transform.position;
            if (origin != null && eye.y < origin.transform.position.y + .7f) eye.y = origin.transform.position.y + 1.7f;
            Board.transform.position = eye + forward * ArmyUx.PanelDistance + Vector3.down * .1f + Vector3.Cross(Vector3.up, forward) * offset;
            Board.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
        }
        private void StartWave()
        {
            if (!Game.TutorialComplete) { Help(); return; }
            if (Game.AwaitingFactionChoice || Game.AwaitingFinalUnlock) { ShowPanel(); Refresh(); return; }
            if (Game.GameOver) { Game.Restart(); return; }
            if (briefing.activeSelf) return;
            if (Game.StartNextWave()) { FrameBattlefield(); Feedback.Notice("Wave started", PadPoint(), true); }
            Refresh();
        }
        private void ChooseChart(int index) { Game.LoadChart(Game.AvailableCharts[index]); Refresh(); }
        private void ToggleSettings() { settings.SetActive(!settings.activeSelf); controls.SetActive(!settings.activeSelf); }
        private void Quit()
        {
            if (!quitArmed || Time.unscaledTime > quitUntil)
            { quitArmed = true; quitUntil = Time.unscaledTime + 5; Feedback.Notice("Press Quit again within 5 seconds", PadPoint(), false); return; }
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
        private void Update()
        {
            if (!Ready) return;
            if (XRSettings.isDeviceActive && Board.renderMode != RenderMode.WorldSpace) UseVRBoard();
            refresh -= Time.unscaledDeltaTime;
            if (refresh <= 0) { refresh = .15f; Refresh(); }
            if (Game.CompletedWaves != lastCleared)
            {
                lastCleared = Game.CompletedWaves;
                if (Game.AwaitingFactionChoice || Game.AwaitingFinalUnlock || lastCleared <= 2) ShowPanel();
                if (lastCleared <= 2 && !Game.Victory)
                {
                    string advice = Game.NextEnemyIndex == 1 ? "Fast enemies test lane coverage. Slow them with bunkers." :
                        Game.NextEnemyIndex == 2 ? "Artillery penetrates armor. Keep repair and supply coverage near your firing line." :
                        "Infantry arrives in groups. Splash damage and sustained bunker fire work well together.";
                    briefingText.text = "NEW THREAT\n" + Game.NextThreat + "\n" + advice;
                    briefing.SetActive(true);
                }
            }
        }
        public void Refresh()
        {
            if (!Ready) return;
            var resources = Game.Session.Resources; var baseHealth = Game.Spawner.Objective.Health;
            header.text = "ARMY / " + ArmyUx.Economy(Game.Session);
            status.text = Game.Status;
            string progress = Game.Campaign ? Game.CompletedWaves.ToString() : Game.CompletedWaves + "/" + Game.WaveCount;
            string waveHeading = Game.WaveActive ? "WAVE " : "NEXT WAVE ";
            summary.text = $"BASE {baseHealth.CurrentHealth:0}/{baseHealth.MaxHealth:0} | {waveHeading}{Game.CompletedWaves + 1} | Factions {Game.FactionsUnlocked}/3\nKills {Game.Kills}   Breaches {Game.Breaches}   Built {Game.TowersBuilt}   |   {(Game.Victory ? "VICTORY" : Game.GameOver ? "BASE LOST — restart in Settings" : Game.WaveActive ? "DEFEND THE BASE" : "PREPARATION")}";
            wave.text = $"L {Game.Spawner.ActiveCount} / R {(Game.RightSpawner != null ? Game.RightSpawner.ActiveCount : 0)} / +{Game.PendingCount} incoming\nNext: {Game.NextThreat}";
            for (int i = 0; i < cards.Length; i++)
            {
                var entry = Game.Session.Catalog[i]; var tier = entry.Tiers[Game.Session.GlobalTier(entry)];
                string reason;
                bool eligible = globalTab ? Game.Construction.GlobalUpgradeReason(entry, out reason) : Game.Construction.State(entry, out reason) == CatalogState.Available;
                int next = Game.Session.GlobalTier(entry) + 1;
                cards[i].GetComponentInChildren<Text>().text = globalTab ? next < entry.Tiers.Length ? $"{entry.DisplayName} / Global L{next + 1}\n" + (eligible ? entry.Tiers[next].GlobalPointCost + " Upgrade Points" : reason) : entry.DisplayName + " / Maximum tier" : $"{entry.DisplayName} / L{Game.Session.GlobalTier(entry) + 1}\n" + (eligible ? tier.Stats.PurchaseCost + " Money / Select to build" : reason);
                cards[i].interactable = Game.CanManage && eligible;
            }
            var placed = Game.Construction.Selected;
            bool inspected = placed != null && placed.Selectable;
            catalogGroup.SetActive(!inspected); inspectionGroup.SetActive(inspected);
            selected.text = $"PAD {Game.SelectedPad + 1}/{Game.BuildPads.Length}\n";
            if (inspected)
            {
                var tower = placed.Runtime;
                selected.text = $"{placed.Definition.DisplayName} L{placed.TierIndex + 1}\n";
                var field = tower.GetComponent<ArmyFieldStation>(); var depot = tower.GetComponent<ArmySupplyDepot>();
                selected.text += $"Health {tower.CurrentHealth:0}/{tower.Health.MaxHealth:0} / Armor {tower.Stats.Armor:0}\n";
                selected.text += field != null ? $"Medical stock {field.MedicalSupplies:0}\nHealing pulse {field.HealingRemaining:0.0}s" : depot != null ? $"Supply stock {depot.SupplyAmount:0}\nIncome {depot.ProductionRemaining:0.0}s / transfer {depot.TransferRemaining:0.0}s" : $"Damage {tower.Damage:0} / Range {tower.AttackRange:0.0}m\nCooldown {tower.FireCooldown:0.0}s";
                var nextTier = placed.TierIndex + 1 < placed.Definition.Tiers.Length ? placed.Definition.Tiers[placed.TierIndex + 1] : null;
                selected.text += nextTier != null ? Game.Session.RankNumberFor(placed.Definition.Faction) < nextTier.RequiredRank ? "\nUpgrade: Requires rank " + nextTier.RequiredRank : $"\nUpgrade {nextTier.IndividualMoneyCost} Money + {nextTier.IndividualPointCost} Point" : "\nMaximum level";
                if (placed.RecoverableWreck)
                    selected.text = $"{placed.Definition.DisplayName} L{placed.TierIndex + 1} / WRECK\nHealth 0/{tower.Health.MaxHealth:0}\nInactive — repair to restore service.\nRepair {tower.Stats.RepairCost} Money\nClear wreck: no refund";
                else selected.text += $"\nRepair {tower.Stats.RepairCost} / Sell {tower.Stats.SellValue} Money";
                float radius = tower.GetComponent<ArmyWeapon>() != null ? tower.AttackRange : tower.SupportRange;
                range.enabled = placed.Alive;
                for (int i = 0; i < 65; i++) { float angle = i * Mathf.PI * 2 / 64; range.SetPosition(i, placed.transform.position + new Vector3(Mathf.Cos(angle) * radius, .25f, Mathf.Sin(angle) * radius)); }
            }
            else { selected.text += "EMPTY — choose a tower to build.\nWeapons cover enemies inside their range.\nKeep support towers near the firing line."; range.enabled = false; }
            for (int i = 0; i < management.Count; i++) management[i].interactable = Game.CanManage && inspected;
            management[1].GetComponentInChildren<Text>().text = inspected && placed.RecoverableWreck ? "Restore" : "Repair";
            management[2].GetComponentInChildren<Text>().text = inspected && placed.RecoverableWreck ? "Clear" : "Sell";
            management[0].interactable = Game.CanManage && Game.Construction.IndividualUpgradeReason(placed, out _);
            management[1].interactable &= inspected && placed.Runtime.CurrentHealth < placed.Runtime.Health.MaxHealth && resources.Money >= placed.Runtime.Stats.RepairCost;
            bool placing = Workflow.Preview.Entry != null;
            confirmBuild.interactable = Game.CanManage && placing && Workflow.Preview.Valid;
            rotateBuild.interactable = cancelBuild.interactable = placing;
            int rank = Game.Session.RankNumberFor(TowerDefence.Shared.Faction.Army);
            placementText.text = placing ? Workflow.Preview.Entry.DisplayName + " / " + Workflow.Preview.Reason : "Select a card or inspect a structure.\nARMY / " + Game.Ranks.Ranks[rank - 1].Name + " (" + rank + "/" + Game.Ranks.Ranks.Length + ")";
            nextWave.interactable = !Game.WaveActive && (!Game.Victory || Game.GameOver) && !briefing.activeSelf;
            nextWave.GetComponentInChildren<Text>().text = !Game.TutorialComplete ? ArmyUx.ResumeTutorial : Game.GameOver ? "Game over / Restart" : Game.AwaitingFactionChoice || Game.AwaitingFinalUnlock ? "Faction regions" : Game.WaveActive ? "Wave in progress" : ArmyUx.StartWave(Game.CompletedWaves + 1);
            compactInfo.text = $"ARMY / BASE {baseHealth.CurrentHealth:0}/{baseHealth.MaxHealth:0}\nMONEY {resources.Money} / EXP {resources.Exp}\nNEXT WAVE {Game.CompletedWaves + 1}\nX menu / A commander (VR)\nTab menu / X commander (desktop)";
            bool teaching = Game.Tutorial != null && Game.Tutorial.isActiveAndEnabled && Game.Tutorial.Visible;
            tutorialPrompt.SetActive(teaching);
            if (teaching)
            {
                tutorialTitle.text = Game.Tutorial.Title; tutorialBody.text = Game.Tutorial.Instructions;
                tutorialBack.interactable = Game.Tutorial.StepIndex > 0;
                tutorialNext.GetComponentInChildren<Text>().text = Game.Tutorial.RequiresBuild ? "Choose a defense" : Game.Tutorial.StepIndex + 1 == Game.Tutorial.StepCount ? ArmyUx.FinishTutorial : ArmyUx.Next;
            }
            salePrompt.SetActive(Workflow.SalePending);
            if (Workflow.SalePending) saleText.text = (Workflow.PendingSale.RecoverableWreck ? "Clear wreck: " : "Sell ") + Workflow.PendingSale.Definition.DisplayName + "?\n\nRefund: " + (Workflow.PendingSale.RecoverableWreck ? 0 : Workflow.PendingSale.Runtime.Stats.SellValue) + " Money.\nThe selected structure will be removed.";
            bool choice = Game.AwaitingFactionChoice, final = Game.AwaitingFinalUnlock;
            factionPrompt.SetActive(choice || final);
            navyUnlock.gameObject.SetActive(choice); skyUnlock.gameObject.SetActive(choice); confirmUnlock.gameObject.SetActive(final);
            factionText.text = choice ? "WAVE 10 — UNLOCK A REGION\nChoose Navy's Ocean or Sky's Right Land. Center Land and Army land remain open.\n\nLike Navy's campaign, these are region-only unlocks. Continue fighting Army waves." :
                "WAVE 20 — ALL FACTION REGIONS OPEN\n" + Game.FinalFaction + " regions are now unlocked. Earlier regions remain open.\n\nContinue defending with Army towers; Navy and Sky combat remain separate.";
            intel.text = Time.unscaledTime < tipUntil ? tip : "";
            if (InspectedEnemy != null && InspectedEnemy.IsAlive)
            {
                var enemy = InspectedEnemy; var path = enemy.GetComponent<GroundEnemy>();
                intel.text = $"{enemy.name.Replace("(Clone)", "")}   HP {enemy.Health.CurrentHealth:0}/{enemy.Health.MaxHealth:0}\nSpeed {enemy.MovementSpeed:0.0}  Slow {enemy.Effects.SlowRemaining:0.0}s  DoT {enemy.Effects.PoisonRemaining:0.0}s\nTraveled {path.DistanceTravelled:0}m / remaining {path.RemainingDistance:0}m  Fire {enemy.GetComponent<GroundEnemyAttack>().AttackRemaining:0.0}s";
            }
            intelPanel.gameObject.SetActive(!string.IsNullOrEmpty(intel.text));
        }
        private Vector3 PadPoint() => Game.Construction.Grid.World(Game.Construction.Grid.Get(Game.BuildPads[Game.SelectedPad]));
        private void FrameBattlefield(bool wholeWorld = false)
        {
            var points = new List<Vector3>();
            foreach (var lane in Game.Lanes) foreach (var waypoint in lane.Waypoints) if (waypoint != null) points.Add(waypoint.position);
            foreach (var pad in Game.BuildPads) points.Add(Game.Construction.Grid.World(Game.Construction.Grid.Get(pad)));
            points.Add(Game.Spawner.Objective.transform.position);
            if (wholeWorld && Game.Regions != null)
            {
                var boundsList = new List<Bounds>();
                foreach (var region in Game.Regions.Regions)
                {
                    var renderer = region.Terrain != null ? region.Terrain.GetComponent<Renderer>() : null;
                    if (renderer != null) boundsList.Add(renderer.bounds);
                }
                if (Game.Regions.WaterBounds != null) boundsList.Add(Game.Regions.WaterBounds.bounds);
                foreach (var area in boundsList) { points.Add(area.min); points.Add(area.max); }
            }
            var bounds = new Bounds(points[0], Vector3.zero);
            foreach (var point in points) bounds.Encapsulate(point);
            MapCamera.orthographic = true;
            MapCamera.transform.position = bounds.center + new Vector3(0, 100, -30);
            MapCamera.transform.LookAt(bounds.center);
            float half = 0;
            foreach (var point in points)
            {
                Vector3 offset = point - bounds.center;
                half = Mathf.Max(half, Mathf.Abs(Vector3.Dot(offset, MapCamera.transform.up)), Mathf.Abs(Vector3.Dot(offset, MapCamera.transform.right)) / MapCamera.aspect);
            }
            MapCamera.orthographicSize = half + 5;
            overviewPosition = MapCamera.transform.position; overviewRotation = MapCamera.transform.rotation; overviewSize = MapCamera.orthographicSize;
        }
        private Vector3 overviewPosition; private Quaternion overviewRotation; private float overviewSize;
        private void Focus()
        {
            SetCommander(true);
            if (overviewSize == 0) { overviewPosition = MapCamera.transform.position; overviewRotation = MapCamera.transform.rotation; overviewSize = MapCamera.orthographicSize; }
            var point = PadPoint(); MapCamera.transform.SetPositionAndRotation(point + new Vector3(3, 18, -10), Quaternion.LookRotation(new Vector3(-3, -18, 10)));
            MapCamera.orthographicSize = 14;
        }
        private void Overview() { SetCommander(true); FrameBattlefield(true); }
        private void ShowTutorial(string key, string message, Vector3 point)
        {
            if (!tutorials.Add(key)) return;
            tip = message; tipUntil = Time.unscaledTime + 7;
            foreach (var sign in tutorialSigns) if (sign != null) Destroy(sign);
            tutorialSigns.Clear();
            var go = new GameObject("Army tutorial " + key); go.transform.SetParent(transform, false);
            go.transform.position = point + Vector3.up * 3;
            var text = go.AddComponent<TextMeshPro>(); text.font = Feedback.WorldFont;
            text.fontSize = 6 * TextSize / 18; text.alignment = TextAlignmentOptions.Center; text.text = message;
            text.rectTransform.sizeDelta = new Vector2(35, 6);
            text.color = Color.yellow; go.transform.rotation = ActiveWorldCamera.transform.rotation;
            tutorialSigns.Add(go); Destroy(go, 7);
        }
        private RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.layer = 5; go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform; rect.anchorMin = rect.anchorMax = new Vector2(0, 1); rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y); rect.sizeDelta = new Vector2(w, h); return rect;
        }
        private Image Panel(Transform parent, string name, float x, float y, float w, float h)
        { var image = Rect(parent, name, x, y, w, h).gameObject.AddComponent<Image>(); panels.Add(image); return image; }
        private Text Label(Transform parent, string text, float x, float y, float w, float h, int size)
        {
            var label = Rect(parent, text, x, y, w, h).gameObject.AddComponent<Text>(); label.font = Font; label.fontSize = size;
            label.text = text; label.raycastTarget = false; label.verticalOverflow = VerticalWrapMode.Truncate; texts.Add(label); return label;
        }
        private Button Button(Transform parent, string text, float x, float y, float w, float h, Action action)
        {
            var rect = Rect(parent, text, x, y, w, h); var image = rect.gameObject.AddComponent<Image>(); image.color = ArmyUx.Button;
            var button = rect.gameObject.AddComponent<Button>(); button.targetGraphic = image;
            var colors = button.colors; colors.highlightedColor = new Color(.55f, 1, 1); colors.pressedColor = Color.yellow; colors.disabledColor = new Color(.28f, .32f, .34f); button.colors = colors;
            var label = Label(rect, text, 8, 2, w - 16, h - 4, 18); label.alignment = TextAnchor.MiddleCenter;
            button.onClick.AddListener(() => action()); return button;
        }
        private void Slider(Transform parent, string label, float y, float min, float max, float value, Action<float> action)
        {
            Label(parent, label, 0, y, 350, 30, 18);
            var rect = Rect(parent, label + " slider", 10, y + 35, 330, 28);
            var track = rect.gameObject.AddComponent<Image>(); track.color = new Color(.2f, .3f, .35f);
            var handle = Rect(rect, "Handle", 0, 0, 28, 28); handle.anchorMin = Vector2.zero; handle.anchorMax = Vector2.one;
            handle.anchoredPosition = Vector2.zero; handle.sizeDelta = new Vector2(28, 0); handle.pivot = new Vector2(.5f, .5f);
            handle.gameObject.AddComponent<Image>().color = Color.cyan;
            var slider = rect.gameObject.AddComponent<Slider>(); slider.handleRect = handle; slider.targetGraphic = handle.GetComponent<Image>();
            slider.minValue = min; slider.maxValue = max; slider.value = value; slider.onValueChanged.AddListener(v => action(v));
        }
        private void OnDestroy()
        {
            if (MapCamera != null) MapCamera.targetTexture = null;
            if (map != null) { map.Release(); Destroy(map); }
            if (rangeMaterial != null) Destroy(rangeMaterial);
        }
    }
    public sealed class ArmyMapInput : MonoBehaviour, IPointerClickHandler, IPointerMoveHandler
    {
        public ArmyCommandBoard Board;
        public void OnPointerMove(PointerEventData data)
        {
            var rect = (RectTransform)transform;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, data.position, data.enterEventCamera, out var point))
                Board.MapHover(new Vector2((point.x - rect.rect.xMin) / rect.rect.width, (point.y - rect.rect.yMin) / rect.rect.height));
        }
        public void OnPointerClick(PointerEventData data)
        {
            var rect = (RectTransform)transform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, data.position, data.pressEventCamera, out var point)) return;
            var bounds = rect.rect;
            Board.MapClick(new Vector2((point.x - bounds.xMin) / bounds.width, (point.y - bounds.yMin) / bounds.height));
        }
    }
}
