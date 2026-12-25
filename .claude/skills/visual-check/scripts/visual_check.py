"""Check a visual against the RAC look (Docs/Visual/visual_style.md).

Needs only Blender's Python: run with `blender -b -P visual_check.py -- <args>`,
or with plain `python visual_check.py <args>` where `pip install bpy` works.

  model  measure an FBX/GLB + its textures, render it beside the Player
  shot   measure an in-game screenshot, optionally beside a reference shot
"""
import argparse
import json
import math
import sys
from pathlib import Path

import bpy
import numpy as np
from mathutils import Vector

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[3]
STANDARDS = json.loads((HERE.parent / "standards.json").read_text(encoding="utf-8"))
SAMPLES = 200_000
RES = 900


# ---------- images ----------

def load_pixels(path):
    """Raw file values, top row first, RGBA 0..1 (sRGB files stay sRGB-encoded)."""
    img = bpy.data.images.load(str(path))
    img.colorspace_settings.name = "Non-Color"
    img.alpha_mode = "CHANNEL_PACKED"
    w, h = img.size
    if w == 0:
        raise SystemExit(f"Cannot read image (Git LFS pointer not pulled?): {path}")
    px = np.empty(w * h * 4, np.float32)
    img.pixels.foreach_get(px)
    bpy.data.images.remove(img)
    return px.reshape(h, w, 4)[::-1]


def save_pixels(rgb, path):
    h, w = rgb.shape[:2]
    img = bpy.data.images.new("sheet", w, h)
    img.colorspace_settings.name = "Non-Color"
    px = np.ones((h, w, 4), np.float32)
    px[..., :3] = rgb[::-1]
    img.pixels.foreach_set(px.ravel())
    img.filepath_raw = str(path)
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)


def luma(rgb):
    return rgb @ np.array([0.2126, 0.7152, 0.0722], np.float32)


def saturation(rgb):
    hi, lo = rgb.max(-1), rgb.min(-1)
    return np.where(hi > 1e-4, (hi - lo) / np.maximum(hi, 1e-4), 0)


def box_blur(a, r):
    for axis in (0, 1):
        n = a.shape[axis]
        c = np.cumsum(a, axis, dtype=np.float64)
        c = np.concatenate([np.zeros_like(np.take(c, [0], axis)), c], axis)
        i = np.arange(n)
        hi, lo = np.minimum(i + r + 1, n), np.maximum(i - r, 0)
        shape = [1, 1]
        shape[axis] = n
        a = (np.take(c, hi, axis) - np.take(c, lo, axis)) / (hi - lo).reshape(shape)
    return a.astype(np.float32)


def colour_stats(rgb):
    y, s = luma(rgb), saturation(rgb)
    vivid = (s > 0.6) & (rgb.max(-1) > 0.4)
    return {
        "luma_mean": y.mean(), "luma_p95": np.percentile(y, 95),
        "sat_mean": s.mean(), "vivid_pct": vivid.mean() * 100,
    }


# ---------- model ----------

def import_model(path):
    before = set(bpy.data.objects)
    if path.suffix.lower() == ".fbx":
        bpy.ops.import_scene.fbx(filepath=str(path), use_anim=False)
    elif path.suffix.lower() in (".glb", ".gltf"):
        bpy.ops.import_scene.gltf(filepath=str(path))
    else:
        raise SystemExit(f"Only .fbx, .glb, .gltf: {path}")
    objs = [o for o in bpy.data.objects if o not in before]
    meshes = [o for o in objs if o.type == "MESH" and o.data.polygons]
    if not meshes:
        raise SystemExit(f"No mesh in {path}")
    return objs, meshes


def world_bounds(meshes):
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    pts = []
    for o in meshes:
        ev = o.evaluated_get(dg)
        co = np.empty(len(ev.data.vertices) * 3, np.float32)
        ev.data.vertices.foreach_get("co", co)
        pts.append(co.reshape(-1, 3) @ np.array(ev.matrix_world.to_3x3()).T + np.array(ev.matrix_world.translation))
    pts = np.concatenate(pts)
    return pts.min(0), pts.max(0)


def fit(objs, meshes, height, yaw=-35):
    """Scale to height (m), turn 3/4 to the camera, stand on z=0 at the origin. Returns (root, size)."""
    root = bpy.data.objects.new("fit", None)
    bpy.context.scene.collection.objects.link(root)
    for o in objs:
        if o.parent is None:
            o.parent = root
    lo, hi = world_bounds(meshes)
    k = height / (hi[2] - lo[2])
    root.scale = (k, k, k)
    root.rotation_euler.z = math.radians(yaw)
    lo, hi = world_bounds(meshes)
    c = (lo + hi) / 2
    root.location = (-c[0], -c[1], -lo[2])
    return root, hi - lo


def tex_file(prefix, suffix):
    """prefix is a path without the _BaseColor.png part."""
    for ext in (".png", ".tga", ".jpg"):
        p = Path(f"{prefix}_{suffix}{ext}")
        if p.exists():
            return p
    return None


def pick_prefix(name, tex_args):
    """--tex Cloth=path/prefix matches a material/mesh name; --tex path/prefix is the default."""
    default = None
    for t in tex_args:
        key, sep, val = t.partition("=")
        if not sep:
            default = t
        elif key.lower() in name.lower():
            return val
    return default


def slots(meshes, tex_args):
    """Yield (object, slot index, name, texture prefix) for each used material slot."""
    for o in meshes:
        if not o.data.materials:
            o.data.materials.append(bpy.data.materials.new(o.name))
        for i, m in enumerate(o.data.materials):
            name = f"{o.name} {m.name if m else ''}"
            yield o, i, name, pick_prefix(name, tex_args)


def surface_uv(o, slot, n, rng):
    """UVs of n points spread evenly over the surface, so padding is never counted."""
    me = o.data
    me.calc_loop_triangles()
    if not me.uv_layers:
        raise SystemExit(f"{o.name} has no UV map")
    t = len(me.loop_triangles)
    loops = np.empty(t * 3, np.int32)
    area = np.empty(t, np.float32)
    mat = np.empty(t, np.int32)
    me.loop_triangles.foreach_get("loops", loops)
    me.loop_triangles.foreach_get("area", area)
    me.loop_triangles.foreach_get("material_index", mat)
    uv = np.empty(len(me.loops) * 2, np.float32)
    me.uv_layers.active.data.foreach_get("uv", uv)
    area = np.where(mat == slot, area, 0).astype(np.float64)
    if area.sum() == 0:
        return None, 0
    tri = uv.reshape(-1, 2)[loops.reshape(-1, 3)[rng.choice(t, n, p=area / area.sum())]]
    a, b = rng.random((2, n))
    flip = a + b > 1
    a, b = np.where(flip, 1 - a, a), np.where(flip, 1 - b, b)
    return tri[:, 0] + a[:, None] * (tri[:, 1] - tri[:, 0]) + b[:, None] * (tri[:, 2] - tri[:, 0]), area.sum()


def sample(px, uv):
    h, w = px.shape[:2]
    x = (uv[:, 0] % 1 * w).astype(int).clip(0, w - 1)
    y = ((1 - uv[:, 1] % 1) * h).astype(int).clip(0, h - 1)
    return px[y, x]


def measure_model(meshes, tex_args):
    rng = np.random.default_rng(0)
    tris = 0
    for o in meshes:
        o.data.calc_loop_triangles()
        tris += len(o.data.loop_triangles)
    parts, notes, sizes = [], [], []
    for o, i, name, prefix in slots(meshes, tex_args):
        uv, area = surface_uv(o, i, SAMPLES, rng)
        if uv is None:
            continue
        if prefix is None:
            raise SystemExit(f"No --tex for '{name}'")
        base = tex_file(prefix, "BaseColor")
        if base is None:
            raise SystemExit(f"Missing {prefix}_BaseColor")
        px = load_pixels(base)
        sizes.append(max(px.shape[:2]))
        y = luma(px[..., :3])
        r = max(1, px.shape[1] // 512)
        grain = np.abs(y - box_blur(y, r))
        c = sample(px, uv)
        keep = c[:, 3] > 0.5
        row = colour_stats(c[keep, :3])
        row["grain"] = sample(grain[..., None], uv)[keep, 0].mean() / max(row["luma_mean"], 1e-3)
        ms = tex_file(prefix, "MetallicSmoothness")
        if ms:
            m = sample(load_pixels(ms), uv)[keep]
            row["metallic_mean"], row["smooth_mean"] = m[:, 0].mean(), m[:, 3].mean()
            row["smooth_p95"] = np.percentile(m[:, 3], 95)
        else:
            notes.append(f"thiếu {Path(prefix).name}_MetallicSmoothness")
        if tex_file(prefix, "Normal") is None:
            notes.append(f"thiếu {Path(prefix).name}_Normal")
        parts.append((area, row))
    out = {"tris": tris, "texture_max": max(sizes)}
    for k in parts[0][1]:
        have = [(a, r[k]) for a, r in parts if k in r]
        out[k] = sum(a * v for a, v in have) / sum(a for a, _ in have)
    return {k: float(v) for k, v in out.items()}, notes


# ---------- render ----------

def make_material(prefix):
    m = bpy.data.materials.new("check")
    m.use_nodes = True
    nt = m.node_tree
    bsdf = nt.nodes["Principled BSDF"]

    def tex(suffix, space):
        p = tex_file(prefix, suffix)
        if p is None:
            return None
        n = nt.nodes.new("ShaderNodeTexImage")
        n.image = bpy.data.images.load(str(p), check_existing=True)
        n.image.colorspace_settings.name = space
        n.image.alpha_mode = "CHANNEL_PACKED"
        return n

    base = tex("BaseColor", "sRGB")
    nt.links.new(base.outputs[0], bsdf.inputs["Base Color"])
    nt.links.new(base.outputs[1], bsdf.inputs["Alpha"])
    if ms := tex("MetallicSmoothness", "Non-Color"):
        inv = nt.nodes.new("ShaderNodeInvert")
        nt.links.new(ms.outputs[1], inv.inputs[1])
        nt.links.new(inv.outputs[0], bsdf.inputs["Roughness"])
        nt.links.new(ms.outputs[0], bsdf.inputs["Metallic"])
    if nm := tex("Normal", "Non-Color"):
        n = nt.nodes.new("ShaderNodeNormalMap")
        nt.links.new(nm.outputs[0], n.inputs["Color"])
        nt.links.new(n.outputs[0], bsdf.inputs["Normal"])
    if em := tex("Emission", "sRGB"):
        nt.links.new(em.outputs[0], bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = 1.0
    return m


def dress(meshes, tex_args):
    made = {}
    for o, i, _, prefix in list(slots(meshes, tex_args)):
        if prefix is None:
            continue
        if prefix not in made:
            made[prefix] = make_material(prefix)
        o.material_slots[i].link = "DATA"
        o.data.materials[i] = made[prefix]


def set_light(look):
    """Rough Blender copy of a Unity look: sun + flat ambient. Fog and post are not copied."""
    sc = bpy.context.scene
    for o in [o for o in bpy.data.objects if o.type == "LIGHT"]:
        bpy.data.objects.remove(o)
    w = bpy.data.worlds.new("w")
    w.use_nodes = True
    sc.world = w
    bg = w.node_tree.nodes["Background"]
    bg.inputs[0].default_value = (*look["ambient"], 1)
    bg.inputs[1].default_value = 1.0
    d = bpy.data.lights.new("sun", "SUN")
    d.color, d.energy, d.angle = look["sun_color"], look["sun_energy"], 0.05
    sun = bpy.data.objects.new("sun", d)
    pitch, yaw = map(math.radians, look["sun_angle"])
    # Unity (x, y up, z north) -> Blender (x, y north, z up)
    direction = Vector((math.cos(pitch) * math.sin(yaw), math.cos(pitch) * math.cos(yaw), -math.sin(pitch)))
    sun.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    sc.collection.objects.link(sun)


def render(cam_pos, target, fov, path, res):
    sc = bpy.context.scene
    c = bpy.data.cameras.new("cam")
    c.sensor_fit = "VERTICAL"
    c.angle_y = math.radians(fov)
    cam = bpy.data.objects.new("cam", c)
    cam.location = cam_pos
    cam.rotation_euler = (Vector(target) - Vector(cam_pos)).to_track_quat("-Z", "Y").to_euler()
    sc.collection.objects.link(cam)
    sc.camera = cam
    sc.render.engine = "CYCLES"
    sc.cycles.samples = 24
    sc.cycles.use_denoising = False
    sc.view_settings.view_transform = "Standard"
    sc.render.resolution_x, sc.render.resolution_y = res
    sc.render.resolution_percentage = 100
    sc.render.filepath = str(path)
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam)
    return load_pixels(path)[..., :3]


def ground():
    bpy.ops.mesh.primitive_plane_add(size=80)
    m = bpy.data.materials.new("ground")
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (0.045, 0.042, 0.036, 1)
    b.inputs["Roughness"].default_value = 0.85
    bpy.context.object.data.materials.append(m)


# ---------- verdict ----------

def judge(stats, limits):
    rows, ok = [], True
    for key, lim in limits.items():
        if key not in stats:
            rows.append((key, "-", lim, "THIẾU"))
            ok = False
            continue
        v = stats[key]
        good = lim.get("min", -math.inf) <= v <= lim.get("max", math.inf)
        ok &= good
        bounded = "min" in lim or "max" in lim
        rows.append((key, v, lim, ("ĐẠT" if good else "LỆCH") if bounded else "tham khảo"))
    return rows, ok


def save_result(out, kind, stats, ok, inputs):
    """visual_record.py turns this into the record that GitHub checks."""
    data = {"kind": kind, "measured_ok": bool(ok), "stats": {k: round(v, 4) for k, v in stats.items()},
            "inputs": sorted({str(Path(p).resolve()) for p in inputs})}
    (out / "result.json").write_text(json.dumps(data, indent=1), encoding="utf-8")


def report(title, rows, ok, notes, path):
    fmt = lambda v: v if isinstance(v, str) else (f"{v:,.0f}" if abs(v) >= 100 else f"{v:.3g}")
    lines = [f"# {title}", "", "| Mục | Đo được | Ngưỡng | Kết quả |", "|---|---|---|---|"]
    for k, v, lim, res in rows:
        rng = f"{fmt(lim['min']) if 'min' in lim else ''}–{fmt(lim['max']) if 'max' in lim else ''}"
        lines.append(f"| {lim.get('label', k)} | {fmt(v)} | {rng} | {res} |")
    lines += [""] + [f"- Lưu ý: {n}" for n in notes]
    lines += ["", f"**Số đo: {'ĐẠT' if ok else 'CÓ MỤC LỆCH'}.** Số đạt chưa có nghĩa là đúng tone: phải nhìn ảnh."]
    text = "\n".join(lines) + "\n"
    path.write_text(text, encoding="utf-8")
    print(text)


def cmd_model(a, out):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    kind = STANDARDS["model_types"][a.type]
    objs, meshes = import_model(a.model)
    stats, notes = measure_model(meshes, a.tex)
    limits = {"tris": kind["tris"], "texture_max": kind["texture_max"], **STANDARDS["texture"]}
    rows, ok = judge(stats, limits)
    height = a.height or kind["height"]
    if not a.height:
        notes.append(f"chưa đưa --height, tạm dùng {height} m")
    textures = [tex_file(p, s) for _, _, _, p in slots(meshes, a.tex) if p
                for s in ("BaseColor", "Normal", "MetallicSmoothness", "Emission")]
    save_result(out, a.type, stats, ok, [a.model] + [p for p in textures if p])
    report(f"visual-check: {a.model.stem} ({a.type})", rows, ok, notes, out / "report.md")
    if a.no_render:
        return ok

    ref = STANDARDS["reference_model"]
    dress(meshes, a.tex)
    ref_path = REPO / ref["model"]
    panels = []
    root, size = fit(objs, meshes, height)
    total = size[0]
    if ref_path.exists() and ref_path.stat().st_size > 1000:
        robjs, rmeshes = import_model(ref_path)
        dress(rmeshes, [str(REPO / ref["texture_prefix"])])
        rroot, rsize = fit(robjs, rmeshes, ref["height"])
        total = rsize[0] + 0.5 + size[0]
        rroot.location.x += -total / 2 + rsize[0] / 2
        root.location.x += total / 2 - size[0] / 2
    else:
        print("! Không có model Player để so (chạy git lfs pull).")
    ground()
    top = max(height, ref["height"])
    mid = (0, 0, top * 0.45)
    looks = STANDARDS["looks"]

    def close(look, name):
        set_light(looks[look])
        half = max(top * 0.62, total * 0.58)
        d = half / math.tan(math.radians(15))
        return render((0, -d * 0.97, mid[2] + d * 0.25), mid, 30, out / name, (RES, RES))

    panels.append(close("neutral", "close_neutral.png"))
    panels.append(close(a.look, "close_look.png"))
    set_light(looks[a.look])
    cam = STANDARDS["game_camera"]
    panels.append(render((0, -cam["back"], cam["up"]), (0, 0, 0), cam["fov"], out / "game_camera.png", (RES, RES)))
    save_pixels(np.concatenate(panels, 1), out / "sheet.png")
    print(f"Ảnh so sánh: {out / 'sheet.png'}")
    return ok


def cmd_shot(a, out):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    px = load_pixels(a.image)[..., :3]
    stats = {k: float(v) for k, v in colour_stats(px.reshape(-1, 3)).items()}
    m = px.reshape(-1, 3).mean(0)
    stats["cool"] = float((m[2] - m[0]) / max(m.max(), 1e-3))
    notes = []
    if a.ref:
        ref = load_pixels(a.ref)[..., :3]
        rs = {k: float(v) for k, v in colour_stats(ref.reshape(-1, 3)).items()}
        rm = ref.reshape(-1, 3).mean(0)
        rs["cool"] = float((rm[2] - rm[0]) / max(rm.max(), 1e-3))
        tol = STANDARDS["shot_tolerance"]
        limits = {k: {"label": t["label"], "min": rs[k] - t["tol"], "max": rs[k] + t["tol"]} for k, t in tol.items()}
        h = min(px.shape[0], ref.shape[0], 1080)
        small = lambda p: p[np.linspace(0, p.shape[0] - 1, h).astype(int)][:, np.linspace(0, p.shape[1] - 1, p.shape[1] * h // p.shape[0]).astype(int)]
        save_pixels(np.concatenate([small(ref), np.ones((h, 12, 3), np.float32), small(px)], 1), out / "sheet.png")
        print(f"Ảnh so sánh (trái = chuẩn, phải = mới): {out / 'sheet.png'}")
        rows, ok = judge(stats, limits)
    else:
        notes.append("không có --ref nên chỉ in số, không chấm")
        rows, ok = [(k, v, {}, "") for k, v in stats.items()], True
    save_result(out, "shot", stats, ok, [])
    report(f"visual-check: {a.image.name}", rows, ok, notes, out / "report.md")
    return ok


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = p.add_subparsers(dest="cmd", required=True)
    m = sub.add_parser("model")
    m.add_argument("model", type=Path)
    m.add_argument("--tex", action="append", required=True, help="texture path without _BaseColor.png; or NAME=path per material")
    m.add_argument("--type", required=True, choices=STANDARDS["model_types"])
    m.add_argument("--height", type=float, help="height in game, metres")
    m.add_argument("--look", default=STANDARDS["default_look"], choices=STANDARDS["looks"])
    m.add_argument("--no-render", action="store_true")
    s = sub.add_parser("shot")
    s.add_argument("image", type=Path)
    s.add_argument("--ref", type=Path)
    for q in (m, s):
        q.add_argument("--out", type=Path, required=True)
    a = p.parse_args(argv)
    out = a.out.resolve()
    out.mkdir(parents=True, exist_ok=True)
    for old in ("sheet.png", "result.json", "report.md"):
        (out / old).unlink(missing_ok=True)
    ok = cmd_model(a, out) if a.cmd == "model" else cmd_shot(a, out)
    sys.exit(0 if ok else 1)


main()
