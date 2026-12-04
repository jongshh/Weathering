using System;
using System.Reflection;
using UnityEngine;
using Verse;

namespace Weathering.Sources
{
    internal static class TextureFacts
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private static bool bound;
        private static Func<Waylith.Rendering.GpuTextureAllocation, bool> uploadLost;

        internal static bool OnGpu(Texture2D texture)
        {
            return texture != null && (object)texture.GpuTexture != null;
        }

        internal static bool TakesCopies(Texture2D texture)
        {
            if (texture == null) return false;
            if ((object)texture.GpuTexture != null) return true;
            Waylith.Rendering.Texture2D core = texture.CoreTexture;
            return (object)core != null && core.TryEnsureGpuAllocated();
        }

        internal static bool UploadLost(Texture2D texture)
        {
            if (texture == null) return false;
            Waylith.Rendering.GpuTextureAllocation gpu = texture.GpuTexture;
            if ((object)gpu == null) return false;
            if (!bound) Bind();
            return uploadLost != null && uploadLost(gpu);
        }

        private static void Bind()
        {
            bound = true;
            try
            {
                PropertyInfo lost = typeof(Waylith.Rendering.GpuTextureAllocation).GetProperty("UploadLost", Any);
                MethodInfo getter = lost != null ? lost.GetGetMethod(true) : null;
                if (getter != null && getter.ReturnType == typeof(bool))
                    uploadLost = (Func<Waylith.Rendering.GpuTextureAllocation, bool>)Delegate.CreateDelegate(typeof(Func<Waylith.Rendering.GpuTextureAllocation, bool>), getter);
                else
                    Log.ErrorOnce("[Weathering] GpuTextureAllocation.UploadLost was not found. A weathering map the engine fails to upload is not noticed and shows no weathering.", 0x57580601);
            }
            catch (Exception e)
            {
                uploadLost = null;
                Log.ErrorOnce("[Weathering] Reading whether the engine lost an upload failed. A weathering map the engine fails to upload is not noticed and shows no weathering: " + e, 0x57580602);
            }
        }
    }
}
