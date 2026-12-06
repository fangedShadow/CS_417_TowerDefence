using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR;
using UnityEngine.Rendering;

namespace TowerDefence.Battlefield
{
    // Physical-space anchors stay independent of artificial locomotion. Only their
    // visibility changes with the movement introduced by the tracking frame.
    [DefaultExecutionOrder(200)]
    public sealed class MotionCueOverlay : MonoBehaviour
    {
        static readonly Vector2[] Positions={
            new Vector2(-.78f,-.56f),new Vector2(-.82f,-.18f),new Vector2(-.8f,.2f),new Vector2(-.76f,.56f),
            new Vector2(.78f,-.56f),new Vector2(.82f,-.18f),new Vector2(.8f,.2f),new Vector2(.76f,.56f),
            new Vector2(-.34f,-.81f),new Vector2(.34f,-.81f),new Vector2(-.34f,.81f),new Vector2(.34f,.81f)};
        static readonly float[] Radii={.009f,.015f,.011f,.014f,.014f,.01f,.015f,.009f,.012f,.016f,.016f,.012f};
        readonly List<Vector3> vertices=new List<Vector3>(800);
        readonly List<Color32> colors=new List<Color32>(800);
        readonly List<int> triangles=new List<int>(4000);
        readonly List<Vector2> coordinates=new List<Vector2>(800);
        readonly Vector3[] anchors=new Vector3[Positions.Length];
        readonly float[] sizes=new float[Positions.Length];
        Camera viewer;
        Mesh mesh;
        Material material;
        MeshRenderer output;
        [Range(.1f,1)] public float MaximumOpacity=.9f;
        [Min(.1f)] public float WalkingSpeed=4,VerticalSpeed=3,TurningSpeed=90;
        [Min(.01f)] public float FadeInSeconds=.12f,FadeOutSeconds=.45f;
        Transform trackingSpace;
        Matrix4x4 previousFrame;
        Quaternion previousFrameRotation;
        Vector3 previousHeadPosition;
        bool sampled,requiresTracking;
        bool anchored;
        bool show;
        bool hasGeometry;
        public float FadeAlpha {get;private set;}
        public bool CuesVisible=>show&&anchored&&Visibility>.005f;
        public float Visibility {get;private set;}
        public float TargetVisibility {get;private set;}
        public int DotCount=>Positions.Length;
        public Vector3 AnchorInTrackingSpace(int index)=>anchors[index];

        public void Initialize(Camera view,Shader shader)
        {
            viewer=view;trackingSpace=view.transform.parent;
            requiresTracking=Application.platform==RuntimePlatform.Android||XRSettings.isDeviceActive;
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
            if(show!=visible){show=visible;sampled=false;Visibility=TargetVisibility=0;}
            if(visible&&!anchored&&viewer!=null)TryAnchor();
        }
        void TryAnchor()
        {
            // Do not capture the pre-tracking camera pose when a Quest session starts.
            if(requiresTracking)
            {
                bool ready=false;
                foreach(var device in InputSystem.devices)
                    if(device is XRHMD head&&head.isTracked.isPressed&&(head.trackingState.ReadValue()&(int)InputTrackingState.Rotation)!=0){ready=true;break;}
                if(!ready)return;
            }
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
        public void AdvanceMotion(float deltaTime)
        {
            if(viewer==null||trackingSpace==null||deltaTime<=0)return;
            var frame=trackingSpace.localToWorldMatrix;var rotation=trackingSpace.rotation;
            var head=trackingSpace.InverseTransformPoint(viewer.transform.position);
            if(show&&!anchored)TryAnchor();
            float target=0;
            if(show&&anchored&&sampled&&deltaTime<=.25f&&FadeAlpha<.95f)
            {
                // Both displacements are expressed in world space. Subtract real head
                // travel from the visual travel: only motion introduced by the XR Origin
                // (including gravity, jumps and turning) changes visibility.
                var visual=viewer.transform.position-previousFrame.MultiplyPoint3x4(previousHeadPosition);
                var physical=frame.MultiplyPoint3x4(head)-frame.MultiplyPoint3x4(previousHeadPosition);
                var artificial=visual-physical;
                // A teleport/recenter must not create a large artificial velocity pulse.
                if(artificial.sqrMagnitude<=4)
                {
                    var velocity=artificial/deltaTime;
                    float horizontal=Vector3.ProjectOnPlane(velocity,Vector3.up).magnitude;
                    float vertical=Mathf.Abs(Vector3.Dot(velocity,Vector3.up));
                    float turn=Quaternion.Angle(previousFrameRotation,rotation)/deltaTime;
                    float walk=horizontal>.03f?horizontal/Mathf.Max(.1f,WalkingSpeed)*.55f:0;
                    float jump=vertical>.03f?vertical/Mathf.Max(.1f,VerticalSpeed):0;
                    float turning=turn>.5f?turn/Mathf.Max(.1f,TurningSpeed)*.8f:0;
                    target=Mathf.Clamp01(Mathf.Max(walk,Mathf.Max(jump,turning)));
                }
                else Visibility=0;
            }
            if(!show||FadeAlpha>=.95f||deltaTime>.25f)Visibility=0;
            TargetVisibility=target;
            float duration=target>Visibility?FadeInSeconds:FadeOutSeconds;
            Visibility=Mathf.Lerp(Visibility,target,1-Mathf.Exp(-deltaTime/Mathf.Max(.01f,duration)));
            if(Visibility<.001f)Visibility=0;
            previousFrame=frame;previousFrameRotation=rotation;previousHeadPosition=head;sampled=true;
        }
        void LateUpdate()
        {
            if(mesh==null||viewer==null)return;
            AdvanceMotion(Time.unscaledDeltaTime);
            vertices.Clear();colors.Clear();triangles.Clear();coordinates.Clear();
            if(CuesVisible)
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
            // Preserve the adaptive fade, with enough contrast at ordinary walking speed.
            float opacity=MaximumOpacity*Mathf.Sqrt(Visibility)*(1-FadeAlpha);
            Color blue=new Color(.2f,.68f,1,opacity),outline=new Color(.025f,.08f,.16f,opacity);
            Vertex(point,blue);
            for(int ring=0;ring<3;ring++)
                for(int i=0;i<segments;i++)
                {
                    float a=i*Mathf.PI*2/segments;
                    float size=ring==0?.78f:ring==1?.98f:1.1f;
                    Vector3 p=point+(right*Mathf.Cos(a)+up*Mathf.Sin(a))*radius*size;
                    Vertex(p,ring==0?blue:new Color(outline.r,outline.g,outline.b,ring==1?opacity:0));
                }
            for(int i=0;i<segments;i++)
            {
                int a=start+1+i,b=start+1+(i+1)%segments;
                triangles.Add(start);triangles.Add(a);triangles.Add(b);
                for(int ring=0;ring<2;ring++)
                {
                    int innerA=a+ring*segments,innerB=b+ring*segments;
                    triangles.Add(innerA);triangles.Add(innerA+segments);triangles.Add(innerB+segments);
                    triangles.Add(innerA);triangles.Add(innerB+segments);triangles.Add(innerB);
                }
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
