using System.Collections.Generic;
using UnityEngine;

namespace Guild
{
    /// <summary>Screen of the mouse mode: sight in the centre, bars at the bottom, spells on the left, news and the goal at the top, map on the right.</summary>
    [RequireComponent(typeof(DesktopControls))]
    public class DesktopHud : MonoBehaviour
    {
        const float Height = 720f; // the layout is made for this height and scaled to the real one
        static readonly Color Gold = new Color(1f, 0.82f, 0.35f);

        DesktopControls controls;
        GUIStyle text, small, center;
        Dictionary<Rune, Texture2D> icons;
        Texture2D disc, ring;
        bool help = true;

        void Start() => controls = GetComponent<DesktopControls>();

        void OnDestroy()
        {
            if (icons != null) foreach (Texture2D icon in icons.Values) Destroy(icon);
            if (disc != null) Destroy(disc);
            if (ring != null) Destroy(ring);
        }

        void OnGUI()
        {
            PlayerBody player = PlayerBody.Local;
            World world = World.Instance;
            if (!controls.enabled) return;
            text ??= new GUIStyle(GUI.skin.label) { fontSize = 16, wordWrap = false };
            small ??= new GUIStyle(GUI.skin.label) { fontSize = 13, wordWrap = false };
            center ??= new GUIStyle(GUI.skin.label) { fontSize = 14, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.F1) help = !help;

            float scale = Screen.height / Height, width = Screen.width / scale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            if (world == null || player == null)
            {
                Label(new Rect(16f, 12f, width, 24f), Session.Instance != null ? Session.Instance.Status : "", text);
                return;
            }
            bool fight = player.InDungeon || world.Portal.Value == PortalState.Breach, wand = controls.HoldsWand;

            string news = Hud.News(world).Trim();
            Label(new Rect(16f, 10f, width - 240f, 110f), news, text);
            if (fight || wand) Spells(player);
            else Goal(world);
            Sight(width, scale);
            if (!player.InDungeon) Map(world, player, width);

            // Bars stand above the help lines.
            float health = player.Health.Current / player.Health.Max;
            bool full = player.Energy >= 42f;
            Bar(new Rect(16f, Height - 152f, 300f, 24f), player.Energy / PlayerBody.MaxEnergy, full ? Gold : new Color(0.55f, 0.45f, 0.2f), $"Энергия {Mathf.FloorToInt(player.Energy)} / 100{(player.IsFed ? ", сытно" : "")}");
            Bar(new Rect(16f, Height - 122f, 300f, 24f), health, Meter.Health(health), $"Здоровье {Mathf.CeilToInt(player.Health.Current)} / {Mathf.RoundToInt(player.Health.Max)}");
            Bar(new Rect(16f, Height - 92f, 300f, 24f), player.Mana / PlayerBody.MaxMana, Meter.Mana, $"Мана {Mathf.FloorToInt(player.Mana)} / {Mathf.RoundToInt(PlayerBody.MaxMana)}");
            Hotbar(world, width);
            if (help) Label(new Rect(16f, Height - 62f, width - 32f, 60f), controls.Help() + "   F1 - скрыть", small);
        }

        /// <summary>The belt: what the keys 1-4 take. The thing in the hand has a golden frame.</summary>
        void Hotbar(World world, float width)
        {
            const float size = 58f, gap = 6f;
            float x = width * 0.5f - (Belt.Slots + 1) * (size + gap) * 0.5f, y = Height - 132f;
            for (int i = 0; i <= Belt.Slots; i++, x += size + gap)
            {
                bool potion = i == Belt.PotionSlot;
                Equipment item = Equipment.All.Find(e => e.Owned && !e.InBag && (potion ? e.Kind == ItemKind.Potion : e.Kind != ItemKind.Potion && e.Place == i));
                if (potion && item == null) return;
                bool held = item != null && item.IsHeld;
                Box(new Rect(x - 2f, y - 2f, size + 4f, size + 4f), held ? Gold : new Color(0.03f, 0.03f, 0.05f, 0.75f));
                Box(new Rect(x, y, size, size), new Color(0.12f, 0.11f, 0.15f, held ? 0.95f : 0.6f));
                if (item != null) GUI.DrawTextureWithTexCoords(new Rect(x + 3f, y + 3f, size - 6f, size - 6f), Panel.Instance.Icons, Icons.Place(Icons.Of(item.Kind, world.Tier(item.Kind))));
                Label(new Rect(x + 3f, y, 30f, 20f), potion ? "H" : (i + 1).ToString(), small);
                if (potion) Label(new Rect(x + size - 20f, y + size - 21f, 30f, 20f), world.Potions.Value.ToString(), small);
            }
        }

        void Goal(World world)
        {
            string goal = world.GoalText(), hint = world.GoalHint();
            float wide = Mathf.Max(text.CalcSize(new GUIContent(goal)).x, small.CalcSize(new GUIContent(hint)).x) + 24f;
            Box(new Rect(12f, 132f, wide, hint == "" ? 32f : 50f), new Color(0.05f, 0.04f, 0.08f, 0.55f));
            GUI.color = Gold;
            Label(new Rect(22f, 135f, wide, 24f), goal, text);
            GUI.color = Color.white;
            Label(new Rect(22f, 157f, wide, 22f), hint, small);
        }

        /// <summary>Exactly the centre of the screen: everything is aimed there. With an open menu it becomes a cursor.</summary>
        void Sight(float width, float scale)
        {
            disc ??= Round(32, 0f);
            ring ??= Round(64, 0.78f);
            if (controls.FreeCursor)
            {
                if (controls.HoldsWand && Panel.Instance != null && !Panel.Instance.IsOpen) return; // the crystal itself is the cursor
                Dot(controls.Cursor.x / scale, Height - controls.Cursor.y / scale, 12f, disc, new Color(0f, 0f, 0f, 0.8f));
                Dot(controls.Cursor.x / scale, Height - controls.Cursor.y / scale, 8f, disc, Color.white);
                return;
            }
            float x = width * 0.5f, y = Height * 0.5f;
            Color color = controls.OnEnemy ? new Color(1f, 0.25f, 0.2f) : Color.white;
            Dot(x, y, 7f, disc, new Color(0f, 0f, 0f, 0.6f));
            Dot(x, y, 4.5f, disc, color);
            foreach (float side in new[] { -1f, 1f })
            {
                Box(new Rect(x + side * 11f - 4f, y - 1f, 8f, 2f), new Color(color.r, color.g, color.b, 0.85f));
                Box(new Rect(x - 1f, y + side * 11f - 4f, 2f, 8f), new Color(color.r, color.g, color.b, 0.85f));
            }
            float charge = controls.Charge;
            if (charge > 0.2f)
            {
                Dot(x, y, 26f + 18f * charge, ring, new Color(Gold.r, Gold.g, Gold.b, 0.3f + 0.6f * charge));
                if (charge >= 1f) Label(new Rect(x - 150f, y - 58f, 300f, 24f), "ОТПУСКАЙ!", center);
            }
            if (controls.Prompt != "") Label(new Rect(x - 300f, y + 26f, 600f, 24f), controls.Prompt, center);
            if (controls.TargetShare >= 0f) Bar(new Rect(x - 60f, y + 52f, 120f, 8f), controls.TargetShare, Gold, "");
        }

        /// <summary>The whole land from above, north is up.</summary>
        void Map(World world, PlayerBody player, float width)
        {
            const float size = 168f;
            Places map = Places.Instance;
            var frame = new Rect(width - size - 14f, 14f, size, size);
            Box(new Rect(frame.x - 2f, frame.y - 2f, size + 4f, size + 4f), new Color(0.03f, 0.03f, 0.05f, 0.8f));
            GUI.color = new Color(1f, 1f, 1f, 0.92f);
            GUI.DrawTexture(frame, map.map);
            GUI.color = Color.white;
            bool open = world.Portal.Value != PortalState.Closed;
            Mark(map.portal.position, 9f, open ? new Color(0.75f, 0.4f, 1f) : new Color(0.4f, 0.35f, 0.5f));
            for (int i = 0; i < map.camps.Length; i++)
                if (!world.CampOpened(i)) Mark(map.camps[i].transform.position, 8f, map.camps[i].treasure ? Gold : new Color(1f, 0.35f, 0.25f));
            foreach (Placed placed in world.Structures) Mark(placed.Position, 3f, new Color(0.8f, 0.7f, 0.5f));
            foreach (NetworkPlayer friend in NetworkPlayer.All) if (!friend.IsOwner && !friend.InDungeon) Mark(friend.Chest, 7f, new Color(0.4f, 0.8f, 1f));
            foreach (Villager v in world.Villagers)
                if (v.State == VillagerState.Guest) Mark(map.guestSpot.position, 7f, new Color(0.5f, 1f, 0.5f));
            Vector3 ahead = Camera.main != null ? Victims.Flat(Camera.main.transform.forward).normalized : Vector3.forward;
            for (int i = 1; i < 4; i++) Mark(player.HeadPosition + ahead * (i * 4f), 3.5f, Color.white);
            Mark(player.HeadPosition, 8f, Color.white);
            Label(new Rect(frame.x, frame.yMax + 2f, size, 20f), Daylight.Clock + (Daylight.IsNight ? ", ночь" : ""), center);

            void Mark(Vector3 place, float dot, Color color) => Dot(
                frame.center.x + Mathf.Clamp(place.x / Places.Land, -1f, 1f) * size * 0.5f, frame.center.y - Mathf.Clamp(place.z / Places.Land, -1f, 1f) * size * 0.5f, dot, disc, color);
        }

        static void Dot(float x, float y, float size, Texture2D look, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(new Rect(x - size * 0.5f, y - size * 0.5f, size, size), look);
            GUI.color = Color.white;
        }

        /// <param name="hole">Radius of the empty middle, 0 for a disc.</param>
        static Texture2D Round(int size, float hole)
        {
            var made = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float middle = (size - 1) * 0.5f;
            for (int x = 0; x < size; x++)
                for (int y = 0; y < size; y++)
                {
                    float from = new Vector2(x - middle, y - middle).magnitude;
                    float alpha = Mathf.Clamp01(middle - from) * (hole > 0f ? Mathf.Clamp01(from - middle * hole) : 1f);
                    made.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            made.Apply();
            return made;
        }

        void Spells(PlayerBody player)
        {
            const float row = 46f, top = 132f;
            Box(new Rect(10f, top - 6f, 178f, RuneRecognizer.Runes.Length * row + 8f), new Color(0.05f, 0.04f, 0.08f, 0.55f));
            icons ??= DrawIcons();
            float y = top;
            foreach (Rune rune in RuneRecognizer.Runes)
            {
                SpellInfo info = Spellbook.Info(rune);
                bool known = Spellbook.Known(rune), ready = known && player.Mana >= info.Mana;
                GUI.color = ready ? info.Color : new Color(0.5f, 0.5f, 0.55f, known ? 0.8f : 0.35f);
                GUI.DrawTexture(new Rect(16f, y, 40f, 40f), icons[rune]);
                GUI.color = new Color(1f, 1f, 1f, ready ? 1f : 0.5f);
                Label(new Rect(64f, y - 1f, 130f, 22f), info.Title, text);
                Label(new Rect(64f, y + 18f, 130f, 20f), known ? $"{info.Mana} маны" : "навыки: K", small);
                GUI.color = Color.white;
                y += row;
            }
        }

        static void Bar(Rect place, float share, Color color, string title, GUIStyle style)
        {
            Box(new Rect(place.x - 2f, place.y - 2f, place.width + 4f, place.height + 4f), new Color(0.04f, 0.03f, 0.06f, 0.8f));
            Box(new Rect(place.x, place.y, place.width * Mathf.Clamp01(share), place.height), color);
            Label(place, title, style);
        }

        void Bar(Rect place, float share, Color color, string title) => Bar(place, share, color, title, center);

        static void Box(Rect place, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(place, Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        /// <summary>Text with a shadow, readable on any background.</summary>
        static void Label(Rect place, string line, GUIStyle style)
        {
            Color color = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, color.a * 0.8f);
            GUI.Label(new Rect(place.x + 1.5f, place.y + 1.5f, place.width, place.height), line, style);
            GUI.color = color;
            GUI.Label(place, line, style);
        }

        static Dictionary<Rune, Texture2D> DrawIcons()
        {
            const int size = 64;
            const float thickness = 2.6f;
            var made = new Dictionary<Rune, Texture2D>();
            foreach (Rune rune in RuneRecognizer.Runes)
            {
                Vector2[] shape = RuneRecognizer.Shape(rune);
                var pixels = new Color[size * size];
                for (int i = 0; i < pixels.Length; i++)
                {
                    Vector3 point = new Vector2(i % size, i / size);
                    float near = float.MaxValue;
                    for (int s = 1; s < shape.Length; s++) near = Mathf.Min(near, Victims.DistanceToSegment(point, OnIcon(shape[s - 1]), OnIcon(shape[s])));
                    // A dot marks where to start.
                    near = Mathf.Min(near, Vector3.Distance(point, OnIcon(shape[0])) - 3f);
                    pixels[i] = new Color(1f, 1f, 1f, Mathf.Clamp01(thickness - near + 0.5f));
                }
                var icon = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                icon.SetPixels(pixels);
                icon.Apply();
                made[rune] = icon;
            }
            return made;

            static Vector3 OnIcon(Vector2 p) => new Vector3(size / 2f + p.x * size * 0.38f, size / 2f + p.y * size * 0.38f);
        }
    }
}
