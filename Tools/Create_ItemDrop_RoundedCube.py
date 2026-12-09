"""
Generates the super-rounded squircle cube mesh for Item Drops (ItemPrefabs.prefab).
Exports:
  - Assets/GeneratedModels/ItemDrop_RoundedCube.obj (object 'default' -> deterministic Unity fileID -2432090755550338912)
  - Assets/GeneratedModels/ItemDrop_RoundedCube.obj.meta
  - Assets/GeneratedModels/ItemDrop_RoundedCube_Preview.png (side-by-side glossy silhouette + textured crate check)
"""

import math
import os
import bpy
from mathutils import Vector

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
OUT_DIR = os.path.join(ROOT, "Assets", "GeneratedModels")
os.makedirs(OUT_DIR, exist_ok=True)

OBJ_PATH = os.path.join(OUT_DIR, "ItemDrop_RoundedCube.obj")
META_PATH = OBJ_PATH + ".meta"
PREVIEW_PATH = os.path.join(OUT_DIR, "ItemDrop_RoundedCube_Preview.png")
AMMO_TEX_PATH = os.path.join(ROOT, "Assets", "Textures", "AmmoCrate_Texture.png")

# Fixed GUID so ItemPrefabs.prefab always resolves cleanly
ITEM_DROP_GUID = "d4f8a2c19e3b4705b81e6f2a9c40d712"


def superellipsoid_point_and_normal(x, y, z, p=3.8, half_size=0.5):
    """Maps a point on [-1, 1]^3 cube surface onto a superellipsoid of radius half_size."""
    ax, ay, az = abs(x), abs(y), abs(z)
    norm = (ax ** p + ay ** p + az ** p) ** (1.0 / p)
    if norm < 1e-8:
        return (0.0, 0.0, 0.0), (0.0, 1.0, 0.0)
    scale = half_size / norm
    px, py, pz = x * scale, y * scale, z * scale

    # Exact analytic gradient of |x|^p + |y|^p + |z|^p = const
    eps = 1e-12
    nx = math.copysign((abs(px) + eps) ** (p - 1.0), px) if abs(px) > 1e-8 else 0.0
    ny = math.copysign((abs(py) + eps) ** (p - 1.0), py) if abs(py) > 1e-8 else 0.0
    nz = math.copysign((abs(pz) + eps) ** (p - 1.0), pz) if abs(pz) > 1e-8 else 0.0
    nlen = math.sqrt(nx * nx + ny * ny + nz * nz)
    if nlen > 1e-8:
        nx, ny, nz = nx / nlen, ny / nlen, nz / nlen
    else:
        nx, ny, nz = 0.0, 1.0, 0.0
    return (px, py, pz), (nx, ny, nz)


def build_rounded_cube_data(subdiv=10, p=3.8, half_size=0.5):
    """
    Builds a 6-face quad-grid superellipsoid in Unity Y-up space (so OBJ imports upright with zero rotation).
    Each face has clean [0, 1] x [0, 1] UVs so crate textures sit upright on all 4 sides and neatly on top/bottom.
    """
    # Face definitions in Unity space (X=right, Y=up, Z=forward):
    # (origin_axis, u_axis, v_axis) where cross(u, v) points outward for CCW winding
    faces_spec = [
        # Front (-Z), looking at it from -Z toward +Z: u=+X (right), v=+Y (up) -> cross(u,v)=+Z, so use u=-X for outward -Z?
        # Wait: in OBJ (right-handed), Unity flips X on import!
        # Let's define in standard right-handed OBJ space (X right, Y up, Z out of screen):
        # Outward normal = cross(u, v).
        ((0, 0, 1),  (1, 0, 0),  (0, 1, 0)),   # +Z
        ((0, 0, -1), (-1, 0, 0), (0, 1, 0)),   # -Z
        ((1, 0, 0),  (0, 0, -1), (0, 1, 0)),   # +X
        ((-1, 0, 0), (0, 0, 1),  (0, 1, 0)),   # -X
        ((0, 1, 0),  (1, 0, 0),  (0, 0, -1)),  # +Y (top)
        ((0, -1, 0), (1, 0, 0),  (0, 0, 1)),   # -Y (bottom)
    ]

    verts = []
    normals = []
    uvs = []
    quads = []

    for n_ax, u_ax, v_ax in faces_spec:
        base_idx = len(verts)
        for j in range(subdiv + 1):
            v_param = j / subdiv
            sv = -1.0 + 2.0 * v_param
            for i in range(subdiv + 1):
                u_param = i / subdiv
                su = -1.0 + 2.0 * u_param
                cx = n_ax[0] + u_ax[0] * su + v_ax[0] * sv
                cy = n_ax[1] + u_ax[1] * su + v_ax[1] * sv
                cz = n_ax[2] + u_ax[2] * su + v_ax[2] * sv
                pt, nrm = superellipsoid_point_and_normal(cx, cy, cz, p=p, half_size=half_size)
                verts.append(pt)
                normals.append(nrm)
                uvs.append((u_param, v_param))

        stride = subdiv + 1
        for j in range(subdiv):
            for i in range(subdiv):
                v0 = base_idx + j * stride + i
                v1 = base_idx + j * stride + (i + 1)
                v2 = base_idx + (j + 1) * stride + (i + 1)
                v3 = base_idx + (j + 1) * stride + i
                quads.append((v0, v1, v2, v3))

    return verts, normals, uvs, quads


def write_obj(filepath, verts, normals, uvs, quads):
    lines = [
        "# TheLastEmpire ItemDrop Super-Rounded Squircle Cube",
        "o default",
        "g default",
    ]
    for x, y, z in verts:
        lines.append(f"v {x:.6f} {y:.6f} {z:.6f}")
    for u, v in uvs:
        lines.append(f"vt {u:.6f} {v:.6f}")
    for nx, ny, nz in normals:
        lines.append(f"vn {nx:.6f} {ny:.6f} {nz:.6f}")
    lines.append("s 1")
    for a, b, c, d in quads:
        # 1-indexed OBJ
        a1, b1, c1, d1 = a + 1, b + 1, c + 1, d + 1
        lines.append(f"f {a1}/{a1}/{a1} {b1}/{b1}/{b1} {c1}/{c1}/{c1} {d1}/{d1}/{d1}")

    with open(filepath, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(lines) + "\n")
    print(f"Wrote OBJ: {filepath} ({len(verts)} verts, {len(quads)} quads)")


def write_meta(filepath, guid):
    content = f"""fileFormatVersion: 2
guid: {guid}
ModelImporter:
  serializedVersion: 24200
  internalIDToNameTable: []
  externalObjects: {{}}
  materials:
    materialImportMode: 2
    materialName: 0
    materialSearch: 1
    materialLocation: 1
  animations:
    legacyGenerateAnimations: 4
    bakeSimulation: 0
    resampleCurves: 1
    optimizeGameObjects: 0
    removeConstantScaleCurves: 0
    motionNodeName: 
    animationImportErrors: 
    animationImportWarnings: 
    animationRetargetingWarnings: 
    animationDoRetargetingWarnings: 0
    importAnimatedCustomProperties: 0
    importConstraints: 0
    animationCompression: 1
    animationRotationError: 0.5
    animationPositionError: 0.5
    animationScaleError: 0.5
    animationWrapMode: 0
    extraExposedTransformPaths: []
    extraUserProperties: []
    clipAnimations: []
    isReadable: 0
  meshes:
    lODScreenPercentages: []
    globalScale: 1
    meshCompression: 0
    addColliders: 0
    useSRGBMaterialColor: 1
    sortHierarchyByName: 1
    importPhysicalCameras: 1
    importVisibility: 1
    importBlendShapes: 1
    importCameras: 1
    importLights: 1
    nodeNameCollisionStrategy: 1
    fileIdsGeneration: 2
    swapUVChannels: 0
    generateSecondaryUV: 0
    useFileUnits: 1
    keepQuads: 0
    weldVertices: 1
    bakeAxisConversion: 0
    preserveHierarchy: 0
    skinWeightsMode: 0
    maxBonesPerVertex: 4
    minBoneWeight: 0.001
    optimizeBones: 1
    generateMeshLods: 0
    meshLodGenerationFlags: 0
    maximumMeshLod: -1
    meshOptimizationFlags: -1
    indexFormat: 0
    secondaryUVAngleDistortion: 8
    secondaryUVAreaDistortion: 15.000001
    secondaryUVHardAngle: 88
    secondaryUVMarginMethod: 1
    secondaryUVMinLightmapResolution: 40
    secondaryUVMinObjectScale: 1
    secondaryUVPackMargin: 4
    useFileScale: 1
    strictVertexDataChecks: 0
  tangentSpace:
    normalSmoothAngle: 60
    normalImportMode: 0
    tangentImportMode: 3
    normalCalculationMode: 4
    legacyComputeAllNormalsFromSmoothingGroupsWhenMeshHasBlendShapes: 0
    blendShapeNormalImportMode: 1
    normalSmoothingSource: 0
  referencedClips: []
  importAnimation: 0
  humanDescription:
    serializedVersion: 3
    human: []
    skeleton: []
    armTwist: 0.5
    foreArmTwist: 0.5
    upperLegTwist: 0.5
    legTwist: 0.5
    armStretch: 0.05
    legStretch: 0.05
    feetSpacing: 0
    globalScale: 1
    rootMotionBoneName: 
    hasTranslationDoF: 0
    hasExtraRoot: 0
    skeletonHasParents: 1
  lastHumanDescriptionAvatarSource: {{instanceID: 0}}
  autoGenerateAvatarMappingIfUnspecified: 1
  animationType: 0
  humanoidOversampling: 1
  avatarSetup: 0
  addHumanoidExtraRootOnlyWhenUsingAvatar: 1
  importBlendShapeDeformPercent: 1
  remapMaterialsIfMaterialImportModeIsNone: 0
  additionalBone: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""
    with open(filepath, "w", encoding="utf-8", newline="\n") as f:
        f.write(content)
    print(f"Wrote META: {filepath} (guid={guid})")


def render_preview(verts, normals, uvs, quads):
    # Clear Blender scene
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)

    # Convert Unity Y-up (x, y, z) to Blender Z-up (x, -z, y) for preview
    bl_verts = [(x, -z, y) for (x, y, z) in verts]

    def make_cube_obj(name, location, mat):
        mesh = bpy.data.meshes.new(name + "_Mesh")
        mesh.from_pydata(bl_verts, [], quads)
        uv_layer = mesh.uv_layers.new(name="UVMap")
        for poly in mesh.polygons:
            poly.use_smooth = True
            for li in poly.loop_indices:
                vi = mesh.loops[li].vertex_index
                uv_layer.data[li].uv = uvs[vi]
        mesh.update()
        obj = bpy.data.objects.new(name, mesh)
        bpy.context.collection.objects.link(obj)
        obj.location = location
        obj.data.materials.append(mat)
        return obj

    # Left: Glossy chrome material (like user's reference image)
    mat_chrome = bpy.data.materials.new("Preview_Chrome")
    mat_chrome.use_nodes = True
    bsdf = mat_chrome.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (0.75, 0.77, 0.80, 1.0)
    bsdf.inputs["Metallic"].default_value = 0.95
    bsdf.inputs["Roughness"].default_value = 0.08

    # Right: Actual game AmmoCrate texture
    mat_crate = bpy.data.materials.new("Preview_AmmoCrate")
    mat_crate.use_nodes = True
    bsdf2 = mat_crate.node_tree.nodes.get("Principled BSDF")
    bsdf2.inputs["Roughness"].default_value = 0.45
    if os.path.exists(AMMO_TEX_PATH):
        tex = mat_crate.node_tree.nodes.new("ShaderNodeTexImage")
        tex.image = bpy.data.images.load(AMMO_TEX_PATH)
        mat_crate.node_tree.links.new(tex.outputs["Color"], bsdf2.inputs["Base Color"])

    make_cube_obj("ItemDrop_Chrome", (-0.85, 0.0, 0.5), mat_chrome)
    make_cube_obj("ItemDrop_Textured", (0.85, 0.0, 0.5), mat_crate)

    # Camera
    bpy.ops.object.camera_add(location=(0.0, -3.6, 2.2))
    cam = bpy.context.object
    cam.rotation_euler = (Vector((0.0, 0.0, 0.45)) - cam.location).to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.camera = cam

    # Lights
    bpy.ops.object.light_add(type="AREA", location=(2.5, -2.5, 3.5))
    l1 = bpy.context.object
    l1.data.energy = 180.0
    l1.data.size = 2.5
    l1.rotation_euler = (Vector((0.0, 0.0, 0.5)) - l1.location).to_track_quat("-Z", "Y").to_euler()

    bpy.ops.object.light_add(type="AREA", location=(-3.0, -2.0, 2.5))
    l2 = bpy.context.object
    l2.data.energy = 90.0
    l2.data.size = 3.0
    l2.rotation_euler = (Vector((0.0, 0.0, 0.5)) - l2.location).to_track_quat("-Z", "Y").to_euler()

    scene = bpy.context.scene
    scene.render.engine = (
        "BLENDER_EEVEE_NEXT"
        if "BLENDER_EEVEE_NEXT" in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items.keys()
        else "BLENDER_EEVEE"
    )
    scene.render.resolution_x = 1024
    scene.render.resolution_y = 512
    scene.render.filepath = PREVIEW_PATH
    scene.view_settings.view_transform = "Standard"
    scene.world.color = (0.16, 0.18, 0.22)
    bpy.ops.render.render(write_still=True)
    print(f"Rendered preview: {PREVIEW_PATH}")


if __name__ == "__main__":
    verts, normals, uvs, quads = build_rounded_cube_data(subdiv=10, p=3.8, half_size=0.5)
    write_obj(OBJ_PATH, verts, normals, uvs, quads)
    write_meta(META_PATH, ITEM_DROP_GUID)
    render_preview(verts, normals, uvs, quads)
