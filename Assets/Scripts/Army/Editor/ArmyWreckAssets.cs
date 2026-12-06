using TowerDefence.Shared;
using UnityEditor;
using UnityEngine;

namespace TowerDefence.Army.Editor
{
    public static class ArmyWreckAssets
    {
        [MenuItem("Tower Defence/Army/Enable Repairable Wrecks")]
        public static void Install()
        {
            foreach(string role in new[]{"Bunker","Artillery","FieldStation","SupplyDepot"})
                for(int level=1;level<=2;level++)
                {
                    string path=$"Assets/Prefabs/Army/Towers/{role}_L{level}.prefab";
                    var root=PrefabUtility.LoadPrefabContents(path);
                    try
                    {
                        var health=new SerializedObject(root.GetComponent<CombatHealth>());
                        health.FindProperty("repairableAfterDeath").boolValue=true;
                        health.ApplyModifiedPropertiesWithoutUndo();
                        if(root.GetComponent<ArmyTowerWreck>()==null)root.AddComponent<ArmyTowerWreck>();
                        PrefabUtility.SaveAsPrefabAsset(root,path);
                    }
                    finally {PrefabUtility.UnloadPrefabContents(root);}
                }
            AssetDatabase.SaveAssets();
            Debug.Log("Repairable wrecks enabled on all eight Army tower prefabs only.");
        }
    }
}
