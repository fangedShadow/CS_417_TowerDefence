using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TowerDefence.Navy;
using TowerDefence.Shared;
using UnityEngine;

namespace TowerDefence.Battlefield
{
    [Serializable] public sealed class NavalWaterRoute
    {
        public string Id="Main ocean approach";
        public Transform[] Waypoints=Array.Empty<Transform>();
    }
    public sealed class NavyWaveManager : MonoBehaviour
    {
        public NavyGameSettings Settings;
        public PlayableNavyGame Game;
        public BaseIntegration Base;
        public BattlefieldRegions Regions;
        public NavalWaterRoute[] Routes=Array.Empty<NavalWaterRoute>();
        public Transform EnemyRoot;
        readonly HashSet<NavalEnemy> active=new HashSet<NavalEnemy>();
        readonly HashSet<int> completed=new HashSet<int>();
        Coroutine spawning;
        bool allSpawned;
        int lastActiveCount;
        int laneSignature;
        readonly List<Vector3[]> shippingPaths=new List<Vector3[]>();
        public bool Running {get;private set;}
        public int CurrentWave {get;private set;}
        public int ScheduledCount {get;private set;}
        public int SpawnedCount {get;private set;}
        public int ActiveCount=>active.Count+(Game.Session.Combat?.ActiveCount??0);
        public IEnumerable<EnemyRuntime> AllEnemies=>active.Where(e=>e!=null).Select(e=>e.Runtime).Concat(Game.Session.Combat?.ActiveEnemies??Enumerable.Empty<EnemyRuntime>());
        public string PreviewWave(int number)
        {
            var parts=new List<string>();
            if(Game.Session.FactionActive(Faction.Navy))
            {
                var wave=Settings.Wave(number);int cycle=(number-1)/Settings.Waves.Length,remaining=Settings.MaximumEnemiesPerWave;
                var counts=new Dictionary<string,int>();
                if(wave!=null)foreach(var group in wave.Groups){int n=Mathf.Min(remaining,group.Count+cycle*Settings.ExtraEnemiesPerCycle);remaining-=n;if(n<=0||group.Archetype<0||group.Archetype>=Settings.Enemies.Length)continue;string name=System.Text.RegularExpressions.Regex.Replace(Settings.Enemies[group.Archetype].Id,"([a-z])([A-Z])","$1 $2");counts[name]=(counts.TryGetValue(name,out int count)?count:0)+n;}
                foreach(var pair in counts)parts.Add(pair.Key+" ×"+pair.Value);
            }
            var other=Game.Session.Combat?.PreviewWave(number);if(!string.IsNullOrEmpty(other))parts.Add(other);return string.Join("; ",parts);
        }
        public void ReportEnemyDefeated(Faction faction=Faction.Navy){EnemyDefeated?.Invoke();EnemyFactionDefeated?.Invoke(faction);}
        public IEnumerable<NavalEnemy> ActiveEnemies=>active;
        public event Action<int> WaveCompleted;
        public event Action EnemyDefeated;
        public event Action<Faction> EnemyFactionDefeated;
        public event Action Changed;
        public bool TryStart()
        {
            if(Running||Game==null||Game.State!=NavyGameState.Preparation||Base.SharedBase==null||!Base.SharedBase.Health.IsAlive)return false;
            if(Game.Session.Combat!=null&&!Game.Session.Combat.CanStartWave(out var reason)){Game.Panel.ShowError(reason);return false;}
            bool naval=Game.Session.FactionActive(Faction.Navy);
            var wave=Settings.Wave(CurrentWave+1);if(wave==null||wave.Groups==null||wave.Groups.Length==0)return false;
            if(naval)foreach(var group in wave.Groups)
            {
                if(group.Count<1||group.Archetype<0||group.Archetype>=Settings.Enemies.Length)return false;
                var enemy=Settings.Enemies[group.Archetype];
                // Reject broken configurable routes before changing state or starting a coroutine.
                if(enemy.Prefab==null||enemy.AttackProjectile==null||SafeRoute(group.Route,enemy.Prefab)==null)return false;
                if(Settings.RandomizeWaterRoutes)for(int r=0;r<Routes.Length;r++)if(SafeRoute(r,enemy.Prefab)==null)return false;
            }
            CurrentWave++;Running=true;allSpawned=false;SpawnedCount=0;ScheduledCount=0;
            int cycle=(CurrentWave-1)/Settings.Waves.Length,remaining=Settings.MaximumEnemiesPerWave;
            if(naval)foreach(var group in wave.Groups){int n=Mathf.Min(remaining,group.Count+cycle*Settings.ExtraEnemiesPerCycle);ScheduledCount+=n;remaining-=n;}
            Game.EnterWave();
            Game.Session.Combat?.BeginWave(CurrentWave);
            if(naval)spawning=StartCoroutine(Spawn(wave,cycle));else allSpawned=true;
            Changed?.Invoke();return true;
        }
        IEnumerator Spawn(NavalWaveDefinition wave,int cycle)
        {
            int remaining=Settings.MaximumEnemiesPerWave;
            foreach(var group in wave.Groups)
            {
                int count=Mathf.Min(remaining,group.Count+cycle*Settings.ExtraEnemiesPerCycle);remaining-=count;
                var archetype=Settings.Enemies[group.Archetype];
                for(int i=0;i<count&&Running;i++)
                {
                    int routeIndex=Settings.RandomizeWaterRoutes?UnityEngine.Random.Range(0,Routes.Length):group.Route;
                    var route=SafeRoute(routeIndex,archetype.Prefab);if(route!=null&&Settings.RandomizeWaterRoutes)route=VaryRoute(route,archetype.Prefab);if(route==null){Debug.LogError("Invalid naval route configuration");StopWave();yield break;}
                    while(Running&&!SpawnClear(route[0],archetype.Prefab))yield return null;
                    if(!Running)yield break;
                    var enemy=Instantiate(archetype.Prefab,route[0],Quaternion.identity,EnemyRoot);
                    Settings.ScaleSpawn(enemy.Runtime,CurrentWave);
                    var bar=Instantiate(Game.Construction.TowerHealthPrefab,enemy.transform,false);
                    float top=enemy.transform.position.y+1.5f;foreach(var renderer in enemy.GetComponentsInChildren<MeshRenderer>())if(renderer.gameObject.layer!=2)top=Mathf.Max(top,renderer.bounds.max.y);
                    bar.transform.position=new Vector3(enemy.transform.position.x,top+.4f,enemy.transform.position.z);
                    bar.Label=System.Text.RegularExpressions.Regex.Replace(archetype.Id,"([a-z])([A-Z])","$1 $2");bar.Bind(enemy.Runtime.Health,Game.Panel.Interaction.PhysicalCamera,Game.Panel);
                    active.Add(enemy);enemy.Defeated+=Defeated;enemy.Removed+=Removed;
                    enemy.BindAssault(SmoothRoute(route,archetype.Prefab),Base.SharedBase,Base.NavalEntry.position+Vector3.up*.9f,archetype.AttackProjectile,archetype.MuzzleLocal);
                    SpawnedCount++;Changed?.Invoke();
                    yield return new WaitForSeconds(Mathf.Max(.1f,group.SpawnInterval));
                }
            }
            spawning=null;allSpawned=true;TryComplete();
        }
        public Vector3[] SafeRoute(int index,NavalEnemy prefab)
        {
            if(index<0||index>=Routes.Length||Regions.WaterBounds==null||Base.NavalEntry==null)return null;
            var route=Routes[index].Waypoints;if(route==null||route.Length<2||route.Any(t=>t==null))return null;
            var result=route.Where(t=>t!=null).Select(t=>t.position).ToList();if(result.Count<2)return null;
            var bounds=Regions.WaterBounds.bounds;var box=prefab.GetComponent<BoxCollider>();
            float halfZ=box!=null?box.size.z*.5f:1.5f,halfX=box!=null?box.size.x*.5f:.8f;
            Vector3 spawn=result[0];spawn.y=0;spawn.z=Mathf.Clamp(spawn.z,bounds.min.z+halfZ+.5f,bounds.max.z-halfZ-.5f);spawn.x=Mathf.Clamp(spawn.x,bounds.min.x+halfX+.5f,bounds.max.x-halfX-.5f);result[0]=spawn;
            for(int i=0;i<result.Count;i++)
            {
                var point=result[i];point.y=0;result[i]=point;
                if(Regions.At(point)!=BattlefieldRegion.Ocean)return null;
                if(i==0)continue;
                int samples=Mathf.Max(1,Mathf.CeilToInt(Vector3.Distance(result[i-1],point)/2));
                for(int s=1;s<samples;s++)if(Regions.At(Vector3.Lerp(result[i-1],point,(float)s/samples))!=BattlefieldRegion.Ocean)return null;
            }
            // The final aim point belongs to the base perimeter. Ships stop at their configured attack range.
            result.Add(Base.NavalEntry.position);return result.ToArray();
        }
        public Vector3[] VaryRoute(Vector3[] source,NavalEnemy prefab)
        {
            var varied=(Vector3[])source.Clone();
            float variation=Mathf.Clamp(Settings.WaypointVariation,0,.5f);
            // Only the offshore points vary. The final approach and base aim stay exact.
            for(int i=0;i<varied.Length-2;i++)
                if(varied[i].z<=-40)varied[i]+=new Vector3(UnityEngine.Random.Range(-variation,variation),0,UnityEngine.Random.Range(-variation,variation));
            var hull=prefab.GetComponent<BoxCollider>();float radius=hull!=null?Mathf.Max(hull.size.x,hull.size.z)*.5f:2;
            for(int i=0;i<varied.Length-2;i++)
            {
                Vector3 from=varied[i],to=varied[i+1];
                for(int j=0;j<=20;j++)
                {
                    var p=Vector3.Lerp(from,to,j/20f);
                    foreach(var offset in new[]{Vector3.left,Vector3.right,Vector3.forward,Vector3.back})
                        if(Regions.At(p+offset*radius)!=BattlefieldRegion.Ocean)return source;
                }
            }
            return varied;
        }
        // Catmull–Rom follows the same kind of continuous curves as the air routes.
        // Fall back per segment where a curve would take the hull onto shore.
        public Vector3[] SmoothRoute(Vector3[] source,NavalEnemy prefab)
        {
            if(source==null||source.Length<3)return source;
            var result=new List<Vector3>{source[0]};
            var hull=prefab.GetComponent<BoxCollider>();float radius=hull!=null?Mathf.Max(hull.size.x,hull.size.z)*.5f:2;
            for(int i=0;i<source.Length-1;i++)
            {
                Vector3 a=source[Mathf.Max(0,i-1)],b=source[i],c=source[i+1],d=source[Mathf.Min(source.Length-1,i+2)];
                int samples=Mathf.Max(4,Mathf.CeilToInt(Vector3.Distance(b,c)/1.5f));
                var segment=new Vector3[samples];bool safe=i<source.Length-2;
                for(int j=1;j<=samples;j++)
                {
                    float t=(float)j/samples,t2=t*t,t3=t2*t;
                    var point=.5f*((2*b)+(-a+c)*t+(2*a-5*b+4*c-d)*t2+(-a+3*b-3*c+d)*t3);point.y=b.y;
                    segment[j-1]=point;
                    if(Regions.At(point)!=BattlefieldRegion.Ocean)safe=false;
                    foreach(var offset in new[]{Vector3.left,Vector3.right,Vector3.forward,Vector3.back})
                        if(Regions.At(point+offset*radius)!=BattlefieldRegion.Ocean)safe=false;
                }
                for(int j=1;j<=samples;j++)result.Add(safe?segment[j-1]:Vector3.Lerp(b,c,(float)j/samples));
            }
            return result.ToArray();
        }
        bool SpawnClear(Vector3 point,NavalEnemy prefab)
        {
            var box=prefab.GetComponent<BoxCollider>();float radius=box!=null?box.size.z*.5f:1.5f;
            foreach(var enemy in active)
            {
                if(enemy==null)continue;var other=enemy.GetComponent<BoxCollider>();float spacing=radius+(other!=null?other.size.z*.5f:1.5f)+.6f;
                if((enemy.transform.position-point).sqrMagnitude<spacing*spacing)return false;
            }
            // Placement reserves the route; also reject any manually placed structure at the spawn point.
            foreach(var hit in Physics.OverlapBox(point+Vector3.up*.4f,new Vector3(box!=null?box.size.x*.5f:.8f,.4f,radius),Quaternion.identity,~0,QueryTriggerInteraction.Ignore))
                if(hit.GetComponentInParent<PlacedStructure>()!=null)return false;
            return true;
        }
        public bool IsShippingLane(Vector3 point,float foundationHalfWidth=1.7f)
        {
            float hullHalfWidth=1;NavalEnemy widest=null;float largestHull=0;
            foreach(var enemy in Settings.Enemies)
                if(enemy.Prefab!=null&&enemy.Prefab.TryGetComponent<BoxCollider>(out var box))
                {hullHalfWidth=Mathf.Max(hullHalfWidth,box.size.x*.5f);float size=Mathf.Max(box.size.x,box.size.z);if(size>largestHull){largestHull=size;widest=enemy.Prefab;}}
            if(widest==null)return false;
            int signature=widest.GetHashCode()^largestHull.GetHashCode();
            unchecked{foreach(var archetype in Settings.Enemies)if(archetype.Prefab!=null&&archetype.Prefab.TryGetComponent<BoxCollider>(out var box))signature=signature*31+box.size.GetHashCode();}
            unchecked{foreach(var route in Routes)foreach(var pointOnRoute in route.Waypoints)signature=signature*31+(pointOnRoute!=null?pointOnRoute.position.GetHashCode():0);}
            if(shippingPaths.Count==0||signature!=laneSignature)
            {
                shippingPaths.Clear();laneSignature=signature;
                for(int routeIndex=0;routeIndex<Routes.Length;routeIndex++)
                {
                    foreach(var archetype in Settings.Enemies)
                    {
                        if(archetype.Prefab==null)continue;
                        var raw=SafeRoute(routeIndex,archetype.Prefab);if(raw==null)continue;
                        shippingPaths.Add(raw);shippingPaths.Add(SmoothRoute(raw,archetype.Prefab));
                    }
                }
            }
            // Reserve both the straight fallback and the actual curve. Offshore jitter is included in width.
            foreach(var route in shippingPaths)for(int i=1;i<route.Length-1;i++)
            {
                    Vector2 a=new Vector2(route[i-1].x,route[i-1].z),b=new Vector2(route[i].x,route[i].z);
                    Vector2 line=b-a,p=new Vector2(point.x,point.z);
                    if(line.sqrMagnitude<.001f)continue;
                    Vector2 normal=new Vector2(-line.y,line.x).normalized;
                    float width=hullHalfWidth+Mathf.Clamp(Settings.WaypointVariation,0,.5f)+foundationHalfWidth*(Mathf.Abs(normal.x)+Mathf.Abs(normal.y));
                    var closest=a+line*Mathf.Clamp01(Vector2.Dot(p-a,line)/line.sqrMagnitude);
                    if(Vector2.Distance(p,closest)<width)return true;
            }
            return false;
        }
        void Defeated(NavalEnemy enemy,bool byPlayer)
        {
            if(!active.Remove(enemy))return;
            enemy.Defeated-=Defeated;enemy.Removed-=Removed;
            if(Running&&Game.State==NavyGameState.WaveActive&&byPlayer&&Base.SharedBase!=null&&Base.SharedBase.Health.IsAlive)
            {
                Game.Session.Resources.AddMoney(enemy.Runtime.MoneyReward);Game.Session.Resources.AddExp(enemy.Runtime.ExpReward);
                NavyEffectPool.Instance?.Play(NavyEffectId.Income,enemy.transform.position+Vector3.up*.5f);
                ReportEnemyDefeated(Faction.Navy);
            }
            Changed?.Invoke();TryComplete();
        }
        void Removed(NavalEnemy enemy)
        {
            if(!active.Remove(enemy))return;enemy.Defeated-=Defeated;enemy.Removed-=Removed;Changed?.Invoke();TryComplete();
        }
        void Update()
        {
            if(!Running)return;
            int count=ActiveCount;if(count!=lastActiveCount){lastActiveCount=count;Changed?.Invoke();}
            TryComplete();
        }
        void TryComplete()
        {
            if(!Running||!allSpawned||active.Count!=0||(Game.Session.Combat?.Running??false)||Game.State!=NavyGameState.WaveActive||Base.SharedBase==null||!Base.SharedBase.Health.IsAlive||!completed.Add(CurrentWave))return;
            Running=false;WaveCompleted?.Invoke(CurrentWave);Changed?.Invoke();
        }
        public void StopWave()
        {
            Game?.Session?.Combat?.StopWave();
            Running=false;if(spawning!=null){StopCoroutine(spawning);spawning=null;}
            foreach(var enemy in active.ToArray())if(enemy!=null){enemy.Defeated-=Defeated;enemy.Removed-=Removed;enemy.StopAssault();Destroy(enemy.gameObject);}
            active.Clear();Changed?.Invoke();
        }
        void OnDisable()=>StopWave();
    }
}
