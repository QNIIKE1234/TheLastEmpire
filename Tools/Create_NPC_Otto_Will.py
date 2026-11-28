import sys
import os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import bpy
import bmesh
import math
import shutil
import time
import numpy as np
from mathutils import Vector, Euler
import ChibiAnimeKit as kit

NPC_OUT_DIR = os.path.join(kit.OUT_DIR, "NPCs")
TMP_OUT_DIR = os.path.join(os.path.dirname(os.path.abspath(__file__)), "_tmp_npc_otto_export")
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
    orig_out = kit.OUT_DIR
    kit.OUT_DIR = TMP_OUT_DIR
    try:
        kit.build_rig_animate_and_export(scene, head_obj, body_obj, base_name)
    finally:
        kit.OUT_DIR = orig_out

    # Render an orthographic side-profile close-up of the head so we can QA the exact side silhouette!
    try:
        cam = scene.camera
        if cam is not None:
            cam.location = Vector((-4.5, 0.04, 1.66))
            cam.rotation_euler = Euler((math.radians(90.0), 0.0, math.radians(-90.0)), 'XYZ')
            cam.data.type = 'ORTHO'
            cam.data.ortho_scale = 1.25
            side_tmp = os.path.join(TMP_OUT_DIR, f"{base_name}_Preview_Side.png")
            scene.render.filepath = side_tmp
            bpy.ops.render.render(write_still=True)
    except Exception as e:
        print(f"[SidePreview] Warning: {e}")

    for suffix in ("_Rigged.fbx", "_Source.blend", "_Preview.png", "_Preview_Back.png", "_Preview_Top.png", "_Preview_Side.png"):
        src = os.path.join(TMP_OUT_DIR, f"{base_name}{suffix}")
        dst = os.path.join(NPC_OUT_DIR, f"{base_name}{suffix}")
        if os.path.exists(src):
            _copy_with_retry(src, dst)


# ==============================================================================
#  NPC_Otto_Gunsmith — Swashbuckler / Pirate Artisan Male (Will Turner Reference)
#  Long dark wavy hair tied in a low ponytail, light goatee/mustache,
#  billowy cream linen shirt, weathered taupe waistcoat, diagonal leather baldric
#  with silver buckle, wide waist belt, dark trousers & rugged leather boots.
# ==============================================================================

def generate_otto_face_texture():
    W, H = 1024, 1024
    aa = 0.0020
    us = np.linspace(0.0, 1.0, W, dtype=np.float32)
    vs = np.linspace(0.0, 1.0, H, dtype=np.float32)
    U, V = np.meshgrid(us, vs)

    canvas = np.ones((H, W, 4), dtype=np.float32)
    SKIN_BASE   = (0.955, 0.775, 0.655)
    SKIN_WARM   = (0.890, 0.660, 0.525)
    SKIN_SHADOW = (0.775, 0.530, 0.405)
    BEARD_COL   = (0.145, 0.098, 0.072)
    STUBBLE_COL = (0.420, 0.295, 0.230)

    canvas[..., 0], canvas[..., 1], canvas[..., 2] = SKIN_BASE
    # Soft forehead shadow & warm jaw contour
    kit.alpha_blend(canvas, kit.smoothstep(0.68, 0.90, V) * 0.18, SKIN_SHADOW)
    kit.alpha_blend(canvas, kit.smoothstep(0.24, 0.06, V) * 0.16, SKIN_WARM)

    # Subtle masculine cheekbone warmth (not girly pink blush)
    for side in (-1.0, 1.0):
        d_ch = np.hypot((U - (0.5 + side * 0.205)) / 0.075, (V - 0.345) / 0.032)
        kit.alpha_blend(canvas, (1.0 - kit.smoothstep(0.20, 1.0, d_ch)) * 0.16, SKIN_WARM)

    # Crisp anime masculine nose bridge shadow (positioned for anime chibi face proportions)
    nose_pts = [(0.496, 0.415), (0.490, 0.365), (0.508, 0.360)]
    d_n = kit.polyline_sdf(U, V, nose_pts, [0.0038, 0.0082, 0.0055])
    kit.alpha_blend(canvas, (1.0 - kit.smoothstep(-aa * 2, aa * 2, d_n)) * 0.42, SKIN_SHADOW)

    # Sharp Handsome Warm-Espresso Anime Chibi Eyes (bigger & positioned slightly lower like ref!)
    for side in (-1.0, 1.0):
        cx = 0.5 + side * 0.156
        cy = 0.442
        ex = (U - cx) * side
        ey = V - cy

        # Crisp expressive anime chibi eye aperture
        r_eye = np.hypot(ex / 0.084, ey / 0.062)
        eye_mask = 1.0 - kit.smoothstep(1.0 - aa / 0.084, 1.0 + aa / 0.084, r_eye)
        kit.alpha_blend(canvas, eye_mask, (0.992, 0.990, 0.988))
        kit.alpha_blend(canvas, eye_mask * kit.smoothstep(0.030, 0.060, ey) * 0.28, (0.72, 0.68, 0.66))

        rx_i, ry_i = 0.048, 0.056
        r_iris = np.hypot(ex / rx_i, (ey + 0.002) / ry_i)
        iris_mask = eye_mask * (1.0 - kit.smoothstep(1.0 - aa / rx_i, 1.0 + aa / rx_i, r_iris))

        # Deep warm espresso-amber iris gradient
        v_grad = np.clip((ey + ry_i) / (2.0 * ry_i), 0.0, 1.0)
        iris_r = np.clip(0.48 - 0.28 * np.power(v_grad, 1.1), 0.0, 1.0)
        iris_g = np.clip(0.30 - 0.19 * np.power(v_grad, 1.1), 0.0, 1.0)
        iris_b = np.clip(0.17 - 0.11 * np.power(v_grad, 1.1), 0.0, 1.0)
        m_i = iris_mask[..., None]
        canvas[..., 0:1] = canvas[..., 0:1] * (1.0 - m_i) + iris_r[..., None] * m_i
        canvas[..., 1:2] = canvas[..., 1:2] * (1.0 - m_i) + iris_g[..., None] * m_i
        canvas[..., 2:3] = canvas[..., 2:3] * (1.0 - m_i) + iris_b[..., None] * m_i

        # Warm amber lower catch-glow + crisp dark rim + center pupil
        r_glow = np.hypot(ex / (rx_i * 0.70), (ey + 0.022) / (ry_i * 0.36))
        kit.alpha_blend(canvas, iris_mask * (1.0 - kit.smoothstep(0.25, 1.0, r_glow)) * 0.58, (0.82, 0.56, 0.28))
        kit.alpha_blend(canvas, iris_mask * kit.smoothstep(0.80, 0.96, r_iris) * 0.92, (0.08, 0.04, 0.025))
        r_pupil = np.hypot(ex / 0.019, (ey + 0.002) / 0.022)
        kit.alpha_blend(canvas, iris_mask * (1.0 - kit.smoothstep(0.82, 1.05, r_pupil)), (0.05, 0.03, 0.02))

        # Crisp anime specular catchlight
        r_hi1 = np.hypot((ex - 0.017) / 0.013, (ey - 0.017) / 0.012)
        kit.alpha_blend(canvas, eye_mask * (1.0 - kit.smoothstep(0.72, 1.02, r_hi1)), (1.0, 0.98, 0.96))
        r_hi2 = np.hypot((ex + 0.015) / 0.006, (ey + 0.015) / 0.006)
        kit.alpha_blend(canvas, eye_mask * (1.0 - kit.smoothstep(0.72, 1.02, r_hi2)), (0.98, 0.94, 0.90))

        # Bold crisp anime upper eyelid line
        u_lid_pts = [
            (cx + side * (-0.084), cy + 0.006),
            (cx + side * (-0.034), cy + 0.052),
            (cx + side * ( 0.026), cy + 0.058),
            (cx + side * ( 0.084), cy + 0.028),
        ]
        d_ul = kit.polyline_sdf(U, V, u_lid_pts, [0.0050, 0.0125, 0.0135, 0.0060])
        kit.alpha_blend(canvas, 1.0 - kit.smoothstep(-aa, aa, d_ul), (0.06, 0.04, 0.03))

        # Subtle lower eyelid crease
        l_lid_pts = [
            (cx + side * (-0.056), cy - 0.050),
            (cx + side * ( 0.006), cy - 0.060),
            (cx + side * ( 0.062), cy - 0.046),
        ]
        d_ll = kit.polyline_sdf(U, V, l_lid_pts, [0.0022, 0.0034, 0.0022])
        kit.alpha_blend(canvas, (1.0 - kit.smoothstep(-aa, aa, d_ll)) * 0.65, (0.14, 0.09, 0.07))

        # Bold expressive masculine eyebrows
        brow_pts = [
            (cx + side * (-0.088), cy + 0.092),
            (cx + side * (-0.014), cy + 0.106),
            (cx + side * ( 0.054), cy + 0.110),
            (cx + side * ( 0.096), cy + 0.094),
        ]
        d_br = kit.polyline_sdf(U, V, brow_pts, [0.0085, 0.0135, 0.0120, 0.0045])
        kit.alpha_blend(canvas, 1.0 - kit.smoothstep(-aa, aa, d_br), BEARD_COL)

    # Clean-shaven confident slight half-smile mouth (positioned cleanly above V-chin)
    mouth_pts = [
        (0.452, 0.268),
        (0.484, 0.262),
        (0.518, 0.265),
        (0.554, 0.278),
    ]
    d_m = kit.polyline_sdf(U, V, mouth_pts, [0.0028, 0.0046, 0.0046, 0.0030])
    kit.alpha_blend(canvas, 1.0 - kit.smoothstep(-aa, aa, d_m), (0.36, 0.16, 0.13))

    path = os.path.join(kit.TEX_DIR, "NPC_Otto_Face.png")
    return kit.save_rgba_array_to_png(canvas, path, "NPC_Otto_Face.png")


def _sample_profile(t, pts):
    """Smooth piecewise-cubic Hermite interpolation along sorted (t_i, val_i) control points."""
    if t <= pts[0][0]:
        return pts[0][1]
    if t >= pts[-1][0]:
        return pts[-1][1]
    for i in range(len(pts) - 1):
        t0, v0 = pts[i]
        t1, v1 = pts[i + 1]
        if t0 <= t <= t1:
            u = (t - t0) / max(1e-6, t1 - t0)
            # Smoothstep blend with Catmull-Rom tangents for silky C1 profile
            u2 = u * u
            u3 = u2 * u
            m0 = (v1 - pts[max(0, i - 1)][1]) / max(1e-6, t1 - pts[max(0, i - 1)][0]) * (t1 - t0)
            m1 = (pts[min(len(pts) - 1, i + 2)][1] - v0) / max(1e-6, pts[min(len(pts) - 1, i + 2)][0] - t0) * (t1 - t0)
            h00 = 2 * u3 - 3 * u2 + 1
            h10 = u3 - 2 * u2 + u
            h01 = -2 * u3 + 3 * u2
            h11 = u3 - u2
            return h00 * v0 + h10 * m0 * 0.65 + h01 * v1 + h11 * m1 * 0.65
    return pts[-1][1]


def create_stylized_ear(name, side, base_pos, mat_skin):
    """Creates a clean C-shaped sculpted anime ear (curved outer rim + soft inner hollow) like the user's sketch."""
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=24, v_segments=18, radius=1.0)
    for v in bm.verts:
        x, y, z = v.co.x, v.co.y, v.co.z
        # Flatten into ear thickness (X), elongate vertically (Z), sweep slightly back at top (Y)
        ex = x * 0.026
        ey = y * 0.056 + 0.016 * z
        ez = z * 0.088
        # Taper lower earlobe slightly narrower & softer
        if z < 0.0:
            ey *= (1.0 - 0.25 * (-z))
        # Subtle inner concha concave dimple on outer face
        if x * side > 0.15:
            d_in = math.hypot((y + 0.12) / 0.52, (z + 0.05) / 0.52)
            if d_in < 1.0:
                ex -= side * 0.014 * ((1.0 - d_in * d_in) ** 1.5)
        v.co = Vector((ex, ey, ez))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.location = Vector(base_pos)
    obj.rotation_euler = Euler((0.12, side * -0.18, side * 0.28), 'XYZ')
    obj.data.materials.append(mat_skin)
    for poly in obj.data.polygons:
        poly.use_smooth = True
    return obj


def create_anime_rpg_v_head(hz, mat_face_tex, mat_skin):
    """
    Profile-driven Chibi Anime Head matching the user's EXACT hand-drawn side profile + Fantasy-RPG front view:
    - Generous rounded back/top cranium
    - Smooth sloped forehead -> distinct cute anime button nose -> subtle mouth indent -> full vertical lower cheek/chin puff
    - Crisp FLAT / near-horizontal jaw underside running straight back into a slightly back-set vertical neck!
    - Clean front silhouette: soft vertical cheeks -> compact rounded-V anime chin (NOT a balloon sphere!)
    """
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=72, v_segments=56, radius=1.0)
    uv_layer = bm.loops.layers.uv.new("UVMap")

    # Side-profile front silhouette curve y_front(z) in Blender coords (-Y = Forward!)
    # Measured directly from the user's side-profile sketch (z in [-1.0 bottom .. +1.0 top]):
    FRONT_PROFILE = [
        (-1.00, -0.02),  # Under-jaw center meeting neck
        (-0.92, -0.24),  # Flat jaw underside stretching forward
        (-0.78, -0.335), # Crisp rounded chin corner (90° turn upward!)
        (-0.54, -0.362), # Full cute chibi lower cheek / chin front (vertical, NOT receding!)
        (-0.34, -0.342), # Gentle mouth/philtrum indent just below nose
        (-0.18, -0.352), # Base of nose bridge
        ( 0.05, -0.335), # Eye / brow plane (smooth clean anime slope)
        ( 0.36, -0.302), # Forehead gently sloping backward toward crown
        ( 0.68, -0.228), # Upper hairline curve
        ( 0.90, -0.105), # Front crown curve
        ( 1.00,  0.045), # Crown apex shifted slightly toward back of skull
    ]

    # Side-profile back cranium curve y_back(z) (+Y = Back!)
    BACK_PROFILE = [
        (-1.00,  0.04),  # Under-jaw / neck join
        (-0.92,  0.17),  # Underside of jaw rising slightly toward back of neck
        (-0.75,  0.275), # Lower nape curve
        (-0.45,  0.370), # Lower back skull rounding out generously
        (-0.10,  0.418), # Fullest back cranium (just behind ear level!)
        ( 0.28,  0.408), # Upper-back skull dome
        ( 0.65,  0.330), # Upper-back crown
        ( 0.90,  0.195), # Crown top-back
        ( 1.00,  0.045), # Meets crown apex smoothly
    ]

    # Front-view half-width curve x_half(z) (vertical anime cheeks -> soft jaw curve -> gentle rounded-V chin!)
    WIDTH_PROFILE = [
        (-1.00,  0.000),
        (-0.94,  0.125), # Clean tapered anime chin width (no boxy flat bottom!)
        (-0.78,  0.270), # Soft angled anime jaw
        (-0.52,  0.356), # Full cute lower cheeks
        (-0.20,  0.374), # Mid-cheek / eye level
        ( 0.15,  0.370), # Straight clean temples
        ( 0.55,  0.326), # Upper head rounding smoothly
        ( 0.85,  0.200),
        ( 1.00,  0.000),
    ]

    head_half_h = 0.360

    for v in bm.verts:
        sx, sy, sz = v.co.x, v.co.y, v.co.z
        r_xy = math.hypot(sx, sy)
        if r_xy > 1e-6:
            ux = sx / r_xy  # cos(angle) in [-1, 1]
            uy = sy / r_xy  # sin(angle) in [-1, 1] (-1 = straight front, +1 = straight back)
        else:
            ux, uy = 0.0, 0.0

        # Sample exact front, back & half-width bounds at this vertical slice sz
        yf = _sample_profile(sz, FRONT_PROFILE)
        yb = _sample_profile(sz, BACK_PROFILE)
        xh = _sample_profile(sz, WIDTH_PROFILE)

        y_mid = 0.5 * (yf + yb)
        y_rad = max(0.002, 0.5 * (yb - yf))

        # Superellipse-blended cross-section: flatter front face & crisp anime cheeks, smooth round back cranium!
        # On front half (uy < 0), use mild superellipse (p=2.35) so the front face plane is cleanly flattened!
        if uy < 0.0:
            p = 2.35
            ax = abs(ux)
            ay = abs(uy)
            norm = (ax ** p + ay ** p) ** (1.0 / p)
            ex = ux / max(1e-6, norm)
            ey = uy / max(1e-6, norm)
        else:
            ex, ey = ux, uy

        # Smooth pole closing near top (+1) and bottom (-1)
        pole_scale = min(1.0, r_xy / max(1e-6, math.sqrt(max(0.0, 1.0 - sz * sz))))
        vx = ex * xh * pole_scale
        vy = y_mid + ey * y_rad * pole_scale
        vz = hz + sz * head_half_h

        # Crisp FLAT JAW UNDERSIDE in side profile, while curving gently upward at outer left/right cheeks in front view!
        if sz < -0.74:
            t_flat = min(1.0, (-sz - 0.74) / 0.26)
            y_norm = max(-1.0, min(1.0, (vy + 0.34) / 0.56))
            x_curve_up = 0.046 * ((vx / 0.36) ** 2)
            flat_z = (hz - 0.338) + 0.028 * max(0.0, y_norm) + x_curve_up
            vz = vz * (1.0 - t_flat * 0.90) + flat_z * (t_flat * 0.90)

        # Cute soft-rounded anime button nose sticking cleanly forward on the center silhouette (matches sketch!)
        if uy < -0.35 and r_xy > 0.2:
            nx = vx / 0.058
            nz = (sz + 0.145) / 0.125
            if nz < 0.0:
                nz *= 1.18
            d_nose = math.hypot(nx, nz)
            if d_nose < 1.0:
                nose_bump = ((1.0 - d_nose * d_nose) ** 1.45) * 0.025 * max(0.0, (-uy - 0.35) / 0.65)
                vy -= nose_bump

        # Slight cute lower-cheek / mouth softness so the 3/4 view matches the side drawing seamlessly
        if uy < -0.15 and -0.82 < sz < -0.30:
            cheek_f = math.exp(-((sz + 0.54) / 0.22) ** 2) * max(0.0, (-uy - 0.15) / 0.85)
            side_f = math.exp(-((abs(ux) - 0.65) / 0.32) ** 2)
            vy -= 0.012 * cheek_f * side_f
            vx += (1.0 if vx >= 0 else -1.0) * 0.010 * cheek_f * side_f

        v.co = Vector((vx, vy, vz))

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)

    for f in bm.faces:
        center = f.calc_center_median()
        if center.y <= 0.03:
            f.material_index = 0
            for lp in f.loops:
                co = lp.vert.co
                theta = math.atan2(co.x, max(0.01, -co.y))
                u = 0.5 + (theta / (0.50 * math.pi)) * 0.46
                v_uv = 0.5 + ((co.z - hz) / 0.365) * 0.44
                lp[uv_layer].uv = (max(0.01, min(0.99, u)), max(0.01, min(0.99, v_uv)))
        else:
            f.material_index = 1
            for lp in f.loops:
                lp[uv_layer].uv = (0.04, 0.04)

    m_head = bpy.data.meshes.new("Otto_AnimeV_Head")
    bm.to_mesh(m_head)
    bm.free()
    head_base = bpy.data.objects.new("Otto_AnimeV_Head", m_head)
    bpy.context.collection.objects.link(head_base)
    head_base.data.materials.append(mat_face_tex)
    head_base.data.materials.append(mat_skin)
    for poly in head_base.data.polygons:
        poly.use_smooth = True
    return head_base


def build_otto_pirate_artisan():
    scene = kit.reset_scene()
    img_face = generate_otto_face_texture()
    img_hair = kit.generate_hair_gradient_texture(
        os.path.join(kit.TEX_DIR, "NPC_Otto_Hair.png"), "NPC_Otto_Hair.png",
        root_rgb=(0.055, 0.036, 0.028),
        mid_rgb=(0.135, 0.092, 0.068),
        tip_rgb=(0.085, 0.055, 0.040),
        hi_rgb=(0.460, 0.355, 0.275),
        band_v=0.46, band_strength=0.42
    )

    m_face      = kit.make_mat("Otto_Face_Tex",    (1.0, 1.0, 1.0, 1.0), roughness=0.90, specular=0.03, image=img_face)
    m_skin      = kit.make_mat("Otto_Skin",        (0.955, 0.775, 0.655, 1.0), roughness=0.90, specular=0.03)
    m_hair      = kit.make_mat("Otto_Hair",        (1.0, 1.0, 1.0, 1.0), roughness=0.72, specular=0.10, image=img_hair)
    m_cream     = kit.make_mat("Otto_LinenShirt",  (0.925, 0.895, 0.835, 1.0), roughness=0.92, specular=0.03)
    m_cream_shd = kit.make_mat("Otto_LinenCuff",   (0.840, 0.800, 0.730, 1.0), roughness=0.92, specular=0.03)
    m_vest      = kit.make_mat("Otto_TaupeVest",   (0.510, 0.470, 0.400, 1.0), roughness=0.90, specular=0.04)
    m_vest_trim = kit.make_mat("Otto_VestTrim",    (0.360, 0.325, 0.268, 1.0), roughness=0.90, specular=0.04)
    m_leather   = kit.make_mat("Otto_DarkLeather", (0.105, 0.075, 0.058, 1.0), roughness=0.68, specular=0.10)
    m_boot      = kit.make_mat("Otto_BrownBoot",   (0.175, 0.115, 0.078, 1.0), roughness=0.78, specular=0.08)
    m_pants     = kit.make_mat("Otto_NavyPants",   (0.115, 0.145, 0.195, 1.0), roughness=0.90, specular=0.04)
    m_silver    = kit.make_mat("Otto_PewterBuckle",(0.680, 0.705, 0.735, 1.0), roughness=0.38, metallic=0.72, specular=0.25)
    m_cord      = kit.make_mat("Otto_NeckCord",    (0.080, 0.065, 0.055, 1.0), roughness=0.88, specular=0.04)

    # ==========================================================================
    #  HEAD + ANIME V-JAW CHIBI FACE + WAVY BANGS & LOW PONYTAIL!
    # ==========================================================================
    head_parts = []
    HZ = 1.69
    head_parts.append(create_anime_rpg_v_head(HZ, m_face, m_skin))

    # Sculpted C-shaped stylized anime ears positioned slightly back (matching user's side sketch!)
    for side in (1.0, -1.0):
        head_parts.append(create_stylized_ear(
            f"Ear_{side}", side, (side * 0.376, 0.068, HZ - 0.068), m_skin
        ))

    # Sleek crown hair shell fitted to the fuller back cranium (zero chin or cheek bleed!)
    head_parts.append(kit.create_hair_crown_shell(
        HZ, m_hair, rx_base=0.398, ry_base=0.395, rz_base=0.366, cutout_z=0.66, y_shift=0.072, z_shift=0.056
    ))

    # 1. Smooth Sleek Swept-Back Wavy Crown Locks (hugs the fuller back cranium smoothly!)
    top_waves = [
        # Center-left brushed-back wave
        [
            (Vector((-0.07, -0.24, HZ + 0.30)), 0.044, 0.016,  0.10),
            (Vector((-0.06, -0.02, HZ + 0.39)), 0.080, 0.024,  0.06),
            (Vector((-0.05,  0.24, HZ + 0.35)), 0.086, 0.026,  0.04),
            (Vector((-0.03,  0.43, HZ + 0.12)), 0.080, 0.026,  0.02),
            (Vector(( 0.00,  0.43, HZ - 0.13)), 0.064, 0.022,  0.00),
        ],
        # Center-right brushed-back wave
        [
            (Vector(( 0.07, -0.24, HZ + 0.30)), 0.046, 0.016, -0.10),
            (Vector(( 0.06, -0.01, HZ + 0.39)), 0.082, 0.024, -0.08),
            (Vector(( 0.05,  0.24, HZ + 0.35)), 0.086, 0.026, -0.04),
            (Vector(( 0.03,  0.43, HZ + 0.12)), 0.080, 0.026, -0.02),
            (Vector(( 0.01,  0.43, HZ - 0.13)), 0.064, 0.022,  0.00),
        ],
        # Mid-left wave sweeping smoothly over temple toward low tie
        [
            (Vector((-0.18, -0.22, HZ + 0.27)), 0.044, 0.016,  0.32),
            (Vector((-0.28,  0.02, HZ + 0.29)), 0.080, 0.024,  0.48),
            (Vector((-0.33,  0.25, HZ + 0.18)), 0.084, 0.026,  0.44),
            (Vector((-0.24,  0.40, HZ - 0.02)), 0.074, 0.024,  0.26),
            (Vector((-0.05,  0.43, HZ - 0.14)), 0.058, 0.020,  0.10),
        ],
        # Mid-right wave sweeping smoothly over temple toward low tie
        [
            (Vector(( 0.18, -0.22, HZ + 0.27)), 0.044, 0.016, -0.32),
            (Vector(( 0.28,  0.02, HZ + 0.29)), 0.080, 0.024, -0.48),
            (Vector(( 0.33,  0.25, HZ + 0.18)), 0.084, 0.026, -0.44),
            (Vector(( 0.24,  0.40, HZ - 0.02)), 0.074, 0.024, -0.26),
            (Vector(( 0.05,  0.43, HZ - 0.14)), 0.058, 0.020, -0.10),
        ],
        # Outer-left side wave tucked smoothly behind ear to low tie (tapered start hides seam cleanly!)
        [
            (Vector((-0.24, -0.14, HZ + 0.21)), 0.014, 0.008,  0.58),
            (Vector((-0.37,  0.07, HZ + 0.12)), 0.072, 0.022,  0.74),
            (Vector((-0.37,  0.26, HZ - 0.01)), 0.074, 0.024,  0.62),
            (Vector((-0.23,  0.40, HZ - 0.11)), 0.064, 0.022,  0.30),
            (Vector((-0.05,  0.43, HZ - 0.14)), 0.052, 0.018,  0.10),
        ],
        # Outer-right side wave tucked smoothly behind ear to low tie (tapered start hides seam cleanly!)
        [
            (Vector(( 0.24, -0.14, HZ + 0.21)), 0.014, 0.008, -0.58),
            (Vector(( 0.37,  0.07, HZ + 0.12)), 0.072, 0.022, -0.74),
            (Vector(( 0.37,  0.26, HZ - 0.01)), 0.074, 0.024, -0.62),
            (Vector(( 0.23,  0.40, HZ - 0.11)), 0.064, 0.022, -0.30),
            (Vector(( 0.05,  0.43, HZ - 0.14)), 0.052, 0.018, -0.10),
        ],
    ]
    for idx, st in enumerate(top_waves):
        head_parts.append(kit.create_ribbon_hair_strand(f"SweptWave_{idx}", st, m_hair, v_start=0.06, v_end=0.92))

    # 2. Stylized Parted Wavy Forehead Bangs + Face-Framing Strands (frames the anime V-jaw face like reference!)
    loose_strands = [
        # Center-right sweeping wavy bang framing upper forehead cleanly above eyebrow
        [
            (Vector((-0.04, -0.22, HZ + 0.34)), 0.056, 0.022,  0.08),
            (Vector((-0.11, -0.32, HZ + 0.25)), 0.068, 0.024,  0.18),
            (Vector((-0.17, -0.33, HZ + 0.14)), 0.054, 0.018,  0.26),
            (Vector((-0.21, -0.31, HZ + 0.05)), 0.014, 0.006,  0.32),
        ],
        # Center-left sweeping wavy bang (asymmetric anime part)
        [
            (Vector(( 0.05, -0.22, HZ + 0.34)), 0.058, 0.022, -0.08),
            (Vector(( 0.14, -0.32, HZ + 0.24)), 0.070, 0.024, -0.20),
            (Vector(( 0.22, -0.31, HZ + 0.13)), 0.054, 0.018, -0.32),
            (Vector(( 0.26, -0.28, HZ + 0.03)), 0.014, 0.006, -0.40),
        ],
        # Crisp middle forehead wisp dipping gently between brows
        [
            (Vector((-0.02, -0.24, HZ + 0.33)), 0.038, 0.016,  0.02),
            (Vector(( 0.01, -0.33, HZ + 0.22)), 0.042, 0.016, -0.04),
            (Vector(( 0.03, -0.32, HZ + 0.12)), 0.024, 0.010, -0.08),
            (Vector(( 0.02, -0.31, HZ + 0.06)), 0.008, 0.004, -0.06),
        ],
        # Soft wavy front-right brow wisp (stray temple lock framing cheek)
        [
            (Vector((-0.15, -0.23, HZ + 0.30)), 0.042, 0.016,  0.24),
            (Vector((-0.27, -0.29, HZ + 0.17)), 0.046, 0.016,  0.46),
            (Vector((-0.34, -0.22, HZ + 0.03)), 0.034, 0.013,  0.64),
            (Vector((-0.32, -0.18, HZ - 0.10)), 0.012, 0.006,  0.70),
        ],
        # Soft wavy front-left temple lock curving past ear
        [
            (Vector(( 0.16, -0.23, HZ + 0.30)), 0.042, 0.016, -0.24),
            (Vector(( 0.29, -0.27, HZ + 0.16)), 0.046, 0.016, -0.50),
            (Vector(( 0.35, -0.17, HZ + 0.01)), 0.034, 0.013, -0.70),
            (Vector(( 0.34, -0.11, HZ - 0.13)), 0.022, 0.010, -0.78),
            (Vector(( 0.31, -0.09, HZ - 0.21)), 0.008, 0.004, -0.80),
        ],
        # Loose curly neck-framing strand behind right ear (-X, shifted behind ear so C-ear stays cleanly visible!)
        [
            (Vector((-0.33,  0.15, HZ + 0.04)), 0.036, 0.015,  0.76),
            (Vector((-0.39,  0.19, HZ - 0.10)), 0.042, 0.016,  0.80),
            (Vector((-0.35,  0.20, HZ - 0.24)), 0.036, 0.014,  0.72),
            (Vector((-0.38,  0.16, HZ - 0.36)), 0.022, 0.010,  0.65),
            (Vector((-0.34,  0.13, HZ - 0.44)), 0.008, 0.005,  0.60),
        ],
        # Loose curly neck-framing strand behind left ear (+X, shifted behind ear so C-ear stays cleanly visible!)
        [
            (Vector(( 0.33,  0.15, HZ + 0.04)), 0.036, 0.015, -0.76),
            (Vector(( 0.39,  0.19, HZ - 0.10)), 0.042, 0.016, -0.80),
            (Vector(( 0.35,  0.20, HZ - 0.24)), 0.036, 0.014, -0.72),
            (Vector(( 0.38,  0.16, HZ - 0.36)), 0.022, 0.010, -0.65),
            (Vector(( 0.34,  0.13, HZ - 0.44)), 0.008, 0.005, -0.60),
        ],
    ]
    for idx, st in enumerate(loose_strands):
        head_parts.append(kit.create_ribbon_hair_strand(f"LooseWave_{idx}", st, m_hair, v_start=0.08, v_end=0.98))

    # 3. Low Tied Wavy Ponytail at the Nape (shifted slightly back to sit cleanly on the fuller cranium!)
    pt_anchor = Vector((0.0, 0.435, HZ - 0.145))
    # Warm weathered tan leather hair-tie band so the tie pops crisply against dark hair!
    head_parts.append(kit.create_torus_ring(
        "LowPonytail_Tie", pt_anchor, 0.112, 0.028, m_vest, rot_euler=(0.82, 0.0, 0.0)
    ))
    head_parts.append(kit.create_torus_ring(
        "LowPonytail_Tie2", pt_anchor + Vector((0.0, 0.015, -0.030)), 0.106, 0.020, m_vest_trim, rot_euler=(0.82, 0.0, 0.0)
    ))

    # 7 Rich Layered S-Curve Wavy/Curly Low Ponytail Strands cascading down his back & peeking past neck!
    wavy_ponytail_strands = [
        # Center thick wavy main lock (bold S-wave!)
        [
            (pt_anchor + Vector(( 0.00,  0.00,  0.01)), 0.115, 0.056,  0.00),
            (pt_anchor + Vector(( 0.04,  0.12, -0.12)), 0.125, 0.058, -0.08),
            (pt_anchor + Vector((-0.05,  0.19, -0.28)), 0.112, 0.050,  0.12),
            (pt_anchor + Vector(( 0.05,  0.22, -0.44)), 0.074, 0.034, -0.12),
            (pt_anchor + Vector(( 0.01,  0.25, -0.56)), 0.012, 0.007,  0.00),
        ],
        # Left wavy curl flaring gently outward (visible peeking from front/3-4 angle!)
        [
            (pt_anchor + Vector(( 0.05,  0.00,  0.00)), 0.100, 0.048, -0.28),
            (pt_anchor + Vector(( 0.17,  0.08, -0.12)), 0.106, 0.048, -0.38),
            (pt_anchor + Vector(( 0.13,  0.14, -0.28)), 0.090, 0.040, -0.30),
            (pt_anchor + Vector(( 0.22,  0.16, -0.42)), 0.058, 0.026, -0.45),
            (pt_anchor + Vector(( 0.18,  0.18, -0.52)), 0.010, 0.006, -0.40),
        ],
        # Right wavy curl flaring gently outward (visible peeking from front/3-4 angle!)
        [
            (pt_anchor + Vector((-0.05,  0.00,  0.00)), 0.100, 0.048,  0.28),
            (pt_anchor + Vector((-0.17,  0.08, -0.12)), 0.106, 0.048,  0.38),
            (pt_anchor + Vector((-0.13,  0.14, -0.28)), 0.090, 0.040,  0.30),
            (pt_anchor + Vector((-0.22,  0.16, -0.42)), 0.058, 0.026,  0.45),
            (pt_anchor + Vector((-0.18,  0.18, -0.52)), 0.010, 0.006,  0.40),
        ],
        # Upper-back curly wave crest arching out from tie
        [
            (pt_anchor + Vector(( 0.00,  0.03,  0.03)), 0.095, 0.044,  0.00),
            (pt_anchor + Vector((-0.03,  0.17, -0.05)), 0.102, 0.046,  0.10),
            (pt_anchor + Vector(( 0.04,  0.25, -0.20)), 0.084, 0.036, -0.12),
            (pt_anchor + Vector((-0.02,  0.28, -0.36)), 0.048, 0.022,  0.10),
            (pt_anchor + Vector(( 0.02,  0.30, -0.46)), 0.010, 0.006,  0.00),
        ],
        # Outer-left curly tail flipping slightly forward toward shoulder (iconic pirate curl!)
        [
            (pt_anchor + Vector(( 0.07, -0.01, -0.02)), 0.076, 0.034, -0.52),
            (pt_anchor + Vector(( 0.22,  0.02, -0.14)), 0.078, 0.034, -0.60),
            (pt_anchor + Vector(( 0.26, -0.02, -0.26)), 0.058, 0.026, -0.66),
            (pt_anchor + Vector(( 0.20, -0.04, -0.35)), 0.012, 0.007, -0.62),
        ],
        # Outer-right curly tail flipping slightly forward toward shoulder!
        [
            (pt_anchor + Vector((-0.07, -0.01, -0.02)), 0.076, 0.034,  0.52),
            (pt_anchor + Vector((-0.22,  0.02, -0.14)), 0.078, 0.034,  0.60),
            (pt_anchor + Vector((-0.26, -0.02, -0.26)), 0.058, 0.026,  0.66),
            (pt_anchor + Vector((-0.20, -0.04, -0.35)), 0.012, 0.007,  0.62),
        ],
        # Deep under-tail wavy lock resting along spine
        [
            (pt_anchor + Vector(( 0.00, -0.01, -0.04)), 0.095, 0.044,  0.00),
            (pt_anchor + Vector(( 0.02,  0.08, -0.22)), 0.090, 0.040, -0.06),
            (pt_anchor + Vector((-0.03,  0.12, -0.40)), 0.064, 0.028,  0.08),
            (pt_anchor + Vector(( 0.00,  0.14, -0.52)), 0.010, 0.006,  0.00),
        ],
    ]
    for idx, ps in enumerate(wavy_ponytail_strands):
        head_parts.append(kit.create_ribbon_hair_strand(f"WavyPonytail_{idx}", ps, m_hair, v_start=0.06, v_end=0.98))

    head_obj = kit.join_objects_into(head_parts[0], head_parts[1:], "NPC_Otto_Head")

    # ==========================================================================
    #  BODY — PIRATE LINEN SHIRT + TAUPE WAISTCOAT + DIAGONAL BALDRIC + BELT
    # ==========================================================================
    body_parts = []

    # Warm tanned neck positioned slightly back under the flat jaw underside (crisp chin overhang like sketch!)
    neck_obj = kit.create_loft_object("Neck", [
        (Vector((0.0, 0.035, 1.20)), Vector((0.115, 0.0, 0.0)), Vector((0.0, 0.108, 0.0))),
        (Vector((0.0, 0.040, 1.45)), Vector((0.094, 0.0, 0.0)), Vector((0.0, 0.090, 0.0))),
    ], m_skin)

    # Exposed tanned V-chest skin wedge (visible through unbuttoned shirt/vest!)
    body_parts.append(kit.create_ellipsoid("Chest_SkinV", (0.0, -0.138, 1.215), (0.072, 0.062, 0.115), m_skin))

    # Black Cord Necklace + Silver Pendant hanging inside the open collar (Ref 1!)
    for side in (-1.0, 1.0):
        body_parts.append(kit.create_rounded_box(
            f"NeckCord_{side}", (side * 0.042, -0.172, 1.245), (0.012, 0.014, 0.150),
            m_cord, rot_euler=(0.14, side * 0.34, 0.0), bevel_width=0.003
        ))
    body_parts.append(kit.create_ellipsoid("NeckPendant", (0.0, -0.204, 1.158), (0.022, 0.016, 0.028), m_silver))

    # Open Off-White Linen Shirt Collar Flaps framing the open neck!
    for side in (-1.0, 1.0):
        body_parts.append(kit.create_rounded_box(
            f"ShirtCollar_{side}", (side * 0.118, -0.075, 1.318), (0.075, 0.150, 0.048),
            m_cream, rot_euler=(0.18, side * -0.35, side * -0.22), bevel_width=0.010
        ))
    body_parts.append(kit.create_loft_object("ShirtCollar_Back", [
        (Vector((0.0, 0.030, 1.28)), Vector((0.155, 0.0, 0.0)), Vector((0.0, 0.135, 0.0))),
        (Vector((0.0, 0.036, 1.35)), Vector((0.145, 0.0, 0.0)), Vector((0.0, 0.125, 0.0))),
    ], m_cream))

    # Weathered Taupe Brocade Waistcoat / Long Sleeveless Vest over Torso!
    vest_rings = [
        (Vector((0.0,  0.002, 0.76)), Vector((0.228, 0.0, 0.0)), Vector((0.0, 0.180, 0.0))),
        (Vector((0.0,  0.000, 0.90)), Vector((0.224, 0.0, 0.0)), Vector((0.0, 0.178, 0.0))),
        (Vector((0.0, -0.008, 1.06)), Vector((0.252, 0.0, 0.0)), Vector((0.0, 0.202, 0.0))),
        (Vector((0.0, -0.006, 1.22)), Vector((0.256, 0.0, 0.0)), Vector((0.0, 0.200, 0.0))),
        (Vector((0.0,  0.002, 1.31)), Vector((0.208, 0.0, 0.0)), Vector((0.0, 0.168, 0.0))),
    ]
    body_parts.append(kit.create_loft_object("Taupe_Waistcoat", vest_rings, m_vest))

    # Subtle waistcoat V-lapel & front button placket + small weathered pewter buttons!
    body_parts.append(kit.create_rounded_box("Vest_Placket", (0.0, -0.204, 0.96), (0.034, 0.016, 0.34), m_vest_trim, bevel_width=0.005))
    for side in (-1.0, 1.0):
        body_parts.append(kit.create_rounded_box(
            f"Vest_VLapel_{side}", (side * 0.072, -0.194, 1.205), (0.044, 0.022, 0.185),
            m_vest_trim, rot_euler=(0.06, side * 0.38, 0.0), bevel_width=0.007
        ))
        # Subtle brocade panel accent trims on waistcoat front
        body_parts.append(kit.create_rounded_box(
            f"Vest_BrocadeAccent_{side}", (side * 0.120, -0.196, 0.98), (0.062, 0.014, 0.21),
            m_vest_trim, rot_euler=(0.0, side * -0.06, 0.0), bevel_width=0.005
        ))
    for bz in (1.07, 0.99, 0.91, 0.83):
        body_parts.append(kit.create_ellipsoid(f"VestBtn_{bz:.2f}", (0.0, -0.214, bz), (0.015, 0.010, 0.015), m_silver))

    # Flared Split Waistcoat Coat-Tails draping below the waist belt (exact Reference 1 silhouette!)
    # Left & right front flared panels (leaving front center slit open to reveal dark navy trousers!)
    for side in (-1.0, 1.0):
        body_parts.append(kit.create_rounded_box(
            f"CoatTail_Front_{side}", (side * 0.175, -0.115, 0.59), (0.165, 0.185, 0.30),
            m_vest, rot_euler=(-0.10, side * -0.14, side * 0.22), bevel_width=0.018
        ))
        # Side pocket flap on coat tail
        body_parts.append(kit.create_rounded_box(
            f"CoatPocket_{side}", (side * 0.235, -0.110, 0.68), (0.056, 0.130, 0.048),
            m_vest_trim, rot_euler=(0.0, side * -0.14, side * 0.18), bevel_width=0.008
        ))
    # Back flared waistcoat tail
    body_parts.append(kit.create_loft_object("CoatTail_Back", [
        (Vector((0.0, 0.065, 0.44)), Vector((0.270, 0.0, 0.0)), Vector((0.0, 0.185, 0.0))),
        (Vector((0.0, 0.045, 0.60)), Vector((0.258, 0.0, 0.0)), Vector((0.0, 0.178, 0.0))),
        (Vector((0.0, 0.025, 0.76)), Vector((0.238, 0.0, 0.0)), Vector((0.0, 0.175, 0.0))),
    ], m_vest))

    # Iconic Diagonal Black/Dark-Brown Leather Baldric / Bandolier Strap (Right Shoulder -X -> Left Hip +X!)
    baldric_front_pts = [
        (Vector((-0.145, -0.175, 1.30)), 0.052, 0.018,  0.0),
        (Vector((-0.055, -0.214, 1.14)), 0.056, 0.020,  0.0),
        (Vector(( 0.065, -0.216, 0.96)), 0.056, 0.020,  0.0),
        (Vector(( 0.215, -0.165, 0.79)), 0.052, 0.018,  0.0),
    ]
    baldric_back_pts = [
        (Vector((-0.145,  0.175, 1.30)), 0.052, 0.018,  0.0),
        (Vector((-0.040,  0.212, 1.13)), 0.055, 0.020,  0.0),
        (Vector(( 0.085,  0.210, 0.95)), 0.055, 0.020,  0.0),
        (Vector(( 0.215,  0.155, 0.79)), 0.052, 0.018,  0.0),
    ]
    # Shoulder bridge connecting front & back baldric strap over right shoulder (-X)
    body_parts.append(kit.create_rounded_box("Baldric_ShoulderCap", (-0.152, 0.0, 1.315), (0.092, 0.365, 0.036), m_leather, rot_euler=(0.0, 0.14, 0.0), bevel_width=0.010))
    body_parts.append(kit.create_ribbon_hair_strand("Baldric_Front", baldric_front_pts, m_leather, segments=14, substeps=4, radial_center=Vector((0.0, 0.0, 1.05))))
    body_parts.append(kit.create_ribbon_hair_strand("Baldric_Back", baldric_back_pts, m_leather, segments=14, substeps=4, radial_center=Vector((0.0, 0.0, 1.05))))

    # Large Ornate Pewter/Silver Baldric Chest Buckle (sits cleanly ON TOP of baldric strap with zero clipping!)
    body_parts.append(kit.create_rounded_box(
        "Baldric_BuckleFrame", (-0.052, -0.244, 1.115), (0.118, 0.026, 0.098),
        m_silver, rot_euler=(-0.08, 0.10, -0.58), bevel_width=0.010
    ))
    body_parts.append(kit.create_rounded_box(
        "Baldric_BuckleCenter", (-0.052, -0.250, 1.115), (0.062, 0.020, 0.050),
        m_leather, rot_euler=(-0.08, 0.10, -0.58), bevel_width=0.006
    ))

    # Wide Dark Leather Waist Belt + Big Rectangular Silver Buckle + Clean Hanging Belt Tongue!
    belt_rings = [
        (Vector((0.0, 0.002, 0.715)), Vector((0.258, 0.0, 0.0)), Vector((0.0, 0.208, 0.0))),
        (Vector((0.0, 0.002, 0.815)), Vector((0.252, 0.0, 0.0)), Vector((0.0, 0.204, 0.0))),
    ]
    body_parts.append(kit.create_loft_object("Waist_LeatherBelt", belt_rings, m_leather))
    # Big hammered rectangular silver belt buckle at center front
    body_parts.append(kit.create_rounded_box("Waist_BuckleOuter", (0.0, -0.218, 0.765), (0.132, 0.028, 0.118), m_silver, bevel_width=0.010))
    body_parts.append(kit.create_rounded_box("Waist_BuckleInner", (0.0, -0.224, 0.765), (0.072, 0.022, 0.064), m_leather, bevel_width=0.006))
    body_parts.append(kit.create_rounded_box("Waist_BucklePin",   (0.0, -0.230, 0.765), (0.014, 0.014, 0.078), m_silver, bevel_width=0.003))
    # Hanging dark leather belt strap tail neatly OUTSIDE coat-tail (zero mesh intersection!)
    body_parts.append(kit.create_rounded_box("Waist_BeltTail", (0.115, -0.228, 0.635), (0.056, 0.022, 0.175), m_leather, rot_euler=(-0.14, 0.0, 0.12), bevel_width=0.007))

    # Billowy Cream Linen Pirate Sleeves + Ruffled Flared Cuffs + Bare Tanned Chibi Hands!
    AZ = 1.23
    for side in (1.0, -1.0):
        # Puffy gathered shoulder cap of white linen shirt emerging from sleeveless waistcoat
        body_parts.append(kit.create_ellipsoid(f"LinenShoulder_{side}", (side * 0.238, 0.0, AZ), (0.138, 0.134, 0.136), m_cream))
        # Billowy linen sleeve puffing nicely at elbow/forearm and cinching at wrist!
        sleeve_rings = [
            (Vector((side * 0.22, 0.0, AZ)), Vector((0.0, 0.128, 0.0)), Vector((0.0, 0.0, 0.128 * side))),
            (Vector((side * 0.36, 0.0, AZ)), Vector((0.0, 0.136, 0.0)), Vector((0.0, 0.0, 0.136 * side))),
            (Vector((side * 0.50, 0.0, AZ)), Vector((0.0, 0.144, 0.0)), Vector((0.0, 0.0, 0.144 * side))),
            (Vector((side * 0.61, 0.0, AZ)), Vector((0.0, 0.114, 0.0)), Vector((0.0, 0.0, 0.114 * side))),
            (Vector((side * 0.65, 0.0, AZ)), Vector((0.0, 0.092, 0.0)), Vector((0.0, 0.0, 0.092 * side))),
        ]
        body_parts.append(kit.create_loft_object(f"LinenSleeve_{side}", sleeve_rings, m_cream))

        # Gathered wristband tie + ruffled pirate sleeve cuff!
        body_parts.append(kit.create_torus_ring(f"CuffBand_{side}", (side * 0.645, 0.0, AZ), 0.094, 0.016, m_cream_shd, rot_euler=(0.0, math.pi * 0.5, 0.0)))
        ruffle_rings = [
            (Vector((side * 0.650, 0.0, AZ)), Vector((0.0, 0.092, 0.0)), Vector((0.0, 0.0, 0.092 * side))),
            (Vector((side * 0.715, 0.0, AZ)), Vector((0.0, 0.118, 0.0)), Vector((0.0, 0.0, 0.118 * side))),
        ]
        body_parts.append(kit.create_loft_object(f"LinenRuffle_{side}", ruffle_rings, m_cream_shd))

        # Warm tanned wrist & bare Chibi hand (no gloves, matches Ref 1!)
        body_parts.append(kit.create_loft_object(f"Wrist_{side}", [
            (Vector((side * 0.66, 0.0, AZ)), Vector((0.0, 0.072, 0.0)), Vector((0.0, 0.0, 0.072 * side))),
            (Vector((side * 0.74, 0.0, AZ)), Vector((0.0, 0.070, 0.0)), Vector((0.0, 0.0, 0.070 * side))),
        ], m_skin))
        body_parts.append(kit.create_rounded_box(f"HandPalm_{side}", (side * 0.80, -0.004, AZ), (0.128, 0.148, 0.120), m_skin, bevel_width=0.028))
        body_parts.append(kit.create_ellipsoid(f"HandFingers_{side}", (side * 0.88, -0.004, AZ - 0.004), (0.052, 0.062, 0.048), m_skin))

    # Dark Navy-Charcoal Trousers + Rugged Cuffed Dark-Brown Leather Pirate Boots!
    body_parts.append(kit.create_loft_object("Pants_Pelvis", [
        (Vector((0.0, 0.002, 0.56)), Vector((0.242, 0.0, 0.0)), Vector((0.0, 0.194, 0.0))),
        (Vector((0.0, 0.002, 0.75)), Vector((0.236, 0.0, 0.0)), Vector((0.0, 0.188, 0.0))),
    ], m_pants))

    for side in (1.0, -1.0):
        # Dark navy trousers from hip down into boot tops
        body_parts.append(kit.create_loft_object(f"TrouserLeg_{side}", [
            (Vector((side * 0.148, 0.002, 0.68)), Vector((0.126, 0.0, 0.0)), Vector((0.0, -0.126, 0.0))),
            (Vector((side * 0.150, 0.000, 0.44)), Vector((0.114, 0.0, 0.0)), Vector((0.0, -0.116, 0.0))),
            (Vector((side * 0.152, 0.000, 0.30)), Vector((0.102, 0.0, 0.0)), Vector((0.0, -0.104, 0.0))),
        ], m_pants))

        # Folded pirate leather boot cuff!
        body_parts.append(kit.create_loft_object(f"BootCuff_{side}", [
            (Vector((side * 0.152, 0.000, 0.345)), Vector((0.124, 0.0, 0.0)), Vector((0.0, -0.126, 0.0))),
            (Vector((side * 0.152, 0.000, 0.255)), Vector((0.116, 0.0, 0.0)), Vector((0.0, -0.118, 0.0))),
        ], m_boot))

        # Main boot shaft & vamp
        body_parts.append(kit.create_loft_object(f"PirateBoot_{side}", [
            (Vector((side * 0.152,  0.000, 0.295)), Vector((0.106, 0.0, 0.0)), Vector((0.0, -0.108, 0.0))),
            (Vector((side * 0.152,  0.000, 0.185)), Vector((0.102, 0.0, 0.0)), Vector((0.0, -0.106, 0.0))),
            (Vector((side * 0.152, -0.018, 0.118)), Vector((0.114, 0.0, 0.0)), Vector((0.0, -0.136, 0.0))),
            (Vector((side * 0.152, -0.056, 0.072)), Vector((0.126, 0.0, 0.0)), Vector((0.0, -0.180, 0.0))),
            (Vector((side * 0.152, -0.062, 0.036)), Vector((0.130, 0.0, 0.0)), Vector((0.0, -0.188, 0.0))),
        ], m_boot))
        # Dark leather ankle strap & thick rugged sole
        body_parts.append(kit.create_torus_ring(f"BootStrap_{side}", (side * 0.152, -0.005, 0.155), 0.106, 0.014, m_leather))
        body_parts.append(kit.create_loft_object(f"BootSole_{side}", [
            (Vector((side * 0.152, -0.062, 0.042)), Vector((0.136, 0.0, 0.0)), Vector((0.0, -0.194, 0.0))),
            (Vector((side * 0.152, -0.062, 0.003)), Vector((0.132, 0.0, 0.0)), Vector((0.0, -0.190, 0.0))),
        ], m_leather))

    body_obj = kit.join_objects_into(neck_obj, body_parts, "NPC_Otto_Body")
    export_npc_with_kit(scene, head_obj, body_obj, "NPC_Otto_Gunsmith")


if __name__ == "__main__":
    print("=== BUILDING CUSTOM CHIBI NPC: NPC_Otto_Gunsmith (Will Turner Style) ===")
    build_otto_pirate_artisan()
    print("=== NPC_Otto_Gunsmith EXPORTED & RENDERED SUCCESSFULLY! ===")
