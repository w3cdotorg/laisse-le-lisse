var water = UnityEngine.Object.FindAnyObjectByType<UnityEngine.Rendering.HighDefinition.WaterSurface>();
var sb = new System.Text.StringBuilder();
float[] zs = { 1.3f, 2f, 3f, 4f, 5f, 6f, 7f, 8f, 10f };
sb.Append(water.simulationTime.ToString("F2"));
foreach (var z in zs)
{
    var p = new UnityEngine.Rendering.HighDefinition.WaterSearchParameters { startPositionWS = new UnityEngine.Vector3(0f, 0f, z), targetPositionWS = new UnityEngine.Vector3(0f, 0f, z), error = 0.01f, maxIterations = 8, includeDeformation = true };
    UnityEngine.Rendering.HighDefinition.WaterSearchResult r;
    bool ok = water.ProjectPointOnWaterSurface(p, out r);
    sb.Append("\t").Append(ok ? r.projectedPositionWS.y.ToString("F3") : "x");
}
return sb.ToString();
