using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace Weathering.Api
{
    public enum WeatheringPicture
    {
        Auto,
        Plain,
        None,
    }

    public enum WeatheringMaterial
    {
        Auto,
        Other,
        Wood,
        Stone,
        RustingMetal,
        Metal,
        Fabric,
        Leather,
    }

    public sealed class WeatheringExtraPicture
    {
        public string texPath;
        public Vector2 drawSize = Vector2.one;
        public Vector3 offset;
    }

    public sealed class WeatheringExtension : DefModExtension
    {
        public bool exclude;
        public bool excludeByDefault;
        public float mossFactor = 1f;
        public float grimeFactor = 1f;
        public float sootFactor = 1f;
        public float rustFactor = 1f;
        public float dustFactor = 1f;
        public bool rustFromCost = true;
        public WeatheringPicture picture = WeatheringPicture.Auto;
        public Vector3 openShift;
        public List<WeatheringExtraPicture> extraPictures;

        public float stuffRustFactor = -1f;
        public WeatheringMaterial stuffKind = WeatheringMaterial.Auto;
        public float stuffMossFactor = 1f;
        public float stuffGrimeFactor = 1f;
        public float stuffDustFactor = 1f;
    }
}
