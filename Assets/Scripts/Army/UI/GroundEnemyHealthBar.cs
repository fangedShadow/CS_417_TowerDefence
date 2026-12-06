using TowerDefence.Shared;
using UnityEngine;

namespace TowerDefence.Army
{
    public sealed class GroundEnemyHealthBar : MonoBehaviour
    {
        public CombatHealth Health;
        public Transform Fill;
        public Camera Viewer;

        private void LateUpdate()
        {
            if (Health == null || Fill == null) return;
            float fraction = Mathf.Clamp01(Health.CurrentHealth / Mathf.Max(1, Health.MaxHealth));
            Fill.localScale = new Vector3(fraction, .12f, .04f);
            Fill.localPosition = new Vector3((fraction - 1) * .5f, 0, -.03f);
            if (Viewer == null) Viewer = Camera.main;
            if (Viewer != null) transform.rotation = Viewer.transform.rotation;
        }
    }
}
