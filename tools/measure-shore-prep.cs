var water = UnityEngine.Object.FindAnyObjectByType<UnityEngine.Rendering.HighDefinition.WaterSurface>();
water.scriptInteractions = true;
var d = UnityEngine.Object.FindAnyObjectByType<UnityEngine.Rendering.HighDefinition.WaterDeformer>();
return "deformation=" + water.deformation + " foam=" + water.foam + " deformer=" + (d != null ? d.type.ToString() + " amp=" + d.amplitude + " len=" + d.waveLength : "none") + " region=" + water.decalRegionSize;
