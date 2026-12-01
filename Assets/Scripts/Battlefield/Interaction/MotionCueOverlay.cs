using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TowerDefence.Battlefield
{
    // One small mesh, no textures, UI raycasts, colliders or per-frame allocations.
    // The shader uses eye-local clip coordinates so dots and fade match in both eyes.
    public sealed class MotionCueOverlay : MonoBehaviour
    {
        static readonly Vector2[] Positions={
            new Vector2(-.78f,-.56f),new Vector2(-.82f,-.18f),new Vector2(-.8f,.2f),new Vector2(-.76f,.56f),
            new Vector2(.78f,-.56f),new Vector2(.82f,-.18f),new Vector2(.8f,.2f),new Vector2(.76f,.56f),
            new Vector2(-.34f,-.81f),new Vector2(.34f,-.81f),new Vector2(-.34f,.81f),new Vector2(.34f,.81f)};
        static readonly float[] Radii={.009f,.015f,.011f,.014f,.014f,.01f,.015f,.009f,.012f,.016f,.016f,.012f};
        readonly List<Vector3> vertices=new List<Vector3>(700);
        readonly List<Color32> colors=new List<Color32>(700);
        readonly List<int> triangles=new List<int>(2100);
        Camera viewer;
        Mesh mesh;
        Material material;
        MeshRenderer output;
        Vector2 targetOffset,offset;
        float activity,targetActivity,scale=1,targetScale=1;
        float roll,targetRoll;
        bool show;
        bool hasGeometry;
        public float FadeAlpha {get;private set;}
        public bool CuesVisible=>show;
        public int DotCount=>Positions.Length;
        public Vector2 CueOffset=>offset;

        public void Initialize(Camera view,Shader shader)
        {
            viewer=view;
            material=new Material(shader){name="Comfort cues (runtime)"};
            mesh=new Mesh{name="Peripheral dots and blink fade"};mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            output=gameObject.AddComponent<MeshRenderer>();output.sharedMaterial=material;
            output.shadowCastingMode=ShadowCastingMode.Off;output.receiveShadows=false;
            output.lightProbeUsage=LightProbeUsage.Off;output.reflectionProbeUsage=ReflectionProbeUsage.Off;
            output.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
            output.allowOcclusionWhenDynamic=false;
            RenderPipelineManager.beginCameraRendering+=BeforeCamera;
        }
        void BeforeCamera(ScriptableRenderContext context,Camera camera)
        {if(output!=null)output.enabled=camera==viewer&&hasGeometry&&isActiveAndEnabled;}
        public void SetFade(float alpha){FadeAlpha=Mathf.Clamp01(alpha);}
        public void SetCues(bool visible,Vector2 target,float motion,float size,float tilt=0)
        {show=visible;targetOffset=Vector2.ClampMagnitude(target,.025f);targetActivity=Mathf.Clamp01(motion);targetScale=Mathf.Clamp(size,.9f,1.1f);targetRoll=Mathf.Clamp(tilt,-3,3);}
        void LateUpdate()
        {
            if(mesh==null||viewer==null)return;
            float blend=1-Mathf.Exp(-Time.unscaledDeltaTime*8);
            offset=Vector2.Lerp(offset,targetOffset,blend);
            activity=Mathf.Lerp(activity,targetActivity,blend);scale=Mathf.Lerp(scale,targetScale,blend);
            roll=Mathf.Lerp(roll,targetRoll,blend);
            vertices.Clear();colors.Clear();triangles.Clear();
            if(show)
            {
                var projection=viewer.stereoEnabled?viewer.GetStereoProjectionMatrix(Camera.StereoscopicEye.Left):viewer.projectionMatrix;
                float aspect=Mathf.Max(.5f,Mathf.Abs(projection.m11/projection.m00));
                float sine=Mathf.Sin(roll*Mathf.Deg2Rad),cosine=Mathf.Cos(roll*Mathf.Deg2Rad);
                for(int i=0;i<Positions.Length;i++)
                {
                    var p=new Vector2(Positions[i].x*aspect,Positions[i].y);
                    var rotated=new Vector2((p.x*cosine-p.y*sine)/aspect,p.x*sine+p.y*cosine);
                    Dot(rotated+offset,Radii[i]*scale,aspect);
                }
            }
            if(FadeAlpha>0)Quad(new Color(0,0,0,FadeAlpha));
            mesh.Clear();mesh.SetVertices(vertices);mesh.SetColors(colors);mesh.SetTriangles(triangles,0);
            // Vertices are clip coordinates; keep the camera-child renderer inside the CPU frustum.
            mesh.bounds=new Bounds(Vector3.zero,Vector3.one*1000);
            hasGeometry=vertices.Count>0;output.enabled=hasGeometry;
        }
        void Dot(Vector2 point,float radius,float aspect)
        {
            const int segments=20;
            int start=vertices.Count;
            Color blue=new Color(.48f,.8f,1,Mathf.Lerp(.3f,.6f,activity)*(1-FadeAlpha));
            Vertex(point,blue);
            for(int ring=0;ring<2;ring++)
                for(int i=0;i<segments;i++)
                {
                    float a=i*Mathf.PI*2/segments;
                    Vector2 p=point+new Vector2(Mathf.Cos(a)/aspect,Mathf.Sin(a))*radius*(ring==0?.8f:1);
                    Vertex(p,new Color(blue.r,blue.g,blue.b,ring==0?blue.a:0));
                }
            for(int i=0;i<segments;i++)
            {
                int a=start+1+i,b=start+1+(i+1)%segments;
                triangles.Add(start);triangles.Add(a);triangles.Add(b);
                triangles.Add(a);triangles.Add(a+segments);triangles.Add(b+segments);
                triangles.Add(a);triangles.Add(b+segments);triangles.Add(b);
            }
        }
        void Vertex(Vector2 p,Color c){vertices.Add(new Vector3(p.x,p.y,0));colors.Add(c);}
        void Quad(Color color)
        {
            int start=vertices.Count;
            Vertex(new Vector2(-1.1f,-1.1f),color);Vertex(new Vector2(-1.1f,1.1f),color);
            Vertex(new Vector2(1.1f,1.1f),color);Vertex(new Vector2(1.1f,-1.1f),color);
            triangles.Add(start);triangles.Add(start+1);triangles.Add(start+2);
            triangles.Add(start);triangles.Add(start+2);triangles.Add(start+3);
        }
        void OnDestroy()
        {
            RenderPipelineManager.beginCameraRendering-=BeforeCamera;
            if(mesh!=null)Destroy(mesh);if(material!=null)Destroy(material);
        }
    }
}
