using System.Collections;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Gravity;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Jump;

namespace TowerDefence.Battlefield
{
    // Filters only stick translation. XRI retains gravity, collision, snap turning and B jump.
    [DefaultExecutionOrder(100)]
    public sealed class ComfortLocomotion : MonoBehaviour
    {
        public Camera Viewer;
        public CharacterController Body;
        public ContinuousMoveProvider Move;
        public WorldInteraction Interaction;
        public Shader OverlayShader;
        public bool SkipMovement = true;
        public bool MotionDots = true;
        [Min(.2f)] public float SkipDistance = 1.1f;
        [Min(.2f)] public float RepeatInterval = .45f;
        [Range(.04f,.25f)] public float FadeSeconds = .09f;
        [Range(.25f,.9f)] public float StickThreshold = .6f;
        public bool UsesHeadset => Application.platform == RuntimePlatform.Android || XRSettings.isDeviceActive;
        public bool IsSkipping => blink != null;
        public MotionCueOverlay Overlay { get; private set; }
        public bool IsGrounded => (gravity!=null&&gravity.isActiveAndEnabled?gravity.isGrounded:Body!=null&&Body.isGrounded)&&
            (jump==null||!jump.isJumping);

        StickGate left, right;
        Coroutine blink;
        float nextSkip;
        Vector3 previousPosition, previousVelocity;
        Quaternion previousRotation;
        Vector3 previousHeadPosition,headVelocity,headAngularVelocity;
        Quaternion previousHeadRotation;
        bool paused;
        GravityProvider gravity;
        JumpProvider jump;

        // XRI's bypass scope allows the filter to read its original reader without recursion.
        sealed class StickGate : IXRInputValueReader<Vector2>
        {
            readonly ComfortLocomotion owner;
            readonly XRInputValueReader<Vector2> source;
            readonly IXRInputValueReader<Vector2> previous;
            public Vector2 Raw { get; private set; }
            public StickGate(ComfortLocomotion owner, XRInputValueReader<Vector2> source)
            { this.owner=owner; this.source=source; previous=source.bypass; source.bypass=this; }
            public Vector2 ReadValue()
            {
                Raw=previous!=null?previous.ReadValue():source.ReadValue();
                return owner.UsesHeadset&&(owner.SkipMovement||owner.IsSkipping)?Vector2.zero:Raw;
            }
            public bool TryReadValue(out Vector2 value){value=ReadValue();return value!=Vector2.zero;}
            public void Restore(){if(source.bypass==this)source.bypass=previous;}
        }

        void Awake()
        {
            if(Body==null)Body=GetComponent<CharacterController>();
            if(Move==null)Move=GetComponentInChildren<ContinuousMoveProvider>();
            gravity=GetComponentInChildren<GravityProvider>();jump=GetComponentInChildren<JumpProvider>();
            if(Viewer==null)Viewer=GetComponentInChildren<Camera>();
            if(Viewer!=null&&OverlayShader!=null)
            {
                var go=new GameObject("Comfort motion cues");
                go.layer=2;go.transform.SetParent(Viewer.transform,false);
                Overlay=go.AddComponent<MotionCueOverlay>();Overlay.Initialize(Viewer,OverlayShader);
            }
        }
        void OnEnable()
        {
            if(Move!=null){left=new StickGate(this,Move.leftHandMoveInput);right=new StickGate(this,Move.rightHandMoveInput);}
            ResetMotion();
        }
        void OnDisable()
        {
            CancelSkip();left?.Restore();right?.Restore();left=null;right=null;
            if(Overlay!=null)Overlay.SetCues(false,Vector2.zero,0,1);
        }
        void OnDestroy(){if(Overlay!=null)Destroy(Overlay.gameObject);}
        void OnApplicationPause(bool value){paused=value;if(value)CancelSkip();ResetMotion();}
        void OnApplicationFocus(bool value){paused=!value;if(!value)CancelSkip();ResetMotion();}
        void ResetMotion()
        {
            previousPosition=transform.position;previousRotation=transform.rotation;previousVelocity=Vector3.zero;
            if(Viewer!=null)
            {
                previousHeadPosition=transform.InverseTransformPoint(Viewer.transform.position);
                previousHeadRotation=Quaternion.Inverse(transform.rotation)*Viewer.transform.rotation;
            }
            headVelocity=headAngularVelocity=Vector3.zero;
        }

        void Update()
        {
            if(!UsesHeadset||!SkipMovement||paused||Time.timeScale<=0||Move==null||!Move.isActiveAndEnabled)return;
            TrySkip(Vector2.ClampMagnitude((left?.Raw??Vector2.zero)+(right?.Raw??Vector2.zero),1));
        }
        public bool TrySkip(Vector2 stick)
        {
            if(!isActiveAndEnabled||!SkipMovement||paused||Time.timeScale<=0||blink!=null||Time.unscaledTime<nextSkip||
                stick.magnitude<StickThreshold||Body==null||!Body.enabled||!IsGrounded||Viewer==null||Overlay==null)return false;
            if(Interaction!=null&&Interaction.Panel.Tutorials.Current!=null)return false;
            Vector3 forward=Vector3.ProjectOnPlane(Viewer.transform.forward,Vector3.up);
            if(forward.sqrMagnitude<.001f)forward=Vector3.ProjectOnPlane(transform.forward,Vector3.up);
            forward.Normalize();
            Vector3 direction=(forward*stick.y+Vector3.Cross(Vector3.up,forward)*stick.x).normalized;
            if(!TryPath(direction,out _))return false;
            nextSkip=Time.unscaledTime+RepeatInterval;
            blink=StartCoroutine(Skip(direction));return true;
        }
        bool TryPath(Vector3 direction,out Vector3 displacement)
        {
            displacement=Vector3.zero;
            Vector3 foot=transform.TransformPoint(Body.center)-Vector3.up*(Body.height*.5f);
            const float spacing=.2f;
            int count=Mathf.CeilToInt(SkipDistance/spacing);
            float rise=SkipDistance*Mathf.Tan(Mathf.Min(Body.slopeLimit,60)*Mathf.Deg2Rad)+Body.stepOffset+.1f;
            int mask=~((1<<2)|(1<<5)|(1<<8)); // Includes solid, player-only ocean floor and borders (layer 9).
            if(!Physics.Raycast(foot+Vector3.up*rise,Vector3.down,out var ground,rise*2,mask,QueryTriggerInteraction.Ignore))return false;
            float previousHeight=ground.point.y;
            for(int i=1;i<=count;i++)
            {
                Vector3 point=foot+direction*(SkipDistance*i/count);
                if(!Physics.Raycast(point+Vector3.up*rise,Vector3.down,out var hit,rise*2,mask,QueryTriggerInteraction.Ignore)||
                    Vector3.Angle(hit.normal,Vector3.up)>Body.slopeLimit||
                    Mathf.Abs(hit.point.y-previousHeight)>spacing*Mathf.Tan(Body.slopeLimit*Mathf.Deg2Rad)+Body.stepOffset+.04f)return false;
                previousHeight=hit.point.y;
            }
            // Preserve XRI's grounding clearance instead of snapping the feet down to the surface.
            displacement=direction*SkipDistance+Vector3.up*(previousHeight-ground.point.y);return true;
        }
        IEnumerator Skip(Vector3 direction)
        {
            yield return Fade(0,1);
            // Render an opaque frame before moving. Never interpolate or disable the collider.
            yield return null;
            if(!paused&&Time.timeScale>0&&SkipMovement&&Body!=null&&Body.enabled&&IsGrounded&&
                (Interaction==null||Interaction.Panel.Tutorials.Current==null)&&TryPath(direction,out var displacement))
                Body.Move(displacement);
            ResetMotion();
            yield return Fade(1,0);blink=null;
        }
        IEnumerator Fade(float from,float to)
        {
            for(float elapsed=0;elapsed<FadeSeconds;elapsed+=Time.unscaledDeltaTime)
            {Overlay.SetFade(Mathf.Lerp(from,to,Mathf.SmoothStep(0,1,elapsed/FadeSeconds)));yield return null;}
            Overlay.SetFade(to);
        }
        void CancelSkip()
        {
            if(blink!=null)StopCoroutine(blink);blink=null;
            if(Overlay!=null)Overlay.SetFade(0);
            nextSkip=Time.unscaledTime+RepeatInterval;
        }
        public void SetSkipMovement(bool value){SkipMovement=value;CancelSkip();}
        public void SetMotionDots(bool value)
        {
            MotionDots=value;
            if(!value&&Overlay!=null)Overlay.SetCues(false,Vector2.zero,0,1);
        }
        void LateUpdate()
        {
            if(Overlay==null||Viewer==null)return;
            float dt=Mathf.Max(Time.unscaledDeltaTime,.0001f);
            Vector3 delta=transform.position-previousPosition;
            Vector3 velocity=delta/dt;
            // Rig-local tracking isolates physical head movement from stick travel and snap turns.
            Vector3 headPosition=transform.InverseTransformPoint(Viewer.transform.position);
            Quaternion headRotation=Quaternion.Inverse(transform.rotation)*Viewer.transform.rotation;
            Vector3 headDelta=headPosition-previousHeadPosition;
            Quaternion headTurn=headRotation*Quaternion.Inverse(previousHeadRotation);
            if(headTurn.w<0)headTurn=new Quaternion(-headTurn.x,-headTurn.y,-headTurn.z,-headTurn.w);
            Vector3 imaginary=new Vector3(headTurn.x,headTurn.y,headTurn.z);
            float sine=imaginary.magnitude;
            // atan2 retains tiny tracked rotations that acos-based angle extraction can round to zero.
            float headAngle=2*Mathf.Atan2(sine,headTurn.w)*Mathf.Rad2Deg;
            Vector3 headAxis=sine>1e-8f?imaginary/sine:Vector3.zero;
            bool discontinuity=IsSkipping||delta.magnitude>.75f||paused||headDelta.magnitude>.25f||Mathf.Abs(headAngle)>40||Quaternion.Angle(previousRotation,transform.rotation)>35;
            Vector3 acceleration=discontinuity?Vector3.zero:(velocity-previousVelocity)/dt;
            Vector3 headAcceleration=Vector3.zero;
            if(discontinuity)headVelocity=headAngularVelocity=Vector3.zero;
            else
            {
                float blend=1-Mathf.Exp(-dt*12);
                Vector3 smoothed=Vector3.Lerp(headVelocity,headDelta/dt,blend);
                headAcceleration=Vector3.ClampMagnitude((smoothed-headVelocity)/dt,3);
                headVelocity=smoothed;
                var angular=Quaternion.Inverse(headRotation)*(headAxis*(headAngle/dt));
                headAngularVelocity=Vector3.Lerp(headAngularVelocity,Vector3.ClampMagnitude(angular,120),blend);
            }
            Vector3 local=Viewer.transform.InverseTransformDirection(Vector3.ClampMagnitude(acceleration+transform.TransformDirection(headAcceleration),5));
            float yaw=discontinuity?0:Mathf.Clamp(Mathf.DeltaAngle(previousRotation.eulerAngles.y,transform.eulerAngles.y)/dt,-90,90);
            Vector2 offset=Vector2.ClampMagnitude(new Vector2(-local.x*.004f-yaw*.00015f-headAngularVelocity.y*.00025f,
                -local.z*.003f+headAngularVelocity.x*.00025f-local.y*.003f),.025f);
            float activity=discontinuity?0:Mathf.Clamp01(velocity.magnitude/2+headVelocity.magnitude+Mathf.Abs(yaw)/90+headAngularVelocity.magnitude/120);
            Overlay.SetCues(MotionDots&&UsesHeadset&&!paused,offset,activity,Mathf.Clamp(1-local.y*.025f,.9f,1.1f),Mathf.Clamp(-headAngularVelocity.z*.025f,-3,3));
            previousPosition=transform.position;previousRotation=transform.rotation;previousVelocity=discontinuity?Vector3.zero:velocity;
            previousHeadPosition=headPosition;previousHeadRotation=headRotation;
        }
    }
}
