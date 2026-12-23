using System;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

namespace PopulousRemake
{
    internal sealed partial class IslandCamera : IDisposable
    {
        public readonly Camera Camera;
        public Vector2 Focus { get; private set; }
        public float Heading { get; private set; }
        // Tight zoom lowers the horizon to let the player see faces. The
        // ordinary match view is high enough to separate a crowd of fighters.
        private static float OpeningDistance => IslandHud.Modern?17.75f:25.15f;
        private static float NearZoom => IslandHud.Modern?4.6f:25.15f*.5f;
        private const float FarZoom=25.15f*1.78f;
        private float atlasLift;
        private int? islandLayers;

        // Once the atlas fills the screen, the lifted camera would otherwise
        // still render the largest possible swath of the island underneath.
        // Restore the exact mask before any of the reverse trip is visible.
        internal void LiftToAtlas(float progress)
        {
            atlasLift=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.63f,progress));
            if(progress>=.63f)
            {
                if(islandLayers.HasValue)return;
                islandLayers=Camera.cullingMask;
                Camera.cullingMask=0;
            }
            else if(islandLayers.HasValue)
            {
                if(Camera)Camera.cullingMask=islandLayers.Value;
                islandLayers=null;
            }
        }

        private float groundHeight;
        private bool followingGround;
        internal float ChartLevel => hasSideRail && !ArenaView ? groundHeight : groundHeight-.16f+.068f*distance;
        private float OrbitHeight => IslandHud.Modern?groundHeight:-.13f;
        private float pitchOffset;
        private float Pitch => !IslandHud.Modern?21.13f : Mathf.Clamp(ZoomPitch+pitchOffset,
            ArenaView?38:Mathf.Lerp(15,35,Mathf.InverseLerp(5,38,distance)),73);
        private float ZoomPitch => ArenaView ?
            // Leave room above the crater lip even at the closest zoom.
            // Avoid changing pitch when moving between the four armies.
            44.5f+Mathf.SmoothStep(0,2.5f,Mathf.InverseLerp(6,18,distance))+
                Mathf.SmoothStep(0,8,Mathf.InverseLerp(18,38,distance)) :
            // Keep a village's walls and the silhouettes beyond its roofs
            // in view before climbing into the tactical angle further out.
            23.5f+Mathf.SmoothStep(0,11.1f,Mathf.InverseLerp(4.6f,9.4f,distance))+
                Mathf.SmoothStep(0,12.4f,Mathf.InverseLerp(14.35f,21.5f,distance))+
                Mathf.SmoothStep(0,8,Mathf.InverseLerp(21.5f,38,distance));
        private static float ZoomResponse => IslandHud.Modern?16:22;
        private float distance = OpeningDistance;
        private float targetDistance = OpeningDistance;
        private Vector2? zoomAnchor;
        private Vector3 zoomDirection;
        private float zoomStarted;
        private Vector2 arenaOffset;
        private Vector2? grabAnchor;
        private Vector2 grabPointer;
        private bool orbiting;
        private bool waitForMiddleRelease;
        private bool edgePanReady;
        internal static bool SavedEdgeScroll=>!IslandHud.Modern || PlayerPrefs.GetInt("IslandEdgeScroll",1)!=0;
        internal static int SavedSpeed=>IslandHud.Modern ? Mathf.Clamp(PlayerPrefs.GetInt("IslandPanSpeed",100),40,200) : 100;
        internal static int SavedShake=>Mathf.Clamp(PlayerPrefs.GetInt("IslandShake",50),0,100);
        internal bool EdgeScrolling {get; private set;} = SavedEdgeScroll;
        internal int ScrollSpeed {get; private set;} = SavedSpeed;
        internal int ShakeStrength { get; private set; } = SavedShake;
        internal static void ConfigureShake(IslandCamera camera,int value)
        {
            value=Mathf.Clamp(value,0,100);
            if((camera?.ShakeStrength??SavedShake)==value)return;
            if(camera!=null)camera.ShakeStrength=value;
            PlayerPrefs.SetInt("IslandShake",value);
        }
        internal static void ConfigureScroll(IslandCamera camera,bool enabled,int speed)
        {
            speed=Mathf.Clamp(speed,40,200);
            if((camera?.EdgeScrolling??SavedEdgeScroll)==enabled && (camera?.ScrollSpeed??SavedSpeed)==speed)return;
            if(camera!=null)
            {
                camera.ResetEdgePan();
                camera.EdgeScrolling=enabled;
                camera.ScrollSpeed=speed;
            }
            PlayerPrefs.SetInt("IslandEdgeScroll",enabled?1:0);
            PlayerPrefs.SetInt("IslandPanSpeed",speed);
        }
        private Vector2? firstPointer;
        internal bool ArenaView { get; private set; }
        private float arenaStartHeading, arenaSkyHeading, arenaZoom, arenaZoomTarget;
        internal (float bearing, float cloudX, float cloudZ, float phase) CaptureArena(float phase)
        {
            Vector2 cloud = hardwareSky?.CloudOffset ?? Vector2.zero;
            return (arenaStartHeading, cloud.x, cloud.y, phase);
        }
        public bool GrabbingTerrain => grabAnchor.HasValue;
        public bool TerrainPanHeld { get; private set; }
        private readonly Material sky;
        private readonly SunGrade daylight;
        private readonly Light sunLight;
        private readonly Texture2D clouds;
        private readonly Material previousSky;
        private readonly HardwareSky hardwareSky;
        private struct SavedView
        {
            public Vector2 Focus, CloudOffset;
            public float Heading, Distance, Tilt;
        }
        private readonly SavedView?[] savedViews = new SavedView?[3];
        internal readonly (float x, float z, float heading)?[] MapPoints = new (float, float, float)?[InfernoJournal.MapPointCount];
        private Vector2 panStart, panEnd;
        private float panStartHeading, panEndHeading, panStarted;
        private bool visitingPoint;
        private string viewNotice;
        private float viewNoticeUntil;
        public string ViewNotice => Time.unscaledTime < viewNoticeUntil ? viewNotice : null;

        public IslandCamera(Camera camera, string directory, Vector2? skyOrigin = null, char landscapeSet = 'c')
        {
            Camera = camera;
            camera.fieldOfView = 31;
            camera.nearClipPlane = 0.12f;
            camera.farClipPlane = 145;
            camera.backgroundColor = landscapeSet == 'u' ? new Color(.44f,.14f,.055f) : new Color(0.70f, 0.76f, 0.68f);
            camera.clearFlags = CameraClearFlags.Skybox;
            if (camera.TryGetComponent(out UniversalAdditionalCameraData data))
                data.renderPostProcessing = false;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = camera.backgroundColor;
            RenderSettings.fogStartDistance = 30;
            RenderSettings.fogEndDistance = 60;
            previousSky = RenderSettings.skybox;
            if(IslandHud.Modern)
            {
                camera.backgroundColor = new Color(.48f,.70f,.75f);
                camera.allowMSAA=true;
                if(data)
                {
                    data.renderPostProcessing=true;
                    daylight=new SunGrade(data);
                    data.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                    data.antialiasingQuality=AntialiasingQuality.High;
                }
                RenderSettings.fogColor=new Color(.747f,.834f,.838f);
                RenderSettings.fogStartDistance=24;
                RenderSettings.fogEndDistance=72;
                sky=new Material(Resources.Load<Shader>("IslandSky")){name="Archipelago daylight"};
                sky.SetTexture("_Clouds",Resources.Load<Texture2D>("SunHorizon"));
                RenderSettings.skybox=sky;
                var sun=RenderSettings.sun ? RenderSettings.sun : UnityEngine.Object.FindAnyObjectByType<Light>();
                sunLight=sun;
                if(sun)
                {
                    sun.transform.rotation=Quaternion.LookRotation(new Vector3(.732f,-.646f,.408f));
                    sun.shadows=LightShadows.Soft;
                    sun.shadowBias=.06f;
                    sun.shadowNormalBias=.21f;
                    sun.shadowStrength=1;
                }
                return;
            }
            Shader shader = Resources.Load<Shader>("IslandSky");
            if (shader == null) return;
            hardwareSky = HardwareSky.Load(camera, directory, shader, skyOrigin ?? new Vector2(8, 107), landscapeSet);
            if (hardwareSky != null)
            {
                Camera.clearFlags = CameraClearFlags.SolidColor;
                return;
            }
            string path = Path.Combine(directory, "data", $"sky0-{landscapeSet}.dat");
            if (!File.Exists(path)) return;
            byte[] indices = File.ReadAllBytes(path);
            if (indices.Length != 512 * 512) return;
            var pixels = new Color32[indices.Length];
            for (int i = 0; i < pixels.Length; i++)
            {
                byte value = (byte)Mathf.Clamp(indices[i] * 17, 0, 255);
                pixels[i] = new Color32(value, value, value, 255);
            }
            clouds = new Texture2D(512, 512, TextureFormat.RGBA32, true, true);
            clouds.wrapMode = TextureWrapMode.Repeat;
            clouds.SetPixels32(pixels);
            clouds.Apply(true, true);
            sky = new Material(shader);
            sky.SetTexture("_Clouds", clouds);
            RenderSettings.skybox = sky;
        }

        public void SetMapPoint(int index) => MapPoints[index] = (Focus.x, Focus.y, Heading);

        public bool VisitMapPoint(int index)
        {
            if (MapPoints[index] is not {} point) return false;
            VisitLocation(new Vector2(point.x, point.z), point.heading);
            return true;
        }

        public void VisitLocation(Vector2 target, float? bearing = null)
        {
            grabAnchor = null;
            zoomAnchor = null;
            panStart = Focus;
            panEnd = new Vector2(WorldMap.Near(target.x, Focus.x), WorldMap.Near(target.y, Focus.y));
            panStartHeading = Heading;
            panEndHeading = bearing.HasValue ? Heading + Mathf.DeltaAngle(Heading, bearing.Value) : Heading;
            panStarted = Time.unscaledTime;
            visitingPoint = true;
        }

        private void AdvanceVisit()
        {
            // The original crossed half of a 46-cell move in roughly 0.14 seconds.
            float t = Mathf.Clamp01((Time.unscaledTime - panStarted) / .44f);
            float progress = t >= 1 ? 1 : 1 - Mathf.Exp(-8 * t * t);
            Vector2 point = Vector2.Lerp(panStart, panEnd, progress);
            Focus = new Vector2(Mathf.Repeat(point.x, WorldMap.Width), Mathf.Repeat(point.y, WorldMap.Width));
            Heading = Mathf.Lerp(panStartHeading, panEndHeading, progress);
            if (t >= 1) visitingPoint = false;
        }

        public void Center(float x, float z)
        {
            grabAnchor = null;
            zoomAnchor = null;
            visitingPoint = false;
            Focus = new Vector2(x, z);
        }

        // A double-tap is a cut. Keep the bearing and zoom, but update the
        // height on this frame too, even between a beach and a high plateau.
        internal void Jump(float x,float z)
        {
            CancelPointerGestures();
            Center(x,z);
            followingGround=false;
        }

        public void CancelPointerGestures()
        {
            ResetEdgePan();
            dolly=default;
            turntable=0;
            var mouse = Mouse.current;
            if (Application.isFocused)
            {
                ReadMiddleChord(mouse);
                waitForMiddleRelease = mouse?.middleButton.isPressed == true;
            }
            else if (GrabbingTerrain || orbiting || mouse?.middleButton.isPressed == true)
                waitForMiddleRelease = true;
            grabAnchor = null;
            zoomAnchor = null;
            orbiting = false;
        }

        // The first camera placement precedes WorldLandscape.SetSimulationTurn.
        private bool hasSideRail;
        public void Reset(Vector2 focus, float heading = 0, bool sideRail = false)
        {
            hasSideRail = sideRail;
            LiftToAtlas(0);
            reviewHeight=null;
            pitchOffset=0;
            ResetEdgePan();
            ArenaView = false;
            arenaZoom=arenaZoomTarget=0;
            arenaOffset=default;
            ClearSpectator();
            followingGround=false;
            Center(focus.x, focus.y);
            orbiting = false;
            Heading = heading;
            distance = OpeningDistance;
            targetDistance = OpeningDistance;
            ClearSavedViews();
            hardwareSky?.Reset();
        }

        internal float SaveDistance => targetDistance;
        internal float ZoomScale => OpeningDistance / distance;

        internal void RestoreView(float x,float z,float heading,float zoom)
        {
            // Restore the camera within the active layout. Training also
            // uses this path to set its opening heading and zoom.
            Reset(new Vector2(x,z),heading,hasSideRail);
            distance=targetDistance=Mathf.Clamp(zoom,NearZoom,FarZoom);
        }

        private static float ArenaSweep(float age)
        {
            // EE holds its first view for 64 turns. With default game speed its sweep
            // covers 67 degrees as the crater forms, then a revolution in about 394 turns.
            if(IslandHud.Modern)
            {
                // Slow the orbit as the ranks close. The angle is an integral
                // of game time so pausing or loading never advances the shot.
                float spin=Mathf.Clamp(age-47,0,132);
                float after=Mathf.Max(age-179,0);
                return age*.19f+.37f*(spin-132/(2*Mathf.PI)*Mathf.Sin(spin*2*Mathf.PI/132))
                    +Mathf.Min(after,180)*.09f;
            }
            float sweep = Mathf.Max(0, age - 64);
            return Mathf.Min(sweep, 64) * 1.055f + Mathf.Max(0, sweep - 64) * .915f;
        }

        private static float ArenaOverview(float age,float remaining)
        {
            float spread=Mathf.SmoothStep(0,1,Mathf.InverseLerp(23,142,age));
            float engage=Mathf.SmoothStep(0,1,Mathf.InverseLerp(14,-68,remaining));
            return OpeningDistance+7.24f*spread-2.12f*engage;
        }

        internal void FrameArmageddon(int x, int z, float age,float countdown=1)
        {
            Center(x+arenaOffset.x,z+arenaOffset.y);
            distance = targetDistance = OpeningDistance;
            if(IslandHud.Modern)
            {
                distance=targetDistance=Mathf.Max(5.55f,ArenaOverview(age,countdown)+arenaZoom);
            }
            if (!ArenaView)
            {
                // The snap changes the focus. An eastward or westward approach retains
                // its own bearing and the cloud phase reached by the pan to the arena.
                arenaStartHeading = Heading;
                hardwareSky?.Position(Focus, arenaStartHeading, true);
            }
            Heading = Mathf.Repeat(arenaStartHeading + ArenaSweep(age), 360);
            // The two cloud layers turn one native angle unit per terrain step. They
            // hold their final orientation while the camera circles the gathered tribes.
            arenaSkyHeading = arenaStartHeading + Mathf.Clamp(age - 64, 0, 64) * (360f / 1024);
            ArenaView = true;
        }

        internal void RestoreArena(int x,int z,float age,float remaining,
            (float bearing, float cloudX, float cloudZ, float phase)? saved)
        {
            // Journal coordinates are the view the player saved. Recover
            // the manual adjustment to the moving overview, including seams.
            if(IslandHud.Modern)
            {
                arenaOffset=Vector2.ClampMagnitude(new Vector2(WorldMap.Near(Focus.x,x)-x,WorldMap.Near(Focus.y,z)-z),PitRadius);
                arenaZoom=arenaZoomTarget=Mathf.Clamp(distance-ArenaOverview(age,remaining),-17,9);
            }
            Center(x+arenaOffset.x,z+arenaOffset.y);
            if (saved is {} view)
            {
                arenaStartHeading = view.bearing;
                hardwareSky?.SetView(Focus, view.bearing, new Vector2(view.cloudX, view.cloudZ));
            }
            else
            {
                // Older journals saved only the displayed camera.
                arenaStartHeading = Heading - ArenaSweep(age);
                hardwareSky?.Position(Focus, arenaStartHeading, true);
            }
            ArenaView = true;
            FrameArmageddon(x,z,age,remaining);
        }

        public void ClearSavedViews()
        {
            Array.Clear(savedViews, 0, savedViews.Length);
            Array.Clear(MapPoints, 0, MapPoints.Length);
            viewNotice = null;
        }

        public bool HasSavedView(int slot) => savedViews[slot].HasValue;

        public void SaveView(int slot)
        {
            savedViews[slot] = new SavedView { Focus = Focus, Heading = Heading, Distance = distance, Tilt=pitchOffset,
                CloudOffset = hardwareSky?.CloudOffset ?? Vector2.zero };
            viewNotice = $"F{slot + 2} view saved";
            viewNoticeUntil = Time.unscaledTime + 2.5f;
        }

        public bool RecallView(int slot)
        {
            string key = $"F{slot + 2}";
            viewNoticeUntil = Time.unscaledTime + 2.5f;
            if (savedViews[slot] is not SavedView view)
            {
                viewNotice = $"{key} is empty. Ctrl+{key} saves a view.";
                return false;
            }
            Center(view.Focus.x, view.Focus.y);
            Heading = view.Heading;
            pitchOffset=view.Tilt;
            distance = targetDistance = view.Distance;
            hardwareSky?.SetView(Focus, Heading, view.CloudOffset);
            viewNotice = $"{key} view restored";
            return true;
        }

        private float GroundAim(WorldLandscape landscape)
        {
            // With a sidebar the click points at the ground, including beaches
            // below the old torso offset. Do not follow individual water crests.
            if(hasSideRail && !ArenaView && !reviewHeight.HasValue)
                return landscape.FramingHeight(Focus.x,Focus.y);
            float level=Mathf.Max(.22f,landscape.DisplayHeight(Focus.x,Focus.y));
            if(reviewHeight.HasValue)return level+reviewHeight.Value;
            return ArenaView ? level+.24f-.026f*distance : level+.16f-.068f*distance;
        }

        public void Position(WorldLandscape landscape)
        {
            landscape.SetFocus(Focus);
            float eyeDistance=distance+atlasLift*Mathf.Clamp(54f-distance,9,34);
            if(IslandHud.Modern)
            {
                float aim=GroundAim(landscape);
                if(!followingGround)groundHeight=aim;
                else if(!zoomAnchor.HasValue && !grabAnchor.HasValue)
                    groundHeight=Mathf.Lerp(groundHeight,aim,1-Mathf.Exp(-7.5f*Time.unscaledDeltaTime));
                followingGround=true;
                float far=Mathf.InverseLerp(7,36,distance);
                RenderSettings.fogStartDistance=eyeDistance+Mathf.Lerp(.55f,-3.9f,far);
                RenderSettings.fogEndDistance=eyeDistance+Mathf.Lerp(30,56,far);
            }
            // Constant screen-space tremor. A close-up should never make a
            // distant quake strong enough to shake a target out of reach.
            float shake=IslandHud.Modern ? Mathf.Min(distance*.0232f,.64f)*ShakeStrength*.01f : 1;
            Vector3 target = new Vector3(Focus.x, OrbitHeight, Focus.y) + landscape.EarthquakeOffset*shake;
            Quaternion rotation = Quaternion.Euler(reviewHeight.HasValue?reviewPitch:Mathf.Lerp(Pitch,78,atlasLift), Heading, 0);
            Camera.transform.SetPositionAndRotation(target - rotation * Vector3.forward * eyeDistance, rotation);
            if(IslandHud.Modern)
                Sightline.Set(Focus,landscape.DisplayHeight(Focus.x,Focus.y),Camera.transform.position,eyeDistance,landscape.Residents,KeepForeground);
            if (IslandHud.Modern && sky)
            {
                var eye=Camera.transform.position;
                float dx=eye.x-Focus.x,dz=eye.z-Focus.y,k=WorldLandscape.Curvature;
                float tangent=2*Mathf.Sqrt(Mathf.Max(0,k*(eye.y+k*(dx*dx+dz*dz))));
                sky.SetVector("_Sea",new Vector4(dx,dz,tangent,k));
            }
            // Keep full-screen pixel coordinates for picking, even behind the rail.
            // Offset the optical centre by half the rail, leaving the same scale.
            Camera.rect = new Rect(0, 0, 1, 1);
            Camera.ResetProjectionMatrix();
            float rail=IslandHud.Modern && !ArenaView && !KeepForeground && !reviewHeight.HasValue &&
                hasSideRail ? IslandHud.RailFraction*(1-atlasLift) : 0;
            if(rail>0)
            {
                var projection=Camera.projectionMatrix;
                projection.m02-=rail;
                Camera.projectionMatrix=projection;
            }
            hardwareSky?.Position(Focus, ArenaView ? arenaSkyHeading : Heading, ArenaView);
        }

        internal static float WheelSteps(Mouse mouse)
        {
            float steps = mouse?.scroll.ReadValue().y ?? 0f;
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            if (steps != 0 && InputSystem.settings.scrollDeltaBehavior == InputSettings.ScrollDeltaBehavior.KeepPlatformSpecificInputRange)
                steps /= 120f;
#endif
            return steps;
        }

        internal bool KeepForeground {get;set;}
        private Vector2 dolly;
        private float turntable;

        public void ReadInput(Vector2 pointer, bool overWorld, bool allowPan, WorldLandscape landscape,
            float wheelSteps, bool panWithS=true,bool cameraOnly=false)
        {
            float dt = Time.unscaledDeltaTime;
            float previousHeading = Heading;
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if(cameraOnly && reviewHeight.HasValue)
            {
                OrbitBuilding(keyboard,mouse,wheelSteps,dt);
                return;
            }
            if (mouse?.middleButton.isPressed == true) visitingPoint = false;
            if (ReadTerrainGrab(mouse, pointer, overWorld, allowPan, landscape))
            {
                dolly=default;
                turntable=0;
                return;
            }
            float across = 0, forward = 0;
            if (keyboard != null)
            {
                bool letters=!IslandHud.Modern || cameraOnly;
                bool arrows=!IslandHud.Modern;
                if (letters && keyboard.aKey.isPressed || arrows && keyboard.leftArrowKey.isPressed) across--;
                if (letters && keyboard.dKey.isPressed || arrows && keyboard.rightArrowKey.isPressed) across++;
                if (letters && keyboard.wKey.isPressed || arrows && keyboard.upArrowKey.isPressed) forward++;
                if (letters && panWithS && keyboard.sKey.isPressed || arrows && keyboard.downArrowKey.isPressed) forward--;
                Heading+=TurnKeys(keyboard)*80*dt;
                if(IslandHud.Modern)TiltCamera(keyboard,dt);
            }
            if(cameraOnly)
            {
                // Ease into a slow tracking shot. A hidden pointer left at an
                // edge must never keep the camera moving during a recording.
                float ease=1-Mathf.Exp(-dt*7f);
                turntable=Mathf.Lerp(turntable,(Heading-previousHeading)*.4f/Mathf.Max(dt,.00001f),ease);
                if(Mathf.Abs(turntable)<.01f)turntable=0;
                Heading=previousHeading+turntable*dt;
                dolly=allowPan?Vector2.Lerp(dolly,new Vector2(across,forward)*.53f,ease):Vector2.zero;
                if(dolly.sqrMagnitude<.000001f)dolly=default;
                (across,forward)=(dolly.x,dolly.y);
            }
            else if (mouse != null && !mouse.middleButton.isPressed)
            {
                var edge = ReadEdgeScroll(mouse,pointer,overWorld);
                across += edge.x;
                forward += edge.y;
            }
            if (orbiting && overWorld)
                Heading += mouse.delta.ReadValue().x * 0.27f;
            if (visitingPoint)
            {
                if (across != 0 || forward != 0 || Heading != previousHeading || wheelSteps != 0) visitingPoint = false;
                else AdvanceVisit();
            }
            bool canAnchor = !cameraOnly && allowPan && overWorld && across == 0 && forward == 0 &&
                Heading == previousHeading && Focus == landscape.Focus;
            if (!canAnchor) zoomAnchor = null;
            if (overWorld && wheelSteps != 0)
            {
                targetDistance = Mathf.Clamp(targetDistance * Mathf.Pow(.88f, wheelSteps),
                    NearZoom, FarZoom);
                if (canAnchor)
                {
                    var ray = Camera.ScreenPointToRay(pointer);
                    zoomAnchor = landscape.TryPick(ray, out Vector3 hit) ? new Vector2(hit.x, hit.z) : null;
                    zoomDirection = Camera.transform.InverseTransformDirection(ray.direction);
                    zoomStarted=Time.unscaledTime;
                }
            }
            float previousDistance = distance;
            distance = Mathf.Lerp(distance, targetDistance, 1f - Mathf.Exp(-ZoomResponse * dt));
            float threshold=IslandHud.Modern?Mathf.Max(.0001f,distance*.000012f):.0001f;
            if (Mathf.Abs(distance-targetDistance)<threshold)distance=targetDistance;
            if (zoomAnchor is Vector2 fixedPoint && (IslandHud.Modern || distance!=previousDistance))
            {
                // A lower pitch and a taller eye both move the tile on the
                // screen. Solve for the new focus after *both* have moved.
                // Keep solving while the last height correction settles.
                bool level=true;
                if(IslandHud.Modern)
                {
                    float aim=GroundAim(landscape);
                    groundHeight=Mathf.Lerp(groundHeight,aim,1-Mathf.Exp(-16*dt));
                    level=Mathf.Abs(aim-groundHeight)<.00015f;
                    if(level)groundHeight=aim;
                }
                var nextRotation=Quaternion.Euler(Pitch,Heading,0);
                Vector3 eyeOffset=Vector3.up*OrbitHeight-nextRotation*Vector3.forward*distance;
                if (landscape.TryFocusForZoom(fixedPoint,eyeOffset,nextRotation*zoomDirection,out Vector2 centre))
                    Focus = new Vector2(Mathf.Repeat(centre.x,WorldMap.Width),Mathf.Repeat(centre.y,WorldMap.Width));
                else zoomAnchor=null;
                if(distance==targetDistance && (level || Time.unscaledTime-zoomStarted>1.2f))zoomAnchor=null;
            }
            else if(distance==targetDistance)zoomAnchor=null;
            if (!allowPan || (across == 0 && forward == 0)) return;
            Vector3 dir = Quaternion.Euler(0, Heading, 0) * Vector3.ClampMagnitude(new Vector3(across, 0, forward), 1);
            Focus += new Vector2(dir.x, dir.z) * (distance / OpeningDistance * 10.44f * dt * (ScrollSpeed*.01f));
            Focus = new Vector2(Mathf.Repeat(Focus.x, WorldMap.Width), Mathf.Repeat(Focus.y, WorldMap.Width));
        }

        private static int TurnKeys(Keyboard keys) =>
            (keys.eKey.isPressed || IslandHud.Modern && keys.rightArrowKey.isPressed ? 1:0)-
            (keys.qKey.isPressed || IslandHud.Modern && keys.leftArrowKey.isPressed ? 1:0);

        private static int TiltKeys(Keyboard keys) =>
            (keys.upArrowKey.isPressed?1:0)-(keys.downArrowKey.isPressed?1:0);

        private void TiltCamera(Keyboard keys,float dt)
        {
            int tilt=TiltKeys(keys);
            if(tilt==0)return;
            visitingPoint=false;
            zoomAnchor=null;
            pitchOffset=Mathf.Clamp(Pitch+tilt*36*dt-ZoomPitch,-12,18);
        }

        private void ReadMiddleChord(Mouse mouse)
        {
            if (mouse?.middleButton.isPressed != true)
            {
                TerrainPanHeld = false;
                waitForMiddleRelease = false;
            }
            else if (mouse.middleButton.wasPressedThisFrame && !waitForMiddleRelease)
                TerrainPanHeld = Keyboard.current?.shiftKey.isPressed == true;
        }

        private bool ReadTerrainGrab(Mouse mouse, Vector2 pointer, bool overWorld,
            bool allowPan, WorldLandscape landscape)
        {
            ReadMiddleChord(mouse);
            if (mouse == null || !mouse.middleButton.isPressed)
            {
                orbiting = false;
                grabAnchor = null;
                return false;
            }
            if (waitForMiddleRelease) return false;
            if (mouse.middleButton.wasPressedThisFrame)
            {
                // Select one gesture for the entire press, even when the first pick lands on sky.
                orbiting = !TerrainPanHeld;
                grabAnchor = null;
                if (!orbiting && allowPan && overWorld && Focus == landscape.Focus &&
                    landscape.TryPick(Camera.ScreenPointToRay(pointer), out Vector3 hit))
                {
                    grabAnchor = new Vector2(hit.x, hit.z);
                    grabPointer = pointer;
                    zoomAnchor = null;
                    targetDistance = distance;
                }
            }
            if (!allowPan || !overWorld) grabAnchor = null;
            if (!grabAnchor.HasValue) return false;
            if (pointer != grabPointer)
            {
                Vector3 eyeOffset = Vector3.up * OrbitHeight - Camera.transform.forward * distance;
                if (landscape.TryFocusForZoom(grabAnchor.Value, eyeOffset, Camera.ScreenPointToRay(pointer).direction,
                    out Vector2 centre))
                    Focus = new Vector2(Mathf.Repeat(centre.x, WorldMap.Width), Mathf.Repeat(centre.y, WorldMap.Width));
                grabPointer = pointer;
            }
            return true;
        }

        private void ResetEdgePan()
        {
            edgePanReady = false;
            firstPointer = null;
        }

        internal Vector2 GlobeScroll(Mouse mouse,Vector2 pointer)
        {
            if(mouse==null || mouse.leftButton.isPressed || mouse.rightButton.isPressed)return Vector2.zero;
            return Vector2.ClampMagnitude(ReadEdgeScroll(mouse,pointer,true),1)*(ScrollSpeed*.01f);
        }

        private Vector2 ReadEdgeScroll(Mouse mouse,Vector2 pointer,bool overWorld)
        {
            if(!EdgeScrolling || mouse==null || mouse.middleButton.isPressed)return Vector2.zero;
            // The command rail covers the entire left edge. Keep the same
            // physical pan band there as on the right, even above the map.
            if(!overWorld && (!IslandHud.Modern || mouse.leftButton.isPressed || mouse.rightButton.isPressed))
                return Vector2.zero;
            float band=16f*IslandHud.Scale;
            float vertical=overWorld ? band : Mathf.Clamp(6f*IslandHud.Scale,5,12);
            var edge=EdgePan(pointer,Screen.width,Screen.height,IslandHud.PixelWidth,band,vertical);
            // A newly focused window can report a stationary corner before the first mouse movement.
            if(!edgePanReady)
            {
                firstPointer ??= pointer;
                edgePanReady = edge==Vector2.zero || pointer!=firstPointer.Value;
            }
            return edgePanReady ? edge : Vector2.zero;
        }

        private static Vector2 EdgePan(Vector2 pointer, int width, int height, float panelWidth, float edgeWidth, float vertical)
        {
            // Input System uses a bottom-left origin. The physical top row
            // on Windows can report y == height, including in borderless mode.
            if (pointer.x < panelWidth || pointer.x >= width || pointer.y < 0 || pointer.y > height)
                return Vector2.zero;

            float left = Mathf.Clamp01(1f - (pointer.x - panelWidth) / edgeWidth);
            float right = Mathf.Clamp01(1f - (width - 1f - pointer.x) / edgeWidth);
            float bottom = Mathf.Clamp01(1f - Mathf.Max(0,pointer.y - 1f) / vertical);
            float top = Mathf.Clamp01(1f - (height - 1f - pointer.y) / vertical);
            return new Vector2(right - left, top - bottom);
        }

        private sealed class HardwareSky : IDisposable
        {
            // Screen control points in the EE hardware renderer's 640 × 192 reference grid.
            private static readonly Vector2Int[] Grid =
            {
                new(0,0), new(70,0), new(200,0), new(320,0), new(440,0), new(570,0), new(640,0),
                new(200,30), new(320,50), new(440,30),
                new(0,80), new(70,80), new(200,80), new(320,80), new(440,80), new(570,80), new(640,80),
                new(0,120), new(70,120), new(200,120), new(320,120), new(440,120), new(570,120), new(640,120),
                new(0,192), new(70,180), new(200,170), new(320,170), new(440,170), new(570,180), new(640,192)
            };

            private static readonly int[] Triangles =
            {
                31,32,33, 31,33,34, // Backdrop behind the two cloud layers.
                0,10,11, 0,11,1, 10,17,18, 10,18,11, 17,24,25, 17,25,18,
                1,7,2, 2,7,8, 2,8,3, 3,8,4, 4,8,9, 4,9,5,
                1,11,12, 1,12,7, 7,12,13, 7,13,8, 8,13,9, 9,13,14,
                9,14,5, 5,14,15, 5,15,6, 6,15,16, 11,18,19, 11,19,12,
                12,19,20, 12,20,13, 13,20,14, 14,20,21, 14,21,15, 15,21,22,
                15,22,16, 16,22,23, 18,25,26, 18,26,19, 19,26,27, 19,27,20,
                20,27,21, 21,27,28, 21,28,22, 22,28,29, 22,29,23, 23,29,30
            };

            private readonly Camera camera;
            private readonly Vector2 origin;
            private readonly GameObject surface;
            private readonly Material material;
            private readonly Mesh mesh;
            private readonly Texture2D[] textures;
            private readonly Vector3[] vertices = new Vector3[35];
            private readonly Vector2[] backdrop = new Vector2[35], first = new Vector2[35], second = new Vector2[35];
            private readonly Color32[] tint = new Color32[35];
            private Vector2 previousFocus, offset;
            private float previousHeading;
            private int previousWidth, previousHeight;
            private bool previousFullScreen;
            public Vector2 CloudOffset => offset;

            public static HardwareSky Load(Camera camera, string directory, Shader shader, Vector2 origin, char set)
            {
                string data = Path.Combine(directory, "data", "d3d");
                string[] files = { $"DSky0-{set}b.PNG", $"DSky0-{set}1.PNG", $"DSky0-{set}2.PNG" };
                var textures = new Texture2D[files.Length];
                for (int i = 0; i < files.Length; i++)
                {
                    string path = Path.Combine(data, files[i]);
                    if (File.Exists(path))
                    {
                        var image = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
                        textures[i] = image;
                        if (image.LoadImage(File.ReadAllBytes(path), true))
                        {
                            image.wrapMode = i == 0 ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                            image.filterMode = FilterMode.Bilinear;
                            continue;
                        }
                    }
                    foreach (var texture in textures) if (texture) UnityEngine.Object.Destroy(texture);
                    return null;
                }
                return new HardwareSky(camera, origin, shader, textures);
            }

            private HardwareSky(Camera camera, Vector2 origin, Shader shader, Texture2D[] textures)
            {
                this.camera = camera;
                this.origin = origin;
                this.textures = textures;
                material = new Material(shader);
                material.EnableKeyword("POPULOUS_HARDWARE_SKY");
                material.SetTexture("_SkyBackdrop", textures[0]);
                material.SetTexture("_CloudOne", textures[1]);
                material.SetTexture("_CloudTwo", textures[2]);
                mesh = new Mesh { name = "World 1 sky" };
                mesh.MarkDynamic();
                mesh.vertices = vertices;
                mesh.triangles = Triangles;
                surface = new GameObject("World 1 sky", typeof(MeshFilter), typeof(MeshRenderer));
                surface.transform.SetParent(camera.transform, false);
                surface.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = surface.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.allowOcclusionWhenDynamic = false;
                Reset();
            }

            public void Reset()
            {
                SetView(origin, 0, Vector2.zero);
            }

            public void SetView(Vector2 focus, float heading, Vector2 cloudOffset)
            {
                previousFocus = focus;
                previousHeading = heading;
                offset = cloudOffset;
                previousWidth = 0;
            }

            public void Position(Vector2 focus, float heading, bool fullScreen)
            {
                int width = camera.pixelWidth, height = camera.pixelHeight;
                if (width < 1 || height < 1) return;
                if (width == previousWidth && height == previousHeight && fullScreen == previousFullScreen &&
                    focus == previousFocus && heading == previousHeading) return;

                // Vault and starting-island camera snapshots calibrate the initial phase and pan axes.
                // EE advances the sky angle by half the camera's yaw change.
                float panAngle = (21.565f + previousHeading * .5f - heading) * Mathf.Deg2Rad;
                float dx = GridRoutes.Delta(previousFocus.x, focus.x, WorldMap.Width) / WorldMap.Width;
                float dz = GridRoutes.Delta(previousFocus.y, focus.y, WorldMap.Width) / WorldMap.Width;
                offset += new Vector2(dx * Mathf.Cos(panAngle) + dz * Mathf.Sin(panAngle),
                    dz * Mathf.Cos(panAngle) - dx * Mathf.Sin(panAngle));
                float angle = (-2.70f + heading * .5f) * Mathf.Deg2Rad;
                float cosine = Mathf.Cos(angle), sine = Mathf.Sin(angle);
                int skyHeight = Mathf.Max(1, Mathf.RoundToInt(height * (222f / 480)));
                int sidebar = fullScreen ? 0 : Mathf.Clamp(Mathf.RoundToInt(height * (128f / 600)), 0, width - 1);
                float halfHeight = Mathf.Tan(camera.fieldOfView * .5f * Mathf.Deg2Rad);
                for (int i = 0; i < vertices.Length; i++)
                {
                    bool cloud = i < Grid.Length;
                    float x = cloud ? Grid[i].x * (width / 640f) : (i == 32 || i == 33 ? width : 0);
                    float y = cloud ? Grid[i].y * (skyHeight / 192f) : (i >= 33 ? height : 0);
                    vertices[i] = new Vector3((2 * x / width - 1) * camera.aspect * halfHeight,
                        (1 - 2 * y / height) * halfHeight, 1);
                    backdrop[i] = new Vector2((x - sidebar) / (width - sidebar), y / skyHeight);
                    if (!cloud) continue;
                    int horizontal = ((int)x - (width + sidebar) / 2) * ((640 << 16) / (width - sidebar)) >> 16;
                    first[i] = CloudCoordinates(horizontal, (int)y, skyHeight, cosine, sine);
                    second[i] = CloudCoordinates(horizontal, (int)(y * .75f), skyHeight, cosine, sine);
                    tint[i] = new Color32(255, 255, 255, (byte)(255 - (int)(160 * y / skyHeight)));
                }
                mesh.vertices = vertices;
                mesh.uv = backdrop;
                mesh.uv2 = first;
                mesh.uv3 = second;
                mesh.colors32 = tint;
                mesh.RecalculateBounds();
                previousFocus = focus;
                previousHeading = heading;
                previousFullScreen = fullScreen;
                previousWidth = width;
                previousHeight = height;
            }

            private Vector2 CloudCoordinates(int horizontal, int y, int height, float cosine, float sine)
            {
                int vertical = (y * ((200 << 16) / height) >> 16) - (horizontal * horizontal >> 12);
                int depth = (269 << 16) / (269 - vertical);
                float u = depth * horizontal * (1f / 67108864);
                float v = depth * (1f / 131072);
                return offset + new Vector2(u * cosine + v * sine, v * cosine - u * sine);
            }

            public void Dispose()
            {
                if (surface)
                {
                    surface.SetActive(false);
                    UnityEngine.Object.Destroy(surface);
                }
                UnityEngine.Object.Destroy(mesh);
                UnityEngine.Object.Destroy(material);
                foreach (var texture in textures) UnityEngine.Object.Destroy(texture);
            }
        }

        public void Dispose()
        {
            LiftToAtlas(0);
            daylight?.Dispose();
            hardwareSky?.Dispose();
            if (sky != null && RenderSettings.skybox == sky) RenderSettings.skybox = previousSky;
            if (sky != null) UnityEngine.Object.Destroy(sky);
            if (clouds != null) UnityEngine.Object.Destroy(clouds);
        }
    }
}
