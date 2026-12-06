using TowerDefence.Shared;
using UnityEngine;

namespace TowerDefence.Army
{
    // Briefly show the earned salvage, then collect it automatically: no pickup chores.
    public sealed class ArmyLoot : MonoBehaviour
    {
        private IPlayerResources resources;
        private int money, exp;
        private float age;
        private bool bound, collected;
        public bool Collected => collected;
        public void Bind(IPlayerResources pool, int cash, int experience)
        { resources = pool; money = Mathf.Max(0, cash); exp = Mathf.Max(0, experience); bound = true; }
        private void Update() => Advance(Time.deltaTime);
        public void Advance(float deltaTime)
        {
            if (!bound || collected || deltaTime <= 0 || !float.IsFinite(deltaTime)) return;
            age += deltaTime;
            transform.Rotate(0, deltaTime * 140, 0, Space.World);
            transform.position += Vector3.up * (deltaTime * .6f);
            if (age < .7f) return;
            collected = true;
            resources?.AddMoney(money);
            resources?.AddExp(exp);
            Destroy(gameObject);
        }
    }
}
