using TowerDefence.Shared;
using UnityEngine;

namespace TowerDefence.Army
{
    [RequireComponent(typeof(TowerRuntime))]
    public sealed class ArmyFieldStation : MonoBehaviour
    {
        [Min(1)] public float HealingAmount = 12;
        [Min(.1f)] public float HealingInterval = 1.5f;
        public float MedicalSupplies { get; private set; } = 40;
        private TowerRuntime runtime;
        private IProductionActivity activity;
        private float cooldown;
        public float HealingRemaining => Mathf.Max(0, cooldown);
        public event System.Action<TowerRuntime> Healed;
        public void Bind(IProductionActivity state) => activity = state;
        private void Awake() => runtime = GetComponent<TowerRuntime>();
        private void Update() => Advance(Time.deltaTime);
        public void Advance(float deltaTime)
        {
            if (!isActiveAndEnabled || !runtime.CanReceiveBuff || deltaTime <= 0 || !float.IsFinite(deltaTime) ||
                (activity != null && !activity.ProductionActive)) return;
            MedicalSupplies = Mathf.Min(40, MedicalSupplies + deltaTime * .5f);
            cooldown -= deltaTime;
            if (cooldown > 0) return;
            cooldown = HealingInterval;
            foreach (var tower in ArmyTargeting.Towers(transform.position, runtime.SupportRange))
            {
                if (tower == runtime || tower.CurrentHealth >= tower.Health.MaxHealth || MedicalSupplies < 1) continue;
                tower.Health.Repair(HealingAmount);
                MedicalSupplies--;
                Healed?.Invoke(tower);
            }
        }
    }
}
