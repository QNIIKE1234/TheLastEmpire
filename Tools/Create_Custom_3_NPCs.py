import sys
import os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import bpy
import bmesh
import math
import numpy as np
from mathutils import Vector, Euler
import ChibiAnimeKit as kit

import shutil
import time

NPC_OUT_DIR = os.path.join(kit.OUT_DIR, "NPCs")
TMP_OUT_DIR = os.path.join(os.path.dirname(os.path.abspath(__file__)), "_tmp_npc_export")
os.makedirs(NPC_OUT_DIR, exist_ok=True)
os.makedirs(TMP_OUT_DIR, exist_ok=True)
os.makedirs(kit.TEX_DIR, exist_ok=True)


def _copy_with_retry(src, dst, retries=12, delay=0.5):
    for attempt in range(retries):
        try:
            shutil.copy2(src, dst)
            return
        except OSError as e:
            if attempt == retries - 1:
                raise
            print(f"[Retry {attempt + 1}/{retries}] Waiting to overwrite {os.path.basename(dst)}: {e}")
            time.sleep(delay)


def export_npc_with_kit(scene, head_obj, body_obj, base_name):
    """Exports to a staging folder outside Assets first, then copies cleanly into Assets/GeneratedModels/NPCs/ (avoids Unity file-lock collisions)."""
    orig_out = kit.OUT_DIR
    kit.OUT_DIR = TMP_OUT_DIR
    try:
        kit.build_rig_animate_and_export(scene, head_obj, body_obj, base_name)
    finally:
        kit.OUT_DIR = orig_out

    for suffix in ("_Rigged.fbx", "_Source.blend", "_Preview.png", "_Preview_Back.png", "_Preview_Top.png", "_Preview_Side.png"):
        src = os.path.join(TMP_OUT_DIR, f"{base_name}{suffix}")
        dst = os.path.join(NPC_OUT_DIR, f"{base_name}{suffix}")
        if os.path.exists(src):
            _copy_with_retry(src, dst)


def create_flat_blunt_bob_strand(
    name,
    points_widths,
    mat,
    segments=16,
    substeps=4,
    v_start=0.06,
    v_end=0.96,
    radial_center=Vector((0.0, 0.036, 1.69)),
):
    """
    PunkGirl-style crown-rooted ribbon hair lock, flattened into a sleek anime ribbon
    with a crisp straight square-cut blunt bottom edge (no pointy cone tip, no bulging tubes!).
    """
    dense_pts = []
    K = len(points_widths)
    for i in range(K - 1):
        p0, w0, t0, r0 = points_widths[max(0, i - 1)]
        p1, w1, t1, r1 = points_widths[i]
        p2, w2, t2, r2 = points_widths[i + 1]
        p3, w3, t3, r3 = points_widths[min(K - 1, i + 2)]
        steps = substeps if i < K - 2 else substeps + 1
        for s in range(steps):
            u = s / substeps
            u2 = u * u
            u3 = u2 * u
            pt = 0.5 * (
                (2.0 * p1)
                + (-p0 + p2) * u
                + (2.0 * p0 - 5.0 * p1 + 4.0 * p2 - p3) * u2
                + (-p0 + 3.0 * p1 - 3.0 * p2 + p3) * u3
            )
            wu = w1 + (w2 - w1) * u
            tv = t1 + (t2 - t1) * u
            rr = r1 + (r2 - r1) * u
            dense_pts.append((pt, wu, tv, rr))

    # Append crisp micro-beveled blunt square-cut lip at the bottom end!
    last_pt, last_w, last_t, last_r = dense_pts[-1]
    end_tan = (last_pt - dense_pts[-2][0]).normalized()
    dense_pts.append((last_pt + end_tan * 0.0055, last_w * 0.96, last_t * 0.45, last_r))

    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    N = segments
    vert_rings = []
    ring_vs = []
    total_rings = len(dense_pts)

    for idx, (pt, wu, tv, roll_rad) in enumerate(dense_pts):
        if idx < total_rings - 1:
            tangent = (dense_pts[idx + 1][0] - pt).normalized()
        else:
            tangent = (pt - dense_pts[idx - 1][0]).normalized()
        radial = pt - radial_center
        radial = radial - tangent * radial.dot(tangent)
        if radial.length < 1e-5:
            radial = Vector((0.0, -1.0, 0.0))
        else:
            radial.normalize()
        side_vec = tangent.cross(radial).normalized()
        ca, sa = math.cos(roll_rad), math.sin(roll_rad)
        u_dir = side_vec * ca + radial * sa
        v_dir = -side_vec * sa + radial * ca

        ring = []
        for i in range(N):
            ang = (2.0 * math.pi * i) / N
            cu = math.cos(ang)
            sv = math.sin(ang)
            # Sleek flattened superellipse cross-section (flat smooth outer face, crisp subtle rounded edges!)
            p_se = 3.0
            r_se = (abs(cu) ** p_se + abs(sv) ** p_se) ** (-1.0 / p_se)
            u_loc = cu * r_se * wu
            v_loc = sv * r_se * tv + (1.0 - cu * cu) * 0.12 * tv
            ring.append(bm.verts.new(pt + u_dir * u_loc + v_dir * v_loc))
        vert_rings.append(ring)
        frac = idx / max(1, total_rings - 1)
        ring_vs.append(v_start + (v_end - v_start) * frac)

    for r_idx in range(len(vert_rings) - 1):
        r0 = vert_rings[r_idx]
        r1 = vert_rings[r_idx + 1]
        v0 = ring_vs[r_idx]
        v1 = ring_vs[r_idx + 1]
        for i in range(N):
            ni = (i + 1) % N
            u0 = 0.08 + 0.84 * (0.5 + 0.5 * math.cos(2.0 * math.pi * i / N))
            u1 = 0.08 + 0.84 * (0.5 + 0.5 * math.cos(2.0 * math.pi * ni / N))
            f = bm.faces.new((r0[i], r0[ni], r1[ni], r1[i]))
            for lp, uv in zip(f.loops, ((u0, v0), (u1, v0), (u1, v1), (u0, v1))):
                lp[uv_layer].uv = uv

    # Root cap (buried smoothly at top crown)
    r_start = vert_rings[0]
    c_start = bm.verts.new(sum((v.co for v in r_start), Vector((0, 0, 0))) / N)
    for i in range(N):
        f = bm.faces.new((r_start[(i + 1) % N], r_start[i], c_start))
        for lp in f.loops:
            lp[uv_layer].uv = (0.5, v_start)

    # Crisp flat rectangular blunt end cap (horizontal quads across width — NO pointy cone tip!)
    r_end = vert_rings[-1]
    half_n = N // 2
    f_r = bm.faces.new((r_end[0], r_end[1], r_end[N - 1]))
    for lp in f_r.loops:
        lp[uv_layer].uv = (0.5, v_end)
    for k in range(1, half_n - 1):
        f_q = bm.faces.new((r_end[k], r_end[k + 1], r_end[N - 1 - k], r_end[N - k]))
        for lp in f_q.loops:
            lp[uv_layer].uv = (0.5, v_end)
    f_l = bm.faces.new((r_end[half_n - 1], r_end[half_n], r_end[half_n + 1]))
    for lp in f_l.loops:
        lp[uv_layer].uv = (0.5, v_end)

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    m = bpy.data.meshes.new(name)
    bm.to_mesh(m)
    bm.free()
    o = bpy.data.objects.new(name, m)
    bpy.context.collection.objects.link(o)
    o.data.materials.append(mat)
    for poly in o.data.polygons:
        poly.use_smooth = True
    return o


def create_sculpted_anime_bob(
    prefix,
    hz,
    mat_hair,
    bottom_z,
    bang_bottom_z,
    c_curl_in=0.042,
    flare_mid=0.040,
    flute_amp=0.0075,
    hem_var=0.012,
    cheek_lock_z=None,
):
    """
    PunkGirl-style crown-rooted overlapping hair ribbons, flattened into sleek flat panels
    with crisp straight square-cut blunt ends across bangs, temples, sides, and back!
    Zero bald temple gaps, zero floating forehead worms!
    """
    parts = []
    y_c = 0.036
    rad_c = Vector((0.0, y_c, hz))

    # 1. Inner dark crown dome shell tucked safely beneath the flat overlapping ribbons
    parts.append(
        kit.create_hair_crown_shell(
            hz, mat_hair,
            rx_base=0.402, ry_base=0.406, rz_base=0.392,
            cutout_z=0.42, y_shift=0.044, z_shift=0.024,
        )
    )

    # 2. Five Wide Overlapping Flat Blunt Bangs (rooted seamlessly at top crown -> crisp straight cut across brow!)
    bang_specs = [
        # (bx0, bx1, bx2, bx3, y2, y3, w_mid, w_end, z_off)
        ( 0.000,  0.000,  0.000,  0.000, -0.372, -0.378, 0.072, 0.066,  0.000),
        (-0.022, -0.095, -0.115, -0.118, -0.358, -0.366, 0.070, 0.064,  0.000),
        ( 0.022,  0.095,  0.115,  0.118, -0.358, -0.366, 0.070, 0.064,  0.000),
        (-0.050, -0.185, -0.228, -0.232, -0.315, -0.326, 0.072, 0.066, -0.004),
        ( 0.050,  0.185,  0.228,  0.232, -0.315, -0.326, 0.072, 0.066, -0.004),
    ]
    for idx, (bx0, bx1, bx2, bx3, y2, y3, wm, we, z_off) in enumerate(bang_specs):
        bz = bang_bottom_z + z_off
        strand = [
            (Vector((bx0,  0.00,  hz + 0.418)), 0.028, 0.009, 0.0),
            (Vector((bx1, -0.22,  hz + 0.348)), wm * 0.96, 0.015, 0.0),
            (Vector((bx2,  y2,    hz + 0.212)), wm,        0.015, 0.0),
            (Vector((bx3,  y3,    bz + 0.045)), wm * 0.96, 0.013, 0.0),
            (Vector((bx3,  y3 + 0.006, bz)),    we,        0.009, 0.0),
        ]
        parts.append(
            create_flat_blunt_bob_strand(
                f"{prefix}_FlatBang_{idx}", strand, mat_hair,
                v_start=0.06, v_end=0.92, radial_center=rad_c,
            )
        )

    # 3. Seamless Overlapping Flat Temple / Hime-Cut & Side Curtains (ZERO temple gap, crisp square-cut bob hem!)
    curl_x = c_curl_in * 0.55
    for side in (-1.0, 1.0):
        # 3A. Temple Hime-Cut Lock (overlaps outer bangs AND cheek curtain completely -> zero gap!)
        temple_z = bottom_z + 0.025
        temple_lock = [
            (Vector((side * 0.080,  0.010, hz + 0.410)), 0.032, 0.010, 0.0),
            (Vector((side * 0.260, -0.155, hz + 0.295)), 0.080, 0.016, 0.0),
            (Vector((side * 0.348, -0.235, hz + 0.110)), 0.084, 0.016, 0.0),
            (Vector((side * 0.365, -0.225, hz - 0.125)), 0.082, 0.014, 0.0),
            (Vector((side * (0.352 - curl_x * 0.6), -0.212, temple_z)), 0.076, 0.010, 0.0),
        ]
        parts.append(
            create_flat_blunt_bob_strand(
                f"{prefix}_TempleHime_{int(side)}", temple_lock, mat_hair,
                v_start=0.06, v_end=0.96, radial_center=rad_c,
            )
        )

        # 3B. Front-Cheek Side Curtain
        cheek_curtain = [
            (Vector((side * 0.105,  0.020, hz + 0.408)), 0.036, 0.010, 0.0),
            (Vector((side * 0.325, -0.075, hz + 0.275)), 0.096, 0.017, 0.0),
            (Vector((side * 0.412, -0.115, hz + 0.065)), 0.102, 0.017, 0.0),
            (Vector((side * 0.422, -0.115, hz - 0.155)), 0.100, 0.015, 0.0),
            (Vector((side * (0.412 - curl_x), -0.108, bottom_z)), 0.094, 0.010, 0.0),
        ]
        parts.append(
            create_flat_blunt_bob_strand(
                f"{prefix}_SideFront_{int(side)}", cheek_curtain, mat_hair,
                v_start=0.06, v_end=0.96, radial_center=rad_c,
            )
        )

        # 3C. Mid-Ear Side Curtain
        mid_curtain = [
            (Vector((side * 0.115,  0.035, hz + 0.408)), 0.038, 0.011, 0.0),
            (Vector((side * 0.345,  0.040, hz + 0.270)), 0.106, 0.017, 0.0),
            (Vector((side * 0.424,  0.045, hz + 0.055)), 0.112, 0.018, 0.0),
            (Vector((side * 0.428,  0.045, hz - 0.160)), 0.108, 0.015, 0.0),
            (Vector((side * (0.415 - curl_x), 0.042, bottom_z)), 0.102, 0.010, 0.0),
        ]
        parts.append(
            create_flat_blunt_bob_strand(
                f"{prefix}_SideMid_{int(side)}", mid_curtain, mat_hair,
                v_start=0.06, v_end=0.96, radial_center=rad_c,
            )
        )

        # 3D. Side-Back Curtain
        sideback_curtain = [
            (Vector((side * 0.105,  0.055, hz + 0.408)), 0.038, 0.011, 0.0),
            (Vector((side * 0.320,  0.175, hz + 0.270)), 0.108, 0.017, 0.0),
            (Vector((side * 0.390,  0.220, hz + 0.055)), 0.114, 0.018, 0.0),
            (Vector((side * 0.392,  0.222, hz - 0.160)), 0.110, 0.015, 0.0),
            (Vector((side * (0.376 - curl_x * 0.8), 0.212 - curl_x * 0.4, bottom_z)), 0.104, 0.010, 0.0),
        ]
        parts.append(
            create_flat_blunt_bob_strand(
                f"{prefix}_SideBack_{int(side)}", sideback_curtain, mat_hair,
                v_start=0.06, v_end=0.96, radial_center=rad_c,
            )
        )

    # 4. Five Overlapping Wide Flat Back Bob Curtains (PunkGirl crown-fan -> crisp straight square-cut bob hem!)
    back_specs = [
        # (x_end, y_mid, w_mid)
        ( 0.00, 0.448, 0.120),
        (-0.14, 0.428, 0.116),
        ( 0.14, 0.428, 0.116),
        (-0.27, 0.365, 0.114),
        ( 0.27, 0.365, 0.114),
    ]
    for idx, (xe, ym, wm) in enumerate(back_specs):
        back_strand = [
            (Vector((xe * 0.14,  0.045,        hz + 0.415)), 0.036,     0.011, 0.0),
            (Vector((xe * 0.72,  ym * 0.64,    hz + 0.305)), wm * 0.96, 0.017, 0.0),
            (Vector((xe * 0.98,  ym,           hz + 0.080)), wm,        0.018, 0.0),
            (Vector((xe * 1.00,  ym + 0.008,   hz - 0.155)), wm * 0.98, 0.015, 0.0),
            (Vector((xe * 0.97,  ym - curl_x,  bottom_z)),   wm * 0.94, 0.010, 0.0),
        ]
        parts.append(
            create_flat_blunt_bob_strand(
                f"{prefix}_BackBob_{idx}", back_strand, mat_hair,
                v_start=0.06, v_end=0.96, radial_center=rad_c,
            )
        )

    return parts


# ==============================================================================
#  1. NPC_Elena_Medic — Yellow "69" Street-Tech Headphones Girl (Reference 1)
# ==============================================================================

def generate_elena_face_texture():
    W, H = 1024, 1024
    aa = 0.0020
    us = np.linspace(0.0, 1.0, W, dtype=np.float32)
    vs = np.linspace(0.0, 1.0, H, dtype=np.float32)
    U, V = np.meshgrid(us, vs)

    canvas = np.ones((H, W, 4), dtype=np.float32)
    SKIN_BASE   = (0.985, 0.945, 0.930)
    SKIN_WARM   = (0.945, 0.875, 0.855)
    SKIN_SHADOW = (0.875, 0.785, 0.775)
    BLUSH_COL   = (0.980, 0.560, 0.620)

    canvas[..., 0], canvas[..., 1], canvas[..., 2] = SKIN_BASE
    kit.alpha_blend(canvas, kit.smoothstep(0.66, 0.88, V) * 0.16, SKIN_SHADOW)
    kit.alpha_blend(canvas, kit.smoothstep(0.24, 0.08, V) * 0.12, SKIN_WARM)

    # Soft cheek blush
    for side in (-1.0, 1.0):
        d_b = np.hypot((U - (0.5 + side * 0.175)) / 0.064, (V - 0.378) / 0.026)
        kit.alpha_blend(canvas, (1.0 - kit.smoothstep(0.18, 1.0, d_b)) * 0.22, BLUSH_COL)

    # Iconic tiny red heart tattoo under viewer's right / character's left eye!
    hx, hy = 0.655, 0.365
    rx1 = np.hypot((U - (hx - 0.011)) / 0.013, (V - (hy + 0.008)) / 0.013)
    rx2 = np.hypot((U - (hx + 0.011)) / 0.013, (V - (hy + 0.008)) / 0.013)
    tri_d = np.maximum(np.abs(U - hx) * 1.05 + (hy + 0.008 - V) * 0.78 - 0.022, (V - (hy + 0.008)))
    heart_mask = np.maximum(
        1.0 - kit.smoothstep(0.85, 1.05, np.minimum(rx1, rx2)),
        (1.0 - kit.smoothstep(-0.002, 0.002, tri_d)) * (V <= hy + 0.010)
    )
    kit.alpha_blend(canvas, heart_mask, (0.94, 0.12, 0.18))

    # Cute subtle nose dot
    d_n = np.hypot((U - 0.500) / 0.010, (V - 0.392) / 0.008)
    kit.alpha_blend(canvas, (1.0 - kit.smoothstep(0.3, 1.0, d_n)) * 0.35, SKIN_SHADOW)

    # Vivid Magenta-Purple Anime Eyes with signature X-cross sparkle pattern!
    for side in (-1.0, 1.0):
        cx = 0.5 + side * 0.150
        cy = 0.468
        ex = (U - cx) * side
        ey = V - cy

        r_eye = np.hypot(ex / 0.082, ey / 0.072)
        eye_mask = 1.0 - kit.smoothstep(1.0 - aa / 0.082, 1.0 + aa / 0.082, r_eye)
        kit.alpha_blend(canvas, eye_mask, (0.998, 0.998, 1.000))
        kit.alpha_blend(canvas, eye_mask * kit.smoothstep(0.045, 0.072, ey) * 0.22, (0.76, 0.64, 0.86))

        rx_i, ry_i = 0.054, 0.060
        r_iris = np.hypot(ex / rx_i, ey / ry_i)
        iris_mask = eye_mask * (1.0 - kit.smoothstep(1.0 - aa / rx_i, 1.0 + aa / rx_i, r_iris))

        v_grad = np.clip((ey + ry_i) / (2.0 * ry_i), 0.0, 1.0)
        iris_r = np.clip(0.90 - 0.38 * np.power(v_grad, 1.1), 0.0, 1.0)
        iris_g = np.clip(0.24 - 0.16 * np.power(v_grad, 1.2), 0.0, 1.0)
        iris_b = np.clip(0.95 - 0.35 * np.power(v_grad, 1.1), 0.0, 1.0)
        m_i = iris_mask[..., None]
        canvas[..., 0:1] = canvas[..., 0:1] * (1.0 - m_i) + iris_r[..., None] * m_i
        canvas[..., 1:2] = canvas[..., 1:2] * (1.0 - m_i) + iris_g[..., None] * m_i
        canvas[..., 2:3] = canvas[..., 2:3] * (1.0 - m_i) + iris_b[..., None] * m_i

        # Signature white X-cross sparkle inside purple iris (from artwork!)
        d_x1 = np.abs(ex - ey) / 1.414
        d_x2 = np.abs(ex + ey) / 1.414
        x_mask = iris_mask * (1.0 - kit.smoothstep(0.007, 0.011, np.minimum(d_x1, d_x2)))
        kit.alpha_blend(canvas, x_mask * 0.92, (1.0, 0.96, 1.0))

        # Outer dark rim & tiny center pupil
        kit.alpha_blend(canvas, iris_mask * kit.smoothstep(0.80, 0.96, r_iris) * 0.92, (0.14, 0.02, 0.20))
        r_pupil = np.hypot(ex / 0.014, ey / 0.014)
        kit.alpha_blend(canvas, iris_mask * (1.0 - kit.smoothstep(0.8, 1.05, r_pupil)), (0.10, 0.02, 0.14))

        # Crisp upper & lower lashes
        u_lash_pts = [
            (cx + side * (-0.080), cy + 0.012),
            (cx + side * (-0.036), cy + 0.062),
            (cx + side * ( 0.016), cy + 0.072),
            (cx + side * ( 0.070), cy + 0.056),
            (cx + side * ( 0.098), cy + 0.066),
        ]
        d_ul = kit.polyline_sdf(U, V, u_lash_pts, [0.005, 0.012, 0.015, 0.012, 0.003])
        kit.alpha_blend(canvas, 1.0 - kit.smoothstep(-aa, aa, d_ul), (0.04, 0.03, 0.05))

        l_lash_pts = [
            (cx + side * (-0.058), cy - 0.050),
            (cx + side * ( 0.002), cy - 0.068),
            (cx + side * ( 0.062), cy - 0.046),
        ]
        d_ll = kit.polyline_sdf(U, V, l_lash_pts, [0.0025, 0.0040, 0.0025])
        kit.alpha_blend(canvas, (1.0 - kit.smoothstep(-aa, aa, d_ll)) * 0.90, (0.05, 0.04, 0.06))

        # Clean dark eyebrows
        brow_pts = [
            (cx + side * (-0.068), cy + 0.104),
            (cx + side * ( 0.006), cy + 0.114),
            (cx + side * ( 0.074), cy + 0.106),
        ]
        d_br = kit.polyline_sdf(U, V, brow_pts, [0.0045, 0.0070, 0.003])
        kit.alpha_blend(canvas, 1.0 - kit.smoothstep(-aa, aa, d_br), (0.06, 0.06, 0.08))

    # Cute tiny surprised/pout O-mouth from artwork
    r_m = np.hypot((U - 0.500) / 0.016, (V - 0.300) / 0.016)
    kit.alpha_blend(canvas, 1.0 - kit.smoothstep(0.85, 1.08, r_m), (0.85, 0.36, 0.44))
    r_mi = np.hypot((U - 0.500) / 0.009, (V - 0.300) / 0.009)
    kit.alpha_blend(canvas, 1.0 - kit.smoothstep(0.80, 1.08, r_mi), (0.45, 0.12, 0.18))

    path = os.path.join(kit.TEX_DIR, "NPC_Elena_Face.png")
    return kit.save_rgba_array_to_png(canvas, path, "NPC_Elena_Face.png")


def build_elena_yellow69():
    scene = kit.reset_scene()
    img_face = generate_elena_face_texture()
    img_hair = kit.generate_hair_gradient_texture(
        os.path.join(kit.TEX_DIR, "NPC_Elena_Hair.png"), "NPC_Elena_Hair.png",
        root_rgb=(0.032, 0.034, 0.052),
        mid_rgb=(0.072, 0.076, 0.106),
        tip_rgb=(0.038, 0.040, 0.060),
        hi_rgb=(0.68, 0.72, 0.86),
        band_v=0.40, band_strength=0.48
    )

    m_face    = kit.make_mat("Elena_Face_Tex", (1.0, 1.0, 1.0, 1.0), roughness=0.90, specular=0.03, image=img_face)
    m_skin    = kit.make_mat("Elena_Skin",     (0.985, 0.945, 0.930, 1.0), roughness=0.90, specular=0.03)
    m_hair    = kit.make_mat("Elena_Hair",     (1.0, 1.0, 1.0, 1.0), roughness=0.58, specular=0.16, image=img_hair)
    m_yellow  = kit.make_mat("Elena_Yellow",   (0.99, 0.79, 0.06, 1.0), roughness=0.84, specular=0.05)
    m_gold    = kit.make_mat("Elena_Gold",     (0.96, 0.68, 0.04, 1.0), roughness=0.52, metallic=0.25, specular=0.18)
    m_black   = kit.make_mat("Elena_Black",    (0.08, 0.08, 0.10, 1.0), roughness=0.88, specular=0.05)
    m_white   = kit.make_mat("Elena_White",    (0.96, 0.96, 0.97, 1.0), roughness=0.90, specular=0.03)
    m_red     = kit.make_mat("Elena_Red",      (0.84, 0.14, 0.12, 1.0), roughness=0.84, specular=0.06)
    m_cyan    = kit.make_mat("Elena_VialCyan", (0.18, 0.76, 0.98, 1.0), roughness=0.25, specular=0.25)
    m_green   = kit.make_mat("Elena_VialGrn",  (0.18, 0.88, 0.42, 1.0), roughness=0.25, specular=0.25)
    m_pink    = kit.make_mat("Elena_VialPnk",  (0.92, 0.24, 0.78, 1.0), roughness=0.25, specular=0.25)
    m_silver  = kit.make_mat("Elena_Silver",   (0.82, 0.85, 0.90, 1.0), roughness=0.35, metallic=0.65, specular=0.25)
    m_bear    = kit.make_mat("Elena_Bear",     (0.60, 0.36, 0.18, 1.0), roughness=0.88, specular=0.04)

    # --- HEAD ---
    head_parts = []
    HZ = 1.69
    head_parts.append(kit.create_anime_head_shell(HZ, m_face, m_skin, style="cute_round"))

    # High-Quality Continuous Sculpted Anime Chin-Length C-Curl Bob (zero temple gap, silky halo!)
    head_parts.extend(
        create_sculpted_anime_bob(
            "Elena", HZ, m_hair,
            bottom_z=HZ - 0.365,
            bang_bottom_z=HZ + 0.076,
            c_curl_in=0.088,
            flare_mid=0.045,
            flute_amp=0.0075,
            hem_var=0.015,
            cheek_lock_z=HZ - 0.295,
        )
    )

    # Iconic Bright Yellow Over-Ear Headphones (superelliptical headband arch cleanly clears bob hair!)
    hb_rings = []
    hp_y = 0.018
    for k in range(21):
        ang = math.radians(-88.0 + k * (176.0 / 20.0))
        sa = math.sin(ang)
        ca = math.cos(ang)
        # Gentle superellipse expansion at 45-degree shoulders so ZERO black hair clips through headband!
        se_boost = 1.0 + 0.095 * ((abs(sa) * abs(ca) * 2.0) ** 1.35)
        cx = sa * 0.500 * se_boost
        cz = HZ + 0.008 + ca * 0.456 * se_boost
        n_dir = Vector((sa, 0.0, ca)).normalized()
        hb_rings.append((Vector((cx, hp_y, cz)), Vector((0.0, 0.064, 0.0)), n_dir * 0.030))
    head_parts.append(kit.create_loft_object("Headphone_Band", hb_rings, m_gold, segments=18))

    for side in (-1.0, 1.0):
        # Cushion pad + bright yellow outer cup + black inner logo badge seated snugly outside bob
        head_parts.append(kit.create_ellipsoid(f"HP_Pad_{side}", (side * 0.468, hp_y, HZ - 0.02), (0.052, 0.124, 0.144), m_black))
        head_parts.append(kit.create_ellipsoid(f"HP_Cup_{side}", (side * 0.518, hp_y, HZ - 0.02), (0.066, 0.116, 0.134), m_yellow))
        head_parts.append(kit.create_ellipsoid(f"HP_Logo_{side}", (side * 0.574, hp_y, HZ - 0.02), (0.018, 0.052, 0.058), m_black))

    head_obj = kit.join_objects_into(head_parts[0], head_parts[1:], "NPC_Elena_Head")

    # --- BODY ---
    body_parts = []
    neck_obj = kit.create_loft_object("Neck", [
        (Vector((0.0, 0.026, 1.24)), Vector((0.102, 0.0, 0.0)), Vector((0.0, 0.098, 0.0))),
        (Vector((0.0, 0.030, 1.46)), Vector((0.092, 0.0, 0.0)), Vector((0.0, 0.090, 0.0))),
    ], m_skin)

    # Pale exposed midriff waist (gently tapered feminine waist)
    body_parts.append(kit.create_loft_object("Midriff_Waist", [
        (Vector((0.0, 0.002, 0.80)), Vector((0.188, 0.0, 0.0)), Vector((0.0, 0.148, 0.0))),
        (Vector((0.0, 0.000, 0.94)), Vector((0.174, 0.0, 0.0)), Vector((0.0, 0.138, 0.0))),
    ], m_skin))

    # Cropped Bright Yellow Puffer Street Jacket (soft clothed feminine bust silhouette!)
    jacket_rings = [
        (Vector((0.0, 0.000, 0.91)), Vector((0.232, 0.0, 0.0)), Vector((0.0, 0.178, 0.0))),
        (Vector((0.0, -0.006, 1.06)), Vector((0.254, 0.0, 0.0)), Vector((0.0, 0.200, 0.0))),
        (Vector((0.0, -0.004, 1.21)), Vector((0.258, 0.0, 0.0)), Vector((0.0, 0.198, 0.0))),
        (Vector((0.0, 0.000, 1.30)), Vector((0.208, 0.0, 0.0)), Vector((0.0, 0.162, 0.0))),
    ]
    body_parts.append(kit.create_feminine_torso_loft(
        "Yellow_Jacket", jacket_rings, m_yellow,
        bust_z=1.105, bust_proj=0.058, bust_spread=0.090, bust_h=0.090, bust_w=0.114, cleft_depth=0.14,
    ))
    # Contoured Center Black Zipper Seam sampling exact rounded bust curve cleanly (unbroken from collar to hem!)
    def _elena_jkt_front_y(z_val):
        # Piecewise linear interpolation of jacket_rings front edge (y_center - ry)
        pts = [(0.91, -0.178), (1.06, -0.206), (1.21, -0.202), (1.30, -0.162)]
        if z_val <= pts[0][0]:
            y0 = pts[0][1]
        elif z_val >= pts[-1][0]:
            y0 = pts[-1][1]
        else:
            y0 = pts[0][1]
            for j in range(len(pts) - 1):
                if pts[j][0] <= z_val <= pts[j + 1][0]:
                    t_j = (z_val - pts[j][0]) / (pts[j + 1][0] - pts[j][0])
                    y0 = pts[j][1] + (pts[j + 1][1] - pts[j][1]) * t_j
                    break
        _, dy_z, _ = kit.feminine_bust_offset(
            0.0, z_val, -1.0,
            bust_z=1.105, bust_proj=0.058, bust_spread=0.090, bust_h=0.090, bust_w=0.114, cleft_depth=0.14,
        )
        return y0 + dy_z - 0.005

    zip_rings = []
    for k in range(13):
        z_k = 0.925 + (1.280 - 0.925) * (k / 12.0)
        zip_rings.append((Vector((0.0, _elena_jkt_front_y(z_k), z_k)), Vector((0.010, 0.0, 0.0)), Vector((0.0, 0.009, 0.0))))
    body_parts.append(kit.create_loft_object("Jacket_Zip", zip_rings, m_black, segments=12))
    body_parts.append(kit.create_rounded_box("Chest_69_Badge", (-0.106, -0.252, 1.158), (0.086, 0.016, 0.054), m_black, rot_euler=(0.24, 0.0, -0.14), bevel_width=0.005))
    body_parts.append(kit.create_rounded_box("Chest_69_Dot", (-0.107, -0.260, 1.160), (0.050, 0.010, 0.020), m_yellow, rot_euler=(0.24, 0.0, -0.14), bevel_width=0.003))

    # Fluffy White Fur Collar
    for k in range(10):
        ang = (2.0 * math.pi * k) / 10.0
        fx = math.cos(ang) * 0.165
        fy = math.sin(ang) * 0.145
        body_parts.append(kit.create_ellipsoid(f"FurCollar_{k}", (fx, fy, 1.31), (0.072, 0.068, 0.058), m_white))

    # Oversized Yellow Street Sleeves with Black Flame Cuffs + Bear Patch + Black Fingerless Gloves
    AZ = 1.23
    for side in (1.0, -1.0):
        body_parts.append(kit.create_ellipsoid(f"Shoulder_{side}", (side * 0.225, 0.0, AZ), (0.134, 0.128, 0.128), m_yellow))
        # Puffy oversized sleeve flaring toward wrist!
        sleeve_rings = [
            (Vector((side * 0.20, 0.0, AZ)), Vector((0.0, 0.124, 0.0)), Vector((0.0, 0.0, 0.124 * side))),
            (Vector((side * 0.38, 0.0, AZ)), Vector((0.0, 0.132, 0.0)), Vector((0.0, 0.0, 0.132 * side))),
            (Vector((side * 0.56, 0.0, AZ)), Vector((0.0, 0.148, 0.0)), Vector((0.0, 0.0, 0.148 * side))),
        ]
        body_parts.append(kit.create_loft_object(f"BigSleeve_{side}", sleeve_rings, m_yellow))
        # Black flame cuff band + yellow edge trim
        cuff_blk = [
            (Vector((side * 0.49, 0.0, AZ)), Vector((0.0, 0.152, 0.0)), Vector((0.0, 0.0, 0.152 * side))),
            (Vector((side * 0.61, 0.0, AZ)), Vector((0.0, 0.156, 0.0)), Vector((0.0, 0.0, 0.156 * side))),
        ]
        body_parts.append(kit.create_loft_object(f"SleeveCuffBlk_{side}", cuff_blk, m_black))
        cuff_yel = [
            (Vector((side * 0.60, 0.0, AZ)), Vector((0.0, 0.152, 0.0)), Vector((0.0, 0.0, 0.152 * side))),
            (Vector((side * 0.65, 0.0, AZ)), Vector((0.0, 0.140, 0.0)), Vector((0.0, 0.0, 0.140 * side))),
        ]
        body_parts.append(kit.create_loft_object(f"SleeveCuffYel_{side}", cuff_yel, m_yellow))
        # Cute Bear patch on left sleeve (+X)
        if side > 0:
            body_parts.append(kit.create_ellipsoid("BearPatch_Head", (0.40, -0.132, AZ), (0.042, 0.018, 0.038), m_bear))
            body_parts.append(kit.create_ellipsoid("BearPatch_EarL", (0.37, -0.132, AZ + 0.032), (0.016, 0.014, 0.016), m_bear))
            body_parts.append(kit.create_ellipsoid("BearPatch_EarR", (0.43, -0.132, AZ + 0.032), (0.016, 0.014, 0.016), m_bear))

        # Wrist & Black Fingerless Gloves
        body_parts.append(kit.create_loft_object(f"Wrist_{side}", [
            (Vector((side * 0.62, 0.0, AZ)), Vector((0.0, 0.072, 0.0)), Vector((0.0, 0.0, 0.072 * side))),
            (Vector((side * 0.72, 0.0, AZ)), Vector((0.0, 0.070, 0.0)), Vector((0.0, 0.0, 0.070 * side))),
        ], m_skin))
        body_parts.append(kit.create_rounded_box(f"Glove_{side}", (side * 0.78, -0.004, AZ), (0.132, 0.158, 0.126), m_black, bevel_width=0.022))
        body_parts.append(kit.create_ellipsoid(f"Fingers_{side}", (side * 0.87, -0.004, AZ - 0.005), (0.058, 0.068, 0.052), m_skin))

    # Yellow Shorts + Red Tilted Utility Belt with 3 Colorful Vials (Cyan, Green, Pink) & Red Side Pouch!
    shorts_pelvis = [
        (Vector((0.0, 0.002, 0.56)), Vector((0.258, 0.0, 0.0)), Vector((0.0, 0.205, 0.0))),
        (Vector((0.0, 0.004, 0.72)), Vector((0.252, 0.0, 0.0)), Vector((0.0, 0.198, 0.0))),
        (Vector((0.0, 0.002, 0.82)), Vector((0.212, 0.0, 0.0)), Vector((0.0, 0.168, 0.0))),
    ]
    body_parts.append(kit.create_loft_object("Yellow_ShortsPelvis", shorts_pelvis, m_yellow))

    # Red Utility Belt
    belt_rings = [
        (Vector((0.0, 0.002, 0.72)), Vector((0.268, 0.0, 0.0)), Vector((0.0, 0.214, 0.0))),
        (Vector((0.0, 0.002, 0.79)), Vector((0.264, 0.0, 0.0)), Vector((0.0, 0.210, 0.0))),
    ]
    body_parts.append(kit.create_loft_object("Red_Belt", belt_rings, m_red))
    # Red hip pouch on right side (-X)
    body_parts.append(kit.create_rounded_box("Red_HipPouch", (-0.285, 0.02, 0.72), (0.088, 0.165, 0.155), m_red, bevel_width=0.018))
    # 3 Colorful Potion/Vial Canisters across front of belt (Cyan, Green, Pink!)
    vial_specs = [
        (-0.11, -0.225, 0.73, m_cyan),
        ( 0.06, -0.228, 0.75, m_green),
        ( 0.19, -0.195, 0.77, m_pink),
    ]
    for idx, (vx, vy, vz, vmat) in enumerate(vial_specs):
        body_parts.append(kit.create_loft_object(f"VialBody_{idx}", [
            (Vector((vx, vy, vz - 0.055)), Vector((0.036, 0.0, 0.0)), Vector((0.0, 0.036, 0.0))),
            (Vector((vx, vy, vz + 0.025)), Vector((0.036, 0.0, 0.0)), Vector((0.0, 0.036, 0.0))),
        ], m_silver, segments=16))
        body_parts.append(kit.create_ellipsoid(f"VialCap_{idx}", (vx, vy, vz + 0.042), (0.036, 0.036, 0.032), vmat))

    # Legs: Yellow short cuffs -> Black undershorts / thigh straps -> Pale legs -> Black socks -> White N.69 Sneakers!
    for side in (1.0, -1.0):
        body_parts.append(kit.create_loft_object(f"ShortLeg_{side}", [
            (Vector((side * 0.148, 0.002, 0.68)), Vector((0.132, 0.0, 0.0)), Vector((0.0, -0.132, 0.0))),
            (Vector((side * 0.150, 0.002, 0.52)), Vector((0.138, 0.0, 0.0)), Vector((0.0, -0.138, 0.0))),
        ], m_yellow))
        # Black spats on right leg (-X), twin black thigh straps + red buckle on left leg (+X)
        if side < 0:
            body_parts.append(kit.create_loft_object("Right_Spats", [
                (Vector((side * 0.150, 0.000, 0.54)), Vector((0.114, 0.0, 0.0)), Vector((0.0, -0.114, 0.0))),
                (Vector((side * 0.150, 0.000, 0.43)), Vector((0.106, 0.0, 0.0)), Vector((0.0, -0.106, 0.0))),
            ], m_black))
        else:
            for s_idx, sz in enumerate((0.49, 0.44)):
                body_parts.append(kit.create_torus_ring(f"ThighStrap_{s_idx}", (side * 0.150, 0.0, sz), 0.104, 0.014, m_black))
            body_parts.append(kit.create_rounded_box("ThighBuckle", (side * 0.245, -0.02, 0.465), (0.030, 0.048, 0.048), m_red, bevel_width=0.006))

        # Bare pale legs
        body_parts.append(kit.create_loft_object(f"LegSkin_{side}", [
            (Vector((side * 0.150, 0.000, 0.52)), Vector((0.102, 0.0, 0.0)), Vector((0.0, -0.104, 0.0))),
            (Vector((side * 0.152, 0.000, 0.28)), Vector((0.092, 0.0, 0.0)), Vector((0.0, -0.094, 0.0))),
        ], m_skin))
        # Black socks
        body_parts.append(kit.create_loft_object(f"Sock_{side}", [
            (Vector((side * 0.152, 0.000, 0.29)), Vector((0.096, 0.0, 0.0)), Vector((0.0, -0.098, 0.0))),
            (Vector((side * 0.152, 0.000, 0.16)), Vector((0.094, 0.0, 0.0)), Vector((0.0, -0.096, 0.0))),
        ], m_black))
        # White N.69 Sneakers + red heel accent + dark sole
        body_parts.append(kit.create_loft_object(f"Sneaker_{side}", [
            (Vector((side * 0.152,  0.000, 0.180)), Vector((0.104, 0.0, 0.0)), Vector((0.0, -0.112, 0.0))),
            (Vector((side * 0.152, -0.018, 0.120)), Vector((0.114, 0.0, 0.0)), Vector((0.0, -0.134, 0.0))),
            (Vector((side * 0.152, -0.056, 0.072)), Vector((0.126, 0.0, 0.0)), Vector((0.0, -0.180, 0.0))),
            (Vector((side * 0.152, -0.064, 0.036)), Vector((0.130, 0.0, 0.0)), Vector((0.0, -0.188, 0.0))),
        ], m_white))
        body_parts.append(kit.create_rounded_box(f"SneakerHeel_{side}", (side * 0.152, 0.112, 0.085), (0.088, 0.036, 0.062), m_red, bevel_width=0.008))
        body_parts.append(kit.create_loft_object(f"Sole_{side}", [
            (Vector((side * 0.152, -0.064, 0.042)), Vector((0.136, 0.0, 0.0)), Vector((0.0, -0.194, 0.0))),
            (Vector((side * 0.152, -0.064, 0.003)), Vector((0.132, 0.0, 0.0)), Vector((0.0, -0.190, 0.0))),
        ], m_black))

    body_obj = kit.join_objects_into(neck_obj, body_parts, "NPC_Elena_Body")
    export_npc_with_kit(scene, head_obj, body_obj, "NPC_Elena_Medic")


# ==============================================================================
#  2. NPC_Maya_Scout — P4NDORA Gothic Black Bob Dress Girl (Reference 2)
# ==============================================================================

def generate_maya_pandora_face_texture():
    W, H = 1024, 1024
    aa = 0.0020
    us = np.linspace(0.0, 1.0, W, dtype=np.float32)
    vs = np.linspace(0.0, 1.0, H, dtype=np.float32)
    U, V = np.meshgrid(us, vs)

    canvas = np.ones((H, W, 4), dtype=np.float32)
    SKIN_BASE   = (0.992, 0.942, 0.935)
    SKIN_WARM   = (0.955, 0.875, 0.870)
    SKIN_SHADOW = (0.885, 0.790, 0.795)
    BLUSH_COL   = (0.960, 0.620, 0.660)

    canvas[..., 0], canvas[..., 1], canvas[..., 2] = SKIN_BASE
    kit.alpha_blend(canvas, kit.smoothstep(0.66, 0.88, V) * 0.14, SKIN_SHADOW)
    kit.alpha_blend(canvas, kit.smoothstep(0.24, 0.08, V) * 0.12, SKIN_WARM)

    # Subtle cool rose blush
    for side in (-1.0, 1.0):
        d_b = np.hypot((U - (0.5 + side * 0.172)) / 0.062, (V - 0.382) / 0.025)
        kit.alpha_blend(canvas, (1.0 - kit.smoothstep(0.18, 1.0, d_b)) * 0.16, BLUSH_COL)

    # Delicate beauty mark below right eye (from P4NDORA artwork!)
    d_mole = np.hypot((U - 0.618) / 0.006, (V - 0.408) / 0.006)
    kit.alpha_blend(canvas, 1.0 - kit.smoothstep(0.75, 1.1, d_mole), (0.12, 0.08, 0.09))

    # Sleek nose highlight/shadow
    d_n = np.hypot((U - 0.500) / 0.011, (V - 0.394) / 0.010)
    kit.alpha_blend(canvas, (1.0 - kit.smoothstep(0.3, 1.0, d_n)) * 0.32, SKIN_SHADOW)

    # Cool Sleek Jet-Obsidian Anime Eyes
    for side in (-1.0, 1.0):
        cx = 0.5 + side * 0.150
        cy = 0.468
        ex = (U - cx) * side
        ey = V - cy

        r_eye = np.hypot(ex / 0.080, ey / 0.060)
        eye_mask = 1.0 - kit.smoothstep(1.0 - aa / 0.080, 1.0 + aa / 0.080, r_eye)
        kit.alpha_blend(canvas, eye_mask, (0.996, 0.996, 1.000))
        kit.alpha_blend(canvas, eye_mask * kit.smoothstep(0.036, 0.060, ey) * 0.25, (0.72, 0.72, 0.78))

        rx_i, ry_i = 0.048, 0.052
        r_iris = np.hypot(ex / rx_i, ey / ry_i)
        iris_mask = eye_mask * (1.0 - kit.smoothstep(1.0 - aa / rx_i, 1.0 + aa / rx_i, r_iris))

        v_grad = np.clip((ey + ry_i) / (2.0 * ry_i), 0.0, 1.0)
        iris_r = np.clip(0.26 - 0.20 * v_grad, 0.0, 1.0)
        iris_g = np.clip(0.18 - 0.14 * v_grad, 0.0, 1.0)
        iris_b = np.clip(0.24 - 0.16 * v_grad, 0.0, 1.0)
        m_i = iris_mask[..., None]
        canvas[..., 0:1] = canvas[..., 0:1] * (1.0 - m_i) + iris_r[..., None] * m_i
        canvas[..., 1:2] = canvas[..., 1:2] * (1.0 - m_i) + iris_g[..., None] * m_i
        canvas[..., 2:3] = canvas[..., 2:3] * (1.0 - m_i) + iris_b[..., None] * m_i

        # Crisp white catchlights
        r_hi1 = np.hypot((ex - 0.018) / 0.013, (ey - 0.018) / 0.012)
        kit.alpha_blend(canvas, eye_mask * (1.0 - kit.smoothstep(0.75, 1.02, r_hi1)), (1.0, 1.0, 1.0))
        r_hi2 = np.hypot((ex + 0.016) / 0.007, (ey + 0.016) / 0.007)
        kit.alpha_blend(canvas, eye_mask * (1.0 - kit.smoothstep(0.75, 1.02, r_hi2)), (1.0, 0.96, 0.98))

        # Winged chic black eyeliner!
        u_lash_pts = [
            (cx + side * (-0.078), cy + 0.006),
            (cx + side * (-0.032), cy + 0.052),
            (cx + side * ( 0.022), cy + 0.058),
            (cx + side * ( 0.072), cy + 0.044),
            (cx + side * ( 0.105), cy + 0.062),
        ]
        d_ul = kit.polyline_sdf(U, V, u_lash_pts, [0.005, 0.011, 0.014, 0.012, 0.003])
        kit.alpha_blend(canvas, 1.0 - kit.smoothstep(-aa, aa, d_ul), (0.03, 0.03, 0.04))

        brow_pts = [
            (cx + side * (-0.064), cy + 0.095),
            (cx + side * ( 0.008), cy + 0.106),
            (cx + side * ( 0.074), cy + 0.098),
        ]
        d_br = kit.polyline_sdf(U, V, brow_pts, [0.004, 0.006, 0.0025])
        kit.alpha_blend(canvas, 1.0 - kit.smoothstep(-aa, aa, d_br), (0.04, 0.04, 0.05))

    # Signature Bold Crimson Red Lips (P4NDORA!)
    lip_upper = np.hypot((U - 0.500) / 0.044, (V - 0.304) / 0.015)
    lip_lower = np.hypot((U - 0.500) / 0.038, (V - 0.290) / 0.016)
    lip_mask = np.maximum(1.0 - kit.smoothstep(0.82, 1.05, lip_upper), 1.0 - kit.smoothstep(0.82, 1.05, lip_lower))
    kit.alpha_blend(canvas, lip_mask, (0.76, 0.06, 0.10))
    # Glossy red lip highlight
    lip_hi = np.hypot((U - 0.504) / 0.016, (V - 0.289) / 0.005)
    kit.alpha_blend(canvas, lip_mask * (1.0 - kit.smoothstep(0.5, 1.0, lip_hi)) * 0.55, (1.0, 0.58, 0.60))

    path = os.path.join(kit.TEX_DIR, "NPC_Maya_Face.png")
    return kit.save_rgba_array_to_png(canvas, path, "NPC_Maya_Face.png")


def build_maya_pandora():
    scene = kit.reset_scene()
    img_face = generate_maya_pandora_face_texture()
    img_hair = kit.generate_hair_gradient_texture(
        os.path.join(kit.TEX_DIR, "NPC_Maya_Hair.png"), "NPC_Maya_Hair.png",
        root_rgb=(0.026, 0.024, 0.038),
        mid_rgb=(0.060, 0.058, 0.084),
        tip_rgb=(0.028, 0.026, 0.042),
        hi_rgb=(0.58, 0.58, 0.74),
        band_v=0.41, band_strength=0.45
    )

    m_face   = kit.make_mat("Maya_Face_Tex", (1.0, 1.0, 1.0, 1.0), roughness=0.90, specular=0.03, image=img_face)
    m_skin   = kit.make_mat("Maya_Skin",     (0.992, 0.942, 0.935, 1.0), roughness=0.90, specular=0.03)
    m_hair   = kit.make_mat("Maya_Hair",     (1.0, 1.0, 1.0, 1.0), roughness=0.54, specular=0.18, image=img_hair)
    m_dress  = kit.make_mat("Maya_Dress",    (0.055, 0.055, 0.068, 1.0), roughness=0.84, specular=0.06)
    m_lace   = kit.make_mat("Maya_Lace",     (0.095, 0.090, 0.110, 1.0), roughness=0.90, specular=0.04)
    m_silver = kit.make_mat("Maya_Silver",   (0.84, 0.86, 0.90, 1.0), roughness=0.28, metallic=0.78, specular=0.30)
    m_red    = kit.make_mat("Maya_RedCharm", (0.82, 0.08, 0.12, 1.0), roughness=0.35, metallic=0.2, specular=0.25)
    m_boot   = kit.make_mat("Maya_Boot",     (0.06, 0.06, 0.07, 1.0), roughness=0.48, specular=0.18)

    # --- HEAD ---
    head_parts = []
    HZ = 1.69
    head_parts.append(kit.create_anime_head_shell(HZ, m_face, m_skin, style="cute_round"))

    # High-Quality Continuous Sculpted Gothic Hime-Cut Shoulder-Bob (zero temple gap, silky obsidian sheen!)
    head_parts.extend(
        create_sculpted_anime_bob(
            "Maya", HZ, m_hair,
            bottom_z=HZ - 0.435,
            bang_bottom_z=HZ + 0.086,
            c_curl_in=0.052,
            flare_mid=0.038,
            flute_amp=0.0068,
            hem_var=0.008,
            cheek_lock_z=HZ - 0.355,
        )
    )

    head_obj = kit.join_objects_into(head_parts[0], head_parts[1:], "NPC_Maya_Head")

    # --- BODY ---
    body_parts = []
    neck_obj = kit.create_loft_object("Neck", [
        (Vector((0.0, 0.026, 1.24)), Vector((0.098, 0.0, 0.0)), Vector((0.0, 0.094, 0.0))),
        (Vector((0.0, 0.030, 1.46)), Vector((0.088, 0.0, 0.0)), Vector((0.0, 0.086, 0.0))),
    ], m_skin)

    # Signature Black Choker + Gleaming Silver O-Ring!
    body_parts.append(kit.create_loft_object("Choker_Band", [
        (Vector((0.0, 0.0, 1.335)), Vector((0.104, 0.0, 0.0)), Vector((0.0, 0.100, 0.0))),
        (Vector((0.0, 0.0, 1.385)), Vector((0.102, 0.0, 0.0)), Vector((0.0, 0.098, 0.0))),
    ], m_dress))
    body_parts.append(kit.create_torus_ring("Choker_Ring", (0.0, -0.112, 1.360), 0.028, 0.008, m_silver, rot_euler=(math.pi * 0.5, 0.0, 0.0)))

    # Pale upper chest & bare shoulders
    body_parts.append(kit.create_loft_object("UpperChest_Skin", [
        (Vector((0.0, 0.000, 1.14)), Vector((0.205, 0.0, 0.0)), Vector((0.0, 0.160, 0.0))),
        (Vector((0.0, 0.000, 1.28)), Vector((0.195, 0.0, 0.0)), Vector((0.0, 0.150, 0.0))),
    ], m_skin))

    # Chic Gothic Black Sleeveless Mini Dress (fitted sculpted bust bodice + flared mini skirt!)
    dress_rings = [
        (Vector((0.0, 0.002, 0.48)), Vector((0.315, 0.0, 0.0)), Vector((0.0, 0.265, 0.0))),
        (Vector((0.0, 0.002, 0.62)), Vector((0.268, 0.0, 0.0)), Vector((0.0, 0.220, 0.0))),
        (Vector((0.0, 0.000, 0.78)), Vector((0.198, 0.0, 0.0)), Vector((0.0, 0.158, 0.0))),
        (Vector((0.0, -0.004, 0.94)), Vector((0.196, 0.0, 0.0)), Vector((0.0, 0.158, 0.0))),
        (Vector((0.0, -0.010, 1.09)), Vector((0.222, 0.0, 0.0)), Vector((0.0, 0.180, 0.0))),
        (Vector((0.0, -0.006, 1.18)), Vector((0.212, 0.0, 0.0)), Vector((0.0, 0.170, 0.0))),
    ]
    body_parts.append(kit.create_feminine_torso_loft(
        "Gothic_Dress", dress_rings, m_dress,
        bust_z=1.080, bust_proj=0.060, bust_spread=0.086, bust_h=0.084, bust_w=0.108, cleft_depth=0.30,
    ))

    # Ruffled Lace Neckline Trim hugging bust contour + Delicate Spaghetti Shoulder Straps
    for k in range(12):
        ang = math.radians(-150.0 + k * (300.0 / 11.0))
        rx = math.sin(ang) * 0.212
        ry = -math.cos(ang) * 0.172
        dx_r, dy_r, dz_r = kit.feminine_bust_offset(
            rx, 1.175, -math.cos(ang),
            bust_z=1.080, bust_proj=0.060, bust_spread=0.086, bust_h=0.084, bust_w=0.108, cleft_depth=0.30,
        )
        body_parts.append(kit.create_ellipsoid(f"DressRuffle_{k}", (rx + dx_r, ry + dy_r, 1.178 + dz_r), (0.036, 0.030, 0.028), m_lace))
    for side in (-1.0, 1.0):
        body_parts.append(kit.create_rounded_box(f"DressStrapF_{side}", (side * 0.148, -0.156, 1.24), (0.022, 0.022, 0.16), m_dress, rot_euler=(-0.30, 0.0, side * 0.12), bevel_width=0.005))
        body_parts.append(kit.create_rounded_box(f"DressStrapB_{side}", (side * 0.145,  0.135, 1.24), (0.022, 0.022, 0.16), m_dress, rot_euler=( 0.18, 0.0, side * 0.12), bevel_width=0.005))

    # Bare Pale Arms (dense multi-ring loft for buttery-smooth elbow bend!) + Black Charm Bracelet on Right Wrist (-X)
    AZ = 1.23
    for side in (1.0, -1.0):
        body_parts.append(kit.create_ellipsoid(f"ShoulderSkin_{side}", (side * 0.195, 0.0, AZ), (0.092, 0.092, 0.090), m_skin))
        body_parts.append(kit.create_loft_object(f"ArmSkin_{side}", [
            (Vector((side * 0.18, 0.0, AZ)), Vector((0.0, 0.084, 0.0)), Vector((0.0, 0.0, 0.084 * side))),
            (Vector((side * 0.28, 0.0, AZ)), Vector((0.0, 0.080, 0.0)), Vector((0.0, 0.0, 0.080 * side))),
            (Vector((side * 0.38, 0.0, AZ)), Vector((0.0, 0.076, 0.0)), Vector((0.0, 0.0, 0.076 * side))),
            (Vector((side * 0.48, 0.0, AZ)), Vector((0.0, 0.074, 0.0)), Vector((0.0, 0.0, 0.074 * side))),
            (Vector((side * 0.58, 0.0, AZ)), Vector((0.0, 0.070, 0.0)), Vector((0.0, 0.0, 0.070 * side))),
            (Vector((side * 0.72, 0.0, AZ)), Vector((0.0, 0.066, 0.0)), Vector((0.0, 0.0, 0.066 * side))),
        ], m_skin))
        body_parts.append(kit.create_ellipsoid(f"HandSkin_{side}", (side * 0.79, -0.004, AZ), (0.088, 0.082, 0.072), m_skin))
        # Chic black bracelet + red diamond charm on right wrist!
        if side < 0:
            body_parts.append(kit.create_torus_ring("CharmBracelet", (side * 0.67, 0.0, AZ), 0.072, 0.012, m_dress, rot_euler=(0.0, math.pi * 0.5, 0.0)))
            body_parts.append(kit.create_ellipsoid("RedCharm", (side * 0.67, -0.082, AZ - 0.022), (0.018, 0.014, 0.024), m_red))
            body_parts.append(kit.create_ellipsoid("BlackCharm", (side * 0.67, -0.068, AZ - 0.068), (0.020, 0.014, 0.020), m_dress))

    # Slender Pale Legs + Chic Glossy Black Gothic Boots with Silver Buckles
    for side in (1.0, -1.0):
        body_parts.append(kit.create_loft_object(f"LegSkin_{side}", [
            (Vector((side * 0.146, 0.002, 0.60)), Vector((0.104, 0.0, 0.0)), Vector((0.0, -0.106, 0.0))),
            (Vector((side * 0.150, 0.000, 0.36)), Vector((0.092, 0.0, 0.0)), Vector((0.0, -0.094, 0.0))),
            (Vector((side * 0.152, 0.000, 0.24)), Vector((0.086, 0.0, 0.0)), Vector((0.0, -0.088, 0.0))),
        ], m_skin))
        # Black gothic boots
        body_parts.append(kit.create_loft_object(f"BootUpper_{side}", [
            (Vector((side * 0.152,  0.000, 0.270)), Vector((0.098, 0.0, 0.0)), Vector((0.0, -0.100, 0.0))),
            (Vector((side * 0.152, -0.012, 0.140)), Vector((0.104, 0.0, 0.0)), Vector((0.0, -0.122, 0.0))),
            (Vector((side * 0.152, -0.052, 0.074)), Vector((0.118, 0.0, 0.0)), Vector((0.0, -0.172, 0.0))),
            (Vector((side * 0.152, -0.060, 0.036)), Vector((0.122, 0.0, 0.0)), Vector((0.0, -0.180, 0.0))),
        ], m_boot))
        body_parts.append(kit.create_rounded_box(f"BootBuckle_{side}", (side * 0.152, -0.108, 0.22), (0.052, 0.022, 0.034), m_silver, bevel_width=0.005))
        body_parts.append(kit.create_loft_object(f"BootSole_{side}", [
            (Vector((side * 0.152, -0.060, 0.040)), Vector((0.128, 0.0, 0.0)), Vector((0.0, -0.186, 0.0))),
            (Vector((side * 0.152, -0.060, 0.003)), Vector((0.124, 0.0, 0.0)), Vector((0.0, -0.182, 0.0))),
        ], m_dress))

    body_obj = kit.join_objects_into(neck_obj, body_parts, "NPC_Maya_Body")
    export_npc_with_kit(scene, head_obj, body_obj, "NPC_Maya_Scout")


# ==============================================================================
#  3. NPC_Roy_Veteran — Cyan Ponytail "69" Cyber-Tech Girl (Reference 3)
# ==============================================================================

def generate_roy_cyan69_face_texture():
    W, H = 1024, 1024
    aa = 0.0020
    us = np.linspace(0.0, 1.0, W, dtype=np.float32)
    vs = np.linspace(0.0, 1.0, H, dtype=np.float32)
    U, V = np.meshgrid(us, vs)

    canvas = np.ones((H, W, 4), dtype=np.float32)
    SKIN_BASE   = (0.985, 0.920, 0.890)
    SKIN_WARM   = (0.935, 0.840, 0.810)
    SKIN_SHADOW = (0.855, 0.745, 0.725)
    BLUSH_COL   = (0.960, 0.560, 0.600)

    canvas[..., 0], canvas[..., 1], canvas[..., 2] = SKIN_BASE
    kit.alpha_blend(canvas, kit.smoothstep(0.66, 0.88, V) * 0.16, SKIN_SHADOW)
    kit.alpha_blend(canvas, kit.smoothstep(0.24, 0.08, V) * 0.12, SKIN_WARM)

    for side in (-1.0, 1.0):
        d_b = np.hypot((U - (0.5 + side * 0.172)) / 0.064, (V - 0.376) / 0.025)
        kit.alpha_blend(canvas, (1.0 - kit.smoothstep(0.18, 1.0, d_b)) * 0.18, BLUSH_COL)

    d_n = np.hypot((U - 0.500) / 0.011, (V - 0.392) / 0.010)
    kit.alpha_blend(canvas, (1.0 - kit.smoothstep(0.3, 1.0, d_n)) * 0.34, SKIN_SHADOW)

    # Fierce Vivid Purple-Magenta Anime Eyes (Reference 3!)
    for side in (-1.0, 1.0):
        cx = 0.5 + side * 0.148
        cy = 0.466
        ex = (U - cx) * side
        ey = V - cy

        r_eye = np.hypot(ex / 0.082, ey / 0.064)
        eye_mask = 1.0 - kit.smoothstep(1.0 - aa / 0.082, 1.0 + aa / 0.082, r_eye)
        kit.alpha_blend(canvas, eye_mask, (0.996, 0.996, 1.000))
        kit.alpha_blend(canvas, eye_mask * kit.smoothstep(0.038, 0.064, ey) * 0.24, (0.72, 0.62, 0.84))

        rx_i, ry_i = 0.052, 0.056
        r_iris = np.hypot(ex / rx_i, ey / ry_i)
        iris_mask = eye_mask * (1.0 - kit.smoothstep(1.0 - aa / rx_i, 1.0 + aa / rx_i, r_iris))

        v_grad = np.clip((ey + ry_i) / (2.0 * ry_i), 0.0, 1.0)
        iris_r = np.clip(0.88 - 0.40 * np.power(v_grad, 1.15), 0.0, 1.0)
        iris_g = np.clip(0.26 - 0.18 * np.power(v_grad, 1.10), 0.0, 1.0)
        iris_b = np.clip(0.94 - 0.36 * np.power(v_grad, 1.20), 0.0, 1.0)
        m_i = iris_mask[..., None]
        canvas[..., 0:1] = canvas[..., 0:1] * (1.0 - m_i) + iris_r[..., None] * m_i
        canvas[..., 1:2] = canvas[..., 1:2] * (1.0 - m_i) + iris_g[..., None] * m_i
        canvas[..., 2:3] = canvas[..., 2:3] * (1.0 - m_i) + iris_b[..., None] * m_i

        # Glowing magenta lower crescent + dark pupil + double catchlights
        r_glow = np.hypot(ex / (rx_i * 0.70), (ey + 0.022) / (ry_i * 0.35))
        kit.alpha_blend(canvas, iris_mask * (1.0 - kit.smoothstep(0.28, 1.0, r_glow)) * 0.80, (1.0, 0.62, 0.96))
        kit.alpha_blend(canvas, iris_mask * kit.smoothstep(0.82, 0.96, r_iris) * 0.90, (0.14, 0.03, 0.22))
        r_pupil = np.hypot(ex / 0.020, ey / 0.022)
        kit.alpha_blend(canvas, iris_mask * (1.0 - kit.smoothstep(0.82, 1.05, r_pupil)), (0.08, 0.02, 0.14))

        r_hi1 = np.hypot((ex - 0.020) / 0.014, (ey - 0.020) / 0.013)
        kit.alpha_blend(canvas, eye_mask * (1.0 - kit.smoothstep(0.75, 1.02, r_hi1)), (1.0, 1.0, 1.0))
        r_hi2 = np.hypot((ex + 0.018) / 0.007, (ey + 0.018) / 0.007)
        kit.alpha_blend(canvas, eye_mask * (1.0 - kit.smoothstep(0.75, 1.02, r_hi2)), (1.0, 0.96, 1.0))

        # Confident sharp anime lashes
        u_lash_pts = [
            (cx + side * (-0.080), cy + 0.012),
            (cx + side * (-0.032), cy + 0.056),
            (cx + side * ( 0.020), cy + 0.062),
            (cx + side * ( 0.072), cy + 0.048),
            (cx + side * ( 0.102), cy + 0.064),
        ]
        d_ul = kit.polyline_sdf(U, V, u_lash_pts, [0.005, 0.012, 0.014, 0.012, 0.003])
        kit.alpha_blend(canvas, 1.0 - kit.smoothstep(-aa, aa, d_ul), (0.05, 0.04, 0.06))

        # Cyan-tinted sharp eyebrows!
        brow_pts = [
            (cx + side * (-0.068), cy + 0.098),
            (cx + side * ( 0.006), cy + 0.114),
            (cx + side * ( 0.076), cy + 0.102),
        ]
        d_br = kit.polyline_sdf(U, V, brow_pts, [0.005, 0.008, 0.003])
        kit.alpha_blend(canvas, 1.0 - kit.smoothstep(-aa, aa, d_br), (0.18, 0.56, 0.64))

    # Rich dark-crimson lips
    lip_upper = np.hypot((U - 0.500) / 0.040, (V - 0.302) / 0.014)
    lip_lower = np.hypot((U - 0.500) / 0.035, (V - 0.289) / 0.015)
    lip_mask = np.maximum(1.0 - kit.smoothstep(0.82, 1.05, lip_upper), 1.0 - kit.smoothstep(0.82, 1.05, lip_lower))
    kit.alpha_blend(canvas, lip_mask, (0.62, 0.10, 0.16))

    path = os.path.join(kit.TEX_DIR, "NPC_Roy_Face.png")
    return kit.save_rgba_array_to_png(canvas, path, "NPC_Roy_Face.png")


def build_roy_cyan69():
    scene = kit.reset_scene()
    img_face = generate_roy_cyan69_face_texture()
    img_hair = kit.generate_hair_gradient_texture(
        os.path.join(kit.TEX_DIR, "NPC_Roy_Hair.png"), "NPC_Roy_Hair.png",
        root_rgb=(0.16, 0.56, 0.64),
        mid_rgb=(0.36, 0.80, 0.88),
        tip_rgb=(0.56, 0.92, 0.96),
        hi_rgb=(0.86, 0.99, 1.00),
        band_v=0.52, band_strength=0.40
    )

    m_face   = kit.make_mat("Roy_Face_Tex", (1.0, 1.0, 1.0, 1.0), roughness=0.90, specular=0.03, image=img_face)
    m_skin   = kit.make_mat("Roy_Skin",     (0.985, 0.920, 0.890, 1.0), roughness=0.90, specular=0.03)
    m_hair   = kit.make_mat("Roy_Hair",     (1.0, 1.0, 1.0, 1.0), roughness=0.80, specular=0.08, image=img_hair)
    m_white  = kit.make_mat("Roy_WhiteTop", (0.97, 0.97, 0.98, 1.0), roughness=0.88, specular=0.04)
    m_black  = kit.make_mat("Roy_Black",    (0.08, 0.08, 0.10, 1.0), roughness=0.85, specular=0.06)
    m_yellow = kit.make_mat("Roy_Yellow",   (0.98, 0.78, 0.08, 1.0), roughness=0.65, metallic=0.15, specular=0.12)
    m_gold   = kit.make_mat("Roy_Gold",     (0.96, 0.76, 0.14, 1.0), roughness=0.30, metallic=0.75, specular=0.28)
    m_grey   = kit.make_mat("Roy_DarkGrey", (0.18, 0.20, 0.24, 1.0), roughness=0.82, specular=0.06)

    # --- HEAD ---
    head_parts = []
    HZ = 1.69
    head_parts.append(kit.create_anime_head_shell(HZ, m_face, m_skin, style="cute_round"))
    for side in (1.0, -1.0):
        head_parts.append(kit.create_stylized_ear(
            f"Ear_{side}", side, (side * 0.374, 0.060, HZ - 0.062), m_skin
        ))
        # Gold hoop earrings aligned cleanly under C-ear lobe!
        head_parts.append(kit.create_torus_ring(f"Earring_{side}", (side * 0.392, 0.056, HZ - 0.130), 0.030, 0.008, m_gold, rot_euler=(0.0, math.pi * 0.5, 0.0)))

    head_parts.append(kit.create_hair_crown_shell(HZ, m_hair, rx_base=0.415, ry_base=0.395, rz_base=0.395, cutout_z=0.66))

    # Sweeping Center-Parted Face-Framing Cyan Bangs (exact Reference 3, clean parted hairline!)
    for side in (-1.0, 1.0):
        # Soft inner brow-sweeping part lock
        lock0 = [
            (Vector((side * 0.02, -0.22, HZ + 0.39)), 0.080, 0.028, side * -0.10),
            (Vector((side * 0.14, -0.36, HZ + 0.25)), 0.078, 0.026, side * -0.26),
            (Vector((side * 0.22, -0.37, HZ + 0.12)), 0.048, 0.016, side * -0.40),
            (Vector((side * 0.24, -0.36, HZ + 0.04)), 0.012, 0.006, side * -0.45),
        ]
        # Outer long sweeping cheek lock
        lock1 = [
            (Vector((side * 0.04, -0.22, HZ + 0.39)), 0.094, 0.034, side * -0.18),
            (Vector((side * 0.24, -0.34, HZ + 0.24)), 0.095, 0.034, side * -0.45),
            (Vector((side * 0.34, -0.33, HZ + 0.02)), 0.076, 0.026, side * -0.68),
            (Vector((side * 0.30, -0.30, HZ - 0.22)), 0.040, 0.014, side * -0.78),
            (Vector((side * 0.26, -0.28, HZ - 0.32)), 0.008, 0.005, side * -0.82),
        ]
        # Secondary side temple strand
        lock2 = [
            (Vector((side * 0.12, -0.18, HZ + 0.36)), 0.088, 0.032, side * -0.35),
            (Vector((side * 0.32, -0.22, HZ + 0.16)), 0.084, 0.030, side * -0.62),
            (Vector((side * 0.39, -0.18, HZ - 0.08)), 0.056, 0.020, side * -0.78),
            (Vector((side * 0.36, -0.16, HZ - 0.24)), 0.010, 0.006, side * -0.85),
        ]
        head_parts.append(kit.create_ribbon_hair_strand(f"CyanBang0_{side}", lock0, m_hair, v_start=0.06, v_end=0.94))
        head_parts.append(kit.create_ribbon_hair_strand(f"CyanBang1_{side}", lock1, m_hair, v_start=0.08, v_end=0.96))
        head_parts.append(kit.create_ribbon_hair_strand(f"CyanBang2_{side}", lock2, m_hair, v_start=0.10, v_end=0.96))

    # High Fluffy Cyan Back Ponytail with Black Hair Tie!
    pt_anchor = Vector((0.0, 0.38, HZ + 0.16))
    head_parts.append(kit.create_torus_ring("Ponytail_Tie", pt_anchor, 0.118, 0.034, m_black, rot_euler=(0.45, 0.0, 0.0)))

    ponytail_strands = [
        # Center main plume
        [
            (pt_anchor + Vector(( 0.00, 0.00,  0.02)), 0.145, 0.068,  0.00),
            (pt_anchor + Vector(( 0.00, 0.22,  0.14)), 0.165, 0.074,  0.00),
            (pt_anchor + Vector(( 0.00, 0.38, -0.06)), 0.148, 0.064,  0.00),
            (pt_anchor + Vector(( 0.00, 0.44, -0.32)), 0.082, 0.036,  0.00),
            (pt_anchor + Vector(( 0.00, 0.46, -0.46)), 0.012, 0.008,  0.00),
        ],
        # Left flared ponytail wave
        [
            (pt_anchor + Vector(( 0.04, 0.00,  0.00)), 0.132, 0.058, -0.32),
            (pt_anchor + Vector(( 0.18, 0.18,  0.06)), 0.142, 0.062, -0.42),
            (pt_anchor + Vector(( 0.26, 0.30, -0.14)), 0.118, 0.050, -0.48),
            (pt_anchor + Vector(( 0.24, 0.34, -0.36)), 0.056, 0.024, -0.52),
            (pt_anchor + Vector(( 0.28, 0.36, -0.46)), 0.010, 0.006, -0.55),
        ],
        # Right flared ponytail wave
        [
            (pt_anchor + Vector((-0.04, 0.00,  0.00)), 0.132, 0.058,  0.32),
            (pt_anchor + Vector((-0.18, 0.18,  0.06)), 0.142, 0.062,  0.42),
            (pt_anchor + Vector((-0.26, 0.30, -0.14)), 0.118, 0.050,  0.48),
            (pt_anchor + Vector((-0.24, 0.34, -0.36)), 0.056, 0.024,  0.52),
            (pt_anchor + Vector((-0.28, 0.36, -0.46)), 0.010, 0.006,  0.55),
        ],
        # Upper spiked crest flip
        [
            (pt_anchor + Vector(( 0.00, 0.02,  0.05)), 0.115, 0.052,  0.00),
            (pt_anchor + Vector(( 0.04, 0.24,  0.24)), 0.118, 0.052, -0.12),
            (pt_anchor + Vector(( 0.06, 0.42,  0.20)), 0.064, 0.028, -0.18),
            (pt_anchor + Vector(( 0.08, 0.50,  0.14)), 0.010, 0.006, -0.20),
        ],
        # Lower cascading under-plume
        [
            (pt_anchor + Vector(( 0.00, 0.02, -0.04)), 0.128, 0.056,  0.00),
            (pt_anchor + Vector(( 0.00, 0.20, -0.18)), 0.132, 0.056,  0.00),
            (pt_anchor + Vector(( 0.00, 0.28, -0.42)), 0.086, 0.036,  0.00),
            (pt_anchor + Vector(( 0.00, 0.32, -0.56)), 0.012, 0.007,  0.00),
        ],
    ]
    for idx, ps in enumerate(ponytail_strands):
        head_parts.append(kit.create_ribbon_hair_strand(f"CyanPonytail_{idx}", ps, m_hair, v_start=0.06, v_end=0.98))

    head_obj = kit.join_objects_into(head_parts[0], head_parts[1:], "NPC_Roy_Head")

    # --- BODY ---
    body_parts = []
    neck_obj = kit.create_loft_object("Neck", [
        (Vector((0.0, 0.026, 1.24)), Vector((0.098, 0.0, 0.0)), Vector((0.0, 0.094, 0.0))),
        (Vector((0.0, 0.030, 1.46)), Vector((0.090, 0.0, 0.0)), Vector((0.0, 0.088, 0.0))),
    ], m_skin)

    # Signature Black Cyber High-Collar with Yellow "69" Trim!
    body_parts.append(kit.create_loft_object("Cyber_Collar", [
        (Vector((0.0, 0.0, 1.24)), Vector((0.155, 0.0, 0.0)), Vector((0.0, 0.142, 0.0))),
        (Vector((0.0, 0.0, 1.38)), Vector((0.118, 0.0, 0.0)), Vector((0.0, 0.112, 0.0))),
    ], m_black))
    body_parts.append(kit.create_rounded_box("Collar_69_Plate", (0.0, -0.134, 1.315), (0.088, 0.022, 0.050), m_yellow, bevel_width=0.005))
    body_parts.append(kit.create_rounded_box("Collar_69_Cut", (0.0, -0.142, 1.315), (0.046, 0.012, 0.022), m_black, bevel_width=0.003))

    # Exposed athletic midriff waist (slimmer feminine hourglass waist)
    body_parts.append(kit.create_loft_object("Waist_Skin", [
        (Vector((0.0, 0.002, 0.78)), Vector((0.188, 0.0, 0.0)), Vector((0.0, 0.148, 0.0))),
        (Vector((0.0, 0.000, 0.96)), Vector((0.176, 0.0, 0.0)), Vector((0.0, 0.140, 0.0))),
    ], m_skin))

    # Crisp White Fitted Crop Tank Top with sculpted feminine bust contour!
    tank_rings = [
        (Vector((0.0, 0.000, 0.94)), Vector((0.198, 0.0, 0.0)), Vector((0.0, 0.158, 0.0))),
        (Vector((0.0, -0.010, 1.08)), Vector((0.228, 0.0, 0.0)), Vector((0.0, 0.186, 0.0))),
        (Vector((0.0, -0.004, 1.23)), Vector((0.212, 0.0, 0.0)), Vector((0.0, 0.170, 0.0))),
    ]
    body_parts.append(kit.create_feminine_torso_loft(
        "White_TankTop", tank_rings, m_white,
        bust_z=1.088, bust_proj=0.060, bust_spread=0.086, bust_h=0.084, bust_w=0.108, cleft_depth=0.30,
    ))
    # Black shoulder harness straps contoured flush from collarbone over bust + hip cross-straps
    for side in (-1.0, 1.0):
        body_parts.append(kit.create_rounded_box(f"CyberStrap_{side}", (side * 0.156, -0.172, 1.198), (0.040, 0.026, 0.19), m_black, rot_euler=(-0.25, 0.0, side * 0.22), bevel_width=0.006))
        body_parts.append(kit.create_rounded_box(f"CyberStrapBack_{side}", (side * 0.152, 0.148, 1.21), (0.040, 0.026, 0.19), m_black, rot_euler=( 0.18, 0.0, side * 0.22), bevel_width=0.006))
        body_parts.append(kit.create_rounded_box(f"HipHarness_{side}", (side * 0.160, -0.156, 0.84), (0.024, 0.020, 0.14), m_black, rot_euler=(0.0, 0.0, side * -0.45), bevel_width=0.004))

    # Bare Athletic Arms (smooth multi-ring loft) + Snug Black/Yellow "HUGE" Armband + Black Fingerless Tactical Gloves
    AZ = 1.23
    for side in (1.0, -1.0):
        body_parts.append(kit.create_ellipsoid(f"Shoulder_{side}", (side * 0.198, 0.0, AZ), (0.094, 0.092, 0.092), m_skin))
        body_parts.append(kit.create_loft_object(f"Arm_{side}", [
            (Vector((side * 0.18, 0.0, AZ)), Vector((0.0, 0.086, 0.0)), Vector((0.0, 0.0, 0.086 * side))),
            (Vector((side * 0.28, 0.0, AZ)), Vector((0.0, 0.082, 0.0)), Vector((0.0, 0.0, 0.082 * side))),
            (Vector((side * 0.38, 0.0, AZ)), Vector((0.0, 0.078, 0.0)), Vector((0.0, 0.0, 0.078 * side))),
            (Vector((side * 0.48, 0.0, AZ)), Vector((0.0, 0.076, 0.0)), Vector((0.0, 0.0, 0.076 * side))),
            (Vector((side * 0.58, 0.0, AZ)), Vector((0.0, 0.072, 0.0)), Vector((0.0, 0.0, 0.072 * side))),
            (Vector((side * 0.72, 0.0, AZ)), Vector((0.0, 0.068, 0.0)), Vector((0.0, 0.0, 0.068 * side))),
        ], m_skin))
        # Snug Black & Yellow "HUGE" armband positioned cleanly on upper arm (zero shoulder stretch!)
        if side < 0:
            body_parts.append(kit.create_torus_ring("Huge_Armband_Top", (side * 0.445, 0.0, AZ), 0.082, 0.018, m_black, rot_euler=(0.0, math.pi * 0.5, 0.0)))
            body_parts.append(kit.create_torus_ring("Huge_Armband_Mid", (side * 0.470, 0.0, AZ), 0.084, 0.016, m_yellow, rot_euler=(0.0, math.pi * 0.5, 0.0)))
            body_parts.append(kit.create_torus_ring("Huge_Armband_Bot", (side * 0.495, 0.0, AZ), 0.082, 0.018, m_black, rot_euler=(0.0, math.pi * 0.5, 0.0)))
        else:
            body_parts.append(kit.create_torus_ring("LeftArmBand", (side * 0.56, 0.0, AZ), 0.078, 0.016, m_black, rot_euler=(0.0, math.pi * 0.5, 0.0)))

        # Black Fingerless Tactical Gloves
        body_parts.append(kit.create_rounded_box(f"TacGlove_{side}", (side * 0.78, -0.004, AZ), (0.130, 0.156, 0.124), m_black, bevel_width=0.022))
        body_parts.append(kit.create_ellipsoid(f"GloveCutout_{side}", (side * 0.78, -0.004, AZ + 0.056), (0.036, 0.042, 0.014), m_skin))
        body_parts.append(kit.create_ellipsoid(f"Fingers_{side}", (side * 0.87, -0.004, AZ - 0.005), (0.058, 0.068, 0.052), m_skin))

    # Black Tactical Shorts with Yellow Vertical Side Stripes & Cargo Pockets!
    body_parts.append(kit.create_loft_object("Black_ShortsPelvis", [
        (Vector((0.0, 0.002, 0.56)), Vector((0.252, 0.0, 0.0)), Vector((0.0, 0.200, 0.0))),
        (Vector((0.0, 0.004, 0.72)), Vector((0.246, 0.0, 0.0)), Vector((0.0, 0.194, 0.0))),
        (Vector((0.0, 0.002, 0.80)), Vector((0.214, 0.0, 0.0)), Vector((0.0, 0.170, 0.0))),
    ], m_black))

    for side in (1.0, -1.0):
        body_parts.append(kit.create_loft_object(f"ShortLeg_{side}", [
            (Vector((side * 0.148, 0.002, 0.68)), Vector((0.128, 0.0, 0.0)), Vector((0.0, -0.128, 0.0))),
            (Vector((side * 0.150, 0.002, 0.51)), Vector((0.124, 0.0, 0.0)), Vector((0.0, -0.124, 0.0))),
        ], m_black))
        # Iconic bright yellow vertical side stripe on shorts!
        body_parts.append(kit.create_rounded_box(f"YellowStripe_{side}", (side * 0.268, 0.0, 0.64), (0.024, 0.046, 0.24), m_yellow, bevel_width=0.006))
        body_parts.append(kit.create_rounded_box(f"ShortPocket_{side}", (side * 0.228, -0.088, 0.59), (0.068, 0.052, 0.112), m_grey, bevel_width=0.010))

        # Bare thighs -> High black tactical stockings/boots with yellow soles
        body_parts.append(kit.create_loft_object(f"ThighSkin_{side}", [
            (Vector((side * 0.150, 0.000, 0.52)), Vector((0.104, 0.0, 0.0)), Vector((0.0, -0.106, 0.0))),
            (Vector((side * 0.152, 0.000, 0.36)), Vector((0.094, 0.0, 0.0)), Vector((0.0, -0.096, 0.0))),
        ], m_skin))
        body_parts.append(kit.create_loft_object(f"TacBoot_{side}", [
            (Vector((side * 0.152,  0.000, 0.370)), Vector((0.100, 0.0, 0.0)), Vector((0.0, -0.102, 0.0))),
            (Vector((side * 0.152,  0.000, 0.200)), Vector((0.098, 0.0, 0.0)), Vector((0.0, -0.100, 0.0))),
            (Vector((side * 0.152, -0.016, 0.120)), Vector((0.112, 0.0, 0.0)), Vector((0.0, -0.132, 0.0))),
            (Vector((side * 0.152, -0.056, 0.072)), Vector((0.126, 0.0, 0.0)), Vector((0.0, -0.178, 0.0))),
            (Vector((side * 0.152, -0.062, 0.036)), Vector((0.130, 0.0, 0.0)), Vector((0.0, -0.186, 0.0))),
        ], m_black))
        body_parts.append(kit.create_torus_ring(f"BootTrim_{side}", (side * 0.152, 0.0, 0.365), 0.102, 0.014, m_yellow))
        body_parts.append(kit.create_loft_object(f"BootSole_{side}", [
            (Vector((side * 0.152, -0.062, 0.040)), Vector((0.136, 0.0, 0.0)), Vector((0.0, -0.192, 0.0))),
            (Vector((side * 0.152, -0.062, 0.003)), Vector((0.132, 0.0, 0.0)), Vector((0.0, -0.188, 0.0))),
        ], m_yellow))

    body_obj = kit.join_objects_into(neck_obj, body_parts, "NPC_Roy_Body")
    export_npc_with_kit(scene, head_obj, body_obj, "NPC_Roy_Veteran")


if __name__ == "__main__":
    print("=== BUILDING 3 CUSTOM CHIBI ANIME NPCS (ELENA, MAYA, ROY) ===")
    build_elena_yellow69()
    build_maya_pandora()
    build_roy_cyan69()
    print("=== ALL 3 CUSTOM CHIBI ANIME NPCS EXPORTED & RENDERED! ===")
