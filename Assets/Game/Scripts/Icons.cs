using UnityEngine;

namespace Guild
{
    /// <summary>Pictures of resources, buildings, things and runes on one texture. Drawn by the editor, see IconPainter.</summary>
    public static class Icons
    {
        public const int Columns = 16, StructureFrom = 32, ItemFrom = 64, RuneFrom = 160;

        public static int Of(Resource kind) => (int)kind;
        public static int Of(Structure type) => StructureFrom + (int)type;
        public static int Of(ItemKind kind, int tier) => ItemFrom + (int)kind * Crafts.Tiers + Mathf.Clamp(tier, 1, Crafts.Tiers) - 1;
        public static int Of(Rune rune) => RuneFrom + (int)rune;

        /// <summary>Place on the texture: origin at the bottom left, in shares of the side.</summary>
        public static Rect Place(int icon) => new Rect(icon % Columns / (float)Columns, 1f - (icon / Columns + 1f) / Columns, 1f / Columns, 1f / Columns);
    }
}
