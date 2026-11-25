using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>The template materials of the scene, one per recipe. The builders fill it; views ask their recipe which one to copy.</summary>
    public sealed class FoundMaterials : MonoBehaviour
    {
        public Material Stone;
        /// <summary>The template of <see cref="ShellRecipe"/> (the saved LayeredLit with three layers).</summary>
        public Material Shell;
        /// <summary>The template of <see cref="RevealRecipe"/> (the saved LayeredLit with three layers, alpha test and double sides on).</summary>
        public Material Reveal;
        /// <summary>The template of <see cref="GlassRecipe"/> (the saved LayeredLit with two layers, Translucent, with the glass diffusion profile).</summary>
        public Material Glass;
        /// <summary>The licked pebble's sparks (plan 20): unlit, additive, a soft round glow. Null: no sparks.</summary>
        public Material Spark;
    }
}
