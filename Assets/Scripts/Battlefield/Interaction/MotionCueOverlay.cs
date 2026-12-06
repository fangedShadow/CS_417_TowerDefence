using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TowerDefence.Battlefield
{
    // Dots are fixed in tracking space; physical head motion changes their view.
    // Only the blink fade uses clip coordinates. Neither draws in the minimap.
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
        readonly List<Vector2> coordinates=new List<Vector2>(700);
        readonly Vector3[] anchors=new Vector3[Positions.Length];
        readonly float[] sizes=new float[Positions.Length];
        Camera viewer;
        Mesh mesh;
        Material material;
        MeshRenderer output;
        bool anchored;
        bool show;
        bool hasGeometry;
        public float FadeAlpha {get;private set;}
        public bool CuesVisible=>show;
        public int DotCount=>Positions.Length;
        public Vector3 AnchorInTrackingSpace(int index)=>anchors[index];

        public void Initialize(Camera view,Shader shader)
        {
            viewer=view;
            // XRI's camera parent is the tracking/floor-offset frame. Rig travel
            // moves this frame with the virtual player; tracked head poses do not.
            transform.SetParent(view.transform.parent,false);
            transform.localPosition=Vector3.zero;transform.localRotation=Quaternion.identity;transform.localScale=Vector3.one;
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
        public void SetCues(bool visible)
        {
            show=visible;
            if(visible&&!anchored&&viewer!=null)
            {
                // Capture the first tracked view once, never on subsequent head
                // turns, stick travel, blink steps, or off/on toggles.
                var projection=viewer.stereoEnabled?viewer.GetStereoProjectionMatrix(Camera.StereoscopicEye.Left):viewer.projectionMatrix;
                const float distance=3;
                for(int i=0;i<anchors.Length;i++)
                {
                    var point=new Vector3(Positions[i].x*distance/projection.m00,Positions[i].y*distance/projection.m11,distance);
                    anchors[i]=transform.InverseTransformPoint(viewer.transform.TransformPoint(point));
                    sizes[i]=Radii[i]*distance/Mathf.Abs(projection.m11);
                }
                anchored=true;
            }
        }
        void LateUpdate()
        {
            if(mesh==null||viewer==null)return;
            vertices.Clear();colors.Clear();triangles.Clear();coordinates.Clear();
            if(show)
            {
                Vector3 right=transform.InverseTransformDirection(viewer.transform.right),up=transform.InverseTransformDirection(viewer.transform.up);
                for(int i=0;i<Positions.Length;i++)
                {
                    Dot(anchors[i],sizes[i],right,up);
                }
            }
            if(FadeAlpha>0)Quad(new Color(0,0,0,FadeAlpha));
            mesh.Clear();mesh.SetVertices(vertices);mesh.SetColors(colors);mesh.SetUVs(0,coordinates);mesh.SetTriangles(triangles,0);
            // The clip-space fade must also render when all world dots leave view.
            mesh.bounds=new Bounds(Vector3.zero,Vector3.one*1000);
            hasGeometry=vertices.Count>0;output.enabled=hasGeometry;
        }
        void Dot(Vector3 point,float radius,Vector3 right,Vector3 up)
        {
            const int segments=20;
            int start=vertices.Count;
            Color blue=new Color(.48f,.8f,1,.45f*(1-FadeAlpha));
            Vertex(point,blue);
            for(int ring=0;ring<2;ring++)
                for(int i=0;i<segments;i++)
                {
                    float a=i*Mathf.PI*2/segments;
                    Vector3 p=point+(right*Mathf.Cos(a)+up*Mathf.Sin(a))*radius*(ring==0?.8f:1);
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
        void Vertex(Vector3 p,Color c,bool clip=false){vertices.Add(p);colors.Add(c);coordinates.Add(clip?Vector2.right:Vector2.zero);}
        void Quad(Color color)
        {
            int start=vertices.Count;
            Vertex(new Vector3(-1.1f,-1.1f,0),color,true);Vertex(new Vector3(-1.1f,1.1f,0),color,true);
            Vertex(new Vector3(1.1f,1.1f,0),color,true);Vertex(new Vector3(1.1f,-1.1f,0),color,true);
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
