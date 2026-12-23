using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Clip = PopulousRemake.TrialMovement.Clip;

namespace PopulousRemake
{
    // A local model review. No game data, lobby, simulation, save files or
    // persistent preferences are touched by the trial.
    internal sealed partial class ShamanTrial : MonoBehaviour
    {
        // The separately named trial player always starts here, even if a
        // launcher or someone renames the executable or appends game flags.
#if SHAMAN_TRIAL_ONLY
        private static bool Dedicated => true;
#else
        private static bool Dedicated => false;
#endif
        private static bool Coastal => Array.IndexOf(Environment.GetCommandLineArgs(),"--mask-study")>=0;
        internal static bool Requested => Dedicated || Coastal ||
            Array.IndexOf(Environment.GetCommandLineArgs(),"--shaman-trial")>=0;

        private const float ArenaRadius = 7.4f;
        private const float DefaultOrbit = 162;
        private const float Spacing = 1.68f;
        private const float InitialDistance = 5.15f;
        private const float MaxDistance = 26;
        private float HalfSpan => (actors.Length-1)*.5f*Spacing;
        private float Travel => masks && grouped ? ArenaRadius-HalfSpan : ArenaRadius;
        private float MinimumDistance => grouped ? Mathf.Max(4.8f,(masks?28.2f:11.4f)/Mathf.Max(.6f,view.aspect))
            : Mathf.Max(2.12f,3.5f/Mathf.Max(.6f,view.aspect));
        private const float DefaultPitch = 16;
        private TribalFigure[] actors;
        private string[] names;
        private bool masks;
        private Camera view;
        private TrialMovement movement;
        private TrialIsland setting;
        private UniversalRenderPipelineAsset rendererAsset;
        private float previousRenderScale;
        private VolumeProfile lens;
        private DepthOfField background;
        private bool initialized, grouped, frozen, hideHud;
        private int selected;
        private Vector3 position, velocity;
        private Vector3? destination;
        private float heading, yaw, pitch, zoom, targetZoom;
        private bool orbiting;
        private Vector2 previousPointer;
        private bool stepOnce;
        private float clock;
        private bool slow;

        private void Start()
        {
            Application.runInBackground=false;
            Application.targetFrameRate=90;
            view=Camera.main;
            if (!view) throw new InvalidOperationException("The study needs the scene camera.");
            view.fieldOfView=31;
            view.nearClipPlane=.055f;
            view.farClipPlane=135;
            view.allowMSAA=true;
            if (view.TryGetComponent(out UniversalAdditionalCameraData data))
            {
                data.renderPostProcessing=true;
                data.renderShadows=true;
                data.requiresDepthTexture=true;
                data.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                data.antialiasingQuality=AntialiasingQuality.High;
            }
            rendererAsset=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (rendererAsset)
            {
                previousRenderScale=rendererAsset.renderScale;
                if (SystemInfo.graphicsMemorySize>=8192)
                    rendererAsset.renderScale=Mathf.Clamp(1330f/Mathf.Max(Screen.height,1),1,1.38f);
            }
            var volume=gameObject.AddComponent<Volume>();
            volume.isGlobal=true;
            volume.priority=99;
            volume.sharedProfile=lens=ScriptableObject.CreateInstance<VolumeProfile>();
            lens.Add<Tonemapping>().mode.Override(TonemappingMode.None);
            var vignette=lens.Add<Vignette>();
            vignette.intensity.Override(.21f);
            vignette.smoothness.Override(.4f);
            background=lens.Add<DepthOfField>();
            background.mode.Override(DepthOfFieldMode.Gaussian);
            background.gaussianMaxRadius.Override(1.42f);
            background.highQualitySampling.Override(true);
            movement=new TrialMovement();
            masks=Coastal;
            // The gallery shows the models in sculpt order, which differs from the lobby.
            string[] aliases=masks?TribalFigure.Masks:new[]{"Blender","Tripo","Higgsfield"};
            names=masks?new[]{"Blue","Red","Gold","Green","Teal","Violet","Grey","Orange"}:
                new[]{"Model 1","Model 2","Model 3"};
            actors=new TribalFigure[names.Length];
            setting=new TrialIsland(view,actors.Length);
            for (int i=0;i<actors.Length;i++)
            {
                actors[i]=masks ? TribalFigure.Study(transform,TribalFigure.CasterLook.Coast,i)
                    : TribalFigure.Study(transform,(TribalFigure.CasterLook)(i+1));
                actors[i].transform.localScale=actors[i].ModelScale*TrialMovement.Scale;
                actors[i].gameObject.name=names[i]+"  |  Masked shaman";
                Debug.Log("Trial actor "+names[i]+" with "+actors[i].TriangleCount+" triangles");
            }
            SetupHud();
            string[] args=Environment.GetCommandLineArgs();
            int arg=Array.IndexOf(args,"--caster");
            if (arg>=0 && arg+1<args.Length)
                for (int i=0;i<names.Length;i++)
                    if (string.Equals(args[arg+1],names[i],StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(args[arg+1],aliases[i],StringComparison.OrdinalIgnoreCase)) selected=i;
            ResetTrial();
            if (Array.IndexOf(args,"--lineup")>=0 ||
                (arg<0 && (Dedicated || masks)))
                grouped=true;
            initialized=true;
            ShowActors(0);
            Debug.Log("Shaman trial ready. "+(grouped ? "Lineup" : names[selected])+" / "+Application.productName);
        }

        private void ResetTrial()
        {
            movement.Reset();
            position=velocity=Vector3.zero;
            heading=DefaultOrbit-180;
            yaw=DefaultOrbit;
            pitch=DefaultPitch;
            zoom=targetZoom=InitialDistance;
            destination=null;
            frozen=slow=stepOnce=orbiting=help=false;
            clock=0;
        }

        private void Select(int index)
        {
            selected=index;
            grouped=false;
        }

        private void ToggleGroup()
        {
            grouped=!grouped;
            if (!masks || !grouped) return;
            position=Vector3.ClampMagnitude(position,Travel);
            destination=null;
        }

        private void Begin(Clip action)
        {
            if (movement.Action!=Clip.Idle) return;
            frozen=false;
            velocity=Vector3.zero;
            destination=null;
            movement.Start(action);
        }

        private static Vector3 Flatten(Vector3 p)
        {
            p.y=0;
            return p;
        }

        private void Dolly(float axis,bool wheel=false)
        {
            if (Mathf.Abs(axis)<.0001f) return;
            float min=MinimumDistance;
            // A lineup can temporarily require a wider view. Start a zoom-out
            // from what the player sees, preserving the solo framing otherwise.
            if (axis<0 && targetZoom<=min) return;
            float start=Mathf.Max(min,targetZoom);
            targetZoom=Mathf.Clamp(wheel ? start*Mathf.Pow(.84f,-axis) : start+axis,min,MaxDistance);
        }

        private void ReadTrialInput(float dt)
        {
            var keys=Keyboard.current;
            Vector3 axes=Vector3.zero;
            if (keys!=null)
            {
                if (keys.escapeKey.wasPressedThisFrame)
                {
                    if (help) help=false;
                    else Application.Quit();
                    return;
                }
                if (keys.slashKey.wasPressedThisFrame || keys.f1Key.wasPressedThisFrame)
                {
                    hideHud=false;
                    help=!help;
                }
                if (help)
                {
                    if (Mouse.current!=null && Mouse.current.leftButton.wasPressedThisFrame) help=false;
                    orbiting=false;
                    return;
                }
                if (keys.digit1Key.wasPressedThisFrame || keys.numpad1Key.wasPressedThisFrame) Select(0);
                if (keys.digit2Key.wasPressedThisFrame || keys.numpad2Key.wasPressedThisFrame) Select(1);
                if (keys.digit3Key.wasPressedThisFrame || keys.numpad3Key.wasPressedThisFrame) Select(2);
                if(masks)
                {
                    if(keys.digit4Key.wasPressedThisFrame || keys.numpad4Key.wasPressedThisFrame) Select(3);
                    if(keys.digit5Key.wasPressedThisFrame || keys.numpad5Key.wasPressedThisFrame) Select(4);
                    if(keys.digit6Key.wasPressedThisFrame || keys.numpad6Key.wasPressedThisFrame) Select(5);
                    if(keys.digit7Key.wasPressedThisFrame || keys.numpad7Key.wasPressedThisFrame) Select(6);
                    if(keys.digit8Key.wasPressedThisFrame || keys.numpad8Key.wasPressedThisFrame) Select(7);
                }
                if (keys.tabKey.wasPressedThisFrame || keys.f7Key.wasPressedThisFrame) Select((selected+1)%actors.Length);
                if (keys.vKey.wasPressedThisFrame) ToggleGroup();
                if (keys.hKey.wasPressedThisFrame) { hideHud=!hideHud; help=false; }
                if (keys.fKey.wasPressedThisFrame) frozen=!frozen;
                if (keys.tKey.wasPressedThisFrame) slow=!slow;
                if (keys.periodKey.wasPressedThisFrame) { frozen=true; stepOnce=true; }
                if (keys.rKey.wasPressedThisFrame) ResetTrial();
                if (keys.cKey.wasPressedThisFrame)
                {
                    yaw=heading+180; pitch=DefaultPitch; targetZoom=InitialDistance;
                }
                if (keys.gKey.wasPressedThisFrame)
                {
                    pitch=52;
                    targetZoom=23;
                }
                if (keys.spaceKey.wasPressedThisFrame) Begin(Clip.Cast);
                if (keys.pKey.wasPressedThisFrame) Begin(Clip.Pray);
                float KeyAxis(Key positive,Key negative) =>
                    (keys[positive].isPressed ? 1:0)-(keys[negative].isPressed ? 1:0);
                yaw+=KeyAxis(Key.E,Key.Q)*dt*94;
                axes.x=Mathf.Clamp(KeyAxis(Key.D,Key.A)+KeyAxis(Key.RightArrow,Key.LeftArrow),-1,1);
                axes.z=Mathf.Clamp(KeyAxis(Key.W,Key.S)+KeyAxis(Key.UpArrow,Key.DownArrow),-1,1);
                Dolly(KeyAxis(Key.Minus,Key.Equals)*dt*8);
            }
            var mouse=Mouse.current;
            if (mouse!=null)
            {
                Vector2 p=mouse.position.ReadValue();
                float wheel=mouse.scroll.ReadValue().y;
                if (Mathf.Abs(wheel)>3) wheel/=120;
                Dolly(-wheel,true);
                if (mouse.middleButton.wasPressedThisFrame || mouse.leftButton.wasPressedThisFrame && !ClickHud(p))
                {
                    orbiting=true;
                    previousPointer=p;
                }
                if (!mouse.middleButton.isPressed && !mouse.leftButton.isPressed) orbiting=false;
                if (orbiting)
                {
                    var delta=p-previousPointer;
                    yaw+=delta.x*.27f;
                    pitch=Mathf.Clamp(pitch-delta.y*.19f,5f,69f);
                    previousPointer=p;
                }
                if (mouse.rightButton.wasPressedThisFrame && !OverHud(p) && movement.Action==Clip.Idle)
                {
                    Ray ray=view.ScreenPointToRay(p);
                    if (new Plane(Vector3.up,0).Raycast(ray,out float distance))
                    {
                        destination=Vector3.ClampMagnitude(Flatten(ray.GetPoint(distance)),Travel);
                        frozen=false;
                    }
                }
            }
            yaw=Mathf.Repeat(yaw,360);
            float time=stepOnce ? 1f/30f : frozen ? 0 : dt*(slow ? .32f : 1);
            stepOnce=false;
            if (time<=0) return;
            clock+=time;
            bool running=keys!=null && keys.shiftKey.isPressed;
            Vector3 direction=Quaternion.Euler(0,yaw,0)*Vector3.ClampMagnitude(axes,1);
            if (direction.sqrMagnitude>.001f) destination=null;
            else if (destination.HasValue) direction=(destination.Value-position).normalized;
            if (movement.Action!=Clip.Idle) direction=Vector3.zero;
            if (direction.sqrMagnitude>.01f)
            {
                float angle=Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg;
                heading=Mathf.MoveTowardsAngle(heading,angle,time*780);
                // Let the leading foot pivot before driving off in a new
                // direction, particularly on a full reversal.
                float error=Mathf.Abs(Mathf.DeltaAngle(heading,angle));
                direction*=Mathf.SmoothStep(0,1,Mathf.InverseLerp(105,35,error));
            }
            float maxSpeed=running ? TrialMovement.RunSpeed : TrialMovement.WalkSpeed;
            velocity=Vector3.MoveTowards(velocity,direction*maxSpeed,time*14);
            Vector3 start=position;
            Vector3 next=Vector3.ClampMagnitude(position+velocity*time,Travel);
            if (destination.HasValue && Vector3.Distance(position,destination.Value)<=velocity.magnitude*time+.002f)
            {
                next=destination.Value;
                destination=null;
                velocity=Vector3.zero;
            }
            position=next;
            float travelled=Vector3.Distance(start,next);
            movement.Tick(time,travelled,travelled/time);
        }

        private void ShowActors(float dt)
        {
            Quaternion around=Quaternion.Euler(pitch,yaw,0);
            Vector3 across=around*Vector3.right;
            float fit=Mathf.Max(targetZoom,MinimumDistance);
            zoom=dt<=0 ? fit : Mathf.Lerp(zoom,fit,1-Mathf.Exp(-14*dt));
            float centre=Mathf.Lerp(.935f,1.405f,Mathf.InverseLerp(4.25f,2.12f,zoom));
            view.transform.SetPositionAndRotation(position+Vector3.up*centre+around*Vector3.back*zoom,around);
            for (int i=0;i<actors.Length;i++)
            {
                var actor=actors[i];
                bool visible=grouped || i==selected;
                if (actor.gameObject.activeSelf!=visible) actor.gameObject.SetActive(visible);
                if (!visible) { setting.HideShadow(i); continue; }
                Vector3 p=position+(grouped ? (i*Spacing-HalfSpan)*across : Vector3.zero);
                actor.transform.SetPositionAndRotation(p,Quaternion.Euler(0,heading,0));
                actor.ApplyStudyPose(movement);
                setting.Pose(i,p,actor.StaffLight,movement.Action,movement.Progress,clock);
            }
            background.gaussianStart.Override(zoom+1.25f);
            background.gaussianEnd.Override(zoom+7.5f);
            setting.Advance(clock,zoom,grouped ? HalfSpan : 0);
        }

        private void Update()
        {
            if (!initialized) return;
            float dt=Mathf.Min(Time.unscaledDeltaTime,.06f);
            if (Application.isFocused) ReadTrialInput(dt);
            else orbiting=false;
            ShowActors(dt);
        }

        private void OnDestroy()
        {
            if (rendererAsset && previousRenderScale>0) rendererAsset.renderScale=previousRenderScale;
            if (lens)
            {
                foreach (var effect in lens.components) Destroy(effect);
                Destroy(lens);
            }
            ReleaseHud();
            setting?.Dispose();
        }
    }
}
