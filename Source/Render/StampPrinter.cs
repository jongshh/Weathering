using UnityEngine;
using Verse;
using Weathering.Core;

namespace Weathering.Render
{
    internal static class StampPrinter
    {
        internal const string TexturePath = "Weathering/Stamps";

        internal const string FloorShaderDefName = "TransparentBelowSnow";

        private const float PlaneTilt = 0.01f;

        private static float[] ivyTint, mossTint;
        private static int ivyVersion = -1;
        private static float ivyWet = -1f, ivyWarm = -1f, ivyDry = -1f, ivyChill = -1f;

        internal static void Climate(float wetness, float warmth, float dryness, float chill)
        {
            if (ivyTint != null && ivyVersion == Tuning.Version && wetness == ivyWet && warmth == ivyWarm && dryness == ivyDry && chill == ivyChill) return;
            ivyVersion = Tuning.Version;
            ivyWet = wetness;
            ivyWarm = warmth;
            ivyDry = dryness;
            ivyChill = chill;
            ivyTint = ColourRule.Cold(ColourRule.Climate(Tuning.Current.stampIvyColor, wetness, warmth, dryness), chill);
            mossTint = ColourRule.Cold(Tuning.Current.stampMossColor, chill);
        }

        internal static float[] MossTint { get { return mossTint ?? Tuning.Current.stampMossColor; } }
        internal static float[] IvyTint { get { return ivyTint ?? Tuning.Current.stampIvyColor; } }

        private static Material material;
        private static Material overMaterial;
        private static Material floorMaterial;
        private static bool resolved;
        private static readonly Stamp[] buffer = new Stamp[StampPlan.Max];

        internal static Material Material
        {
            get
            {
                Resolve();
                return material;
            }
        }

        internal const int OverQueue = OverlayMaterials.PageQueue + 1;

        internal static Material OverMaterial
        {
            get
            {
                Resolve();
                return overMaterial;
            }
        }

        internal static Material FloorMaterial
        {
            get
            {
                Resolve();
                return floorMaterial;
            }
        }

        private static void Resolve()
        {
            if (resolved) return;
            resolved = true;
            Texture2D texture = ContentFinder<Texture2D>.Get(TexturePath, false);
            if (texture == null)
            {
                Log.Error("[Weathering] Texture " + TexturePath + " did not load. Nothing will be drawn.");
                return;
            }
            material = new Material(ShaderDatabase.Transparent);
            material.name = "Weathering_Stamps";
            material.mainTexture = texture;
            overMaterial = new Material(ShaderDatabase.Transparent);
            overMaterial.name = "Weathering_StampsOver";
            overMaterial.mainTexture = texture;
            overMaterial.renderQueue = OverQueue;

            ShaderDef below = DefDatabase<ShaderDef>.GetNamedSilentFail(FloorShaderDefName);
            Shader floorShader = below != null ? below.Shader : null;
            if (floorShader == null)
            {
                Log.Warning("[Weathering] ShaderDef " + FloorShaderDefName + " is missing. Floors get no weathering.");
                return;
            }
            floorMaterial = new Material(floorShader);
            floorMaterial.name = "Weathering_FloorStamps";
            floorMaterial.mainTexture = texture;
        }

        internal const int Marks = 1, Dust = 2, Ivy = 4, All = Marks | Dust | Ivy;

        internal static int Print(LayerSubMesh target, Building building, Amounts amounts, int sides, int parts = All)
        {
            if (sides == 0) return 0;
            bool marks = (parts & Marks) != 0;
            int count = StampPlan.Build(sides, marks ? amounts.moss / 255f : 0f, marks ? amounts.grime / 255f : 0f, marks ? amounts.rust / 255f : 0f,
                (parts & Dust) != 0 ? amounts.dust / 255f : 0f, (parts & Ivy) != 0 ? amounts.ivy / 255f : 0f, building.thingIDNumber, buffer);
            if (count == 0) return 0;
            float baseY = building.def.Altitude + OverlayMaterials.YOffset;
            Emit(target, building.Position, baseY, PlaneTilt, count, building.DrawColor);
            return count;
        }

        internal static int PrintCover(LayerSubMesh target, Building building, byte ivy)
        {
            if (OverlayMaterials.IsRimOnly(building.def)) return 0;
            int count = StampPlan.BuildCover(ivy / 255f, building.thingIDNumber, buffer);
            if (count == 0) return 0;
            float baseY = building.def.Altitude + OverlayMaterials.YOffset;
            Emit(target, building.Position, baseY, PlaneTilt, count, Color.white);
            return count;
        }

        internal static int PrintSoot(LayerSubMesh target, Building building, int side, byte soot)
        {
            int count = StampPlan.BuildSoot(side, soot / 255f, building.thingIDNumber, buffer);
            if (count == 0) return 0;
            float baseY = building.def.Altitude + OverlayMaterials.YOffset;
            Emit(target, building.Position, baseY, PlaneTilt, count, Color.white);
            return count;
        }

        internal static int PrintSkirt(LayerSubMesh target, Building building, Amounts amounts, int floorSides)
        {
            if (floorSides == 0) return 0;
            int quads = 0;
            float y = AltitudeLayer.Floor.AltitudeFor();
            IntVec3 cell = building.Position;
            Color wall = building.DrawColor;
            for (int side = 0; side < 4; side++)
            {
                if ((floorSides & (1 << side)) == 0) continue;
                int count = StampPlan.BuildSkirt(side, amounts.moss / 255f, amounts.grime / 255f, amounts.rust / 255f, amounts.dust / 255f, amounts.ivy / 255f, building.thingIDNumber, buffer);
                if (count == 0) continue;
                Emit(target, cell + GenAdj.CardinalDirections[side], y, 0f, count, wall);
                quads += count;
            }
            return quads;
        }

        internal static int PrintFloor(LayerSubMesh target, IntVec3 cell, Amounts amounts, int openSides, bool inside = true)
        {
            int count = StampPlan.BuildFloor(amounts.moss / 255f, amounts.grime / 255f, amounts.dust / 255f, amounts.ivy / 255f, openSides, FloorRule.CellSeed(cell.x, cell.z), buffer, inside);
            if (count == 0) return 0;
            Emit(target, cell, AltitudeLayer.Floor.AltitudeFor(), 0f, count, Color.white);
            return count;
        }

        private static readonly Mound[] mounds = new Mound[MoundPlan.Max];

        internal static int PrintMounds(LayerSubMesh target, Vector3 corner, Vector3 right, Vector3 up, byte[] profile, byte dust, int seed)
        {
            if (profile == null || dust == 0) return 0;
            float[] tint = Tuning.Current.stampDustColor;
            if (!(tint[3] > 0f)) return 0;
            float thick = Mathf.Min(1f, tint[3] * 1.5f);
            Vector3 origin, along, into;
            int side;
            float wide = right.magnitude, high = up.magnitude;
            if (!(wide > 0.05f) || !(high > 0.05f)) return 0;
            float byUp = up.z / high, byRight = right.z / wide;
            if (Mathf.Abs(byUp) >= Mathf.Abs(byRight))
            {
                along = right;
                if (byUp > 0f) { side = FootProfile.Bottom; origin = corner; into = up; }
                else { side = FootProfile.Top; origin = corner + up; into = -up; }
            }
            else
            {
                along = up;
                if (byRight > 0f) { side = FootProfile.Left; origin = corner; into = right; }
                else { side = FootProfile.Right; origin = corner + right; into = -right; }
            }
            float alongCells = along.magnitude, acrossCells = into.magnitude;
            int count = MoundPlan.Build(profile, side, alongCells, acrossCells, dust / 255f, seed, mounds);
            if (count == 0) return 0;
            Vector3 a = along / alongCells, n = into / acrossCells;
            Vector3 east = a.x >= 0f ? a : -a;
            float y = AltitudeLayer.Floor.AltitudeFor();
            AtlasLayout layout = StampPlan.Layout;
            for (int i = 0; i < count; i++)
            {
                Mound mound = mounds[i];
                Vector3 middle = origin + a * mound.along + n * mound.across;
                var color = new Color32(ToByte(tint[0] * mound.shade), ToByte(tint[1] * mound.shade), ToByte(tint[2] * mound.shade), ToByte(thick * mound.alpha));
                int first = target.verts.Count;
                for (int k = 0; k < 4; k++)
                {
                    float x = k >= 2 ? 1f : 0f;
                    float z = k == 1 || k == 2 ? 1f : 0f;
                    Vector3 at = middle + east * ((x * 2f - 1f) * mound.halfAlong) + n * ((z * 2f - 1f) * mound.halfAcross);
                    float u, v;
                    UvBake.TilePoint(layout, mound.tile, mound.flip ? 1f - x : x, z, out u, out v);
                    target.verts.Add(new Vector3(at.x, y, at.z));
                    target.uvs.Add(new Vector3(u, v, 0f));
                    target.colors.Add(color);
                }
                target.tris.Add(first);
                target.tris.Add(first + 1);
                target.tris.Add(first + 2);
                target.tris.Add(first);
                target.tris.Add(first + 2);
                target.tris.Add(first + 3);
            }
            return count;
        }

        private static void Emit(LayerSubMesh target, IntVec3 cell, float baseY, float tilt, int count, Color wall)
        {
            EmitAt(target, cell.x, cell.z, 1f, baseY, tilt, count, wall);
        }

        private static void EmitAt(LayerSubMesh target, float originX, float originZ, float size, float baseY, float tilt, int count, Color wall)
        {
            Tuning tuning = Tuning.Current;
            AtlasLayout layout = StampPlan.Layout;
            float blend = Mathf.Clamp01(tuning.rustBlend);
            for (int i = 0; i < count; i++)
            {
                Stamp stamp = buffer[i];
                float[] tint = stamp.channel == Channel.Moss ? (mossTint ?? tuning.stampMossColor)
                    : stamp.channel == Channel.Rust ? tuning.stampRustColor
                    : stamp.channel == Channel.Soot ? tuning.stampSootColor
                    : stamp.channel == Channel.Dust ? tuning.stampDustColor
                    : stamp.channel == Channel.Ivy ? (ivyTint ?? tuning.stampIvyColor) : tuning.stampGrimeColor;
                float mix = stamp.channel == Channel.Rust ? blend : 0f;
                var color = new Color32(
                    ToByte(Mathf.Lerp(tint[0], wall.r, mix) * stamp.shade),
                    ToByte(Mathf.Lerp(tint[1], wall.g, mix) * stamp.shade),
                    ToByte(Mathf.Lerp(tint[2], wall.b, mix) * stamp.shade),
                    ToByte(tint[3] * stamp.alpha));
                int tile = stamp.tile;
                float reach = StampPlan.Reaches(tile) ? StampPlan.IvyReach : 0f;
                int first = target.verts.Count;
                for (int k = 0; k < 4; k++)
                {
                    float x = k >= 2 ? 1f : 0f;
                    float z = k == 1 || k == 2 ? 1f : 0f;
                    float tu, tv, u, v;
                    StampPlan.CellToTile(stamp, x, z, out tu, out tv);
                    UvBake.TilePoint(layout, tile, tu, tv, out u, out v);
                    float wx = x > 0.5f ? 1f + reach : -reach;
                    float wz = z > 0.5f ? 1f + reach : -reach;
                    float y = reach > 0f ? baseY + tilt * (1f + 2f * reach) : baseY + tilt * wz;
                    target.verts.Add(new Vector3(originX + wx * size, y, originZ + wz * size));
                    target.uvs.Add(new Vector3(u, v, 0f));
                    target.colors.Add(color);
                }
                target.tris.Add(first);
                target.tris.Add(first + 1);
                target.tris.Add(first + 2);
                target.tris.Add(first);
                target.tris.Add(first + 2);
                target.tris.Add(first + 3);
            }
        }

        private static byte ToByte(float value)
        {
            return (byte)(Mathf.Clamp01(value) * 255f + 0.5f);
        }
    }
}
