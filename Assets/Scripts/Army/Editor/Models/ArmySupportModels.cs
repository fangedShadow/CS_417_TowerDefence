using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static TowerDefence.Army.Editor.ArmyTurretModels;
using Object = UnityEngine.Object;

namespace TowerDefence.Army.Editor
{
    // Editable, metre-scale geometric source for the two Army support buildings.
    public static class ArmySupportModels
    {
        const string Root = "Assets/Prefabs/Army";
        const string MeshRoot = Root + "/Models/Support";
        static Material olive, sand, metal, concrete, optic, white, medical, dark;

        [MenuItem("Tower Defence/Army/Install Low Poly Support Models")]
        public static void Install()
        {
            Directory.CreateDirectory(MeshRoot);
            PrepareGeometry();
            Material Existing(string name) => AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/" + name + ".mat");
            olive=Existing("TurretOlive"); sand=Existing("TurretSand"); metal=Existing("TurretGunmetal");
            concrete=Existing("TurretConcrete"); optic=Existing("TurretOptic"); dark=Existing("TurretRecess");
            white=Mat("SupportIvory",new Color(.77f,.80f,.69f));
            medical=Mat("SupportMedical",new Color(.14f,.43f,.34f));
            foreach(string role in new[]{"FieldStation","SupplyDepot"})
                for(int level=1;level<=2;level++) UpdatePrefab(role,level);
            AssetDatabase.SaveAssets();
            RenderGallery();
            Debug.Log("Army support models installed: Field Station and Supply Depot, L1/L2. Health bars and support behavior preserved.");
        }

        static void UpdatePrefab(string role,int level)
        {
            string path=$"{Root}/Towers/{role}_L{level}.prefab";
            var go=PrefabUtility.LoadPrefabContents(path);
            try
            {
                foreach(Transform child in go.transform.Cast<Transform>().ToArray())
                    if(new[]{"Footing","Clinic","CrossVertical","CrossHorizontal","Storage","Roof","LowPolyModel"}.Contains(child.name))
                        Object.DestroyImmediate(child.gameObject);
                var model=Group(go.transform,"LowPolyModel",Vector3.zero);
                Part(model,"Concrete pad",new Vector3(0,.12f,0),new Vector3(2.12f,.24f,2.05f),concrete);
                Part(model,"Raised floor",new Vector3(0,.29f,0),new Vector3(1.92f,.14f,1.84f),metal);
                if(role=="FieldStation") Clinic(model,level==2); else Depot(model,level==2);
                Bake(model,role+"_L"+level,MeshRoot);
                PrefabUtility.SaveAsPrefabAsset(go,path);
            }
            finally {PrefabUtility.UnloadPrefabContents(go);}
        }
        static void Cross(Transform p,Vector3 at,float size,bool roof=false)
        {
            if(roof)
            {
                Part(p,"Roof medical mark",at,new Vector3(size,.025f,size*.28f),medical);
                Part(p,"Roof medical mark",at+Vector3.up*.003f,new Vector3(size*.28f,.025f,size),medical);
            }
            else
            {
                Part(p,"Medical mark",at,new Vector3(size,.025f+size*.23f,.025f),medical);
                Part(p,"Medical mark",at+Vector3.forward*.003f,new Vector3(size*.23f,size,.025f),medical);
            }
        }
        static void Clinic(Transform p,bool upgraded)
        {
            Part(p,"Insulated clinic module",new Vector3(0,.95f,-.10f),new Vector3(1.55f,1.20f,1.35f),white);
            Part(p,"Lower olive skirt",new Vector3(0,.45f,-.10f),new Vector3(1.62f,.24f,1.42f),olive);
            Part(p,"Overhanging roof",new Vector3(0,1.60f,-.10f),new Vector3(1.80f,.16f,1.60f),olive);
            Part(p,"Roof cap",new Vector3(0,1.71f,-.10f),new Vector3(1.48f,.10f,1.30f),white);
            Cross(p,new Vector3(-.13f,1.77f,-.18f),.66f,true);
            Part(p,"Door frame",new Vector3(0,.92f,.59f),new Vector3(.78f,1.02f,.08f),metal);
            for(int side=-1;side<=1;side+=2)
            {
                Part(p,"Sliding door",new Vector3(side*.18f,.91f,.642f),new Vector3(.33f,.92f,.045f),white);
                Part(p,"Door window",new Vector3(side*.18f,1.14f,.671f),new Vector3(.22f,.22f,.018f),optic);
                Part(p,"Door handle",new Vector3(side*.07f,.83f,.681f),new Vector3(.035f,.17f,.025f),metal);
                Part(p,"Front roof support",new Vector3(side*.78f,.96f,.81f),new Vector3(.055f,1.22f,.055f),metal);
            }
            Part(p,"Entrance canopy",new Vector3(0,1.55f,.75f),new Vector3(1.74f,.10f,.48f),medical);
            Part(p,"Entry step",new Vector3(0,.28f,.90f),new Vector3(.94f,.16f,.32f),concrete);
            Part(p,"Front medical sign",new Vector3(.57f,1.18f,.604f),new Vector3(.31f,.39f,.04f),white);
            Cross(p,new Vector3(.57f,1.18f,.633f),.25f);
            for(int i=0;i<3;i++)
            {
                Part(p,"Side ventilation slot",new Vector3(.786f,.76f,-.30f+i*.16f),new Vector3(.025f,.12f,.075f),metal);
                Part(p,"Rear ventilation slot",new Vector3(-.25f+i*.19f,1.10f,-.787f),new Vector3(.09f,.26f,.025f),metal);
            }
            Part(p,"Medical locker",new Vector3(-.89f,.73f,-.20f),new Vector3(.28f,.75f,.67f),medical);
            Part(p,"Locker latch",new Vector3(-.89f,.76f,.144f),new Vector3(.11f,.04f,.025f),sand);
            Part(p,"Cylinder foot",new Vector3(.88f,.44f,-.45f),new Vector3(.30f,.15f,.53f),metal);
            for(int i=0;i<(upgraded?2:1);i++)
            {
                Part(p,"Medical cylinder",new Vector3(.88f,.78f,-.55f+i*.25f),new Vector3(.19f,.65f,.19f),white,true);
                Part(p,"Cylinder neck",new Vector3(.88f,1.14f,-.55f+i*.25f),new Vector3(.09f,.11f,.09f),metal,true);
                Part(p,"Cylinder color band",new Vector3(.88f,.91f,-.55f+i*.25f),new Vector3(.20f,.12f,.20f),medical,true);
            }
            if(upgraded)
            {
                Part(p,"L2 air filtration module",new Vector3(.45f,1.94f,-.43f),new Vector3(.55f,.36f,.62f),white);
                for(int i=0;i<4;i++) Part(p,"Filter grille",new Vector3(.30f+i*.10f,1.95f,-.106f),new Vector3(.045f,.21f,.022f),metal);
                Part(p,"L2 radio mast",new Vector3(-.65f,1.93f,-.61f),new Vector3(.035f,.62f,.035f),metal);
                Part(p,"L2 side equipment case",new Vector3(.88f,.68f,.20f),new Vector3(.26f,.50f,.55f),medical);
            }
        }
        static void Crate(Transform p,Vector3 at,Vector3 size,Material material)
        {
            Part(p,"Supply crate",at,size,material);
            Part(p,"Crate lid",at+Vector3.up*(size.y*.48f),new Vector3(size.x*1.03f,.055f,size.z*1.03f),sand);
            foreach(float side in new[]{-.28f,.28f})
            {
                Part(p,"Crate band",at+new Vector3(size.x*side,0,size.z*.5f+.006f),new Vector3(.055f,size.y,.025f),metal);
                Part(p,"Crate band",at+new Vector3(size.x*side,size.y*.5f+.015f,0),new Vector3(.055f,.025f,size.z),metal);
            }
            Part(p,"Crate latch",at+new Vector3(0,.025f,size.z*.5f+.025f),new Vector3(.10f,.10f,.035f),metal);
        }
        static void Depot(Transform p,bool upgraded)
        {
            Part(p,"Armored storage module",new Vector3(-.10f,.91f,-.19f),new Vector3(1.53f,1.08f,1.36f),olive);
            Part(p,"Warehouse roof",new Vector3(-.10f,1.50f,-.19f),new Vector3(1.70f,.14f,1.52f),sand);
            Part(p,"Shutter recess",new Vector3(-.13f,.91f,.505f),new Vector3(1.02f,.89f,.035f),dark);
            for(int i=0;i<7;i++) Part(p,"Roller shutter slat",new Vector3(-.13f,.57f+i*.106f,.535f),new Vector3(.94f,.08f,.035f),metal);
            Part(p,"Shutter lock",new Vector3(-.13f,.63f,.57f),new Vector3(.16f,.075f,.035f),sand);
            for(int side=-1;side<=1;side+=2)
                Part(p,"Shutter guard rail",new Vector3(-.13f+side*.54f,.91f,.55f),new Vector3(.075f,.94f,.09f),sand);
            Part(p,"Loading dock",new Vector3(-.12f,.36f,.79f),new Vector3(1.18f,.12f,.55f),metal);
            for(int i=0;i<5;i++)
            {
                var stripe=Part(p,"Dock edge marker",new Vector3(-.58f+i*.23f,.36f,1.067f),new Vector3(.10f,.10f,.018f),sand);
                stripe.localRotation=Quaternion.Euler(0,0,-25);
            }
            Part(p,"Generator housing",new Vector3(.85f,.70f,-.40f),new Vector3(.33f,.64f,.83f),metal);
            for(int i=0;i<4;i++) Part(p,"Generator grille",new Vector3(1.024f,.56f+i*.095f,-.40f),new Vector3(.018f,.045f,.55f),sand);
            Part(p,"Exhaust stack",new Vector3(.89f,1.20f,-.67f),new Vector3(.10f,.58f,.10f),metal,true);
            Part(p,"Exhaust cap",new Vector3(.89f,1.51f,-.67f),new Vector3(.18f,.055f,.18f),metal);
            Part(p,"Power indicator",new Vector3(.84f,.79f,.03f),new Vector3(.10f,.10f,.025f),optic);
            Crate(p,new Vector3(-.90f,.59f,.25f),new Vector3(.28f,.44f,.65f),sand);
            Crate(p,new Vector3(-.36f,1.79f,-.36f),new Vector3(.73f,.43f,.77f),olive);
            if(upgraded)
            {
                Crate(p,new Vector3(.31f,1.80f,-.32f),new Vector3(.50f,.44f,.65f),sand);
                // The L2 gantry changes the silhouette without moving the health bar.
                for(int side=-1;side<=1;side+=2)
                    Part(p,"L2 gantry upright",new Vector3(-.1f+side*.73f,1.32f,.25f),new Vector3(.10f,1.90f,.12f),metal);
                Part(p,"L2 lifting beam",new Vector3(-.10f,2.24f,.25f),new Vector3(1.67f,.16f,.20f),sand);
                Part(p,"L2 hoist trolley",new Vector3(.13f,2.14f,.25f),new Vector3(.30f,.14f,.28f),metal);
                Part(p,"L2 hoist cable",new Vector3(.13f,1.91f,.25f),new Vector3(.025f,.38f,.025f),metal);
                Part(p,"L2 lifting hook",new Vector3(.18f,1.71f,.25f),new Vector3(.13f,.09f,.055f),metal);
            }
            else
                Part(p,"Roof tie rail",new Vector3(.55f,1.66f,-.33f),new Vector3(.045f,.18f,.84f),metal);
        }
    }
}
