using UnityEngine;
using UnityEngine.Rendering;

namespace PopulousRemake
{
    internal sealed partial class WorshipEffects : MonoBehaviour
    {
        private const int RevealTurns = 6;
        private readonly SpriteRenderer[] glyphs = new SpriteRenderer[4];
        private readonly SpriteRenderer[] halos = new SpriteRenderer[4];
        private Texture2D discoverySpark;
        private IslandSession game;
        private IslandHud panel;
        private WorldLandscape landscape;

        internal void Initialize(IslandSession owner, IslandHud hud, WorldLandscape world)
        {
            game = owner;
            panel = hud;
            landscape = world;
            if (IslandHud.Modern) return;
            discoverySpark=CreateDiscoverySpark();
            for (int i = 0; i < glyphs.Length; i++)
            {
                var site = (WorshipSite)i;
                glyphs[i] = MakeSprite($"{site} discovery", 1);
                halos[i] = MakeSprite($"{site} halo", 0);
                glyphs[i].sprite = game.Art.DiscoveryGlyphs[i];
            }
        }

        private SpriteRenderer MakeSprite(string label, int order)
        {
            var obj = new GameObject(label);
            obj.transform.SetParent(transform, false);
            var renderer = obj.AddComponent<SpriteRenderer>();
            renderer.enabled = false;
            renderer.sortingOrder = order;
            return renderer;
        }

        private int? DiscoveryTurn(WorshipSite site)
        {
            var sim = game.Sim;
            return site==WorshipSite.Firestorm ? sim.FirestormHead?.DiscoveryTurn : site == WorshipSite.Vault ? sim.Vault?.DiscoveryTurn :
                site == WorshipSite.LandBridge ? sim.Head?.DiscoveryTurn : sim.LightningHead?.DiscoveryTurn;
        }

        private Vector3 Marker(WorshipSite site)
        {
            var cell = site==WorshipSite.Firestorm ? game.Map.FirestormMarker : site == WorshipSite.Vault ? game.Map.WarriorVault.Value :
                site == WorshipSite.LandBridge ? game.Map.LandBridgeHead.Value : game.Map.LightningHead.Value;
            // Vault marker 1147 minus footing 75. Both head discoveries are 800 above the ground.
            int height = site == WorshipSite.Vault ? 1072 : 800;
            return game.WorldPoint(cell.x, cell.y) + Vector3.up * (height * WorldMap.HeightScale);
        }

        private void LateUpdate()
        {
            if (IslandHud.Modern) return;
            for (int i = 0; i < glyphs.Length; i++)
            {
                var site = (WorshipSite)i;
                int? born = DiscoveryTurn(site);
                bool marked = born.HasValue && game.Sim.TickNumber >= born.Value && game.Sim.TickNumber < born.Value + RevealTurns;
                if (site == WorshipSite.Vault && game.Sim.Vault != null && !born.HasValue && !game.Sim.Vault.PlanUnlocked)
                    marked = true;
                glyphs[i].enabled = halos[i].enabled = marked;
                if (marked)
                {
                    Vector3 point = Marker(site);
                    var rotation = game.Rig.Camera.transform.rotation;
                    glyphs[i].transform.SetPositionAndRotation(point, rotation);
                    halos[i].transform.SetPositionAndRotation(point - Vector3.up * (80 * WorldMap.HeightScale), rotation);
                    halos[i].sprite = game.Art.DiscoveryHalo[(game.Sim.TickNumber - born.GetValueOrDefault()) & 15];
                }
            }
            if (!panel.DialogOpen && Flight(WorshipSite.Vault, out float travel))
                DrawHut(travel);
        }

        private bool Flight(WorshipSite site, out float travel)
        {
            int? born = DiscoveryTurn(site);
            if (site==WorshipSite.Firestorm && game.Sim.FirestormHead?.RewardOwner!=game.Sim.Viewer)
            {
                travel=0;
                return false;
            }
            float duration = site == WorshipSite.Vault ? 32 :
                site==WorshipSite.Firestorm && game.Sim.FirestormHead.UseVisibleAwardTiming ?
                    StoneHead.VisibleSpellRewardDelay-RevealTurns : 8;
            travel = (game.Sim.TickNumber - born.GetValueOrDefault() + game.RenderTurnFraction - RevealTurns) / duration;
            return born.HasValue && travel >= 0 && travel < 1;
        }

        private Vector2 FlightPoint(WorshipSite site, float travel)
        {
            var camera = game.Rig.Camera;
            var projected = camera.WorldToScreenPoint(Marker(site));
            var origin = new Vector2(projected.x, Screen.height - projected.y);
            float edge = IslandHud.PixelWidth;
            if (projected.z <= 0) origin = new Vector2(Screen.width, Screen.height * .5f);
            origin.x = Mathf.Clamp(origin.x, edge, Screen.width);
            origin.y = Mathf.Clamp(origin.y, 0, Screen.height);
            var centre = new Vector2((edge + Screen.width) * .5f, Screen.height * .48f);
            var destination = panel.DiscoveryTarget(site);
            if (site!=WorshipSite.Vault)
            {
                centre=new Vector2(Screen.width*.5f,Screen.height*.5f);
                float frame=travel*30;
                var entry=Vector2.Lerp(origin,centre,Mathf.SmoothStep(0,1,frame/11f));
                float exit=Mathf.Clamp01((frame-19)/11f);
                var point=Vector2.Lerp(entry,destination,exit*exit*exit);
                point+=new Vector2(.014f,.034f)*Screen.height*Mathf.Exp(-Mathf.Pow((frame-19)/3.5f,2));
                return point;
            }
            // The film holds the glyph near mid-screen between its rapid approach and departure.
            if (travel < .30f) return Vector2.Lerp(origin, centre, Mathf.SmoothStep(0, 1, travel / .30f));
            if (travel < .62f) return centre;
            return Vector2.Lerp(centre, destination, Mathf.SmoothStep(0, 1, (travel - .62f) / .38f));
        }

        private static float Enlargement(float travel) =>
            Mathf.Min(Mathf.SmoothStep(0, 1, travel / .23f), Mathf.SmoothStep(0, 1, (1 - travel) / .36f));

        // Fitted to the native Firestorm glyph at its actual 28×25 pixel dimensions.
        // The image spins over one turn clockwise, holds, then spins back through upright.
        private static readonly float[] SpellAngles={0,66,190,293,389,390,321,190,-8,-167,-360};
        private static float SpellRotation(float travel)
        {
            float position=travel*(SpellAngles.Length-1);
            int start=Mathf.Min((int)position,SpellAngles.Length-2);
            return Mathf.Lerp(SpellAngles[start],SpellAngles[start+1],position-start);
        }

        private void DrawHut(float travel)
        {
            Vector2 centre = FlightPoint(WorshipSite.Vault, travel);
            var cam = game.Rig.Camera;
            float depth = cam.nearClipPlane + 2f;
            Vector3 screen = new Vector3(centre.x, Screen.height - centre.y, depth);
            Vector3 target = cam.ScreenToWorldPoint(screen);
            float pixel = (cam.ScreenToWorldPoint(screen + Vector3.up) - target).magnitude;
            var mesh = landscape.DiscoveryHut;
            float scale = pixel * Screen.height * Mathf.Lerp(.03f, .31f, Enlargement(travel)) / mesh.bounds.size.x;
            var rotation = Quaternion.Euler(0, cam.transform.eulerAngles.y + 25f + travel * 270f, 0);
            var transform = Matrix4x4.TRS(target - rotation * (mesh.bounds.center * scale), rotation, Vector3.one * scale);
            Graphics.DrawMesh(mesh, transform, landscape.DiscoverySurface, 0, cam, 0, null, ShadowCastingMode.Off, false);
        }

        internal void DrawFlight()
        {
            bool shaded = false;
            for (int i = 0; i < glyphs.Length; i++)
            {
                var site = (WorshipSite)i;
                if (!Flight(site, out float travel)) continue;
                Texture2D texture = game.Art.DiscoveryGlyphs[i]?.texture;
                if (!texture) continue;
                var previous = GUI.color;
                if (!shaded)
                {
                    GUI.color = new Color(0,0,0,.28f);
                    GUI.DrawTexture(new Rect(IslandHud.PixelWidth, 0, Screen.width - IslandHud.PixelWidth, Screen.height), Texture2D.whiteTexture);
                    shaded = true;
                }
                Vector2 point = FlightPoint(site, travel);
                if (site==WorshipSite.Vault) DrawVaultSparks(travel);
                else DrawDiscoveryBurst(site,travel);
                if (site != WorshipSite.Vault)
                {
                    float frame=travel*30;
                    float scale=1.25f+5.15f*Mathf.Clamp01(frame/5f)*Mathf.Clamp01((30-frame)/11f);
                    float height=texture.height*scale*(Screen.height/600f);
                    float width = height * texture.width / texture.height;
                    var matrix = GUI.matrix;
                    GUI.color = Color.white;
                    GUIUtility.RotateAroundPivot(SpellRotation(travel), point);
                    GUI.DrawTexture(new Rect(point.x - width / 2, point.y - height / 2, width, height), texture);
                    GUI.matrix = matrix;
                }
                GUI.color = previous;
            }
        }
    }
}
