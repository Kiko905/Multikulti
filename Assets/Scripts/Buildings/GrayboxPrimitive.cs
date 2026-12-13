using UnityEngine;

namespace Multikulti.Buildings
{
    /// <summary>
    /// Creates graybox primitives that render in a player build too.
    ///
    /// In the Editor, GameObject.CreatePrimitive gives the URP default material (Lit). In a build that material is
    /// not included, because no asset refers to it, so the primitive gets Hidden/InternalErrorShader and the whole
    /// island renders pink. Create keeps the default material when its shader works and otherwise puts on one shared
    /// material with the URP Lit shader (always included in Project Settings > Graphics).
    /// </summary>
    public static class GrayboxPrimitive
    {
        const string LitShaderName = "Universal Render Pipeline/Lit";

        static Material s_Fallback;

        /// <summary>Same as GameObject.CreatePrimitive, with a material that renders in a build.</summary>
        public static GameObject Create(PrimitiveType type)
        {
            var primitive = GameObject.CreatePrimitive(type);
            var renderer = primitive.GetComponent<Renderer>();
            if (NeedsFallback(renderer.sharedMaterial))
            {
                var fallback = Fallback();
                if (fallback != null) renderer.sharedMaterial = fallback;
            }
            return primitive;
        }

        static bool NeedsFallback(Material material) =>
            material == null || material.shader == null || !material.shader.isSupported;

        static Material Fallback()
        {
            if (s_Fallback != null) return s_Fallback;
            var shader = Shader.Find(LitShaderName);
            if (shader == null)
            {
                Debug.LogError($"GrayboxPrimitive: shader '{LitShaderName}' is not in the build, primitives stay pink.");
                return null;
            }
            s_Fallback = new Material(shader) { name = "Graybox (URP Lit)" };
            return s_Fallback;
        }
    }
}
