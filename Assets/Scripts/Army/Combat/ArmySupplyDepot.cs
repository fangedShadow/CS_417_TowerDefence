using TowerDefence.Shared;
using UnityEngine;

namespace TowerDefence.Army
{
    [RequireComponent(typeof(TowerRuntime))]
    public sealed class ArmySupplyDepot : MonoBehaviour
    {
        public float SupplyAmount { get; private set; } = 20;
        private TowerRuntime runtime;
        private IPlayerResources resources;
        private IProductionActivity activity;
        private float production, transfer;
        public float ProductionRemaining => Mathf.Max(0, production);
        public float TransferRemaining => Mathf.Max(0, transfer);
        public event System.Action<int> Produced;
        public void Bind(IPlayerResources pool, IProductionActivity state) { resources = pool; activity = state; }
        private void Awake()
        {
            runtime = GetComponent<TowerRuntime>();
            production = runtime.Stats != null ? runtime.Stats.ResourceGenerationInterval : 8;
        }
        private void Update() => Advance(Time.deltaTime);
        public void Advance(float deltaTime)
        {
            if (!isActiveAndEnabled || !runtime.CanReceiveBuff || resources == null || activity == null ||
                !activity.ProductionActive || deltaTime <= 0 || !float.IsFinite(deltaTime)) return;
            production -= deltaTime;
            if (production <= 0)
            {
                production = Mathf.Max(.1f, runtime.Stats.ResourceGenerationInterval);
                resources.AddMoney(runtime.Stats.ResourceGenerationAmount);
                SupplyAmount = Mathf.Min(40, SupplyAmount + 4);
                Produced?.Invoke(runtime.Stats.ResourceGenerationAmount);
            }
            transfer -= deltaTime;
            if (transfer > 0) return;
            transfer = 1;
            foreach (var tower in ArmyTargeting.Towers(transform.position, runtime.SupportRange))
            {
                if (SupplyAmount < 1) break;
                if (tower.GetComponent<ArmyWeapon>() == null || tower.FireCooldown <= 0) continue;
                tower.FireCooldown = Mathf.Max(0, tower.FireCooldown - .2f);
                SupplyAmount--;
            }
        }
    }
}
