using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TowerDefence.Army.Editor
{
    // Geometry is authored here in metres. Only visual children and muzzle bindings change.
    public static class ArmyTurretModels
    {
        const string Root = "Assets/Prefabs/Army";
        const string MeshRoot = Root + "/Models/Turrets";
        static Material olive, edge, metal, concrete, brass, glass, recess;
        static Mesh block, drum;

        [MenuItem("Tower Defence/Army/Install Low Poly Turret Models")]
        public static void Install()
        {
            PrepareGeometry();
            foreach (string role in new[] { "Bunker", "Artillery" })
                for (int level = 1; level <= 2; level++) UpdatePrefab(role, level);
            AssetDatabase.SaveAssets();
            RenderGallery();
            Debug.Log("Army low-poly turret models installed: Bunker and Artillery, L1/L2. Gameplay stats preserved.");
        }

        internal static void PrepareGeometry()
        {
            Directory.CreateDirectory(MeshRoot);
            Directory.CreateDirectory("Assets/Prefabs/Army/Models/Source");
            AssetDatabase.Refresh();
            olive = Mat("TurretOlive", new Color(.29f, .36f, .19f));
            edge = Mat("TurretSand", new Color(.56f, .57f, .36f));
            metal = Mat("TurretGunmetal", new Color(.105f, .13f, .13f));
            concrete = Mat("TurretConcrete", new Color(.42f, .43f, .36f));
            brass = Mat("TurretBrass", new Color(.69f, .47f, .16f));
            glass = Mat("TurretOptic", new Color(.16f, .57f, .61f));
            recess = Mat("TurretRecess", new Color(.018f, .023f, .022f));
            block = SaveMesh("ChamferedBlock", Prism(true), "Assets/Prefabs/Army/Models/Source");
            drum = SaveMesh("OctagonalDrum", Prism(false), "Assets/Prefabs/Army/Models/Source");
        }

        internal static Material Mat(string name, Color color)
        {
            string path = Root + "/Materials/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, path); }
            mat.SetColor("_BaseColor", color); mat.SetFloat("_Smoothness", .16f);
            EditorUtility.SetDirty(mat); return mat;
        }
        static Mesh SaveMesh(string name, Mesh value, string directory = MeshRoot)
        {
            string path = directory + "/" + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            value.name = name;
            if (existing == null) { AssetDatabase.CreateAsset(value, path); return value; }
            EditorUtility.CopySerialized(value, existing); Object.DestroyImmediate(value); return existing;
        }
        // Split vertices per face preserve flat lighting and a deliberately faceted silhouette.
        static Mesh Prism(bool rectangle)
        {
            Vector2[] outline = rectangle ? new[] { new Vector2(-.38f,-.5f), new Vector2(.38f,-.5f), new Vector2(.5f,-.38f), new Vector2(.5f,.38f), new Vector2(.38f,.5f), new Vector2(-.38f,.5f), new Vector2(-.5f,.38f), new Vector2(-.5f,-.38f) }
                : Enumerable.Range(0,8).Select(i => new Vector2(Mathf.Cos(i*Mathf.PI/4),Mathf.Sin(i*Mathf.PI/4))*.5f).ToArray();
            var vertices = new List<Vector3>(); var triangles = new List<int>();
            Action<Vector3,Vector3,Vector3> tri = (a,b,c) => { int n=vertices.Count; vertices.AddRange(new[]{a,b,c}); triangles.AddRange(new[]{n,n+1,n+2}); };
            Vector3 P(int i,float y,float inset) => new Vector3(outline[i].x*inset,y,outline[i].y*inset);
            float[] heights={-.5f,-.40f,.40f,.5f}; float[] scales={.83f,1,1,.83f};
            for(int i=0;i<8;i++)
            {
                int j=(i+1)%8;
                tri(new Vector3(0,.5f,0),P(j,.5f,.83f),P(i,.5f,.83f));
                tri(new Vector3(0,-.5f,0),P(i,-.5f,.83f),P(j,-.5f,.83f));
                for(int r=0;r<3;r++)
                {
                    var a=P(i,heights[r],scales[r]); var b=P(j,heights[r],scales[r]);
                    var c=P(j,heights[r+1],scales[r+1]); var d=P(i,heights[r+1],scales[r+1]);
                    tri(a,c,b); tri(a,d,c);
                }
            }
            var mesh=new Mesh(); mesh.SetVertices(vertices); mesh.SetTriangles(triangles,0); mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh;
        }
        internal static Transform Group(Transform parent,string name,Vector3 position)
        { var t=new GameObject(name).transform; t.SetParent(parent,false); t.localPosition=position; return t; }
        internal static Transform Part(Transform parent,string name,Vector3 position,Vector3 size,Material mat,bool round=false)
        {
            var t=Group(parent,name,position); t.localScale=size;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=round?drum:block;
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial=mat; return t;
        }
        static Transform Tube(Transform p,string name,Vector3 pos,float diameter,float length,Material mat)
        { var t=Part(p,name,pos,new Vector3(diameter,length,diameter),mat,true); t.localRotation=Quaternion.Euler(90,0,0); return t; }
        static void UpdatePrefab(string role,int level)
        {
            string path=Root+"/Towers/"+role+"_L"+level+".prefab";
            var go=PrefabUtility.LoadPrefabContents(path);
            try
            {
                var weapon=go.GetComponent<ArmyWeapon>();
                foreach(Transform child in go.transform.Cast<Transform>().ToArray())
                    if(new[]{"Footing","Body","Turret","LowPolyModel"}.Contains(child.name)) Object.DestroyImmediate(child.gameObject);
                if(go.GetComponentInChildren<GroundEnemyHealthBar>(true)==null)
                {
                    var template=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/Towers/FieldStation_L1.prefab").GetComponentInChildren<GroundEnemyHealthBar>(true);
                    var bar=Object.Instantiate(template,go.transform,false);
                    bar.name="HealthBar"; bar.Health=go.GetComponent<TowerDefence.Shared.CombatHealth>();
                }
                var visual=Group(go.transform,"LowPolyModel",Vector3.zero);
                bool heavy=level==2, gun=role=="Bunker";
                Part(visual,"Concrete plinth",new Vector3(0,.14f,0),new Vector3(2.1f,.28f,1.95f),concrete);
                Part(visual,"Armored pedestal",new Vector3(0,.48f,0),new Vector3(1.55f,.48f,1.45f),olive);
                Part(visual,"Bearing ring",new Vector3(0,.78f,0),new Vector3(1.35f,.16f,1.35f),metal,true);
                for(int x=-1;x<=1;x+=2) for(int z=-1;z<=1;z+=2)
                {
                    Part(visual,"Mounting foot",new Vector3(x*.80f,.29f,z*.70f),new Vector3(.30f,.16f,.32f),edge);
                    Part(visual,"Anchor bolt",new Vector3(x*.80f,.39f,z*.70f),new Vector3(.10f,.08f,.10f),metal,true);
                }
                for(int i=0;i<4;i++) Part(visual,"Pedestal vent",new Vector3(-.25f+i*.17f,.49f,-.728f),new Vector3(.08f,.20f,.025f),metal);
                var turret=Group(visual,"Turret",new Vector3(0,1.04f,0));
                Part(turret,"Sloped armor housing",new Vector3(0,.12f,-.12f),new Vector3(gun?1.25f:1.40f,.62f,1.12f),olive);
                Part(turret,"Upper armor cap",new Vector3(0,.46f,-.17f),new Vector3(1.10f,.12f,.90f),edge);
                Part(turret,"Service hatch",new Vector3(0,.54f,-.26f),new Vector3(.44f,.07f,.40f),olive);
                Part(turret,"Hatch handle",new Vector3(0,.59f,-.26f),new Vector3(.20f,.04f,.05f),metal);
                Part(turret,"Optic housing",new Vector3(.38f,.59f,.12f),new Vector3(.24f,.16f,.26f),metal);
                Part(turret,"Optic lens",new Vector3(.38f,.59f,.258f),new Vector3(.16f,.08f,.025f),glass);
                Part(turret,"Rear radio antenna",new Vector3(-.43f,.80f,-.47f),new Vector3(.035f,.65f,.035f),metal);
                if(gun) MachineGun(turret,heavy); else Cannon(turret,heavy);
                if(heavy)
                {
                    for(int x=-1;x<=1;x+=2) Part(turret,"L2 applique cheek",new Vector3(x*.70f,.10f,-.06f),new Vector3(.16f,.46f,.85f),edge);
                    for(int i=0;i<2;i++) Part(turret,"L2 recognition stripe",new Vector3(-.20f+i*.18f,.527f,.12f),new Vector3(.08f,.018f,.22f),brass);
                }
                weapon.Turret=turret;
                weapon.Muzzle=Group(turret,"Muzzle",new Vector3(0,.13f,gun?1.43f:1.90f));
                // Material batching is restricted to each rigid assembly so yaw stays functional.
                Bake(turret,role+"_L"+level+"_Head"); Bake(visual,role+"_L"+level+"_Base");
                PrefabUtility.SaveAsPrefabAsset(go,path);
            }
            finally { PrefabUtility.UnloadPrefabContents(go); }
        }
        static void MachineGun(Transform t,bool heavy)
        {
            Part(t,"Receiver",new Vector3(0,.13f,.52f),new Vector3(.48f,.35f,.65f),metal);
            foreach(float x in heavy?new[]{-.17f,.17f}:new[]{0f})
            {
                Tube(t,"Cooling jacket",new Vector3(x,.13f,.97f),.17f,.66f,metal);
                for(int i=0;i<4;i++) Tube(t,"Cooling rib",new Vector3(x,.13f,.75f+i*.14f),.22f,.045f,edge);
                Tube(t,"Muzzle shroud",new Vector3(x,.13f,1.32f),.23f,.19f,metal);
                Tube(t,"Recessed bore",new Vector3(x,.13f,1.421f),.115f,.008f,recess);
            }
            Part(t,"Ammunition box",new Vector3(-.72f,.05f,-.02f),new Vector3(.40f,.53f,.60f),olive);
            Part(t,"Ammo lid",new Vector3(-.72f,.34f,-.02f),new Vector3(.44f,.07f,.65f),edge);
            for(int i=0;i<6;i++)
            {
                float x=-.66f+i*.09f;
                Tube(t,"Linked ammunition",new Vector3(x,.30f+Mathf.Sin(i*Mathf.PI/5)*.13f,.31f),.065f,.22f,brass);
            }
            Part(t,"Feed cover",new Vector3(-.12f,.34f,.42f),new Vector3(.29f,.08f,.34f),olive);
        }
        static void Cannon(Transform t,bool heavy)
        {
            Part(t,"Gun mantlet",new Vector3(0,.13f,.48f),new Vector3(.80f,.60f,.36f),edge);
            Tube(t,"Breech sleeve",new Vector3(0,.13f,.78f),.44f,.62f,metal);
            Tube(t,"Faceted cannon barrel",new Vector3(0,.13f,1.26f),.26f,.80f,olive);
            Tube(t,"Barrel collar",new Vector3(0,.13f,1.04f),.36f,.13f,edge);
            Part(t,"Muzzle brake",new Vector3(0,.13f,1.75f),new Vector3(.43f,.36f,.30f),metal);
            Part(t,"Bore inset",new Vector3(0,.13f,1.905f),new Vector3(.22f,.17f,.012f),recess);
            for(int side=-1;side<=1;side+=2)
            {
                for(int i=0;i<2;i++) Part(t,"Muzzle brake port",new Vector3(side*.22f,.13f,1.68f+i*.13f),new Vector3(.018f,.15f,.045f),recess);
                Tube(t,"Recoil cylinder",new Vector3(side*.34f,.13f,.87f),.16f,heavy?.75f:.50f,metal);
            }
            Part(t,"Rear shell rack",new Vector3(0,.11f,-.81f),new Vector3(.98f,.31f,.30f),metal);
            for(int i=0;i<(heavy?4:3);i++) Tube(t,"Spare shell",new Vector3(-.30f+i*.20f,.27f,-.79f),.14f,.38f,brass);
        }
        internal static void Bake(Transform parent,string name,string directory = MeshRoot)
        {
            var renderers=parent.Cast<Transform>().Select(t=>t.GetComponent<MeshRenderer>()).Where(r=>r!=null).ToArray();
            foreach(var material in renderers.Select(r=>r.sharedMaterial).Distinct())
            {
                var parts=renderers.Where(r=>r.sharedMaterial==material).ToArray();
                var mesh=new Mesh(); mesh.CombineMeshes(parts.Select(r=>new CombineInstance { mesh=r.GetComponent<MeshFilter>().sharedMesh, transform=parent.worldToLocalMatrix*r.transform.localToWorldMatrix }).ToArray(),true,true);
                var baked=Group(parent,material.name,Vector3.zero);
                baked.gameObject.AddComponent<MeshFilter>().sharedMesh=SaveMesh(name+"_"+material.name,mesh,directory);
                baked.gameObject.AddComponent<MeshRenderer>().sharedMaterial=material;
            }
            foreach(var renderer in renderers) Object.DestroyImmediate(renderer.gameObject);
        }
        public static void RenderGallery()
        {
            bool asyncCompilation=ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation=false;
            string output=Path.GetFullPath("../verification/Army/Models"); Directory.CreateDirectory(output);
            var scene=EditorSceneManager.NewPreviewScene();
            var root=new GameObject("Army model preview"); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,scene);
            try
            {
                var camera=new GameObject("Preview camera").AddComponent<Camera>(); camera.transform.SetParent(root.transform); camera.scene=scene;
                camera.clearFlags=CameraClearFlags.SolidColor; camera.backgroundColor=new Color(.17f,.21f,.23f); camera.orthographic=true; camera.orthographicSize=2.25f;
                var light=new GameObject("Key light").AddComponent<Light>(); light.transform.SetParent(root.transform); light.type=LightType.Directional; light.intensity=2; light.transform.rotation=Quaternion.Euler(45,-35,0);
                foreach(string role in new[]{"Bunker","Artillery","FieldStation","SupplyDepot"}) for(int level=1;level<=2;level++)
                {
                    var model=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/Towers/"+role+"_L"+level+".prefab"),scene);
                    foreach(var bar in model.GetComponentsInChildren<GroundEnemyHealthBar>()) bar.gameObject.SetActive(false);
                    camera.transform.position=new Vector3(3.6f,3.1f,4.9f); camera.transform.LookAt(new Vector3(0,.90f,.25f));
                    var rt=new RenderTexture(900,900,24); camera.targetTexture=rt;
                    // Warm the pipeline once before capturing its material constant buffers.
                    camera.Render(); camera.Render();
                    var previous=RenderTexture.active; RenderTexture.active=rt;
                    var image=new Texture2D(900,900,TextureFormat.RGB24,false); image.ReadPixels(new Rect(0,0,900,900),0,0); image.Apply();
                    File.WriteAllBytes(output+"/"+role+"_L"+level+".png",image.EncodeToPNG());
                    RenderTexture.active=previous; camera.targetTexture=null; Object.DestroyImmediate(image); Object.DestroyImmediate(rt); Object.DestroyImmediate(model);
                }
            }
            finally { Object.DestroyImmediate(root); EditorSceneManager.ClosePreviewScene(scene); ShaderUtil.allowAsyncCompilation=asyncCompilation; }
        }
        public static void BuildReview()
        {
            RenderGallery();
            ArmyPolishAssets.BuildReviewPlayer();
        }
    }
}
