using System.Linq;
using TowerDefence.Battlefield;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

namespace TowerDefence.Army.Editor
{
    public static class ArmyConsistencyAssets
    {
        [MenuItem("Tower Defence/Army/Align Army Workflow with Navy")]
        public static void Apply()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(ArmyDefenseAssets.ScenePath);
            var game = Object.FindAnyObjectByType<ArmyDefenseGame>();
            var board = game.GetComponent<ArmyCommandBoard>();
            var tutorial = game.GetComponent<ArmyOnboarding>() ?? game.gameObject.AddComponent<ArmyOnboarding>();
            tutorial.Game = game; game.Tutorial = tutorial;
            var preview = game.GetComponent<ConstructionPreview>() ?? game.gameObject.AddComponent<ConstructionPreview>();
            preview.Construction = game.Construction;
            var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Shared/Battlefield/Battlefield.prefab");
            var sourcePreview = source.GetComponentInChildren<ConstructionPreview>(true);
            preview.ValidMaterial = sourcePreview.ValidMaterial; preview.InvalidMaterial = sourcePreview.InvalidMaterial; preview.OccupiedMaterial = sourcePreview.OccupiedMaterial;
            var workflow = game.GetComponent<ArmyWorkflow>() ?? game.gameObject.AddComponent<ArmyWorkflow>();
            workflow.Game = game; workflow.Board = board; workflow.Preview = preview; board.Workflow = workflow;
            InputActionReference Action(string name) => AssetDatabase.LoadAssetAtPath<InputActionReference>("Assets/Shared/Data/Phase2/Input/" + name + ".asset");
            workflow.SelectAction = Action("RightSelect"); workflow.CancelAction = Action("Cancel");
            workflow.MenuAction = Action("Menu"); workflow.CommanderAction = Action("Commander");
            workflow.SecondaryMapAction = Action("SecondaryMap"); workflow.JumpAction = Action("Jump");
            // The preview scene's inherited rig stays inactive; Army owns its runtime rig.
            foreach (var rig in Object.FindObjectsByType<XROrigin>(FindObjectsInactive.Include, FindObjectsSortMode.None)) rig.gameObject.SetActive(false);
            var navyRanks = AssetDatabase.LoadAssetAtPath<FactionRankData>("Assets/Shared/Data/Phase2/NavyRanks.asset");
            string[] titles = { "Private", "Corporal", "Sergeant", "Lieutenant", "General" };
            game.Ranks.Ranks = navyRanks.Ranks.Select((r, i) => new RankEntry { Name = titles[i], RequiredExp = r.RequiredExp }).ToArray();
            EditorUtility.SetDirty(game.Ranks);
            foreach (var entry in game.Session.Catalog)
            {
                if (entry.Tiers.Length > 1) entry.Tiers[1].RequiredRank = 2;
                EditorUtility.SetDirty(entry);
            }
            EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            Debug.Log("Army-only consistency update saved: Navy input assets, shared preview, guided tutorial, five rank thresholds and L2 rank gate. No Navy assets modified.");
        }
    }
}
