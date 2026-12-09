using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheLastEmpire
{
    /// <summary>
    /// Post-apocalyptic overgrown ruin environment dressing pass.
    /// Deterministically populates curbs, sidewalks, building bases/walls, and wrecked vehicle perimeters with:
    /// 1) Wind-swaying dry golden grass, scrub bushes, and climbing wall vines (1 batched DrawCall)
    /// 2) Walk-through cracked concrete slabs, rubble piles, and loose bricks (1 batched DrawCall)
    /// 3) Rusted industrial drums, fallen steel pipes, corrugated scrap plates & rebar (1 batched DrawCall)
    /// 4) 1-2 lightweight rising industrial smoke plumes from wrecked vehicles / scrap clusters
    ///
    /// Performance & Multiplayer guarantees:
    /// - Only 3 DrawCalls total for ~180-240 3D clutter elements (0 ShadowCasters, 0 Colliders).
    /// - 100% deterministic from stage.stageSeed via isolated System.Random (identical on Host & Client with 0 network packets).
    /// - Automatically destroys generated runtime Meshes when the stage container is destroyed (0 VRAM leak).
    /// </summary>
    public static class RuinEnvironmentDresser
    {
        private static Material s_FoliageWindMat;
        private static Material s_StaticClutterMat;
        private static Material s_SmokeMat;
        private static Texture2D s_SmokeTex;
        private static Shader s_WeatheredWorldLitShader;

        private enum WeatheringProfile
        {
            Building = 0,
            Vehicle = 1,
            Prop = 2,
            Camp = 3,
            Interior = 4,
            VehicleClean = 5
        }

        private const int WornVehicleChancePercent = 30;

        private static readonly Dictionary<(Material src, WeatheringProfile profile), Material> s_WeatheredMatCache
            = new Dictionary<(Material, WeatheringProfile), Material>();
        private static readonly Dictionary<Material, Material> s_OriginalMatByWeathered
            = new Dictionary<Material, Material>();
        private static readonly List<Renderer> s_TempRenderers = new List<Renderer>(64);

        private sealed class RuntimeMeshDisposer : MonoBehaviour
        {
            public readonly List<Mesh> OwnedMeshes = new List<Mesh>(4);
            public readonly List<Material> OwnedMaterials = new List<Material>(8);

            private void OnDestroy()
            {
                for (int i = 0; i < OwnedMeshes.Count; i++)
                {
                    if (OwnedMeshes[i] != null)
                    {
                        if (Application.isPlaying) Object.Destroy(OwnedMeshes[i]);
                        else Object.DestroyImmediate(OwnedMeshes[i]);
                    }
                }
                OwnedMeshes.Clear();

                for (int i = 0; i < OwnedMaterials.Count; i++)
                {
                    if (OwnedMaterials[i] != null)
                    {
                        if (Application.isPlaying) Object.Destroy(OwnedMaterials[i]);
                        else Object.DestroyImmediate(OwnedMaterials[i]);
                    }
                }
                OwnedMaterials.Clear();
            }
        }

        private sealed class MeshBatchBuilder
        {
            public readonly List<Vector3> Verts = new List<Vector3>(2048);
            public readonly List<Vector3> Normals = new List<Vector3>(2048);
            public readonly List<Vector2> Uvs = new List<Vector2>(2048);
            public readonly List<Color32> Colors = new List<Color32>(2048);
            public readonly List<int> Indices = new List<int>(4096);

            public int Count => Verts.Count;

            public void AddTri(
                Vector3 a, Vector3 b, Vector3 c,
                Color32 ca, Color32 cb, Color32 cc,
                Vector2 uva, Vector2 uvb, Vector2 uvc)
            {
                if (Verts.Count + 3 >= 65000) return;
                Vector3 n = Vector3.Cross(b - a, c - a);
                float len = n.magnitude;
                n = len > 1e-5f ? (n / len) : Vector3.up;

                int idx = Verts.Count;
                Verts.Add(a); Verts.Add(b); Verts.Add(c);
                Normals.Add(n); Normals.Add(n); Normals.Add(n);
                Uvs.Add(uva); Uvs.Add(uvb); Uvs.Add(uvc);
                Colors.Add(ca); Colors.Add(cb); Colors.Add(cc);
                Indices.Add(idx); Indices.Add(idx + 1); Indices.Add(idx + 2);
            }

            public void AddQuad(
                Vector3 a, Vector3 b, Vector3 c, Vector3 d,
                Color32 ca, Color32 cb, Color32 cc, Color32 cd,
                float uvYBottom = 0f, float uvYTop = 0f)
            {
                if (Verts.Count + 4 >= 65000) return;
                Vector3 n = Vector3.Cross(b - a, c - a);
                float len = n.magnitude;
                n = len > 1e-5f ? (n / len) : Vector3.up;

                int idx = Verts.Count;
                Verts.Add(a); Verts.Add(b); Verts.Add(c); Verts.Add(d);
                Normals.Add(n); Normals.Add(n); Normals.Add(n); Normals.Add(n);
                Uvs.Add(new Vector2(0f, uvYBottom));
                Uvs.Add(new Vector2(1f, uvYBottom));
                Uvs.Add(new Vector2(1f, uvYTop));
                Uvs.Add(new Vector2(0f, uvYTop));
                Colors.Add(ca); Colors.Add(cb); Colors.Add(cc); Colors.Add(cd);
                Indices.Add(idx); Indices.Add(idx + 1); Indices.Add(idx + 2);
                Indices.Add(idx); Indices.Add(idx + 2); Indices.Add(idx + 3);
            }

            public void AddBox(Vector3 center, Vector3 size, Quaternion rot, Color32 topCol, Color32 sideCol, Color32 darkCol, float windUvTop = 0f)
            {
                Vector3 h = size * 0.5f;
                Vector3 p000 = center + rot * new Vector3(-h.x, -h.y, -h.z);
                Vector3 p100 = center + rot * new Vector3( h.x, -h.y, -h.z);
                Vector3 p110 = center + rot * new Vector3( h.x,  h.y, -h.z);
                Vector3 p010 = center + rot * new Vector3(-h.x,  h.y, -h.z);

                Vector3 p001 = center + rot * new Vector3(-h.x, -h.y,  h.z);
                Vector3 p101 = center + rot * new Vector3( h.x, -h.y,  h.z);
                Vector3 p111 = center + rot * new Vector3( h.x,  h.y,  h.z);
                Vector3 p011 = center + rot * new Vector3(-h.x,  h.y,  h.z);

                // Top (+Y)
                AddQuad(p010, p110, p111, p011, topCol, topCol, topCol, topCol, windUvTop, windUvTop);
                // Front (-Z)
                AddQuad(p000, p100, p110, p010, darkCol, darkCol, sideCol, sideCol, 0f, windUvTop);
                // Back (+Z)
                AddQuad(p101, p001, p011, p111, darkCol, darkCol, sideCol, sideCol, 0f, windUvTop);
                // Left (-X)
                AddQuad(p001, p000, p010, p011, darkCol, darkCol, sideCol, sideCol, 0f, windUvTop);
                // Right (+X)
                AddQuad(p100, p101, p111, p110, darkCol, darkCol, sideCol, sideCol, 0f, windUvTop);
            }

            public void AddCylinder(Vector3 center, float radius, float length, Quaternion rot, int sides, Color32 bodyCol, Color32 rustBandCol, Color32 capCol)
            {
                float halfL = length * 0.5f;
                Vector3 topCenter = center + rot * new Vector3(0f, halfL, 0f);
                Vector3 botCenter = center + rot * new Vector3(0f, -halfL, 0f);

                for (int i = 0; i < sides; i++)
                {
                    float a0 = (i / (float)sides) * Mathf.PI * 2f;
                    float a1 = ((i + 1) / (float)sides) * Mathf.PI * 2f;
                    float c0 = Mathf.Cos(a0), s0 = Mathf.Sin(a0);
                    float c1 = Mathf.Cos(a1), s1 = Mathf.Sin(a1);

                    Vector3 b0 = center + rot * new Vector3(c0 * radius, -halfL, s0 * radius);
                    Vector3 b1 = center + rot * new Vector3(c1 * radius, -halfL, s1 * radius);
                    Vector3 t0 = center + rot * new Vector3(c0 * radius,  halfL, s0 * radius);
                    Vector3 t1 = center + rot * new Vector3(c1 * radius,  halfL, s1 * radius);

                    Color32 sideC = (i % 3 == 0) ? rustBandCol : bodyCol;
                    AddQuad(b0, b1, t1, t0, sideC, sideC, bodyCol, bodyCol);
                    AddTri(topCenter, t0, t1, capCol, capCol, capCol, Vector2.zero, Vector2.zero, Vector2.zero);
                    AddTri(botCenter, b1, b0, capCol, capCol, capCol, Vector2.zero, Vector2.zero, Vector2.zero);
                }
            }

            public void AddRockChunk(Vector3 basePos, float rx, float ry, float rz, float yawDeg, Color32 topCol, Color32 midCol, Color32 darkCol)
            {
                Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
                // Faceted low-poly rock / concrete chunk (pentagonal tapered prism)
                const int sides = 5;
                Vector3 apex = basePos + rot * new Vector3(rx * 0.08f, ry, -rz * 0.05f);
                Vector3[] bot = new Vector3[sides];
                Vector3[] mid = new Vector3[sides];

                for (int i = 0; i < sides; i++)
                {
                    float ang = (i / (float)sides) * Mathf.PI * 2f + (i % 2) * 0.16f;
                    float jitter = (i % 2 == 0) ? 1.0f : 0.84f;
                    float bx = Mathf.Cos(ang) * rx * jitter;
                    float bz = Mathf.Sin(ang) * rz * jitter;
                    bot[i] = basePos + rot * new Vector3(bx, -0.02f, bz);
                    mid[i] = basePos + rot * new Vector3(bx * 0.72f, ry * 0.62f, bz * 0.72f);
                }

                for (int i = 0; i < sides; i++)
                {
                    int n = (i + 1) % sides;
                    AddQuad(bot[i], bot[n], mid[n], mid[i], darkCol, darkCol, midCol, midCol);
                    AddTri(mid[i], mid[n], apex, midCol, midCol, topCol, Vector2.zero, Vector2.zero, Vector2.zero);
                }
            }

            public void AddGrassBlade(Vector3 rootPos, float width, float height, float yawDeg, float leanRad, Color32 rootCol, Color32 tipCol)
            {
                Quaternion yaw = Quaternion.Euler(0f, yawDeg, 0f);
                Vector3 right = yaw * Vector3.right;
                Vector3 forward = yaw * Vector3.forward;

                float hw = width * 0.5f;
                Vector3 bL = rootPos - right * hw;
                Vector3 bR = rootPos + right * hw;
                Vector3 midCenter = rootPos + Vector3.up * (height * 0.55f) + forward * (Mathf.Sin(leanRad) * height * 0.35f);
                Vector3 mL = midCenter - right * (hw * 0.55f);
                Vector3 mR = midCenter + right * (hw * 0.55f);
                Vector3 tip = rootPos + Vector3.up * (height * Mathf.Cos(leanRad * 0.6f)) + forward * (Mathf.Sin(leanRad) * height * 0.95f);

                Color32 midCol = Color32.Lerp(rootCol, tipCol, 0.55f);
                AddQuad(bL, bR, mR, mL, rootCol, rootCol, midCol, midCol, 0f, 0.55f);
                AddTri(mL, mR, tip, midCol, midCol, tipCol, new Vector2(0f, 0.55f), new Vector2(1f, 0.55f), new Vector2(0.5f, 1.0f));
            }

            public Mesh BuildMesh(string name)
            {
                if (Verts.Count == 0 || Indices.Count == 0) return null;
                Mesh mesh = new Mesh { name = name };
                mesh.SetVertices(Verts);
                mesh.SetNormals(Normals);
                mesh.SetUVs(0, Uvs);
                mesh.SetColors(Colors);
                mesh.SetTriangles(Indices, 0, true);
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        private struct BuildingFootprint
        {
            public Bounds bounds;
            public bool isVehicle;
            public Vector3 center;
        }

        private struct BiomePalette
        {
            public Color32 grassRoot;
            public Color32 grassGoldenTip;
            public Color32 grassOliveTip;
            public Color32 bushDark;
            public Color32 bushBright;
            public Color32 vineDark;
            public Color32 vineLight;
            public Color32 concreteTop;
            public Color32 concreteMid;
            public Color32 concreteDark;
            public Color32 brickCol;
            public float foliageDensity;
            public float rubbleDensity;
            public float scrapDensity;
            public int maxSmokePlumes;
        }

        /// <summary>
        /// Returns true when the given stage is an inhabited Survivor Camp (excluding abandoned EmptyCamp stages).
        /// Inhabited Survivor Camps stay clean, lively, well-maintained, and free of night fog/ruin decay.
        /// </summary>
        public static bool IsInhabitedSurvivorCamp(StageData stage)
        {
            if (stage == null) return false;
            string tpl = stage.assignedTemplateId ?? string.Empty;
            if (tpl.IndexOf("EmptyCamp", System.StringComparison.OrdinalIgnoreCase) >= 0) return false;
            if (tpl.IndexOf("SurvivorCamp", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return stage.biome == BiomeType.SpecialEvent && stage.isShopStage;
        }

        /// <summary>
        /// Fast zero-GC check for whether the local player is currently in an inhabited Survivor Camp stage.
        /// </summary>
        public static bool IsCurrentStageInhabitedSurvivorCamp()
        {
            WorldMapManager wmm = WorldMapManager.Instance;
            if (wmm == null || wmm.MapGenerator == null || !wmm.IsWorldInitialized) return false;
            StageData stage = wmm.MapGenerator.GetStage(wmm.CurrentPlayerX, wmm.CurrentPlayerY);
            return IsInhabitedSurvivorCamp(stage);
        }

        /// <summary>
        /// Generates all post-apocalyptic overgrown clutter, rubble, rusted scrap, climbing vines, and smoke wisps
        /// inside the given stage environment container.
        /// </summary>
        public static void DressStageEnvironment(
            Transform envContainer,
            StageData stage,
            Vector3 safePlayerPos,
            float gridWidth,
            float gridHeight,
            Vector2 gridCenterOffset)
        {
            if (envContainer == null || stage == null) return;

            // Remove any prior dressing root (for Editor preview re-runs)
            Transform existing = envContainer.Find("OvergrownRuinDressing");
            if (existing != null)
            {
                if (Application.isPlaying) Object.Destroy(existing.gameObject);
                else Object.DestroyImmediate(existing.gameObject);
            }

            // Inhabited Survivor Camps are maintained by survivors: keep all buildings, props & ground clean and lively!
            // Also restore original un-weathered materials on any recycled pooled buildings/props reused from outer ruined stages.
            if (IsInhabitedSurvivorCamp(stage))
            {
                Shader.SetGlobalFloat("_GlobalSurvivorCampClean", 1f);
                RestoreOriginalMaterialsOnContainer(envContainer);
                return;
            }
            Shader.SetGlobalFloat("_GlobalSurvivorCampClean", 0f);

            EnsureMaterials();
            // Restore original materials first so recycled pooled vehicles/props re-roll cleanly for this stage.
            RestoreOriginalMaterialsOnContainer(envContainer);
            ApplyWorldWeatheringToContainer(envContainer, stage.biome, stage.stageSeed);

            GameObject root = new GameObject("OvergrownRuinDressing");
            root.transform.SetParent(envContainer, false);
            RuntimeMeshDisposer disposer = root.AddComponent<RuntimeMeshDisposer>();

            System.Random rng = new System.Random(stage.stageSeed ^ 0x5A3C7731);
            BiomePalette palette = GetPaletteForBiome(stage.biome);

            // Collect safety exclusion zones (portals + unlocked building doorways)
            List<Vector3> exclusionPoints = new List<Vector3>(16);
            exclusionPoints.Add(safePlayerPos);

            var portals = TransitionPortal.ActivePortals;
            for (int i = 0; i < portals.Count; i++)
            {
                if (portals[i] != null) exclusionPoints.Add(portals[i].transform.position);
            }

            BuildingDoorWarpTrigger[] stageDoors = envContainer.GetComponentsInChildren<BuildingDoorWarpTrigger>(false);
            for (int i = 0; i < stageDoors.Length; i++)
            {
                if (stageDoors[i] != null) exclusionPoints.Add(stageDoors[i].transform.position);
            }

            // Collect road curb edges, playable buildings, and wrecked vehicles from the generated stage
            List<Transform> curbEdges = new List<Transform>(48);
            List<BuildingFootprint> buildings = new List<BuildingFootprint>(24);
            List<BuildingFootprint> vehicles = new List<BuildingFootprint>(12);

            Rect playableRect = new Rect(
                gridCenterOffset.x - gridWidth * 0.5f,
                gridCenterOffset.y - gridHeight * 0.5f,
                gridWidth,
                gridHeight);

            for (int i = 0; i < envContainer.childCount; i++)
            {
                Transform child = envContainer.GetChild(i);
                if (child == null || !child.gameObject.activeSelf) continue;
                string n = child.name;
                if (n.StartsWith("BG_") || n.StartsWith("BackgroundScenery") || n == "OvergrownRuinDressing") continue;

                if (n.StartsWith("StreetAsphalt_"))
                {
                    for (int c = 0; c < child.childCount; c++)
                    {
                        Transform sub = child.GetChild(c);
                        if (sub != null && sub.name.StartsWith("CurbEdge_"))
                        {
                            curbEdges.Add(sub);
                        }
                    }
                    continue;
                }

                bool isVehicle = IsVehicleName(n);
                Bounds objBounds = default;
                bool isBuilding = !isVehicle && IsBuildingLikeObject(child, out objBounds);
                if (isVehicle)
                {
                    // Apply subtle deterministic flat-tire / broken-suspension tilt (SpawnEnvPrefab resets clean rotation on recycle!)
                    if (stage.biome != BiomeType.SpecialEvent && child.name.IndexOf("Motorcycle", System.StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        float pitchDeg = NextRange(rng, -2.6f, 2.6f);
                        float rollDeg = (rng.NextDouble() < 0.5 ? -1f : 1f) * NextRange(rng, 2.0f, 4.4f);
                        child.rotation = child.rotation * Quaternion.Euler(pitchDeg, 0f, rollDeg);
                    }
                    if (TryComputeObjectWorldBounds(child, out Bounds vBounds))
                    {
                        vehicles.Add(new BuildingFootprint { bounds = vBounds, isVehicle = true, center = vBounds.center });
                    }
                }
                else if (isBuilding)
                {
                    buildings.Add(new BuildingFootprint { bounds = objBounds, isVehicle = false, center = objBounds.center });
                }
            }

            MeshBatchBuilder foliageBatch = new MeshBatchBuilder();
            MeshBatchBuilder rubbleBatch = new MeshBatchBuilder();
            MeshBatchBuilder scrapBatch = new MeshBatchBuilder();
            List<Vector3> smokeCandidates = new List<Vector3>(8);

            // =========================================================================
            // PASS 1: Road Curb & Sidewalk Crack Overgrowth + Spilled Rubble + Scrap
            // =========================================================================
            for (int i = 0; i < curbEdges.Count; i++)
            {
                Transform curb = curbEdges[i];
                if (curb == null) continue;

                // Estimate curb segment length from its CurbTop child scale.x
                float segLen = 3.2f;
                Transform curbTop = curb.Find("CurbTop");
                if (curbTop != null) segLen = Mathf.Max(0.8f, curbTop.localScale.x);

                Vector3 edgeCenter = curb.position;
                Vector3 along = curb.right;
                Vector3 toSidewalk = curb.forward; // +Z points toward sidewalk, -Z points into road

                int weedSpots = Mathf.RoundToInt(NextRange(rng, 2f, 4.5f) * palette.foliageDensity);
                for (int w = 0; w < weedSpots; w++)
                {
                    float t = NextRange(rng, -0.45f, 0.45f) * segLen;
                    float offsetOut = NextRange(rng, -0.32f, 0.55f); // hugs gutter seam & sidewalk lip
                    Vector3 pos = edgeCenter + along * t + toSidewalk * offsetOut;
                    pos.y = 0.02f;

                    if (IsNearExclusion(pos, exclusionPoints, 2.0f)) continue;
                    AddOvergrownWeedTuft(foliageBatch, rng, pos, palette, NextRange(rng, 0.72f, 1.35f));
                }

                // Concrete rubble & broken curb fragments along road shoulders
                if (rng.NextDouble() < 0.68 * palette.rubbleDensity)
                {
                    float t = NextRange(rng, -0.40f, 0.40f) * segLen;
                    float offsetOut = NextRange(rng, -0.45f, 0.65f);
                    Vector3 pos = edgeCenter + along * t + toSidewalk * offsetOut;
                    pos.y = 0.02f;

                    if (!IsNearExclusion(pos, exclusionPoints, 2.1f))
                    {
                        AddRubbleCluster(rubbleBatch, rng, pos, palette, NextRange(rng, 0.75f, 1.25f));
                    }
                }

                // Occasional rusted corrugated plate or fallen conduit along sidewalk shoulder
                if (rng.NextDouble() < 0.24 * palette.scrapDensity)
                {
                    float t = NextRange(rng, -0.35f, 0.35f) * segLen;
                    Vector3 pos = edgeCenter + along * t + toSidewalk * NextRange(rng, 0.25f, 0.85f);
                    pos.y = 0.02f;
                    if (!IsNearExclusion(pos, exclusionPoints, 2.3f))
                    {
                        if (rng.NextDouble() < 0.55)
                            AddCorrugatedScrapSheet(scrapBatch, rng, pos, NextRange(rng, 0f, 360f));
                        else
                            AddFallenSteelPipe(scrapBatch, rng, pos, curb.eulerAngles.y + NextRange(rng, -25f, 25f), NextRange(rng, 0.85f, 1.45f));
                    }
                }
            }

            // =========================================================================
            // PASS 2: Building Foundations — Scrub Bushes, Wall Vines, Rubble, Drums & Pipes
            // =========================================================================
            for (int i = 0; i < buildings.Count; i++)
            {
                Bounds b = buildings[i].bounds;
                float minX = b.min.x;
                float maxX = b.max.x;
                float minZ = b.min.z;
                float maxZ = b.max.z;
                float wallTop = Mathf.Clamp(b.max.y, 1.8f, 4.2f);
                float spanX = maxX - minX;
                float spanZ = maxZ - minZ;

                // 2a. Dense corner & wall-hugging dry grass + low scrub bushes
                int cornerWeeds = Mathf.RoundToInt(NextRange(rng, 5f, 9f) * palette.foliageDensity);
                for (int k = 0; k < cornerWeeds; k++)
                {
                    Vector3 p = PickPointAlongBoundsEdge(rng, minX, maxX, minZ, maxZ, NextRange(rng, 0.06f, 0.55f), out Vector3 outward);
                    p.y = 0.02f;
                    if (IsNearExclusion(p, exclusionPoints, 2.2f)) continue;

                    if (rng.NextDouble() < 0.42)
                        AddLowScrubBush(foliageBatch, rng, p, palette, NextRange(rng, 0.80f, 1.35f));
                    else
                        AddOvergrownWeedTuft(foliageBatch, rng, p, palette, NextRange(rng, 0.90f, 1.55f));
                }

                // 2b. Climbing Wall Vines clinging to exterior walls (skip doorway faces!)
                int vineCount = Mathf.RoundToInt(NextRange(rng, 2f, 5f) * palette.foliageDensity);
                for (int v = 0; v < vineCount; v++)
                {
                    Vector3 wallPt = PickPointAlongBoundsEdge(rng, minX, maxX, minZ, maxZ, 0.07f, out Vector3 wallNormal);
                    if (IsNearExclusion(wallPt, exclusionPoints, 2.4f)) continue;
                    // Keep vines slightly away from the very tip of sharp corners
                    float vineH = Mathf.Min(wallTop * NextRange(rng, 0.42f, 0.82f), 2.85f);
                    AddClimbingWallVine(foliageBatch, rng, wallPt, wallNormal, vineH, palette);
                }

                // 2c. Concrete rubble & broken slabs slumped against building base
                int rubbleSpots = Mathf.RoundToInt(NextRange(rng, 2f, 4f) * palette.rubbleDensity);
                for (int r = 0; r < rubbleSpots; r++)
                {
                    Vector3 p = PickPointAlongBoundsEdge(rng, minX, maxX, minZ, maxZ, NextRange(rng, 0.12f, 0.58f), out _);
                    p.y = 0.02f;
                    if (IsNearExclusion(p, exclusionPoints, 2.2f)) continue;
                    AddRubbleCluster(rubbleBatch, rng, p, palette, NextRange(rng, 0.85f, 1.40f));
                }

                // 2d. Rusted Industrial Scrap Props nestled tightly against walls
                if (palette.scrapDensity > 0.15f && spanX > 1.8f && spanZ > 1.8f)
                {
                    int scrapSpots = rng.NextDouble() < 0.65 * palette.scrapDensity ? 2 : 1;
                    for (int s = 0; s < scrapSpots; s++)
                    {
                        Vector3 p = PickPointAlongBoundsEdge(rng, minX, maxX, minZ, maxZ, NextRange(rng, 0.24f, 0.48f), out Vector3 wallNormal);
                        p.y = 0.02f;
                        if (IsNearExclusion(p, exclusionPoints, 2.5f)) continue;

                        double roll = rng.NextDouble();
                        if (roll < 0.42)
                        {
                            // Twin rusted industrial drums
                            AddRustedDrumCluster(scrapBatch, rng, p, wallNormal);
                            if (smokeCandidates.Count < 6 && rng.NextDouble() < 0.40)
                            {
                                smokeCandidates.Add(p + Vector3.up * 0.72f);
                            }
                        }
                        else if (roll < 0.74)
                        {
                            // Fallen steel conduit pipe + rebar resting near wall
                            float wallYaw = Mathf.Atan2(wallNormal.x, wallNormal.z) * Mathf.Rad2Deg + 90f;
                            AddFallenSteelPipe(scrapBatch, rng, p, wallYaw + NextRange(rng, -18f, 18f), NextRange(rng, 1.0f, 1.65f));
                        }
                        else
                        {
                            // Shattered concrete barrier slab + rebar + tin sheet
                            AddBrokenSlabWithRebar(rubbleBatch, scrapBatch, rng, p, NextRange(rng, 0f, 360f), palette);
                        }
                    }

                    // 2e. Boarded-up wooden planks nailed across lower exterior wall/window bays (skip doorways!)
                    if (stage.biome != BiomeType.SpecialEvent && wallTop >= 2.2f && rng.NextDouble() < 0.72)
                    {
                        int boardClusters = rng.Next(1, 3);
                        for (int bc = 0; bc < boardClusters; bc++)
                        {
                            Vector3 bp = PickPointAlongBoundsEdge(rng, minX, maxX, minZ, maxZ, 0.05f, out Vector3 bNormal);
                            if (IsNearExclusion(bp, exclusionPoints, 2.6f)) continue;
                            AddBoardedUpPlanks(scrapBatch, rng, bp, bNormal, Mathf.Min(wallTop * 0.55f, 1.55f));
                        }
                    }
                }
            }

            // =========================================================================
            // PASS 3: Wrecked Vehicles — Subtle Flat-Tire Tilt, Oil Puddles, Weeds & Smoke
            // =========================================================================
            for (int i = 0; i < vehicles.Count; i++)
            {
                Bounds vb = vehicles[i].bounds;
                // Dark leaking engine oil puddle flat on asphalt beneath the wrecked vehicle (0 extra DrawCalls!)
                if (stage.biome != BiomeType.SpecialEvent)
                {
                    Vector3 oilCenter = new Vector3(
                        vb.center.x + NextRange(rng, -vb.extents.x * 0.25f, vb.extents.x * 0.25f),
                        0.022f,
                        vb.center.z + NextRange(rng, -vb.extents.z * 0.25f, vb.extents.z * 0.25f));
                    AddDarkOilPuddle(scrapBatch, rng, oilCenter, NextRange(rng, 0.55f, 0.95f));
                }

                int tufts = Mathf.RoundToInt(NextRange(rng, 3f, 6f) * palette.foliageDensity);
                for (int t = 0; t < tufts; t++)
                {
                    Vector3 p = PickPointAlongBoundsEdge(rng, vb.min.x, vb.max.x, vb.min.z, vb.max.z, NextRange(rng, 0.05f, 0.45f), out _);
                    p.y = 0.02f;
                    if (IsNearExclusion(p, exclusionPoints, 1.8f)) continue;
                    AddOvergrownWeedTuft(foliageBatch, rng, p, palette, NextRange(rng, 0.75f, 1.30f));
                }

                if (rng.NextDouble() < 0.75 * palette.rubbleDensity)
                {
                    Vector3 rp = PickPointAlongBoundsEdge(rng, vb.min.x, vb.max.x, vb.min.z, vb.max.z, NextRange(rng, 0.15f, 0.55f), out _);
                    rp.y = 0.02f;
                    if (!IsNearExclusion(rp, exclusionPoints, 1.8f))
                    {
                        AddRubbleCluster(rubbleBatch, rng, rp, palette, NextRange(rng, 0.65f, 1.05f));
                    }
                }

                // Candidate for subtle rising dark ruin smoke (hood / engine bay of wrecked vehicle)
                Vector3 hoodPos = new Vector3(
                    vb.center.x + NextRange(rng, -vb.extents.x * 0.35f, vb.extents.x * 0.35f),
                    Mathf.Clamp(vb.max.y * 0.72f, 0.45f, 1.35f),
                    vb.center.z + NextRange(rng, -vb.extents.z * 0.35f, vb.extents.z * 0.35f));
                smokeCandidates.Insert(0, hoodPos);
            }

            // =========================================================================
            // PASS 4: Sparse Open Sidewalk / Yard Ground Overgrowth (for open biome stages)
            // =========================================================================
            int ambientPatches = Mathf.RoundToInt(NextRange(rng, 14f, 24f) * palette.foliageDensity);
            for (int i = 0; i < ambientPatches; i++)
            {
                float x = NextRange(rng, playableRect.xMin + 1.4f, playableRect.xMax - 1.4f);
                float z = NextRange(rng, playableRect.yMin + 1.4f, playableRect.yMax - 1.4f);
                // Leave central horizontal road corridor clean if no curbs exist, focus on upper/lower sidewalk yards
                if (Mathf.Abs(z - gridCenterOffset.y) < 2.2f && rng.NextDouble() < 0.75) continue;

                Vector3 pos = new Vector3(x, 0.02f, z);
                if (IsNearExclusion(pos, exclusionPoints, 2.4f)) continue;
                if (IsInsideAnyBounds(pos, buildings, 0.25f) || IsInsideAnyBounds(pos, vehicles, 0.25f)) continue;

                double r = rng.NextDouble();
                if (r < 0.55)
                {
                    AddOvergrownWeedTuft(foliageBatch, rng, pos, palette, NextRange(rng, 0.75f, 1.35f));
                    if (rng.NextDouble() < 0.45)
                    {
                        AddRubbleCluster(rubbleBatch, rng, pos + new Vector3(NextRange(rng, -0.45f, 0.45f), 0f, NextRange(rng, -0.45f, 0.45f)), palette, 0.72f);
                    }
                }
                else if (r < 0.82)
                {
                    AddLowScrubBush(foliageBatch, rng, pos, palette, NextRange(rng, 0.70f, 1.15f));
                }
                else
                {
                    AddRubbleCluster(rubbleBatch, rng, pos, palette, NextRange(rng, 0.80f, 1.25f));
                }
            }

            // =========================================================================
            // FINALIZE: Bake 3 Combined Zero-Shadow Walk-Through Meshes (3 DrawCalls Total!)
            // =========================================================================
            AttachBakedMeshObject(root.transform, disposer, "Ruin_OvergrownFoliage", foliageBatch.BuildMesh("Ruin_FoliageBatch"), s_FoliageWindMat);
            AttachBakedMeshObject(root.transform, disposer, "Ruin_ConcreteRubble", rubbleBatch.BuildMesh("Ruin_RubbleBatch"), s_StaticClutterMat);
            AttachBakedMeshObject(root.transform, disposer, "Ruin_RustedScrap", scrapBatch.BuildMesh("Ruin_ScrapBatch"), s_StaticClutterMat);

            // =========================================================================
            // PASS 5: 1-2 Subtle Industrial Ruin Smoke Plumes
            // =========================================================================
            int smokeTarget = Mathf.Min(palette.maxSmokePlumes, smokeCandidates.Count);
            if (Application.isPlaying && smokeTarget > 0)
            {
                for (int i = 0; i < smokeTarget; i++)
                {
                    SpawnSubtleRuinSmoke(root.transform, smokeCandidates[i], i);
                }
            }
        }

        // =========================================================================
        //  PROCEDURAL PROP GEOMETRY GENERATORS (LOW-POLY STYLIZED RUIN LOOK)
        // =========================================================================

        private static void AddOvergrownWeedTuft(MeshBatchBuilder batch, System.Random rng, Vector3 center, BiomePalette pal, float scale)
        {
            int bladeCount = rng.Next(6, 11);
            bool goldenDominant = rng.NextDouble() < 0.58;
            for (int i = 0; i < bladeCount; i++)
            {
                float ang = (i / (float)bladeCount) * 360f + NextRange(rng, -24f, 24f);
                float radial = NextRange(rng, 0.02f, 0.24f) * scale;
                float rad = ang * Mathf.Deg2Rad;
                Vector3 rootPos = center + new Vector3(Mathf.Cos(rad) * radial, 0f, Mathf.Sin(rad) * radial);

                float w = NextRange(rng, 0.055f, 0.11f) * scale;
                float h = NextRange(rng, 0.22f, 0.58f) * scale;
                float lean = NextRange(rng, 0.22f, 0.68f);

                Color32 tipCol = (goldenDominant ? (rng.NextDouble() < 0.72) : (rng.NextDouble() < 0.30))
                    ? pal.grassGoldenTip
                    : pal.grassOliveTip;
                tipCol = JitterColor(rng, tipCol, 14);
                batch.AddGrassBlade(rootPos, w, h, ang, lean, pal.grassRoot, tipCol);
            }
        }

        private static void AddLowScrubBush(MeshBatchBuilder batch, System.Random rng, Vector3 center, BiomePalette pal, float scale)
        {
            // Layered stylized low-poly wild shrub cluster + protruding dry straw stalks
            int lobes = rng.Next(3, 6);
            for (int i = 0; i < lobes; i++)
            {
                float ang = (i / (float)lobes) * Mathf.PI * 2f + NextRange(rng, -0.4f, 0.4f);
                float dist = (i == 0 ? 0f : NextRange(rng, 0.14f, 0.30f) * scale);
                Vector3 p = center + new Vector3(Mathf.Cos(ang) * dist, 0f, Mathf.Sin(ang) * dist);
                float rx = NextRange(rng, 0.22f, 0.38f) * scale;
                float ry = NextRange(rng, 0.22f, 0.44f) * scale;
                float rz = NextRange(rng, 0.22f, 0.36f) * scale;

                Color32 topC = JitterColor(rng, pal.bushBright, 14);
                Color32 midC = JitterColor(rng, Color32.Lerp(pal.bushDark, pal.bushBright, 0.5f), 12);
                batch.AddRockChunk(p, rx, ry, rz, NextRange(rng, 0f, 360f), topC, midC, pal.bushDark);
            }

            // Add 4-6 dry golden stalks sticking out of the bush
            int stalks = rng.Next(4, 7);
            for (int s = 0; s < stalks; s++)
            {
                float a = NextRange(rng, 0f, 360f);
                float r = NextRange(rng, 0.08f, 0.32f) * scale;
                Vector3 rp = center + new Vector3(Mathf.Cos(a * Mathf.Deg2Rad) * r, 0.05f, Mathf.Sin(a * Mathf.Deg2Rad) * r);
                batch.AddGrassBlade(rp, 0.08f * scale, NextRange(rng, 0.35f, 0.65f) * scale, a, NextRange(rng, 0.35f, 0.72f), pal.grassRoot, pal.grassGoldenTip);
            }
        }

        private static void AddClimbingWallVine(MeshBatchBuilder batch, System.Random rng, Vector3 baseWallPos, Vector3 wallNormal, float maxHeight, BiomePalette pal)
        {
            Vector3 tangent = Vector3.Cross(Vector3.up, wallNormal).normalized;
            if (tangent.sqrMagnitude < 0.01f) tangent = Vector3.right;

            // Main vertical creeping stem + overlapping stylized leaf diamond patches
            int segments = rng.Next(6, 12);
            float lateralDrift = 0f;
            float baseOffset = 0.05f;

            for (int i = 0; i < segments; i++)
            {
                float frac = i / (float)Mathf.Max(1, segments - 1);
                float y = Mathf.Lerp(0.10f, maxHeight, frac);
                lateralDrift += NextRange(rng, -0.22f, 0.22f);
                lateralDrift = Mathf.Clamp(lateralDrift, -0.65f, 0.65f);

                Vector3 leafCenter = baseWallPos + tangent * lateralDrift + wallNormal * (baseOffset + (i % 2) * 0.03f);
                leafCenter.y = y;

                float leafW = NextRange(rng, 0.20f, 0.38f) * (1.15f - frac * 0.45f);
                float leafH = NextRange(rng, 0.24f, 0.44f);
                Vector3 upTilt = (Vector3.up + wallNormal * 0.22f).normalized;

                Vector3 pBot = leafCenter - upTilt * (leafH * 0.55f);
                Vector3 pTop = leafCenter + upTilt * (leafH * 0.55f);
                Vector3 pLeft = leafCenter - tangent * (leafW * 0.5f) + wallNormal * 0.04f;
                Vector3 pRight = leafCenter + tangent * (leafW * 0.5f) + wallNormal * 0.04f;

                Color32 cDark = JitterColor(rng, pal.vineDark, 10);
                Color32 cLight = JitterColor(rng, pal.vineLight, 14);
                float swayUv = Mathf.Clamp01(frac * 0.75f);

                batch.AddTri(pBot, pRight, pTop, cDark, cLight, cLight, new Vector2(0.5f, swayUv * 0.5f), new Vector2(1f, swayUv), new Vector2(0.5f, swayUv));
                batch.AddTri(pBot, pTop, pLeft, cDark, cLight, cDark, new Vector2(0.5f, swayUv * 0.5f), new Vector2(0.5f, swayUv), new Vector2(0f, swayUv));
            }
        }

        private static void AddRubbleCluster(MeshBatchBuilder batch, System.Random rng, Vector3 center, BiomePalette pal, float scale)
        {
            // 1-2 flat cracked concrete slab plates on ground
            int slabs = rng.Next(1, 3);
            for (int s = 0; s < slabs; s++)
            {
                Vector3 sp = center + new Vector3(NextRange(rng, -0.28f, 0.28f) * scale, 0.025f, NextRange(rng, -0.28f, 0.28f) * scale);
                Vector3 sz = new Vector3(NextRange(rng, 0.30f, 0.62f) * scale, NextRange(rng, 0.035f, 0.075f) * scale, NextRange(rng, 0.24f, 0.52f) * scale);
                Quaternion rot = Quaternion.Euler(NextRange(rng, -6f, 6f), NextRange(rng, 0f, 360f), NextRange(rng, -6f, 6f));
                batch.AddBox(sp, sz, rot, JitterColor(rng, pal.concreteTop, 10), pal.concreteMid, pal.concreteDark);
            }

            // 4-7 chunky rubble rocks & loose bricks around the slab
            int chunks = rng.Next(4, 8);
            for (int i = 0; i < chunks; i++)
            {
                float a = NextRange(rng, 0f, Mathf.PI * 2f);
                float d = NextRange(rng, 0.05f, 0.55f) * scale;
                Vector3 cp = center + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);

                if (rng.NextDouble() < 0.25)
                {
                    // Loose weathered brick
                    Vector3 bSz = new Vector3(0.18f * scale, 0.07f * scale, 0.09f * scale);
                    Quaternion bRot = Quaternion.Euler(NextRange(rng, -12f, 12f), NextRange(rng, 0f, 360f), NextRange(rng, -12f, 12f));
                    Color32 bCol = JitterColor(rng, pal.brickCol, 14);
                    batch.AddBox(cp + Vector3.up * 0.035f, bSz, bRot, bCol, bCol, pal.concreteDark);
                }
                else
                {
                    float rx = NextRange(rng, 0.07f, 0.20f) * scale;
                    float ry = NextRange(rng, 0.05f, 0.16f) * scale;
                    float rz = NextRange(rng, 0.07f, 0.18f) * scale;
                    batch.AddRockChunk(cp, rx, ry, rz, NextRange(rng, 0f, 360f), JitterColor(rng, pal.concreteTop, 12), pal.concreteMid, pal.concreteDark);
                }
            }
        }

        private static void AddRustedDrumCluster(MeshBatchBuilder batch, System.Random rng, Vector3 center, Vector3 wallNormal)
        {
            Vector3 tangent = Vector3.Cross(Vector3.up, wallNormal).normalized;
            if (tangent.sqrMagnitude < 0.01f) tangent = Vector3.right;

            Color32 drumSteel = new Color32(76, 70, 62, 255);
            Color32 drumRust = new Color32(138, 72, 38, 255);
            Color32 drumDarkCap = new Color32(46, 42, 38, 255);

            // Drum 1 (upright corroded industrial barrel)
            float r1 = NextRange(rng, 0.24f, 0.29f);
            float h1 = NextRange(rng, 0.68f, 0.84f);
            batch.AddCylinder(center + Vector3.up * (h1 * 0.5f), r1, h1, Quaternion.Euler(NextRange(rng, -3f, 3f), NextRange(rng, 0f, 360f), NextRange(rng, -3f, 3f)), 8, drumSteel, drumRust, drumDarkCap);

            // Drum 2 (twin barrel next to it — 70% upright, 30% tipped on its side!)
            if (rng.NextDouble() < 0.72)
            {
                Vector3 p2 = center + tangent * (r1 * 2.15f) + wallNormal * NextRange(rng, -0.04f, 0.10f);
                float r2 = NextRange(rng, 0.23f, 0.28f);
                float h2 = NextRange(rng, 0.66f, 0.80f);
                Color32 oliveRust = new Color32(88, 86, 62, 255);

                if (rng.NextDouble() < 0.30)
                {
                    // Tipped over on ground
                    Quaternion tipped = Quaternion.Euler(0f, NextRange(rng, 0f, 360f), 90f);
                    batch.AddCylinder(p2 + Vector3.up * r2, r2, h2, tipped, 8, oliveRust, drumRust, drumDarkCap);
                }
                else
                {
                    batch.AddCylinder(p2 + Vector3.up * (h2 * 0.5f), r2, h2, Quaternion.Euler(NextRange(rng, -2f, 2f), NextRange(rng, 0f, 360f), NextRange(rng, -2f, 2f)), 8, oliveRust, drumRust, drumDarkCap);
                }
            }
        }

        private static void AddFallenSteelPipe(MeshBatchBuilder batch, System.Random rng, Vector3 center, float yawDeg, float length)
        {
            float rad = NextRange(rng, 0.11f, 0.17f);
            Quaternion rot = Quaternion.Euler(0f, yawDeg, 90f);
            Color32 pipeSteel = new Color32(126, 130, 134, 255);
            Color32 pipeRust = new Color32(138, 76, 44, 255);
            Color32 pipeCap = new Color32(34, 34, 38, 255);

            Vector3 pipePos = center + Vector3.up * (rad * 0.85f);
            batch.AddCylinder(pipePos, rad, length, rot, 8, pipeSteel, pipeRust, pipeCap);

            // End flange collar ring for crisp retro-industrial silhouette
            Vector3 axis = rot * Vector3.up;
            batch.AddCylinder(pipePos + axis * (length * 0.36f), rad * 1.24f, 0.10f, rot, 8, pipeRust, pipeSteel, pipeCap);
        }

        private static void AddCorrugatedScrapSheet(MeshBatchBuilder batch, System.Random rng, Vector3 center, float yawDeg)
        {
            Color32 sheetTop = rng.NextDouble() < 0.5 ? new Color32(134, 78, 46, 255) : new Color32(96, 102, 108, 255);
            Color32 sheetDark = new Color32(62, 54, 48, 255);
            Quaternion rot = Quaternion.Euler(NextRange(rng, -5f, 8f), yawDeg, NextRange(rng, -5f, 8f));
            Vector3 sz = new Vector3(NextRange(rng, 0.55f, 0.95f), 0.028f, NextRange(rng, 0.42f, 0.72f));
            batch.AddBox(center + Vector3.up * 0.025f, sz, rot, sheetTop, sheetDark, sheetDark);
        }

        private static void AddBoardedUpPlanks(MeshBatchBuilder scrapBatch, System.Random rng, Vector3 baseWallPos, Vector3 wallNormal, float centerHeight)
        {
            Vector3 tangent = Vector3.Cross(Vector3.up, wallNormal).normalized;
            if (tangent.sqrMagnitude < 0.01f) tangent = Vector3.right;
            Quaternion wallBasis = Quaternion.LookRotation(wallNormal, Vector3.up);

            Color32 woodLight = new Color32(124, 96, 66, 255);
            Color32 woodMid = new Color32(94, 72, 48, 255);
            Color32 woodDark = new Color32(58, 44, 30, 255);

            int plankCount = rng.Next(2, 4);
            for (int i = 0; i < plankCount; i++)
            {
                float yOff = (i - (plankCount - 1) * 0.5f) * NextRange(rng, 0.19f, 0.26f);
                float tiltDeg = NextRange(rng, -14f, 14f);
                float len = NextRange(rng, 0.85f, 1.32f);
                float h = NextRange(rng, 0.11f, 0.16f);

                Vector3 pos = baseWallPos + wallNormal * (0.045f + (i % 2) * 0.025f) + tangent * NextRange(rng, -0.10f, 0.10f);
                pos.y = Mathf.Max(0.45f, centerHeight + yOff);

                Quaternion rot = wallBasis * Quaternion.Euler(0f, 0f, tiltDeg);
                Color32 cTop = JitterColor(rng, woodLight, 12);
                Color32 cSide = JitterColor(rng, woodMid, 10);
                scrapBatch.AddBox(pos, new Vector3(len, h, 0.042f), rot, cTop, cSide, woodDark);
            }
        }

        private static void AddDarkOilPuddle(MeshBatchBuilder scrapBatch, System.Random rng, Vector3 center, float radius)
        {
            // Flat irregular low-poly oil slick under wrecked car engines (0 extra DrawCalls, walk-through)
            const int sides = 8;
            Color32 coreCol = new Color32(20, 19, 22, 255);
            Color32 rimCol = new Color32(34, 30, 28, 255);

            Vector3[] ring = new Vector3[sides];
            float rx = radius * NextRange(rng, 0.85f, 1.25f);
            float rz = radius * NextRange(rng, 0.75f, 1.15f);
            float yaw = NextRange(rng, 0f, Mathf.PI * 2f);
            float cy = Mathf.Cos(yaw), sy = Mathf.Sin(yaw);

            for (int i = 0; i < sides; i++)
            {
                float a = (i / (float)sides) * Mathf.PI * 2f;
                float rj = NextRange(rng, 0.76f, 1.18f);
                float lx = Mathf.Cos(a) * rx * rj;
                float lz = Mathf.Sin(a) * rz * rj;
                float wx = lx * cy - lz * sy;
                float wz = lx * sy + lz * cy;
                ring[i] = new Vector3(center.x + wx, center.y, center.z + wz);
            }

            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                scrapBatch.AddTri(center, ring[next], ring[i], coreCol, rimCol, rimCol, Vector2.zero, Vector2.zero, Vector2.zero);
            }
        }

        /// <summary>
        /// Deterministic 30% worn / 70% normal vehicle roll from (stageSeed + quantized world position).
        /// Bit-exact identical on Host and Co-op Clients with zero network packets and order-independent.
        /// </summary>
        private static bool IsDeterministicWornVehicle(int stageSeed, Vector3 worldPos)
        {
            unchecked
            {
                int qx = Mathf.RoundToInt(worldPos.x * 4f);
                int qz = Mathf.RoundToInt(worldPos.z * 4f);
                uint h = (uint)stageSeed ^ 0x9E3779B9u;
                h ^= (uint)(qx * 73856093);
                h *= 0x85EBCA6Bu;
                h ^= (uint)(qz * 19349663);
                h *= 0xC2B2AE35u;
                h ^= h >> 16;
                return (int)(h % 100u) < WornVehicleChancePercent;
            }
        }

        private static void ApplyWorldWeatheringToContainer(Transform envContainer, BiomeType biome, int stageSeed)
        {
            if (envContainer == null) return;
            if (s_WeatheredWorldLitShader == null)
            {
                s_WeatheredWorldLitShader = Shader.Find("Custom/WeatheredWorldLit");
            }
            if (s_WeatheredWorldLitShader == null) return;

            bool isCamp = biome == BiomeType.SpecialEvent;

            for (int i = 0; i < envContainer.childCount; i++)
            {
                Transform child = envContainer.GetChild(i);
                if (child == null || !child.gameObject.activeSelf) continue;
                string n = child.name;
                if (n.StartsWith("StreetAsphalt_") || n == "OvergrownRuinDressing") continue;

                WeatheringProfile profile;
                if (isCamp)
                {
                    profile = WeatheringProfile.Camp;
                }
                else if (IsVehicleName(n))
                {
                    profile = IsDeterministicWornVehicle(stageSeed, child.position)
                        ? WeatheringProfile.Vehicle
                        : WeatheringProfile.VehicleClean;
                }
                else if (n.StartsWith("Apoc_Prop_") || n.StartsWith("Prop_"))
                {
                    profile = WeatheringProfile.Prop;
                }
                else
                {
                    profile = WeatheringProfile.Building;
                }

                ApplyWorldWeatheringToObjectTree(child, profile);
            }
        }

        private static void ApplyWorldWeatheringToObjectTree(Transform root, WeatheringProfile profile)
        {
            s_TempRenderers.Clear();
            root.GetComponentsInChildren(true, s_TempRenderers);
            for (int i = 0; i < s_TempRenderers.Count; i++)
            {
                Renderer r = s_TempRenderers[i];
                if (r == null || r is ParticleSystemRenderer || r is SpriteRenderer || r is LineRenderer) continue;
                if (r.name.IndexOf("DoorWarp", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;

                Material[] mats = r.sharedMaterials;
                if (mats == null || mats.Length == 0) continue;

                bool changed = false;
                for (int m = 0; m < mats.Length; m++)
                {
                    Material src = mats[m];
                    if (!ShouldWeatherMaterial(src)) continue;

                    Material weathered = GetOrCreateWeatheredMaterial(src, profile);
                    if (weathered != null && weathered != src)
                    {
                        mats[m] = weathered;
                        changed = true;
                    }
                }

                if (changed)
                {
                    r.sharedMaterials = mats;
                }
            }
            s_TempRenderers.Clear();
        }

        private static bool ShouldWeatherMaterial(Material mat)
        {
            if (mat == null || mat.shader == null) return false;
            string sName = mat.shader.name;
            if (sName != "Universal Render Pipeline/Lit" && sName != "Universal Render Pipeline/Simple Lit")
            {
                return false;
            }
            if (mat.renderQueue >= 2600) return false;
            if (mat.HasProperty("_Surface") && mat.GetFloat("_Surface") > 0.5f) return false;

            string mName = mat.name ?? "";
            if (mName.IndexOf("Glass", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                mName.IndexOf("Water", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                mName.IndexOf("Neon", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                mName.IndexOf("Glow", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                mName.IndexOf("Light", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                mName.IndexOf("Signal", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                mName.IndexOf("Foliage", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                mName.IndexOf("Blossom", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                mName.IndexOf("Grass", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                mName.IndexOf("Road_", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return false;
            }
            return true;
        }

        // =========================================================================
        //  BUILDING INTERIOR WEATHERING & ABANDONED RUIN CLUTTER PASS
        // =========================================================================

        /// <summary>
        /// Dresses a generated building interior room with post-apocalyptic wall/floor/furniture weathering,
        /// scattered loose papers, broken floor tiles & plaster rubble, shattered window glass shards,
        /// water-leak stains, crooked window planks, crushed boxes/cans, and creeping indoor corner moss/vines.
        /// Uses ONLY 2 batched DrawCalls (0 Colliders, 0 ShadowCasters) and is 100% deterministic from interiorSeed.
        /// </summary>
        public static void DressInteriorRoom(
            Transform interiorRoot,
            Renderer floorBaseRenderer,
            InteriorTheme theme,
            float roomWidth,
            float roomDepth,
            float wallHeight,
            int interiorSeed,
            Vector3 playerSpawnPos)
        {
            if (interiorRoot == null) return;

            Transform existing = interiorRoot.Find("InteriorRuinDressing");
            if (existing != null)
            {
                if (Application.isPlaying) Object.Destroy(existing.gameObject);
                else Object.DestroyImmediate(existing.gameObject);
            }

            // Keep building interiors inside an inhabited Survivor Camp clean, tidy, and well-maintained!
            if (IsCurrentStageInhabitedSurvivorCamp())
            {
                return;
            }

            EnsureMaterials();

            GameObject dressRoot = new GameObject("InteriorRuinDressing");
            dressRoot.transform.SetParent(interiorRoot, false);
            RuntimeMeshDisposer disposer = dressRoot.AddComponent<RuntimeMeshDisposer>();

            // 1. Upgrade interior walls, floor tiles, furniture & base floor to WeatheredWorldLit (room-scoped cache, 0 VRAM leak!)
            ApplyWorldWeatheringToInterior(interiorRoot, floorBaseRenderer, disposer);

            System.Random rng = new System.Random(interiorSeed ^ 0x3D6E29F5);

            // 2. Collect exclusion zones (player spawn, exit portal, stairs, and existing furniture bounds)
            List<Vector3> portalExclusions = new List<Vector3>(8);
            portalExclusions.Add(playerSpawnPos);

            List<Bounds> furnitureBounds = new List<Bounds>(16);
            List<Vector3> windowBackWallPositions = new List<Vector3>(6);

            for (int i = 0; i < interiorRoot.childCount; i++)
            {
                Transform ch = interiorRoot.GetChild(i);
                if (ch == null || !ch.gameObject.activeSelf) continue;
                string n = ch.name;
                if (n == "InteriorRuinDressing") continue;

                if (n.IndexOf("ExitPortal", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Stairs", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    portalExclusions.Add(ch.position);
                    continue;
                }

                if (n.IndexOf("Window", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    windowBackWallPositions.Add(ch.position);
                    continue;
                }

                if (n.StartsWith("Wall_") || n.StartsWith("Tile_") || n.StartsWith("FloorPlank_") ||
                    n.StartsWith("HazardStripe_") || n.StartsWith("InteriorLight") ||
                    n.StartsWith("InteriorFloor") || n.Contains("Backstop") || n == "HouseRug")
                {
                    continue;
                }

                if (TryComputeObjectWorldBounds(ch, out Bounds fb))
                {
                    furnitureBounds.Add(fb);
                }
            }

            float halfW = roomWidth * 0.5f;
            float halfD = roomDepth * 0.5f;
            float innerMinX = -halfW + 0.45f;
            float innerMaxX = halfW - 0.45f;
            float innerMinZ = -halfD + 0.55f;
            float innerMaxZ = halfD - 0.45f;

            MeshBatchBuilder clutterBatch = new MeshBatchBuilder();
            MeshBatchBuilder foliageBatch = new MeshBatchBuilder();

            BiomePalette indoorPal = new BiomePalette
            {
                grassRoot = new Color32(46, 56, 32, 255),
                grassGoldenTip = new Color32(142, 134, 72, 255),
                grassOliveTip = new Color32(78, 108, 48, 255),
                bushDark = new Color32(38, 56, 28, 255),
                bushBright = new Color32(72, 98, 44, 255),
                vineDark = new Color32(36, 58, 28, 255),
                vineLight = new Color32(74, 106, 44, 255),
                concreteTop = new Color32(148, 142, 132, 255),
                concreteMid = new Color32(114, 108, 100, 255),
                concreteDark = new Color32(72, 68, 64, 255),
                brickCol = new Color32(142, 82, 58, 255),
                foliageDensity = 1.0f,
                rubbleDensity = 1.0f,
                scrapDensity = 1.0f,
                maxSmokePlumes = 0
            };

            // =========================================================================
            // PASS A: Loose Scattered Papers, Flyers & Fallen Documents across the Floor
            // =========================================================================
            int paperClusters = theme == InteriorTheme.Clinic ? rng.Next(7, 11)
                              : theme == InteriorTheme.CornerShop ? rng.Next(6, 10)
                              : rng.Next(4, 8);
            for (int i = 0; i < paperClusters; i++)
            {
                Vector3 p = new Vector3(
                    NextRange(rng, innerMinX + 0.35f, innerMaxX - 0.35f),
                    0.024f,
                    NextRange(rng, innerMinZ + 0.35f, innerMaxZ - 0.35f));
                if (IsNearExclusion(p, portalExclusions, 1.35f)) continue;
                if (IsPointInsideAnyBounds(p, furnitureBounds, 0.12f)) continue;

                AddScatteredPapers(clutterBatch, rng, p, theme);
            }

            // =========================================================================
            // PASS B: Floor Stains (Dust, Water Leaks, Oil/Grime) + Broken Tiles & Plaster Rubble
            // =========================================================================
            int stainCount = rng.Next(4, 8);
            for (int i = 0; i < stainCount; i++)
            {
                Vector3 sp = new Vector3(
                    NextRange(rng, innerMinX + 0.25f, innerMaxX - 0.25f),
                    0.020f,
                    NextRange(rng, innerMinZ + 0.25f, innerMaxZ - 0.25f));
                if (IsNearExclusion(sp, portalExclusions, 1.4f)) continue;
                if (IsPointInsideAnyBounds(sp, furnitureBounds, 0.10f)) continue;

                AddInteriorFloorStain(clutterBatch, rng, sp, theme, NextRange(rng, 0.45f, 0.95f));
            }

            // Wall-corner & perimeter plaster rubble, crushed cardboard boxes, fallen planks & tin cans
            int wallClutterCount = rng.Next(8, 14);
            for (int i = 0; i < wallClutterCount; i++)
            {
                Vector3 cp = PickInteriorWallEdgePoint(rng, halfW, halfD, NextRange(rng, 0.22f, 0.65f), out Vector3 inwardNormal);
                cp.y = 0.022f;
                if (IsNearExclusion(cp, portalExclusions, 1.85f)) continue;
                if (IsPointInsideAnyBounds(cp, furnitureBounds, 0.18f)) continue;

                double roll = rng.NextDouble();
                if (roll < 0.34)
                {
                    AddRubbleCluster(clutterBatch, rng, cp, indoorPal, NextRange(rng, 0.55f, 0.92f));
                }
                else if (roll < 0.62)
                {
                    AddCrushedCardboardAndCans(clutterBatch, rng, cp, theme);
                }
                else if (roll < 0.84)
                {
                    AddFallenInteriorPlanks(clutterBatch, rng, cp);
                }
                else if (theme == InteriorTheme.Warehouse)
                {
                    AddFallenSteelPipe(clutterBatch, rng, cp, NextRange(rng, 0f, 360f), NextRange(rng, 0.75f, 1.25f));
                }
                else
                {
                    AddFallenBooksAndFrame(clutterBatch, rng, cp);
                }
            }

            // =========================================================================
            // PASS C: Shattered Glass Shards & Crooked Boarded Planks Under/Across Windows
            // =========================================================================
            // If window transforms weren't named "Window", synthesize 2-3 back-wall window zones cleanly
            if (windowBackWallPositions.Count == 0)
            {
                int wCount = roomWidth >= 13f ? 3 : 2;
                for (int w = 0; w < wCount; w++)
                {
                    float wx = Mathf.Lerp(-halfW * 0.62f, halfW * 0.62f, wCount == 1 ? 0.5f : w / (float)(wCount - 1));
                    windowBackWallPositions.Add(new Vector3(wx, wallHeight * 0.64f, halfD - 0.12f));
                }
            }

            for (int i = 0; i < windowBackWallPositions.Count; i++)
            {
                Vector3 wp = windowBackWallPositions[i];
                // Shattered glass shards on floor just below the window
                Vector3 floorBelow = new Vector3(wp.x + NextRange(rng, -0.35f, 0.35f), 0.023f, halfD - NextRange(rng, 0.42f, 1.15f));
                if (!IsPointInsideAnyBounds(floorBelow, furnitureBounds, 0.08f) && !IsNearExclusion(floorBelow, portalExclusions, 1.3f))
                {
                    AddShatteredGlassShards(clutterBatch, rng, floorBelow);
                }

                // 55% chance to nail 1-2 crooked wooden boards partly across a broken window
                if (rng.NextDouble() < 0.55)
                {
                    Vector3 boardPos = new Vector3(wp.x, Mathf.Clamp(wp.y, 1.4f, wallHeight - 0.45f), halfD - 0.07f);
                    AddBoardedUpPlanks(clutterBatch, rng, boardPos, Vector3.back, boardPos.y);
                }

                // 45% chance for creeping vines/moss peeking through the window sill down the back wall
                if (rng.NextDouble() < 0.48)
                {
                    Vector3 vineBase = new Vector3(wp.x + NextRange(rng, -0.65f, 0.65f), 0.02f, halfD - 0.06f);
                    AddClimbingWallVine(foliageBatch, rng, vineBase, Vector3.back, Mathf.Min(wallHeight * 0.78f, 2.35f), indoorPal);
                }
            }

            // =========================================================================
            // PASS D: Damp Corner Moss & Creeping Floor Weeds (Subtle Indoor Overgrowth)
            // =========================================================================
            Vector3[] corners =
            {
                new Vector3(-halfW + 0.32f, 0.02f,  halfD - 0.32f),
                new Vector3( halfW - 0.32f, 0.02f,  halfD - 0.32f),
                new Vector3(-halfW + 0.32f, 0.02f, -halfD + 0.42f),
                new Vector3( halfW - 0.32f, 0.02f, -halfD + 0.42f)
            };

            for (int c = 0; c < corners.Length; c++)
            {
                Vector3 corner = corners[c];
                if (IsNearExclusion(corner, portalExclusions, 1.6f)) continue;
                if (IsPointInsideAnyBounds(corner, furnitureBounds, 0.15f)) continue;

                if (rng.NextDouble() < 0.72)
                {
                    AddRubbleCluster(clutterBatch, rng, corner, indoorPal, NextRange(rng, 0.55f, 0.85f));
                }
                if (rng.NextDouble() < 0.60)
                {
                    AddOvergrownWeedTuft(foliageBatch, rng, corner + new Vector3(NextRange(rng, -0.18f, 0.18f), 0f, NextRange(rng, -0.18f, 0.18f)), indoorPal, NextRange(rng, 0.52f, 0.88f));
                }
            }

            // Bake into just 2 combined Meshes (2 DrawCalls total, 0 Colliders, 0 ShadowCasters!)
            AttachBakedMeshObject(dressRoot.transform, disposer, "Ruin_InteriorClutter", clutterBatch.BuildMesh("Ruin_InteriorClutterBatch"), s_StaticClutterMat);
            AttachBakedMeshObject(dressRoot.transform, disposer, "Ruin_InteriorFoliage", foliageBatch.BuildMesh("Ruin_InteriorFoliageBatch"), s_FoliageWindMat);
        }

        private static void ApplyWorldWeatheringToInterior(Transform interiorRoot, Renderer floorBaseRenderer, RuntimeMeshDisposer disposer)
        {
            if (s_WeatheredWorldLitShader == null)
            {
                s_WeatheredWorldLitShader = Shader.Find("Custom/WeatheredWorldLit");
            }
            if (s_WeatheredWorldLitShader == null) return;

            // Room-scoped material map so temporary room materials are destroyed cleanly on exit (zero static leak)
            Dictionary<Material, Material> roomMatMap = new Dictionary<Material, Material>();

            Material ConvertInteriorMat(Material src)
            {
                if (!ShouldWeatherInteriorMaterial(src)) return src;
                if (roomMatMap.TryGetValue(src, out Material existing)) return existing;

                Material wm = CreateWeatheredMaterialInstance(src, WeatheringProfile.Interior);
                roomMatMap[src] = wm;
                disposer.OwnedMaterials.Add(wm);
                return wm;
            }

            if (floorBaseRenderer != null && floorBaseRenderer.sharedMaterial != null)
            {
                Material floorWeathered = ConvertInteriorMat(floorBaseRenderer.sharedMaterial);
                if (floorWeathered != null && floorWeathered != floorBaseRenderer.sharedMaterial)
                {
                    floorBaseRenderer.sharedMaterial = floorWeathered;
                }
            }

            Renderer[] renderers = interiorRoot.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || r is ParticleSystemRenderer || r is SpriteRenderer || r is LineRenderer) continue;
                if (r.GetComponentInParent<InteriorWindowDayNightController>() != null) continue;
                if (r.GetComponentInParent<BuildingExitPortal>() != null) continue;
                if (r.GetComponentInParent<BuildingStairsPortal>() != null) continue;

                string rn = r.name;
                if (rn.IndexOf("Window", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    rn.IndexOf("Pane", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    rn.IndexOf("Portal", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    rn.IndexOf("Beacon", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    rn.IndexOf("Lamp", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    rn.IndexOf("Glow", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    continue;
                }

                Material[] mats = r.sharedMaterials;
                if (mats == null || mats.Length == 0) continue;

                bool changed = false;
                for (int m = 0; m < mats.Length; m++)
                {
                    Material src = mats[m];
                    Material wm = ConvertInteriorMat(src);
                    if (wm != null && wm != src)
                    {
                        mats[m] = wm;
                        changed = true;
                    }
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        private static bool ShouldWeatherInteriorMaterial(Material mat)
        {
            if (!ShouldWeatherMaterial(mat)) return false;
            if (mat.HasProperty("_EmissionColor"))
            {
                Color em = mat.GetColor("_EmissionColor");
                if (em.maxColorComponent > 0.08f) return false;
            }
            return true;
        }

        private static Vector3 PickInteriorWallEdgePoint(System.Random rng, float halfW, float halfD, float inset, out Vector3 inwardNormal)
        {
            int side = rng.Next(0, 4);
            switch (side)
            {
                case 0: // Back wall (+Z)
                    inwardNormal = Vector3.back;
                    return new Vector3(NextRange(rng, -halfW + 0.65f, halfW - 0.65f), 0f, halfD - inset);
                case 1: // Left wall (-X)
                    inwardNormal = Vector3.right;
                    return new Vector3(-halfW + inset, 0f, NextRange(rng, -halfD + 0.85f, halfD - 0.65f));
                case 2: // Right wall (+X)
                    inwardNormal = Vector3.left;
                    return new Vector3(halfW - inset, 0f, NextRange(rng, -halfD + 0.85f, halfD - 0.65f));
                default: // Front cutaway wall (-Z)
                    inwardNormal = Vector3.forward;
                    return new Vector3(NextRange(rng, -halfW + 0.85f, halfW - 0.85f), 0f, -halfD + inset + 0.15f);
            }
        }

        private static bool IsPointInsideAnyBounds(Vector3 pos, List<Bounds> list, float pad)
        {
            for (int i = 0; i < list.Count; i++)
            {
                Bounds b = list[i];
                if (pos.x >= b.min.x - pad && pos.x <= b.max.x + pad &&
                    pos.z >= b.min.z - pad && pos.z <= b.max.z + pad)
                {
                    return true;
                }
            }
            return false;
        }

        private static void AddScatteredPapers(MeshBatchBuilder batch, System.Random rng, Vector3 center, InteriorTheme theme)
        {
            int count = rng.Next(3, 7);
            Color32 paperBase = theme == InteriorTheme.Clinic
                ? new Color32(204, 210, 206, 255)
                : new Color32(198, 188, 162, 255);
            Color32 paperAged = new Color32(170, 156, 128, 255);

            for (int i = 0; i < count; i++)
            {
                Vector3 p = center + new Vector3(NextRange(rng, -0.65f, 0.65f), 0.002f * i, NextRange(rng, -0.65f, 0.65f));
                float w = NextRange(rng, 0.16f, 0.26f);
                float h = NextRange(rng, 0.22f, 0.34f);
                Quaternion rot = Quaternion.Euler(0f, NextRange(rng, 0f, 360f), 0f);
                Color32 col = JitterColor(rng, (i % 2 == 0) ? paperBase : paperAged, 10);
                batch.AddBox(p, new Vector3(w, 0.008f, h), rot, col, col, col);
            }
        }

        private static void AddInteriorFloorStain(MeshBatchBuilder batch, System.Random rng, Vector3 center, InteriorTheme theme, float radius)
        {
            const int sides = 7;
            Color32 core = theme == InteriorTheme.Warehouse
                ? new Color32(34, 32, 30, 255)
                : new Color32(72, 66, 56, 255);
            Color32 rim = theme == InteriorTheme.Warehouse
                ? new Color32(58, 54, 48, 255)
                : new Color32(102, 95, 82, 255);

            Vector3[] ring = new Vector3[sides];
            float rx = radius * NextRange(rng, 0.8f, 1.3f);
            float rz = radius * NextRange(rng, 0.7f, 1.2f);
            float yaw = NextRange(rng, 0f, Mathf.PI * 2f);
            float cy = Mathf.Cos(yaw), sy = Mathf.Sin(yaw);

            for (int i = 0; i < sides; i++)
            {
                float a = (i / (float)sides) * Mathf.PI * 2f;
                float rj = NextRange(rng, 0.74f, 1.18f);
                float lx = Mathf.Cos(a) * rx * rj;
                float lz = Mathf.Sin(a) * rz * rj;
                ring[i] = new Vector3(center.x + (lx * cy - lz * sy), center.y, center.z + (lx * sy + lz * cy));
            }
            for (int i = 0; i < sides; i++)
            {
                batch.AddTri(center, ring[(i + 1) % sides], ring[i], core, rim, rim, Vector2.zero, Vector2.zero, Vector2.zero);
            }
        }

        private static void AddCrushedCardboardAndCans(MeshBatchBuilder batch, System.Random rng, Vector3 center, InteriorTheme theme)
        {
            // Crushed/collapsed cardboard box
            Color32 boxTop = new Color32(142, 114, 78, 255);
            Color32 boxSide = new Color32(112, 88, 58, 255);
            Color32 boxDark = new Color32(76, 58, 38, 255);

            Quaternion rot = Quaternion.Euler(NextRange(rng, -6f, 6f), NextRange(rng, 0f, 360f), NextRange(rng, -8f, 8f));
            Vector3 sz = new Vector3(NextRange(rng, 0.34f, 0.56f), NextRange(rng, 0.10f, 0.24f), NextRange(rng, 0.30f, 0.48f));
            batch.AddBox(center + Vector3.up * (sz.y * 0.5f), sz, rot, JitterColor(rng, boxTop, 10), boxSide, boxDark);

            // 2-3 tiny tipped tin cans / medical vials scattered beside the box
            int cans = rng.Next(2, 4);
            for (int i = 0; i < cans; i++)
            {
                Vector3 cp = center + new Vector3(NextRange(rng, -0.45f, 0.45f), 0.045f, NextRange(rng, -0.45f, 0.45f));
                Color32 cBody = theme == InteriorTheme.Clinic
                    ? new Color32(176, 118, 52, 255)
                    : (i % 2 == 0 ? new Color32(148, 66, 48, 255) : new Color32(118, 126, 130, 255));
                Quaternion cRot = (i == 0)
                    ? Quaternion.Euler(0f, NextRange(rng, 0f, 360f), 90f)
                    : Quaternion.identity;
                batch.AddCylinder(cp, 0.042f, 0.11f, cRot, 6, cBody, new Color32(92, 74, 58, 255), new Color32(62, 62, 64, 255));
            }
        }

        private static void AddFallenInteriorPlanks(MeshBatchBuilder batch, System.Random rng, Vector3 center)
        {
            Color32 wTop = new Color32(126, 98, 68, 255);
            Color32 wSide = new Color32(92, 70, 48, 255);
            Color32 wDark = new Color32(58, 44, 30, 255);

            int planks = rng.Next(2, 4);
            for (int i = 0; i < planks; i++)
            {
                Vector3 p = center + new Vector3(NextRange(rng, -0.25f, 0.25f), 0.025f + i * 0.026f, NextRange(rng, -0.25f, 0.25f));
                Quaternion r = Quaternion.Euler(NextRange(rng, -4f, 4f), NextRange(rng, 0f, 360f), NextRange(rng, -4f, 4f));
                batch.AddBox(p, new Vector3(NextRange(rng, 0.65f, 1.15f), 0.032f, NextRange(rng, 0.11f, 0.16f)), r, JitterColor(rng, wTop, 10), wSide, wDark);
            }
        }

        private static void AddFallenBooksAndFrame(MeshBatchBuilder batch, System.Random rng, Vector3 center)
        {
            Color32[] bookCovers =
            {
                new Color32(128, 52, 46, 255),
                new Color32(52, 76, 104, 255),
                new Color32(68, 92, 58, 255),
                new Color32(142, 114, 62, 255)
            };
            int count = rng.Next(2, 5);
            for (int i = 0; i < count; i++)
            {
                Color32 cov = bookCovers[rng.Next(bookCovers.Length)];
                Vector3 p = center + new Vector3(NextRange(rng, -0.35f, 0.35f), 0.02f + (i % 2) * 0.03f, NextRange(rng, -0.35f, 0.35f));
                Quaternion r = Quaternion.Euler(0f, NextRange(rng, 0f, 360f), 0f);
                batch.AddBox(p, new Vector3(0.20f, 0.038f, 0.27f), r, cov, new Color32(198, 190, 168, 255), cov);
            }
        }

        private static void AddShatteredGlassShards(MeshBatchBuilder batch, System.Random rng, Vector3 center)
        {
            Color32 glassBright = new Color32(168, 194, 206, 255);
            Color32 glassMid = new Color32(124, 150, 164, 255);
            int shards = rng.Next(6, 12);
            for (int i = 0; i < shards; i++)
            {
                Vector3 sp = center + new Vector3(NextRange(rng, -0.55f, 0.55f), 0.002f, NextRange(rng, -0.35f, 0.45f));
                float a = NextRange(rng, 0f, Mathf.PI * 2f);
                float len = NextRange(rng, 0.06f, 0.16f);
                float wid = NextRange(rng, 0.03f, 0.08f);
                Vector3 fwd = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 right = new Vector3(-fwd.z, 0f, fwd.x);
                batch.AddTri(sp - right * wid, sp + right * wid, sp + fwd * len, glassMid, glassBright, glassBright, Vector2.zero, Vector2.zero, Vector2.zero);
            }
        }

        private static void RestoreOriginalMaterialsOnContainer(Transform envContainer)
        {
            if (envContainer == null || s_OriginalMatByWeathered.Count == 0) return;
            s_TempRenderers.Clear();
            envContainer.GetComponentsInChildren(true, s_TempRenderers);
            for (int i = 0; i < s_TempRenderers.Count; i++)
            {
                Renderer r = s_TempRenderers[i];
                if (r == null) continue;
                Material[] mats = r.sharedMaterials;
                if (mats == null || mats.Length == 0) continue;

                bool changed = false;
                for (int m = 0; m < mats.Length; m++)
                {
                    if (mats[m] != null && s_OriginalMatByWeathered.TryGetValue(mats[m], out Material orig) && orig != null)
                    {
                        mats[m] = orig;
                        changed = true;
                    }
                }
                if (changed) r.sharedMaterials = mats;
            }
            s_TempRenderers.Clear();
        }

        private static Material GetOrCreateWeatheredMaterial(Material src, WeatheringProfile profile)
        {
            var key = (src, profile);
            if (s_WeatheredMatCache.TryGetValue(key, out Material cached) && cached != null)
            {
                return cached;
            }

            Material wm = CreateWeatheredMaterialInstance(src, profile);
            s_WeatheredMatCache[key] = wm;
            s_OriginalMatByWeathered[wm] = src;
            return wm;
        }

        private static Material CreateWeatheredMaterialInstance(Material src, WeatheringProfile profile)
        {
            Material wm = new Material(s_WeatheredWorldLitShader)
            {
                name = $"{src.name}_Weathered_{profile}",
                enableInstancing = true
            };

            if (src.HasProperty("_BaseMap"))
            {
                Texture tex = src.GetTexture("_BaseMap");
                if (tex != null)
                {
                    wm.SetTexture("_BaseMap", tex);
                    wm.SetTextureScale("_BaseMap", src.GetTextureScale("_BaseMap"));
                    wm.SetTextureOffset("_BaseMap", src.GetTextureOffset("_BaseMap"));
                }
            }
            else if (src.mainTexture != null)
            {
                wm.SetTexture("_BaseMap", src.mainTexture);
            }

            Color col = src.HasProperty("_BaseColor")
                ? src.GetColor("_BaseColor")
                : (src.HasProperty("_Color") ? src.color : Color.white);
            wm.SetColor("_BaseColor", col);

            float smooth = src.HasProperty("_Smoothness") ? Mathf.Min(src.GetFloat("_Smoothness"), 0.24f) : 0.14f;
            float metal = src.HasProperty("_Metallic") ? src.GetFloat("_Metallic") : 0f;
            wm.SetFloat("_Smoothness", smooth);
            wm.SetFloat("_Metallic", metal);

            switch (profile)
            {
                case WeatheringProfile.Vehicle:
                    wm.SetFloat("_WeatheringStrength", 1.25f);
                    wm.SetFloat("_GroundDirtHeight", 0.85f);
                    wm.SetFloat("_GroundDirtStrength", 0.72f);
                    wm.SetFloat("_StreakStrength", 0.56f);
                    wm.SetFloat("_TopDustStrength", 0.62f);
                    wm.SetFloat("_RustStrength", 0.82f);
                    wm.SetFloat("_DesaturateAmount", 0.28f);
                    wm.SetFloat("_DamageStrength", 0.78f);
                    break;

                case WeatheringProfile.VehicleClean:
                    // Normal clean vehicle (70%): no rust/grime/scratches, still receives global rain wetness & roof snow!
                    wm.SetFloat("_WeatheringStrength", 0.0f);
                    wm.SetFloat("_GroundDirtHeight", 0.50f);
                    wm.SetFloat("_GroundDirtStrength", 0.0f);
                    wm.SetFloat("_StreakStrength", 0.0f);
                    wm.SetFloat("_TopDustStrength", 0.0f);
                    wm.SetFloat("_RustStrength", 0.0f);
                    wm.SetFloat("_DesaturateAmount", 0.0f);
                    wm.SetFloat("_DamageStrength", 0.0f);
                    break;

                case WeatheringProfile.Prop:
                    wm.SetFloat("_WeatheringStrength", 0.95f);
                    wm.SetFloat("_GroundDirtHeight", 0.65f);
                    wm.SetFloat("_GroundDirtStrength", 0.54f);
                    wm.SetFloat("_StreakStrength", 0.30f);
                    wm.SetFloat("_TopDustStrength", 0.42f);
                    wm.SetFloat("_RustStrength", 0.40f);
                    wm.SetFloat("_DesaturateAmount", 0.14f);
                    wm.SetFloat("_DamageStrength", 0.28f);
                    break;

                case WeatheringProfile.Camp:
                    wm.SetFloat("_WeatheringStrength", 0.55f);
                    wm.SetFloat("_GroundDirtHeight", 0.75f);
                    wm.SetFloat("_GroundDirtStrength", 0.38f);
                    wm.SetFloat("_StreakStrength", 0.22f);
                    wm.SetFloat("_TopDustStrength", 0.28f);
                    wm.SetFloat("_RustStrength", 0.18f);
                    wm.SetFloat("_DesaturateAmount", 0.08f);
                    wm.SetFloat("_DamageStrength", 0.10f);
                    break;

                case WeatheringProfile.Interior:
                    // Dusty abandoned interior: scuffed floorboards/tiles, baseboard grime, wall water-leaks, aged wood/paint
                    wm.SetFloat("_WeatheringStrength", 0.85f);
                    wm.SetFloat("_GroundDirtHeight", 0.72f);
                    wm.SetFloat("_GroundDirtStrength", 0.46f);
                    wm.SetFloat("_StreakStrength", 0.44f);
                    wm.SetFloat("_TopDustStrength", 0.38f);
                    wm.SetFloat("_RustStrength", 0.16f);
                    wm.SetFloat("_DesaturateAmount", 0.18f);
                    wm.SetFloat("_DamageStrength", 0.18f);
                    break;

                case WeatheringProfile.Building:
                default:
                    wm.SetFloat("_WeatheringStrength", 0.96f);
                    wm.SetFloat("_GroundDirtHeight", 1.25f);
                    wm.SetFloat("_GroundDirtStrength", 0.64f);
                    wm.SetFloat("_StreakStrength", 0.48f);
                    wm.SetFloat("_TopDustStrength", 0.48f);
                    wm.SetFloat("_RustStrength", 0.28f);
                    wm.SetFloat("_DesaturateAmount", 0.16f);
                    wm.SetFloat("_DamageStrength", 0.22f);
                    break;
            }

            return wm;
        }

        private static void AddBrokenSlabWithRebar(MeshBatchBuilder rubbleBatch, MeshBatchBuilder scrapBatch, System.Random rng, Vector3 center, float yawDeg, BiomePalette pal)
        {
            Quaternion rot = Quaternion.Euler(NextRange(rng, -10f, 14f), yawDeg, NextRange(rng, -8f, 8f));
            Vector3 slabSize = new Vector3(NextRange(rng, 0.65f, 1.05f), NextRange(rng, 0.18f, 0.30f), NextRange(rng, 0.34f, 0.48f));
            Vector3 slabPos = center + Vector3.up * (slabSize.y * 0.45f);
            rubbleBatch.AddBox(slabPos, slabSize, rot, pal.concreteTop, pal.concreteMid, pal.concreteDark);

            // 2 protruding rusty steel rebar rods
            Color32 rebarCol = new Color32(128, 66, 36, 255);
            for (int i = 0; i < 2; i++)
            {
                Vector3 rodOff = rot * new Vector3(slabSize.x * 0.55f, (i == 0 ? 0.03f : -0.04f), (i == 0 ? 0.08f : -0.08f));
                Quaternion rodRot = rot * Quaternion.Euler(NextRange(rng, -12f, 12f), NextRange(rng, -15f, 15f), 90f);
                scrapBatch.AddBox(slabPos + rodOff, new Vector3(0.026f, NextRange(rng, 0.32f, 0.55f), 0.026f), rodRot, rebarCol, rebarCol, rebarCol);
            }
        }

        private static void SpawnSubtleRuinSmoke(Transform parent, Vector3 worldPos, int index)
        {
            GameObject go = new GameObject($"Ruin_SmokePlume_{index}");
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.4f, 3.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.42f, 0.85f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.16f, 0.15f, 0.14f, 0.38f);
            main.maxParticles = 10;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = -0.03f;

            var emission = ps.emission;
            emission.rateOverTime = 2.6f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 16f;
            shape.radius = 0.22f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(0.28f, 0.52f); // subtle wind drift
            vel.y = new ParticleSystem.MinMaxCurve(0.35f, 0.65f);
            vel.z = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            AnimationCurve szCurve = new AnimationCurve(
                new Keyframe(0f, 0.55f),
                new Keyframe(0.55f, 1.35f),
                new Keyframe(1f, 2.05f));
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, szCurve);

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new GradientColorKey[]
                {
                    new GradientColorKey(new Color(0.15f, 0.14f, 0.13f), 0f),
                    new GradientColorKey(new Color(0.28f, 0.26f, 0.24f), 1f)
                },
                new GradientAlphaKey[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.42f, 0.22f),
                    new GradientAlphaKey(0.24f, 0.72f),
                    new GradientAlphaKey(0f, 1f)
                });
            colOverLife.color = new ParticleSystem.MinMaxGradient(grad);

            ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                psr.sharedMaterial = s_SmokeMat;
                psr.shadowCastingMode = ShadowCastingMode.Off;
                psr.receiveShadows = false;
                psr.renderMode = ParticleSystemRenderMode.Billboard;
            }
        }

        // =========================================================================
        //  HELPERS & MATERIALS
        // =========================================================================

        private static void AttachBakedMeshObject(Transform parent, RuntimeMeshDisposer disposer, string objName, Mesh mesh, Material mat)
        {
            if (mesh == null || mat == null) return;
            disposer.OwnedMeshes.Add(mesh);

            GameObject go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;

            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;
        }

        private static void EnsureMaterials()
        {
            if (s_FoliageWindMat == null || s_StaticClutterMat == null)
            {
                Shader clutterShader = Shader.Find("Custom/RuinClutter")
                                       ?? Shader.Find("Universal Render Pipeline/Lit")
                                       ?? Shader.Find("Standard");

                if (s_FoliageWindMat == null && clutterShader != null)
                {
                    s_FoliageWindMat = new Material(clutterShader) { name = "Ruin_OvergrownFoliageMat", enableInstancing = true };
                    if (s_FoliageWindMat.HasProperty("_WindStrength")) s_FoliageWindMat.SetFloat("_WindStrength", 0.085f);
                    if (s_FoliageWindMat.HasProperty("_WindSpeed")) s_FoliageWindMat.SetFloat("_WindSpeed", 2.2f);
                    if (s_FoliageWindMat.HasProperty("_ShadowTint")) s_FoliageWindMat.SetColor("_ShadowTint", new Color(0.56f, 0.58f, 0.60f, 1f));
                }

                if (s_StaticClutterMat == null && clutterShader != null)
                {
                    s_StaticClutterMat = new Material(clutterShader) { name = "Ruin_RubbleScrapMat", enableInstancing = true };
                    if (s_StaticClutterMat.HasProperty("_WindStrength")) s_StaticClutterMat.SetFloat("_WindStrength", 0f);
                    if (s_StaticClutterMat.HasProperty("_ShadowTint")) s_StaticClutterMat.SetColor("_ShadowTint", new Color(0.54f, 0.52f, 0.58f, 1f));
                }
            }

            if (s_SmokeTex == null)
            {
                const int sz = 64;
                s_SmokeTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
                {
                    name = "Ruin_SoftSmokeTex",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                Color32[] px = new Color32[sz * sz];
                float half = (sz - 1) * 0.5f;
                for (int y = 0; y < sz; y++)
                {
                    for (int x = 0; x < sz; x++)
                    {
                        float dx = (x - half) / half;
                        float dy = (y - half) / half;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float puff = Mathf.PerlinNoise(x * 0.14f + 2.3f, y * 0.14f + 5.7f) * 0.25f;
                        float alpha = Mathf.Clamp01(1f - Mathf.SmoothStep(0.18f, 0.96f, r + puff * 0.35f));
                        alpha *= alpha;
                        px[y * sz + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                    }
                }
                s_SmokeTex.SetPixels32(px);
                s_SmokeTex.Apply(false, true);
            }

            if (s_SmokeMat == null)
            {
                Shader smokeShader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                                     ?? Shader.Find("Particles/Standard Unlit")
                                     ?? Shader.Find("Sprites/Default");
                if (smokeShader != null)
                {
                    s_SmokeMat = new Material(smokeShader) { name = "Ruin_SmokeMat" };
                    s_SmokeMat.mainTexture = s_SmokeTex;
                    if (s_SmokeMat.HasProperty("_BaseMap")) s_SmokeMat.SetTexture("_BaseMap", s_SmokeTex);
                    if (s_SmokeMat.HasProperty("_Surface")) s_SmokeMat.SetFloat("_Surface", 1f);
                    if (s_SmokeMat.HasProperty("_Blend")) s_SmokeMat.SetFloat("_Blend", 0f);
                    if (s_SmokeMat.HasProperty("_SrcBlend")) s_SmokeMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                    if (s_SmokeMat.HasProperty("_DstBlend")) s_SmokeMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                    if (s_SmokeMat.HasProperty("_ZWrite")) s_SmokeMat.SetInt("_ZWrite", 0);
                    s_SmokeMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    s_SmokeMat.renderQueue = 3000;
                }
            }
        }

        private static BiomePalette GetPaletteForBiome(BiomeType biome)
        {
            switch (biome)
            {
                case BiomeType.OvergrownForests:
                    return new BiomePalette
                    {
                        grassRoot = new Color32(46, 62, 32, 255),
                        grassGoldenTip = new Color32(158, 162, 74, 255),
                        grassOliveTip = new Color32(84, 130, 56, 255),
                        bushDark = new Color32(38, 68, 34, 255),
                        bushBright = new Color32(78, 122, 54, 255),
                        vineDark = new Color32(34, 62, 30, 255),
                        vineLight = new Color32(76, 126, 52, 255),
                        concreteTop = new Color32(126, 124, 114, 255),
                        concreteMid = new Color32(94, 92, 84, 255),
                        concreteDark = new Color32(62, 60, 55, 255),
                        brickCol = new Color32(138, 76, 56, 255),
                        foliageDensity = 1.35f,
                        rubbleDensity = 0.75f,
                        scrapDensity = 0.55f,
                        maxSmokePlumes = 1
                    };

                case BiomeType.SpecialEvent:
                    // Survivor Camp: tidy lived-in edge grass & light pebbles, no heavy ruins smoke
                    return new BiomePalette
                    {
                        grassRoot = new Color32(66, 72, 42, 255),
                        grassGoldenTip = new Color32(182, 160, 96, 255),
                        grassOliveTip = new Color32(112, 134, 68, 255),
                        bushDark = new Color32(52, 74, 40, 255),
                        bushBright = new Color32(96, 122, 62, 255),
                        vineDark = new Color32(48, 72, 38, 255),
                        vineLight = new Color32(88, 118, 56, 255),
                        concreteTop = new Color32(144, 136, 122, 255),
                        concreteMid = new Color32(112, 106, 94, 255),
                        concreteDark = new Color32(78, 72, 64, 255),
                        brickCol = new Color32(148, 86, 62, 255),
                        foliageDensity = 0.45f,
                        rubbleDensity = 0.35f,
                        scrapDensity = 0.10f,
                        maxSmokePlumes = 0
                    };

                case BiomeType.Highlands:
                case BiomeType.Waterways:
                    return new BiomePalette
                    {
                        grassRoot = new Color32(68, 66, 44, 255),
                        grassGoldenTip = new Color32(194, 166, 104, 255),
                        grassOliveTip = new Color32(114, 122, 72, 255),
                        bushDark = new Color32(56, 68, 44, 255),
                        bushBright = new Color32(106, 116, 68, 255),
                        vineDark = new Color32(48, 62, 38, 255),
                        vineLight = new Color32(92, 112, 64, 255),
                        concreteTop = new Color32(132, 128, 124, 255),
                        concreteMid = new Color32(98, 96, 92, 255),
                        concreteDark = new Color32(66, 64, 62, 255),
                        brickCol = new Color32(138, 82, 60, 255),
                        foliageDensity = 0.95f,
                        rubbleDensity = 1.20f,
                        scrapDensity = 0.90f,
                        maxSmokePlumes = 1
                    };

                case BiomeType.UrbanRuins:
                case BiomeType.Highways:
                case BiomeType.SuburbanVillages:
                default:
                    // Sun-bleached golden weeds + dry olive scrub + dusty concrete + burnt rust scrap
                    return new BiomePalette
                    {
                        grassRoot = new Color32(68, 66, 38, 255),
                        grassGoldenTip = new Color32(198, 164, 88, 255),
                        grassOliveTip = new Color32(118, 134, 62, 255),
                        bushDark = new Color32(52, 74, 36, 255),
                        bushBright = new Color32(108, 128, 56, 255),
                        vineDark = new Color32(44, 70, 34, 255),
                        vineLight = new Color32(94, 124, 54, 255),
                        concreteTop = new Color32(152, 144, 130, 255),
                        concreteMid = new Color32(114, 108, 98, 255),
                        concreteDark = new Color32(74, 70, 64, 255),
                        brickCol = new Color32(154, 84, 58, 255),
                        foliageDensity = 1.10f,
                        rubbleDensity = 1.15f,
                        scrapDensity = 1.10f,
                        maxSmokePlumes = 2
                    };
            }
        }

        private static bool IsVehicleName(string n)
        {
            if (string.IsNullOrEmpty(n)) return false;
            return n.IndexOf("Vehicle", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("Motorcycle", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("Scooter", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("Sedan", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("Truck", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("Van", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("Bus", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("Taxi", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsBuildingLikeObject(Transform t, out Bounds bounds)
        {
            bounds = default;
            if (!TryComputeObjectWorldBounds(t, out bounds)) return false;
            // Solid buildings / large structures have footprint >= 2.2m and height >= 1.6m
            return bounds.size.x >= 2.2f && bounds.size.z >= 2.2f && bounds.size.y >= 1.6f;
        }

        private static bool TryComputeObjectWorldBounds(Transform t, out Bounds bounds)
        {
            bounds = default;
            bool has = false;
            Renderer[] rends = t.GetComponentsInChildren<Renderer>(false);
            for (int i = 0; i < rends.Length; i++)
            {
                Renderer r = rends[i];
                if (r == null || !r.enabled || r is ParticleSystemRenderer) continue;
                if (r.name.IndexOf("DoorWarp", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (!has)
                {
                    bounds = r.bounds;
                    has = true;
                }
                else
                {
                    bounds.Encapsulate(r.bounds);
                }
            }
            return has && bounds.size.sqrMagnitude > 0.05f;
        }

        private static Vector3 PickPointAlongBoundsEdge(
            System.Random rng,
            float minX, float maxX, float minZ, float maxZ,
            float marginOut,
            out Vector3 outwardNormal)
        {
            int side = rng.Next(0, 4);
            switch (side)
            {
                case 0: // North (+Z)
                    outwardNormal = Vector3.forward;
                    return new Vector3(NextRange(rng, minX + 0.25f, maxX - 0.25f), 0f, maxZ + marginOut);
                case 1: // South (-Z)
                    outwardNormal = Vector3.back;
                    return new Vector3(NextRange(rng, minX + 0.25f, maxX - 0.25f), 0f, minZ - marginOut);
                case 2: // East (+X)
                    outwardNormal = Vector3.right;
                    return new Vector3(maxX + marginOut, 0f, NextRange(rng, minZ + 0.25f, maxZ - 0.25f));
                default: // West (-X)
                    outwardNormal = Vector3.left;
                    return new Vector3(minX - marginOut, 0f, NextRange(rng, minZ + 0.25f, maxZ - 0.25f));
            }
        }

        private static bool IsNearExclusion(Vector3 pos, List<Vector3> exclusions, float minRadius)
        {
            float minSqr = minRadius * minRadius;
            for (int i = 0; i < exclusions.Count; i++)
            {
                float dx = pos.x - exclusions[i].x;
                float dz = pos.z - exclusions[i].z;
                if (dx * dx + dz * dz < minSqr) return true;
            }
            return false;
        }

        private static bool IsInsideAnyBounds(Vector3 pos, List<BuildingFootprint> list, float pad)
        {
            for (int i = 0; i < list.Count; i++)
            {
                Bounds b = list[i].bounds;
                if (pos.x >= b.min.x - pad && pos.x <= b.max.x + pad &&
                    pos.z >= b.min.z - pad && pos.z <= b.max.z + pad)
                {
                    return true;
                }
            }
            return false;
        }

        private static float NextRange(System.Random rng, float min, float max)
        {
            if (max <= min) return min;
            return min + (float)rng.NextDouble() * (max - min);
        }

        private static Color32 JitterColor(System.Random rng, Color32 c, int delta)
        {
            int dr = rng.Next(-delta, delta + 1);
            int dg = rng.Next(-delta, delta + 1);
            int db = rng.Next(-delta, delta + 1);
            return new Color32(
                (byte)Mathf.Clamp(c.r + dr, 0, 255),
                (byte)Mathf.Clamp(c.g + dg, 0, 255),
                (byte)Mathf.Clamp(c.b + db, 0, 255),
                c.a);
        }
    }
}
