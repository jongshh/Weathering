using System;
using System.Collections.Generic;
using System.Reflection;
using RimWorld;
using UnityEngine;
using Verse;

namespace Weathering.Sources
{
    internal struct TurretTopPlane
    {
        public Material material;
        public Vector3 at;
        public float angle;
        public float size;
    }

    internal static class TurretFacts
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private static readonly Dictionary<Type, bool> followed = new Dictionary<Type, bool>();

        internal static bool Followed(Type thingClass)
        {
            if (thingClass == null) return false;
            bool answer;
            if (followed.TryGetValue(thingClass, out answer)) return answer;
            try
            {
                answer = false;
                if (typeof(Building_TurretGun).IsAssignableFrom(thingClass))
                {
                    MethodInfo draw = DrawScan.Find(thingClass, "DrawAt", RealtimeFacts.DrawArgs);
                    for (int depth = 0; draw != null && depth <= 8; depth++)
                    {
                        Type by = draw.DeclaringType;
                        if (by == typeof(Building_TurretGun))
                        {
                            answer = true;
                            break;
                        }
                        Type up = DrawScan.BaseCalled(draw);
                        if (up == null) break;
                        draw = DrawScan.Find(up, "DrawAt", RealtimeFacts.DrawArgs);
                    }
                }
            }
            catch (Exception e)
            {
                answer = false;
                Log.ErrorOnce("[Weathering] Looking at how " + thingClass.FullName + " draws its top failed. The tops of such turrets get no weathering: " + e,
                    unchecked((int)0x57580340 ^ (thingClass.FullName ?? "").GetHashCode()));
            }
            followed[thingClass] = answer;
            return answer;
        }

        internal static bool Top(Building_TurretGun turret, out TurretTopPlane plane)
        {
            plane = default(TurretTopPlane);
            BuildingProperties props = turret.def.building;
            TurretTop top = turret.Top;
            if (props == null || top == null || !(props.turretTopDrawSize > 0f)) return false;
            Material material = turret.TurretTopMaterial;
            if (material == null) return false;

            Vector3 recoil = Vector3.zero;
            float recoilAngle = 0f;
            if (props.IsMortar && props.turretGunDef != null)
            {
                var launcher = turret.AttackVerb as Verb_LaunchProjectile;
                if (launcher != null) EquipmentUtility.Recoil(props.turretGunDef, launcher, out recoil, out recoilAngle, top.CurRotation);
            }
            Vector3 offset = new Vector3(props.turretTopOffset.x, 0f, props.turretTopOffset.y).RotatedBy(recoilAngle) + recoil;
            Verb verb = turret.CurrentEffectiveVerb;
            float? aim = verb != null ? verb.AimAngleOverride : null;

            plane.material = material;
            plane.size = props.turretTopDrawSize;
            plane.at = turret.DrawPos + Altitudes.AltIncVect + offset;
            plane.angle = TurretTop.ArtworkRotation + (aim.HasValue ? aim.Value : top.CurRotation);
            return true;
        }
    }
}
