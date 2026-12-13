using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace Weathering.Sources
{
    internal static class UseFacts
    {
        internal static List<Building> Forced = null;

        internal static void InUse(Map map, List<Building> into)
        {
            List<Building> forced = Forced;
            if (forced != null)
            {
                for (int i = 0; i < forced.Count; i++)
                    if (forced[i] != null && forced[i].Spawned && forced[i].Map == map) into.Add(forced[i]);
                return;
            }
            Faction player = Faction.OfPlayerSilentFail;
            if (player == null || map == null || map.mapPawns == null) return;
            List<Pawn> pawns = map.mapPawns.SpawnedPawnsInFaction(player);
            for (int i = 0; i < pawns.Count; i++)
            {
                Building bench = BenchOf(pawns[i]);
                if (bench != null && !into.Contains(bench)) into.Add(bench);
            }
        }

        internal static Building BenchOf(Pawn pawn)
        {
            if (pawn == null || !pawn.Spawned || pawn.RaceProps == null || !pawn.RaceProps.Humanlike) return null;
            Job job = pawn.CurJob;
            if (job == null || job.bill == null || job.bill.billStack == null) return null;
            var bench = job.bill.billStack.billGiver as Building_WorkTable;
            if (bench == null || !bench.Spawned || bench.Map != pawn.Map) return null;
            Faction owner = bench.Faction;
            if (owner == null || !owner.IsPlayer) return null;
            IntVec3 at = pawn.Position;
            if (bench.def.hasInteractionCell) return at == bench.InteractionCell ? bench : null;
            return at.AdjacentTo8WayOrInside(bench) ? bench : null;
        }
    }
}
