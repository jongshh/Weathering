using System;
using UnityEngine;
using Verse;

namespace Weathering.Sources
{
    internal static class PictureFacts
    {
        internal static string Identity(Texture2D picture, out string sourcePath)
        {
            sourcePath = null;
            if (picture == null) return null;
            try
            {
                Waylith.Rendering.Texture2D core = picture.CoreTexture;
                sourcePath = core != null ? core.SourcePath : null;
                return (picture.name ?? "") + "|" + picture.width + "|" + picture.height + "|" + picture.mipmapCount + "|" + picture.format
                    + "|" + (sourcePath ?? "") + "|" + RimWorld.VersionControl.CurrentVersionStringWithRev;
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Weathering] Could not tell what the picture " + picture.name + " is called. Its pixels are read every time the game is started: " + e,
                    unchecked((int)0x575D8000 ^ (picture.name ?? "").GetHashCode()));
                sourcePath = null;
                return null;
            }
        }
    }
}
