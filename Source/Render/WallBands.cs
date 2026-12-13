using System;
using System.IO;
using UnityEngine;
using Verse;
using Weathering.Core;

namespace Weathering.Render
{
    internal static class WallBands
    {
        private static Texture2D map;
        private static Material material;
        private static Texture2D sootMap;
        private static Material sootMaterial;
        private static bool failed;

        internal static bool FromDisk;
        internal static double PreparedMs;

        internal static Material Material { get { return material; } }

        internal static Material SootMaterial { get { return sootMaterial; } }

        internal static void Prepare()
        {
            if (material != null || failed) return;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                if (OverlayMaterials.OutlineShader == null)
                {
                    failed = true;
                    return;
                }
                ulong key = CacheKey.OfWallBands();
                string folder = MapCache.Folder;
                string path = folder != null ? Path.Combine(folder, CacheKey.FileName(key)) : null;
                MapImage image = null;
                Exception cacheError = null;
                FromDisk = path != null && CacheFile.TryRead(path, key, out image, out cacheError)
                    && image.Width == WallBandGenerator.Width && image.Height == WallBandGenerator.Height;
                if (!FromDisk)
                {
                    image = WallBandGenerator.Generate();
                    if (path != null)
                    {
                        try { CacheFile.Write(path, key, image); }
                        catch (Exception e) { cacheError = e; }
                    }
                }
                if (cacheError != null)
                    Log.WarningOnce("[Weathering] The disk cache of weathering maps could not be read or written. Maps are made again instead: " + cacheError,
                        unchecked((int)0x57580201));

                var texture = new Texture2D(image.Width, image.Height, TextureFormat.RGBA32, true, true);
                texture.name = "WeatheringMap_WallBands";
                texture.wrapMode = TextureWrapMode.Repeat;
                texture.SetPixels32(ToPixels(image.Rgba));
                byte[][] levels = MipLevels.Build(image.Rgba, image.Width, image.Height);
                if (texture.mipmapCount == levels.Length + 1)
                {
                    for (int i = 0; i < levels.Length; i++) texture.SetPixels32(ToPixels(levels[i]), i + 1);
                    texture.Apply(false, false);
                }
                else texture.Apply(true, false);
                Material made = OverlayMaterials.CreateOutline(texture, "WallBands", OverlayMaterials.PageQueue);
                if (made == null)
                {
                    UnityEngine.Object.Destroy(texture);
                    failed = true;
                    return;
                }
                MapImage soot = WallBandGenerator.SootImage();
                var sootTexture = new Texture2D(soot.Width, soot.Height, TextureFormat.RGBA32, true, false);
                sootTexture.name = "Weathering_WallSoot";
                sootTexture.wrapMode = TextureWrapMode.Repeat;
                sootTexture.SetPixels32(ToPixels(soot.Rgba));
                sootTexture.Apply(true, false);
                var sootMade = new Material(ShaderDatabase.Transparent);
                sootMade.name = "Weathering_WallSoot";
                sootMade.mainTexture = sootTexture;
                sootMap = sootTexture;
                sootMaterial = sootMade;
                map = texture;
                material = made;
            }
            catch (Exception e)
            {
                failed = true;
                Log.Error("[Weathering] Making the bands of the walls ready failed. Walls keep the marks they had: " + e);
            }
            finally
            {
                PreparedMs = clock.Elapsed.TotalMilliseconds;
            }
        }

        private static byte ToByte(float value)
        {
            return (byte)(value <= 0f ? 0 : value >= 1f ? 255 : (int)(value * 255f + 0.5f));
        }

        private static Color32[] ToPixels(byte[] rgba)
        {
            var pixels = new Color32[rgba.Length / 4];
            for (int i = 0; i < pixels.Length; i++)
            {
                int o = i * 4;
                pixels[i] = new Color32(rgba[o], rgba[o + 1], rgba[o + 2], rgba[o + 3]);
            }
            return pixels;
        }

        private const float PlaneTilt = 0.01f;
        private static readonly BandPiece[] pieces = new BandPiece[WallBandPlan.Pieces];
        private static readonly Color32[] colours = new Color32[WallBandPlan.Pieces];
        private static readonly float[] px = new float[4], pz = new float[4];

        private static bool sooting;

        internal static int PrintSoot(LayerSubMesh target, Building building, byte[] soot)
        {
            int sides = 0;
            for (int side = 0; side < 4; side++)
                if (soot[side] >= Channel.MinVisible) sides |= 1 << side;
            if (sides == 0 || WallBandPlan.Build(sides, 0, pieces) == 0) return 0;
            for (int o = 0; o < WallBandPlan.Pieces; o++)
            {
                int side = pieces[o].side;
                int first = o >> 1, second = (o & 1) == 0 ? (first + 1) & 3 : (first + 3) & 3;
                if (side < 0 || (side != first && side != second))
                {
                    pieces[o].side = -1;
                    continue;
                }
                float[] tint = Tuning.Current.stampSootColor;
                float strength = Math.Min(1f, soot[side] / 255f * 1.15f);
                colours[o] = new Color32(ToByte(tint[0]), ToByte(tint[1]), ToByte(tint[2]), ToByte(tint[3] * WallBandGenerator.SootOver * strength));
            }
            sooting = true;
            try { return Pieces(target, building); }
            finally { sooting = false; }
        }

        internal static int Print(LayerSubMesh target, Building building, int exposed, int openCorners, Amounts[] by)
        {
            if (WallBandPlan.Build(exposed, openCorners, pieces) == 0) return 0;
            int shown = 0;
            for (int o = 0; o < WallBandPlan.Pieces; o++)
            {
                BandPiece piece = pieces[o];
                if (piece.side < 0) continue;
                Amounts amounts = by[piece.source];
                bool marks = amounts.moss >= Channel.MinVisible || amounts.grime >= Channel.MinVisible || amounts.rust >= Channel.MinVisible;
                int first = o >> 1, second = (o & 1) == 0 ? (first + 1) & 3 : (first + 3) & 3;
                bool far = piece.side != first && piece.side != second;
                if (!marks || far)
                {
                    pieces[o].side = -1;
                    continue;
                }
                colours[o] = new Color32(amounts.moss, amounts.grime, amounts.rust, 0);
                shown++;
            }
            if (shown == 0) return 0;
            return Pieces(target, building);
        }

        internal static int PrintSlant(LayerSubMesh target, SlantEdge edge, float y, Amounts amounts)
        {
            if (amounts.moss < Channel.MinVisible && amounts.grime < Channel.MinVisible && amounts.rust < Channel.MinVisible) return 0;
            if (!(edge.depth > 0f)) return 0;
            float dx = edge.bx - edge.ax, dz = edge.bz - edge.az;
            float length = Mathf.Sqrt(dx * dx + dz * dz);
            if (!(length > 0.01f)) return 0;
            float ux = dx / length, uz = dz / length;
            int side = SlantRule.SideOf(edge.nx, edge.nz);
            int variant, shift;
            WallBandGenerator.Line(side, SlantRule.LineOf(edge), out variant, out shift);
            int row = WallBandGenerator.Row(side, variant);
            float start = edge.ax * ux + edge.az * uz + shift;
            start -= Mathf.Floor(start / WallBandGenerator.Cells) * WallBandGenerator.Cells;
            float vOut = WallBandGenerator.V(row, 0f) + OverlayMaterials.RimShift, vIn = WallBandGenerator.V(row, edge.depth) + OverlayMaterials.RimShift;
            var colour = new Color32(amounts.moss, amounts.grime, amounts.rust, 0);
            bool clockwise = ux * edge.nz - uz * edge.nx > 0f;
            float from = -edge.reachA, to = length + edge.reachB;
            int printed = 0;
            float ta = from;
            while (ta < to - 0.0005f && printed < 64)
            {
                float turn = (Mathf.Floor((start + ta) / WallBandGenerator.Cells + 0.00001f) + 1f) * WallBandGenerator.Cells - start;
                float tb = Mathf.Min(to, turn);
                if (tb - ta < 0.0005f)
                {
                    ta = tb;
                    continue;
                }
                float whole = Mathf.Floor((start + (ta + tb) * 0.5f) / WallBandGenerator.Cells) * WallBandGenerator.Cells;
                float outA = Mathf.Clamp(ta, 0f, length), outB = Mathf.Clamp(tb, 0f, length);
                int first = target.verts.Count;
                target.verts.Add(new Vector3(edge.ax + ux * outA, y, edge.az + uz * outA));
                target.verts.Add(new Vector3(edge.ax + ux * outB, y, edge.az + uz * outB));
                target.verts.Add(new Vector3(edge.ax + ux * tb - edge.nx * edge.depth, y, edge.az + uz * tb - edge.nz * edge.depth));
                target.verts.Add(new Vector3(edge.ax + ux * ta - edge.nx * edge.depth, y, edge.az + uz * ta - edge.nz * edge.depth));
                target.uvs.Add(new Vector3((start + outA - whole) / WallBandGenerator.Cells, vOut, 0f));
                target.uvs.Add(new Vector3((start + outB - whole) / WallBandGenerator.Cells, vOut, 0f));
                target.uvs.Add(new Vector3((start + tb - whole) / WallBandGenerator.Cells, vIn, 0f));
                target.uvs.Add(new Vector3((start + ta - whole) / WallBandGenerator.Cells, vIn, 0f));
                for (int k = 0; k < 4; k++) target.colors.Add(colour);
                target.tris.Add(first);
                target.tris.Add(clockwise ? first + 1 : first + 3);
                target.tris.Add(first + 2);
                target.tris.Add(first);
                target.tris.Add(first + 2);
                target.tris.Add(clockwise ? first + 3 : first + 1);
                printed++;
                ta = tb;
            }
            return printed;
        }

        private static int Pieces(LayerSubMesh target, Building building)
        {
            float push = sooting ? 0f : OverlayMaterials.RimShift;
            IntVec3 cell = building.Position;
            float baseY = building.def.Altitude + OverlayMaterials.YOffset;
            int quads = 0;
            bool whole = true;
            for (int c = 0; c < 4; c++)
                if (!Same(2 * c, 2 * ((c + 1) & 3) + 1)) whole = false;
            if (whole && Same(0, 2) && Same(2, 4) && Same(4, 6))
            {
                if (pieces[0].side >= 0) quads += Rect(target, cell, baseY, push, 0, 0f, 0f, 1f, 1f);
                return quads;
            }
            if (whole && Same(0, 6) && Same(2, 4))
            {
                if (pieces[0].side >= 0) quads += Rect(target, cell, baseY, push, 0, 0f, 0.5f, 1f, 1f);
                if (pieces[2].side >= 0) quads += Rect(target, cell, baseY, push, 2, 0f, 0f, 1f, 0.5f);
                return quads;
            }
            if (whole && Same(0, 2) && Same(4, 6))
            {
                if (pieces[0].side >= 0) quads += Rect(target, cell, baseY, push, 0, 0.5f, 0f, 1f, 1f);
                if (pieces[4].side >= 0) quads += Rect(target, cell, baseY, push, 4, 0f, 0f, 0.5f, 1f);
                return quads;
            }
            for (int c = 0; c < 4; c++)
            {
                int a = 2 * c, b = 2 * ((c + 1) & 3) + 1;
                float cx, cz;
                WallBandPlan.CornerPoint(c, out cx, out cz);
                if (Same(a, b))
                {
                    if (pieces[a].side >= 0) quads += Rect(target, cell, baseY, push, a, Math.Min(0.5f, cx), Math.Min(0.5f, cz), Math.Max(0.5f, cx), Math.Max(0.5f, cz));
                    continue;
                }
                if (pieces[a].side >= 0) quads += Triangle(target, cell, baseY, push, a, c, cx, cz);
                if (pieces[b].side >= 0) quads += Triangle(target, cell, baseY, push, b, (c + 1) & 3, cx, cz);
            }
            return quads;
        }

        private static bool Same(int a, int b)
        {
            if (pieces[a].side < 0 || pieces[b].side < 0) return pieces[a].side < 0 && pieces[b].side < 0;
            return pieces[a].side == pieces[b].side && pieces[a].source == pieces[b].source;
        }

        private static int Rect(LayerSubMesh target, IntVec3 cell, float baseY, float push, int o, float x0, float z0, float x1, float z1)
        {
            int side = pieces[o].side;
            float a0, d0, a1, d1;
            WallBandPlan.Coords(side, x0, z0, out a0, out d0);
            WallBandPlan.Coords(side, x1, z1, out a1, out d1);
            float least = Math.Min(d0, d1), most = Math.Max(d0, d1);
            const float reach = WallBandGenerator.Reach;
            if (least >= reach - 0.001f) return 0;
            if (most > reach + 0.001f)
            {
                switch (side)
                {
                    case 0: z0 = Math.Max(z0, 1f - reach); break;
                    case 2: z1 = Math.Min(z1, reach); break;
                    case 1: x0 = Math.Max(x0, 1f - reach); break;
                    default: x1 = Math.Min(x1, reach); break;
                }
            }
            Corners(x0, z0, x1, z1);
            return Emit(target, cell, baseY, push, o, 4);
        }

        private static int Triangle(LayerSubMesh target, IntVec3 cell, float baseY, float push, int o, int nearSide, float cx, float cz)
        {
            float mx, mz;
            WallBandPlan.SideMiddle(nearSide, out mx, out mz);
            px[0] = 0.5f; pz[0] = 0.5f;
            px[1] = mx; pz[1] = mz;
            px[2] = cx; pz[2] = cz;
            float turn = (px[1] - px[0]) * (pz[2] - pz[0]) - (pz[1] - pz[0]) * (px[2] - px[0]);
            if (turn > 0f)
            {
                px[1] = cx; pz[1] = cz;
                px[2] = mx; pz[2] = mz;
            }
            return Emit(target, cell, baseY, push, o, 3);
        }

        private static void Corners(float x0, float z0, float x1, float z1)
        {
            px[0] = x0; pz[0] = z0;
            px[1] = x0; pz[1] = z1;
            px[2] = x1; pz[2] = z1;
            px[3] = x1; pz[3] = z0;
        }

        private static int Emit(LayerSubMesh target, IntVec3 cell, float baseY, float push, int o, int points)
        {
            int side = pieces[o].side;
            bool alongX = WallBandPlan.AlongX(side);
            int variant, shift;
            WallBandGenerator.Line(side, alongX ? cell.z : cell.x, out variant, out shift);
            int row = WallBandGenerator.Row(side, variant);
            if (sooting) shift = (shift + 5 + 3 * side) & (WallBandGenerator.Cells - 1);
            int along = alongX ? cell.x : cell.z;
            Color32 colour = colours[o];
            int first = target.verts.Count;
            for (int k = 0; k < points; k++)
            {
                float within, depth;
                WallBandPlan.Coords(side, px[k], pz[k], out within, out depth);
                float u = WallBandGenerator.U(along, shift, within);
                float v = sooting ? WallBandGenerator.SootV(depth) : WallBandGenerator.V(row, depth);
                target.verts.Add(new Vector3(cell.x + px[k], baseY + PlaneTilt * pz[k], cell.z + pz[k]));
                target.uvs.Add(new Vector3(u, v + push, 0f));
                target.colors.Add(colour);
            }
            target.tris.Add(first);
            target.tris.Add(first + 1);
            target.tris.Add(first + 2);
            if (points == 4)
            {
                target.tris.Add(first);
                target.tris.Add(first + 2);
                target.tris.Add(first + 3);
            }
            return 1;
        }
    }
}
