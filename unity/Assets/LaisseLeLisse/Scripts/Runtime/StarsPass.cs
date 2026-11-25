using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace LaisseLeLisse
{
    /// <summary>
    /// Draws the star dome (plan 25b). Injected at <c>AfterOpaqueAndSky</c>, which HDRP runs after its sky and BEFORE its cloud layer:
    /// the stars are behind la grève's cirrus, in front of the air, and the depth test leaves them only where the sky shows.
    /// </summary>
    [System.Serializable]
    public class StarsPass : CustomPass
    {
        public StarDome Dome;

        protected override void Execute(CustomPassContext ctx)
        {
            if (Dome == null || !Dome.Visible) return;
            var mesh = Dome.Mesh;
            var material = Dome.Live;
            if (mesh == null || material == null) return;
            ctx.cmd.DrawMesh(mesh, Matrix4x4.identity, material, 0, 0);
        }
    }
}
