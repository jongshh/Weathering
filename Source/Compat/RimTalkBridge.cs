using System;
using System.Reflection;
using Verse;
using Weathering.Api;

namespace Weathering.Compat
{
    internal static class RimTalkBridge
    {
        private const string ModId = "cj.rimtalk";
        private const string Owner = "jongsh.weathering";

        internal static bool Wanted = true;

        internal static string State = "notasked";

        internal static void Register()
        {
            if (!Wanted)
            {
                State = "off";
                return;
            }
            if (!ModsConfig.IsActive(ModId))
            {
                State = "absent";
                return;
            }
            try
            {
                Type api = GenTypes.GetTypeInAnyAssembly("RimTalk.API.RimTalkPromptAPI");
                MethodInfo register = api != null ? api.GetMethod("RegisterPawnHook", BindingFlags.Public | BindingFlags.Static) : null;
                ParameterInfo[] wanted = register != null ? register.GetParameters() : null;
                if (wanted == null || wanted.Length != 5 || wanted[0].ParameterType != typeof(string) || !wanted[2].ParameterType.IsEnum
                    || wanted[3].ParameterType != typeof(Func<Pawn, string, string>) || wanted[4].ParameterType != typeof(int))
                {
                    State = "failed:api";
                    Log.Warning("[Weathering] RimTalk is active but its API for other mods was not found as expected. Rooms are not described to it.");
                    return;
                }
                object category = Surroundings(api.Assembly, wanted[1].ParameterType);
                if (category == null)
                {
                    State = "failed:category";
                    Log.Warning("[Weathering] RimTalk is active but the place for a pawn's surroundings was not found in its API. Rooms are not described to it.");
                    return;
                }
                object append = Enum.Parse(wanted[2].ParameterType, "Append");
                Func<Pawn, string, string> handler = Append;
                register.Invoke(null, new[] { Owner, category, append, handler, (object)0 });
                State = "registered";
            }
            catch (Exception e)
            {
                State = "failed:" + e.GetType().Name;
                Log.Warning("[Weathering] RimTalk is active but registering with it failed. Rooms are not described to it: " + e);
            }
        }

        private static object Surroundings(Assembly assembly, Type categoryType)
        {
            foreach (Type type in assembly.GetTypes())
            {
                if (type.Name != "Pawn" || type.DeclaringType == null || type.DeclaringType.Name != "ContextCategories") continue;
                const BindingFlags all = BindingFlags.Public | BindingFlags.Static;
                FieldInfo field = type.GetField("Surroundings", all);
                if (field != null && categoryType.IsAssignableFrom(field.FieldType)) return field.GetValue(null);
                PropertyInfo property = type.GetProperty("Surroundings", all);
                if (property != null && categoryType.IsAssignableFrom(property.PropertyType)) return property.GetValue(null, null);
            }
            return null;
        }

        private static bool failed;

        private const string Label = "Weathering: ";

        private static string Append(Pawn pawn, string text)
        {
            if (failed || !Wanted) return text;
            try
            {
                string ours = WeatheringApi.DescribeSurroundings(pawn);
                if (string.IsNullOrEmpty(ours)) return text;
                return string.IsNullOrEmpty(text) ? Label + ours : text + "\n" + Label + ours;
            }
            catch (Exception e)
            {
                failed = true;
                Log.Error("[Weathering] Describing a room to RimTalk failed and is switched off for this session: " + e);
                return text;
            }
        }

        internal static string Try(Pawn pawn, string text)
        {
            return Append(pawn, text);
        }
    }
}
