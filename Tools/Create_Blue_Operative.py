import sys
import os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import bpy
import bmesh
import math
import numpy as np
from mathutils import Vector, Euler
import ChibiAnimeKit as kit

scene = kit.reset_scene()

FACE_TEX_PATH = os.path.join(kit.TEX_DIR, "Chibi_BlueOperative_Face.png")
HAIR_TEX_PATH = os.path.join(kit.TEX_DIR, "Chibi_BlueOperative_Hair.png")


def generate_blue_operative_face_texture():
    W, H = 1024, 1024
    aa = 0.0020
    us = np.linspace(0.0, 1.0, W, dtype=np.float32)
    vs = np.linspace(0.0, 1.0, H, dtype=np.float32)
    U, V = np.meshgrid(us, vs)

    canvas = np.ones((H, W, 4), dtype=np.float32)
    SKIN_BASE   = (0.990, 0.805, 0.675)
    SKIN_WARM   = (0.945, 0.680, 0.545)
    SKIN_SHADOW = (0.860, 0.560, 0.430)

    kit.apply_anime_face_shading(
        canvas, U, V, SKIN_BASE, SKIN_WARM, SKIN_SHADOW,
        blush_rgb=(0.95, 0.62, 0.52), blush_strength=0.10, is_male=True
    )

    # Subtle anime nose triangle shadow aligned cleanly to sculpted 3D nose
    nose_pts = [(0.500, 0.412), (0.491, 0.376), (0.509, 0.376)]
    d_n = kit.polyline_sdf(U, V, nose_pts, [0.004, 0.009, 0.007])
    kit.alpha_blend(canvas, (1.0 - kit.smoothstep(-aa * 2, aa * 2, d_n)) * 0.38, SKIN_SHADOW)

    # Expressive cocky dark eyebrows peeking above the round blue sunglasses!
    for side in (-1.0, 1.0):
        cx = 0.5 + side * 0.150
        cy = 0.480
        # Subtle eye hint underneath glasses (just in case viewed from side angle)
        r_eye = np.hypot((U - cx) / 0.042, (V - (cy - 0.004)) / 0.028)
        kit.alpha_blend(canvas, (1.0 - kit.smoothstep(0.8, 1.0, r_eye)) * 0.35, (0.20, 0.18, 0.25))

        # Playful cocky angled eyebrows (slight smug raise!)
        brow_pts = [
            (cx + side * (-0.085), cy + 0.086),
            (cx + side * (-0.015), cy + 0.098),
            (cx + side * ( 0.055), cy + 0.118),
            (cx + side * ( 0.105), cy + 0.122),
        ]
        d_br = kit.polyline_sdf(U, V, brow_pts, [0.007, 0.0125, 0.0115, 0.0035])
        kit.alpha_blend(canvas, 1.0 - kit.smoothstep(-aa, aa, d_br), (0.18, 0.09, 0.08))

    # Signature wide confident smirk (exact portrait smile!)
    mouth_pts = [
        (0.398, 0.320),
        (0.450, 0.294),
        (0.505, 0.290),
        (0.560, 0.298),
        (0.610, 0.324),
    ]
    d_m = kit.polyline_sdf(U, V, mouth_pts, [0.0025, 0.0060, 0.0072, 0.0060, 0.0028])
    kit.alpha_blend(canvas, 1.0 - kit.smoothstep(-aa, aa, d_m), (0.72, 0.24, 0.20))

    # Soft lower lip shadow
    d_lip = np.hypot((U - 0.502) / 0.040, (V - 0.268) / 0.009)
    kit.alpha_blend(canvas, (1.0 - kit.smoothstep(0.2, 1.0, d_lip)) * 0.28, SKIN_SHADOW)

    return kit.save_rgba_array_to_png(canvas, FACE_TEX_PATH, "Chibi_BlueOperative_Face.png")


IMG_FACE = generate_blue_operative_face_texture()
IMG_HAIR = kit.generate_hair_gradient_texture(
    HAIR_TEX_PATH, "Chibi_BlueOperative_Hair.png",
    root_rgb=(0.06, 0.10, 0.42),
    mid_rgb=(0.11, 0.24, 0.88),
    tip_rgb=(0.24, 0.48, 1.00),
    hi_rgb=(0.56, 0.78, 1.00),
    band_v=0.55, band_strength=0.40
)

MAT_FACE_TEX    = kit.make_mat("Mat_Face_Texture", (1.0, 1.0, 1.0, 1.0), roughness=0.90, specular=0.03, image=IMG_FACE)
MAT_SKIN        = kit.make_mat("Mat_Skin",         (0.990, 0.805, 0.675, 1.0), roughness=0.90, specular=0.03)
MAT_HAIR_BLUE   = kit.make_mat("Mat_Hair_Blue",    (1.0, 1.0, 1.0, 1.0), roughness=0.82, specular=0.06, image=IMG_HAIR)
MAT_SHAVED_GREY = kit.make_mat("Mat_Shaved_Grey",  (0.60, 0.61, 0.66, 1.0), roughness=0.90, specular=0.03)
MAT_GLASS_FRAME = kit.make_mat("Mat_Dark_Strap",   (0.11, 0.10, 0.12, 1.0), roughness=0.86, specular=0.05)
MAT_LENS_COBALT = kit.make_mat("Mat_Lens_Cobalt",  (0.10, 0.42, 0.98, 1.0), roughness=0.14, specular=0.75)
MAT_JACKET_GRN  = kit.make_mat("Mat_Jacket_Green", (0.19, 0.36, 0.26, 1.0), roughness=0.90, specular=0.04)
MAT_JACKET_DARK = kit.make_mat("Mat_Jacket_Dark",  (0.12, 0.24, 0.18, 1.0), roughness=0.92, specular=0.03)
MAT_KHAKI_LINER = kit.make_mat("Mat_Khaki_Liner",  (0.74, 0.67, 0.52, 1.0), roughness=0.90, specular=0.04)
MAT_TAN_POUCH   = kit.make_mat("Mat_Tan_Pouch",    (0.52, 0.47, 0.34, 1.0), roughness=0.90, specular=0.04)
MAT_ARMOR_GREY  = kit.make_mat("Mat_Armor_Grey",   (0.24, 0.25, 0.30, 1.0), roughness=0.76, metallic=0.08, specular=0.08)
MAT_METAL_SILV  = kit.make_mat("Mat_Metal_Silver", (0.76, 0.80, 0.86, 1.0), roughness=0.42, metallic=0.65, specular=0.25)


def build_blue_operative_head():
    head_parts = []
    HZ = 1.69

    head_base = kit.create_anime_head_shell(HZ, MAT_FACE_TEX, MAT_SKIN, style="male_sleek")
    head_parts.append(head_base)

    for side in (1.0, -1.0):
        head_parts.append(kit.create_stylized_ear(
            f"Ear_{side}", side, (side * 0.324, 0.044, HZ - 0.034), MAT_SKIN
        ))

    # Tactical Earpiece + Thin Mic Wire snug on sculpted Left Ear (+X)
    earpiece = kit.create_rounded_box("Comms_Earpiece", (0.342, 0.028, HZ - 0.042), (0.034, 0.038, 0.066), MAT_GLASS_FRAME, bevel_width=0.008)
    mic_wire = kit.create_rounded_box("Comms_MicWire", (0.312, -0.030, HZ - 0.100), (0.015, 0.088, 0.016), MAT_GLASS_FRAME, rot_euler=(0.45, 0.0, -0.45), bevel_width=0.004)
    head_parts.extend([earpiece, mic_wire])

    # Iconic Round Black-Framed Sunglasses with Vibrant Cobalt-Blue Lenses (resting cleanly on sculpted nose bridge!)
    glass_y = -0.336
    glass_z = HZ - 0.018
    for side in (1.0, -1.0):
        lx = side * 0.128
        rim = kit.create_torus_ring(
            f"GlassRim_{side}", (lx, glass_y, glass_z), major_r=0.090, minor_r=0.014,
            mat=MAT_GLASS_FRAME, rot_euler=(math.pi * 0.5, 0.0, side * -0.14)
        )
        lens = kit.create_ellipsoid(
            f"GlassLens_{side}", (lx, glass_y + 0.004, glass_z), (0.083, 0.014, 0.083),
            MAT_LENS_COBALT, rot_euler=(0.0, 0.0, side * -0.14), u_seg=28, v_seg=18
        )
        # Temple arm extending cleanly back onto the top of the ear
        temple = kit.create_rounded_box(
            f"GlassTemple_{side}", (side * 0.285, -0.125, glass_z + 0.012),
            (0.018, 0.395, 0.018), MAT_GLASS_FRAME,
            rot_euler=(0.03, 0.0, side * -0.18), bevel_width=0.005
        )
        head_parts.extend([rim, lens, temple])

    bridge = kit.create_rounded_box("GlassBridge", (0.0, glass_y - 0.006, glass_z + 0.015), (0.096, 0.020, 0.020), MAT_GLASS_FRAME, bevel_width=0.005)
    head_parts.append(bridge)

    # Razor-clean hairline-aligned Silver-Grey Shaved Undercut Shell (ZERO sawtooth seam!)
    head_parts.append(kit.create_undercut_fade_shell(
        "Hair_Undercut", HZ, MAT_SHAVED_GREY, style="male_sleek", offset=0.0085
    ))

    # Cobalt-Blue Crown Base + Signature Sweeping Forehead Swoop & Dynamic Spiky Crest!
    head_parts.append(kit.create_ellipsoid("Hair_TopBase", (0.0, 0.022, HZ + 0.222), (0.280, 0.318, 0.160), MAT_HAIR_BLUE, uv_v=0.32))

    # Signature curved cobalt-blue front forehead lock dipping cleanly above left lens!
    swoop_lock = [
        (Vector(( 0.07, -0.19, HZ + 0.37)), 0.086, 0.028, -0.10),
        (Vector((-0.03, -0.32, HZ + 0.30)), 0.080, 0.025,  0.18),
        (Vector((-0.10, -0.355, HZ + 0.18)), 0.050, 0.016,  0.34),
        (Vector((-0.06, -0.355, HZ + 0.09)), 0.008, 0.005,  0.40),
    ]
    head_parts.append(kit.create_ribbon_hair_strand("BlueForeheadSwoop", swoop_lock, MAT_HAIR_BLUE, v_start=0.06, v_end=0.98))

    # 12 Dynamic Swept-Up & Flared Cobalt-Blue Spikes (fitted cleanly to refined skull!)
    blue_spikes = [
        ( 0.02, -0.25, 0.31, -0.09, -0.02, 0.55, -0.22,  0.20, 0.51, 0.108, 0.038,  0.22),
        ( 0.11, -0.23, 0.30,  0.04,  0.00, 0.57, -0.07,  0.24, 0.55, 0.104, 0.036,  0.06),
        ( 0.19, -0.20, 0.28,  0.16,  0.04, 0.51,  0.11,  0.26, 0.47, 0.096, 0.034, -0.18),
        (-0.11, -0.23, 0.29, -0.22, -0.04, 0.48, -0.35,  0.13, 0.41, 0.094, 0.033,  0.42),
        (-0.15, -0.16, 0.27, -0.29,  0.02, 0.41, -0.42,  0.13, 0.31, 0.088, 0.031,  0.56),
        (-0.20, -0.07, 0.24, -0.32,  0.09, 0.35, -0.43,  0.20, 0.23, 0.082, 0.029,  0.65),
        ( 0.23, -0.12, 0.25,  0.27,  0.09, 0.41,  0.29,  0.27, 0.35, 0.086, 0.031, -0.40),
        ( 0.25, -0.02, 0.22,  0.30,  0.16, 0.33,  0.32,  0.33, 0.23, 0.078, 0.028, -0.52),
        (-0.07,  0.04, 0.38, -0.13,  0.25, 0.47, -0.16,  0.44, 0.37, 0.098, 0.034,  0.18),
        ( 0.06,  0.06, 0.38,  0.07,  0.27, 0.47,  0.09,  0.44, 0.35, 0.098, 0.034, -0.12),
        ( 0.16,  0.07, 0.34,  0.22,  0.27, 0.37,  0.25,  0.42, 0.25, 0.084, 0.030, -0.28),
        (-0.18,  0.07, 0.32, -0.24,  0.25, 0.35, -0.27,  0.40, 0.23, 0.084, 0.030,  0.30),
    ]
    for idx, (x0, y0, z0, x1, y1, z1, x2, y2, z2, w, t, roll) in enumerate(blue_spikes):
        strand = [
            (Vector((x0 * 0.90, y0 + 0.03, HZ + z0 - 0.02)), w * 0.52, t * 0.50, roll),
            (Vector((x0, y0, HZ + z0)), w * 0.85, t * 0.85, roll),
            (Vector((x1, y1, HZ + z1)), w * 0.96, t * 0.96, roll),
            (Vector((x2, y2, HZ + z2)), w * 0.56, t * 0.56, roll),
            (Vector((x2 * 1.12, y2 + 0.08, HZ + z2 - 0.03)), 0.008, 0.005, roll),
        ]
        head_parts.append(kit.create_ribbon_hair_strand(f"BlueSpike_{idx}", strand, MAT_HAIR_BLUE, v_start=0.08, v_end=0.98))

    return kit.join_objects_into(head_base, head_parts, "Chibi_Base_Head")


def build_blue_operative_body():
    body_parts = []

    neck_rings = [
        (Vector((0.0, 0.020, 1.24)), Vector((0.102, 0.0, 0.0)), Vector((0.0, 0.096, 0.0))),
        (Vector((0.0, 0.022, 1.46)), Vector((0.088, 0.0, 0.0)), Vector((0.0, 0.084, 0.0))),
    ]
    neck_obj = kit.create_loft_object("Torso_Neck", neck_rings, MAT_SKIN)
    body_parts.append(neck_obj)

    # Inner dark shirt
    shirt_rings = [
        (Vector((0.0,  0.000, 0.76)), Vector((0.205, 0.0, 0.0)), Vector((0.0, 0.160, 0.0))),
        (Vector((0.0, -0.006, 1.05)), Vector((0.228, 0.0, 0.0)), Vector((0.0, 0.182, 0.0))),
        (Vector((0.0,  0.000, 1.30)), Vector((0.160, 0.0, 0.0)), Vector((0.0, 0.140, 0.0))),
    ]
    body_parts.append(kit.create_loft_object("Torso_Shirt", shirt_rings, MAT_GLASS_FRAME))

    # Forest-Green Tactical Field Jacket
    jkt_rings = [
        (Vector((0.0,  0.000, 0.78)), Vector((0.232, 0.0, 0.0)), Vector((0.0, 0.182, 0.0))),
        (Vector((0.0, -0.008, 1.02)), Vector((0.252, 0.0, 0.0)), Vector((0.0, 0.198, 0.0))),
        (Vector((0.0, -0.006, 1.22)), Vector((0.254, 0.0, 0.0)), Vector((0.0, 0.194, 0.0))),
        (Vector((0.0,  0.000, 1.30)), Vector((0.198, 0.0, 0.0)), Vector((0.0, 0.162, 0.0))),
    ]
    body_parts.append(kit.create_loft_object("Jacket_Green", jkt_rings, MAT_JACKET_GRN))

    # Tall Flared Popped Collar (Forest-Green Outer + Warm Khaki-Tan Inner Lining — exact portrait!)
    for mat_c, r_off in ((MAT_JACKET_GRN, 0.022), (MAT_KHAKI_LINER, 0.0)):
        bm_c = bmesh.new()
        col_levels = [
            (1.26, 0.160 + r_off, 0.142 + r_off, 0.000),
            (1.34, 0.192 + r_off, 0.168 + r_off, 0.012),
            (1.43, 0.228 + r_off, 0.196 + r_off, 0.024),
        ]
        rings_o, rings_i = [], []
        for z, rx, ry, y_off in col_levels:
            ro, ri = [], []
            for i in range(24):
                ang = (-0.26 * math.pi) + (i / 23.0) * (1.52 * math.pi)
                ca, sa = math.cos(ang), math.sin(ang)
                ro.append(bm_c.verts.new(Vector((ca * (rx + 0.016), y_off + sa * (ry + 0.016), z))))
                ri.append(bm_c.verts.new(Vector((ca * rx, y_off + sa * ry, z))))
            rings_o.append(ro)
            rings_i.append(ri)
        for r in range(2):
            for i in range(23):
                bm_c.faces.new((rings_o[r][i], rings_o[r][i+1], rings_o[r+1][i+1], rings_o[r+1][i]))
                bm_c.faces.new((rings_i[r][i+1], rings_i[r][i], rings_i[r+1][i], rings_i[r+1][i+1]))
            bm_c.faces.new((rings_i[r][0], rings_o[r][0], rings_o[r+1][0], rings_i[r+1][0]))
            bm_c.faces.new((rings_o[r][23], rings_i[r][23], rings_i[r+1][23], rings_o[r+1][23]))
        for i in range(23):
            bm_c.faces.new((rings_i[0][i], rings_i[0][i+1], rings_o[0][i+1], rings_o[0][i]))
            bm_c.faces.new((rings_o[2][i], rings_o[2][i+1], rings_i[2][i+1], rings_i[2][i]))
        bmesh.ops.recalc_face_normals(bm_c, faces=bm_c.faces)
        mc = bpy.data.meshes.new(f"Collar_{mat_c.name}")
        bm_c.to_mesh(mc)
        bm_c.free()
        oc = bpy.data.objects.new(f"Collar_{mat_c.name}", mc)
        bpy.context.collection.objects.link(oc)
        body_parts.append(kit.assign_single_material(oc, mat_c))

    # Black Chest Harness + Center Silver Buckle + Shoulder Walkie-Talkie Radio w/ Antenna!
    chest_bar = kit.create_rounded_box("Chest_StrapH", (0.0, -0.205, 1.06), (0.36, 0.036, 0.062), MAT_GLASS_FRAME, bevel_width=0.008)
    chest_buckle = kit.create_rounded_box("Chest_Buckle", (0.0, -0.222, 1.06), (0.095, 0.030, 0.088), MAT_METAL_SILV, bevel_width=0.008)
    chest_buckle_in = kit.create_rounded_box("Chest_BuckleIn", (0.0, -0.232, 1.06), (0.042, 0.020, 0.056), MAT_GLASS_FRAME, bevel_width=0.004)
    body_parts.extend([chest_bar, chest_buckle, chest_buckle_in])

    for side in (1.0, -1.0):
        v_strap = kit.create_rounded_box(f"ChestStrapV_{side}", (side * 0.145, -0.202, 1.12), (0.046, 0.034, 0.34), MAT_GLASS_FRAME, rot_euler=(-0.06, 0.0, side * 0.15), bevel_width=0.007)
        b_strap = kit.create_rounded_box(f"BackStrapV_{side}", (side * 0.125,  0.204, 1.10), (0.046, 0.032, 0.34), MAT_GLASS_FRAME, bevel_width=0.007)
        pouch = kit.create_rounded_box(f"ChestPouch_{side}", (side * 0.155, -0.214, 0.94), (0.098, 0.058, 0.118), MAT_TAN_POUCH, rot_euler=(0.0, 0.0, side * 0.20), bevel_width=0.012)
        sjoint = kit.create_ellipsoid(f"ShoulderJoint_{side}", (side * 0.220, 0.0, 1.23), (0.132, 0.126, 0.126), MAT_JACKET_GRN)
        body_parts.extend([v_strap, b_strap, pouch, sjoint])

    # Iconic Black Walkie-Talkie Radio + Vertical Antenna on Left Shoulder (+X, flush on strap!)
    radio = kit.create_rounded_box("Shoulder_Radio", (0.148, -0.215, 1.185), (0.068, 0.048, 0.108), MAT_ARMOR_GREY, rot_euler=(-0.08, -0.10, 0.18), bevel_width=0.010)
    antenna = kit.create_rounded_box("Shoulder_Antenna", (0.176, -0.208, 1.310), (0.014, 0.014, 0.155), MAT_GLASS_FRAME, rot_euler=(-0.08, -0.18, 0.0), bevel_width=0.004)
    body_parts.extend([radio, antenna])

    # Back Tactical Pack
    back_pack = kit.create_rounded_box("Back_Pack", (0.0, 0.212, 1.06), (0.24, 0.058, 0.22), MAT_JACKET_DARK, bevel_width=0.016)
    body_parts.append(back_pack)

    # Arms + Flush Khaki Patch + Black Fingerless Tactical Gloves
    AZ = 1.23
    for side in (1.0, -1.0):
        sleeve_rings = [
            (Vector((side * 0.18, 0.0, AZ)), Vector((0.0, 0.122, 0.0)), Vector((0.0, 0.0, 0.122 * side))),
            (Vector((side * 0.34, 0.0, AZ)), Vector((0.0, 0.114, 0.0)), Vector((0.0, 0.0, 0.114 * side))),
            (Vector((side * 0.54, 0.0, AZ)), Vector((0.0, 0.106, 0.0)), Vector((0.0, 0.0, 0.106 * side))),
            (Vector((side * 0.65, 0.0, AZ)), Vector((0.0, 0.100, 0.0)), Vector((0.0, 0.0, 0.100 * side))),
        ]
        body_parts.append(kit.create_loft_object(f"Sleeve_{side}", sleeve_rings, MAT_JACKET_GRN))
        if side > 0:
            patch = kit.create_rounded_box("Sleeve_KhakiPatch", (0.37, 0.0, AZ + 0.098), (0.095, 0.085, 0.022), MAT_KHAKI_LINER, bevel_width=0.006)
            body_parts.append(patch)

        wrist_cuff = kit.create_rounded_box(f"WristCuff_{side}", (side * 0.665, 0.0, AZ), (0.070, 0.204, 0.198), MAT_TAN_POUCH, bevel_width=0.014)
        body_parts.append(wrist_cuff)
        body_parts.extend(kit.create_sculpted_hand(
            "Glove", side, AZ, MAT_GLASS_FRAME, MAT_SKIN,
            accent_mat=MAT_ARMOR_GREY, is_heavy=False, fingerless=True, start_x=0.71
        ))

    # Utility Belt + Pouches + Forest-Green Cargo Pants + Combat Boots
    belt_rings = [
        (Vector((0.0, 0.002, 0.74)), Vector((0.252, 0.0, 0.0)), Vector((0.0, 0.194, 0.0))),
        (Vector((0.0, 0.000, 0.84)), Vector((0.246, 0.0, 0.0)), Vector((0.0, 0.188, 0.0))),
    ]
    body_parts.append(kit.create_loft_object("Utility_Belt", belt_rings, MAT_GLASS_FRAME))
    body_parts.append(kit.create_rounded_box("Belt_Buckle", (0.0, -0.198, 0.79), (0.098, 0.042, 0.084), MAT_METAL_SILV, bevel_width=0.009))
    for side in (1.0, -1.0):
        body_parts.append(kit.create_rounded_box(f"HipPouch_{side}", (side * 0.246, -0.03, 0.77), (0.086, 0.140, 0.136), MAT_TAN_POUCH, bevel_width=0.014))

    pelvis_rings = [
        (Vector((0.0, 0.002, 0.56)), Vector((0.165, 0.0, 0.0)), Vector((0.0, 0.140, 0.0))),
        (Vector((0.0, 0.004, 0.70)), Vector((0.248, 0.0, 0.0)), Vector((0.0, 0.192, 0.0))),
        (Vector((0.0, 0.002, 0.77)), Vector((0.234, 0.0, 0.0)), Vector((0.0, 0.180, 0.0))),
    ]
    body_parts.append(kit.create_loft_object("Pelvis_Pants", pelvis_rings, MAT_JACKET_DARK))

    for side in (1.0, -1.0):
        body_parts.append(kit.create_sculpted_trouser_leg("LegPants", side, 0.146, 0.152, MAT_JACKET_DARK, is_heavy=False))
        thigh_band = [
            (Vector((side * 0.148, 0.002, 0.50)), Vector((0.124, 0.0, 0.0)), Vector((0.0, -0.128, 0.0))),
            (Vector((side * 0.149, 0.002, 0.55)), Vector((0.126, 0.0, 0.0)), Vector((0.0, -0.130, 0.0))),
        ]
        body_parts.append(kit.create_loft_object(f"ThighBand_{side}", thigh_band, MAT_TAN_POUCH))
        body_parts.extend(kit.create_contoured_kneepad(
            f"KneePad_{side}", side, side * 0.152, -0.002, 0.370, 0.106, 0.122, MAT_ARMOR_GREY
        ))
        body_parts.extend(kit.create_sculpted_combat_boot(
            "Boot", side, 0.152, MAT_GLASS_FRAME, MAT_ARMOR_GREY, accent_mat=MAT_TAN_POUCH, is_heavy=False
        ))

    return kit.join_objects_into(neck_obj, body_parts, "Chibi_Base_Mesh")


head_obj = build_blue_operative_head()
body_obj = build_blue_operative_body()
kit.build_rig_animate_and_export(scene, head_obj, body_obj, "Chibi_BlueOperative")
