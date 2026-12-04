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

        private static Material material;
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

        internal static int Print(LayerSubMesh target, Building building, Amounts amounts, int sides)
        {
            if (sides == 0) return 0;
            int count = StampPlan.Build(sides, amounts.moss / 255f, amounts.grime / 255f, amounts.rust / 255f, amounts.dust / 255f, building.thingIDNumber, buffer);
            if (count == 0) return 0;
            float baseY = building.def.Altitude + OverlayMaterials.YOffset;
            Emit(target, building.Position, baseY, PlaneTilt, count, building.DrawColor);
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
                int count = StampPlan.BuildSkirt(side, amounts.moss / 255f, amounts.grime / 255f, amounts.rust / 255f, amounts.dust / 255f, building.thingIDNumber, buffer);
                if (count == 0) continue;
                Emit(target, cell + GenAdj.CardinalDirections[side], y, 0f, count, wall);
                quads += count;
            }
            return quads;
        }

        internal static int PrintFloor(LayerSubMesh target, IntVec3 cell, Amounts amounts, int openSides)
        {
            int count = StampPlan.BuildFloor(amounts.moss / 255f, amounts.grime / 255f, amounts.dust / 255f, openSides, FloorRule.CellSeed(cell.x, cell.z), buffer);
            if (count == 0) return 0;
            Emit(target, cell, AltitudeLayer.Floor.AltitudeFor(), 0f, count, Color.white);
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
                float[] tint = stamp.channel == Channel.Moss ? tuning.stampMossColor
                    : stamp.channel == Channel.Rust ? tuning.stampRustColor
                    : stamp.channel == Channel.Soot ? tuning.stampSootColor
                    : stamp.channel == Channel.Dust ? tuning.stampDustColor : tuning.stampGrimeColor;
                float mix = stamp.channel == Channel.Rust ? blend : 0f;
                var color = new Color32(
                    ToByte(Mathf.Lerp(tint[0], wall.r, mix) * stamp.shade),
                    ToByte(Mathf.Lerp(tint[1], wall.g, mix) * stamp.shade),
                    ToByte(Mathf.Lerp(tint[2], wall.b, mix) * stamp.shade),
                    ToByte(tint[3] * stamp.alpha));
                int first = target.verts.Count;
                for (int k = 0; k < 4; k++)
                {
                    float x = k >= 2 ? 1f : 0f;
                    float z = k == 1 || k == 2 ? 1f : 0f;
                    float tu, tv, u, v;
                    StampPlan.CellToTile(stamp, x, z, out tu, out tv);
                    UvBake.TilePoint(layout, stamp.tile, tu, tv, out u, out v);
                    target.verts.Add(new Vector3(originX + x * size, baseY + tilt * z, originZ + z * size));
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
