using System;
using System.Collections.Generic;
using System.IO;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Weathering.Core;
using Weathering.Render;
using Weathering.Upkeep;

namespace Weathering.Host
{
    internal static class Notices
    {
        private const float Wait = 1.5f;

        private static WeatheringMod mod;
        private static WeatheringSettings settings;
        private static bool update;
        private static float since = -1f;

        internal static bool UpdateDue
        {
            get { return update; }
        }

        internal static bool Begin(WeatheringMod owner, WeatheringSettings held, ModContentPack content)
        {
            mod = owner;
            settings = held;
            bool file = File.Exists(SettingsPath(content));
            bool cache = MapCache.Folder != null && Directory.Exists(MapCache.Folder);
            bool before = NoticeRule.PlayedBefore(file, cache);
            if (before && !held.read) held.AsBefore();
            bool writes = NoticeRule.Writes(file, held.read, held.generation);
            held.generation = Math.Max(held.generation, NoticeRule.Generation);
            held.noticeSeen = NoticeRule.SeenAtStart(before, held.noticeSeen);
            update = NoticeRule.Due(held.noticeSeen) && (!file || held.read);
            return writes;
        }

        private static string SettingsPath(ModContentPack content)
        {
            return Path.Combine(GenFilePaths.ConfigFolderPath, GenText.SanitizeFilename(string.Format("Mod_{0}_{1}.xml", content.FolderName, typeof(WeatheringMod).Name)));
        }

        internal static void Frame()
        {
            GameComponent_WeatheringUpkeep game = GameComponent_WeatheringUpkeep.Now;
            bool first = game != null && game.FirstTime;
            if (!update && !first)
            {
                since = -1f;
                return;
            }
            if (Current.ProgramState != ProgramState.Playing || LongEventHandler.AnyEventNowOrWaiting || WorldRendererUtility.WorldSelected || Find.WindowStack.WindowsForcePause)
            {
                since = -1f;
                return;
            }
            float now = Time.realtimeSinceStartup;
            if (since < 0f) since = now;
            if (now - since < Wait) return;
            since = -1f;
            if (first)
            {
                game.FirstTime = false;
                if (AskStart()) return;
            }
            if (update) Open();
        }

        internal static void Open()
        {
            update = false;
            Find.WindowStack.TryRemove(typeof(NoticeWindow), false);
            Find.WindowStack.Add(new NoticeWindow(mod, settings));
            Seen();
        }

        internal static void Seen()
        {
            settings.noticeSeen = Math.Max(settings.noticeSeen, NoticeRule.Now);
            mod.WriteSettings();
        }

        internal static bool AskStart()
        {
            if (!NoticeRule.AsksStart(true, Find.TickManager.TicksGame, OwnsBuildings())) return false;
            Find.WindowStack.Add(new Dialog_MessageBox("WX_StartText".Translate(), "WX_StartNow".Translate(), StartNow, "WX_StartBuilt".Translate(), null, "WX_StartTitle".Translate()));
            return true;
        }

        private static bool OwnsBuildings()
        {
            List<Map> maps = Find.Maps;
            for (int i = 0; i < maps.Count; i++)
                if (maps[i].listerBuildings.allBuildingsColonist.Count > 0) return true;
            return false;
        }

        internal static void StartNow()
        {
            int count = 0;
            List<Map> maps = Find.Maps;
            for (int i = 0; i < maps.Count; i++)
            {
                try
                {
                    MapComponent_WeatheringUpkeep record = MapComponent_WeatheringUpkeep.For(maps[i]);
                    if (record != null) count += record.ResetAll(true);
                }
                catch (Exception e)
                {
                    Log.Error("[Weathering] Having the buildings of a map count from now failed: " + e);
                }
            }
            Messages.Message("WX_StartDone".Translate(count.ToString()), MessageTypeDefOf.TaskCompletion, false);
        }
    }
}
