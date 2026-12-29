using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Guild
{
    /// <summary>Light, fog and background sound for the place where the player is.</summary>
    public class Atmosphere : MonoBehaviour
    {
        [SerializeField] Light sun;
        [SerializeField] Volume picture; // effects of the screen, only for a PC
        [SerializeField] Color homeAmbient = new Color(0.42f, 0.4f, 0.5f);
        [SerializeField] Color homeFog = new Color(0.45f, 0.35f, 0.42f);
        [SerializeField] Color dayAmbient = new Color(0.5f, 0.53f, 0.58f);
        [SerializeField] Color dayFog = new Color(0.6f, 0.68f, 0.74f);
        [SerializeField] Color nightAmbient = new Color(0.16f, 0.18f, 0.32f);
        [SerializeField] Color nightFog = new Color(0.06f, 0.07f, 0.14f);
        [SerializeField] Color breachAmbient = new Color(0.5f, 0.28f, 0.3f);
        [SerializeField] Color breachFog = new Color(0.4f, 0.14f, 0.14f);

        static readonly int Day = Shader.PropertyToID("_GuildDay");

        readonly AudioSource[] loops = new AudioSource[3];
        Color ambient, fog;
        float density, sunPower, bright, biomeAt;
        Biome biome;
        Color sunColor;

        void Start()
        {
            sunPower = sun.intensity;
            sunColor = sun.color;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            if (picture != null) picture.enabled = !Application.isMobilePlatform;
            if (Application.isMobilePlatform) Camera.main.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            for (int i = 0; i < loops.Length; i++)
            {
                loops[i] = gameObject.AddComponent<AudioSource>();
                loops[i].clip = Sfx.Loop((Sfx.Mood)i);
                loops[i].loop = true;
                loops[i].volume = 0f;
                loops[i].Play();
            }
            Change(1f);
        }

        void Update() => Change(1f - Mathf.Exp(-2f * Time.deltaTime));

        void Change(float step)
        {
            World world = World.Instance;
            PlayerBody player = PlayerBody.Local;
            bool dungeon = player != null && player.InDungeon && world != null;
            bool breach = world != null && world.Portal.Value == PortalState.Breach;
            float dark = Daylight.Darkness;
            float day = dungeon || breach ? 0f : Daylight.Brightness;
            bright = Mathf.Lerp(bright, day, step);
            Shader.SetGlobalFloat(Day, bright);
            sun.color = Color.Lerp(sunColor, new Color(1f, 0.95f, 0.86f), bright);
            Color calmAmbient = Color.Lerp(Color.Lerp(homeAmbient, dayAmbient, day), nightAmbient, dark), calmFog = Color.Lerp(Color.Lerp(homeFog, dayFog, day), nightFog, dark);
            DungeonMap map = dungeon ? Places.Instance.Dungeon(world.PortalTheme.Value) : null;

            ambient = Color.Lerp(ambient, dungeon ? map.ambient : breach ? breachAmbient : calmAmbient, step);
            fog = Color.Lerp(fog, dungeon ? map.fog : breach ? breachFog : calmFog, step);
            float thick = 0.0062f;
            if (!dungeon && player != null)
            {
                // Every land has its own air.
                Vector3 at = player.HeadPosition;
                if (Time.time > biomeAt)
                {
                    biomeAt = Time.time + 1f;
                    biome = Relief.BiomeAt(at.x, at.z);
                }
                thick = biome switch { Biome.Swamp => 0.024f, Biome.Forest => 0.0115f, Biome.Waste => 0.0125f, _ => thick };
                if (!breach) fog = Color.Lerp(fog, fog * biome switch { Biome.Swamp => new Color(0.8f, 0.92f, 0.72f), Biome.Waste => new Color(1.05f, 0.82f, 0.68f), Biome.Forest => new Color(0.82f, 0.95f, 0.92f), _ => Color.white }, step);
            }
            density = Mathf.Lerp(density, dungeon ? 0.028f : thick, step * 0.5f);
            RenderSettings.ambientSkyColor = ambient * 1.15f;
            RenderSettings.ambientEquatorColor = ambient * 0.85f;
            RenderSettings.ambientGroundColor = ambient * new Color(0.5f, 0.45f, 0.38f);
            RenderSettings.fogColor = fog;
            RenderSettings.fogDensity = density;
            sun.intensity = Mathf.Lerp(sun.intensity, dungeon ? 0f : (breach ? sunPower * 0.6f : sunPower) * (1f - 0.8f * dark), step);
            sun.enabled = sun.intensity > 0.02f;

            bool fight = player != null && Enemy.Nearest(player.HeadPosition, 9f) != null;
            Sfx.Mood mood = fight ? Sfx.Mood.Battle : dungeon ? Sfx.Mood.Dungeon : Sfx.Mood.Home;
            for (int i = 0; i < loops.Length; i++) loops[i].volume = Mathf.MoveTowards(loops[i].volume, i == (int)mood ? 0.3f : 0f, Time.deltaTime * 0.3f);
        }
    }
}
