"""Renders the app icon's pebble (tools/icon/make_icon.py composites it): a dark slate pebble crossed by a white quartz
vein, a Breton "wishing stone", backlit by a low sun behind it. Transparent background, no ground: the icon shows it
as an emblem in front of the sunset, not as a stone lying on the beach.

Run headless:  blender -b --python tools/icon/pebble.py -- <out.png> [size]
"""
import bpy, math, sys
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[0] if argv else "/tmp/pebble.png"
SIZE = int(argv[1]) if len(argv) > 1 else 1600

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.engine = 'CYCLES'
prefs = bpy.context.preferences.addons['cycles'].preferences
try:
    prefs.compute_device_type = 'METAL'; prefs.get_devices()
    for d in prefs.devices: d.use = True
    scene.cycles.device = 'GPU'
except Exception:
    pass
scene.cycles.samples = 256
scene.cycles.use_denoising = True
scene.render.resolution_x = scene.render.resolution_y = SIZE
scene.render.film_transparent = True
scene.view_settings.view_transform = 'AgX'
scene.view_settings.look = 'AgX - Medium High Contrast'

# The pebble: a flattened, slightly egg-shaped ellipsoid with a gentle wobble.
bpy.ops.mesh.primitive_uv_sphere_add(segments=128, ring_count=64, radius=1.0)
peb = bpy.context.active_object; peb.name = "Pebble"
for v in peb.data.vertices:
    p = v.co
    egg = 1.0 + 0.10 * p.x                       # a little fuller on one end
    p.x *= 1.30 * egg; p.y *= 0.95; p.z *= 0.58
    p.z += 0.04 * p.x * p.x                     # a shallow saddle, like a worn stone
bpy.ops.object.shade_smooth()
sub = peb.modifiers.new("Smooth", 'SUBSURF'); sub.levels = 1; sub.render_levels = 2
peb.location = (0, 0, 0.58 * 0.97)
peb.rotation_euler = (math.radians(6), math.radians(-7), math.radians(-12))     # a slight tip and roll: alive, still calm

mat = bpy.data.materials.new("Slate"); mat.use_nodes = True
nt = mat.node_tree; n = nt.nodes; l = nt.links
for node in list(n): n.remove(node)
out = n.new("ShaderNodeOutputMaterial")
bsdf = n.new("ShaderNodeBsdfPrincipled")
bsdf.inputs["Roughness"].default_value = 0.32       # polished, a soft sheen
bsdf.inputs["Coat Weight"].default_value = 0.18; bsdf.inputs["Coat Roughness"].default_value = 0.3
tex = n.new("ShaderNodeTexCoord")
# speckled slate: two greys broken by fine noise
noise = n.new("ShaderNodeTexNoise"); noise.inputs["Scale"].default_value = 14.0; noise.inputs["Detail"].default_value = 8.0
ramp = n.new("ShaderNodeValToRGB")
ramp.color_ramp.elements[0].position = 0.35; ramp.color_ramp.elements[0].color = (0.055, 0.065, 0.075, 1)
ramp.color_ramp.elements[1].position = 0.75; ramp.color_ramp.elements[1].color = (0.16, 0.17, 0.18, 1)
l.new(tex.outputs["Object"], noise.inputs["Vector"]); l.new(noise.outputs["Fac"], ramp.inputs["Fac"])
# the quartz vein: a slanted band through the stone, |dot(p, n)| < w, with a soft, slightly wavy edge
sep = n.new("ShaderNodeSeparateXYZ"); l.new(tex.outputs["Object"], sep.inputs["Vector"])
dot = n.new("ShaderNodeVectorMath"); dot.operation = 'DOT_PRODUCT'
dot.inputs[1].default_value = Vector((0.80, 0.0, 0.60)).normalized()
l.new(tex.outputs["Object"], dot.inputs[0])
wob = n.new("ShaderNodeTexNoise"); wob.inputs["Scale"].default_value = 3.0
wmul = n.new("ShaderNodeMath"); wmul.operation = 'MULTIPLY'; wmul.inputs[1].default_value = 0.07
l.new(tex.outputs["Object"], wob.inputs["Vector"]); l.new(wob.outputs["Fac"], wmul.inputs[0])
add = n.new("ShaderNodeMath"); add.operation = 'ADD'; l.new(dot.outputs["Value"], add.inputs[0]); l.new(wmul.outputs["Value"], add.inputs[1])
off = n.new("ShaderNodeMath"); off.operation = 'SUBTRACT'; off.inputs[1].default_value = 0.08 + 0.035
l.new(add.outputs["Value"], off.inputs[0])
absn = n.new("ShaderNodeMath"); absn.operation = 'ABSOLUTE'; l.new(off.outputs["Value"], absn.inputs[0])
band = n.new("ShaderNodeMapRange"); band.inputs["From Min"].default_value = 0.075; band.inputs["From Max"].default_value = 0.06
l.new(absn.outputs["Value"], band.inputs["Value"])
mix = n.new("ShaderNodeMix"); mix.data_type = 'RGBA'
mix.inputs["B"].default_value = (0.86, 0.84, 0.79, 1)   # quartz, warm white
l.new(band.outputs["Result"], mix.inputs["Factor"]); l.new(ramp.outputs["Color"], mix.inputs["A"])
l.new(mix.outputs["Result"], bsdf.inputs["Base Color"])
l.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
peb.data.materials.append(mat)

# light: the sun sits right behind the stone in the icon, so a warm rim from behind and above; a soft warm key from
# the front left so the slate and its vein read; a faint cool fill from the right for the dark side
sun = bpy.data.lights.new("Sun", 'SUN'); sun.energy = 6.0; sun.color = (1.0, 0.66, 0.36); sun.angle = math.radians(4)
so = bpy.data.objects.new("Sun", sun); bpy.context.collection.objects.link(so)
so.rotation_euler = (math.radians(-62), 0, 0)                   # from behind (+y), 28 deg above: a rim along the top edge
key = bpy.data.lights.new("Key", 'AREA'); key.energy = 380; key.size = 9; key.color = (1.0, 0.82, 0.66)
ko = bpy.data.objects.new("Key", key); bpy.context.collection.objects.link(ko)
ko.location = (-3.5, -6.0, 4.0); ko.rotation_euler = Vector((3.5, 6.0, -3.6)).to_track_quat('-Z', 'Y').to_euler()
fill = bpy.data.lights.new("Fill", 'AREA'); fill.energy = 120; fill.size = 6; fill.color = (0.72, 0.74, 0.95)
fo = bpy.data.objects.new("Fill", fill); bpy.context.collection.objects.link(fo)
fo.location = (5.0, -4.0, 1.0); fo.rotation_euler = Vector((-5.0, 4.0, -0.4)).to_track_quat('-Z', 'Y').to_euler()
world = bpy.data.worlds.new("World"); scene.world = world; world.use_nodes = True
world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.42, 0.30, 0.30, 1)
world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.45

cam_data = bpy.data.cameras.new("Cam"); cam_data.lens = 85
cam = bpy.data.objects.new("Cam", cam_data); bpy.context.collection.objects.link(cam)
cam.location = (0.0, -10.0, 3.6 + 0.56)                         # 20 deg above: the top face and its vein still show
direction = Vector((0, 0, 0.56)) - cam.location
cam.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()
scene.camera = cam

scene.render.filepath = OUT
scene.render.image_settings.file_format = 'PNG'; scene.render.image_settings.color_mode = 'RGBA'
bpy.ops.render.render(write_still=True)
print("pebble", OUT)
