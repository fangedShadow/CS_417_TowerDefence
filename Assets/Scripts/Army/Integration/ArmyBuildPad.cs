using UnityEngine;

namespace TowerDefence.Army
{
    public sealed class ArmyBuildPad : MonoBehaviour
    {
        public ArmyDefenseGame Game;
        public int Index;
        public bool HighContrast;
        private bool previousContrast;
        private bool previousOccupied;
        private Renderer surface;
        private Renderer[] corners;
        private MaterialPropertyBlock colors;
        private int previousState = -1;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private void Awake()
        {
            surface = GetComponent<Renderer>(); colors = new MaterialPropertyBlock();
            corners = System.Array.FindAll(GetComponentsInChildren<Renderer>(true), item => item != surface);
            // The collider remains clickable; an empty site never paints over the terrain.
            if (surface != null) surface.enabled = false;
        }
        private void LateUpdate()
        {
            if (Game == null || Game.Construction == null || surface == null || Index >= Game.BuildPads.Length) return;
            var cell = Game.Construction.Grid.Get(Game.BuildPads[Index]);
            bool occupied = cell != null && cell.Occupied;
            int state = Game.SelectedPad == Index ? 2 : cell != null && cell.Occupied ? 1 : 0;
            if (state == previousState && previousContrast == HighContrast && previousOccupied == occupied) return;
            previousState = state;
            previousContrast = HighContrast;
            previousOccupied = occupied;
            colors.SetColor(BaseColor, state == 2 ? new Color(.8f, .68f, .3f) : HighContrast ? Color.white : new Color(.36f, .38f, .31f));
            foreach (var corner in corners) { corner.enabled = !occupied; corner.SetPropertyBlock(colors); }
        }
    }
}
