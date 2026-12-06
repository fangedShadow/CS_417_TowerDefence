using UnityEngine;
using UnityEngine.InputSystem;
using TowerDefence.Battlefield;

namespace TowerDefence.Army
{
    // Army follows Navy's documented controls and terminology without changing Navy.
    public static class ArmyUx
    {
        public const int FirstUnlockWave = 10, FinalUnlockWave = 20;
        public const float PanelDistance = 2.6f;
        public const string ResumeTutorial = "Resume tutorial", Next = "Next", Back = "Back", HideInstructions = "Hide instructions", FinishTutorial = "Finish tutorial";
        public const string Controls = "Right trigger: select / confirm. Right grip: cancel.\nY: building panel. X: overview, or switch open management pages. A: minimap. B: jump.\nLeft stick: move. Right stick: turn. Settings: blink steps and rest-frame dots. Movement stays available with menus open.";
        public static readonly Color Panel = new Color(.035f, .065f, .09f, .98f), Button = new Color(.08f, .25f, .31f), Text = new Color(.88f, .94f, .95f);
        public static bool Pressed(InputActionReference action) => action != null && action.action != null && action.action.WasPressedThisFrame();
        public static bool CancelPressed(InputActionReference action) => Pressed(action) || (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame);
        public static bool MenuPressed(InputActionReference action) => Pressed(action) || (Keyboard.current != null && (Keyboard.current.tabKey.wasPressedThisFrame || Keyboard.current.yKey.wasPressedThisFrame));
        public static bool CommanderPressed(InputActionReference action) => Pressed(action) || (Keyboard.current != null && Keyboard.current.xKey.wasPressedThisFrame);
        public static bool RotatePressed => Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame;
        public static string StartWave(int next) => "Start wave " + next;
        public static string Economy(BattlefieldSession session) => $"MONEY  {session.Resources.Money}     EXP  {session.Resources.Exp}     UPGRADE POINTS  {session.Resources.UpgradePoints}";
    }
    public interface IArmyOnboarding
    {
        int StepIndex { get; }
        bool Completed { get; }
        bool Replay { get; }
        void Begin(bool replay = false);
        bool Next();
        void Back();
        void ShowCurrent();
    }
}
