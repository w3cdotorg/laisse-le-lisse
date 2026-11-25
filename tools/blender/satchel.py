"""Builds the leather satchel for Laisse-le lisse (spec 5: "modelled in Blender by the builder").

Run headless:  blender -b --python tools/blender/satchel.py -- <out.fbx> [preview.png]
Metres, Blender axes (x right, y back, z up); the front of the bag is -y. Objects:
  Body  - soft leather bag 34 x 29 cm, 11.5 cm high, an open cavity lined with canvas (materials Leather, Lining),
          origin at the bag root (Unity's satchel root sits 5 cm above the sand), side D-rings in Brass.
  Flap  - the lid: from the hinge at the back-top edge over the opening, domed, folding down the front, a strap tab
          and a brass buckle; origin on the hinge line so Unity can swing it about its local x.
  Strap - the shoulder strap lying on the sand beside the bag.
UVs are box-projected in metres (the Unity material tiles them). Exported with axis_forward Z so Blender +y (the
back) lands on Unity +z, where SatchelView expects the hinge.
"""
import bpy, bmesh, math, sys
from mathutils import Vector, noise

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[0] if argv else "/tmp/satchel.fbx"
PREVIEW = argv[1] if len(argv) > 1 else None

W, D = 0.34, 0.29            # width (x), depth (y): the cavity (31.6 x 26.6 cm) holds three rows of 7.5 cm with a 9 cm pebble at each end (plan 13)
BOTTOM, RIM = -0.05, 0.065   # z of the base and of the opening's rim
WALL = 0.012                 # wall thickness at the rim
FLOOR = 0.043                # cavity floor: kept pebbles rest above it (SatchelView slots)
HINGE = Vector((0.0, D * 0.5 + 0.002, RIM + 0.003))

bpy.ops.wm.read_factory_settings(use_empty=True)

def material(name, colour):
    m = bpy.data.materials.new(name); m.diffuse_color = colour; return m

LEATHER = material("Leather", (0.42, 0.22, 0.11, 1)); LINING = material("Lining", (0.55, 0.48, 0.40, 1)); BRASS = material("Brass", (0.7, 0.55, 0.25, 1))

def box_uv(bm):
    uv = bm.loops.layers.uv.get("UVMap") or bm.loops.layers.uv.new("UVMap")   # the primitives' name, so joined parts keep their UVs
    for f in bm.faces:
        n = f.normal; ax = max(range(3), key=lambda i: abs(n[i]))
        for l in f.loops:
            co = l.vert.co
            l[uv].uv = (co.y, co.z) if ax == 0 else ((co.x, co.z) if ax == 1 else (co.x, co.y))

def to_object(name, bm, mats):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    for m in mats: me.materials.append(m)
    ob = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(ob)
    for p in me.polygons: p.use_smooth = True
    return ob

# --- Body -------------------------------------------------------------------------------------------------
bm = bmesh.new()
bmesh.ops.create_cube(bm, size=1.0)
for v in bm.verts:
    v.co.x *= W; v.co.y *= D; v.co.z = BOTTOM if v.co.z < 0 else RIM
bm.normal_update()
top = [f for f in bm.faces if f.normal.z > 0.9][0]
ins = bmesh.ops.inset_individual(bm, faces=[top], thickness=WALL, depth=0.0)
ext = bmesh.ops.extrude_discrete_faces(bm, faces=[top])
inner = ext["faces"][0]
for v in inner.verts: v.co.z = FLOOR
bm.normal_update()
# cavity faces (floor and inner walls) are the lining
for f in bm.faces:
    c = f.calc_center_median()
    if abs(c.x) < W * 0.5 - WALL * 0.5 and abs(c.y) < D * 0.5 - WALL * 0.5 and c.z > FLOOR - 1e-4 and f.normal.z < 0.99 or (f is inner):
        f.material_index = 1
bm.faces.ensure_lookup_table()
outer_edges = [e for e in bm.edges if all(abs(v.co.x) > W * 0.5 - 1e-4 or abs(v.co.y) > D * 0.5 - 1e-4 for v in e.verts)
               and not (all(v.co.z > RIM - 1e-4 for v in e.verts) and any(abs(v.co.x) < W * 0.5 - 1e-4 and abs(v.co.y) < D * 0.5 - 1e-4 for v in e.verts))]
bmesh.ops.bevel(bm, geom=outer_edges, offset=0.018, segments=4, profile=0.5, affect='EDGES', clamp_overlap=True)
bmesh.ops.subdivide_edges(bm, edges=[e for e in bm.edges if e.calc_length() > 0.04], cuts=2, use_grid_fill=True)
# soft, worn leather: the sides belly out a little, the whole skin wanders by a few millimetres
for v in bm.verts:
    if v.co.z < FLOOR - 0.002 or abs(v.co.x) > W * 0.5 - WALL + 1e-4 or abs(v.co.y) > D * 0.5 - WALL + 1e-4:   # the inner walls stay put
        h = (v.co.z - BOTTOM) / (RIM - BOTTOM)
        belly = 0.008 * math.sin(math.pi * max(0.0, min(1.0, h)))
        dirxy = Vector((v.co.x, v.co.y, 0.0))
        if dirxy.length > 1e-6: v.co += dirxy.normalized() * belly
        v.co += Vector((noise.noise(v.co * 18.0), noise.noise(v.co * 18.0 + Vector((5, 0, 0))), noise.noise(v.co * 18.0 + Vector((0, 9, 0))) * 0.5)) * 0.0025
bm.normal_update()
box_uv(bm)
body = to_object("Body", bm, [LEATHER, LINING])

# side D-rings (brass), part of Body
for sx in (-1, 1):
    bpy.ops.mesh.primitive_torus_add(major_radius=0.014, minor_radius=0.0028, major_segments=24, minor_segments=8,
                                     location=(sx * (W * 0.5 + 0.009), 0.0, RIM - 0.012), rotation=(0, math.pi / 2, 0))
    ring = bpy.context.active_object; ring.data.materials.append(BRASS); ring.name = "Ring"
bpy.ops.object.select_all(action='DESELECT')
for o in bpy.data.objects:
    if o.name.startswith("Ring"): o.select_set(True)
body.select_set(True); bpy.context.view_layer.objects.active = body
bpy.ops.object.join()

# --- Flap -----------------------------------------------------------------------------------------------------
# A profile in the y-z plane from the hinge over the opening (domed) and down the front, swept across x with rounded
# front corners; built around the hinge, then the origin is put on the hinge line.
prof = []
N1, N2, N3 = 18, 6, 8
for i in range(N1 + 1):                      # over the top, back to front, a gentle dome
    t = i / N1
    y = HINGE.y - t * (D + 0.006)
    z = HINGE.z + 0.010 * math.sin(math.pi * t) + 0.002
    prof.append((y, z))
yf, zf = prof[-1]
for i in range(1, N2 + 1):                   # the rolled front edge
    a = (i / N2) * (math.pi / 2)
    prof.append((yf - 0.012 * math.sin(a), zf - 0.012 * (1 - math.cos(a))))
yd, zd = prof[-1]
for i in range(1, N3 + 1):                   # down the front
    t = i / N3
    prof.append((yd + 0.004 * t, zd - 0.072 * t))
L = len(prof)
NX = 24
half = (W + 0.012) * 0.5
R = 0.035                                    # corner radius at the free edge
seglen = [0.0]
for i in range(1, L): seglen.append(seglen[-1] + math.dist(prof[i], prof[i - 1]))
total = seglen[-1]
bm = bmesh.new()
grid = []
for i, (y, z) in enumerate(prof):
    remain = total - seglen[i]
    w = half if remain >= R else half - R + math.sqrt(max(0.0, R * R - (R - remain) ** 2))
    row = []
    for j in range(NX + 1):
        x = -w + 2 * w * j / NX
        row.append(bm.verts.new((x, y, z)))
    grid.append(row)
for i in range(L - 1):
    for j in range(NX):
        bm.faces.new((grid[i][j], grid[i][j + 1], grid[i + 1][j + 1], grid[i + 1][j]))
bm.normal_update()
for f in bm.faces:
    if f.normal.z < 0 and f.calc_center_median().z > RIM - 0.01: f.normal_flip()
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
ret = bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=0.0045)
for v in bm.verts:
    v.co += Vector((noise.noise(v.co * 22.0), noise.noise(v.co * 22.0 + Vector((3, 0, 0))), noise.noise(v.co * 22.0 + Vector((0, 7, 0))))) * 0.0012
bm.normal_update()
box_uv(bm)
flap = to_object("Flap", bm, [LEATHER, BRASS])

# strap tab hanging from the flap's front edge, and its buckle
ytab = yd + 0.004 - 0.003
bpy.ops.mesh.primitive_cube_add(size=1, location=(0, ytab, zd - 0.072 - 0.022))
tab = bpy.context.active_object; tab.scale = (0.03, 0.004, 0.05); bpy.ops.object.transform_apply(scale=True)
tab.data.materials.append(LEATHER)
bpy.ops.mesh.primitive_torus_add(major_radius=0.012, minor_radius=0.0025, major_segments=24, minor_segments=8,
                                 location=(0, ytab - 0.004, zd - 0.072 - 0.034), rotation=(math.pi / 2, 0, 0))
buckle = bpy.context.active_object; buckle.data.materials.append(BRASS)
for o in (tab, buckle):
    me = o.data; bm2 = bmesh.new(); bm2.from_mesh(me); box_uv(bm2); bm2.to_mesh(me); bm2.free()
bpy.ops.object.select_all(action='DESELECT')
tab.select_set(True); buckle.select_set(True); flap.select_set(True); bpy.context.view_layer.objects.active = flap
bpy.ops.object.join()
# origin on the hinge line
bpy.context.scene.cursor.location = HINGE
bpy.ops.object.origin_set(type='ORIGIN_CURSOR')

# --- Strap ----------------------------------------------------------------------------------------------------
cu = bpy.data.curves.new("StrapCurve", 'CURVE'); cu.dimensions = '3D'
sp = cu.splines.new('BEZIER')
# behind the bag (+y, away from the player), flat on the sand, a loose loop
SB = (D - 0.22) * 0.5                        # the loop lies behind the back wall, which moved back with D
pts = [(-W * 0.5 - 0.012, 0.0, RIM - 0.026), (-W * 0.5 - 0.05, 0.05 + SB, BOTTOM + 0.003), (-W * 0.5 - 0.02, 0.19 + SB * 2, BOTTOM + 0.002),
       (0.03, 0.25 + SB * 2, BOTTOM + 0.002), (W * 0.5 + 0.06, 0.17 + SB * 2, BOTTOM + 0.002), (W * 0.5 + 0.045, 0.05 + SB, BOTTOM + 0.003),
       (W * 0.5 + 0.012, 0.0, RIM - 0.026)]
sp.bezier_points.add(len(pts) - 1)
for bp, p in zip(sp.bezier_points, pts):
    bp.co = p; bp.handle_left_type = bp.handle_right_type = 'AUTO'
prof_cu = bpy.data.curves.new("StrapProfile", 'CURVE'); ps = prof_cu.splines.new('POLY'); ps.points.add(3)
for p, (x, y) in zip(ps.points, [(-0.015, -0.0015), (0.015, -0.0015), (0.015, 0.0015), (-0.015, 0.0015)]): p.co = (x, y, 0, 1)
ps.use_cyclic_u = True
prof_ob = bpy.data.objects.new("StrapProfile", prof_cu); bpy.context.collection.objects.link(prof_ob)
cu.bevel_mode = 'OBJECT'; cu.bevel_object = prof_ob; cu.resolution_u = 16
strap = bpy.data.objects.new("Strap", cu); bpy.context.collection.objects.link(strap)
bpy.ops.object.select_all(action='DESELECT'); strap.select_set(True); bpy.context.view_layer.objects.active = strap
bpy.ops.object.convert(target='MESH')
strap = bpy.context.active_object; strap.name = "Strap"
strap.data.materials.clear(); strap.data.materials.append(LEATHER)
for p in strap.data.polygons: p.use_smooth = False   # a flat leather band, not a tube
me = strap.data; bm2 = bmesh.new(); bm2.from_mesh(me); box_uv(bm2); bm2.to_mesh(me); bm2.free()
bpy.data.objects.remove(prof_ob)

# --- Export ---------------------------------------------------------------------------------------------------
bpy.ops.object.select_all(action='DESELECT')
for o in (body, flap, strap): o.select_set(True)
bpy.ops.export_scene.fbx(filepath=OUT, use_selection=True, object_types={'MESH'}, apply_scale_options='FBX_SCALE_UNITS',
                         axis_forward='Z', axis_up='Y', use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False,
                         bake_space_transform=True)
# What the Unity scene builder reads (BeachSceneBuilder.BuildSatchel): next to the FBX, Unity axes, metres, relative to the
# satchel root (the Blender origin, nothing offset). The export maps Blender (x, y, z) to Unity (x, z, y): Blender +y (back)
# is Unity +z, Blender z (up) is Unity y. So the hinge is (0, HINGE.z, HINGE.y) and the cavity floor height is FLOOR.
import json, os
with open(os.path.join(os.path.dirname(os.path.abspath(OUT)), "Satchel.json"), "w") as fh:
    json.dump({"hinge": [round(HINGE.x, 4), round(HINGE.z, 4), round(HINGE.y, 4)], "floor": round(FLOOR, 4)}, fh)
print("exported", OUT, [(o.name, len(o.data.vertices)) for o in (body, flap, strap)])

if PREVIEW:
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_WORKBENCH'
    scene.display.shading.light = 'STUDIO'; scene.display.shading.color_type = 'MATERIAL'
    scene.render.resolution_x, scene.render.resolution_y = 1000, 700
    cam_data = bpy.data.cameras.new("Cam"); cam = bpy.data.objects.new("Cam", cam_data); bpy.context.collection.objects.link(cam)
    cam.location = (0.32, -0.55, 0.38); cam.rotation_euler = (math.radians(58), 0, math.radians(30)); cam_data.lens = 35
    scene.camera = cam
    scene.render.filepath = PREVIEW
    bpy.ops.render.render(write_still=True)
    print("preview", PREVIEW)
