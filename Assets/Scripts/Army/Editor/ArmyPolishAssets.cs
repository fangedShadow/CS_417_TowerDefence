using System;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using TowerDefence.Shared;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Audio;
using Object = UnityEngine.Object;

namespace TowerDefence.Army.Editor
{
    public static class ArmyPolishAssets
    {
        [MenuItem("Tower Defence/Army/Install Command Board and Feedback")]
        public static void Install()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            const string root = "Assets/Prefabs/Army";
            Directory.CreateDirectory(root + "/Loot");
            Directory.CreateDirectory("Assets/Shared/Data/Army/Audio"); AssetDatabase.Refresh();
            var mixer = CreateMixer();
            var scene = EditorSceneManager.OpenScene(ArmyDefenseAssets.ScenePath);
            var game = Object.FindAnyObjectByType<ArmyDefenseGame>();
            var feedback = game.GetComponent<ArmyFeedback>() ?? game.gameObject.AddComponent<ArmyFeedback>();
            feedback.Game = game; feedback.Mixer = mixer;
            if (mixer != null)
            {
                feedback.CombatGroup = mixer.FindMatchingGroups("Combat").First();
                feedback.InterfaceGroup = mixer.FindMatchingGroups("Alerts").First();
            }
            var board = game.GetComponent<ArmyCommandBoard>() ?? game.gameObject.AddComponent<ArmyCommandBoard>();
            board.Game = game; board.Feedback = feedback;
            if (board.MapCamera == null) board.MapCamera = Camera.main;
            board.RigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Shared/Battlefield/BattlefieldPlayerRig.prefab");
            board.Font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Shared/Data/Army/Fonts/SourceCodePro-Regular.ttf");
            board.SimpleFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/TextMesh Pro/Fonts/LiberationSans.ttf");
            feedback.Font = board.SimpleFont;
            feedback.WorldFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            var salvage = GameObject.CreatePrimitive(PrimitiveType.Cube); salvage.name = "ArmySalvage";
            salvage.transform.localScale = Vector3.one * .45f;
            Object.DestroyImmediate(salvage.GetComponent<Collider>());
            salvage.GetComponent<Renderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(root + "/Materials/ArmyAmber.mat");
            salvage.AddComponent<ArmyLoot>();
            PrefabUtility.SaveAsPrefabAsset(salvage, root + "/Loot/ArmySalvage.prefab"); Object.DestroyImmediate(salvage);
            game.LootPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(root + "/Loot/ArmySalvage.prefab").GetComponent<ArmyLoot>();
            var artillery = AssetDatabase.LoadAssetAtPath<TowerStatsData>("Assets/Shared/Data/Army/Towers/Artillery_L2.asset");
            artillery.PoisonDamage = 4; artillery.PoisonDuration = 3; artillery.PoisonTickInterval = 1; EditorUtility.SetDirty(artillery);
            EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            Debug.Log("Army command board, salvage, L2 shell payload and feedback installed.");
        }
        private static AudioMixer CreateMixer()
        {
            const string path = "Assets/Shared/Data/Army/Audio/Army.mixer";
            var existing = AssetDatabase.LoadAssetAtPath<AudioMixer>(path);
            if (existing != null) return existing;
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
            var assembly = typeof(UnityEditor.Editor).Assembly;
            var type = assembly.GetType("UnityEditor.Audio.AudioMixerController", true);
            var groupType = assembly.GetType("UnityEditor.Audio.AudioMixerGroupController", true);
            var parameterType = assembly.GetType("UnityEditor.Audio.ExposedAudioParameter", true);
            var mixer = (AudioMixer)type.GetMethod("CreateMixerControllerAtPath", flags).Invoke(null, new object[] { path });
            var master = type.GetProperty("masterGroup", flags).GetValue(mixer);
            string[] names = { "Combat", "Alerts" };
            var groups = Array.CreateInstance(groupType, names.Length);
            var parameters = Array.CreateInstance(parameterType, names.Length);
            for (int i = 0; i < names.Length; i++)
            {
                var group = type.GetMethod("CreateNewGroup", flags).Invoke(mixer, new object[] { names[i], true });
                groups.SetValue(group, i);
                var parameter = Activator.CreateInstance(parameterType);
                parameterType.GetField("guid", flags).SetValue(parameter, groupType.GetMethod("GetGUIDForVolume", flags).Invoke(group, null));
                parameterType.GetField("name", flags).SetValue(parameter, "Army" + names[i]);
                parameters.SetValue(parameter, i);
            }
            groupType.GetProperty("children", flags).SetValue(master, groups);
            type.GetProperty("exposedParameters", flags).SetValue(mixer, parameters);
            EditorUtility.SetDirty(mixer); AssetDatabase.SaveAssets();
            return mixer;
        }
        public static void RemoveUnusedMusicGroup()
        {
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>("Assets/Shared/Data/Army/Audio/Army.mixer");
            if (mixer == null) return;
            var groups = mixer.FindMatchingGroups("Music");
            if (groups.Length == 0) return;
            var list = Array.CreateInstance(groups[0].GetType(), groups.Length);
            for (int i = 0; i < groups.Length; i++) list.SetValue(groups[i], i);
            mixer.GetType().GetMethod("DeleteGroups", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).Invoke(mixer, new object[] { list });
            EditorUtility.SetDirty(mixer); AssetDatabase.SaveAssets();
        }
        [MenuItem("Tower Defence/Army/Build Review Player")]
        public static void BuildReviewPlayer()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string output = Path.GetFullPath("../Builds/ArmyReview/TowerDefense.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = output, target = BuildTarget.StandaloneWindows64, options = BuildOptions.Development
            });
            if (report.summary.result != BuildResult.Succeeded) throw new InvalidOperationException("Army review build failed: " + report.summary.result);
            Debug.Log("Army review build succeeded: " + output);
        }
        public static void InspectMixerAPI()
        {
            var type = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.Audio.AudioMixerController");
            var group = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.Audio.AudioMixerGroupController");
            var effect = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.Audio.AudioMixerEffectController");
            File.WriteAllText("Temp/Verification/mixer-api.txt", string.Join("\n", new[] { type, group, effect }.SelectMany(t =>
                new[] { t.FullName }.Concat(t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance).Where(m =>
                m.Name.Contains("Creat") || m.Name.Contains("Expos") || m.Name.Contains("Param") || m.Name.Contains("Group") || t == group).Select(m => m.ToString())))));
        }
    }
}
