"""Packs an HDRP Lit mask map (R metallic, G ambient occlusion, B detail mask, A smoothness) from ambientCG maps.
Usage: python3 -I tools/pack_mask.py <roughness.jpg> <out.png> [ambientOcclusion.jpg]
Smoothness is 1 - roughness; metallic 0; detail mask 1; AO 1 when no AO map is given."""
import sys
from PIL import Image, ImageOps
rough = Image.open(sys.argv[1]).convert("L")
ao = Image.open(sys.argv[3]).convert("L").resize(rough.size) if len(sys.argv) > 3 else Image.new("L", rough.size, 255)
smooth = ImageOps.invert(rough)
Image.merge("RGBA", (Image.new("L", rough.size, 0), ao, Image.new("L", rough.size, 255), smooth)).save(sys.argv[2])
print("packed", sys.argv[2], rough.size)
