using System;
using System.Collections.Generic;
using RimWorld;
using Verse;
using Weathering.Core;

namespace Weathering.Sources
{
    internal static class LooseFacts
    {
        internal enum Chunk : byte { None, Stone, Slag }

        internal static Func<Thing, int> PlacedTick;
        internal static Func<Thing, int> StrippedTick;
        internal static Action<Thing> NoteStripped;

        private static readonly Dictionary<ThingDef, Chunk> chunks = new Dictionary<ThingDef, Chunk>();

        internal static Chunk ChunkOf(ThingDef def)
        {
            Chunk answer;
            if (chunks.TryGetValue(def, out answer)) return answer;
            answer = Chunk.None;
            try
            {
                if (def.category == ThingCategory.Item && def.thingCategories != null && def.graphicData != null
                    && ThingCategoryDefOf.Chunks != null && def.IsWithinCategory(ThingCategoryDefOf.Chunks))
                    answer = ThingCategoryDefOf.StoneChunks != null && def.IsWithinCategory(ThingCategoryDefOf.StoneChunks) ? Chunk.Stone : Chunk.Slag;
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Weathering] Looking at whether " + def.defName + " is a chunk failed. It gets no weathering: " + e, 0x575C0000 + def.shortHash);
            }
            chunks[def] = answer;
            return answer;
        }

        internal static int PlacedOf(Thing chunk, MapFacts facts)
        {
            Func<Thing, int> placed = PlacedTick;
            int tick = placed != null ? placed(chunk) : chunk.spawnedTick;
            return facts.LooseWithMap(chunk, tick) ? -1 : tick;
        }

        internal static int PlacedOfCorpse(Thing corpse, MapFacts facts)
        {
            Func<Thing, int> stripped = StrippedTick;
            int tick = CleanLedger.Later(corpse.spawnedTick, stripped != null ? stripped(corpse) : -1);
            return facts.LooseWithMap(corpse, tick) ? -1 : tick;
        }
    }
}
