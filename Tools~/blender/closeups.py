# Close-up previews of finished .glb assets (no export). Blender 5.1:
#   blender --background --factory-startup --python Tools~/blender/closeups.py -- [filter]
# Writes Docs/previews/closeup_<name>.png. Perspective camera, EEVEE, nearest textures.
import bpy, sys, os, math
from mathutils import Vector

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
MOD = os.path.join(ROOT, 'Assets', '_Project', 'Art', 'Models')
PREV = os.path.join(ROOT, 'Docs', 'previews')
ARGS = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []

# name: (file, [(label, target_fn, cam_offset_fn, lens)], bg, sun_energy)
def bbox(objs):
    mn = Vector((1e9,) * 3); mx = Vector((-1e9,) * 3)
    for o in objs:
        if o.type != 'MESH': continue
        for c in o.bound_box:
            w = o.matrix_world @ Vector(c); mn = Vector(map(min, mn, w)); mx = Vector(map(max, mx, w))
    return mn, mx

def setup(bg, sun_e):
    scn = bpy.context.scene
    scn.render.engine = 'BLENDER_EEVEE'
    try: scn.eevee.taa_render_samples = 4
    except Exception: pass
    scn.view_settings.view_transform = 'Standard'
    scn.render.resolution_x = 400; scn.render.resolution_y = 300
    if scn.world is None: scn.world = bpy.data.worlds.new('W')
    scn.world.use_nodes = True
    b = scn.world.node_tree.nodes.get('Background'); b.inputs[0].default_value = bg; b.inputs[1].default_value = 1.0
    sd = bpy.data.lights.new('sun', 'SUN'); sd.energy = sun_e; s = bpy.data.objects.new('sun', sd); scn.collection.objects.link(s)
    s.rotation_euler = (math.radians(50), 0, math.radians(30))
    for m in bpy.data.materials:
        if m.node_tree:
            for n in m.node_tree.nodes:
                if n.type == 'TEX_IMAGE': n.interpolation = 'Closest'
    cd = bpy.data.cameras.new('cam'); cam = bpy.data.objects.new('cam', cd); scn.collection.objects.link(cam); scn.camera = cam
    return scn, cam

def shoot(scn, cam, loc, tgt, lens, path):
    cam.data.lens = lens; cam.data.clip_start = 0.01; cam.data.clip_end = 500
    cam.location = loc; cam.rotation_euler = (tgt - loc).to_track_quat('-Z', 'Y').to_euler()
    scn.render.filepath = path; bpy.ops.render.render(write_still=True)

def stitch(paths, out):
    imgs = [bpy.data.images.load(p) for p in paths]
    W, H = imgs[0].size; n = len(imgs); sheet = bpy.data.images.new('sheet', W * n, H)
    px = [0.0] * (W * n * H * 4)
    for k, im in enumerate(imgs):
        src = list(im.pixels)
        for y in range(H):
            o0 = (y * W * n + k * W) * 4; px[o0:o0 + W * 4] = src[y * W * 4:(y + 1) * W * 4]
    sheet.pixels = px; sheet.filepath_raw = out; sheet.file_format = 'PNG'; sheet.save()
    for p in paths: os.remove(p)

def node_pos(name):
    o = bpy.data.objects.get(name)
    return o.matrix_world.translation.copy() if o else None

def job(name, rel, views, bg=(0.36, 0.34, 0.48, 1), sun=2.2):
    if ARGS and not any(a in name for a in ARGS): return
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=os.path.join(MOD, rel))
    objs = list(bpy.data.objects)
    mn, mx = bbox(objs); ctr = (mn + mx) / 2
    print('[closeup]', name, 'bbox', tuple(round(v, 2) for v in mn), tuple(round(v, 2) for v in mx),
          'nodes:', sorted(o.name for o in objs if o.type == 'EMPTY')[:40])
    scn, cam = setup(bg, sun)
    paths = []
    for i, v in enumerate(views):
        loc, tgt, lens = v(ctr, mn, mx)
        p = os.path.join(PREV, '_c_%s_%d.png' % (name, i)); shoot(scn, cam, loc, tgt, lens, p); paths.append(p)
    stitch(paths, os.path.join(PREV, 'closeup_%s.png' % name))

# Blender after glTF import: Z up, glTF +Z (front) = Blender -Y, glTF +X = Blender +X.
def hands_views():
    def at(side, off, lens):
        def f(c, mn, mx):
            h = node_pos('dancer_hand' + side) or c
            sy = 1 if h.y > 0 else -1
            return h + Vector((off[0], off[1] * sy, off[2])), h + Vector((0, 0, -0.03)), lens
        return f
    return [at('L', (0.42, 0.30, 0.22), 40), at('R', (0.42, 0.30, 0.22), 40), at('L', (-0.35, -0.10, 0.30), 32)]

def velas_views():
    def tq(c, mn, mx):
        r = max(mx.x - mn.x, mx.y - mn.y) / 2
        return c + Vector((0, -r * 1.6, r * 0.9)), Vector((c.x, c.y, mn.z)), 35
    def top(c, mn, mx):
        r = max(mx.x - mn.x, mx.y - mn.y) / 2
        return c + Vector((0.001, -0.001, r * 2.6)), Vector((c.x, c.y, mn.z)), 35
    def low(c, mn, mx):
        r = max(mx.x - mn.x, mx.y - mn.y) / 2
        return c + Vector((0, -r * 0.55, 0.35)), c + Vector((0, r * 0.3, 0.15)), 24
    return [tq, top, low]

def largo_views():
    def title(c, mn, mx):
        p = node_pos('camera_titulo'); t = node_pos('logo')
        if p is None: p = Vector((0, -14, 1.7))
        if t is None: t = Vector((0, 6, 6))
        return p, Vector((t.x, t.y, t.z * 0.55)), 28
    def wide(c, mn, mx):
        return c + Vector((9, -22, 7)), c, 30
    return [title, wide]

def church_views():
    def front(c, mn, mx):
        return Vector((c.x, mn.y - 14, 1.6)), Vector((c.x, c.y, (mx.z) * 0.5)), 30
    return [front]

def estandarte_views():
    def front(c, mn, mx):
        return Vector((c.x + 0.6, c.y - 3.2, mx.z * 0.62)), Vector((c.x, c.y, mx.z * 0.62)), 35
    return [front]

job('boi_maos', 'Characters/boi.glb', hands_views())
job('roda_velas', 'Env/env_roda_velas.glb', velas_views(), bg=(0.10, 0.09, 0.18, 1), sun=0.8)
job('largo_titulo', 'Env/env_largo_titulo.glb', largo_views(), bg=(0.42, 0.28, 0.38, 1), sun=1.6)
job('igreja_hero', 'Env/env_igreja_hero.glb', church_views(), bg=(0.42, 0.28, 0.38, 1), sun=1.6)
job('estandarte', 'Env/env_estandarte.glb', estandarte_views())
